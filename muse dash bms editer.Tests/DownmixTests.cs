using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Models;
using bms_editer.Services.Downmix;
using bms_editer.Services.Holds;
using bms_editer.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace bms_editer.Tests;

// 건반형 BMS(4K/5K/7K) → 뮤즈 대시 두 레인 변환.
//
// 가장 중요한 것은 **만들어 낸 홀드의 짝이 맞는가**이다.
// 뮤즈 대시는 같은 채널에서 나온 순서로 시작·끝을 가르므로, 서로 다른 건반 레인의 롱노트가
// 한 레인으로 접히면서 겹치면 head·head·tail·tail 이 되어 짝이 통째로 뒤집힌다.
// 그래서 변환 결과를 **짝 검사기에 그대로 넣어** 문제 0건인지 본다.
public sealed partial class DownmixTests : IDisposable
{
    private readonly string _directory;
    private readonly ITestOutputHelper _output;

    public DownmixTests(ITestOutputHelper output)
    {
        _output = output;
        _directory = Path.Combine(Path.GetTempPath(), "bms-editer-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // 정리 실패는 테스트 결과와 무관하다.
        }
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    // 스타트레일 폴더 아래에 적는다. 경로의 폴더 이름으로 게임을 알아보기 때문이다. (GameProfileCatalog.DetectFromPath)
    private string WriteInStartrail(string name, string content)
    {
        var gameDir = Path.Combine(
            _directory, "Sixtar Gate STARTRAIL custom mode", "hwa", Path.GetFileNameWithoutExtension(name));
        Directory.CreateDirectory(gameDir);

        var path = Path.Combine(gameDir, name);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    // 뮤즈 대시 키음만 채운 템플릿. 실제 차트의 파일명 모양을 그대로 쓴다.
    private const string MuseDashWavTable =
        "#WAV01 1번 씬 wav폴더\\011001_일반 노트1 지상 노멀_dt1.48.wav\r\n" +
        "#WAV02 1번 씬 wav폴더\\011004_일반 노트1 공중 노멀_dt1.48.wav\r\n" +
        "#WAV03 1번 씬 wav폴더\\010201_홀드 지상 시작 노트_dt1.48.wav\r\n" +
        "#WAV04 1번 씬 wav폴더\\010201_홀드 지상 끝 노트_dt1.48.wav\r\n" +
        "#WAV05 1번 씬 wav폴더\\010204_홀드 공중 시작 노트_dt1.48.wav\r\n" +
        "#WAV06 1번 씬 wav폴더\\010204_홀드 공중 끝 노트_dt1.48.wav\r\n";

    private MainWindowViewModel MuseDashTemplate()
    {
        var path = Write("template.bms", "#TITLE 템플릿\r\n#BPM 120\r\n" + MuseDashWavTable);
        var vm = new MainWindowViewModel();
        Assert.True(vm.LoadBms(path), vm.LastErrorMessage);
        Assert.Empty(vm.Chart.Notes);
        return vm;
    }

    private static DownmixKeys TemplateKeys() =>
        new("01", GroundNormal: "01", AirNormal: "02",
            GroundHoldStart: "03", GroundHoldEnd: "04",
            AirHoldStart: "05", AirHoldEnd: "06");

    private static KeyboardNote Note(string channel, int measure, double position, KeyboardNoteKind kind = KeyboardNoteKind.Normal) =>
        new(channel, measure, position, kind);

    private static KeyboardChart Chart(IReadOnlyList<KeyboardNote> notes, params string[] channels) =>
        new(notes, channels, "테스트", 120, notes.Max(n => n.Measure) + 1,
            new Dictionary<string, string>(), null, Array.Empty<string>());

    // ── 읽기 ────────────────────────────────────────────────────────────

    [Fact]
    public void 건반_채널을_읽는다()
    {
        var path = Write("4k.bms",
            "#TITLE 사키\r\n#BPM 155\r\n#WAV01 kick.wav\r\n" +
            "#00111:01000100\r\n" +
            "#00112:00010001\r\n" +
            "#00113:01010000\r\n" +
            "#00114:00000101\r\n");

        var chart = KeyboardChartReader.Read(path);

        Assert.Equal("사키", chart.Title);
        Assert.Equal(155, chart.Bpm);
        Assert.Equal(new[] { "11", "12", "13", "14" }, chart.Channels);
        Assert.Equal(8, chart.Notes.Count);
        Assert.All(chart.Notes, n => Assert.Equal(KeyboardNoteKind.Normal, n.Kind));
    }

    [Fact]
    public void 롱노트_채널_51_59는_읽지_않는다()
    {
        // 원본 게임은 롱노트를 시작·끝 노트로 적고 51~59 는 읽지 않는다.
        // 여기서 읽으면 게임에 없던 홀드가 생긴다. 건너뛴 수는 알린다.
        var path = WriteInStartrail("ln.bms",
            "#TITLE ln\r\n#BPM 120\r\n#LNTYPE 1\r\n#WAV01 a.wav\r\n" +
            "#00111:0100\r\n" +
            "#00151:0100\r\n" +
            "#00251:0100\r\n");

        var chart = KeyboardChartReader.Read(path);

        Assert.Equal("startrail", chart.SourceProfile?.Id);
        var note = Assert.Single(chart.Notes);
        Assert.Equal(KeyboardNoteKind.Normal, note.Kind);
        Assert.Contains(chart.Warnings, w => w.Contains("51~59") && w.Contains("2개"));
    }

    [Fact]
    public void LNOBJ는_롱노트로_해석하지_않는다()
    {
        // #LNOBJ 도 원본 게임이 읽지 않는다. 그 키가 찍힌 자리는 그냥 다른 소리의 노트다.
        var path = WriteInStartrail("lnobj.bms",
            "#TITLE lnobj\r\n#BPM 120\r\n#LNOBJ ZZ\r\n#WAV01 a.wav\r\n#WAVZZ end.wav\r\n" +
            "#00111:01000000\r\n" +
            "#00211:ZZ000000\r\n");

        var chart = KeyboardChartReader.Read(path);

        Assert.Equal(2, chart.Notes.Count);
        Assert.All(chart.Notes, n => Assert.Equal(KeyboardNoteKind.Normal, n.Kind));
    }

    [Fact]
    public void 이피_채널은_건너뛰고_알린다()
    {
        var path = Write("2p.bms",
            "#TITLE 2p\r\n#BPM 120\r\n#WAV01 a.wav\r\n" +
            "#00111:0100\r\n" +
            "#00121:0100\r\n");

        var chart = KeyboardChartReader.Read(path);

        Assert.Single(chart.Notes);
        Assert.Contains(chart.Warnings, w => w.Contains("2P"));
    }

    // ── 레인 배분 ────────────────────────────────────────────────────────

    [Fact]
    public void 왼손은_지상_오른손은_공중으로_간다()
    {
        // 4K: 11·12(왼쪽) → 지상(13), 13·14(오른쪽) → 공중(14).
        var source = Chart(new[]
        {
            Note("11", 1, 0.0),
            Note("12", 2, 0.0),
            Note("13", 3, 0.0),
            Note("14", 4, 0.0),
        }, "11", "12", "13", "14");

        var result = DownmixEngine.Convert(source, TemplateKeys());

        var byMeasure = result.Notes.ToDictionary(n => n.Measure, n => n.LaneId);
        Assert.Equal(DownmixEngine.GroundLane, byMeasure[1]);
        Assert.Equal(DownmixEngine.GroundLane, byMeasure[2]);
        Assert.Equal(DownmixEngine.AirLane, byMeasure[3]);
        Assert.Equal(DownmixEngine.AirLane, byMeasure[4]);
    }

    [Fact]
    public void 칠키의_가운데_건반은_번갈아_간다()
    {
        // 7K(11~15·18·19)에서 가운데는 14. 같은 레인으로 몰면 연타가 된다.
        var source = Chart(new[]
        {
            Note("14", 1, 0.0),
            Note("14", 2, 0.0),
            Note("14", 3, 0.0),
            Note("14", 4, 0.0),
        }, "11", "12", "13", "14", "15", "18", "19");

        var result = DownmixEngine.Convert(source, TemplateKeys());

        var lanes = result.Notes.OrderBy(n => n.Measure).Select(n => n.LaneId).ToArray();
        Assert.Equal(
            new[] { DownmixEngine.GroundLane, DownmixEngine.AirLane, DownmixEngine.GroundLane, DownmixEngine.AirLane },
            lanes);
    }

    // ── 쏠림 교정 ────────────────────────────────────────────────────────
    //
    // 배치를 옳게 따라도 원본 채보가 한쪽 손에 몰려 있으면 결과가 기운다.
    // 뮤즈 대시는 손이 둘뿐이라 한쪽만 쉴 새 없이 두드리는 채보가 되고, 그건 원본에 없던 난이도다.

    [Fact]
    public void 한쪽으로_쏠리면_무거운_레인을_번갈아로_돌린다()
    {
        // 왼쪽 `11` 에 8개, 오른쪽 `14` 에 1개. 그대로 접으면 89%가 지상이다.
        var notes = Enumerable.Range(0, 8)
            .Select(i => Note("11", 1, i / 8.0))
            .Append(Note("14", 2, 0))
            .ToArray();

        var result = DownmixEngine.Convert(Chart(notes, "11", "14"), TemplateKeys());

        Assert.Contains("11", result.Report.RebalancedChannels!);
        Assert.Equal(9, result.Notes.Count);

        // 반반에 가깝게 갈린다. 버린 노트는 없다.
        Assert.InRange(result.Report.GroundNotes, 4, 5);
        Assert.InRange(result.Report.AirNotes, 4, 5);
        Assert.Equal(0, result.Report.DroppedTooDense);
    }

    [Fact]
    public void 이미_고르면_배치를_손대지_않는다()
    {
        var notes = new[] { Note("11", 1, 0), Note("14", 1, 0), Note("11", 2, 0), Note("14", 2, 0) };

        var result = DownmixEngine.Convert(Chart(notes, "11", "14"), TemplateKeys());

        Assert.Empty(result.Report.RebalancedChannels!);
        Assert.Equal(2, result.Report.GroundNotes);
        Assert.Equal(2, result.Report.AirNotes);
    }

    [Fact]
    public void 같은_차트는_두_번_돌려도_같은_결과가_나온다()
    {
        // 무엇을 번갈아로 돌릴지 고를 때 후보가 여럿이면 순서가 흔들릴 수 있다.
        // 무거운 것 먼저, 같으면 채널 번호 순으로 못 박아 두었다.
        var notes = new[]
        {
            Note("11", 1, 0), Note("11", 1, 0.5),
            Note("12", 2, 0), Note("12", 2, 0.5),
            Note("14", 3, 0),
        };

        var first = DownmixEngine.Convert(Chart(notes, "11", "12", "14"), TemplateKeys());
        var second = DownmixEngine.Convert(Chart(notes, "11", "12", "14"), TemplateKeys());

        Assert.Equal(first.Report.RebalancedChannels, second.Report.RebalancedChannels);
        Assert.Equal(
            first.Notes.Select(n => (n.Measure, n.Position, n.LaneId)),
            second.Notes.Select(n => (n.Measure, n.Position, n.LaneId)));
    }

    // ── 동시치기 ─────────────────────────────────────────────────────────

    [Fact]
    public void 같은_자리의_셋째_노트는_버린다()
    {
        // 건반은 3중 동시치기가 나오지만 뮤즈 대시는 손이 둘뿐이다.
        var source = Chart(new[]
        {
            Note("11", 1, 0.0),
            Note("12", 1, 0.0),
            Note("13", 1, 0.0),
        }, "11", "12", "13", "14");

        var result = DownmixEngine.Convert(source, TemplateKeys());

        Assert.Equal(2, result.Notes.Count);
        Assert.Equal(1, result.Report.DroppedTooDense);

        // 남은 둘은 서로 다른 레인이다.
        Assert.Equal(2, result.Notes.Select(n => n.LaneId).Distinct().Count());
    }

    [Fact]
    public void 한쪽에_몰린_동시치기는_반대_레인으로_옮긴다()
    {
        // 왼손 둘이 동시에 눌렸다. 둘 다 지상으로 보내면 하나가 버려진다.
        // 반대쪽이 비어 있으면 옮겨서 살린다 — 뮤즈 대시에서 지상+공중 동시는 정상 패턴이다.
        var source = Chart(new[]
        {
            Note("11", 1, 0.0),
            Note("12", 1, 0.0),
        }, "11", "12", "13", "14");

        var result = DownmixEngine.Convert(source, TemplateKeys());

        Assert.Equal(2, result.Notes.Count);
        Assert.Equal(0, result.Report.DroppedTooDense);
        Assert.Equal(1, result.Report.MovedToOtherLane);
        Assert.Equal(2, result.Notes.Select(n => n.LaneId).Distinct().Count());
    }

    // ── 홀드 ─────────────────────────────────────────────────────────────

    [Fact]
    public void 롱노트는_시작과_끝_두_노트로_나온다()
    {
        var source = Chart(new[]
        {
            Note("11", 1, 0.0, KeyboardNoteKind.LongStart),
            Note("11", 3, 0.0, KeyboardNoteKind.LongEnd),
        }, "11", "12", "13", "14");

        var result = DownmixEngine.Convert(source, TemplateKeys());

        Assert.Equal(2, result.Notes.Count);
        Assert.Equal(1, result.Report.CreatedHolds);

        var keys = TemplateKeys();
        Assert.Equal(keys.GroundHoldStart, result.Notes[0].WavKey);
        Assert.Equal(keys.GroundHoldEnd, result.Notes[1].WavKey);
        Assert.All(result.Notes, n => Assert.Equal(DownmixEngine.GroundLane, n.LaneId));
    }

    [Fact]
    public void 한_레인에서_겹치는_홀드는_하나만_남긴다()
    {
        // 서로 다른 건반 레인의 롱노트가 한 레인으로 접히면서 겹치면,
        // 그대로 두면 시작·시작·끝·끝 순서가 되어 짝이 통째로 뒤집힌다.
        var source = Chart(new[]
        {
            Note("11", 1, 0.0, KeyboardNoteKind.LongStart),
            Note("11", 4, 0.0, KeyboardNoteKind.LongEnd),
            Note("12", 2, 0.0, KeyboardNoteKind.LongStart),
            Note("12", 5, 0.0, KeyboardNoteKind.LongEnd),
        }, "11", "12", "13", "14");

        var result = DownmixEngine.Convert(source, TemplateKeys());

        // 반대쪽이 비어 있으므로 둘 다 살아남되, **서로 다른 레인**으로 갈라져야 한다.
        Assert.Equal(2, result.Report.CreatedHolds);
        Assert.Equal(1, result.Report.MovedToOtherLane);
        Assert.Equal(0, result.Report.DroppedOverlappingHold);

        var lanes = result.Notes.Select(n => n.LaneId).Distinct().ToArray();
        Assert.Equal(2, lanes.Length);
    }

    [Fact]
    public void 두_레인이_다_막히면_홀드를_버린다()
    {
        // 겹치는 롱노트 셋. 지상·공중에 하나씩 가고 나면 셋째는 갈 곳이 없다.
        var source = Chart(new[]
        {
            Note("11", 1, 0.0, KeyboardNoteKind.LongStart),
            Note("11", 6, 0.0, KeyboardNoteKind.LongEnd),
            Note("12", 2, 0.0, KeyboardNoteKind.LongStart),
            Note("12", 7, 0.0, KeyboardNoteKind.LongEnd),
            Note("13", 3, 0.0, KeyboardNoteKind.LongStart),
            Note("13", 8, 0.0, KeyboardNoteKind.LongEnd),
        }, "11", "12", "13", "14");

        var result = DownmixEngine.Convert(source, TemplateKeys());

        Assert.Equal(2, result.Report.CreatedHolds);
        Assert.Equal(1, result.Report.DroppedOverlappingHold);

        // 남은 둘은 같은 레인에서 겹치지 않는다.
        foreach (var lane in new[] { DownmixEngine.GroundLane, DownmixEngine.AirLane })
        {
            var times = result.Notes
                .Where(n => n.LaneId == lane)
                .Select(n => n.Measure + n.Position)
                .OrderBy(t => t)
                .ToArray();

            // 홀드 하나뿐이면 시작·끝 두 개만 있어야 한다.
            Assert.True(times.Length <= 2, $"{lane} 레인에 홀드가 둘 이상 겹쳐 들어갔습니다");
        }
    }

    [Fact]
    public void 길이가_0인_롱노트는_버린다()
    {
        var source = Chart(new[]
        {
            Note("11", 1, 0.0, KeyboardNoteKind.LongStart),
            Note("11", 1, 0.0, KeyboardNoteKind.LongEnd),
        }, "11", "12", "13", "14");

        var result = DownmixEngine.Convert(source, TemplateKeys());

        Assert.Empty(result.Notes);
        Assert.Equal(1, result.Report.DroppedZeroLengthHold);
    }

    // ── 통합: 변환 결과가 짝 검사기를 통과하는가 ────────────────────────

    [Fact]
    public void 변환_결과는_홀드_짝_검사를_통과한다()
    {
        var profile = GameProfileCatalog.Default.Find("muse_dash")!;
        var wavTexts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["01"] = "1번 씬 wav폴더\\011001_일반 노트1 지상 노멀_dt1.48.wav",
            ["02"] = "1번 씬 wav폴더\\011004_일반 노트1 공중 노멀_dt1.48.wav",
            ["03"] = "1번 씬 wav폴더\\010201_홀드 지상 시작 노트_dt1.48.wav",
            ["04"] = "1번 씬 wav폴더\\010201_홀드 지상 끝 노트_dt1.48.wav",
            ["05"] = "1번 씬 wav폴더\\010204_홀드 공중 시작 노트_dt1.48.wav",
            ["06"] = "1번 씬 wav폴더\\010204_홀드 공중 끝 노트_dt1.48.wav",
        };

        // 롱노트와 일반 노트가 뒤섞인 건반 채보.
        var notes = new List<KeyboardNote>();
        for (var m = 1; m <= 20; m++)
        {
            notes.Add(Note("11", m, 0.0, m % 4 == 1 ? KeyboardNoteKind.LongStart : KeyboardNoteKind.Normal));
            if (m % 4 == 3)
                notes.Add(Note("11", m, 0.5, KeyboardNoteKind.LongEnd));

            notes.Add(Note("14", m, 0.25));
            notes.Add(Note("12", m, 0.75));
        }

        var source = Chart(notes, "11", "12", "13", "14");
        var result = DownmixEngine.Convert(source, TemplateKeys());

        // 홀드가 0개면 아래 검사가 통째로 공회전한다. 먼저 못 박는다.
        Assert.Equal(5, result.Report.CreatedHolds);
        Assert.True(result.Notes.Count > 60, $"변환된 노트가 {result.Notes.Count}개뿐입니다");

        var pairing = HoldPairingEngine.Pair(result.Notes, wavTexts, profile);
        var errors = pairing.Diagnostics
            .Where(d => d.Severity == HoldDiagnosticSeverity.Error)
            .Select(d => d.DisplayText)
            .ToArray();

        Assert.True(errors.Length == 0, string.Join("\n", errors));
        Assert.Equal(result.Report.CreatedHolds, pairing.Links.Count);
    }
}
