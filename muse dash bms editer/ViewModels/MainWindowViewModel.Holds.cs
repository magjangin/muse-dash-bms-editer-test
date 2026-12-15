using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using bms_editer.Models;
using bms_editer.Services.Holds;

namespace bms_editer.ViewModels;

// 홀드·샌드백 짝 읽기.
//
// 이 에디터는 뮤즈 대시 전용이라 게임을 고르는 자리를 두지 않는다. 프로파일은 exe 안의
// muse_dash.json 하나로 고정한다. 여러 게임을 다루는 쪽(bms editer)은 콤보박스와
// #BMSEDITER_PROFILE 헤더로 프로파일을 고르지만, 여기서 그 헤더를 쓰면 열었다 저장만 해도
// 원본에 없던 줄이 붙는다. 저장 결과가 바이트까지 같아야 한다는 약속을 깨지 않으려고 뺐다.
//
// 결과(HoldResult)는 Chart.Notes 를 건드리지 않는 파생 정보다. 편집마다 통째로 다시 만든다.
public sealed partial class MainWindowViewModel
{
    // 프로파일을 못 읽으면 홀드가 하나도 안 잡힌다. 그 상태를 화면에 말해 주려고 이유를 들고 있는다.
    private static readonly GameProfile HoldProfile =
        GameProfileCatalog.Default.Find("muse_dash") ?? GameProfile.None;

    public HoldPairingResult HoldResult { get; private set; } = HoldPairingResult.Empty;

    public IReadOnlyList<HoldLink> HoldLinks => HoldResult.Links;

    public IReadOnlyList<HoldDiagnostic> HoldDiagnostics => HoldResult.Diagnostics;

    public bool HasHoldDiagnostics => HoldResult.Diagnostics.Count > 0;

    // 격자에 경고 테두리를 칠 노트. 오류 수준만 칠한다. 주의까지 칠하면 경고가 풍경이 된다.
    public IReadOnlyList<BmsNote> HoldProblemNotes { get; private set; } = Array.Empty<BmsNote>();

    public string HoldSummaryText { get; private set; } = "";

    // 짝이 맞은 노트. 검색·통계에서 "롱"을 노트 종류가 아니라 짝으로 판정할 때 쓴다.
    private HashSet<BmsNote> _holdNotes = new();

    public bool IsHoldNote(BmsNote note) => _holdNotes.Contains(note);

    // 켜면 홀드 한쪽을 선택·삭제할 때 짝지어진 다른 쪽 노트도 함께 처리한다.
    [ObservableProperty] private bool _syncHoldPairEditing;

    // P4: 홀드 시작 키음으로 1클릭(시작) → 2클릭(끝)을 찍으면 짝 끝 키음을 자동 배치한다.
    [ObservableProperty] private bool _isHoldPlacementMode;

    private BmsNote? _pendingHoldHead;

    partial void OnIsHoldPlacementModeChanged(bool value)
    {
        if (!value)
            _pendingHoldHead = null;
    }

    internal void CancelPendingHoldPlacement()
    {
        if (_pendingHoldHead is null)
            return;

        _pendingHoldHead = null;
        DocumentNotice = "홀드 2클릭 배치를 취소했습니다.";
    }

    internal IReadOnlyList<BmsNote> GetHoldPartners(BmsNote note)
    {
        if (HoldLinks.Count == 0)
            return Array.Empty<BmsNote>();

        List<BmsNote>? partners = null;
        foreach (var link in HoldLinks)
        {
            if (ReferenceEquals(link.Head, note))
                (partners ??= new List<BmsNote>(1)).Add(link.Tail);
            else if (ReferenceEquals(link.Tail, note))
                (partners ??= new List<BmsNote>(1)).Add(link.Head);
        }

        return partners is null ? Array.Empty<BmsNote>() : partners;
    }

    [RelayCommand]
    private void ExpandSelectionToHoldPartners()
    {
        if (_selectedNotes.Count == 0 || HoldLinks.Count == 0)
            return;

        var added = 0;
        foreach (var note in _selectedNotes.ToArray())
        {
            foreach (var partner in GetHoldPartners(note))
            {
                if (_selectedNotes.Add(partner))
                    added++;
            }
        }

        if (added > 0)
        {
            NotifySelectionChanged();
            DocumentNotice = $"홀드 짝 노트 {added}개를 선택에 추가했습니다.";
        }
    }

