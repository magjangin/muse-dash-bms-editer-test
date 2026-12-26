using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using bms_editer.Models;
using bms_editer.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace bms_editer.ViewModels;

// 검색/삭제/교체 창의 "열" 목록 한 칸. (레인 1개 = 토글 버튼 1개)
public sealed partial class LaneFilterItem : ObservableObject
{
    public string LaneId { get; }
    public string Header { get; }

    [ObservableProperty] private bool _isIncluded = true;

    public LaneFilterItem(LaneDefinition lane)
    {
        LaneId = lane.Id;
        Header = lane.Header;
    }
}

// 구간 씬 바꾸기에서 고르는 씬 한 칸.
public sealed record SceneChoice(int Number)
{
    public override string ToString() => $"{Number}번 씬";
}

// 속도 바꾸기에서 고르는 속도 한 칸.
public sealed record SpeedChoice(int Number)
{
    public override string ToString() => $"속도 {Number}";
}

// 조건에 맞는 노트를 한 번에 찾아 선택/삭제하거나 키음 번호를 바꾸는 창의 상태 모델.
//
// 대상 노트 필터는 세 그룹(선택 상태 / 노트 종류 / 표시 여부)으로 나뉘며,
// 노트는 각 그룹에서 최소 하나씩 일치해야 결과에 포함된다.
// 그룹 안의 두 항목을 모두 끄면 그 그룹은 아무것도 통과시키지 않는다.
public sealed partial class NoteSearchViewModel : OwnerObservingViewModel
{
    // BmsParser가 2자리/3자리 키음 배치를 모두 지원하므로,
    // 이 차트가 실제로 쓰는 자릿수에 맞춰 번호 범위의 기본값과 최댓값을 정한다.
    //
    // **매번 다시 본다.** 예전에는 창을 만들 때 한 번 정하고 굳혀서, 창을 띄워둔 채
    // 3자리 차트를 열면 번호 범위가 2자리에 머물러 3자리 키음을 아예 찾을 수 없었다.
    private int KeyWidth => Owner.WavKeyWidth;

    private int MaxKeyValue => WavKey.MaxValue(KeyWidth);

    public NoteSearchViewModel(MainWindowViewModel owner) : base(owner)
    {
        foreach (var lane in owner.Chart.Lanes)
        {
            Lanes.Add(new LaneFilterItem(lane));
        }

        _wavKeyFrom = ToBase36(1);
        _wavKeyTo = new string('Z', KeyWidth);
        _replacementWavKey = ToBase36(1);

        SceneChoices = BuildSceneChoices();
        _targetScene = SceneChoices[0];
        _targetSpeed = SpeedChoices[0];
    }

    private IReadOnlyList<SceneChoice> BuildSceneChoices()
    {
        // 게임에 있는 씬에, 이 차트의 키음 표에 있는 씬을 더한다.
        var scenes = new SortedSet<int>(SceneUid.KnownScenes);
        foreach (var wav in Owner.WavList)
        {
            if (SceneUid.SceneOf(SceneWavResolver.TextOf(wav)) is { } zz
                && int.TryParse(zz, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedScene))
                scenes.Add(parsedScene);
        }

        return scenes.Select(n => new SceneChoice(n)).ToArray();
    }

    protected override void OnOwnerPropertyChanged(string? propertyName)
    {
        if (propertyName is nameof(MainWindowViewModel.Notes) or nameof(MainWindowViewModel.HoldLinks))
        {
            OnPropertyChanged(nameof(AreNoteTypeFiltersUsable));
            OnPropertyChanged(nameof(NoteTypeFilterHint));
            SyncWavKeyToWidth();
        }
    }

    // 번호 범위 끝이 "전부"(ZZ / ZZZ)였다면 차트 자릿수가 바뀌어도 "전부"로 남게 한다.
    private void SyncWavKeyToWidth()
    {
        if (WavKeyTo == "ZZ" && KeyWidth == 3)
            WavKeyTo = "ZZZ";
        else if (WavKeyTo == "ZZZ" && KeyWidth == 2)
            WavKeyTo = "ZZ";
    }

