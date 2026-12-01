using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.Services.Downmix;
using bms_editer.Services.Holds;
using bms_editer.ViewModels;
using bms_editer.Views.Controls;
using Xunit;

namespace bms_editer.Tests;

// v0.2.3 전수 감사·병목 해결·안정성 강화 회귀 테스트. 모두 임시 폴더에서만 돈다.
public sealed class AuditV023Tests : IDisposable
{
    private readonly string _tempDir;

    public AuditV023Tests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "bms-audit023-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempDir))
            {
                foreach (var file in Directory.EnumerateFiles(_tempDir, "*", SearchOption.AllDirectories))
                {
                    try { File.SetAttributes(file, FileAttributes.Normal); } catch { }
                }
                Directory.Delete(_tempDir, recursive: true);
            }
        }
        catch
        {
            // 임시 폴더 정리 실패 무시
        }
    }

    private string WriteTempFile(string name, string content, Encoding? encoding = null)
    {
        var path = Path.Combine(_tempDir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, encoding ?? new UTF8Encoding(false));
        return path;
    }

    // ── WavSearch: 전각 숫자 안전성 및 SplitTokens ─────────────────────────────

    [Fact]
    public void WavSearch_FullWidthDigits_DoNotThrowFormatException()
    {
        var traits = WavSearch.Traits("０１１００１_하트_스피드２.wav");
        Assert.Equal(default, traits);

        var validSceneFullWidthSpeed = WavSearch.Traits("011001_노트_스피드２.wav");
        Assert.Equal(1, validSceneFullWidthSpeed.Scene);
        Assert.Equal(1, validSceneFullWidthSpeed.Speed);
    }

    [Fact]
    public void WavSearch_SplitTokens_MatchesSameAsStringOverload()
    {
        var item = new BmsWavItem { Key = "01", FilePath = @"C:\011001_일반 노트1 지상 노멀_dt1.48.wav" };
        var tokens = WavSearch.SplitTokens("1번 씬   지상  ㄴㅁ");
        Assert.True(WavSearch.Matches(item, tokens));
        Assert.True(WavSearch.Matches(item, "1번 씬 지상 ㄴㅁ"));
        Assert.False(WavSearch.Matches(item, WavSearch.SplitTokens("공중")));
    }

    // ── BmsWriter: 끝점(0.9999995) 0 텔레포트 방지 및 비유한 BPM 가드 ──────────

    [Fact]
    public void BmsWriter_NearEndPositionAndNonFiniteBpm_DoNotCorruptOutput()
    {
        var chart = new BmsChart();
        chart.Notes.Add(new BmsNote { Measure = 0, LaneId = "13", Position = 0.9999995, WavKey = "01" });

        var outPath = Path.Combine(_tempDir, "edge.bms");
        var written = BmsWriter.Write(
            chart, "Edge", "Artist", "Pop", double.NaN, 0, 2, "5",
            new[] { new BmsWavItem { Key = "01", FilePath = Path.Combine(_tempDir, "a.wav") } },
            outPath);

        Assert.Contains("#BPM 120", written);
        Assert.DoesNotContain("#BPM NaN", written);

        File.WriteAllText(outPath, written, new UTF8Encoding(false));
        var reparsed = BmsParser.Parse(outPath);
        var note = Assert.Single(reparsed.Chart.Notes);
        Assert.Equal(0, note.Measure);
        Assert.True(note.Position > 0.99, $"끝 노트가 0으로 되돌아가면 안 됨 (실제: {note.Position})");
    }

    // ── BmsParser: #IF 내부 미인식 헤더 보존 & 끝 슬래시 경로 ───────────────────

    [Fact]
    public void BmsParser_PreservesUnknownHeadersInsideIfBlock()
    {
        var path = WriteTempFile("if_header.bms",
            "#TITLE Test\r\n#BPM 120\r\n#WAV01 a.wav\r\n#STOP01 120\r\n" +
            "#RANDOM 2\r\n#IF 1\r\n#00113:0100\r\n#STP01 12\r\n#ENDIF\r\n");

        var parsed = BmsParser.Parse(path);
        var stp = Assert.Single(parsed.Chart.PreservedLines, l => l.Text.StartsWith("#STP01", StringComparison.Ordinal));
        Assert.True(stp.BranchId > 0);
        Assert.Equal(1, stp.Measure);

        var written = BmsWriter.Write(parsed.Chart, "Test", "", "", 120, 0, 2, "", parsed.WavItems, path);
        var ifIdx = written.IndexOf("#IF 1", StringComparison.Ordinal);
        var stpIdx = written.IndexOf("#STP01 12", StringComparison.Ordinal);
        var endIfIdx = written.IndexOf("#ENDIF", StringComparison.Ordinal);
        Assert.True(ifIdx >= 0 && stpIdx > ifIdx && endIfIdx > stpIdx);
    }

    // ── ChartTimeline: #xxx02:1.0 Fast Path 유지 ─────────────────────────────

    [Fact]
    public void ChartTimeline_ExplicitUnitMeasureLength_KeepsFastPath()
    {
        var timeline = new ChartTimeline(
            120.0,
            new Dictionary<int, double> { [0] = 1.0, [1] = 1.0 },
            new[] { new BpmChange(-1, 0.0, 200.0) });

        Assert.False(timeline.HasMeasureLengthChanges);
        Assert.False(timeline.HasBpmChanges);
        Assert.Equal(2.0, timeline.SecondsAt(1.0), precision: 6);
    }

    // ── KeySoundPlayer: NaN 볼륨 · 무음 0샘플 WAV 방어 ───────────────────────

    [Fact]
    public void KeySoundPlayer_NaNVolumeAndEmptyWav_AreSafe()
    {
        using var player = new KeySoundPlayer();
        player.Volume = double.NaN;
        Assert.Equal(1.0, player.Volume);

        var emptyWav = Path.Combine(_tempDir, "empty.wav");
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

        // 0샘플 WAV 는 null 이며 Play 호출 시 크래시 없이 무시된다.
        Assert.Null(WavDecoder.Decode(emptyWav));
        player.Play(emptyWav);
    }

    // ── WavDecoder: 44.1kHz PCM16 Fast Path & FrameCount & NaN Float 방어 ──────

    [Fact]
    public void WavDecoder_FastPathAndFrameCountAndNaNFloat_WorkCorrectly()
    {
        var mono44100 = Path.Combine(_tempDir, "mono44100.wav");
        using (var writer = new BinaryWriter(File.Create(mono44100)))
        {
            const int frames = 10;
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + (frames * 2));
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(44100);
            writer.Write(44100 * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(frames * 2);
            for (short i = 0; i < frames; i++)
                writer.Write((short)(i * 1000));
        }

        var pcm = WavDecoder.Decode(mono44100);
        Assert.NotNull(pcm);
        Assert.Equal(10, pcm!.FrameCount);
        Assert.Equal(2, pcm.Channels);
        Assert.Equal((short)3000, pcm.Samples[6]);
        Assert.Equal((short)3000, pcm.Samples[7]);

        var monoRecord = new PcmAudioData(new short[12], 44100, 1);
        Assert.Equal(12, monoRecord.FrameCount);

        var nanFloatWav = Path.Combine(_tempDir, "nan_float.wav");
        using (var writer = new BinaryWriter(File.Create(nanFloatWav)))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + 8);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)3);
            writer.Write((short)1);
            writer.Write(44100);
            writer.Write(44100 * 4);
            writer.Write((short)4);
            writer.Write((short)32);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(8);
            writer.Write(float.NaN);
            writer.Write(0.5f);
        }

        var decodedFloat = WavDecoder.Decode(nanFloatWav);
        Assert.NotNull(decodedFloat);
        Assert.Equal(0, decodedFloat!.Samples[0]);
        Assert.True(decodedFloat.Samples[2] > 10000);
    }

    // ── PreciseBpmDetector & GridFitAdvisor: 융합 DFT 정합성 및 NaN 방어 ────────

    [Fact]
    public void PreciseBpmDetector_FusedDft_Matches128BpmClickAndGuardsNaN()
    {
        Assert.Equal(0.0, PreciseBpmDetector.Detect(new[] { float.NaN, 1f, 0f, 0f }));

        const int sampleRate = 48000;
        const int channels = 2;
        const double bpm = 128.0;
        var spb = 60.0 / bpm;
        var totalFrames = (int)(45.0 * sampleRate);
        var pcm = new byte[totalFrames * channels * sizeof(short)];

        for (var f = 0; f < totalFrames; f++)
        {
            var t = (double)f / sampleRate;
            var rem = t % spb;
            if (rem < 0.012)
            {
                var s = (short)(Math.Sin(2 * Math.PI * 1000 * rem) * 24000);
                var off = f * 4;
                pcm[off] = (byte)(s & 0xff);
                pcm[off + 1] = (byte)((s >> 8) & 0xff);
                pcm[off + 2] = pcm[off];
                pcm[off + 3] = pcm[off + 1];
            }
        }

        var detected = PreciseBpmDetector.Detect(new OggAudioData(pcm, sampleRate, channels, 45.0));
        Assert.InRange(detected, 127.8, 128.2);

        var advice = GridFitAdvisor.Measure(
            new[] { new AudioAttack(1.0, float.NaN), new AudioAttack(2.0, 1.0f) },
            ChartTimeline.Uniform(120.0),
            double.NaN);
        Assert.Equal(0, advice.AttackCount);
    }

    // ── SceneSwap & WavKey: _byUid 갱신 · 중복 키 처리 · 가드 ──────────────────

    [Fact]
    public void SceneWavResolver_RegistersNewlyCreatedSpeedEntriesInByUid()
    {
        var wavs = new[]
        {
            new BmsWavItem { Key = "01", SourceText = @"1번 씬 wav폴더\011001_일반 노트1 지상 노멀_dt1.48.wav", FilePath = "a.wav" },
            new BmsWavItem { Key = "02", SourceText = @"1번 씬 wav폴더\011001_일반 노트1 지상 노멀_dt1.48.wav", FilePath = "a.wav" },
        };

        var resolver = new SceneWavResolver(wavs, Array.Empty<string>(), 2, null, _ => true);
        Assert.Equal(SceneKeyOutcome.Converted, resolver.ResolveSpeed("01", 3, out var first));
        Assert.Equal(SceneKeyOutcome.Converted, resolver.ResolveSpeed("02", 3, out var second));
        Assert.NotNull(first);
        Assert.Equal(first, second);
        Assert.Single(resolver.Created);
    }

    // ── Downmix & Holds: 속도 2·3, Gate 제거, #WAVCMD 무시, 55/45 대칭, FileNameBase ─

    [Fact]
    public void MuseDashKeyResolver_RecognizesSpeed2And3Templates()
    {
        var wavTable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = @"1번 씬 wav폴더\011002_일반 노트1 지상 노멀 스피드2_dt1.48.wav",
            ["02"] = @"1번 씬 wav폴더\011005_일반 노트1 공중 노멀 스피드2_dt1.48.wav",
            ["03"] = @"1번 씬 wav폴더\010202_홀드 지상 시작 노트 스피드2_dt1.48.wav",
            ["04"] = @"1번 씬 wav폴더\010202_홀드 지상 끝 노트 스피드2_dt1.48.wav",
            ["05"] = @"1번 씬 wav폴더\010205_홀드 공중 시작 노트 스피드2_dt1.48.wav",
            ["06"] = @"1번 씬 wav폴더\010205_홀드 공중 끝 노트 스피드2_dt1.48.wav",
        };

        var keys = MuseDashKeyResolver.Resolve(wavTable, Array.Empty<BmsNote>(), out var reason);
        Assert.NotNull(keys);
        Assert.Equal("", reason);
        Assert.Equal("01", keys!.GroundNormal);
        Assert.Equal("02", keys.AirNormal);
    }

    [Fact]
    public void KeyboardChartReader_RemovesStartrailGateEventsAndIgnoresWavCmd()
    {
        var path = WriteTempFile(
            Path.Combine("Sixtar Gate STARTRAIL custom mode", "hwa", "gate_song", "hwa2.bms"),
            "#TITLE GateTest\r\n#BPM 120\r\n#WAV01 tap.wav\r\n#WAV04 open.wav\r\n#WAV05 close.wav\r\n#WAVCMD 00 01 60\r\n" +
            "#00111:0100\r\n#00211:0400\r\n#00311:0500\r\n#00412:0400\r\n");

        var chart = KeyboardChartReader.Read(path);
        var only = Assert.Single(chart.Notes);
        Assert.Equal("01", only.WavKey);
        Assert.Equal(1, only.Measure);
        Assert.DoesNotContain("CMD", chart.WavTexts.Keys, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void LanePlanner_Exactly55PercentGround_DoesNotRebalance()
    {
        var notes = new List<KeyboardNote>();
        for (var i = 0; i < 11; i++)
            notes.Add(new KeyboardNote("11", i, 0.0, KeyboardNoteKind.Normal, "01"));
        for (var i = 0; i < 9; i++)
            notes.Add(new KeyboardNote("14", i, 0.0, KeyboardNoteKind.Normal, "01"));

        var source = new KeyboardChart(
            notes, new[] { "11", "14" }, "55/45", 120, 12,
            new Dictionary<string, string>(), null, Array.Empty<string>());

        var plan = LanePlanner.Create(source);
        Assert.Empty(plan.Rebalanced);
    }

    [Fact]
    public void UnbeatableProfile_ExcludesChannel18FromDownmixAndDetectsMissingEndParityBreak()
    {
        var path = WriteTempFile(
            Path.Combine("UNBEATABLE", "song", "chart.bms"),
            "#TITLE Unbeatable\r\n#BPM 120\r\n#WAV01 tap.wav\r\n#WAV02 Hold.wav\r\n#WAV03 Hold end.wav\r\n" +
            "#00111:0100\r\n#00118:0100\r\n");

        var kb = KeyboardChartReader.Read(path);
        Assert.Equal("unbeatable", kb.SourceProfile?.Id);
        Assert.Single(kb.Notes);
        Assert.Equal("11", kb.Notes[0].Channel);

        var profile = GameProfileCatalog.Default.Find("unbeatable")!;
        var wavTexts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "Hold.wav",
            ["02"] = "Hold end.wav",
        };
        // [Hold, Hold, Hold end] -> 2번째 Hold 는 순서상 Tail 자리에 Head 라벨이 와서 ParityBreak 로 잡혀야 한다.
        var pair = HoldPairingEngine.Pair(
            new[]
            {
                new BmsNote { Measure = 0, LaneId = "11", Position = 0.0, WavKey = "01" },
                new BmsNote { Measure = 1, LaneId = "11", Position = 0.0, WavKey = "01" },
                new BmsNote { Measure = 2, LaneId = "11", Position = 0.0, WavKey = "02" },
            },
            wavTexts,
            profile);

        var parity = Assert.Single(pair.Diagnostics, d => d.Kind == HoldDiagnosticKind.ParityBreak);
        Assert.Equal(1, parity.Note.Measure);
    }

    // ── TimelineControlBase: 고BPM/초과 마디 무한 루프 방지 ───────────────────

    [Fact]
    public void NoteGridControl_HighBpmLongDuration_RendersWithoutHanging()
    {
        HeadlessUnitTestSession
            .GetOrStartForAssembly(typeof(AuditV023Tests).Assembly)
            .Dispatch(() =>
            {
                var grid = new NoteGridControl
                {
                    Width = 400,
                    Height = 1200,
                    Bpm = 60000,
                    DurationSeconds = 5000,
                    BeatSplit = 16,
                    MeasureCount = 32,
                    Timeline = ChartTimeline.Uniform(60000),
                };
                grid.Measure(new Size(400, 1200));
                grid.Arrange(new Rect(0, 0, 400, 1200));

                using var rtb = new RenderTargetBitmap(new PixelSize(400, 1200));
                using var ctx = rtb.CreateDrawingContext();
                grid.Render(ctx);
            }, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }

    // ── MainWindowViewModel: OffsetInTime 0마디 0위치 · ClearAudio · 다운믹스 대소문자/경로 ─

    [Theory]
    [InlineData(6, 3)]
    [InlineData(10, 3)]
    public void MainWindowViewModel_MoveBackwardToMeasure0Position0_Succeeds(int split, int startSteps)
    {
        using var vm = new MainWindowViewModel();
        vm.BeatSplit = split;
        var note = new BmsNote { Measure = 0, LaneId = "13", Position = (double)startSteps / split, WavKey = "01" };
        vm.Chart.Notes.Add(note);
        vm.SetNoteSelection(new[] { note });

        for (var i = 0; i < startSteps; i++)
            vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.TimeBackward);

        Assert.Equal(0, note.Measure);
        Assert.Equal(0.0, note.Position, precision: 8);
    }

    [Fact]
    public async Task MainWindowViewModel_Downmix_ClearsCurrentFilePathAndHandlesLowercaseKeys()
    {
        using var vm = new MainWindowViewModel();
        var oldChart = WriteTempFile("old.bms", "#TITLE Old\r\n#BPM 120\r\n#WAV01 a.wav\r\n#00113:0100\r\n");
        Assert.True(vm.LoadBms(oldChart));
        Assert.Equal(oldChart, vm.CurrentFilePath);

        var kbPath = WriteTempFile(
            Path.Combine("kb_song", "kb.bms"),
            "#TITLE KB\r\n#BPM 140\r\n#WAV0a bgm.wav\r\n#00111:0a00\r\n");

        vm.ConfirmAsync = _ => Task.FromResult(true);
        var report = await vm.ImportKeyboardChartAsync(kbPath);

        Assert.NotNull(report);
        Assert.Null(vm.CurrentFilePath);
        Assert.True(vm.Chart.WavTable.ContainsKey("0A"));
        Assert.Equal(Path.Combine(Path.GetDirectoryName(kbPath)!, "bgm.wav"), vm.Chart.WavTable["0A"]);
    }

    [Fact]
    public void MainWindowViewModel_ClearAudio_ClearsDurationAndFileName()
    {
        using var vm = new MainWindowViewModel();
        vm.OggFileName = "prev.ogg";
        vm.OggDurationSeconds = 120.0;

        vm.ClearAudio();

        Assert.Null(vm.OggFileName);
        Assert.Equal(0, vm.OggDurationSeconds);
        Assert.Null(vm.OggPeaks);
    }

    // ── AutoSaveStore: ReadOnly session.lock & 활성 세션 Delete ──────────────

    [Fact]
    public void AutoSaveStore_ReadOnlyLockFileAndActiveDelete_WorkCleanly()
    {
        using var writerStore = new AutoSaveStore(_tempDir);
        var sessionId = writerStore.CurrentSessionId;
        var basePath = Path.Combine(_tempDir, "song.bms");
        writerStore.Write(sessionId, "#TITLE T\r\n#BPM 120\r\n", new AutoSaveMeta(basePath, basePath, DateTime.UtcNow, 1, 65001, false, "T"));
        writerStore.Dispose();

        var lockFile = Path.Combine(_tempDir, "autosave", sessionId, "session.lock");
        File.SetAttributes(lockFile, FileAttributes.ReadOnly);

        using var readerStore = new AutoSaveStore(_tempDir);
        var found = readerStore.FindRecoverable();
        var entry = Assert.Single(found);

        readerStore.Adopt(entry);
        Assert.Equal(sessionId, readerStore.CurrentSessionId);

        readerStore.Delete(entry);
        Assert.NotEqual(sessionId, readerStore.CurrentSessionId);
        Assert.False(Directory.Exists(entry.Folder));
    }
}
