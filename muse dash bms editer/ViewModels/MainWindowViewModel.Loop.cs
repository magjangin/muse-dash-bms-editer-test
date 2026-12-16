using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace bms_editer.ViewModels;

// 구간 반복(A-B) 재생.
//
// 몇 마디를 고쳐 놓고 들어 볼 때마다 재생 → 정지 → 스크럽으로 되감는 왕복을 없앤다.
// 구간을 정해 두면 끝(B)에 닿을 때마다 시작(A)으로 돌아가 다시 튼다. (rhythm bms editer 에서 옮겨 왔다)
//
// 경계는 초가 아니라 **차트의 마디 위치**(마디 번호 + 마디 안 비율)로 둔다. 초로 두면 BPM·변속·음원 오프셋을
// 바꿀 때마다 구간이 격자에서 미끄러진다. 재생에 쓸 때만 그때의 Timeline 으로 음원 시각으로 바꾼다.
// 편집기 화면 상태라 문서에는 저장하지 않는다.
public sealed partial class MainWindowViewModel
{
    // 구간으로 인정하는 가장 짧은 길이(마디). 192분할 한 칸.
    private const double MinLoopMeasureLength = 1.0 / 192.0;

    // 재생에 쓰는 가장 짧은 구간(음원 시각, 초). 이보다 짧으면 장치를 여닫는 소리만 되풀이된다.
    public const double MinLoopSeconds = 0.05;

