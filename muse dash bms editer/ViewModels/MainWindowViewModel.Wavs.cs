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
    public BulkObservableCollection<BmsWavItem> WavList { get; } = new();
    [ObservableProperty] private BmsWavItem? _selectedWavItem;

    partial void OnSelectedWavItemChanged(BmsWavItem? value) => TrackSelectionForHistory();

    // 노트 그림. 키음 표가 바뀔 때만 다시 만든다. 그림 폴더(note_icons)가 없으면 비어 있고,
    // 그때 격자는 예전처럼 단색으로 그린다.
    private NoteIconCatalog _noteIconCatalog = new(NoteIconCatalog.DefaultFolder, NoteIconImporter.UserFolder);
    private IReadOnlyDictionary<string, NoteIcon> _noteIcons = new Dictionary<string, NoteIcon>();
    public IReadOnlyDictionary<string, NoteIcon> NoteIcons => _noteIcons;

    // "노트 그림 가져오기" 뒤에 호출한다. 이미 읽어 둔 그림을 버리고 폴더에서 다시 읽는다.
    public void ReloadNoteIcons()
    {
        if (_disposed)
            return;

        // 지금 화면에 걸린 그림을 먼저 닫으면, 새 그림이 올 때까지의 렌더가 닫힌 비트맵을 집는다.
        _retiredNoteIconCatalogs.Add(_noteIconCatalog);
        _noteIconCatalog = new NoteIconCatalog(NoteIconCatalog.DefaultFolder, NoteIconImporter.UserFolder);
        RefreshNoteIcons();
    }

    private readonly List<NoteIconCatalog> _retiredNoteIconCatalogs = new();
    private int _noteIconGeneration;

    // 그림 읽기는 UI 스레드 밖에서 한다.
    //
    // 처음 여는 차트는 키음마다 PNG 를 풀고 그림자를 걷어 내는 일을 수백 번 해야 한다.
    // 예전에는 차트를 여는 그 자리에서 다 했고, 끝날 때까지 창이 멈췄다.
    // 그림이 오기 전까지 노트는 단색으로 그려지다가 준비되는 대로 그림으로 바뀐다.
    private async void RefreshNoteIcons()
    {
        if (_disposed)
            return;

        var generation = ++_noteIconGeneration;
        var catalog = _noteIconCatalog;
        var table = Chart.WavTable.ToArray();

        IReadOnlyDictionary<string, NoteIcon> icons;
        try
        {
            icons = await Task.Run(() => catalog.Build(table));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"노트 그림 읽기 실패: {ex.Message}");
            if (generation == _noteIconGeneration && !_disposed)
                DisposeRetiredNoteIconCatalogs();
            return;
        }

        // 그사이 키음 표가 또 바뀌었거나 창이 닫혔다.
        if (generation != _noteIconGeneration || _disposed)
            return;

        _noteIcons = icons;
        OnPropertyChanged(nameof(NoteIcons));
        var toDispose = _retiredNoteIconCatalogs.ToArray();
        _retiredNoteIconCatalogs.Clear();
        if (toDispose.Length == 0)
            return;

        if (Avalonia.Application.Current is not null)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(
                () => DisposeNoteIconCatalogBatch(toDispose),
                Avalonia.Threading.DispatcherPriority.Background);
        }
        else
        {
            DisposeNoteIconCatalogBatch(toDispose);
        }
    }

    private void DisposeRetiredNoteIconCatalogs()
    {
        var toDispose = _retiredNoteIconCatalogs.ToArray();
        _retiredNoteIconCatalogs.Clear();
        DisposeNoteIconCatalogBatch(toDispose);
    }

    private static void DisposeNoteIconCatalogBatch(NoteIconCatalog[] batch)
    {
        foreach (var retired in batch)
            retired.Dispose();
    }

    // 씬/속도 바꾸기에서 새로 만든 #WAV 정의를 중간 히스토리 없이 한 번에 넣는다.
    // 뒤이어 부르는 NotifyNotesChanged 가 노트 변경과 새 #WAV 정의를 한 묶음으로 기록한다.
    private void AddCreatedWavsWithoutIntermediateHistory(IReadOnlyList<BmsWavItem> created)
    {
        if (created.Count == 0)
            return;

        var wasRestoring = _isRestoringHistory;
        var wasSuppressed = _suppressWavCollectionSideEffects;
        _isRestoringHistory = true;
        _suppressWavCollectionSideEffects = true;
        try
        {
            foreach (var wav in created)
                Chart.WavTable[wav.Key] = wav.FilePath;

            WavList.AddRange(created);
        }
        finally
        {
            _suppressWavCollectionSideEffects = wasSuppressed;
            _isRestoringHistory = wasRestoring;
        }

        InvalidateWavSnapshot();
        RefreshNoteIcons();
    }

    // 이 차트가 쓰는 키 자릿수. 규칙은 WavKey 한 곳에 있고, 검색 창과 컨트롤 패널도
    // 번호 범위의 최댓값을 여기서 받아 간다.
    public int WavKeyWidth => WavKey.WidthOf(Chart);

    // 비어 있는 다음 키음 번호. **차트가 쓰는 자릿수에 맞춰서** 만든다.
    //
    // 예전에는 항상 2자리만 만들었다. 기존 키가 전부 3자리인 차트에서는 2자리 "01" 이
    // "비어 있는" 키로 보이는데, 저장할 때 BmsWriter 가 폭을 3으로 맞추면서 "001" 이 되어
    // 기존 001번 키음을 조용히 덮어썼다. 001을 쓰던 노트가 전부 다른 소리로 바뀌었다.
    private string GetNextWavKey(ref int startValue, int width, int limit, HashSet<string> conditionalKeys)
    {
        // 00 / 000 은 "빈 자리"를 뜻하므로 1부터 시작한다.
        for (; startValue <= limit; startValue++)
        {
            var key = WavKey.Format(startValue, width);
            if (!Chart.WavTable.ContainsKey(key) && !conditionalKeys.Contains(key))
            {
                startValue++;
                return key;
            }
        }

        throw new InvalidOperationException("WAV 키 한도를 초과했습니다.");
    }

    // 여러 키음 파일을 한 묶음으로 넣는다. 1개씩 Add 할 때마다 히스토리 스냅샷·홀드 재계산·
    // 노트 그림 백그라운드 빌드·팔레트 필터 재집계가 반복되는 병목을 피하기 위함이다.
    // 중단되면 추가된 개수만 돌려주고 LastErrorMessage 에 사유를 남긴다.
    public int AddWavs(IEnumerable<string> filePaths)
    {
        LastErrorMessage = null;
        var width = WavKeyWidth;
        var limit = WavKey.MaxValue(width);
        var nextKeyValue = 1;
        var added = new List<BmsWavItem>();

        // 목록에서 지운 키음이라도 조건 블록 안에 정의 줄이 남아 있으면 그 번호는 쓰지 않는다.
        // 새 키음이 그 번호를 쓰면 갈래 안에서는 옛 소리로 되돌아간다.
        var conditionalKeys = Chart.PreservedLines
            .Where(raw => raw.Wav is not null)
            .Select(raw => raw.Wav!.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<string>? addedPaths = null;

        try
        {
            foreach (var filePath in filePaths)
            {
                if (!File.Exists(filePath))
                {
                    LastErrorMessage = "파일을 찾을 수 없습니다.";
                    break;
                }

                var key = GetNextWavKey(ref nextKeyValue, width, limit, conditionalKeys);
                Chart.WavTable[key] = filePath;
                added.Add(new BmsWavItem { Key = key, FilePath = filePath });
                addedPaths ??= new List<string>();
                addedPaths.Add(filePath);
            }
        }
        catch (Exception ex)
        {
            LastErrorMessage = ex.Message;
            System.Diagnostics.Debug.WriteLine($"WAV 추가 실패: {ex.Message}");
        }

        if (added.Count > 0)
        {
            _keySoundPlayer.PreloadAsync(addedPaths!);
            WavList.AddRange(added);
            SelectedWavItem = added[^1];
            TrackSelectionForHistory();
        }

        return added.Count;
    }

    // 실패하면 false. 예전에는 예외를 삼켜서 [키음 추가]가 조용히 아무 일도 안 했다.
    public bool AddWav(string filePath) => AddWavs(new[] { filePath }) > 0;

    // 이 번호를 쓰는 노트 개수.
    public int CountNotesUsingWavKey(string key) =>
        Chart.Notes.Count(n => string.Equals(n.WavKey, key, StringComparison.OrdinalIgnoreCase));

    // 키음을 지운다. 그 번호를 쓰는 노트가 있으면 먼저 확인을 받는다.
    //
    // 예전에는 테이블에서만 지우고 노트는 그대로 뒀다. 남은 노트는 소리가 나지 않는
    // 유령 노트가 되고, 저장하면 #WAV 정의가 없는 번호를 가리키는 파일이 나온다.
    // 게다가 새 키음을 추가하면 비어 있는 그 번호가 다시 쓰여서,
    // 유령 노트들이 갑자기 엉뚱한 소리를 내기 시작한다.
    [RelayCommand]
    private async Task RemoveWavAsync()
    {
        if (SelectedWavItem is not { } target) return;

        var key = target.Key;
        var usedBy = CountNotesUsingWavKey(key);

        if (usedBy > 0)
        {
            if (ConfirmAsync is not { } confirm)
                return;

            var proceed = await confirm(
                $"#WAV{key} 를 쓰는 노트가 {usedBy}개 있습니다.\n\n" +
                "지우면 그 노트들은 소리가 나지 않는 유령 노트가 됩니다.\n" +
                "나중에 키음을 추가하면 이 번호가 다시 쓰여서, 그 노트들이 엉뚱한 소리를 내게 됩니다.\n\n" +
                "그래도 지울까요?");

            if (!proceed)
                return;
        }

        if (!WavList.Contains(target))
            return;

        BmsWavItem? remainingSameKey = null;
        foreach (var item in WavList)
        {
            if (!ReferenceEquals(item, target) && string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
                remainingSameKey = item;
        }

        if (remainingSameKey is not null)
            Chart.WavTable[key] = remainingSameKey.FilePath;
        else
            Chart.WavTable.Remove(key);

        WavList.Remove(target);
        if (ReferenceEquals(SelectedWavItem, target))
            SelectedWavItem = null;
    }
}
