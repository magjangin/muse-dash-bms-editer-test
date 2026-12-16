using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace bms_editer.Views.Controls;

// 구간 반복(A-B) 표시. 격자와 파형이 같은 자리에 띠와 경계선을 그린다.
//
// 경계는 마디 위치로 받는다(MainWindowViewModel.Loop.cs). 노트와 같은 규칙으로 좌표를 구해야
// BPM 이 바뀌는 차트에서도 띠가 격자선에 딱 붙는다. (rhythm bms editer 에서 옮겨 왔다)
public abstract partial class TimelineControlBase
{
    public static readonly StyledProperty<double> LoopStartPositionProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(LoopStartPosition), double.NaN);

    public static readonly StyledProperty<double> LoopEndPositionProperty =
        AvaloniaProperty.Register<TimelineControlBase, double>(nameof(LoopEndPosition), double.NaN);

    public static readonly StyledProperty<bool> IsLoopEnabledProperty =
        AvaloniaProperty.Register<TimelineControlBase, bool>(nameof(IsLoopEnabled));

    // 구간 시작(A)의 마디 위치. 없으면 NaN.
    public double LoopStartPosition
    {
        get => GetValue(LoopStartPositionProperty);
        set => SetValue(LoopStartPositionProperty, value);
    }

    // 구간 끝(B)의 마디 위치. 없으면 NaN.
    public double LoopEndPosition
    {
        get => GetValue(LoopEndPositionProperty);
        set => SetValue(LoopEndPositionProperty, value);
    }

    public bool IsLoopEnabled
    {
        get => GetValue(IsLoopEnabledProperty);
        set => SetValue(IsLoopEnabledProperty, value);
    }

    private static readonly IBrush LoopActiveBrush = new SolidColorBrush(Color.FromArgb(40, 255, 185, 50)).ToImmutable();
    private static readonly IBrush LoopInactiveBrush = new SolidColorBrush(Color.FromArgb(22, 190, 190, 190)).ToImmutable();
    private static readonly IPen LoopActiveEdgePen = new Pen(new SolidColorBrush(Color.FromArgb(235, 255, 185, 50)), 2).ToImmutable();
    private static readonly IPen LoopInactiveEdgePen = new Pen(new SolidColorBrush(Color.FromArgb(160, 190, 190, 190)), 1.5, DashStyle.Dash).ToImmutable();
    private static readonly IBrush LoopActiveLabelBrush = new SolidColorBrush(Color.FromRgb(255, 195, 70)).ToImmutable();
    private static readonly IBrush LoopInactiveLabelBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190)).ToImmutable();
    private static readonly Typeface LoopLabelTypeface = new("Inter, Arial, sans-serif", FontStyle.Normal, FontWeight.Bold);

    // 마디 라벨(11px)보다 확실히 크게. 12px 일 때는 파형 막대 사이에서 잘 안 보였다.
    private const double LoopLabelFontSize = 18.0;

    private readonly Dictionary<(string Text, bool Active), FormattedText> _loopLabelCache = new();

    // 마디 위치 → 타임라인 좌표(px). 노트와 같은 규칙이다(NoteGridControl.TimelineAxis):
    // 음원이 있으면 차트 시각의 비율, 없으면 마디 높이.
    protected double MeasurePositionToTimeline(double measurePosition, double timelineLength)
    {
        if (DurationSeconds > 0 && Bpm > 0)
            return ToTimelinePosition(EffectiveTimeline.SecondsAt(measurePosition) / DurationSeconds, timelineLength);

        var offset = measurePosition * RowHeight * VerticalZoom * GetGridSpacingScale();
        return IsHorizontalView ? offset : timelineLength - offset;
    }

    private bool HasLoopBand =>
        !double.IsNaN(LoopStartPosition) && !double.IsNaN(LoopEndPosition) && LoopEndPosition > LoopStartPosition;

    // 격자선보다 먼저 그린다. 반투명 띠 위로 격자선과 노트가 그대로 보이게.
    protected void DrawLoopBand(DrawingContext context, double crossThickness, double timelineLength, TimelineRange range)
    {
        if (!HasLoopBand || timelineLength <= 0 || crossThickness <= 0)
            return;

        var a = MeasurePositionToTimeline(LoopStartPosition, timelineLength);
        var b = MeasurePositionToTimeline(LoopEndPosition, timelineLength);
        var low = Math.Max(Math.Min(a, b), Math.Max(0.0, range.Start));
        var high = Math.Min(Math.Max(a, b), Math.Min(timelineLength, range.End));
        if (high <= low)
            return;

        var rect = IsHorizontalView
            ? new Rect(low, 0, high - low, crossThickness)
            : new Rect(0, low, crossThickness, high - low);
        context.FillRectangle(IsLoopEnabled ? LoopActiveBrush : LoopInactiveBrush, rect);
    }

    // 격자선 뒤에 그린다. 구간은 흔히 마디 경계에 놓여서, 먼저 그리면 마디선에 가려진다.
    // 꺼져 있거나 한쪽만 정해졌으면 회색 점선으로 그린다.
    protected void DrawLoopEdges(
        DrawingContext context, double crossThickness, double timelineLength, TimelineRange range, bool withLabels)
    {
        if (timelineLength <= 0 || crossThickness <= 0)
            return;

        var active = IsLoopEnabled && HasLoopBand;
        DrawLoopEdge(context, LoopStartPosition, "A", active, crossThickness, timelineLength, range, withLabels);
        DrawLoopEdge(context, LoopEndPosition, "B", active, crossThickness, timelineLength, range, withLabels);
    }

    private void DrawLoopEdge(
        DrawingContext context, double measurePosition, string label, bool active,
        double crossThickness, double timelineLength, TimelineRange range, bool withLabels)
    {
        if (double.IsNaN(measurePosition))
            return;

        var pos = MeasurePositionToTimeline(measurePosition, timelineLength);
        if (!range.Contains(pos, 2))
            return;

        var pen = active ? LoopActiveEdgePen : LoopInactiveEdgePen;
        if (IsHorizontalView)
            context.DrawLine(pen, new Point(pos, 0), new Point(pos, crossThickness));
        else
            context.DrawLine(pen, new Point(0, pos), new Point(crossThickness, pos));

        if (!withLabels)
            return;

        // 마디 라벨은 앞쪽 가장자리에 붙으므로 글자는 반대쪽 끝, 선의 시간이 흐르는 쪽에 둔다.
        var text = GetLoopLabel(label, active);
        var point = IsHorizontalView
            ? new Point(pos + 3, crossThickness - text.Height - 2)
            : new Point(crossThickness - text.Width - 4, pos - text.Height - 1);
        context.DrawText(text, point);
    }

    private FormattedText GetLoopLabel(string text, bool active)
    {
        if (_loopLabelCache.TryGetValue((text, active), out var cached))
            return cached;

        var formatted = new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            LoopLabelTypeface,
            LoopLabelFontSize,
            active ? LoopActiveLabelBrush : LoopInactiveLabelBrush);

        _loopLabelCache[(text, active)] = formatted;
        return formatted;
    }
}
