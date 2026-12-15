using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using bms_editer.Models;

namespace bms_editer.ViewModels;

// 확장 편집 기능: 전체 선택 · 복사/잘라내기/붙여넣기 · 좌우 반전(미러) · 격자 정렬(퀀타이즈) · 드래그 편집 배치.
public sealed partial class MainWindowViewModel
{
    private readonly record struct NoteClipboardEntry(
        double RelativeMeasurePosition,
        string LaneId,
        string WavKey,
        NoteType Type,
        int BranchId);

    private List<NoteClipboardEntry> _clipboardNotes = new();

    private bool _isNoteEditBatchActive;
    private int _batchEditCount;

    public bool CanPasteNotes => !IsPlaying && _clipboardNotes.Count > 0;

    [RelayCommand]
    public void BeginNoteEditBatch()
    {
        if (IsPlaying || _isNoteEditBatchActive)
            return;

        _isNoteEditBatchActive = true;
        _batchEditCount = 0;
    }

    [RelayCommand]
    public void CommitNoteEditBatch(string? description)
    {
        if (!_isNoteEditBatchActive)
            return;

        _isNoteEditBatchActive = false;
        if (_batchEditCount > 0)
            RecordHistory(string.IsNullOrWhiteSpace(description) ? "노트 일괄 편집" : description);
        _batchEditCount = 0;
    }

    public bool PlaceNoteInBatch(NotePlacementArgs args) => PlaceNoteCore(args, recordHistory: false);

    public bool RemoveNoteInBatch(NotePlacementArgs args) => RemoveNoteCore(args, recordHistory: false);

    [RelayCommand]
    private void SelectAllNotes()
    {
        if (Chart.Notes.Count == 0)
            return;

        SetNoteSelection(Chart.Notes);
    }

    [RelayCommand]
    private void CopySelectedNotes()
    {
        if (_selectedNotes.Count == 0)
            return;

        var sorted = SortByTimeStable(_selectedNotes.ToArray());
        var origin = sorted[0].Measure + sorted[0].Position;

        var copied = new List<NoteClipboardEntry>(sorted.Length);
        foreach (var note in sorted)
        {
            copied.Add(new NoteClipboardEntry(
                (note.Measure + note.Position) - origin,
                note.LaneId,
                note.WavKey,
                note.Type,
                note.BranchId));
        }

        _clipboardNotes = copied;
        OnPropertyChanged(nameof(CanPasteNotes));
        DocumentNotice = $"노트 {copied.Count}개를 복사했습니다.";
    }

    [RelayCommand]
    private void CutSelectedNotes()
    {
        if (IsPlaying || _selectedNotes.Count == 0)
            return;

        CopySelectedNotes();
        DeleteSelectedNotes();
    }

    [RelayCommand]
    private void PasteNotesAtCursor()
    {
        if (IsPlaying || _clipboardNotes.Count == 0)
            return;

        var anchorSeconds = Math.Max(0.0, PlaybackPositionSeconds + AudioOffsetSeconds);
        var anchorMeasurePos = Timeline.MeasurePositionAt(anchorSeconds);
        if (SnapToGrid)
        {
            var split = Math.Max(1, BeatSplit);
            anchorMeasurePos = Math.Round(anchorMeasurePos * split) / split;
        }
        anchorMeasurePos = Math.Clamp(anchorMeasurePos, 0.0, Math.Max(0.0, MeasureCount - (1.0 / 1920.0)));

        var occupied = new OccupiedSlots(Chart.Notes.Count + _clipboardNotes.Count);
        foreach (var existing in Chart.Notes)
            occupied.Add(existing.LaneId, existing.Measure, existing.Position, existing.BranchId);

        var created = new List<BmsNote>(_clipboardNotes.Count);
        var blocked = 0;
        var outOfRange = 0;

        foreach (var entry in _clipboardNotes)
        {
            var total = anchorMeasurePos + entry.RelativeMeasurePosition;
            if (total < 0)
            {
                outOfRange++;
                continue;
            }

            var measure = (int)Math.Floor(total + PositionEpsilon);
            var position = total - measure;
            if (position < PositionEpsilon)
                position = 0.0;

            if (measure < 0 || measure >= MeasureCount)
            {
                outOfRange++;
                continue;
            }

            if (occupied.IsTaken(entry.LaneId, measure, position, entry.BranchId))
            {
                blocked++;
                continue;
            }

            occupied.Add(entry.LaneId, measure, position, entry.BranchId);
            created.Add(new BmsNote
            {
                Measure = measure,
                LaneId = entry.LaneId,
                Position = position,
                WavKey = entry.WavKey,
                Type = entry.Type,
                BranchId = entry.BranchId,
            });
        }

        if (created.Count > 0)
        {
            Chart.Notes.AddRange(created);
            NotifyNotesChanged($"노트 {created.Count}개 붙여넣기");
            SetNoteSelection(created, NoteSelectionSource.Search);
        }

        if (blocked > 0 || outOfRange > 0)
            DocumentNotice = $"노트 {created.Count}개 붙여넣음 (건너뜀: 겹침 {blocked}개, 범위 밖 {outOfRange}개)";
        else if (created.Count > 0)
            DocumentNotice = $"노트 {created.Count}개를 커서 위치에 붙여넣었습니다.";
    }

