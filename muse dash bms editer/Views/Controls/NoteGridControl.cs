using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.Views.Controls;

// 마디/레인 그리드를 직접 그리는 커스텀 컨트롤.
// 노트 배치·선택·드래그 편집은 다음 단계에서 확장.
public sealed partial class NoteGridControl : TimelineControlBase
{
    public static readonly StyledProperty<IReadOnlyList<LaneDefinition>?> LanesProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<LaneDefinition>?>(nameof(Lanes));

    public static readonly StyledProperty<double> LaneWidthProperty =
        AvaloniaProperty.Register<NoteGridControl, double>(nameof(LaneWidth), 40.0);

    public static readonly StyledProperty<IReadOnlyList<BmsNote>?> NotesProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<BmsNote>?>(nameof(Notes));

    public static readonly StyledProperty<bool> IsCircleNoteShapeProperty =
        AvaloniaProperty.Register<NoteGridControl, bool>(nameof(IsCircleNoteShape));

    // 켜면 노트가 하나도 없는 레인을 그리지 않는다. 레인이 줄면 가로 줌을 키워 그림을 크게 볼 수 있다.
    public static readonly StyledProperty<bool> HideUnusedLanesProperty =
        AvaloniaProperty.Register<NoteGridControl, bool>(nameof(HideUnusedLanes));

    public static readonly StyledProperty<bool> ShowNoteSpeedProperty =
        AvaloniaProperty.Register<NoteGridControl, bool>(nameof(ShowNoteSpeed));

    public bool HideUnusedLanes
    {
        get => GetValue(HideUnusedLanesProperty);
        set => SetValue(HideUnusedLanesProperty, value);
    }

    private IReadOnlyList<LaneDefinition>? _visibleLanesCache;
    private IReadOnlyList<LaneDefinition>? _visibleLanesSourceLanes;
    private IReadOnlyList<BmsNote>? _visibleLanesSourceNotes;
    private int _visibleLanesSourceNotesCount;