    // 시작 키음에 대응하는 홀드 끝 키음을 프로파일 규칙(muse_dash.json)에서 찾는다(P4).
    internal string? FindMatchingTailWavKey(string headWavKey)
    {
        var profile = HoldProfile;
        if (profile.IsNone || string.IsNullOrEmpty(headWavKey))
            return null;

        var texts = BuildWavTexts();
        var probeHead = new BmsNote { WavKey = headWavKey };

        foreach (var rule in profile.HoldRules)
        {
            if (rule.Role.Type == HoldRoleSource.KeyValue)
            {
                var normalizedHead = HoldRoleClassifier.NormalizeKey(headWavKey);
                var idx = -1;
                for (var i = 0; i < rule.Role.HeadKeys.Count; i++)
                {
                    if (string.Equals(HoldRoleClassifier.NormalizeKey(rule.Role.HeadKeys[i]), normalizedHead, StringComparison.OrdinalIgnoreCase))
                    {
                        idx = i;
                        break;
                    }
                }
                if (idx < 0)
                    continue;

                if (idx < rule.Role.TailKeys.Count)
                {
                    var candidate = HoldRoleClassifier.NormalizeKey(rule.Role.TailKeys[idx]);
                    var match = WavList.FirstOrDefault(w => string.Equals(HoldRoleClassifier.NormalizeKey(w.Key), candidate, StringComparison.OrdinalIgnoreCase));
                    if (match is not null)
                        return match.Key;
                }

                foreach (var tailKey in rule.Role.TailKeys)
                {
                    var candidate = HoldRoleClassifier.NormalizeKey(tailKey);
                    var match = WavList.FirstOrDefault(w => string.Equals(HoldRoleClassifier.NormalizeKey(w.Key), candidate, StringComparison.OrdinalIgnoreCase));
                    if (match is not null)
                        return match.Key;
                }
            }
            else if (rule.Role.Type == HoldRoleSource.FileNameKeyword)
            {
                var (role, _) = HoldRoleClassifier.Classify(profile, rule, probeHead, texts);
                if (role != HoldRole.Head)
                    continue;

                foreach (var item in WavList)
                {
                    var (candidateRole, _) = HoldRoleClassifier.Classify(profile, rule, new BmsNote { WavKey = item.Key }, texts);
                    if (candidateRole == HoldRole.Tail)
                        return item.Key;
                }
            }
            else if (rule.Role.Type is HoldRoleSource.FileNameUid or HoldRoleSource.FileNameBase)
            {
                var (role, label) = HoldRoleClassifier.Classify(profile, rule, probeHead, texts);
                if (role != HoldRole.Member || label == HoldRole.Tail)
                    continue;

                // 파일명에서 시작 라벨을 끝 라벨로 바꾼 것과 일치하는 키음을 최우선으로 찾는다.
                var headName = texts.TryGetValue(headWavKey, out var headText)
                    ? HoldRoleClassifier.FileNameWithoutExtension(headText)
                    : string.Empty;

                string? firstTailKey = null;
                foreach (var item in WavList)
                {
                    var (candRole, candLabel) = HoldRoleClassifier.Classify(profile, rule, new BmsNote { WavKey = item.Key }, texts);
                    if (candRole != HoldRole.Member || candLabel != HoldRole.Tail)
                        continue;

                    firstTailKey ??= item.Key;

                    if (headName.Length > 0 && texts.TryGetValue(item.Key, out var candText))
                    {
                        var candName = HoldRoleClassifier.FileNameWithoutExtension(candText);
                        if (IsMatchingHeadTailName(headName, candName, rule.Role.HeadLabels, rule.Role.TailLabels))
                            return item.Key;
                    }
                }

                if (firstTailKey is not null)
                    return firstTailKey;

                // Alternate 정책(뮤즈 대시)은 같은 종류의 키음이 두 번 나오면 짝이 되므로 끝 라벨 파일이 없어도 같은 키음으로 닫을 수 있다.
                if (rule.Policy == HoldPairingPolicy.Alternate)
                    return headWavKey;
            }
        }

        return null;
    }

