using System;
using System.Globalization;
using System.IO;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// v0.2.35: 풀코스 감사에서 보강한 파일명 예약 장치명/끝 점 정규화, NoteIconImporter ASCII 정규식, InvariantCulture 파싱 회귀 테스트.
public sealed class AuditV0235Tests
{
    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("con.remix", "_con.remix")]
    [InlineData("NUL .bms", "_NUL .bms")]
    [InlineData("PRN", "_PRN")]
    [InlineData("AUX", "_AUX")]
    [InlineData("CONIN$", "_CONIN$")]
    [InlineData("CONOUT$", "_CONOUT$")]
    [InlineData("COM1", "_COM1")]
    [InlineData("LPT9.txt", "_LPT9.txt")]
    [InlineData("Title . . ", "Title")]
    [InlineData("...", "chart")]
    [InlineData("   ", "chart")]
    public void ToSafeFileName은_예약_장치명과_끝_점_공백을_정규화한다(string input, string expected)
    {
        Assert.Equal(expected, MainWindow.ToSafeFileName(input));
    }

    [Theory]
    [InlineData("Normal Title", "Normal Title")]
    [InlineData("A:B?C/D", "A_B_C_D")]
    public void ToSafeFileName은_일반_제목과_금지_문자_치환을_유지한다(string input, string expected)
    {
        Assert.Equal(expected, MainWindow.ToSafeFileName(input));
    }

    [Fact]
    public void NoteIconImporter는_비ASCII_숫자_폴더와_파일명을_거부한다()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"bms-audit-0235-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var arabicSceneDir = Path.Combine(tempRoot, "장면٠١");
            Directory.CreateDirectory(arabicSceneDir);
            Assert.False(NoteIconImporter.LooksLikeSource(tempRoot));

            var arabicNoteFile = Path.Combine(tempRoot, "٠١٠٥_road.png");
            File.WriteAllBytes(arabicNoteFile, []);
            Assert.False(NoteIconImporter.LooksLikeSource(tempRoot));

            var asciiNoteFile = Path.Combine(tempRoot, "0105_road.png");
            File.WriteAllBytes(asciiNoteFile, []);
            Assert.True(NoteIconImporter.LooksLikeSource(tempRoot));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void WavTraitFilter는_로캘과_무관하게_씬과_속도_번호를_파싱한다()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var filter = new WavTraitFilter(() => { });
            filter.Rebuild(
            [
                new BmsWavItem { Key = "01", FilePath = "011001_normal.wav" },
                new BmsWavItem { Key = "02", FilePath = "011002_normal.wav" },
                new BmsWavItem { Key = "03", FilePath = "021001_normal.wav" },
            ]);

            filter.SceneFilter = "1번 씬";
            filter.SpeedFilter = "스피드2";

            Assert.False(filter.Passes(new BmsWavItem { Key = "01", FilePath = "011001_normal.wav" }));
            Assert.True(filter.Passes(new BmsWavItem { Key = "02", FilePath = "011002_normal.wav" }));
            Assert.False(filter.Passes(new BmsWavItem { Key = "03", FilePath = "021001_normal.wav" }));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}