    [RelayCommand]
    private void MirrorSelectedNotes()
    {
        if (IsPlaying || _selectedNotes.Count == 0)
            return;

        var lanes = Chart.Lanes;
        // 스크래치(16)가 맨 앞에 있고 건반 레인이 여러 개면 스크래치는 고정하고 건반만 반전한다.
        // 기본 7레인 [16, 11, 12, 13, 14, 15, 18] 에서 11↔18, 12↔15, 13(지상)↔14(공중) 이 정확히 대칭된다.
        var mirrorPool = lanes.Count >= 4 && string.Equals(lanes[0].Id, "16", StringComparison.OrdinalIgnoreCase)
            ? lanes.Skip(1).ToList()
            : lanes.ToList();

        if (mirrorPool.Count < 2)
            return;

        var laneMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < mirrorPool.Count; i++)
            laneMap[mirrorPool[i].Id] = mirrorPool[mirrorPool.Count - 1 - i].Id;

        var moves = new List<(BmsNote Note, string TargetLaneId)>(_selectedNotes.Count);
        foreach (var note in _selectedNotes)
        {
            if (laneMap.TryGetValue(note.LaneId, out var targetLane) && !string.Equals(note.LaneId, targetLane, StringComparison.OrdinalIgnoreCase))
                moves.Add((note, targetLane));
        }

        if (moves.Count == 0)
            return;

        var occupied = new OccupiedSlots(Chart.Notes.Count);
        foreach (var note in Chart.Notes)
        {
            if (!_selectedNotes.Contains(note))
                occupied.Add(note.LaneId, note.Measure, note.Position, note.BranchId);
        }

        foreach (var (note, targetLane) in moves)
        {
            if (occupied.IsTaken(targetLane, note.Measure, note.Position, note.BranchId))
            {
                DocumentNotice = "반전 대상 자리에 다른 노트가 있어 좌우 반전을 중단했습니다.";
                return;
            }
        }

        foreach (var (note, targetLane) in moves)
            note.LaneId = targetLane;

        NotifyNotesChanged($"노트 {moves.Count}개 좌우 반전");
        DocumentNotice = $"노트 {moves.Count}개를 좌우 반전했습니다.";
    }

    [RelayCommand]
    private void QuantizeSelectedNotes()
    {
        if (IsPlaying || _selectedNotes.Count == 0)
            return;

        var split = Math.Max(1, BeatSplit);
        var maxStep = Math.Max(0, (MeasureCount * split) - 1);

        var occupied = new OccupiedSlots(Chart.Notes.Count);
        foreach (var note in Chart.Notes)
        {
            if (!_selectedNotes.Contains(note))
                occupied.Add(note.LaneId, note.Measure, note.Position, note.BranchId);
        }

        var moves = new List<(BmsNote Note, int Measure, double Position)>();
        var skipped = 0;

        foreach (var note in SortByTimeStable(_selectedNotes.ToArray()))
        {
            var step = Math.Clamp((int)Math.Round((note.Measure + note.Position) * split), 0, maxStep);
            var targetMeasure = step / split;
            var targetPosition = (double)(step % split) / split;

            if (note.Measure == targetMeasure && Math.Abs(note.Position - targetPosition) < 1e-9)
            {
                occupied.Add(note.LaneId, note.Measure, note.Position, note.BranchId);
                continue;
            }

            if (occupied.IsTaken(note.LaneId, targetMeasure, targetPosition, note.BranchId))
            {
                occupied.Add(note.LaneId, note.Measure, note.Position, note.BranchId);
                skipped++;
                continue;
            }

            occupied.Add(note.LaneId, targetMeasure, targetPosition, note.BranchId);
            moves.Add((note, targetMeasure, targetPosition));
        }

        if (moves.Count > 0)
        {
            foreach (var (note, measure, position) in moves)
            {
                note.Measure = measure;
                note.Position = position;
            }

            NotifyNotesChanged($"노트 {moves.Count}개 격자 정렬");
        }

        if (skipped > 0)
            DocumentNotice = $"노트 {moves.Count}개를 1/{split} 격자로 정렬했습니다 (겹침 {skipped}개 유지).";
        else if (moves.Count > 0)
            DocumentNotice = $"노트 {moves.Count}개를 1/{split} 격자로 정렬했습니다.";
    }

    private static BmsNote[] SortByTimeStable(BmsNote[] notes)
    {
        Array.Sort(notes, static (a, b) =>
        {
            var m = a.Measure.CompareTo(b.Measure);
            if (m != 0) return m;
            var p = a.Position.CompareTo(b.Position);
            if (p != 0) return p;
            return string.Compare(a.LaneId, b.LaneId, StringComparison.OrdinalIgnoreCase);
        });
        return notes;
    }
}
