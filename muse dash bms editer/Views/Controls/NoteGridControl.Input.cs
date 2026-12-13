using System;
using System.Collections.Generic;
using Avalonia;
using bms_editer.Models;

namespace bms_editer.Views.Controls;

public sealed partial class NoteGridControl
{
    private Point? _dragStartPoint;
    private Point? _dragCurrentPoint;

    // 이번 드래그가 기존 선택에 더하는 것인지(Ctrl/Shift), 갈아끼우는 것인지.
    private bool _isAdditiveDrag;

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