    // 정해지지 않은 경계는 NaN 이다.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoopRange), nameof(IsLoopActive), nameof(LoopRangeText))]
    private double _loopStartPosition = double.NaN;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLoopRange), nameof(IsLoopActive), nameof(LoopRangeText))]
    private double _loopEndPosition = double.NaN;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoopActive), nameof(LoopToggleText))]
    private bool _isLoopEnabled;

    public bool HasLoopRange =>
        !double.IsNaN(LoopStartPosition)
        && !double.IsNaN(LoopEndPosition)
        && LoopEndPosition - LoopStartPosition >= MinLoopMeasureLength;

    public bool IsLoopActive => IsLoopEnabled && HasLoopRange;

    public string LoopToggleText => IsLoopEnabled ? "🔁 구간 반복 켜짐" : "🔁 구간 반복 꺼짐";

    public string LoopRangeText
    {
        get
        {
            var hasStart = !double.IsNaN(LoopStartPosition);
            var hasEnd = !double.IsNaN(LoopEndPosition);

            if (HasLoopRange)
            {
                var seconds = Timeline.SecondsAt(LoopEndPosition) - Timeline.SecondsAt(LoopStartPosition);
                return $"{FormatMeasurePosition(LoopStartPosition)} ~ {FormatMeasurePosition(LoopEndPosition)} ({seconds:0.00}초)";
            }

            if (hasStart)
                return $"시작 {FormatMeasurePosition(LoopStartPosition)} · 끝은 ] 로 정합니다";

            if (hasEnd)
                return $"끝 {FormatMeasurePosition(LoopEndPosition)} · 시작은 [ 로 정합니다";

            return "구간 없음 · [ 시작 · ] 끝 · L 지금 마디 반복";
        }
    }

    // 마디 번호는 파형 라벨과 같은 #000 꼴로, 마디 안 위치는 가장 작은 분모의 분수로 적는다. (예: #012 +3/16)
    public static string FormatMeasurePosition(double measurePosition)
    {
        if (!double.IsFinite(measurePosition))
            return "-";

        var measure = (int)Math.Floor(measurePosition + 1e-9);
        var fraction = measurePosition - measure;
        if (fraction < 1e-6)
            return $"#{measure:D3}";

        foreach (var denominator in FractionDenominators)
        {
            var numerator = fraction * denominator;
            var rounded = Math.Round(numerator);
            if (Math.Abs(numerator - rounded) < 1e-6 && rounded > 0 && rounded < denominator)
                return $"#{measure:D3} +{(int)rounded}/{denominator}";
        }

        return $"#{measure:D3} +{fraction:0.###}";
    }

    private static readonly int[] FractionDenominators = { 2, 3, 4, 6, 8, 12, 16, 24, 32, 48, 64, 96, 192 };

    // 재생 커서가 가리키는 차트의 마디 위치. 커서는 음원 시각이라 오프셋을 더해야 차트 시각이다.
    // (재생 커서·파형이 `음원 시각 + AudioOffsetSeconds` 자리에 그려진다: TimelineControlBase.AudioRatio.
    //  붙여넣기도 같은 식이다: PasteNotesAtCursor)
    private double CursorMeasurePosition(bool snap)
    {
        var chartSeconds = Math.Max(0.0, PlaybackPositionSeconds + AudioOffsetSeconds);
        var position = Timeline.MeasurePositionAt(chartSeconds);
        if (snap && SnapToGrid)
        {
            var split = Math.Max(1, BeatSplit);
            position = Math.Round(position * split) / split;
        }

        return Math.Clamp(position, 0.0, Math.Max(0.0, MeasureCount));
    }

    // [ : 커서 자리를 구간 시작(A)으로. 끝이 그보다 앞이면 끝을 버린다(뒤집힌 구간은 만들지 않는다).
    [RelayCommand]
    private void SetLoopStartAtCursor()
    {
        var position = CursorMeasurePosition(snap: true);
        LoopStartPosition = position;
        if (!double.IsNaN(LoopEndPosition) && LoopEndPosition - position < MinLoopMeasureLength)
            LoopEndPosition = double.NaN;

        EnableLoopIfComplete();
        AnnounceLoop();
    }

    // ] : 커서 자리를 구간 끝(B)으로. 재생 중에 누르면 바로 A 로 돌아간다.
    [RelayCommand]
    private void SetLoopEndAtCursor()
    {
        var position = CursorMeasurePosition(snap: true);
        LoopEndPosition = position;
        if (!double.IsNaN(LoopStartPosition) && position - LoopStartPosition < MinLoopMeasureLength)
            LoopStartPosition = double.NaN;

        EnableLoopIfComplete();
        AnnounceLoop();
    }

    // 선택한 노트가 걸친 마디들을 통째로 구간으로 삼는다.
    [RelayCommand]
    private void LoopSelectedMeasures()
    {
        if (!TryGetSelectedMeasureSpan(out var first, out var last))
        {
            DocumentNotice = "구간으로 삼을 노트를 먼저 선택하십시오.";
            return;
        }

        SetLoopRange(first, last + 1);
        IsLoopEnabled = true;
        AnnounceLoop();
    }

    // L : 켜기/끄기. 켤 때 구간이 없으면 OnIsLoopEnabledChanged 가 하나 만든다.
    [RelayCommand]
    private void ToggleLoop()
    {
        IsLoopEnabled = !IsLoopEnabled;
        AnnounceLoop();
    }

    [RelayCommand]
    private void ClearLoop()
    {
        ResetLoopRange();
        DocumentNotice = "구간 반복을 지웠습니다.";
    }

    // 켜졌는데 구간이 없으면: 선택한 노트의 마디들, 선택이 없으면 커서가 있는 마디 하나.
    // 토글 버튼(IsChecked 양방향 바인딩)으로 켜도 L 과 똑같이 동작하게 여기서 처리한다.
    partial void OnIsLoopEnabledChanged(bool value)
    {
        if (!value || HasLoopRange)
            return;

        if (TryGetSelectedMeasureSpan(out var first, out var last))
        {
            SetLoopRange(first, last + 1);
            return;
        }

        var measure = Math.Floor(CursorMeasurePosition(snap: false));
        SetLoopRange(measure, measure + 1);
    }

    private void SetLoopRange(double start, double end)
    {
        LoopStartPosition = start;
        LoopEndPosition = end;
    }

    // 새 문서를 열거나 비울 때. 앞 문서의 구간을 다음 문서에 남기지 않는다.
    private void ResetLoopRange()
    {
        IsLoopEnabled = false;
        LoopStartPosition = double.NaN;
        LoopEndPosition = double.NaN;
    }

    private void EnableLoopIfComplete()
    {
        if (HasLoopRange)
            IsLoopEnabled = true;
    }

    private void AnnounceLoop()
    {
        DocumentNotice = IsLoopActive
            ? $"구간 반복: {LoopRangeText}"
            : IsLoopEnabled ? LoopRangeText : $"구간 반복 꺼짐 · {LoopRangeText}";
    }

    private bool TryGetSelectedMeasureSpan(out int first, out int last)
    {
        first = int.MaxValue;
        last = int.MinValue;
        foreach (var note in _selectedNotes)
        {
            first = Math.Min(first, note.Measure);
            last = Math.Max(last, note.Measure);
        }

        return _selectedNotes.Count > 0;
    }

    // 지금 재생에 쓸 구간(음원 시각, 초). 반복이 꺼졌거나 구간이 재생할 수 있는 범위 밖이면 false.
    // 끝은 음원 끝(OggDurationSeconds)에서 자른다. 이 편집기는 음원이 끝나면 재생을 멈추므로,
    // 멈추기 전에 되돌아가야 한다.
    public bool TryGetLoopSeconds(out double start, out double end)
    {
        start = 0;
        end = 0;
        if (!IsLoopActive)
            return false;

        var playableEnd = OggDurationSeconds;
        if (playableEnd <= 0)
            return false;

        var timeline = Timeline;
        start = Math.Max(0.0, timeline.SecondsAt(LoopStartPosition) - AudioOffsetSeconds);
        end = Math.Min(playableEnd, timeline.SecondsAt(LoopEndPosition) - AudioOffsetSeconds);
        return end - start >= MinLoopSeconds;
    }

    // 재생 중 구간 끝(B)에 닿았는지.
    // 구간 안이나 앞에서 시작한 재생만 되돌린다. 구간 뒤를 눌러 튼 재생은 끝까지 그대로 간다.
    public static bool ShouldWrapLoop(double playbackStartSeconds, double currentSeconds, double loopStart, double loopEnd) =>
        playbackStartSeconds < loopEnd && currentSeconds >= loopEnd;

    // 구간이 켜진 채 재생을 누를 때 어디서 틀지. 커서가 구간 안이면 그 자리, 밖이면 시작(A).
    public static double LoopPlayStart(double cursorSeconds, double loopStart, double loopEnd) =>
        cursorSeconds >= loopStart && cursorSeconds < loopEnd - MinLoopSeconds ? cursorSeconds : loopStart;
}
