using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.ViewModels;

public sealed partial class MainWindowViewModel
{
    private IReadOnlyList<BmsNote>? _notesCache;
    public IReadOnlyList<BmsNote> Notes => _notesCache ??= Chart.Notes.ToArray();

    private readonly HashSet<BmsNote> _selectedNotes = new();
    private IReadOnlyList<BmsNote> _selectedNotesCache = Array.Empty<BmsNote>();
    public IReadOnlyList<BmsNote> SelectedNotes => _selectedNotesCache;

    // 시각 순으로 정렬한 노트와 각 노트의 재생 시각(초).
    // 재생 중 "지금 울릴 노트"를 이진 탐색할 때 매 프레임 SecondsAt 를 다시 풀지 않도록 캐시한다.
    // 노트나 타임라인(BPM 변화)이 바뀔 때 함께 비운다.
    private BmsNote[]? _sortedNotesCache;
    private double[]? _sortedNoteSecondsCache;

    private BmsNote[] GetSortedNotes()
    {
        if (_sortedNotesCache is not null)
            return _sortedNotesCache;

        var copy = Chart.Notes.ToArray();
        Array.Sort(copy, static (a, b) =>
        {
            var m = a.Measure.CompareTo(b.Measure);
            return m != 0 ? m : a.Position.CompareTo(b.Position);
        });
        _sortedNotesCache = copy;
        return copy;
    }

    private (BmsNote[] Notes, double[] Seconds) GetSortedNotesWithSeconds()
    {
        var notes = GetSortedNotes();
        if (_sortedNoteSecondsCache is { } cached && cached.Length == notes.Length)
            return (notes, cached);

        var timeline = Timeline;
        var seconds = new double[notes.Length];
        for (var i = 0; i < notes.Length; i++)
            seconds[i] = timeline.SecondsAt(notes[i].Measure + notes[i].Position);

        _sortedNoteSecondsCache = seconds;
        return (notes, seconds);
    }

    // 노트가 바뀌었다고 알린다. 화면 갱신과 정렬 캐시 무효화가 늘 짝이어야 해서 한곳에 모은다.
    //
    // label 은 되돌리기 메뉴에 "되돌리기 (노트 삭제)" 로 보이는 이름이다.
    private void NotifyNotesChanged(string label = "편집")
    {
        _sortedNotesCache = null;
        _sortedNoteSecondsCache = null;
        _notesCache = Chart.Notes.ToArray();
        _noteIndexCache = null;
        MarkDirty();

        // 모든 편집 경로가 여기를 지난다. 홀드 짝과 되돌리기 기록도 여기서 한 번에 처리한다.
        // (삭제·이동·키음 교체·복제 어느 것이든 짝을 깨고, 되돌릴 거리가 된다)
        if (_isNoteEditBatchActive)
            _batchEditCount++;
        else
            RecordHistory(label);
        RecomputeHolds();
        UpdateNotesPastAudio();
        OnPropertyChanged(nameof(Notes));
    }

    private void NotifySelectionChanged()
    {
        _selectedNotesCache = _selectedNotes.ToArray();

        // 선택은 되돌리기 칸을 쌓지 않지만, 지금 칸이 들고 있는 선택은 따라가야 한다.
        // 그래야 되돌렸을 때 "지우기 직전에 고른 것"이 돌아온다.
        TrackSelectionForHistory();
        OnPropertyChanged(nameof(SelectedNotes));
    }

    [RelayCommand]
    private void SelectNotes(NoteSelectionArgs args)
    {
        if (!args.Additive)
        {
            if (SyncHoldPairEditing && HoldLinks.Count > 0 && args.Notes.Count > 0)
            {
                var expanded = new HashSet<BmsNote>(args.Notes);
                foreach (var note in args.Notes)
                {
                    foreach (var partner in GetHoldPartners(note))
                        expanded.Add(partner);
                }
                SetNoteSelection(expanded);
                return;
            }

            SetNoteSelection(args.Notes);
            return;
        }

        // 이미 고른 것에 더한다. 이미 들어 있는 것을 다시 고르면 빼서, 잘못 잡은 것을 되돌릴 수 있다.
        foreach (var note in args.Notes)
        {
            var toggledIn = _selectedNotes.Add(note);
            if (!toggledIn)
                _selectedNotes.Remove(note);

            if (SyncHoldPairEditing && HoldLinks.Count > 0)
            {
                foreach (var partner in GetHoldPartners(note))
                {
                    if (toggledIn)
                        _selectedNotes.Add(partner);
                    else
                        _selectedNotes.Remove(partner);
                }
            }
        }

        NotifySelectionChanged();
    }

