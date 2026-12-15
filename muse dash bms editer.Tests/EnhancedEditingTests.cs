using System;
using System.Linq;
using Avalonia;
using bms_editer.Models;
using bms_editer.ViewModels;
using bms_editer.Views.Controls;
using Xunit;

namespace bms_editer.Tests;

public sealed class EnhancedEditingTests
{
    private static MainWindowViewModel CreateVmWithWavs(params (string Key, string FileName)[] wavs)
    {
        var vm = new MainWindowViewModel();
        foreach (var (key, fileName) in wavs)
        {
            vm.Chart.WavTable[key] = fileName;
            vm.WavList.Add(new BmsWavItem { Key = key, FilePath = fileName, SourceText = fileName });
        }

        if (vm.WavList.Count > 0)
            vm.SelectedWavItem = vm.WavList[0];

        return vm;
    }

    [Fact]
    public void FreePlacement_Allows_LastMeasure_End_Beyond_OneSplit()
    {
        var grid = new NoteGridControl
        {
            Lanes = LaneDefinition.CreateDefault(),
            MeasureCount = 4,
            BeatSplit = 4,
            SnapToGrid = false,
            RowHeight = 120,
            VerticalZoom = 1.0,
            HorizontalZoom = 1.0,
            LaneWidth = 40,
            Bpm = 120,
            IsHorizontalView = false,
        };

        // 세로 뷰에서 y=0 근처는 마지막 마디(3번 마디)의 끝(100%)에 가깝다.
        var timelineHeight = 4 * 120.0;
        var nearEndY = timelineHeight * 0.025; // 97.5% 지점 -> 마디 3의 0.90 위치
        var placed = grid.PlacementAt(new Point(20, nearEndY));

        Assert.NotNull(placed);
        Assert.Equal(3, placed.Measure);
        Assert.True(placed.Position > 0.85, $"기대: > 0.85, 실제: {placed.Position}");
    }

