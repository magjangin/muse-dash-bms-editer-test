using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// v0.2.24: 검색 창 번호 범위를 잘못 적으면 범위가 풀려 작업이 차트 전체에 걸리던 문제.
public sealed class AuditV0224Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0224-" + Guid.NewGuid().ToString("N"));
    private readonly MainWindowViewModel _vm = new();
    private readonly NoteSearchViewModel _search;

    public AuditV0224Tests()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllText(path, "#BPM 120\r\n#WAV01 011001_a.wav\r\n#WAV02 b.wav\r\n#WAV03 c.wav\r\n#00113:01020300\r\n");
        Assert.True(_vm.LoadBms(path), _vm.LastErrorMessage);
        _vm.ConfirmAsync = _ => Task.FromResult(true);
        _search = new NoteSearchViewModel(_vm);
    }

    public void Dispose()
    {
        _search.Dispose();
        _vm.Dispose();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    [Theory]
    [InlineData("ㅁ2", "02")]
    [InlineData("02", "0-")]
    public async Task 읽을_수_없는_번호면_아무_작업도_하지_않고_이유를_알린다(string from, string to)
    {
        _search.WavKeyFrom = from;
        _search.WavKeyTo = to;
        _search.ReplacementWavKey = "09";

        foreach (var command in new[]
                 {
                     _search.SelectMatchesCommand, _search.DeleteMatchesCommand, _search.CopyMatchesCommand,
                     _search.ReplaceWavKeyCommand, _search.ConvertSceneCommand, _search.ConvertSpeedCommand,
                 })
        {
            _search.StatusMessage = "";
            if (command is CommunityToolkit.Mvvm.Input.IAsyncRelayCommand asyncCommand)
                await asyncCommand.ExecuteAsync(null);
            else
                command.Execute(null);

            Assert.Contains("읽을 수 없습니다", _search.StatusMessage);
        }

        Assert.Equal(new[] { "01", "02", "03" }, _vm.Notes.Select(n => n.WavKey));
        Assert.Empty(_vm.SelectedNotes);
    }

    [Theory]
    [InlineData("", "02", 2)]
    [InlineData("02", " ", 2)]
    [InlineData("", "", 3)]
    [InlineData("02", "02", 1)]
    [InlineData("03", "02", 2)]
    public void 비워_둔_칸은_제한_없음이다(string from, string to, int expected)
    {
        _search.WavKeyFrom = from;
        _search.WavKeyTo = to;
        Assert.Equal(expected, _search.FindMatches().Count);
    }
}
