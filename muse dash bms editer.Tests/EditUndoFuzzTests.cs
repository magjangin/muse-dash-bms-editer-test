using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// 무작위 편집(찍기·지우기·고르기·옮기기·복사·키음 교체)을 이어서 하고,
//   * 노트가 바뀐 편집은 모두 되돌리기 기록을 남기는지
//   * 끝까지 되돌리면 단계마다 정확히 그 전 상태가 되는지, 다시 실행하면 정확히 그 뒤 상태가 되는지
//   * 고른 노트가 늘 차트 안의 노트인지
// 를 본다. 편집 경로를 새로 만들 때 기록 연결을 빠뜨리면(AGENTS 규칙 2) 여기서 걸린다.
public sealed class EditUndoFuzzTests : IDisposable
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 40;

    private static int FirstSeed => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_START"), out var s) && s > 0 ? s : 1;

    private static readonly string[] Lanes = ["11", "12", "13", "14", "15", "16", "18"];

    private readonly string _dir = Directory.CreateTempSubdirectory("bms-edit-fuzz-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    [Fact]
    public void 무작위_편집을_끝까지_되돌리고_다시_실행해도_단계마다_상태가_같다()
    {
        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var random = new Random(seed);
            using var vm = new MainWindowViewModel();
            Assert.True(vm.LoadBms(WriteChart(random)), vm.LastErrorMessage);

            var states = new List<string> { Describe(vm) };
            var log = new List<string>();
            for (var step = 0; step < 80; step++)
            {
                var before = Describe(vm);
                var undoCount = UndoCount(vm);
                log.Add(Apply(vm, random));

                var after = Describe(vm);
                var recorded = UndoCount(vm) - undoCount;
                var context = $"씨앗 {seed} 단계 {step}\n{string.Join("\n", log.TakeLast(5))}";

                Assert.True(recorded is 0 or 1, $"{context}: 기록이 {recorded}개 늘었다");
                if (before != after)
                    Assert.True(recorded == 1, $"{context}: 노트가 바뀌었는데 되돌리기 기록이 없다\n전: {before}\n후: {after}");
                if (recorded == 1)
                    states.Add(after);

                Assert.All(vm.SelectedNotes, note => Assert.Contains(note, vm.Chart.Notes));
            }

            for (var i = states.Count - 2; i >= 0; i--)
            {
                Assert.True(vm.CanUndo, $"씨앗 {seed}: {states.Count - 1 - i}번째 되돌리기를 못 한다");
                vm.UndoCommand.Execute(null);
                Assert.True(states[i] == Describe(vm), $"씨앗 {seed}: 되돌린 상태 {i} 가 다르다\n기대: {states[i]}\n실제: {Describe(vm)}");
                Assert.All(vm.SelectedNotes, note => Assert.Contains(note, vm.Chart.Notes));
            }

            Assert.False(vm.CanUndo);

            for (var i = 1; i < states.Count; i++)
            {
                vm.RedoCommand.Execute(null);
                Assert.True(states[i] == Describe(vm), $"씨앗 {seed}: 다시 실행한 상태 {i} 가 다르다\n기대: {states[i]}\n실제: {Describe(vm)}");
            }

            Assert.False(vm.CanRedo);
            vm.MarkClean();
        }
    }

    // 편집은 파서 전용 무작위 시험이 만들지 않는 상태(잇단음 자리, 갈래 안에서 옮기거나 복사한 노트)를 만든다.
    // 무작위 편집 뒤 저장하고 다시 열어도 노트가 같아야 하고, 편집은 같은 자리에 노트 두 개를 만들지 않아야 한다.
    [Fact]
    public void 무작위_편집_뒤_저장하고_다시_열어도_노트가_같다()
    {
        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var random = new Random(seed);
            using var vm = new MainWindowViewModel();
            var path = WriteChart(random);
            Assert.True(vm.LoadBms(path), vm.LastErrorMessage);

            var log = new List<string>();
            for (var step = 0; step < 60; step++)
            {
                vm.BeatSplit = Splits[random.Next(Splits.Length)];
                log.Add(Apply(vm, random));
            }

            var context = $"씨앗 {seed}\n{string.Join("\n", log.TakeLast(8))}";
            var duplicates = vm.Chart.Notes
                .GroupBy(n => (n.Measure, n.LaneId, n.BranchId, Math.Round(n.Position * 1920)))
                .Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Assert.True(duplicates.Count == 0, $"{context}: 같은 자리에 노트가 둘 {string.Join(", ", duplicates)}");

            var text = BmsWriter.Write(vm.Chart, vm.Title, vm.Artist, vm.Genre, vm.Bpm, vm.Player, vm.Rank, vm.Level, vm.WavList, path);
            File.WriteAllText(path, text, new UTF8Encoding(false));
            var reopened = BmsParser.Parse(path);

            // 한 줄(마디·레인)의 분할들의 최소공배수가 1920 을 넘으면(예: 192·7·5 분할이 한 마디에) BmsWriter 가
            // 1920 칸으로 반올림한다. 줄 길이를 지키려는 정해진 한계라 자리는 1/1920 마디 안의 차이를 허용하고,
            // 노트 수·키음·갈래는 정확히 같아야 한다.
            var before = Shape(vm.Chart.Notes);
            var after = Shape(reopened.Chart.Notes);
            Assert.True(before.Count == after.Count, $"{context}: 저장하고 다시 열었더니 노트 수가 {before.Count} → {after.Count}");
            for (var i = 0; i < before.Count; i++)
            {
                Assert.True(before[i].Key == after[i].Key && Math.Abs(before[i].Time - after[i].Time) <= 1.0 / 1920 + 1e-9,
                    $"{context}: 저장하고 다시 열었더니 {before[i]} → {after[i]}");
            }
            vm.MarkClean();
        }
    }

    private static readonly int[] Splits = [4, 8, 16, 3, 6, 12, 24, 48, 5, 7, 192];

    // 갈래 번호는 열 때마다 새로 매기므로 "블록 밖인가"만 본다.
    private static List<(string Key, double Time)> Shape(IEnumerable<BmsNote> notes) =>
        notes
            .Select(n => (Key: $"{n.LaneId}:{n.WavKey.TrimStart('0')}:{(n.BranchId > 0 ? "갈래" : "밖")}", Time: n.Measure + n.Position))
            .OrderBy(x => x.Key, StringComparer.Ordinal).ThenBy(x => x.Time)
            .ToList();

    private string WriteChart(Random random)
    {
        var lines = new List<string> { "#TITLE edit fuzz", "#BPM 150" };
        for (var i = 1; i <= 4; i++)
            lines.Add($"#WAV{i:00} k{i}.wav");

        lines.Add("#00111:01020304");
        lines.Add("#00213:0100");
        if (random.Next(2) == 0)
            lines.AddRange(["#RANDOM 2", "#IF 1", "#00312:0102", "#ENDIF", "#IF 2", "#00312:0300", "#ENDIF", "#ENDRANDOM"]);
        if (random.Next(2) == 0)
            lines.Add("#00402:0.75");

        var path = Path.Combine(_dir, "chart.bms");
        File.WriteAllText(path, string.Join("\r\n", lines) + "\r\n", new UTF8Encoding(false));
        return path;
    }

    private static string Apply(MainWindowViewModel vm, Random random)
    {
        var notes = vm.Chart.Notes;
        IReadOnlyList<BmsNote> Subset() => notes.Where(_ => random.Next(3) == 0).ToList();
        NotePlacementArgs Spot() => new(Lanes[random.Next(Lanes.Length)], random.Next(0, 6), random.Next(0, vm.BeatSplit) / (double)vm.BeatSplit);

        switch (random.Next(9))
        {
            case 0:
            case 1:
            {
                vm.SelectedWavItem = vm.WavList[random.Next(vm.WavList.Count)];
                var spot = Spot();
                vm.PlaceNoteCommand.Execute(spot);
                return $"찍기 {spot} {vm.SelectedWavItem.Key}";
            }
            case 2:
            {
                var spot = notes.Count > 0 && random.Next(2) == 0
                    ? notes[random.Next(notes.Count)] is var n ? new NotePlacementArgs(n.LaneId, n.Measure, n.Position) : Spot()
                    : Spot();
                vm.RemoveNoteCommand.Execute(spot);
                return $"지우기 {spot}";
            }
            case 3:
                vm.SetNoteSelection(Subset());
                return $"고르기 {vm.SelectedNotes.Count}개";
            case 4:
            {
                var direction = (NoteMoveDirection)random.Next(Enum.GetValues<NoteMoveDirection>().Length);
                vm.MoveSelectedNotesCommand.Execute(direction);
                return $"옮기기 {direction} ({vm.SelectedNotes.Count}개)";
            }
            case 5:
                vm.DeleteSelectedNotesCommand.Execute(null);
                return "고른 것 지우기";
            case 6:
            {
                var offset = random.Next(-3, 4);
                var result = vm.CopyNotesByMeasureOffset(Subset(), offset);
                return $"복사 {offset}마디 {result}";
            }
            case 7:
            {
                var key = vm.WavList[random.Next(vm.WavList.Count)].Key;
                var changed = vm.ReplaceWavKey(Subset(), key);
                return $"키음 교체 {key} {changed}개";
            }
            default:
                vm.ClearNoteSelection();
                return "선택 해제";
        }
    }

    private static int UndoCount(MainWindowViewModel vm) =>
        ((ICollection)typeof(EditHistory).GetField("_undo", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(
            typeof(MainWindowViewModel).GetField("_history", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(vm))!).Count;

    private static string Describe(MainWindowViewModel vm) =>
        string.Join(" ", vm.Chart.Notes
            .Select(n => string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2:R}:{3}:{4}:{5}", n.Measure, n.LaneId, n.Position, n.WavKey, n.BranchId, n.Type))
            .Order(StringComparer.Ordinal));
}