    // 격자 밖(검색/삭제/교체 창, 통계 창 등)에서 선택 집합을 통째로 교체한다.
    // source 는 격자가 강조 색을 고르는 데만 쓴다. 선택 자체의 의미는 같다.
    public void SetNoteSelection(IEnumerable<BmsNote> notes, NoteSelectionSource source = NoteSelectionSource.Grid)
    {
        _selectedNotes.Clear();
        foreach (var note in notes)
        {
            _selectedNotes.Add(note);
        }
        NotifySelectionChanged();

        // 격자 밖에서 고른 선택은 화면 밖에 있기 쉽다. 거기로 스크롤해 준다.
        if (source != NoteSelectionSource.Grid)
            RequestScrollToSelection();
    }

    // 선택한 자리로 격자를 스크롤해 달라고 뷰에 알린다. 0~1 비율로 넘긴다.
    //
    // 통계 창에서 키음 번호를 눌러도, 검색 창에서 조건 선택을 해도, 그 노트들이
    // 지금 보이는 구간 밖에 있으면 **화면에서는 아무 일도 안 일어난 것처럼 보인다.**
    // 선택은 됐는데 어디가 선택됐는지 알 길이 없어서 기능이 없는 줄 알게 된다.
    public event Action<double>? ScrollToRatioRequested;

    private void RequestScrollToSelection()
    {
        if (_selectedNotes.Count == 0)
            return;

        // 여러 개를 골랐으면 가장 앞선 노트를 기준으로 삼는다.
        var first = _selectedNotes.MinBy(n => n.Measure + n.Position);
        if (first is null)
            return;

        var measurePosition = first.Measure + first.Position;

        var ratio = OggDurationSeconds > 0
            ? Timeline.SecondsAt(measurePosition) / OggDurationSeconds
            : measurePosition / Math.Max(1, MeasureCount);

        ScrollToRatioRequested?.Invoke(Math.Clamp(ratio, 0, 1));
    }

    [RelayCommand]
    public void ClearNoteSelection() => SetNoteSelection(Array.Empty<BmsNote>());

    // 선택 여부와 관계없이 지정한 노트들을 지우고, 실제로 지워진 개수를 돌려준다.
    public int DeleteNotes(IReadOnlyList<BmsNote> notes)
    {
        if (notes.Count == 0) return 0;

        // 하나씩 Remove 하면 지울 노트마다 목록 전체를 훑는다. 일괄 삭제가 수천 개일 때 그대로 드러난다.
        var targets = new HashSet<BmsNote>(notes);
        var removed = Chart.Notes.RemoveAll(targets.Contains);
        _selectedNotes.ExceptWith(targets);

        if (removed > 0)
        {
            NotifyNotesChanged("노트 삭제");
            NotifySelectionChanged();
        }

        return removed;
    }