    [Fact]
    public void Clipboard_Copy_Cut_Paste_And_SelectAll_Work_With_Undo()
    {
        var vm = CreateVmWithWavs(("01", "01.wav"));
        vm.Bpm = 120; // 1마디 = 2초
        vm.MeasureCount = 8;
        vm.BeatSplit = 4;
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 0, 0.0));
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("14", 0, 0.25));

        vm.SelectAllNotesCommand.Execute(null);
        Assert.Equal(2, vm.SelectedNotes.Count);

        vm.CopySelectedNotesCommand.Execute(null);
        Assert.True(vm.CanPasteNotes);

        // 커서를 2마디 시작(4.0초)으로 이동 후 붙여넣기
        vm.PlaybackPositionSeconds = 4.0;
        vm.PasteNotesAtCursorCommand.Execute(null);

        Assert.Equal(4, vm.Chart.Notes.Count);
        Assert.Contains(vm.Chart.Notes, n => n.Measure == 2 && n.LaneId == "13" && Math.Abs(n.Position - 0.0) < 1e-6);
        Assert.Contains(vm.Chart.Notes, n => n.Measure == 2 && n.LaneId == "14" && Math.Abs(n.Position - 0.25) < 1e-6);

        // Undo 시 붙여넣기 취소
        vm.UndoCommand.Execute(null);
        Assert.Equal(2, vm.Chart.Notes.Count);

        // Cut 후 다른 마디로 Paste
        vm.SelectAllNotesCommand.Execute(null);
        vm.CutSelectedNotesCommand.Execute(null);
        Assert.Empty(vm.Chart.Notes);

        vm.PlaybackPositionSeconds = 2.0; // 1마디 시작
        vm.PasteNotesAtCursorCommand.Execute(null);
        Assert.Equal(2, vm.Chart.Notes.Count);
        Assert.All(vm.Chart.Notes, n => Assert.Equal(1, n.Measure));
    }

    [Fact]
    public void Mirror_And_Quantize_Transform_SelectedNotes_Safely()
    {
        var vm = CreateVmWithWavs(("01", "01.wav"));
        vm.BeatSplit = 4;
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 1, 0.26));
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("16", 1, 0.51));
        var ground = vm.Chart.Notes[0];
        var scratch = vm.Chart.Notes[1];
        vm.SetNoteSelection(new[] { ground, scratch });

        // 16(스크래치)은 고정, 13(지상)은 대칭 짝인 14(공중)로 반전
        vm.MirrorSelectedNotesCommand.Execute(null);
        Assert.Equal("14", ground.LaneId);
        Assert.Equal("16", scratch.LaneId);

        // 1/4 격자로 정렬
        vm.QuantizeSelectedNotesCommand.Execute(null);
        Assert.Equal(0.25, ground.Position, 6);
        Assert.Equal(0.50, scratch.Position, 6);

        vm.UndoCommand.Execute(null);
        Assert.Equal(0.26, vm.Chart.Notes.First(n => n.LaneId == "14").Position, 6);
        vm.UndoCommand.Execute(null);
        Assert.Equal("13", vm.Chart.Notes.First(n => Math.Abs(n.Position - 0.26) < 1e-6).LaneId);
    }

    [Fact]
    public void HoldPairEditing_And_TwoClickPlacement_Work_With_MuseDashUid()
    {
        var vm = CreateVmWithWavs(
            ("01", "010201_홀드 지상 시작.wav"),
            ("02", "010201_홀드 지상 끝.wav"));
        vm.IsHoldPlacementMode = true;
        vm.SelectedWavItem = vm.WavList[0]; // "01" (시작)

        // 1클릭: 시작 배치
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 1, 0.0));
        // 2클릭: 끝("02") 자동 배치
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 1, 0.5));

        Assert.Equal(2, vm.Chart.Notes.Count);
        Assert.Single(vm.HoldLinks);
        Assert.Equal("01", vm.HoldLinks[0].Head.WavKey);
        Assert.Equal("02", vm.HoldLinks[0].Tail.WavKey);

        // 짝 확장 명령: 시작만 선택해도 끝까지 선택 확장
        vm.SyncHoldPairEditing = false;
        vm.SetNoteSelection(new[] { vm.HoldLinks[0].Head });
        vm.ExpandSelectionToHoldPartnersCommand.Execute(null);
        Assert.Equal(2, vm.SelectedNotes.Count);

        // 홀드 짝 함께 편집 ON -> 시작만 선택해도 끝까지 함께 선택되고 함께 삭제됨
        vm.ClearNoteSelection();
        vm.SyncHoldPairEditing = true;
        vm.SelectNotesCommand.Execute(new NoteSelectionArgs(new[] { vm.HoldLinks[0].Head }));
        Assert.Equal(2, vm.SelectedNotes.Count);

        vm.DeleteSelectedNotesCommand.Execute(null);
        Assert.Empty(vm.Chart.Notes);
    }

    [Fact]
    public void BatchDragEdit_Records_Single_UndoStep()
    {
        var vm = CreateVmWithWavs(("01", "01.wav"));
        // 초기 키음 추가 히스토리를 지나고 배치 테스트 시작
        var initialUndoCount = 0;
        while (vm.CanUndo)
        {
            vm.UndoCommand.Execute(null);
            initialUndoCount++;
        }
        while (initialUndoCount-- > 0)
            vm.RedoCommand.Execute(null);

        vm.BeginNoteEditBatchCommand.Execute(null);
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 0, 0.0));
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("14", 0, 0.25));
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 0, 0.5));
        vm.CommitNoteEditBatchCommand.Execute("노트 배치");

        Assert.Equal(3, vm.Chart.Notes.Count);
        Assert.True(vm.CanUndo);

        // Undo 1번으로 3개 모두 취소되어야 한다.
        vm.UndoCommand.Execute(null);
        Assert.Empty(vm.Chart.Notes);
    }

    [Fact]
    public void CancelPendingHoldPlacement_Clears_Pending_Head()
    {
        var vm = CreateVmWithWavs(
            ("01", "010201_홀드 지상 시작.wav"),
            ("02", "010201_홀드 지상 끝.wav"));
        vm.IsHoldPlacementMode = true;
        vm.SelectedWavItem = vm.WavList[0];

        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 1, 0.0));
        vm.CancelPendingHoldPlacement();

        // 취소 후 다음 클릭은 끝("02")이 아니라 현재 선택 키음("01")으로 배치되어야 한다.
        vm.PlaceNoteCommand.Execute(new NotePlacementArgs("13", 1, 0.5));
        Assert.Equal(2, vm.Chart.Notes.Count);
        Assert.All(vm.Chart.Notes, n => Assert.Equal("01", n.WavKey));
    }

    [Fact]
    public void HoldBodySelection_Selects_Head_And_Tail_While_Endpoint_Selects_Single()
    {
        var head = new BmsNote { Measure = 1, LaneId = "13", Position = 0.0, WavKey = "01" };
        var tail = new BmsNote { Measure = 1, LaneId = "13", Position = 0.5, WavKey = "02" };
        var grid = new NoteGridControl
        {
            Lanes = LaneDefinition.CreateDefault(),
            Notes = new[] { head, tail },
            HoldLinks = new[] { new HoldLink(head, tail, "Hold") },
            MeasureCount = 4,
            BeatSplit = 4,
            RowHeight = 120,
            VerticalZoom = 1.0,
            HorizontalZoom = 1.0,
            LaneWidth = 40,
            Bpm = 120,
            IsHorizontalView = true,
        };

        // 기본 레인 [16, 11, 12, 13, 14, 15, 18] 에서 "13" 은 인덱스 3 -> y 중심 = 3 * 40 + 20 = 140
        // 가로 뷰: 마디 1.0 = x 120, 마디 1.5 = x 180, 몸통 중앙 = x 150
        var bodyClick = new Point(150, 140);
        var fromBody = grid.SelectNotesInRect(bodyClick, bodyClick);
        Assert.Equal(2, fromBody.Count);
        Assert.Contains(head, fromBody);
        Assert.Contains(tail, fromBody);

        // 시작 끝점(x=120)만 클릭하면 시작 노트만 선택 (길이 조절 가능)
        var headClick = new Point(120, 140);
        var fromHead = grid.SelectNotesInRect(headClick, headClick);
        Assert.Single(fromHead);
        Assert.Same(head, fromHead[0]);
    }
}