    protected override void OnWavListChanged()
    {
        var previousNumber = TargetScene?.Number;
        SceneChoices = BuildSceneChoices();
        OnPropertyChanged(nameof(SceneChoices));
        TargetScene = SceneChoices.FirstOrDefault(c => c.Number == previousNumber) ?? SceneChoices.FirstOrDefault();
        SyncWavKeyToWidth();
    }

    public ObservableCollection<LaneFilterItem> Lanes { get; } = new();

    // "롱"·"숨기기" 필터를 쓸 수 있는지.
    //
    // BmsParser 는 건반 채널 노트를 Normal 로 두지만, 뮤즈 대시 프로파일의 홀드·샌드백 짝
    // (Owner.HoldLinks / Owner.IsHoldNote)이 잡히면 롱노트 필터로 거를 수 있다.
    public bool AreNoteTypeFiltersUsable =>
        Owner.HoldLinks.Count > 0 || Owner.Chart.Notes.Any(n => n.Type != NoteType.Normal);

    public string NoteTypeFilterHint => AreNoteTypeFiltersUsable
        ? "노트 종류(일반 / 홀드·샌드백 롱노트)로 거릅니다"
        : "차트에 홀드·샌드백 짝이나 특수 노트가 없어 잠겨 있습니다";

    // 대상 노트 - 선택 상태
    [ObservableProperty] private bool _includeSelected = true;
    [ObservableProperty] private bool _includeUnselected = true;

    // 대상 노트 - 노트 종류
    [ObservableProperty] private bool _includeNormal = true;
    [ObservableProperty] private bool _includeLong = true;

    // 대상 노트 - 표시 여부
    [ObservableProperty] private bool _includeHidden = true;
    [ObservableProperty] private bool _includeVisible = true;

    [ObservableProperty] private int _measureFrom;
    [ObservableProperty] private int _measureTo = 9999;

    [ObservableProperty] private string _wavKeyFrom = string.Empty;
    [ObservableProperty] private string _wavKeyTo = string.Empty;

    [ObservableProperty] private string _replacementWavKey = string.Empty;

    // 복사할 때 옮길 마디 수. 음수면 앞쪽으로 복사한다.
    [ObservableProperty] private int _copyMeasureOffset = 1;

    // 구간 씬 바꾸기
    public IReadOnlyList<SceneChoice> SceneChoices { get; private set; }

    [ObservableProperty] private SceneChoice? _targetScene;
    [ObservableProperty] private bool _addSceneStartToggle = true;
    [ObservableProperty] private bool _addSceneReturnToggle = true;

    // 노트 속도 바꾸기
    public IReadOnlyList<SpeedChoice> SpeedChoices { get; } = NoteSpeed.Choices.Select(n => new SpeedChoice(n)).ToArray();

    [ObservableProperty] private SpeedChoice? _targetSpeed;

    [ObservableProperty] private string _statusMessage = "조건을 정한 뒤 아래 작업 버튼을 누르세요.";

    // 번호 범위를 읽을 수 없으면 그 이유. 비워 둔 칸은 "제한 없음"이라 잘못이 아니다.
    //
    // 예전에는 읽을 수 없는 글자가 들어 있으면 그쪽 끝을 조용히 열어 뒀다. 한글 입력 상태로 잘못 친 한 글자 때문에
    // [삭제]·[번호 바꾸기]·[씬 바꾸기]가 고르려던 몇 개가 아니라 차트 전체에 걸렸다.
    private string? KeyRangeError
    {
        get
        {
            foreach (var text in new[] { WavKeyFrom, WavKeyTo })
            {
                if (!string.IsNullOrWhiteSpace(text) && !TryParseBase36(text, out _))
                    return $"번호 범위의 '{text.Trim()}' 을(를) 읽을 수 없습니다. {ToBase36(1)} ~ {new string('Z', KeyWidth)} 로 적거나 비워 두세요.";
            }

            return null;
        }
    }