    private static bool IsMatchingHeadTailName(
        string headName,
        string tailName,
        IReadOnlyList<string> headLabels,
        IReadOnlyList<string> tailLabels)
    {
        foreach (var hl in headLabels)
        {
            if (string.IsNullOrEmpty(hl) || !headName.Contains(hl, StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var tl in tailLabels)
            {
                if (string.IsNullOrEmpty(tl))
                    continue;

                var expected = headName.Replace(hl, tl, StringComparison.OrdinalIgnoreCase);
                if (string.Equals(expected, tailName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }

        return false;
    }

    internal bool AllowsGlobalHoldScope(string headWavKey)
    {
        var profile = HoldProfile;
        if (profile.IsNone || string.IsNullOrEmpty(headWavKey))
            return false;

        var texts = BuildWavTexts();
        var probeHead = new BmsNote { WavKey = headWavKey };
        foreach (var rule in profile.HoldRules)
        {
            var (role, label) = HoldRoleClassifier.Classify(profile, rule, probeHead, texts);
            if (role == HoldRole.Head || (role == HoldRole.Member && label != HoldRole.Tail))
                return rule.Scope == HoldScope.AllChannels;
        }

        return false;
    }

    // 검사기 목록에서 고른 항목. 고르면 그 노트를 선택해 격자를 그 자리로 옮긴다.
    [ObservableProperty] private HoldDiagnostic? _selectedHoldDiagnostic;

    partial void OnSelectedHoldDiagnosticChanged(HoldDiagnostic? value)
    {
        if (value is not null && Chart.Notes.Contains(value.Note))
            SetNoteSelection(new[] { value.Note }, NoteSelectionSource.Search);
    }

    // 모든 편집 경로가 NotifyNotesChanged 를 지나므로 짝도 거기서 한 번에 다시 읽는다.
    // 부분 갱신은 캐시가 어긋나는 버그를 부르고, 실측 규모(수백 노트)에서는 전체 재계산이
    // 눈에 띄지 않는다.
    private void RecomputeHolds()
    {
        var result = HoldPairingEngine.Pair(Chart.Notes, BuildWavTexts(), HoldProfile);

        HoldResult = result;
        var holdNotes = new HashSet<BmsNote>(result.Links.Count * 2);
        foreach (var link in result.Links)
        {
            holdNotes.Add(link.Head);
            holdNotes.Add(link.Tail);
        }
        _holdNotes = holdNotes;
        HoldProblemNotes = result.Diagnostics
            .Where(d => d.Severity == HoldDiagnosticSeverity.Error)
            .Select(d => d.Note)
            .Distinct()
            .ToArray();
        HoldSummaryText = BuildHoldSummary(result);

        OnPropertyChanged(nameof(HoldResult));
        OnPropertyChanged(nameof(HoldLinks));
        OnPropertyChanged(nameof(HoldDiagnostics));
        OnPropertyChanged(nameof(HasHoldDiagnostics));
        OnPropertyChanged(nameof(HoldProblemNotes));
        OnPropertyChanged(nameof(HoldSummaryText));
    }

    private static string BuildHoldSummary(HoldPairingResult result)
    {
        if (HoldProfile.IsNone)
            return "⚠️ 홀드 규칙(muse_dash 프로파일)을 읽지 못했습니다. 짝을 읽지 않습니다.";

        var errors = result.Diagnostics.Count(d => d.Severity == HoldDiagnosticSeverity.Error);
        var warnings = result.Diagnostics.Count - errors;

        var text = $"홀드 짝 {result.Links.Count}개";
        text += errors > 0 ? $" · 🔴 문제 {errors}" : " · 문제 없음";
        if (warnings > 0)
            text += $" · 🟡 주의 {warnings}";

        return text;
    }

    // 키 -> #WAV 에 적힌 글자 그대로. 뮤즈 대시는 파일명 앞 6자리 UID 로 종류를 가리는데,
    // 폴더가 붙은 채로 적혀 있어서(`10번 씬 wav폴더\000201_하트 지상.wav`) 원문을 넘기고
    // 폴더를 떼는 일은 규칙 쪽(HoldRoleClassifier)에 맡긴다.
    // WavList 가 바뀔 때만 InvalidateWavSnapshot() 에서 비운다.
    private IReadOnlyDictionary<string, string>? _wavTextsCache;

    private IReadOnlyDictionary<string, string> BuildWavTexts()
    {
        if (_wavTextsCache is { } cached)
            return cached;

        var texts = new Dictionary<string, string>(WavList.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var item in WavList)
            texts[item.Key] = string.IsNullOrEmpty(item.SourceText) ? item.FileName : item.SourceText;

        return _wavTextsCache = texts;
    }
}
