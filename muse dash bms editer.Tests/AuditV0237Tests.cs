using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.Services.Downmix;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// v0.2.37: 형제 편집기끼리 같은 시험을 물려 찾은 문제들.
public sealed class AuditV0237Tests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("bms-audit-sibling-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    private string Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    // 예전 2번 편집기는 연결이 남아서, 가져온 뒤 Ctrl+S 를 누르면 원래 열어 둔 차트를 덮어썼다.
    [Fact]
    public async Task 건반_BMS를_가져오면_열려_있던_차트_파일과의_연결이_끊긴다()
    {
        var opened = Write("opened.bms", "#TITLE mine\r\n#BPM 120\r\n#WAV01 a.wav\r\n#00113:01\r\n");
        var keyboard = Write("keys.bms", "#TITLE keys\r\n#BPM 150\r\n#WAV01 k.wav\r\n#00111:01000100\r\n#00112:00010001\r\n");
        using var vm = new MainWindowViewModel { ConfirmAsync = _ => Task.FromResult(true) };
        Assert.True(vm.LoadBms(opened), vm.LastErrorMessage);
        Assert.Equal(opened, vm.CurrentFilePath);

        var report = await vm.ImportKeyboardChartAsync(keyboard);

        Assert.True(report is not null, vm.LastErrorMessage);
        Assert.Null(vm.CurrentFilePath);
        vm.MarkClean();
    }

    // 2번 편집기에만 있던 방어. 무한대 BPM 을 그대로 받으면 가져온 차트의 BPM 이 무한대가 된다.
    [Fact]
    public void 건반_차트의_무한대_BPM은_받지_않는다()
    {
        var chart = KeyboardChartReader.Read(Write("inf.bms", "#TITLE t\r\n#BPM Infinity\r\n#00111:01\r\n"));
        Assert.Equal(120.0, chart.Bpm);
    }

    [Fact]
    public void 자리가_숫자가_아닌_노트는_저장하지_않고_나머지는_그대로_쓴다()
    {
        var chart = new BmsChart();
        chart.Notes.Add(new BmsNote { Measure = 0, Position = double.NaN, LaneId = "13", WavKey = "01" });
        chart.Notes.Add(new BmsNote { Measure = 0, Position = 0.5, LaneId = "13", WavKey = "02" });

        var text = BmsWriter.Write(chart, "t", "", "", 120, 0, 2, "", Array.Empty<BmsWavItem>(), string.Empty);

        Assert.Contains("#00013:0002", text);
        Assert.Single(text.Split('\n').Where(line => line.StartsWith("#00013:", StringComparison.Ordinal)));
    }
}