    // 화면에 그리고 클릭을 맞춰 볼 레인. 숨김이 꺼져 있으면 Lanes 그대로다.
    // 노트가 하나도 없으면 전부 숨기지 않고 그대로 둔다(빈 화면이 되면 켠 줄도 모른다).
    private IReadOnlyList<LaneDefinition>? VisibleLanes
    {
        get
        {
            var all = Lanes;
            var notes = Notes;
            if (all is null || !HideUnusedLanes || notes is null || notes.Count == 0)
                return all;

            if (ReferenceEquals(all, _visibleLanesSourceLanes) && ReferenceEquals(notes, _visibleLanesSourceNotes) && notes.Count == _visibleLanesSourceNotesCount)
                return _visibleLanesCache;

            var used = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < notes.Count; i++)
                used.Add(notes[i].LaneId);

            var visible = new List<LaneDefinition>(all.Count);
            for (var i = 0; i < all.Count; i++)
            {
                if (used.Contains(all[i].Id))
                    visible.Add(all[i]);
            }

            _visibleLanesSourceLanes = all;
            _visibleLanesSourceNotes = notes;
            _visibleLanesSourceNotesCount = notes.Count;
            _visibleLanesCache = visible.Count == 0 ? all : visible;
            return _visibleLanesCache;
        }
    }

    // 키음 번호 → 노트 그림. 동그라미 모양일 때 그림이 있는 번호의 노트는 단색 대신 그림으로 그린다.
    public static readonly StyledProperty<IReadOnlyDictionary<string, NoteIcon>?> NoteIconsProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyDictionary<string, NoteIcon>?>(nameof(NoteIcons));

    public IReadOnlyDictionary<string, NoteIcon>? NoteIcons
    {
        get => GetValue(NoteIconsProperty);
        set => SetValue(NoteIconsProperty, value);
    }

    public static readonly StyledProperty<bool> IsEditModeProperty =
        AvaloniaProperty.Register<NoteGridControl, bool>(nameof(IsEditMode));

    public static readonly StyledProperty<bool> SnapToGridProperty =
        AvaloniaProperty.Register<NoteGridControl, bool>(nameof(SnapToGrid), true);

    // 끄면 클릭한 자리에 그대로 찍는다. 잇단음처럼 격자로 표현할 수 없는 자리를
    // 손으로 잡을 때 쓴다. 예전에는 이 값이 바인딩만 되어 있고 아무도 읽지 않아서,
    // 체크를 꺼도 언제나 격자에 반올림됐다.
    public bool SnapToGrid
    {
        get => GetValue(SnapToGridProperty);
        set => SetValue(SnapToGridProperty, value);
    }

    public static readonly StyledProperty<IReadOnlyList<BmsNote>?> SelectedNotesProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<BmsNote>?>(nameof(SelectedNotes));

    public static readonly StyledProperty<System.Windows.Input.ICommand?> PlaceNoteCommandProperty =
        AvaloniaProperty.Register<NoteGridControl, System.Windows.Input.ICommand?>(nameof(PlaceNoteCommand));

    public static readonly StyledProperty<System.Windows.Input.ICommand?> RemoveNoteCommandProperty =
        AvaloniaProperty.Register<NoteGridControl, System.Windows.Input.ICommand?>(nameof(RemoveNoteCommand));

    public static readonly StyledProperty<System.Windows.Input.ICommand?> SelectNotesCommandProperty =
        AvaloniaProperty.Register<NoteGridControl, System.Windows.Input.ICommand?>(nameof(SelectNotesCommand));

    public static readonly StyledProperty<System.Windows.Input.ICommand?> BeginEditBatchCommandProperty =
        AvaloniaProperty.Register<NoteGridControl, System.Windows.Input.ICommand?>(nameof(BeginEditBatchCommand));

    public static readonly StyledProperty<System.Windows.Input.ICommand?> CommitEditBatchCommandProperty =
        AvaloniaProperty.Register<NoteGridControl, System.Windows.Input.ICommand?>(nameof(CommitEditBatchCommand));

    public static readonly StyledProperty<bool> IsHoldPlacementModeProperty =
        AvaloniaProperty.Register<NoteGridControl, bool>(nameof(IsHoldPlacementMode));

    // 짝이 맞은 홀드. 머리와 꼬리를 몸통으로 이어 그린다.
    public static readonly StyledProperty<IReadOnlyList<HoldLink>?> HoldLinksProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<HoldLink>?>(nameof(HoldLinks));

    // 짝이 어긋난 노트. 몸통 없이 경고 테두리로 표시한다.
    public static readonly StyledProperty<IReadOnlyList<BmsNote>?> HoldProblemNotesProperty =
        AvaloniaProperty.Register<NoteGridControl, IReadOnlyList<BmsNote>?>(nameof(HoldProblemNotes));

    public IReadOnlyList<HoldLink>? HoldLinks
    {
        get => GetValue(HoldLinksProperty);
        set => SetValue(HoldLinksProperty, value);
    }

    public IReadOnlyList<BmsNote>? HoldProblemNotes
    {
        get => GetValue(HoldProblemNotesProperty);
        set => SetValue(HoldProblemNotesProperty, value);
    }

    public IReadOnlyList<LaneDefinition>? Lanes
    {
        get => GetValue(LanesProperty);
        set => SetValue(LanesProperty, value);
    }

    public double LaneWidth
    {
        get => GetValue(LaneWidthProperty);
        set => SetValue(LaneWidthProperty, value);
    }

    public IReadOnlyList<BmsNote>? Notes
    {
        get => GetValue(NotesProperty);
        set => SetValue(NotesProperty, value);
    }

    public bool IsCircleNoteShape
    {
        get => GetValue(IsCircleNoteShapeProperty);
        set => SetValue(IsCircleNoteShapeProperty, value);
    }

    public bool ShowNoteSpeed
    {
        get => GetValue(ShowNoteSpeedProperty);
        set => SetValue(ShowNoteSpeedProperty, value);
    }

    public bool IsEditMode
    {
        get => GetValue(IsEditModeProperty);
        set => SetValue(IsEditModeProperty, value);
    }

    public IReadOnlyList<BmsNote>? SelectedNotes
    {
        get => GetValue(SelectedNotesProperty);
        set => SetValue(SelectedNotesProperty, value);
    }

    public System.Windows.Input.ICommand? PlaceNoteCommand
    {
        get => GetValue(PlaceNoteCommandProperty);
        set => SetValue(PlaceNoteCommandProperty, value);
    }

    public System.Windows.Input.ICommand? RemoveNoteCommand
    {
        get => GetValue(RemoveNoteCommandProperty);
        set => SetValue(RemoveNoteCommandProperty, value);
    }

    public System.Windows.Input.ICommand? SelectNotesCommand
    {
        get => GetValue(SelectNotesCommandProperty);
        set => SetValue(SelectNotesCommandProperty, value);
    }

    public System.Windows.Input.ICommand? BeginEditBatchCommand
    {
        get => GetValue(BeginEditBatchCommandProperty);
        set => SetValue(BeginEditBatchCommandProperty, value);
    }

    public System.Windows.Input.ICommand? CommitEditBatchCommand
    {
        get => GetValue(CommitEditBatchCommandProperty);
        set => SetValue(CommitEditBatchCommandProperty, value);
    }

    public bool IsHoldPlacementMode
    {
        get => GetValue(IsHoldPlacementModeProperty);
        set => SetValue(IsHoldPlacementModeProperty, value);
    }

    // 노트 한 개마다 새로 만들면 프레임당 수천 개가 할당된다. 색이 고정이라 나눠 쓴다.
    private static readonly IPen NoteOutlinePen = new ImmutablePen(Brushes.Black.ToImmutable(), 1);

    private static readonly IBrush ScratchNoteBrush = new ImmutableSolidColorBrush(Color.FromRgb(230, 40, 40));
    private static readonly IBrush BlackKeyNoteBrush = new ImmutableSolidColorBrush(Color.FromRgb(40, 140, 230));
    private static readonly IBrush WhiteKeyNoteBrush = new ImmutableSolidColorBrush(Color.FromRgb(240, 240, 240));

    // 노트 채움색도 세 가지뿐이라 나눠 쓴다. 예전에는 노트마다 새로 만들었다.
    private static IBrush GetNoteBrush(string laneId) => laneId switch
    {
        "16" => ScratchNoteBrush,                          // 스크래치는 빨강
        "12" or "14" or "18" => BlackKeyNoteBrush,         // 흑건은 파랑
        _ => WhiteKeyNoteBrush,                            // 백건은 백색
    };

    // 격자 펜과 배경도 매 프레임 새로 만들 이유가 없다.
    // 검정 바탕 위에 반투명 파랑(40, 30, 60, 120)을 합성한 불투명 색으로 한 번만 칠한다.
    private static readonly IBrush GridBackgroundBrush = new ImmutableSolidColorBrush(Color.FromRgb(5, 9, 19));
    private static readonly IPen LanePen = new ImmutablePen(Brushes.DimGray.ToImmutable(), 1);
    private static readonly IPen SubBeatPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(55, 150, 160, 170)), 1);
    private static readonly IPen BeatPen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(120, 190, 200, 210)), 1);
    private static readonly IPen MeasurePen = new ImmutablePen(Brushes.White.ToImmutable(), 1.5);
    private static readonly IBrush LaneHeaderBrush = new ImmutableSolidColorBrush(Color.FromArgb(140, 200, 200, 200));
    private static readonly IBrush DragFillBrush = new ImmutableSolidColorBrush(Color.FromArgb(60, 255, 220, 60));
    private static readonly IPen DragOutlinePen = new ImmutablePen(Brushes.Yellow.ToImmutable(), 1);
    private static readonly Typeface LaneHeaderTypeface = new("Inter, Arial, sans-serif");

    // 선택한 노트를 둘러 그리는 펜.
    //
    // 노트 자체보다 넓은 사각형이라 테두리는 노트 위가 아니라 **검은 바탕 위에** 그려진다.
    // 그래서 스크래치 레인(16)의 붉은 노트(230,40,40)와 색이 가까워도 테두리는 살아 있다.
    private static readonly IPen SelectionPen = new ImmutablePen(Brushes.Red.ToImmutable(), 2);

    // 홀드 몸통 폭. 레인 폭 전체를 채우면 몸통 위에 겹친 다른 노트가 묻힌다.
    public const double HoldBodyWidthRatio = 0.44;

    // 짝이 어긋난 노트의 테두리. 선택 테두리(빨강 실선)와 헷갈리지 않게 주황 점선으로 둔다.
    private static readonly IPen HoldProblemPen =
        new ImmutablePen(new ImmutableSolidColorBrush(Color.FromRgb(255, 120, 0)), 2, new ImmutableDashStyle(new double[] { 2, 2 }, 1));

    // 불변 브러시로 둔다. 보통 브러시는 만든 스레드만 쓸 수 있어서, 캐시가 UI 스레드 밖에서
    // 한 번이라도 채워지면 그 뒤의 렌더가 통째로 터진다(테스트에서 실제로 걸렸다).
    private static readonly ConcurrentDictionary<string, IImmutableSolidColorBrush> HoldBodyBrushes =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly ConcurrentDictionary<string, IPen> HoldLinkPens = new(StringComparer.OrdinalIgnoreCase);

    // 종류마다 몸통 색이 달라야 샌드백이 홀드와 섞여 보이지 않는다.
    public static Color GetHoldColor(string kind) => kind.ToUpperInvariant() switch
    {
        "SANDBAG" => Color.FromArgb(220, 255, 105, 180),
        _ => Color.FromArgb(220, 255, 190, 40),
    };

    private static IImmutableSolidColorBrush GetHoldBrush(string kind) =>
        HoldBodyBrushes.GetOrAdd(kind, static k => new ImmutableSolidColorBrush(GetHoldColor(k)));

    private static IPen GetHoldLinkPen(string kind) =>
        HoldLinkPens.GetOrAdd(kind, static k => new ImmutablePen(GetHoldBrush(k), 4));

    static NoteGridControl()
    {
        AffectsRender<NoteGridControl>(HideUnusedLanesProperty, LanesProperty, LaneWidthProperty, NotesProperty, IsCircleNoteShapeProperty, NoteIconsProperty,
            ShowNoteSpeedProperty, SelectedNotesProperty, HoldLinksProperty, HoldProblemNotesProperty);
        AffectsMeasure<NoteGridControl>(HideUnusedLanesProperty, LanesProperty, LaneWidthProperty);
    }

    private int _lastMeasuredLaneCount = -1;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NotesProperty && HideUnusedLanes)
        {
            var count = VisibleLanes?.Count ?? 0;
            if (count != _lastMeasuredLaneCount)
                InvalidateMeasure();
        }
    }

    private readonly Dictionary<string, FormattedText> _laneHeaderFormattedTextCache = new();
    private HashSet<BmsNote>? _cachedSelectedSet;
    private IReadOnlyList<BmsNote>? _lastObservedSelectedNotes;
    private BmsNote[]? _sortedNotesByPos;
    private IReadOnlyList<BmsNote>? _lastObservedNotes;
    private int _lastObservedNotesCount;
    private Dictionary<string, int>? _laneIndexMap;
    private IReadOnlyList<LaneDefinition>? _lastObservedLanesForMap;

    private BmsNote[] GetSortedNotes(IReadOnlyList<BmsNote> notes)
    {
        if (ReferenceEquals(notes, _lastObservedNotes) && notes.Count == _lastObservedNotesCount && _sortedNotesByPos is not null)
            return _sortedNotesByPos;

        var copy = new BmsNote[notes.Count];
        for (var i = 0; i < notes.Count; i++)
            copy[i] = notes[i];

        Array.Sort(copy, static (a, b) =>
        {
            var m = a.Measure.CompareTo(b.Measure);
            return m != 0 ? m : a.Position.CompareTo(b.Position);
        });
        _lastObservedNotes = notes;
        _lastObservedNotesCount = notes.Count;
        _sortedNotesByPos = copy;
        return copy;
    }

    private Dictionary<string, int> GetLaneIndexMap(IReadOnlyList<LaneDefinition> lanes)
    {
        if (ReferenceEquals(lanes, _lastObservedLanesForMap) && _laneIndexMap is not null)
            return _laneIndexMap;

        var map = new Dictionary<string, int>(lanes.Count, StringComparer.Ordinal);
        for (var i = 0; i < lanes.Count; i++)
            map[lanes[i].Id] = i;

        _lastObservedLanesForMap = lanes;
        _laneIndexMap = map;
        return map;
    }

    private FormattedText GetOrCreateLaneHeaderFormattedText(string header)
    {
        if (!_laneHeaderFormattedTextCache.TryGetValue(header, out var text))
        {
            text = new FormattedText(
                header,
                System.Globalization.CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                LaneHeaderTypeface,
                12.0,
                LaneHeaderBrush);
            _laneHeaderFormattedTextCache[header] = text;
        }
        return text;
    }

    public NoteGridControl()
    {
        PointerPressed += OnPointerPressed;
        PointerMoved += OnPointerMovedForSelection;
        PointerReleased += OnPointerReleased;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var laneCount = VisibleLanes?.Count ?? 0;
        _lastMeasuredLaneCount = laneCount;
        var timelineLength = GetTimelineHeight();
        var lanesTotalThickness = laneCount * LaneWidth * HorizontalZoom;

        if (IsHorizontalView)
        {
            return new Size(timelineLength, lanesTotalThickness);
        }
        else
        {
            return new Size(lanesTotalThickness, timelineLength);
        }
    }

    // 노트 위치를 구하는 데 필요한 값들을 한 번에 읽어 둔다.
    //
    // StyledProperty 읽기(GetValue)는 값 저장소를 뒤지는 일이라 공짜가 아니다. 예전에는 노트 하나마다
    // DurationSeconds·Bpm·Timeline·IsHorizontalView·RowHeight·VerticalZoom 을 매번 다시 읽어서,
    // 노트 수천 개짜리 차트는 한 프레임에 GetValue 가 수만 번 돌았다. 한 렌더·한 클릭 동안은 바뀌지 않는다.
    private TimelineAxis CaptureAxis(double timelineLength)
    {
        var duration = DurationSeconds;
        var useTimeline = duration > 0 && Bpm > 0;
        return new TimelineAxis(
            IsHorizontalView,
            timelineLength,
            duration,
            useTimeline ? EffectiveTimeline : null,
            useTimeline ? 0.0 : RowHeight * VerticalZoom * GetGridSpacingScale());
    }

    // 마디 위치 → 타임라인 좌표. 격자(EnumerateGridLines)와 같은 식이어야 노트와 격자가 어긋나지 않는다.
    private readonly record struct TimelineAxis(
        bool IsHorizontal, double Length, double DurationSeconds, ChartTimeline? Timeline, double RowHeight)
    {
        public double PositionOf(BmsNote note) => PositionOf(note.Measure + note.Position);

        public double PositionOf(double measurePosition)
        {
            if (Timeline is { } timeline)
            {
                var ratio = timeline.SecondsAt(measurePosition) / DurationSeconds;
                return IsHorizontal ? ratio * Length : (1.0 - ratio) * Length;
            }

            var offset = measurePosition * RowHeight;
            return IsHorizontal ? offset : Length - offset;
        }
    }

    private static Rect NormalizedRect(Point a, Point b)
    {
        var x = Math.Min(a.X, b.X);
        var y = Math.Min(a.Y, b.Y);
        return new Rect(x, y, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }
}
