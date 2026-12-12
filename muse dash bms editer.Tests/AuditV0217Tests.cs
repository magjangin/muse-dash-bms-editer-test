using System;
using System.IO;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// v0.2.17: 설정 파일의 칸 하나가 틀려도 나머지 설정은 살아남는지, 부풀어 오른 설정 파일을 막는지.
public sealed class AuditV0217Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0217-" + Guid.NewGuid().ToString("N"));

    public AuditV0217Tests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    [Fact]
    public void 형식이_틀린_칸만_기본값이_되고_나머지는_살아남는다()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, """
            {
              "VerticalZoom": "아주 크게",
              "KeySoundVolume": 0.5,
              "IsHorizontalView": true,
              "HorizontalZoom": null,
              "RecentFiles": ["a.bms", "b.bms"],
              "FutureOption": { "x": 1 }
            }
            """);

        var settings = AppSettings.Load(path);

        Assert.Equal(10.0, settings.VerticalZoom);
        Assert.Equal(2.0, settings.HorizontalZoom);
        Assert.Equal(0.5, settings.KeySoundVolume);
        Assert.True(settings.IsHorizontalView);
        Assert.Equal(new[] { "a.bms", "b.bms" }, settings.RecentFiles);
        Assert.NotNull(settings.UnknownFields);
        Assert.True(settings.UnknownFields!.ContainsKey("FutureOption"));
        Assert.True(File.Exists(path + ".corrupt.bak"));
    }

    [Fact]
    public void 문법부터_깨진_설정은_기본값으로_돌아가고_백업된다()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ \"KeySoundVolume\": 0.5, ");

        var settings = AppSettings.Load(path);

        Assert.Equal(1.0, settings.KeySoundVolume);
        Assert.True(File.Exists(path + ".corrupt.bak"));
    }

    [Fact]
    public void 비정상적으로_큰_설정_파일은_읽지_않는다()
    {
        var path = Path.Combine(_dir, "settings.json");
        using (var stream = File.Create(path))
        {
            stream.SetLength(AppSettings.MaxSettingsBytes + 1);
        }

        var settings = AppSettings.Load(path);

        Assert.Equal(10.0, settings.VerticalZoom);
        Assert.True(File.Exists(path + ".corrupt.bak"));
    }
}
