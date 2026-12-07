using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.Services.Downmix;
using bms_editer.Services.Holds;
using bms_editer.ViewModels;
using SkiaSharp;
using Xunit;

namespace bms_editer.Tests;

// v0.2.4 2차 심층 전수 감사·병목 해결·안정성 강화 회귀 테스트. 모두 임시 폴더에서만 돈다.
public sealed class AuditV024Tests : IDisposable
{
    private readonly string _tempDir;

    public AuditV024Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "bms-audit024-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch
        {
        }
    }

    private string WriteBms(string name, string content, Encoding? encoding = null)
    {
        var path = Path.Combine(_tempDir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, encoding ?? new UTF8Encoding(false));
        return path;
    }

    // ── 1. 2/3자리 혼용 #WAV 키 충돌 방지 (SceneSwap / Downmix / BmsWriter) ─────────

    [Fact]
    public void MixedWidthWavKeys_SceneSwapDownmixAndWriter_DoNotCollide()
    {
        // SceneWavResolver: 2자리 "01" 과 3자리 "100" 혼용 시 새 키 "001" 할당 금지
        var wavs = new[]
        {
            new BmsWavItem { Key = "01", FilePath = Path.Combine(_tempDir, "011001_일반.wav"), SourceText = "011001_일반.wav" },
            new BmsWavItem { Key = "100", FilePath = Path.Combine(_tempDir, "011004_공중.wav"), SourceText = "011004_공중.wav" },
        };
        var resolver = new SceneWavResolver(wavs, new[] { "01", "100" }, keyWidth: 3, _tempDir, _ => true);
        var outcome = resolver.ResolveNote("01", "02", out var newKey);
        Assert.Equal(SceneKeyOutcome.Converted, outcome);
        Assert.NotNull(newKey);
        Assert.NotEqual("001", newKey);

        // MuseDashKeyResolver: "01" 점유 시 "001" 건너뜀
        var table = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "bgm.wav",
            ["100"] = "fx.wav",
        };
        var defs = MuseDashKeyResolver.CreateDefinitions(table, keyWidth: 3, out var failure, speed: 1);
        Assert.NotNull(defs);
        Assert.Equal(string.Empty, failure);
        Assert.DoesNotContain("001", new[] { defs!.GroundNormal, defs.AirNormal, defs.GroundHoldStart, defs.GroundHoldEnd, defs.AirHoldStart, defs.AirHoldEnd });

        // BmsWriter: "01" 과 "001" 이 공존할 때 중복 #WAV001 줄이 두 번 나오지 않는다.
        var chart = new BmsChart();
        chart.Notes.Add(new BmsNote { Measure = 1, LaneId = "13", Position = 0.0, WavKey = "01", Type = NoteType.Normal });
        chart.Notes.Add(new BmsNote { Measure = 1, LaneId = "14", Position = 0.5, WavKey = "100", Type = NoteType.Normal });
        var writeItems = new[]
        {
            new BmsWavItem { Key = "01", FilePath = Path.Combine(_tempDir, "old.wav"), SourceText = "old.wav" },
            new BmsWavItem { Key = "001", FilePath = Path.Combine(_tempDir, "new.wav"), SourceText = "new.wav" },
            new BmsWavItem { Key = "100", FilePath = Path.Combine(_tempDir, "air.wav"), SourceText = "air.wav" },
        };
        var outPath = Path.Combine(_tempDir, "mixed_out.bms");
        var writtenText = BmsWriter.Write(chart, "T", "A", "G", 120.0, 0, 2, "", writeItems, outPath);

        var wav001Lines = writtenText.Split(["\r\n", "\n"], StringSplitOptions.None)
            .Where(l => l.StartsWith("#WAV001 ", StringComparison.OrdinalIgnoreCase)).ToArray();
        Assert.Single(wav001Lines);
        Assert.Contains("new.wav", wav001Lines[0]);
    }

    // ── 2. ChartTimeline 변속 차트 순차 조회 일관성 ──────────────────────────────

    [Fact]
    public void ChartTimeline_VariableBpmSequentialAscendingQueries_MatchExactSeconds()
    {
        var chart = new BmsChart();
        chart.Header.Bpm = 120.0; // 1마디 = 2초
        chart.BpmChanges.Add(new BpmChange(1, 0.0, 240.0)); // 마디 1부터 1초
        chart.MeasureLengths[2] = 0.5; // 마디 2 = 0.5초

        var timeline = ChartTimeline.FromChart(chart, 120.0);
        // 0..300마디 오름차순 순차 조회 (기하급수적 스냅샷 확장 경로)
        for (var m = 0; m <= 300; m++)
        {
            var sec = timeline.SecondsAt(m);
            Assert.True(double.IsFinite(sec));
        }

        Assert.Equal(0.0, timeline.SecondsAt(0), precision: 6);
        Assert.Equal(2.0, timeline.SecondsAt(1), precision: 6);
        Assert.Equal(3.0, timeline.SecondsAt(2), precision: 6);
        Assert.Equal(3.5, timeline.SecondsAt(3), precision: 6);
        Assert.Equal(300.5, timeline.SecondsAt(300), precision: 6);
    }

    // ── 3. BmsParser: #IF 내 비-# 주석 보존 + Shift_JIS 직접 경로 디코딩 ──────────

    [Fact]
    public void BmsParser_PreservesCommentLinesInsideIfBlocks_AndDecodesShiftJisDirectMedia()
    {
        var sjis = Encoding.GetEncoding(932);
        var wavName = "テスト.wav";
        File.WriteAllBytes(Path.Combine(_tempDir, wavName), Array.Empty<byte>());

        var content =
            "#TITLE テスト曲\r\n" +
            "#BPM 120\r\n" +
            $"#WAV01 {wavName}\r\n" +
            "#IF 1\r\n" +
            "*-- branch separator comment --\r\n" +
            "#00113:01\r\n" +
            "#ENDIF\r\n";

        var path = WriteBms("sjis_if.bms", content, sjis);
        var parsed = BmsParser.Parse(path);

        Assert.Equal(932, parsed.Encoding.CodePage);
        var commentLine = parsed.Chart.PreservedLines.Single(l => l.Text == "*-- branch separator comment --");
        Assert.True(commentLine.Measure >= 0);
        Assert.True(commentLine.BranchId > 0);
        Assert.True(commentLine.IsData);

        var savedPath = Path.Combine(_tempDir, "sjis_if_saved.bms");
        var savedText = BmsWriter.Write(parsed.Chart, "T", "A", "G", 120.0, 0, 2, "", parsed.WavItems, savedPath);
        var savedLines = savedText.Split(["\r\n", "\n"], StringSplitOptions.None);
        var ifIdx = Array.FindIndex(savedLines, l => l == "#IF 1");
        var commentIdx = Array.FindIndex(savedLines, l => l == "*-- branch separator comment --");
        var endIfIdx = Array.FindIndex(savedLines, l => l == "#ENDIF");
        Assert.InRange(commentIdx, ifIdx + 1, endIfIdx - 1);
    }

    // ── 4. Program.IsChartFile 검증 ───────────────────────────────────────────────

    [Fact]
    public void Program_IsChartFile_ValidatesExtensionAndExistence()
    {
        var bms = WriteBms("chart.bms", "#BPM 120\n");
        var bme = WriteBms("chart.BME", "#BPM 120\n");
        var txt = WriteBms("readme.txt", "hello");
        var missing = Path.Combine(_tempDir, "missing.bms");

        Assert.True(Program.IsChartFile(bms));
        Assert.True(Program.IsChartFile(bme));
        Assert.False(Program.IsChartFile(txt));
        Assert.False(Program.IsChartFile(missing));
    }

    // ── 5. WavDecoder 0샘플 더미 & KeySoundPlayer 믹서/지연 초기화 검증 ─────────────

    [Fact]
    public void WavDecoder_SilentDummyContractAndKeySoundPlayer_WorkCorrectly()
    {
        var emptyWav = Path.Combine(_tempDir, "dummy_silent.wav");
        using (var writer = new BinaryWriter(File.Create(emptyWav)))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)2);
            writer.Write(44100);
            writer.Write(44100 * 4);
            writer.Write((short)4);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(0);
        }

        // 공개 API 는 기존 계약대로 null, 내부 디코더는 유효한 무음 더미로 식별
        Assert.Null(WavDecoder.Decode(emptyWav));
        Assert.Null(WavDecoder.Decode(emptyWav, out var isValidSilent));
        Assert.True(isValidSilent);

        using var player = new KeySoundPlayer();
        var cached = player.GetOrLoad(emptyWav);
        Assert.NotNull(cached);
        Assert.Empty(cached!.Samples);

        // ApplyGainAndClamp 단위 검증 (음소거 / 100% / 50% / 다성 클램핑)
        var mix = new[] { 20000, 20000, -40000, 40000 };
        var output = new short[4];

        KeySoundPlayer.ApplyGainAndClamp(mix, output, 0);
        Assert.Equal(new short[] { 0, 0, 0, 0 }, output);

        KeySoundPlayer.ApplyGainAndClamp(mix, output, 256);
        Assert.Equal(new short[] { 20000, 20000, short.MinValue, short.MaxValue }, output);

        KeySoundPlayer.ApplyGainAndClamp(mix, output, 128);
        Assert.Equal(new short[] { 10000, 10000, -20000, 20000 }, output);
    }

    // ── 6. NoteIconImporter 읽기 전용 보스 타깃 PNG 덮어쓰기 ─────────────────────

    [Fact]
    public void NoteIconImporter_ClearsReadOnlyTargetPngInsteadOfAborting()
    {
        var srcDir = Path.Combine(_tempDir, "icon_src");
        var bossFrameDir = Path.Combine(srcDir, "장면01", "보스", "0101", "프레임", "standby");
        Directory.CreateDirectory(bossFrameDir);
        var framePath = Path.Combine(bossFrameDir, "standby_00.png");

        using (var bmp = new SKBitmap(16, 16))
        using (var canvas = new SKCanvas(bmp))
        {
            canvas.Clear(SKColors.Red);
            using var img = SKImage.FromBitmap(bmp);
            using var data = img.Encode(SKEncodedImageFormat.Png, 100);
            using var fs = File.Create(framePath);
            data.SaveTo(fs);
        }

        var dstDir = Path.Combine(_tempDir, "icon_dst");
        Directory.CreateDirectory(dstDir);
        var readOnlyTarget = Path.Combine(dstDir, "010101.png");
        File.WriteAllBytes(readOnlyTarget, new byte[] { 1, 2, 3 });
        File.SetAttributes(readOnlyTarget, FileAttributes.ReadOnly);

        var result = NoteIconImporter.Import(srcDir, dstDir);
        Assert.Equal(12, result.Written);
        Assert.True(new FileInfo(readOnlyTarget).Length > 10);
    }

    // ── 7. KeyboardChartReader "Muse Dash" 상위 폴더 오탐 방지 ───────────────────

    [Fact]
    public void KeyboardChartReader_DoesNotApplyMuseDashProfileToKeyboardChart()
    {
        var path = WriteBms(
            Path.Combine("Muse Dash", "imports", "song", "chart.bms"),
            "#TITLE 4K\n#BPM 150\n#WAV01 synth_hold.wav\n#WAV02 piano_long.wav\n#00113:0102\n");

        var chart = KeyboardChartReader.Read(path);
        Assert.Equal(2, chart.Notes.Count);
        Assert.All(chart.Notes, n => Assert.Equal(KeyboardNoteKind.Normal, n.Kind));
    }

    // ── 8. GameProfileCatalog null 리스트 요소 방어 ──────────────────────────────

    [Fact]
    public void GameProfileCatalog_StripsNullElementsFromListsWithoutNre()
    {
        var profileDir = Path.Combine(_tempDir, "profiles_null");
        Directory.CreateDirectory(profileDir);
        File.WriteAllText(Path.Combine(profileDir, "custom.json"), """
            {
              "id": "custom_test",
              "displayName": "Custom Test",
              "pathHints": [ null, "custom_game" ],
              "downmix": { "ground": [ null, "11" ], "air": [ "12" ], "alternating": [] },
              "holdRules": [
                {
                  "kind": "Hold",
                  "channels": [ "11" ],
                  "policy": "NearestUnconsumedTail",
                  "role": { "type": "KeyValue", "headKeys": [ null, "02" ], "tailKeys": [ "03" ] }
                }
              ]
            }
            """);

        var catalog = GameProfileCatalog.Load(profileDir);
        Assert.DoesNotContain(catalog.LoadErrors, e => e.Contains("custom.json", StringComparison.OrdinalIgnoreCase));
        var detected = catalog.DetectFromPath(Path.Combine(_tempDir, "custom_game", "hwa2.bms"));
        Assert.NotNull(detected);
        Assert.Equal("custom_test", detected!.Id);
    }

    // ── 9. App.ClearEmergencySave 델리게이트 동등성 해제 ─────────────────────────

    [Fact]
    public void App_ClearEmergencySave_ClearsDistinctDelegateForSameVm()
    {
        using var vm = new MainWindowViewModel();
        App.EmergencySave = vm.EmergencySave;
        Assert.NotNull(App.EmergencySave);

        // 서로 다른 델리게이트 인스턴스를 넘겨도 동일 인스턴스 메서드면 null 로 해제
        App.ClearEmergencySave(vm.EmergencySave);
        Assert.Null(App.EmergencySave);
    }

    // ── 10. 곡 전환 시 MeasureCount 팽창 방지 & Import LastErrorMessage 초기화 ─────

    [Fact]
    public async Task LoadBms_WithClearAudio_PreventsMeasureCountInflation_AndImportResetsStaleError()
    {
        var shortChartPath = WriteBms("short.bms", "#TITLE Short\n#BPM 180\n#WAV01 a.wav\n#01013:01\n");
        var badKeyChart = WriteBms("empty_keys.bms", "#TITLE Empty\n#BPM 120\n#WAV01 a.wav\n");

        using var vm = new MainWindowViewModel();
        vm.OggDurationSeconds = 240.0; // 이전 긴 OGG 가 남아 있던 상황 시뮬레이션

        Assert.True(vm.LoadBms(shortChartPath, clearAudio: true));
        Assert.Equal(0, vm.OggDurationSeconds);
        Assert.Equal(32, vm.MeasureCount);

        // 이전 실패 메시지가 남은 상태에서 ConfirmOverwrite 취소 시 LastErrorMessage 가 남지 않아야 한다.
        Assert.Null(await vm.ImportKeyboardChartAsync(badKeyChart));
        Assert.NotNull(vm.LastErrorMessage);

        var keyChart = WriteBms("good_4k.bms", "#TITLE 4K\n#BPM 140\n#WAV01 a.wav\n#00111:01\n");
        vm.Chart.Notes.Add(new BmsNote { Measure = 0, LaneId = "13", Position = 0.0, WavKey = "01", Type = NoteType.Normal });
        vm.ConfirmAsync = _ => Task.FromResult(false);

        Assert.Null(await vm.ImportKeyboardChartAsync(keyChart));
        Assert.Null(vm.LastErrorMessage);
    }

    // ── 11. 중복 #WAV 삭제 시 남은 동일 키 보존 ─────────────────────────────────

    [Fact]
    public async Task RemoveWavAsync_PreservesWavTableWhenDuplicateKeyRemains()
    {
        using var vm = new MainWindowViewModel();
        var first = new BmsWavItem { Key = "01", FilePath = Path.Combine(_tempDir, "first.wav"), SourceText = "first.wav" };
        var second = new BmsWavItem { Key = "01", FilePath = Path.Combine(_tempDir, "second.wav"), SourceText = "second.wav" };
        vm.WavList.Add(first);
        vm.WavList.Add(second);
        vm.Chart.WavTable["01"] = second.FilePath;
        vm.SelectedWavItem = first;
        vm.ConfirmAsync = _ => Task.FromResult(true);

        await vm.RemoveWavCommand.ExecuteAsync(null);

        Assert.Single(vm.WavList);
        Assert.True(vm.Chart.WavTable.TryGetValue("01", out var remainingPath));
        Assert.Equal(second.FilePath, remainingPath);
    }

    // ── 12. WavPaletteViewModel 보기 전환 알림 & WavTraitFilter 필터링 ────────────

    [Fact]
    public void WavPaletteViewModel_SwitchesModesAndFiltersTraitsCleanly()
    {
        using var owner = new MainWindowViewModel();
        var item1 = new BmsWavItem { Key = "01", FilePath = Path.Combine(_tempDir, "011001_일반 노트1 지상.wav"), SourceText = "011001_일반 노트1 지상.wav" };
        var item2 = new BmsWavItem { Key = "02", FilePath = Path.Combine(_tempDir, "021004_일반 노트2 공중.wav"), SourceText = "021004_일반 노트2 공중.wav" };
        owner.WavList.Add(item1);
        owner.WavList.Add(item2);
        owner.SelectedWavItem = item2;

        using var palette = new WavPaletteViewModel(owner);
        Assert.Empty(palette.ListItems);
        Assert.Equal(2, palette.IconItems.Count);

        var viewModeEvents = 0;
        var selectedEvents = 0;
        palette.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(WavPaletteViewModel.ViewModeIndex))
                viewModeEvents++;
            else if (e.PropertyName == nameof(WavPaletteViewModel.SelectedWavItem))
                selectedEvents++;
        };

        palette.ViewModeIndex = 0;
        Assert.Equal(1, viewModeEvents);
        Assert.True(selectedEvents >= 1);
        Assert.Equal(2, palette.ListItems.Count);
        Assert.Empty(palette.IconItems);

        palette.Filters.SceneFilter = "2번 씬";
        Assert.Single(palette.Items);
        Assert.Equal("02", palette.Items[0].Key);
    }

    // ── 13. TryDetectAudioOffsetMs 저BPM 클램프 ──────────────────────────────────

    [Fact]
    public void TryDetectAudioOffsetMs_LowBpm_IsClampedWithin200Ms()
    {
        using var vm = new MainWindowViewModel();
        vm.Bpm = 1.0; // step = 15초
        vm.OggDurationSeconds = 60.0;
        vm.OggOnsets = Enumerable.Range(0, 120).Select(i => i % 10 == 0 ? 0.9f : 0.0f).ToArray();

        var offsetMs = vm.TryDetectAudioOffsetMs();
        Assert.NotNull(offsetMs);
        Assert.InRange(offsetMs!.Value, -200.5, 200.5);
    }

    // ── 14. PlaceToggle 레인 포화 시 고아 #WAV 미생성 ─────────────────────────────

    [Fact]
    public void ConvertSectionToScene_DoesNotCreateOrphanWavWhenToggleLanesAreFull()
    {
        using var vm = new MainWindowViewModel();
        var item = new BmsWavItem { Key = "01", FilePath = Path.Combine(_tempDir, "000201_heart.wav"), SourceText = "000201_heart.wav" };
        vm.WavList.Add(item);
        vm.Chart.WavTable["01"] = item.FilePath;
        // 1마디 13/14 모두 채워져 있어 씬 전환 노트를 놓지 못하므로 고아 #WAV 를 만들지 않아야 한다.
        vm.Chart.Notes.Add(new BmsNote { Measure = 1, LaneId = "13", Position = 0.0, WavKey = "01", Type = NoteType.Normal });
        vm.Chart.Notes.Add(new BmsNote { Measure = 1, LaneId = "14", Position = 0.0, WavKey = "01", Type = NoteType.Normal });

        var result = vm.ConvertSectionToScene(vm.Chart.Notes.ToArray(), 1, 1, scene: 2, addStartToggle: true, addReturnToggle: false);
        Assert.Equal(0, result.CreatedWavs);
        Assert.Single(vm.WavList);
    }

    // ── 15. 곡 끝 도달 후 Play() 재호출 시 0초부터 재시작 ─────────────────────────

    [Fact]
    public void ResolvePlayStartSeconds_RestartsFromZeroWhenAtSongEnd()
    {
        using var vm = new MainWindowViewModel();
        vm.OggDurationSeconds = 120.0;
        vm.IsPlaybackCursorVisible = true;
        vm.PlaybackPositionSeconds = 120.0;

        Assert.Equal(0.0, vm.ResolvePlayStartSeconds());

        vm.PlaybackPositionSeconds = 45.0;
        Assert.Equal(45.0, vm.ResolvePlayStartSeconds());
    }

    // ── 16. SelectedWavItem 변경 시 Undo 브러시 일관성 ────────────────────────────

    [Fact]
    public void SelectedWavItem_Change_UpdatesHistoryBaselineSoUndoDoesNotRevertBrush()
    {
        using var vm = new MainWindowViewModel();
        var wav1 = new BmsWavItem { Key = "01", FilePath = Path.Combine(_tempDir, "a.wav"), SourceText = "a.wav" };
        var wav2 = new BmsWavItem { Key = "02", FilePath = Path.Combine(_tempDir, "b.wav"), SourceText = "b.wav" };
        vm.WavList.Add(wav1);
        vm.WavList.Add(wav2);
        vm.SelectedWavItem = wav1;

        // 노트를 하나 찍고, 브러시를 wav2 로 바꾼 뒤 두 번째 노트를 찍는다.
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 1, 0.0));
        vm.SelectedWavItem = wav2;
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("14", 1, 0.5));

        vm.UndoCommand.Execute(null);
        Assert.Single(vm.Chart.Notes);
        Assert.Equal("02", vm.SelectedWavItem?.Key);
    }

    // ── 17. NoteSearchViewModel 필터/복사/치환 · NoteStatsViewModel · CrashLog ────

    [Fact]
    public async Task NoteSearch_NoteStats_AndCrashLogPruning_WorkCorrectly()
    {
        using var vm = new MainWindowViewModel();
        vm.WavList.Add(new BmsWavItem { Key = "01", FilePath = Path.Combine(_tempDir, "a.wav"), SourceText = "a.wav" });
        vm.Chart.WavTable["01"] = Path.Combine(_tempDir, "a.wav");

        var n1 = new BmsNote { Measure = 1, LaneId = "13", Position = 0.0, WavKey = "01", Type = NoteType.Normal };
        var n2 = new BmsNote { Measure = 2, LaneId = "14", Position = 0.25, WavKey = "9Z", Type = NoteType.LongStart };
        vm.Chart.Notes.Add(n1);
        vm.Chart.Notes.Add(n2);

        using var stats = new NoteStatsViewModel(vm);
        Assert.Equal(2, stats.TotalCount);
        Assert.Contains(stats.WavStats, s => s.Key == "9Z" && s.FileName == "(등록되지 않은 번호)");

        using var search = new NoteSearchViewModel(vm);
        search.MeasureFrom = 5;
        search.MeasureTo = 1; // 역순 입력 허용
        search.WavKeyFrom = "01";
        search.WavKeyTo = "ZZ";
        Assert.Equal(2, search.FindMatches().Count);

        search.ExcludeAllLanesCommand.Execute(null);
        Assert.Empty(search.FindMatches());
        search.InvertLanesCommand.Execute(null);
        Assert.Equal(2, search.FindMatches().Count);

        search.CopyMeasureOffset = 0;
        search.CopyMatchesCommand.Execute(null);
        Assert.Contains("0", search.StatusMessage);

        search.CopyMeasureOffset = 3;
        search.CopyMatchesCommand.Execute(null);
        Assert.Equal(4, vm.Chart.Notes.Count);

        search.ReplacementWavKey = "02";
        search.IncludeAllLanesCommand.Execute(null);
        await search.ReplaceWavKeyCommand.ExecuteAsync(null);
        Assert.Contains("#WAV02가 등록돼 있지 않습니다", search.StatusMessage);

        // CrashLog 20개 상한 정리 검증
        var logDir = Path.Combine(_tempDir, "logs");
        Directory.CreateDirectory(logDir);
        for (var i = 0; i < CrashLog.MaxLogFiles + 5; i++)
        {
            var old = Path.Combine(logDir, $"crash-20260101-0000{i:00}-000.log");
            File.WriteAllText(old, "old");
            File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddMinutes(-30 + i));
        }

        var newest = CrashLog.Write(new InvalidOperationException("test"), "AuditV024", logDir);
        Assert.NotNull(newest);
        var remainingLogs = Directory.GetFiles(logDir, "crash-*.log");
        Assert.Equal(CrashLog.MaxLogFiles, remainingLogs.Length);
        Assert.Contains(newest!, remainingLogs);
    }
}
