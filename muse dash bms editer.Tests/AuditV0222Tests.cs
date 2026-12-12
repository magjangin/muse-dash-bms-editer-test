using System;
using System.IO;
using System.Linq;
using bms_editer.Services;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// v0.2.22: 번호의 대소문자를 구분하는 #BASE 62 차트를 열어 저장하면 키음이 합쳐지던 문제.
public sealed class AuditV0222Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0222-" + Guid.NewGuid().ToString("N"));

    public AuditV0222Tests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    private string WriteChart(string text)
    {
        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllText(path, text);
        return path;
    }

    [Theory]
    [InlineData("#WAVaa a.wav\r\n#WAVAA b.wav\r\n#00113:aaAA\r\n")]
    [InlineData("#WAV01 a.wav\r\n#00101:0a00\r\n")]
    [InlineData("#BPMaa 150\r\n#00108:01\r\n")]
    public void 대소문자를_구분하는_번호를_쓰면_이유를_알리고_열지_않는다(string body)
    {
        var path = WriteChart("#BPM 120\r\n#BASE 62\r\n" + body);
        var vm = new MainWindowViewModel { Title = "하던 작업" };

        Assert.False(vm.LoadBms(path));
        Assert.Contains("#BASE 62", vm.LastErrorMessage);
        Assert.Equal("하던 작업", vm.Title);
        vm.Dispose();
    }

    [Theory]
    [InlineData("#BASE 62\r\n#TITLE lower\r\n#WAV0A lower.wav\r\n#00103:8c\r\n#00113:0A\r\n")]
    [InlineData("#WAVaa a.wav\r\n#00113:aa\r\n")]
    public void 대소문자_구분이_필요_없으면_그대로_연다(string body)
    {
        var parsed = BmsParser.Parse(WriteChart("#BPM 120\r\n" + body));
        Assert.Single(parsed.Chart.Notes);
    }

    // 건반 BMS 가져오기도 같은 파서를 지난다.
    [Fact]
    public void 건반_차트_읽기도_같은_이유로_막는다()
    {
        var path = WriteChart("#BPM 120\r\n#BASE 62\r\n#WAVaa a.wav\r\n#00111:aa\r\n");
        var ex = Assert.Throws<NotSupportedException>(() => Services.Downmix.KeyboardChartReader.ReadWithChart(path));
        Assert.Contains("#BASE 62", ex.Message);
    }

    // 읽기에 실패하면 예외로 빠지지 않고 사유를 남긴다. 예전에는 일부 예외만 받았다.
    [Fact]
    public async System.Threading.Tasks.Task 건반_가져오기는_못_읽는_파일의_사유를_알린다()
    {
        using var vm = new MainWindowViewModel();
        var path = WriteChart("#BPM 120\r\n#BASE 62\r\n#WAVaa a.wav\r\n#00111:aa\r\n");
        Assert.Null(await vm.ImportKeyboardChartAsync(path));
        Assert.Contains("#BASE 62", vm.LastErrorMessage);

        var huge = Path.Combine(_dir, "huge.bms");
        using (var stream = File.Create(huge))
            stream.SetLength(51L * 1024 * 1024);
        Assert.Null(await vm.ImportKeyboardChartAsync(huge));
        Assert.Contains("50MB", vm.LastErrorMessage);
    }
}
