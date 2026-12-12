using System;
using System.IO;
using System.Linq;
using bms_editer.Models;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// v0.2.23: 서로 다른 갈래(#IF 1 과 #IF 2)가 같은 자리를 쓰는 차트에서 노트 이동·복제가 거부되던 문제.
public sealed class AuditV0223Tests : IDisposable
{
    private const string TwoBranches =
        "#RANDOM 2\r\n#IF 1\r\n#00113:01\r\n#ENDIF\r\n#IF 2\r\n#00113:01\r\n#ENDIF\r\n#ENDRANDOM\r\n";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0223-" + Guid.NewGuid().ToString("N"));
    private readonly MainWindowViewModel _vm = new();

    public AuditV0223Tests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        _vm.Dispose();
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    private void Load(string body)
    {
        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllText(path, "#BPM 120\r\n#WAV01 a.wav\r\n" + body);
        Assert.True(_vm.LoadBms(path), _vm.LastErrorMessage);
    }

    [Fact]
    public void 두_갈래가_같은_자리를_써도_둘_다_복제되고_각자_갈래에_남는다()
    {
        Load(TwoBranches);

        Assert.Equal(new NoteCopyResult(2, 0, 0), _vm.CopyNotesByMeasureOffset(_vm.Notes, 2));

        var saved = Path.Combine(_dir, "saved.bms");
        Assert.True(_vm.SaveBms(saved), _vm.LastErrorMessage);
        var lines = File.ReadAllLines(saved);
        foreach (var opener in new[] { "#IF 1", "#IF 2" })
        {
            // 새 노트는 갈래를 연 줄 바로 뒤에 들어가므로 줄 순서는 따지지 않는다.
            var branch = lines.SkipWhile(l => l != opener).Skip(1).TakeWhile(l => l != "#ENDIF").Order().ToArray();
            Assert.Equal(new[] { "#00113:01", "#00313:01" }, branch);
        }
    }

    [Fact]
    public void 두_갈래가_같은_자리를_써도_함께_옮길_수_있다()
    {
        Load(TwoBranches);

        _vm.SetNoteSelection(_vm.Notes);
        _vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.LaneNext);

        Assert.All(_vm.Notes, note => Assert.Equal("14", note.LaneId));
    }

    [Fact]
    public void 블록_밖_노트_위로는_옮기지도_복제하지도_않는다()
    {
        Load("#00114:01\r\n#00213:01\r\n#RANDOM 2\r\n#IF 1\r\n#00113:01\r\n#ENDIF\r\n#ENDRANDOM\r\n");

        _vm.SetNoteSelection(_vm.Notes.Where(note => note.BranchId > 0).ToArray());
        _vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.LaneNext);

        Assert.Equal("13", _vm.Notes.Single(note => note.BranchId > 0).LaneId);
        Assert.Equal(new NoteCopyResult(0, 1, 0), _vm.CopyNotesByMeasureOffset(_vm.SelectedNotes, 1));
    }

    [Fact]
    public void 파일에서부터_겹쳐_있던_노트가_섞여도_선택을_옮길_수_있다()
    {
        Load("#00113:01\r\n#00113:01\r\n#00213:01\r\n");

        _vm.SetNoteSelection(_vm.Notes);
        _vm.MoveSelectedNotesCommand.Execute(NoteMoveDirection.LaneNext);

        Assert.Equal(3, _vm.Notes.Count(note => note.LaneId == "14"));
    }
}