    // 지정한 노트들을 마디 단위로 옮긴 자리에 복제한다.
    //
    // 이미 노트가 있는 자리와 마디 범위 밖은 건너뛴다. 겹쳐 두면 저장할 때
    // BmsWriter 가 같은 슬롯을 덮어써서 한쪽이 조용히 사라지므로 아예 만들지 않는다.
    // 만든 노트를 선택 상태로 두어 결과를 바로 확인하고 이어서 손볼 수 있게 한다.
    public NoteCopyResult CopyNotesByMeasureOffset(IReadOnlyList<BmsNote> notes, int measureOffset)
    {
        if (notes.Count == 0 || measureOffset == 0)
            return new NoteCopyResult(0, 0, 0);

        // 원본뿐 아니라 이번에 새로 만든 것까지 함께 봐야 복제본끼리 겹치는 것도 막힌다.
        var occupied = new OccupiedSlots(Chart.Notes.Count);
        foreach (var existing in Chart.Notes)
            occupied.Add(existing.LaneId, existing.Measure, existing.Position, existing.BranchId);

        var created = new List<BmsNote>();
        var blocked = 0;
        var outOfRange = 0;

        foreach (var note in notes)
        {
            var targetMeasure = note.Measure + measureOffset;
            if (targetMeasure < 0 || targetMeasure >= MeasureCount)
            {
                outOfRange++;
                continue;
            }

            if (occupied.IsTaken(note.LaneId, targetMeasure, note.Position, note.BranchId))
            {
                blocked++;
                continue;
            }

            occupied.Add(note.LaneId, targetMeasure, note.Position, note.BranchId);

            created.Add(new BmsNote
            {
                Measure = targetMeasure,
                LaneId = note.LaneId,
                Position = note.Position,
                WavKey = note.WavKey,
                Type = note.Type,
                BranchId = note.BranchId,
            });
        }

        if (created.Count > 0)
        {
            Chart.Notes.AddRange(created);

            // 기록을 먼저 한다. 선택을 먼저 바꾸면 "복제 전" 칸의 선택이 덮여서,
            // 되돌렸을 때 원래 고른 노트가 아니라 빈 선택이 돌아온다.
            NotifyNotesChanged("마디 복제");
            SetNoteSelection(created, NoteSelectionSource.Search);
        }

        return new NoteCopyResult(created.Count, blocked, outOfRange);
    }

    // 노트가 이미 있는 자리 모음. 이동·복제가 겹치는 자리를 만들지 않으려고 쓴다.
    //
    // 서로 다른 갈래(#IF 1 과 #IF 2)의 노트는 한 판에 같이 나오지 않으므로 같은 자리에 있어도 겹친 것이 아니다.
    // 예전에는 갈래를 보지 않아서, 두 갈래가 같은 자리를 쓰는 차트에서는 이동이 조용히 거부됐다.
    // 블록 밖 노트(0)는 어느 갈래와도 같이 나오므로 겹친 것으로 본다.
    private sealed class OccupiedSlots(int capacity)
    {
        private readonly Dictionary<(string Lane, int Measure, long Slot), HashSet<int>> _branches = new(capacity);

        public void Add(string laneId, int measure, double position, int branchId)
        {
            var key = ToSlotKey(laneId, measure, position);
            if (!_branches.TryGetValue(key, out var branches))
                _branches[key] = branches = new HashSet<int>(1);

            branches.Add(branchId);
        }

        public bool IsTaken(string laneId, int measure, double position, int branchId) =>
            _branches.TryGetValue(ToSlotKey(laneId, measure, position), out var branches)
            && (branchId == 0 || branches.Contains(0) || branches.Contains(branchId));

        // 마디 내 위치를 0.0001 단위로 끊어 슬롯 키를 만든다.
        // BMS 위치는 최대 1/1920(≈0.00052) 간격이라 서로 다른 자리가 같은 칸에 들어가지 않고,
        // double 오차로 미세하게 다른 같은 자리는 하나로 묶인다.
        private static (string, int, long) ToSlotKey(string laneId, int measure, double position) =>
            (laneId, measure, (long)Math.Round(position * 10000));
    }

    // 지정한 노트들의 키음 번호를 한꺼번에 바꾸고, 실제로 바뀐 개수를 돌려준다.
    public int ReplaceWavKey(IReadOnlyList<BmsNote> notes, string wavKey)
    {
        if (notes.Count == 0 || string.IsNullOrWhiteSpace(wavKey)) return 0;

        // 확인 창 대기 사이에 Undo/Redo/열기 등으로 문서가 바뀌었으면 구 노트를 건드리지 않는다.
        HashSet<BmsNote>? currentNotes = notes.Count > 4 ? new HashSet<BmsNote>(Chart.Notes) : null;

        var changed = 0;
        foreach (var note in notes)
        {
            var belongs = currentNotes is not null ? currentNotes.Contains(note) : Chart.Notes.Contains(note);
            if (!belongs || note.WavKey == wavKey) continue;

            note.WavKey = wavKey;
            changed++;
        }

        if (changed > 0)
            NotifyNotesChanged("키음 교체");

        return changed;
    }

