using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.Views.Controls;

public sealed partial class NoteGridControl
{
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

        var crossThickness = isHorizontal ? totalHeight : totalWidth;
        DrawLoopBand(context, crossThickness, timelineLength, range);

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

        // 글자는 파형 쪽에만 둔다. 격자에 두면 첫 레인의 노트를 가린다.
        DrawLoopEdges(context, crossThickness, timelineLength, range, withLabels: false);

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
}
