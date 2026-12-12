using System;
using System.IO;
using System.Linq;
using bms_editer.Models;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// v0.2.26: 음원이 끝난 뒤의 노트가 아무 말 없이 화면에서 빠지던 문제.
public sealed class AuditV0226Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0226-" + Guid.NewGuid().ToString("N"));
    private readonly MainWindowViewModel _vm = new();

    public AuditV0226Tests()
    {
        Directory.CreateDirectory(_dir);

        // 120 BPM 이면 한 마디 2초. 5·6·9마디에 노트가 있다.
        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllText(path, "#BPM 120\r\n#WAV01 a.wav\r\n#00513:01\r\n#00613:01\r\n#00914:0001\r\n");
        Assert.True(_vm.LoadBms(path), _vm.LastErrorMessage);
    }

    public void Dispose()
    {
        _vm.Dispose();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    [Theory]
    [InlineData(0.0, null)]                                  // 음원이 없으면 마디 수가 격자 길이다
    [InlineData(60.0, null)]
    [InlineData(19.0, null)]                                 // 마지막 노트(9.5마디 = 19초)가 정확히 곡 끝
    [InlineData(18.9, "⚠ 음원 끝 뒤 노트 1개 (9마디부터)")]
    [InlineData(11.0, "⚠ 음원 끝 뒤 노트 2개 (6마디부터)")]
    public void 음원_끝_뒤에_남은_노트를_센다(double duration, string? expected)
    {
        _vm.OggDurationSeconds = duration;

        Assert.Equal(expected, _vm.NotesPastAudioText);
        Assert.Equal(expected is not null, _vm.HasNotesPastAudio);
    }

    [Fact]
    public void 편집과_되돌리기와_BPM_변경을_따라간다()
    {
        _vm.OggDurationSeconds = 11.0;
        var changed = 0;
        _vm.PropertyChanged += (_, e) => changed += e.PropertyName == nameof(MainWindowViewModel.NotesPastAudioText) ? 1 : 0;

        _vm.DeleteNotes(_vm.Notes.Where(n => n.Measure >= 6).ToArray());
        Assert.Null(_vm.NotesPastAudioText);

        _vm.UndoCommand.Execute(null);
        Assert.Contains("2개", _vm.NotesPastAudioText);

        // 빨라지면 같은 마디가 더 앞 시각이 된다.
        _vm.Bpm = 240;
        Assert.Null(_vm.NotesPastAudioText);
        Assert.Equal(3, changed);
    }
}