    [RelayCommand]
    private void DeleteSelectedNotes()
    {
        if (_selectedNotes.Count == 0) return;

        if (SyncHoldPairEditing && HoldLinks.Count > 0)
        {
            var expanded = new HashSet<BmsNote>(_selectedNotes);
            foreach (var note in _selectedNotes)
            {
                foreach (var partner in GetHoldPartners(note))
                    expanded.Add(partner);
            }
            DeleteNotes(expanded.ToArray());
            return;
        }

        // 바로 옆에 있는 DeleteNotes 가 같은 일을 한다. 루프를 두 벌 두면 한쪽만 고치게 된다.
        DeleteNotes(SelectedNotes);
    }

    // 선택한 노트를 통째로 옮긴다. **하나라도 못 가면 아무것도 옮기지 않는다.**
    //
    // 예전에는 노트마다 따로 판단해서, 앞이 막히면 막힌 것만 제자리에 남고 나머지는
    // 움직였다. 선택의 상대 간격이 무너져서 패턴 모양이 깨졌다(6번). 게다가
    // 자리 검사가 선택된 노트를 통째로 제외해서, 남은 노트 위로 겹쳐 올라갈 수도 있었다.
    // 겹치면 저장할 때 BmsWriter 가 같은 슬롯을 덮어써 한쪽이 조용히 사라진다(5번).
    [RelayCommand]
    private void MoveSelectedNotes(NoteMoveDirection direction)
    {
        if (_selectedNotes.Count == 0) return;

        var split = Math.Max(1, BeatSplit);
        var lanes = Chart.Lanes;

        // "수직위치 고정"이 켜져 있으면 시간 위치는 건드리지 않는다. 레인만 옮긴다.
        // (세로 뷰에서 세로축이 곧 시간축이라 체크박스 이름이 이렇게 붙어 있다)
        if (LockVerticalPosition && direction is NoteMoveDirection.TimeForward or NoteMoveDirection.TimeBackward)
            return;

        // 1단계: 옮길 자리를 전부 미리 구한다. 하나라도 못 구하면 그만둔다.
        var moves = new List<(BmsNote Note, int Measure, double Position, string LaneId)>(_selectedNotes.Count);

        foreach (var note in _selectedNotes)
        {
            var target = direction switch
            {
                NoteMoveDirection.TimeForward => OffsetInTime(note, 1, split),
                NoteMoveDirection.TimeBackward => OffsetInTime(note, -1, split),
                NoteMoveDirection.LanePrevious => OffsetInLane(note, -1, lanes),
                NoteMoveDirection.LaneNext => OffsetInLane(note, 1, lanes),
                _ => null,
            };

            if (target is not { } t)
                return;

            moves.Add((note, t.Measure, t.Position, t.LaneId));
        }

        // 2단계: 선택 밖의 노트와 부딪히는지 확인한다.
        //
        // 옮긴 것끼리는 보지 않는다. 전부 같은 만큼 움직이므로 새로 겹칠 수 없고, 겹쳤다면 파일에서부터 겹쳐 있던 것이다
        // (같은 채널 줄이 두 번 나오는 차트). 예전에는 그런 노트가 하나라도 섞이면 방향키가 아무 반응이 없었다.
        var occupied = new OccupiedSlots(Chart.Notes.Count);
        foreach (var note in Chart.Notes)
        {
            if (!_selectedNotes.Contains(note))
                occupied.Add(note.LaneId, note.Measure, note.Position, note.BranchId);
        }

        foreach (var move in moves)
        {
            if (occupied.IsTaken(move.LaneId, move.Measure, move.Position, move.Note.BranchId))
                return;
        }

        // 3단계: 확인이 끝났으니 한꺼번에 옮긴다.
        foreach (var (note, measure, position, laneId) in moves)
        {
            note.Measure = measure;
            note.Position = position;
            note.LaneId = laneId;
        }

        NotifyNotesChanged("노트 이동");
    }

