using System;
using System.Collections.Generic;
using Avalonia;
using bms_editer.Models;

namespace bms_editer.Views.Controls;

public sealed partial class NoteGridControl
{
    private enum EditDragKind
    {
        None,
        Place,
        Remove,
    }

    private Point? _dragStartPoint;
    private Point? _dragCurrentPoint;

    // 이번 드래그가 기존 선택에 더하는 것인지(Ctrl/Shift), 갈아끼우는 것인지.
    private bool _isAdditiveDrag;

    private EditDragKind _editDragKind;
    private NotePlacementArgs? _lastEditDragPlacement;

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

        if (PlacementAt(point.Position) is not { } args)
            return;

        if (point.Properties.IsLeftButtonPressed)
        {
            if (PlaceNoteCommand?.CanExecute(args) == true)
            {
                if (!IsHoldPlacementMode)
                {
                    BeginEditBatchCommand?.Execute(null);
                    _editDragKind = EditDragKind.Place;
                    _lastEditDragPlacement = args;
                    e.Pointer.Capture(this);
                }

                PlaceNoteCommand.Execute(args);
                InvalidateVisual();
                e.Handled = true;
            }
        }
        else if (point.Properties.IsRightButtonPressed)
        {
            if (RemoveNoteCommand?.CanExecute(args) == true)
            {
                BeginEditBatchCommand?.Execute(null);
                _editDragKind = EditDragKind.Remove;
                _lastEditDragPlacement = args;
                e.Pointer.Capture(this);

                RemoveNoteCommand.Execute(args);
                InvalidateVisual();
                e.Handled = true;
            }
        }
    }

    internal NotePlacementArgs? PlacementAt(Point position)
    {
        var lanes = VisibleLanes;
        if (lanes is null || lanes.Count == 0 || Bpm <= 0)
            return null;

        var laneThickness = LaneWidth * HorizontalZoom;
        var timelineLength = GetTimelineHeight();
        if (timelineLength <= 0 || MeasureCount <= 0 || laneThickness <= 0)
            return null;

        var thicknessPos = IsHorizontalView ? position.Y : position.X;
        var clickedLaneIndex = (int)Math.Floor(thicknessPos / laneThickness);
        if (clickedLaneIndex < 0 || clickedLaneIndex >= lanes.Count)
            return null;

        var clickedLaneId = lanes[clickedLaneIndex].Id;

        var tPos = IsHorizontalView ? position.X : position.Y;
        var split = Math.Max(1, BeatSplit);

        var ratio = Math.Clamp(IsHorizontalView ? (tPos / timelineLength) : (1.0 - (tPos / timelineLength)), 0.0, 1.0);

        // 클릭한 자리를 마디 위치로 되돌린다. 그리는 쪽과 같은 시간축을 쓴다.
        var clickedMeasurePosition = DurationSeconds > 0
            ? EffectiveTimeline.MeasurePositionAt(ratio * DurationSeconds)
            : ratio * MeasureCount;

        int measure;
        double notePosition;
        if (SnapToGrid)
        {
            var totalStepIndex = (int)Math.Round(clickedMeasurePosition * split);

            // 맨 끝을 클릭하면 반올림이 마디 경계를 딱 넘어서 measure == MeasureCount 가 된다.
            // 예전에는 그대로 거부해서 **곡 마지막 격자 칸에는 노트를 찍을 수 없었다.**
            // 거부하는 대신 마지막 칸으로 당겨준다.
            totalStepIndex = Math.Clamp(totalStepIndex, 0, (MeasureCount * split) - 1);

            measure = totalStepIndex / split;
            notePosition = (double)(totalStepIndex % split) / split;
        }
        else
        {
            // 자유 배치 시에는 현재 BeatSplit 과 무관하게 저장 최대 해상도(1/1920) 직전까지 허용한다.
            var clamped = Math.Clamp(clickedMeasurePosition, 0.0, Math.Max(0.0, MeasureCount - (1.0 / 1920.0)));
            measure = (int)Math.Floor(clamped);
            notePosition = clamped - measure;
        }

        if (measure < 0 || measure >= MeasureCount)
            return null;

        return new NotePlacementArgs(clickedLaneId, measure, notePosition);
    }

    protected override void OnPointerCaptureLost(Avalonia.Input.PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_editDragKind != EditDragKind.None)
        {
            FinishEditDrag(null);
            return;
        }

        if (_dragStartPoint is not null)
        {
            _dragStartPoint = null;
            _dragCurrentPoint = null;
            InvalidateOverlay();
        }
    }

    private void OnPointerMovedForSelection(object? sender, Avalonia.Input.PointerEventArgs e)
    {
        if (_editDragKind != EditDragKind.None)
        {
            if (PlacementAt(e.GetCurrentPoint(this).Position) is { } args && !IsSamePlacementSlot(_lastEditDragPlacement, args))
            {
                _lastEditDragPlacement = args;
                if (_editDragKind == EditDragKind.Place && PlaceNoteCommand?.CanExecute(args) == true)
                {
                    PlaceNoteCommand.Execute(args);
                    InvalidateVisual();
                }
                else if (_editDragKind == EditDragKind.Remove && RemoveNoteCommand?.CanExecute(args) == true)
                {
                    RemoveNoteCommand.Execute(args);
                    InvalidateVisual();
                }
            }
            return;
        }

        if (_dragStartPoint is null)
            return;

        _dragCurrentPoint = e.GetCurrentPoint(this).Position;
        InvalidateOverlay();
    }

    private static bool IsSamePlacementSlot(NotePlacementArgs? a, NotePlacementArgs b) =>
        a is not null
        && a.Measure == b.Measure
        && string.Equals(a.LaneId, b.LaneId, StringComparison.OrdinalIgnoreCase)
        && Math.Abs(a.Position - b.Position) < 0.0001;

    private void OnPointerReleased(object? sender, Avalonia.Input.PointerReleasedEventArgs e)
    {
        if (_editDragKind != EditDragKind.None)
        {
            FinishEditDrag(e.Pointer);
            e.Handled = true;
            return;
        }

        if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Left)
            return;

        if (_dragStartPoint is not { } dragStart || _dragCurrentPoint is not { } dragEnd)
            return;

        _dragStartPoint = null;
        _dragCurrentPoint = null;
        e.Pointer.Capture(null);
        InvalidateOverlay();

        var selected = SelectNotesInRect(dragStart, dragEnd);
        var args = new NoteSelectionArgs(selected, _isAdditiveDrag);
        _isAdditiveDrag = false;

        if (SelectNotesCommand?.CanExecute(args) == true)
        {
            SelectNotesCommand.Execute(args);
        }

        InvalidateVisual();
    }

    internal List<BmsNote> SelectNotesInRect(Point dragStart, Point dragEnd)
    {
        var selected = new List<BmsNote>();
        var lanes = VisibleLanes;
        var notes = Notes;
        if (lanes is null || lanes.Count == 0 || notes is null)
            return selected;

        var laneThickness = LaneWidth * HorizontalZoom;
        var timelineLength = GetTimelineHeight();
        if (timelineLength <= 0)
            return selected;

        var selectionRect = NormalizedRect(dragStart, dragEnd).Inflate(2);
        var axis = CaptureAxis(timelineLength);
        var laneMap = GetLaneIndexMap(lanes);

        // 사각형이 덮는 시간 구간의 노트만 본다. 예전에는 드래그를 놓을 때마다 곡 전체 노트를 훑었다.
        var sortedNotes = GetSortedNotes(notes);
        var dragRange = axis.IsHorizontal
            ? new TimelineRange(selectionRect.Left, selectionRect.Right)
            : new TimelineRange(selectionRect.Top, selectionRect.Bottom);
        var (startIndex, endIndex) = VisibleNoteIndexRange(sortedNotes, axis, dragRange, MinimumNoteCullMargin);

        var selectedSet = new HashSet<BmsNote>();
        for (var i = startIndex; i < endIndex; i++)
        {
            var note = sortedNotes[i];
            if (!laneMap.TryGetValue(note.LaneId, out var laneIndex)) continue;

            var noteTPos = axis.PositionOf(note);
            var laneOffset = laneIndex * laneThickness;
            var noteCenter = axis.IsHorizontal
                ? new Point(noteTPos, laneOffset + laneThickness / 2)
                : new Point(laneOffset + laneThickness / 2, noteTPos);

            if (selectionRect.Contains(noteCenter) && selectedSet.Add(note))
                selected.Add(note);
        }

        // 홀드·샌드백 몸통(금색/분홍)을 클릭하거나 드래그로 걸치면 시작과 끝 노트를 함께 선택한다.
        // 양 끝점(Head/Tail)을 개별 클릭해 길이를 조절할 수 있도록 몸통 양 끝에서 살짝 안쪽 영역을 판정한다.
        var links = HoldLinks;
        if (links is { Count: > 0 })
        {
            for (var i = 0; i < links.Count; i++)
            {
                var link = links[i];
                if (!laneMap.TryGetValue(link.Head.LaneId, out var headLane)
                    || !laneMap.TryGetValue(link.Tail.LaneId, out var tailLane))
                    continue;

                if (headLane != tailLane)
                    continue;

                var headPos = axis.PositionOf(link.Head);
                var tailPos = axis.PositionOf(link.Tail);
                var body = ComputeHoldBodyRect(headLane * laneThickness, laneThickness, headPos, tailPos, axis.IsHorizontal);
                var hitBody = TrimHoldBodyEnds(body, axis.IsHorizontal);
                if (!selectionRect.Intersects(hitBody))
                    continue;

                if (selectedSet.Add(link.Head))
                    selected.Add(link.Head);
                if (selectedSet.Add(link.Tail))
                    selected.Add(link.Tail);
            }
        }

        return selected;
    }

    private static Rect TrimHoldBodyEnds(Rect body, bool isHorizontal)
    {
        var length = isHorizontal ? body.Width : body.Height;
        if (length <= 0)
            return body;

        var trim = Math.Min(6.0, length * 0.25);
        return isHorizontal
            ? new Rect(body.X + trim, body.Y, Math.Max(1.0, body.Width - (trim * 2)), body.Height)
            : new Rect(body.X, body.Y + trim, body.Width, Math.Max(1.0, body.Height - (trim * 2)));
    }

    private void FinishEditDrag(Avalonia.Input.IPointer? pointer)
    {
        var kind = _editDragKind;
        _editDragKind = EditDragKind.None;
        _lastEditDragPlacement = null;
        pointer?.Capture(null);

        var description = kind == EditDragKind.Place ? "노트 배치" : "노트 삭제";
        CommitEditBatchCommand?.Execute(description);
    }
}