    private bool ReportKeyRangeError()
    {
        if (KeyRangeError is not { } error)
            return false;

        StatusMessage = error;
        return true;
    }

    // 조건에 맞는 노트를 차트 순서 그대로 모아 돌려준다. 번호 범위를 읽을 수 없으면 아무것도 맞지 않는다.
    public IReadOnlyList<BmsNote> FindMatches()
    {
        var laneIds = Lanes
            .Where(lane => lane.IsIncluded)
            .Select(lane => lane.LaneId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (laneIds.Count == 0 || KeyRangeError is not null)
            return Array.Empty<BmsNote>();

        var measureLow = Math.Min(MeasureFrom, MeasureTo);
        var measureHigh = Math.Max(MeasureFrom, MeasureTo);

        // 번호 범위는 base-36 값으로 비교한다. 비워 두면 그쪽 끝을 열어 둔다.
        var keyLow = TryParseBase36(WavKeyFrom, out var parsedLow) ? parsedLow : 0;
        var keyHigh = TryParseBase36(WavKeyTo, out var parsedHigh) ? parsedHigh : MaxKeyValue;
        if (keyLow > keyHigh)
            (keyLow, keyHigh) = (keyHigh, keyLow);

        var selected = new HashSet<BmsNote>(Owner.SelectedNotes);
        var matches = new List<BmsNote>();

        foreach (var note in Owner.Chart.Notes)
        {
            if (!laneIds.Contains(note.LaneId))
                continue;

            if (note.Measure < measureLow || note.Measure > measureHigh)
                continue;

            if (!TryParseBase36(note.WavKey, out var noteKey) || noteKey < keyLow || noteKey > keyHigh)
                continue;

            var isSelected = selected.Contains(note);
            if (!(isSelected ? IncludeSelected : IncludeUnselected))
                continue;

            var isLong = Owner.IsHoldNote(note) || note.Type is NoteType.LongStart or NoteType.LongEnd;
            if (!(isLong ? IncludeLong : IncludeNormal))
                continue;

            var isHidden = note.Type == NoteType.Invisible;
            if (!(isHidden ? IncludeHidden : IncludeVisible))
                continue;

            matches.Add(note);
        }

        return matches;
    }

    [RelayCommand]
    private void SelectMatches()
    {
        if (ReportKeyRangeError())
            return;

        var matches = FindMatches();
        Owner.SetNoteSelection(matches, NoteSelectionSource.Search);
        StatusMessage = matches.Count == 0
            ? "조건에 맞는 노트가 없습니다."
            : $"{matches.Count}개를 선택했습니다.";
    }

    [RelayCommand]
    private async Task DeleteMatchesAsync()
    {
        if (ReportKeyRangeError())
            return;

        var matches = FindMatches();
        if (!await ConfirmBulkAsync(matches.Count, "지웁니다"))
        {
            if (IsDisposed) return;
            StatusMessage = "지우지 않았습니다.";
            return;
        }
        if (IsDisposed) return;

        var removed = Owner.DeleteNotes(matches);
        StatusMessage = removed == 0
            ? "조건에 맞는 노트가 없습니다."
            : $"{removed}개를 삭제했습니다.";
    }

    // 조건에 맞는 노트를 지정한 마디 수만큼 옮긴 자리에 복제한다.
    // 후렴 패턴을 뒤쪽 마디로 옮겨 붙일 때 쓴다.
    [RelayCommand]
    private void CopyMatches()
    {
        if (CopyMeasureOffset == 0)
        {
            StatusMessage = "옮길 마디 수가 0이면 제자리라 복사할 수 없습니다.";
            return;
        }

        if (ReportKeyRangeError())
            return;

        var matches = FindMatches();
        if (matches.Count == 0)
        {
            StatusMessage = "조건에 맞는 노트가 없습니다.";
            return;
        }

        var result = Owner.CopyNotesByMeasureOffset(matches, CopyMeasureOffset);

        var skipped = new List<string>();
        if (result.Blocked > 0)
            skipped.Add($"이미 노트가 있는 자리 {result.Blocked}개");
        if (result.OutOfRange > 0)
            skipped.Add($"마디 범위 밖 {result.OutOfRange}개");

        var tail = skipped.Count > 0 ? $" (건너뜀: {string.Join(", ", skipped)})" : string.Empty;
        var direction = CopyMeasureOffset > 0 ? "뒤" : "앞";
        var distance = Math.Abs(CopyMeasureOffset);

        StatusMessage = result.Copied == 0
            ? $"복사된 노트가 없습니다.{tail}"
            : $"{result.Copied}개를 {distance}마디 {direction}로 복사하고 선택했습니다.{tail}";
    }

    [RelayCommand]
    private void ClearSelection()
    {
        Owner.ClearNoteSelection();
        StatusMessage = "선택을 해제했습니다.";
    }

    [RelayCommand]
    private async Task ReplaceWavKeyAsync()
    {
        if (!TryParseBase36(ReplacementWavKey, out var parsed) || parsed == 0 || parsed > MaxKeyValue)
        {
            StatusMessage = $"바꿀 번호는 {ToBase36(1)} ~ {new string('Z', KeyWidth)} 사이여야 합니다.";
            return;
        }

        if (ReportKeyRangeError())
            return;

        var normalizedKey = ToBase36(parsed);
        var matches = FindMatches();
        if (!await ConfirmBulkAsync(matches.Count, $"#{normalizedKey} 로 바꿉니다"))
        {
            if (IsDisposed) return;
            StatusMessage = "바꾸지 않았습니다.";
            return;
        }
        if (IsDisposed) return;

        var changed = Owner.ReplaceWavKey(matches, normalizedKey);
        ReplacementWavKey = normalizedKey;

        if (matches.Count == 0)
        {
            StatusMessage = "조건에 맞는 노트가 없습니다.";
            return;
        }

        var unregistered = Owner.Chart.WavTable.ContainsKey(normalizedKey)
            ? string.Empty
            : $" (경고: #WAV{normalizedKey}가 등록돼 있지 않습니다)";

        StatusMessage = changed == 0
            ? $"{matches.Count}개가 이미 {normalizedKey}입니다.{unregistered}"
            : $"{changed}개를 {normalizedKey}(으)로 바꿨습니다.{unregistered}";
    }

    // 마디 범위 안의 노트를 고른 씬의 같은 노트로 바꾸고, 구간 시작에 씬 전환 노트를 둔다.
    // 다른 조건(열·번호 범위·선택 상태)도 그대로 적용된다.
    [RelayCommand]
    private void ConvertScene()
    {
        if (TargetScene is not { } scene)
        {
            StatusMessage = "바꿀 씬을 고르세요.";
            return;
        }

        if (ReportKeyRangeError())
            return;

        var result = Owner.ConvertSectionToScene(
            FindMatches(), MeasureFrom, MeasureTo, scene.Number, AddSceneStartToggle, AddSceneReturnToggle);
        StatusMessage = DescribeSceneConvert(result, scene);
    }

    // 조건에 맞는 노트를 고른 속도의 같은 노트(UID 끝 두 자리만 다른 키음)로 바꾼다.
    [RelayCommand]
    private void ConvertSpeed()
    {
        if (TargetSpeed is not { } speed)
        {
            StatusMessage = "바꿀 속도를 고르세요.";
            return;
        }

        if (ReportKeyRangeError())
            return;

        var matches = FindMatches();
        if (matches.Count == 0)
        {
            StatusMessage = "조건에 맞는 노트가 없습니다.";
            return;
        }

        StatusMessage = DescribeSpeedConvert(Owner.ConvertNotesToSpeed(matches, speed.Number), speed);
    }

    private static string DescribeSpeedConvert(SpeedConvertResult result, SpeedChoice speed)
    {
        var lines = new List<string>();

        var head = result.Converted > 0
            ? $"노트 {result.Converted}개를 {speed}(으)로 바꿨습니다."
            : $"{speed}(으)로 바꾼 노트가 없습니다.";
        if (result.AlreadyTarget > 0)
            head += $" (이미 {speed} {result.AlreadyTarget}개)";
        if (result.NoSpeed > 0)
            head += $" (속도가 없는 노트 {result.NoSpeed}개는 그대로)";
        lines.Add(head);

        if (result.CreatedWavs > 0)
        {
            var missing = result.MissingFiles > 0
                ? $" 그중 {result.MissingFiles}개는 파일이 없어 미리듣기에서 소리가 안 납니다(게임은 파일명만 읽습니다)."
                : "";
            lines.Add($"키음 표에 없던 #WAV {result.CreatedWavs}개를 새로 적었습니다.{missing}");
        }

        if (result.UnresolvedNotes > 0)
        {
            var names = string.Join(", ", result.UnresolvedNames.Take(3));
            var more = result.UnresolvedNames.Count > 3 ? $" 외 {result.UnresolvedNames.Count - 3}종" : "";
            lines.Add($"⚠ 키음을 만들지 못해 그대로 둔 노트 {result.UnresolvedNotes}개: {names}{more}");
        }

        return string.Join("\n", lines);
    }

    private static string DescribeSceneConvert(SceneConvertResult result, SceneChoice scene)
    {
        var lines = new List<string>();

        var head = result.Converted > 0
            ? $"노트 {result.Converted}개를 {scene}으로 바꿨습니다."
            : $"{scene}으로 바꾼 노트가 없습니다.";
        if (result.AlreadyTarget > 0)
            head += $" (이미 {scene} {result.AlreadyTarget}개)";
        lines.Add(head);

        if (result.StartToggle is { } start)
            lines.Add($"씬 전환: {start}");
        if (result.ReturnToggle is { } back)
            lines.Add($"되돌림: {back}");

        if (result.CreatedWavs > 0)
        {
            var missing = result.MissingFiles > 0
                ? $" 그중 {result.MissingFiles}개는 파일이 없어 미리듣기에서 소리가 안 납니다(게임은 파일명만 읽습니다)."
                : "";
            lines.Add($"키음 표에 없던 #WAV {result.CreatedWavs}개를 새로 적었습니다.{missing}");
        }

        if (result.UnresolvedNotes > 0)
        {
            var names = string.Join(", ", result.UnresolvedNames.Take(3));
            var more = result.UnresolvedNames.Count > 3 ? $" 외 {result.UnresolvedNames.Count - 3}종" : "";
            lines.Add($"⚠ {scene}의 같은 키음을 못 찾아 그대로 둔 노트 {result.UnresolvedNotes}개: {names}{more}");
        }

        if (result.TogglesInside > 0)
            lines.Add($"⚠ 구간 안에 다른 씬 전환 노트가 {result.TogglesInside}개 있습니다. 그 자리부터는 그 씬 배경이 됩니다.");

        foreach (var warning in result.Warnings)
            lines.Add("⚠ " + warning);

        return string.Join("\n", lines);
    }

    [RelayCommand]
    private void IncludeAllLanes() => SetAllLanes(true);

    [RelayCommand]
    private void ExcludeAllLanes() => SetAllLanes(false);

    [RelayCommand]
    private void InvertLanes()
    {
        foreach (var lane in Lanes)
        {
            lane.IsIncluded = !lane.IsIncluded;
        }
    }

    private void SetAllLanes(bool isIncluded)
    {
        foreach (var lane in Lanes)
        {
            lane.IsIncluded = isIncluded;
        }
    }

    // base-36 키 변환 규칙은 Services/WavKey 한 곳에 있다.
    private static bool TryParseBase36(string? text, out int value) => WavKey.TryParse(text, out value);

    // 차트가 쓰는 자릿수(2자리 또는 3자리)에 맞춰 키 문자열을 만든다.
    private string ToBase36(int value) => WavKey.Format(value, KeyWidth);
}
