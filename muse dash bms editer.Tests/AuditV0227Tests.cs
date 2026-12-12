using System;
using System.IO;
using System.Linq;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// v0.2.27: 키음마다 File.Exists 를 부르던 것을 폴더 목록 한 번으로 바꿨다. 답이 File.Exists 와 같아야 한다.
public sealed class AuditV0227Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0227-" + Guid.NewGuid().ToString("N"));

    public AuditV0227Tests()
    {
        Directory.CreateDirectory(Path.Combine(_dir, "1번 씬", "folder.wav"));
        foreach (var name in new[] { "Kick.wav", "긴 이름의 키음 파일입니다.wav", "숨김.wav", "noext" })
            File.WriteAllText(Path.Combine(_dir, "1번 씬", name), "");
        File.SetAttributes(Path.Combine(_dir, "1번 씬", "숨김.wav"), FileAttributes.Hidden | FileAttributes.System);
        File.WriteAllText(Path.Combine(_dir, "top.wav"), "");
    }

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_dir, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }))
                File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException) { }
    }

    [Fact]
    public void 폴더_목록으로_찾아도_File_Exists_와_답이_같다()
    {
        string[] paths =
        [
            @"1번 씬\Kick.wav", "1번 씬/kick.WAV", @"1번 씬\없음.wav", @"1번 씬\숨김.wav", @"1번 씬\folder.wav",
            @"1번 씬\noext", @"1번 씬\Kick.wav.", @"1번 씬\Kick.wav ", @"1번 씬\KICK~1.WAV", @"1번 씬\..\top.wav",
            "top.wav", @"없는 폴더\a.wav", @".\top.wav", "긴 이름의 키음 파일입니다.wav", @"1번 씬\긴 이름의 키음 파일입니다.wav",
        ];

        // 처음 몇 번은 하나씩 묻고 그 뒤로 목록을 쓴다. 두 갈래를 다 지나게 여러 번 돌린다.
        var media = new BmsParser.MediaLookup(_dir);
        for (var round = 0; round < 12; round++)
        {
            foreach (var path in paths)
            {
                var full = Path.GetFullPath(Path.Combine(_dir, path));
                Assert.True(File.Exists(full) == media.Exists(full), $"{round}회째 {path}: {media.Exists(full)}");
            }
        }
    }

    [Fact]
    public void 키음이_많은_차트도_있는_것과_없는_것을_가린다()
    {
        var lines = Enumerable.Range(1, 40).Select(i =>
            $"#WAV{WavKey.Format(i, 2)} " + (i % 2 == 0 ? @"1번 씬\Kick.wav" : $@"1번 씬\missing{i}.wav"));
        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllText(path, "#BPM 120\r\n" + string.Join("\r\n", lines) + "\r\n#00113:01\r\n");

        var items = BmsParser.Parse(path).WavItems;

        Assert.Equal(40, items.Count);
        Assert.Equal(20, items.Count(w => w.IsFileMissing));
        Assert.All(items, w => Assert.Equal(!File.Exists(w.FilePath), w.IsFileMissing));
    }
}
