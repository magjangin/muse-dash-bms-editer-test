using System;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// v0.2.54: 무작위 왕복 시험(ChartFuzzTests)이 찾은 것과, 파일 확인을 폴더 목록으로 바꾸며 생긴 문제.
public sealed class ChartFuzzRegressionTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("bms-fuzz-fix-").FullName;

    public void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(_dir))
            File.SetAttributes(file, FileAttributes.Normal);
        Directory.Delete(_dir, recursive: true);
    }

    private BmsParseResult Open(params string[] lines)
    {
        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllLines(path, lines, new UTF8Encoding(false));
        return BmsParser.Parse(path);
    }

    private string[] SaveLines(BmsParseResult r)
    {
        var h = r.Chart.Header;
        return BmsWriter.Write(
                r.Chart, h.Title, h.Artist, h.Genre, r.Bpm, h.Player - 1, h.Rank, h.Level, r.WavItems, Path.Combine(_dir, "chart.bms"))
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

    // 02 는 같은 마디에 두 줄이면 나중 줄이 이긴다.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 갈래_안팎에_같은_마디_길이가_있으면_앞뒤를_지킨다(bool plainFirst)
    {
        string[] block = ["#RANDOM 2", "#IF 1", "#01002:0.5", "#ENDIF", "#ENDRANDOM"];
        string[] plain = ["#01002:0.75"];
        var first = Open(["#WAV01 a.wav", .. plainFirst ? plain : block, .. plainFirst ? block : plain, "#01213:01"]);
        var saved = SaveLines(first);

        Assert.Equal(plainFirst, Array.IndexOf(saved, "#01002:0.75") < Array.IndexOf(saved, "#RANDOM 2"));
        Assert.Equal(first.Chart.MeasureLengths[10], Open(saved).Chart.MeasureLengths[10]);
        Assert.Equal(saved, SaveLines(Open(saved)));
    }

    [Theory]
    [InlineData(FileAttributes.Hidden)]
    [InlineData(FileAttributes.System)]
    public void 숨김이나_시스템_속성이_붙은_키음도_적힌_자리에서_찾는다(FileAttributes attribute)
    {
        var lines = Enumerable.Range(1, 12).Select(i => $"#WAV{i:00} k{i}.wav").ToArray();
        for (var i = 1; i <= 12; i++)
            File.WriteAllBytes(Path.Combine(_dir, $"k{i}.wav"), []);
        File.WriteAllBytes(Path.Combine(_dir, "k9.ogg"), []);
        File.SetAttributes(Path.Combine(_dir, "k9.wav"), attribute);

        var item = Assert.Single(Open(lines).WavItems, w => w.Key == "09");
        Assert.Equal("k9.wav", Path.GetFileName(item.FilePath));
        Assert.False(item.IsPathGuessed);
    }

    // v0.2.55: 확장 생성기(씨앗 5039)가 찾은 것. 블록 밖 오프셋이 0 이면 저장할 때 생략돼서,
    // 다시 열면 갈래 안의 오프셋이 대표값이 되었다.
    [Fact]
    public void 블록_밖_오프셋_0은_갈래_안에_오프셋이_있으면_저장해도_0으로_남는다()
    {
        var first = Open("#BMSEDITER_OFFSET 0", "#RANDOM 2", "#IF 1", "#BMSEDITER_OFFSET 46.7", "#ENDIF", "#ENDRANDOM");
        Assert.Equal(0, first.Chart.Header.AudioOffsetMs);

        var saved = SaveLines(first);
        Assert.Contains("#BMSEDITER_OFFSET 0", saved);
        Assert.Contains("#BMSEDITER_OFFSET 46.7", saved);

        Assert.Equal(0, Open(saved).Chart.Header.AudioOffsetMs);
    }

    [Fact]
    public void 갈래_안_오프셋을_대표값으로_쓰다가_0으로_고치면_저장해도_0이다()
    {
        var first = Open("#RANDOM 2", "#IF 1", "#BMSEDITER_OFFSET 46.7", "#ENDIF", "#ENDRANDOM");
        Assert.Equal(46.7, first.Chart.Header.AudioOffsetMs);

        first.Chart.Header.AudioOffsetMs = 0;

        Assert.Equal(0, Open(SaveLines(first)).Chart.Header.AudioOffsetMs);
    }

    [Fact]
    public void 갈래_안에_오프셋이_없으면_0은_예전처럼_쓰지_않는다()
    {
        var saved = SaveLines(Open("#TITLE t", "#BMSEDITER_OFFSET 0"));

        Assert.DoesNotContain(saved, line => line.StartsWith("#BMSEDITER_OFFSET", StringComparison.Ordinal));
    }

    // v0.2.61: 깨진 차트 모드(씨앗 1)가 찾은 것. 데이터 뒤에 글이 붙은 노트 줄을 두 자리씩 잘라
    // "0 "·"뒤에" 같은 번호의 노트를 만들었고, 저장하면 그 쓰레기가 다시 써지며 노트 자리가 바뀌었다.
    [Theory]
    [InlineData("#00113:0101 뒤에 붙은 글")]
    [InlineData("#00113:01 01")]
    [InlineData("#00113:01,01")]
    public void 영숫자_아닌_글자가_섞인_노트_줄은_노트로_읽지_않고_원문_그대로_저장한다(string line)
    {
        var first = Open("#WAV01 a.wav", line, "#00114:01");

        Assert.Equal("14", Assert.Single(first.Chart.Notes).LaneId);
        Assert.Contains(line, SaveLines(first));

        var second = Open(SaveLines(first));
        Assert.Equal("14", Assert.Single(second.Chart.Notes).LaneId);
        Assert.Contains(line, SaveLines(second));
    }

    [Fact]
    public void 끝의_공백만_있는_노트_줄은_예전처럼_노트로_읽는다()
    {
        var chart = Open("#WAV01 a.wav", "#00113:0101   ").Chart;

        Assert.Equal(2, chart.Notes.Count(n => n.LaneId == "13"));
    }
}
