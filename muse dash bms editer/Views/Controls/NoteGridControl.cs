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
public sealed class NoteGridControl : TimelineControlBase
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

    private Point? _dragStartPoint;
    private Point? _dragCurrentPoint;

    // 이번 드래그가 기존 선택에 더하는 것인지(Ctrl/Shift), 갈아끼우는 것인지.
    private bool _isAdditiveDrag;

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

    // 노트 그림을 그린다. 그림은 가로·세로 중 긴 쪽을 지름에 맞추고 비율은 유지한다.
    // diameter 는 배율을 곱하기 전 크기이고, 레인 폭을 넘지 않게 자른다.
    private void DrawNoteIcon(DrawingContext context, NoteIcon icon, Point center, double diameter, double laneThickness, bool showSpeed)
    {
        var size = Math.Min(diameter * icon.Scale, laneThickness - 2);
        var image = icon.Image;
        var scale = size / Math.Max(image.PixelSize.Width, image.PixelSize.Height);
        var width = image.PixelSize.Width * scale;
        var height = image.PixelSize.Height * scale;

        context.DrawImage(image, new Rect(0, 0, image.PixelSize.Width, image.PixelSize.Height),
            new Rect(center.X - (width / 2), center.Y - (height / 2), width, height));

        // 방향 삼각형만 얹는다. 속도 동그라미를 같이 깔았더니 삼각형 방향이 흐려져 되돌렸다(AGENTS.md Dead Ends).
        if (icon.Direction != NoteDirection.None)
        {
            // 그림의 오른쪽 위 구석(여백이 있으면 그림 바깥쪽, 날개를 덜 가리도록 위쪽으로 배치).
            var half = Math.Min(4.5, (laneThickness - 2) / 4);
            var badge = new Point(
                Math.Min(center.X + (width / 2) + 1, center.X + (laneThickness / 2) - half - 1),
                center.Y - (height / 2) + (half * 0.4));

            using (context.PushTransform(Matrix.CreateTranslation(badge.X, badge.Y)))
                context.DrawGeometry(DirectionBadgeBrush, DirectionBadgePen, GetDirectionBadge(icon.Direction, half));
        }

        if (showSpeed && icon.Speed is { } speed)
            DrawSpeedBadge(context, speed, center, width, height, laneThickness);

        if (icon.Marker != BossMarker.None)
            DrawBossMarker(context, icon.Marker, center, width, height, laneThickness);
    }

    // 방향 삼각형. 크기는 레인 폭으로만 정해져서, 노트마다 새로 만들지 않고 두 장을 돌려 쓴다.
    private StreamGeometry? _directionBadgeUp;
    private StreamGeometry? _directionBadgeDown;
    private double _directionBadgeHalf;

    private StreamGeometry GetDirectionBadge(NoteDirection direction, double half)
    {
        if (half != _directionBadgeHalf)
        {
            _directionBadgeUp = null;
            _directionBadgeDown = null;
            _directionBadgeHalf = half;
        }

        return direction == NoteDirection.Up
            ? _directionBadgeUp ??= CreateDirectionBadge(-half, half)
            : _directionBadgeDown ??= CreateDirectionBadge(half, half);
    }

    private static StreamGeometry CreateDirectionBadge(double tip, double half)
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(new Point(0, tip), true);
        ctx.LineTo(new Point(half, -tip));
        ctx.LineTo(new Point(-half, -tip));
        ctx.EndFigure(true);
        return geometry;
    }

    // 보스 그림 오른쪽 위 바깥에 작은 이름표를 붙인다. 보스 연출 노트에는 방향 삼각형이 붙지 않아서 겹치지 않는다.
    private void DrawBossMarker(DrawingContext context, BossMarker marker, Point center, double width, double height, double laneThickness)
    {
        var (label, brush) = marker switch
        {
            BossMarker.Enter => ("등장", BossEnterBrush),
            BossMarker.Exit => ("퇴장", BossExitBrush),
            BossMarker.CloseAttack => ("근접", BossCloseAttackBrush),
            BossMarker.Start => ("시작", BossStartBrush),
            BossMarker.SwitchTo2 => ("1→2", BossSwitchBrush),
            BossMarker.SwitchTo1 => ("2→1", BossSwitchBrush),
            BossMarker.Sandbag or BossMarker.SandbagExit => ("샌드백", BossSandbagBrush),
            _ => ("끝", BossEndBrush),
        };

        var text = GetOrCreateBossMarkerText(label);
        var padX = 3.0;
        var tagWidth = text.Width + (padX * 2);
        var tagHeight = text.Height + 1;
        // 가로 뷰에서는 시간축 여유가 충분하므로 그림 오른쪽 바깥에 두어 좁은 보스도 가리지 않는다.
        // 세로 뷰에서는 옆 레인을 침범하지 않게 레인 안쪽으로 맞춘다.
        var left = IsHorizontalView
            ? center.X + (width / 2) + BossMarkerGap
            : Math.Min(center.X + (width / 2) + BossMarkerGap, center.X + (laneThickness / 2) - tagWidth - 1);
        var top = center.Y - (height / 2);
        var rect = new Rect(left, top, tagWidth, tagHeight);

        context.DrawRectangle(brush, BossMarkerPen, rect, 3, 3);
        context.DrawText(text, new Point(left + padX, top + 0.5));

        if (marker == BossMarker.SandbagExit)
            DrawBossExitArrow(context, center, width, laneThickness, rect.Bottom);
    }

    // 연타 후 자동 퇴장하는 보스 샌드백(xx0114)은 "샌드백" 이름표 아래에 오른쪽을 가리키는 금색 화살표를 붙여 구분한다.
    private const double BossExitArrowWidth = 16.0;
    private const double BossExitArrowHeight = 12.0;
    private static readonly IBrush BossExitArrowBrush = new ImmutableSolidColorBrush(Color.FromRgb(255, 215, 0));
    private StreamGeometry? _bossExitArrow;

    private void DrawBossExitArrow(DrawingContext context, Point center, double width, double laneThickness, double tagBottom)
    {
        var arrowLeft = IsHorizontalView
            ? center.X + (width / 2) + BossMarkerGap
            : Math.Min(center.X + (width / 2) + BossMarkerGap, center.X + (laneThickness / 2) - BossExitArrowWidth - 1);
        var arrowTop = tagBottom + 2;

        using (context.PushTransform(Matrix.CreateTranslation(arrowLeft, arrowTop)))
            context.DrawGeometry(BossExitArrowBrush, BossMarkerPen, _bossExitArrow ??= CreateBossExitArrow());
    }

    private static StreamGeometry CreateBossExitArrow()
    {
        const double w = BossExitArrowWidth;
        const double h = BossExitArrowHeight;
        const double midY = h / 2.0;
        const double shaftHalf = h * 0.22;
        const double headStartX = w * 0.48;

        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(new Point(0, midY - shaftHalf), true);
        ctx.LineTo(new Point(headStartX, midY - shaftHalf));
        ctx.LineTo(new Point(headStartX, 0));
        ctx.LineTo(new Point(w, midY));
        ctx.LineTo(new Point(headStartX, h));
        ctx.LineTo(new Point(headStartX, midY + shaftHalf));
        ctx.LineTo(new Point(0, midY + shaftHalf));
        ctx.EndFigure(true);
        return geometry;
    }

    // 이름표 왼쪽 끝을 보스 그림 오른쪽 끝에서 이만큼 띄워 배치한다.
    private const double BossMarkerGap = 2;

    private static readonly IPen BossMarkerPen = new ImmutablePen(Brushes.Black.ToImmutable(), 1);
    private static readonly IBrush BossEnterBrush = new ImmutableSolidColorBrush(Color.FromRgb(60, 190, 90));
    private static readonly IBrush BossExitBrush = new ImmutableSolidColorBrush(Color.FromRgb(210, 80, 80));
    private static readonly IBrush BossCloseAttackBrush = new ImmutableSolidColorBrush(Color.FromRgb(165, 85, 225));
    private static readonly IBrush BossStartBrush = new ImmutableSolidColorBrush(Color.FromRgb(60, 140, 230));
    private static readonly IBrush BossEndBrush = new ImmutableSolidColorBrush(Color.FromRgb(230, 150, 40));
    private static readonly IBrush BossSwitchBrush = new ImmutableSolidColorBrush(Color.FromRgb(45, 175, 185));
    private static readonly IBrush BossSandbagBrush = new ImmutableSolidColorBrush(Color.FromRgb(235, 75, 160));
    private static readonly RenderOptions IconRenderOptions = new() { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality };
    private readonly Dictionary<string, FormattedText> _bossMarkerTextCache = new();

    private FormattedText GetOrCreateBossMarkerText(string label)
    {
        if (!_bossMarkerTextCache.TryGetValue(label, out var text))
        {
            text = new FormattedText(label, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(LaneHeaderTypeface.FontFamily, FontStyle.Normal, FontWeight.Bold), 10.0, Brushes.White);
            _bossMarkerTextCache[label] = text;
        }

        return text;
    }

    private static readonly IBrush DirectionBadgeBrush = new ImmutableSolidColorBrush(Color.FromRgb(255, 230, 60));
    private static readonly IPen DirectionBadgePen = new ImmutablePen(Brushes.Black.ToImmutable(), 1);
    private static readonly IBrush Speed1Brush = new ImmutableSolidColorBrush(Color.FromRgb(60, 170, 95));
    private static readonly IBrush Speed2Brush = new ImmutableSolidColorBrush(Color.FromRgb(55, 135, 225));
    private static readonly IBrush Speed3Brush = new ImmutableSolidColorBrush(Color.FromRgb(225, 85, 65));
    private readonly FormattedText?[] _speedBadgeTextCache = new FormattedText?[4];

    // 오른쪽 위 구석(방향 삼각형/보스 이름표)을 피해서 그림 왼쪽 위 구석에 속도 숫자(1~3) 배지를 붙인다.
    private void DrawSpeedBadge(DrawingContext context, int speed, Point center, double width, double height, double laneThickness)
    {
        var clamped = Math.Clamp(speed, 1, 3);
        var text = _speedBadgeTextCache[clamped] ??= new FormattedText(
            clamped.ToString(System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(LaneHeaderTypeface.FontFamily, FontStyle.Normal, FontWeight.Bold),
            10.0,
            Brushes.White);

        var brush = clamped switch
        {
            1 => Speed1Brush,
            2 => Speed2Brush,
            _ => Speed3Brush,
        };

        const double padX = 3.0;
        var tagWidth = text.Width + (padX * 2);
        var tagHeight = text.Height + 1;
        var left = Math.Max(center.X - (width / 2), center.X - (laneThickness / 2) + 1);
        var top = center.Y - (height / 2);
        var rect = new Rect(left, top, tagWidth, tagHeight);

        context.DrawRectangle(brush, BossMarkerPen, rect, 3, 3);
        context.DrawText(text, new Point(left + padX, top + 0.5));
    }

    public override void Render(DrawingContext context)
    {
        var lanes = VisibleLanes;
        if (lanes is null || lanes.Count == 0)
            return;

        var laneThickness = LaneWidth * HorizontalZoom;
        var totalLanesThickness = lanes.Count * laneThickness;
        var timelineLength = GetTimelineHeight();

        var totalWidth = IsHorizontalView ? timelineLength : totalLanesThickness;
        var totalHeight = IsHorizontalView ? totalLanesThickness : timelineLength;
        var range = BeginTimelineRender();

        // 배경은 잘라 그리지 않는다. Avalonia 는 그린 자리만 클릭을 받으므로, 배경이 잘리면
        // 아직 안 그린 구간을 눌러도 격자가 클릭을 못 받는다.
        context.FillRectangle(GridBackgroundBrush, new Rect(0, 0, totalWidth, totalHeight));


        var isHorizontal = IsHorizontalView;
        var thicknessOffset = 0.0;
        for (var i = 0; i <= lanes.Count; i++)
        {
            if (isHorizontal)
            {
                context.DrawLine(LanePen, new Point(0, thicknessOffset), new Point(totalWidth, thicknessOffset));
            }
            else
            {
                context.DrawLine(LanePen, new Point(thicknessOffset, 0), new Point(thicknessOffset, totalHeight));
            }

            if (i < lanes.Count)
                thicknessOffset += laneThickness;
        }

        foreach (var line in EnumerateGridLines(timelineLength, range))
        {
            var pen = line.Kind switch
            {
                GridLineKind.Measure => MeasurePen,
                GridLineKind.Beat => BeatPen,
                _ => SubBeatPen,
            };

            if (isHorizontal)
            {
                context.DrawLine(pen, new Point(line.Position, 0), new Point(line.Position, totalHeight));
            }
            else
            {
                context.DrawLine(pen, new Point(0, line.Position), new Point(totalWidth, line.Position));
            }
        }

        // 래인 번호(채널 번호) 텍스트 그리기
        for (var i = 0; i < lanes.Count; i++)
        {
            var lane = lanes[i];
            var formattedText = GetOrCreateLaneHeaderFormattedText(lane.Header);

            if (isHorizontal)
            {
                var laneY = (i * laneThickness) + (laneThickness - formattedText.Height) / 2;
                context.DrawText(formattedText, new Point(8, laneY));
            }
            else
            {
                var laneX = (i * laneThickness) + (laneThickness - formattedText.Width) / 2;
                context.DrawText(formattedText, new Point(laneX, totalHeight - formattedText.Height - 8));
            }
        }

        // 프레임당 한 번만 시간축 속성을 캡처해 홀드·노트·경고 그리기가 공유한다.
        var axis = CaptureAxis(timelineLength);

        // 홀드 몸통은 노트보다 먼저 그린다. 머리·꼬리 노트가 몸통 위에 올라와야 한다.
        DrawHoldBodies(context, lanes, laneThickness, axis, range);
        DrawNotes(context, lanes, laneThickness, axis, range);
        DrawHoldProblems(context, lanes, laneThickness, axis, range);
    }

    // 자주 바뀌는 그림(드래그 사각형·번쩍임·재생 커서). 격자 위의 겹 컨트롤이 부른다.
    protected override void RenderOverlay(DrawingContext context)
    {
        var lanes = VisibleLanes;
        if (lanes is null || lanes.Count == 0)
            return;

        var totalLanesThickness = lanes.Count * LaneWidth * HorizontalZoom;
        var timelineLength = GetTimelineHeight();
        var totalWidth = IsHorizontalView ? timelineLength : totalLanesThickness;
        var totalHeight = IsHorizontalView ? totalLanesThickness : timelineLength;

        if (_dragStartPoint is { } dragStart && _dragCurrentPoint is { } dragEnd)
        {
            var selectionRect = NormalizedRect(dragStart, dragEnd);
            context.FillRectangle(DragFillBrush, selectionRect);
            context.DrawRectangle(null, DragOutlinePen, selectionRect);
        }

        DrawGridSyncFlash(context, totalWidth, totalHeight);
        DrawPlaybackCursor(context, totalWidth, totalHeight);
    }

    private void DrawNotes(
        DrawingContext context, IReadOnlyList<LaneDefinition> lanes, double laneThickness, TimelineAxis axis, TimelineRange range)
    {
        var notes = Notes;
        if (notes is null || notes.Count == 0)
            return;

        var selectedNotes = SelectedNotes;
        if (!ReferenceEquals(selectedNotes, _lastObservedSelectedNotes))
        {
            _lastObservedSelectedNotes = selectedNotes;
            _cachedSelectedSet = selectedNotes is { Count: > 0 } ? new HashSet<BmsNote>(selectedNotes) : null;
        }

        var selectedSet = _cachedSelectedSet;
        var sortedNotes = GetSortedNotes(notes);
        var laneMap = GetLaneIndexMap(lanes);
        var style = CaptureNoteStyle(laneThickness);

        // 그림·이름표는 레인 폭 안에 들어가므로 이만큼만 여유를 두면 잘리지 않는다.
        var margin = Math.Max(laneThickness, MinimumNoteCullMargin);
        var (startIndex, endIndex) = VisibleNoteIndexRange(sortedNotes, axis, range, margin);

        // 노트마다 넣었다 빼면 그리기 명령이 두 개씩 는다. 한 번만 건다.
        using (context.PushRenderOptions(IconRenderOptions))
        {
            for (var index = startIndex; index < endIndex; index++)
            {
                var note = sortedNotes[index];

                var noteTPos = axis.PositionOf(note);
                if (!range.Contains(noteTPos, margin))
                    continue;

                if (!laneMap.TryGetValue(note.LaneId, out var laneIndex))
                    continue;

                var icon = style.IconOf(note);
                DrawNote(context, style, note, icon, noteTPos, laneIndex * laneThickness);

                if (selectedSet is not null && selectedSet.Contains(note))
                    DrawSelection(context, style, icon, noteTPos, laneIndex * laneThickness);
            }
        }
    }

    // 정렬된 노트에서 range(+여유) 안에 들 수 있는 노트의 [시작, 끝) 번호. 전부 그릴 때는 전체.
    private (int Start, int End) VisibleNoteIndexRange(BmsNote[] sortedNotes, TimelineAxis axis, TimelineRange range, double margin)
    {
        if (range.IsAll || axis.Length <= 0)
            return (0, sortedNotes.Length);

        double minPos;
        double maxPos;
        if (axis.Timeline is { } timeline)
        {
            var (ratioFrom, ratioTo) = ToRatioRange(range, axis.Length, axis.IsHorizontal);
            var marginSeconds = (margin / axis.Length) * axis.DurationSeconds;
            minPos = timeline.MeasurePositionAt(Math.Max(0.0, (ratioFrom * axis.DurationSeconds) - marginSeconds));
            maxPos = timeline.MeasurePositionAt((ratioTo * axis.DurationSeconds) + marginSeconds);
        }
        else if (axis.RowHeight > 0)
        {
            var from = axis.IsHorizontal ? range.Start : (axis.Length - range.End);
            var to = axis.IsHorizontal ? range.End : (axis.Length - range.Start);
            minPos = (from - margin) / axis.RowHeight;
            maxPos = (to + margin) / axis.RowHeight;
        }
        else
        {
            return (0, sortedNotes.Length);
        }

        return (LowerBound(sortedNotes, minPos), UpperBound(sortedNotes, maxPos));
    }

    // 노트 모양을 정하는 값들. 노트마다 다시 읽지 않도록 한 렌더에 한 번만 읽는다(CaptureAxis 참고).
    private NoteStyle CaptureNoteStyle(double laneThickness)
    {
        var circle = IsCircleNoteShape;
        return new NoteStyle(IsHorizontalView, circle, circle ? NoteIcons : null, laneThickness, ShowNoteSpeed);
    }

    private readonly record struct NoteStyle(
        bool IsHorizontal, bool IsCircle, IReadOnlyDictionary<string, NoteIcon>? Icons, double LaneThickness, bool ShowNoteSpeed)
    {
        // 그림은 동그라미 모양일 때만 쓴다. 막대 모양에서는 그림이 있어도 단색이다.
        public NoteIcon? IconOf(BmsNote note) =>
            Icons is not null && Icons.TryGetValue(note.WavKey, out var icon) ? icon : null;

        // 그림이 있는 노트의 지름. 단색 동그라미(15px)보다 키워서 그림이 알아볼 만하게 한다.
        // 이웃 노트와의 간격은 줌과 BPM 에 달려 있어 여기서 맞추지 않는다. (docs/plans/note_circle_icon.md §1-2)
        public double IconDiameter => Math.Min(38, LaneThickness - 4);
    }

    private static int LowerBound(BmsNote[] sortedNotes, double minPos)
    {
        var low = 0;
        var high = sortedNotes.Length;
        while (low < high)
        {
            var mid = low + ((high - low) / 2);
            if (sortedNotes[mid].Measure + sortedNotes[mid].Position < minPos)
                low = mid + 1;
            else
                high = mid;
        }
        return low;
    }

    private static int UpperBound(BmsNote[] sortedNotes, double maxPos)
    {
        var low = 0;
        var high = sortedNotes.Length;
        while (low < high)
        {
            var mid = low + ((high - low) / 2);
            if (sortedNotes[mid].Measure + sortedNotes[mid].Position <= maxPos)
                low = mid + 1;
            else
                high = mid;
        }
        return low;
    }

    private const double MinimumNoteCullMargin = 48.0;

    private void DrawNote(DrawingContext context, in NoteStyle style, BmsNote note, NoteIcon? icon, double noteTPos, double laneOffset)
    {
        var laneThickness = style.LaneThickness;

        if (style.IsCircle)
        {
            var center = style.IsHorizontal
                ? new Point(noteTPos, laneOffset + laneThickness / 2)
                : new Point(laneOffset + laneThickness / 2, noteTPos);

            if (icon is not null)
            {
                DrawNoteIcon(context, icon, center, style.IconDiameter, laneThickness, style.ShowNoteSpeed);
                return;
            }

            var radius = Math.Min(7.5, (laneThickness - 4) / 2);
            context.DrawEllipse(GetNoteBrush(note.LaneId), NoteOutlinePen, center, radius, radius);
            return;
        }

        var rect = style.IsHorizontal
            ? new Rect(noteTPos - 3, laneOffset + 2, 6, laneThickness - 4)
            : new Rect(laneOffset + 2, noteTPos - 3, laneThickness - 4, 6);

        context.FillRectangle(GetNoteBrush(note.LaneId), rect);
        context.DrawRectangle(null, NoteOutlinePen, rect);
    }

    private static void DrawSelection(DrawingContext context, in NoteStyle style, NoteIcon? icon, double noteTPos, double laneOffset)
    {
        var laneThickness = style.LaneThickness;

        // 그림이 있는 노트는 그림보다 2px 큰 테두리로 감싼다. 없으면 예전 그대로 14px.
        var half = icon is null
            ? 7.0
            : Math.Min((laneThickness / 2) - 1, (style.IconDiameter * icon.Scale / 2) + 2);

        var highlightRect = style.IsHorizontal
            ? new Rect(noteTPos - half, laneOffset + 1, half * 2, laneThickness - 2)
            : new Rect(laneOffset + 1, noteTPos - half, laneThickness - 2, half * 2);

        context.DrawRectangle(null, SelectionPen, highlightRect);
    }

    // 홀드 몸통.
    //
    // 양 끝 좌표를 각각 TimelineAxis.PositionOf 로 구한다. 노트와 같은 시간축을 써야 몸통 끝이 끝 노트와 만난다.
    // 마디 단위로 선형 보간해 늘리면 BPM 변화나 변박 구간을 지나는 홀드의 끝이 끝 노트와 어긋난다.
    private void DrawHoldBodies(DrawingContext context, IReadOnlyList<LaneDefinition> lanes, double laneThickness, TimelineAxis axis, TimelineRange range)
    {
        var links = HoldLinks;
        if (links is null || links.Count == 0)
            return;

        var laneMap = GetLaneIndexMap(lanes);

        for (var i = 0; i < links.Count; i++)
        {
            var link = links[i];
            var headPos = axis.PositionOf(link.Head);
            var tailPos = axis.PositionOf(link.Tail);

            // 머리와 꼬리가 둘 다 화면 밖이어도 몸통이 화면을 가로지를 수 있어 구간으로 본다.
            if (!range.Overlaps(Math.Min(headPos, tailPos), Math.Max(headPos, tailPos)))
                continue;

            // 뮤즈 대시는 채널 안에서만 짝지으므로 두 레인은 같다. 다른 프로파일을 붙였을 때
            // 몸통이 조용히 사라지지 않도록, 레인이 갈리면 선으로 이어 둔다.
            if (!laneMap.TryGetValue(link.Head.LaneId, out var headLane)
                || !laneMap.TryGetValue(link.Tail.LaneId, out var tailLane))
                continue;

            if (headLane == tailLane)
            {
                var body = ComputeHoldBodyRect(headLane * laneThickness, laneThickness, headPos, tailPos, axis.IsHorizontal);
                context.FillRectangle(GetHoldBrush(link.Kind), body);
            }
            else
            {
                context.DrawLine(
                    GetHoldLinkPen(link.Kind),
                    LaneCenter(axis.IsHorizontal, headLane, headPos, laneThickness),
                    LaneCenter(axis.IsHorizontal, tailLane, tailPos, laneThickness));
            }
        }
    }

    private void DrawHoldProblems(DrawingContext context, IReadOnlyList<LaneDefinition> lanes, double laneThickness, TimelineAxis axis, TimelineRange range)
    {
        var problems = HoldProblemNotes;
        if (problems is null || problems.Count == 0)
            return;

        var laneMap = GetLaneIndexMap(lanes);

        for (var i = 0; i < problems.Count; i++)
        {
            var note = problems[i];
            var tPos = axis.PositionOf(note);
            if (!range.Contains(tPos, MinimumNoteCullMargin))
                continue;

            if (!laneMap.TryGetValue(note.LaneId, out var laneIndex))
                continue;

            var laneOffset = laneIndex * laneThickness;
            var rect = axis.IsHorizontal
                ? new Rect(tPos - 10, laneOffset - 1, 20, laneThickness + 2)
                : new Rect(laneOffset - 1, tPos - 10, laneThickness + 2, 20);

            context.DrawRectangle(null, HoldProblemPen, rect);
        }
    }

    // 홀드 몸통 사각형. 레인 가운데에 HoldBodyWidthRatio 폭으로, 머리에서 꼬리까지.
    public static Rect ComputeHoldBodyRect(double laneOffset, double laneThickness, double headPos, double tailPos, bool isHorizontalView)
    {
        var width = Math.Max(4.0, laneThickness * HoldBodyWidthRatio);
        var inset = (laneThickness - width) / 2;
        var start = Math.Min(headPos, tailPos);
        var length = Math.Abs(tailPos - headPos);

        return isHorizontalView
            ? new Rect(start, laneOffset + inset, length, width)
            : new Rect(laneOffset + inset, start, width, length);
    }

    private static Point LaneCenter(bool isHorizontal, int laneIndex, double tPos, double laneThickness) =>
        isHorizontal
            ? new Point(tPos, laneIndex * laneThickness + laneThickness / 2)
            : new Point(laneIndex * laneThickness + laneThickness / 2, tPos);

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

    private void OnPointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        Focus();

        var point = e.GetCurrentPoint(this);
        var lanes = VisibleLanes;
        if (lanes is null || lanes.Count == 0 || Bpm <= 0)
            return;

        // Ctrl/Shift 를 누른 채 끌면 **편집 모드에서도** 범위 선택이 된다.
        //
        // 예전에는 모드로만 갈려서, 찍고 -> 고르고 -> 방향키로 옮기려면 매번 ✏️ 토글을
        // 왕복해야 했다. 게다가 토글을 누르는 순간 포커스가 격자를 떠나 방향키도 안 먹었다.
        var additive = e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Control)
            || e.KeyModifiers.HasFlag(Avalonia.Input.KeyModifiers.Shift);

        if (!IsEditMode || additive)
        {
            if (point.Properties.IsLeftButtonPressed)
            {
                _dragStartPoint = point.Position;
                _dragCurrentPoint = point.Position;
                _isAdditiveDrag = additive;
                e.Pointer.Capture(this);
                InvalidateOverlay();
            }
            return;
        }

        var laneThickness = LaneWidth * HorizontalZoom;
        var timelineLength = GetTimelineHeight();
        if (timelineLength <= 0 || MeasureCount <= 0)
            return;

        var thicknessPos = IsHorizontalView ? point.Position.Y : point.Position.X;
        var clickedLaneIndex = (int)Math.Floor(thicknessPos / laneThickness);
        if (clickedLaneIndex < 0 || clickedLaneIndex >= lanes.Count)
            return;

        var clickedLaneId = lanes[clickedLaneIndex].Id;

        var tPos = IsHorizontalView ? point.Position.X : point.Position.Y;
        var split = Math.Max(1, BeatSplit);

        int measure = 0;
        double position = 0.0;

        var ratio = Math.Clamp(IsHorizontalView ? (tPos / timelineLength) : (1.0 - (tPos / timelineLength)), 0.0, 1.0);

        // 클릭한 자리를 마디 위치로 되돌린다. 그리는 쪽과 같은 시간축을 쓴다.
        var clickedMeasurePosition = DurationSeconds > 0
            ? EffectiveTimeline.MeasurePositionAt(ratio * DurationSeconds)
            : ratio * MeasureCount;

        if (SnapToGrid)
        {
            var totalStepIndex = (int)Math.Round(clickedMeasurePosition * split);

            // 맨 끝을 클릭하면 반올림이 마디 경계를 딱 넘어서 measure == MeasureCount 가 된다.
            // 예전에는 그대로 거부해서 **곡 마지막 격자 칸에는 노트를 찍을 수 없었다.**
            // 거부하는 대신 마지막 칸으로 당겨준다.
            totalStepIndex = Math.Clamp(totalStepIndex, 0, (MeasureCount * split) - 1);

            measure = totalStepIndex / split;
            position = (double)(totalStepIndex % split) / split;
        }
        else
        {
            var clamped = Math.Clamp(clickedMeasurePosition, 0, Math.Max(0, MeasureCount - 1e-4));
            measure = (int)Math.Floor(clamped);
            position = clamped - measure;
        }

        if (measure < 0 || measure >= MeasureCount)
            return;

        var args = new NotePlacementArgs(clickedLaneId, measure, position);

        if (point.Properties.IsLeftButtonPressed)
        {
            if (PlaceNoteCommand?.CanExecute(args) == true)
            {
                PlaceNoteCommand.Execute(args);
                InvalidateVisual();
                e.Handled = true;
            }
        }
        else if (point.Properties.IsRightButtonPressed)
        {
            if (RemoveNoteCommand?.CanExecute(args) == true)
            {
                RemoveNoteCommand.Execute(args);
                InvalidateVisual();
                e.Handled = true;
            }
        }
    }

    protected override void OnPointerCaptureLost(Avalonia.Input.PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_dragStartPoint is not null)
        {
            _dragStartPoint = null;
            _dragCurrentPoint = null;
            InvalidateOverlay();
        }
    }

    private void OnPointerMovedForSelection(object? sender, Avalonia.Input.PointerEventArgs e)
    {
        if (_dragStartPoint is null)
            return;

        _dragCurrentPoint = e.GetCurrentPoint(this).Position;
        InvalidateOverlay();
    }

    private void OnPointerReleased(object? sender, Avalonia.Input.PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Left)
            return;

        if (_dragStartPoint is not { } dragStart || _dragCurrentPoint is not { } dragEnd)
            return;

        _dragStartPoint = null;
        _dragCurrentPoint = null;
        e.Pointer.Capture(null);
        InvalidateOverlay();

        var lanes = VisibleLanes;
        var notes = Notes;
        if (lanes is null || lanes.Count == 0 || notes is null)
        {
            InvalidateVisual();
            return;
        }

        var laneThickness = LaneWidth * HorizontalZoom;
        var timelineLength = GetTimelineHeight();
        if (timelineLength <= 0)
            return;
        var selectionRect = NormalizedRect(dragStart, dragEnd).Inflate(2);
        var axis = CaptureAxis(timelineLength);
        var laneMap = GetLaneIndexMap(lanes);

        // 사각형이 덮는 시간 구간의 노트만 본다. 예전에는 드래그를 놓을 때마다 곡 전체 노트를 훑었다.
        var sortedNotes = GetSortedNotes(notes);
        var dragRange = axis.IsHorizontal
            ? new TimelineRange(selectionRect.Left, selectionRect.Right)
            : new TimelineRange(selectionRect.Top, selectionRect.Bottom);
        var (startIndex, endIndex) = VisibleNoteIndexRange(sortedNotes, axis, dragRange, MinimumNoteCullMargin);

        var selected = new List<BmsNote>();
        for (var i = startIndex; i < endIndex; i++)
        {
            var note = sortedNotes[i];
            if (!laneMap.TryGetValue(note.LaneId, out var laneIndex)) continue;

            var noteTPos = axis.PositionOf(note);
            var laneOffset = laneIndex * laneThickness;
            var noteCenter = axis.IsHorizontal
                ? new Point(noteTPos, laneOffset + laneThickness / 2)
                : new Point(laneOffset + laneThickness / 2, noteTPos);

            if (selectionRect.Contains(noteCenter))
                selected.Add(note);
        }

        var args = new NoteSelectionArgs(selected, _isAdditiveDrag);
        _isAdditiveDrag = false;

        if (SelectNotesCommand?.CanExecute(args) == true)
        {
            SelectNotesCommand.Execute(args);
        }

        InvalidateVisual();
    }

}
