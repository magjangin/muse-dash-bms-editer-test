using System;
using System.IO;
using System.Linq;
using bms_editer.Services;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// v0.2.20: 조건 블록(#IF·#SWITCH) 갈래 안의 헤더가 저장할 때 블록 밖으로 옮겨지던 문제.
public sealed class AuditV0220Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0220-" + Guid.NewGuid().ToString("N"));

    public AuditV0220Tests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    private const string Branched =
        "#TITLE outer\n#BPM 120\n#WAV01 kick.wav\n" +
        "#RANDOM 2\n" +
        "#IF 1\n#TITLE first\n#WAV02 a.wav\n#BPM05 200\n#00113:0102\n#ENDIF\n" +
        "#IF 2\n#TITLE second\n#WAV02 b.wav\n#BPM05 90\n#00114:0201\n#ENDIF\n" +
        "#ENDRANDOM\n#00213:01\n";

    private string WriteChart(string text, string name = "chart.bms")
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    private static string Save(BmsParseResult r, string path) => BmsWriter.Write(
        r.Chart, r.Chart.Header.Title, r.Chart.Header.Artist, r.Chart.Header.Genre, r.Bpm,
        r.Chart.Header.Player - 1, r.Chart.Header.Rank, r.Chart.Header.Level, r.WavItems, path);

    private static string[] Lines(string text) =>
        text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();

    // #IF n 부터 짝이 되는 #ENDIF 까지.
    private static string[] Branch(string[] lines, string open)
    {
        var from = Array.IndexOf(lines, open);
        return lines.Skip(from + 1).TakeWhile(l => l != "#ENDIF").ToArray();
    }

    [Fact]
    public void 갈래마다_다른_키음과_제목이_저장해도_그_갈래에_남는다()
    {
        var path = WriteChart(Branched);
        var saved = Lines(Save(BmsParser.Parse(path), path));

        Assert.Equal(new[] { "#TITLE first", "#WAV02 a.wav", "#BPM05 200", "#00113:0102" }, Branch(saved, "#IF 1"));
        Assert.Equal(new[] { "#TITLE second", "#WAV02 b.wav", "#BPM05 90", "#00114:0201" }, Branch(saved, "#IF 2"));

        // 블록 밖에는 원래 있던 것만 있다.
        var outside = saved.TakeWhile(l => l != "#RANDOM 2").ToArray();
        Assert.Contains("#TITLE outer", outside);
        Assert.Contains("#WAV01 kick.wav", outside);
        Assert.DoesNotContain(outside, l => l.StartsWith("#WAV02") || l.StartsWith("#BPM05"));
    }

    [Fact]
    public void 두_번_저장해도_내용이_같다()
    {
        var path = WriteChart(Branched);
        var once = Save(BmsParser.Parse(path), path);
        File.WriteAllText(path, once);
        Assert.Equal(once, Save(BmsParser.Parse(path), path));
    }

    [Fact]
    public void 화면과_재생에는_블록_밖_값을_먼저_쓰고_없으면_첫_갈래를_쓴다()
    {
        var result = BmsParser.Parse(WriteChart(Branched));
        Assert.Equal("outer", result.Chart.Header.Title);
        Assert.Equal(120, result.Bpm);
        Assert.EndsWith("a.wav", result.Chart.WavTable["02"]);
        Assert.Equal(200, result.Chart.BpmTable["05"]);
        Assert.Single(result.WavItems, w => w.Key == "02");
        Assert.True(result.WavItems.Single(w => w.Key == "02").IsConditional);
        Assert.False(result.WavItems.Single(w => w.Key == "01").IsConditional);
    }

    [Fact]
    public void 세_자리_번호로_넓어지면_갈래_안의_번호도_같이_넓어진다()
    {
        var path = WriteChart("#BPM 120\n#WAV001 k.wav\n#IF 1\n#WAV02 a.wav\n#00113:001002\n#ENDIF\n");
        var saved = Lines(Save(BmsParser.Parse(path), path));
        Assert.Contains("#WAV002 a.wav", Branch(saved, "#IF 1"));
    }

    [Fact]
    public void 갈래_키음을_지우면_저장에서_빠지고_되돌리면_그_자리에_돌아온다()
    {
        var path = WriteChart(Branched);
        File.WriteAllText(Path.Combine(_dir, "new.wav"), "");
        var vm = new MainWindowViewModel { ConfirmAsync = _ => System.Threading.Tasks.Task.FromResult(true) };
        Assert.True(vm.LoadBms(path));
        vm.SelectedWavItem = vm.WavList.Single(w => w.Key == "02");
        vm.RemoveWavCommand.Execute(null);

        var target = Path.Combine(_dir, "out.bms");
        Assert.True(vm.SaveBms(target));
        Assert.DoesNotContain(Lines(File.ReadAllText(target)), l => l.StartsWith("#WAV02"));

        // 새 키음이 지운 번호를 물려받으면 갈래 안에서는 옛 소리가 난다.
        Assert.True(vm.AddWav(Path.Combine(_dir, "new.wav")));
        Assert.Equal("03", vm.SelectedWavItem!.Key);

        while (vm.CanUndo) vm.UndoCommand.Execute(null);
        Assert.True(vm.SaveBms(target));
        Assert.Contains("#WAV02 a.wav", Branch(Lines(File.ReadAllText(target)), "#IF 1"));
        Assert.Contains("#WAV02 b.wav", Branch(Lines(File.ReadAllText(target)), "#IF 2"));
        vm.Dispose();
    }
}