    // 노트를 시간축으로 격자 한 칸만큼 **옮긴다.** 격자에 붙이지 않는다.
    //
    // 예전에는 Math.Round((Measure + Position) * split) 으로 위치를 다시 계산해서,
    // 현재 격자로 표현할 수 없는 노트는 옮기는 순간 자리가 바뀌었다.
    // 12분할로 찍은 3잇단음을 16분할 상태에서 건드리면 잇단음이 뭉개졌다.
    private (int Measure, double Position, string LaneId)? OffsetInTime(BmsNote note, int steps, int split)
    {
        var total = note.Measure + note.Position + ((double)steps / split);
        if (total < -PositionEpsilon)
            return null;
        if (total < 0)
            total = 0;

        // 부동소수 오차로 마디 경계에서 한 칸 밀리지 않도록 여유를 두고 자른다.
        var measure = (int)Math.Floor(total + PositionEpsilon);
        var position = total - measure;
        if (position < PositionEpsilon)
            position = 0.0;

        if (measure < 0 || measure >= MeasureCount)
            return null;

        return (measure, position, note.LaneId);
    }

    private static (int Measure, double Position, string LaneId)? OffsetInLane(
        BmsNote note, int steps, IReadOnlyList<LaneDefinition> lanes)
    {
        var currentIndex = -1;
        for (var i = 0; i < lanes.Count; i++)
        {
            if (lanes[i].Id == note.LaneId)
            {
                currentIndex = i;
                break;
            }
        }

        if (currentIndex == -1)
            return null;

        var newIndex = currentIndex + steps;
        if (newIndex < 0 || newIndex >= lanes.Count)
            return null;

        return (note.Measure, note.Position, lanes[newIndex].Id);
    }

    // 마디 내 위치를 같은 자리로 볼 허용오차. OccupiedSlots 의 1/10000 눈금과 짝이다.
    private const double PositionEpsilon = 0.0001;

    [RelayCommand]
    private void PlaceNote(NotePlacementArgs args) => PlaceNoteCore(args, recordHistory: !_isNoteEditBatchActive);

    private bool PlaceNoteCore(NotePlacementArgs args, bool recordHistory)
    {
        if (IsPlaying)
        {
            StopPlaybackAtCurrentPosition();
            return false;
        }

        if (SelectedWavItem is null) return false;
        if (args.Measure < 0 || args.Measure > BmsParser.MaxMeasureNumber) return false;

        var wavKey = SelectedWavItem.Key;

        // P4: 홀드 2클릭 배치 모드
        if (IsHoldPlacementMode)
        {
            if (_pendingHoldHead is { } pendingHead && Chart.Notes.Contains(pendingHead))
            {
                var headPos = pendingHead.Measure + pendingHead.Position;
                var tailPos = args.Measure + args.Position;
                var sameLane = string.Equals(pendingHead.LaneId, args.LaneId, StringComparison.OrdinalIgnoreCase);

                if (!sameLane && !AllowsGlobalHoldScope(pendingHead.WavKey))
                {
                    DocumentNotice = "홀드 끝은 시작과 같은 레인에 찍어 주세요 (Esc: 취소).";
                    return false;
                }

                if (tailPos <= headPos + PositionEpsilon)
                {
                    DocumentNotice = "홀드 끝은 시작보다 뒤쪽에 찍어 주세요 (Esc: 취소).";
                    return false;
                }

                if (FindMatchingTailWavKey(pendingHead.WavKey) is { } tailKey)
                {
                    var placedTail = PlaceSingleNote(args, tailKey, recordHistory);
                    _pendingHoldHead = null;
                    if (placedTail is not null)
                        DocumentNotice = "홀드 쌍을 배치했습니다.";
                    return placedTail is not null;
                }

                _pendingHoldHead = null;
                DocumentNotice = "짝이 되는 홀드 끝(#WAV) 키음을 찾을 수 없습니다.";
                return false;
            }

            if (FindMatchingTailWavKey(wavKey) is not null)
            {
                var placedHead = PlaceSingleNote(args, wavKey, recordHistory);
                if (placedHead is not null)
                {
                    _pendingHoldHead = placedHead;
                    DocumentNotice = "홀드 끝 위치를 클릭하세요 (Esc: 취소).";
                }
                return placedHead is not null;
            }
        }

        return PlaceSingleNote(args, wavKey, recordHistory) is not null;
    }

