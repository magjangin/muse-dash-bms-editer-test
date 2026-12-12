using System;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// v0.2.30: 무작위 왕복 시험(ChartFuzzTests)이 찾은 저장·열기 문제.
public sealed class AuditV0230Tests
{
    private static readonly string Dir = Path.Combine(Path.GetTempPath(), "bms-audit-0230-none");

    private static BmsParseResult Open(params string[] lines) =>
        BmsParser.ParseLines(lines, new UTF8Encoding(false), Dir);

    private static string[] SaveLines(BmsParseResult r)
    {
        var h = r.Chart.Header;
        return BmsWriter.Write(
                r.Chart, h.Title, h.Artist, h.Genre, r.Bpm, h.Player - 1, h.Rank, h.Level, r.WavItems, Path.Combine(Dir, "chart.bms"))
            .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact]
    public void 세자리_차트에서_정의_안_된_번호만_있는_줄도_세자리로_읽는다()
    {
        var chart = Open("#WAV006 a.wav", "#00114:000000000001", "#00113:006000").Chart;

        var undefined = Assert.Single(chart.Notes, n => n.LaneId == "14");
        Assert.Equal("001", undefined.WavKey);
        Assert.Equal(0.75, undefined.Position, 6);
        Assert.Equal("006", Assert.Single(chart.Notes, n => n.LaneId == "13").WavKey);
    }

    [Fact]
    public void 두자리와_세자리가_섞인_차트는_예전처럼_표를_보고_고른다()
    {
        var chart = Open("#WAV006 a.wav", "#WAV0A b.wav", "#00113:00000A", "#00114:000006").Chart;

        Assert.Equal("0A", Assert.Single(chart.Notes, n => n.LaneId == "13").WavKey);
        Assert.Equal("006", Assert.Single(chart.Notes, n => n.LaneId == "14").WavKey);
    }

    [Fact]
    public void 사이에_다른_줄이_끼고_마디가_거꾸로여도_RANDOM_이_IF_보다_먼저_나간다()
    {
        var saved = SaveLines(Open(
            "#WAV01 a.wav",
            "#00913:01",
            "#RANDOM 2",
            "#00313:01",
            "#IF 1",
            "#00314:01",
            "#ENDIF",
            "#ENDRANDOM"));

        Assert.Equal(
            ["#RANDOM 2", "#IF 1", "#00314:01", "#ENDIF", "#ENDRANDOM"],
            saved.Where(l => l.StartsWith("#RANDOM") || l.StartsWith("#IF") || l.StartsWith("#END") || l.StartsWith("#00314")));
    }

    // 02 는 같은 마디에 두 줄이면 나중 줄이 이긴다.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 갈래_안팎에_같은_마디_길이가_있으면_앞뒤를_지킨다(bool plainFirst)
    {
        string[] block = ["#RANDOM 2", "#IF 1", "#01002:0.5", "#ENDIF", "#ENDRANDOM"];
        string[] plain = ["#01002:0.75"];
        var first = plainFirst
            ? Open(["#WAV01 a.wav", .. plain, "#00213:01", .. block])
            : Open(["#WAV01 a.wav", "#01213:01", .. block, .. plain]);
        var saved = SaveLines(first);

        Assert.Equal(plainFirst, Array.IndexOf(saved, "#01002:0.75") < Array.IndexOf(saved, "#RANDOM 2"));
        Assert.Equal(first.Chart.MeasureLengths[10], Open(saved).Chart.MeasureLengths[10]);
        Assert.Equal(saved, SaveLines(Open(saved)));
    }
}
