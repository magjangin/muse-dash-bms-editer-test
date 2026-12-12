using System;
using System.IO;
using System.Linq;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// v0.2.21: 열었다 저장만 해도 #WAV 경로의 구분자가 '\' 로 바뀌던 문제.
public sealed class AuditV0221Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0221-" + Guid.NewGuid().ToString("N"));

    public AuditV0221Tests()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "sounds"));
        File.WriteAllText(Path.Combine(_dir, "sounds", "Kick.wav"), "");
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    private string[] SavedWavLines(string wavText, string? outputPath = null)
    {
        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllText(path, $"#BPM 120\r\n#WAV01 {wavText}\r\n#00113:01\r\n");
        var r = BmsParser.Parse(path);
        var saved = BmsWriter.Write(r.Chart, "", "", "", r.Bpm, 0, 2, "", r.WavItems, outputPath ?? path);
        return saved.Split("\r\n").Where(l => l.StartsWith("#WAV")).ToArray();
    }

    [Theory]
    [InlineData("sounds/Kick.wav")]
    [InlineData(@"sounds\Kick.wav")]
    [InlineData("sounds/kick.WAV")]        // 대소문자가 달라도 적힌 그대로
    [InlineData("./sounds/Kick.wav")]
    [InlineData("sounds/없는파일.wav")]
    public void 적힌_상대_경로를_그대로_쓴다(string written) =>
        Assert.Equal(new[] { "#WAV01 " + written }, SavedWavLines(written));

    [Fact]
    public void 절대_경로는_상대_경로로_바꾼다() =>
        Assert.Equal(new[] { @"#WAV01 sounds\Kick.wav" }, SavedWavLines(Path.Combine(_dir, "sounds", "Kick.wav")));

    [Fact]
    public void 다른_폴더에_저장하면_같은_파일을_가리키는_새_경로를_쓴다()
    {
        var other = Path.Combine(_dir, "copy", "chart.bms");
        Assert.Equal(new[] { @"#WAV01 ..\sounds\Kick.wav" }, SavedWavLines("sounds/Kick.wav", other));
    }
}