    private BmsNote? PlaceSingleNote(NotePlacementArgs args, string wavKey, bool recordHistory)
    {
        var existing = Chart.Notes.Find(n =>
            n.Measure == args.Measure &&
            n.LaneId == args.LaneId &&
            Math.Abs(n.Position - args.Position) < PositionEpsilon);

        if (existing is not null)
        {
            // 같은 칸을 같은 키음으로 다시 찍은 것은 편집이 아니다. 소리만 들려준다.
            if (string.Equals(existing.WavKey, wavKey, StringComparison.OrdinalIgnoreCase))
            {
                PlayWavSound(wavKey);
                return existing;
            }

            existing.WavKey = wavKey;
            PlayWavSound(wavKey);
            NotifyNotesWithOptionalHistory("노트 키음 변경", recordHistory);
            return existing;
        }

        var note = new BmsNote
        {
            Measure = args.Measure,
            LaneId = args.LaneId,
            Position = args.Position,
            WavKey = wavKey,
            Type = NoteType.Normal
        };
        Chart.Notes.Add(note);

        PlayWavSound(wavKey);
        NotifyNotesWithOptionalHistory("노트 배치", recordHistory);
        return note;
    }

    private void NotifyNotesWithOptionalHistory(string label, bool recordHistory)
    {
        if (recordHistory || _isNoteEditBatchActive)
        {
            NotifyNotesChanged(label);
            return;
        }

        var prevBatch = _isNoteEditBatchActive;
        _isNoteEditBatchActive = true;
        try
        {
            NotifyNotesChanged(label);
        }
        finally
        {
            _isNoteEditBatchActive = prevBatch;
        }
    }

    // 우클릭한 자리에서 가장 가까운 노트 하나를 지운다.
    //
    // 예전에는 허용오차가 0.005 로 고정이었다. 배치 허용오차(0.0001)의 50배라
    // 192분할처럼 촘촘하게 찍어두면 엉뚱한 옆 노트가 지워졌다. 게다가 Find 는
    // "가장 가까운"이 아니라 "처음 찾은" 것을 골라서 어느 게 지워질지 예측할 수 없었다.
    [RelayCommand]
    private void RemoveNote(NotePlacementArgs args) => RemoveNoteCore(args, recordHistory: !_isNoteEditBatchActive);

    private bool RemoveNoteCore(NotePlacementArgs args, bool recordHistory)
    {
        if (IsPlaying)
        {
            StopPlaybackAtCurrentPosition();
            return false;
        }

        // 격자 한 칸의 절반. 격자로 표현 못 하는 자리(잇단음)의 노트도 집을 수 있으면서,
        // 옆 칸까지 넘어가지는 않는 폭이다.
        var tolerance = Math.Max(PositionEpsilon, 0.5 / Math.Max(1, BeatSplit));

        BmsNote? nearest = null;
        var nearestDistance = double.MaxValue;

        foreach (var note in Chart.Notes)
        {
            if (note.Measure != args.Measure || note.LaneId != args.LaneId)
                continue;

            var distance = Math.Abs(note.Position - args.Position);
            if (distance > tolerance || distance >= nearestDistance)
                continue;

            nearest = note;
            nearestDistance = distance;
        }

        if (nearest is null)
            return false;

        if (ReferenceEquals(_pendingHoldHead, nearest))
            _pendingHoldHead = null;

        if (SyncHoldPairEditing && HoldLinks.Count > 0)
        {
            var partners = GetHoldPartners(nearest);
            if (partners.Count > 0)
            {
                var toRemove = new HashSet<BmsNote>(partners) { nearest };
                Chart.Notes.RemoveAll(toRemove.Contains);
                _selectedNotes.ExceptWith(toRemove);
                NotifyNotesWithOptionalHistory($"홀드 쌍 {toRemove.Count}개 삭제", recordHistory);
                NotifySelectionChanged();
                return true;
            }
        }

        Chart.Notes.Remove(nearest);
        _selectedNotes.Remove(nearest);
        NotifyNotesWithOptionalHistory("노트 삭제", recordHistory);
        NotifySelectionChanged();
        return true;
    }
}
