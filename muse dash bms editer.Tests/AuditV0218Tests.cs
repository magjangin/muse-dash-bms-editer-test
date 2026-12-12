using System;
using System.IO;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// v0.2.18: 자동 저장 복구가 망가진 마지막 판·부풀어 오른 meta.json 에 끌려가지 않는지.
public sealed class AuditV0218Tests : IDisposable
{
    private readonly string _dataRoot = Path.Combine(Path.GetTempPath(), "bms-audit-0218-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dataRoot, recursive: true); }
        catch (IOException) { }
    }

    private string NewCrashedSession(AutoSaveStore store)
    {
        var folder = Path.Combine(store.AutoSaveRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    [Fact]
    public void 마지막_판이_0바이트면_그_앞의_성한_판을_복구한다()
    {
        using var store = new AutoSaveStore(_dataRoot);
        var folder = NewCrashedSession(store);
        var good = Path.Combine(folder, "20261212-100000.bms");
        var empty = Path.Combine(folder, "20261212-100100.bms");
        File.WriteAllText(good, "#TITLE 성한 판\r\n#00113:01\r\n");
        File.WriteAllBytes(empty, Array.Empty<byte>());

        using var scanner = new AutoSaveStore(_dataRoot);
        var entry = Assert.Single(scanner.FindRecoverable());

        Assert.Equal(good, entry.ChartFile);
    }

    [Fact]
    public void 모든_판이_0바이트면_복구_목록에_올리지_않는다()
    {
        using var store = new AutoSaveStore(_dataRoot);
        var folder = NewCrashedSession(store);
        File.WriteAllBytes(Path.Combine(folder, "20261212-100100.bms"), Array.Empty<byte>());

        using var scanner = new AutoSaveStore(_dataRoot);
        Assert.Empty(scanner.FindRecoverable());
    }

    [Fact]
    public void 부풀어_오른_meta_는_읽지_않고_제목_없음으로_살린다()
    {
        using var store = new AutoSaveStore(_dataRoot);
        var folder = NewCrashedSession(store);
        File.WriteAllText(Path.Combine(folder, "20261212-100000.bms"), "#00113:01\r\n");
        using (var meta = File.Create(Path.Combine(folder, "meta.json")))
        {
            meta.SetLength(AutoSaveStore.MaxMetaBytes + 1);
        }

        using var scanner = new AutoSaveStore(_dataRoot);
        var entry = Assert.Single(scanner.FindRecoverable());

        Assert.Null(entry.Meta.OriginalPath);
        Assert.Equal(-1, entry.Meta.NoteCount);
    }
}
