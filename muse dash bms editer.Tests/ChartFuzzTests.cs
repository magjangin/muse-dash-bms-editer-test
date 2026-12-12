using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Models;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 무작위로 만든 차트를 열고 → 저장하고 → 다시 열어도 노트·보존줄이 그대로인지 본다.
//
// 사람이 떠올린 경우만 확인하면 여러 조건이 겹친 자리(갈래 안 + 3자리 번호 + 깨진 줄 등)를 놓친다.
// 씨앗이 정해져 있어 늘 같은 차트가 나온다. 실패하면 그 차트 전문이 메시지에 찍힌다.
public sealed class ChartFuzzTests
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 600;

    private static readonly string Dir = Path.Combine(Path.GetTempPath(), "bms-fuzz-none");

    [Fact]
    public void 무작위_차트를_저장하고_다시_열어도_내용이_같다()
    {
        for (var seed = 1; seed <= Rounds; seed++)
        {
            var source = BuildChart(new Random(seed));
            try
            {
                var first = Open(source);
                var saved = Save(first);
                var second = Open(saved);

                Assert.Equal(Describe(first), Describe(second));
                Assert.Equal(saved, Save(second));
            }
            catch (Exception ex)
            {
                Assert.Fail($"씨앗 {seed}: {ex.GetType().Name} {ex.Message}\n--- 차트 ---\n{source}");
            }
        }
    }

    private static BmsParseResult Open(string text) =>
        BmsParser.ParseLines(text.Split("\r\n"), new UTF8Encoding(false), Dir);

    private static string Save(BmsParseResult r)
    {
        var h = r.Chart.Header;
        return BmsWriter.Write(
            r.Chart, h.Title, h.Artist, h.Genre, r.Bpm, h.Player - 1, h.Rank, h.Level, r.WavItems, Path.Combine(Dir, "chart.bms"));
    }

    // 저장 전후로 같아야 하는 것: 노트, 키음 표, 마디 길이, BPM 변화, 보존줄.
    // 조건 블록은 첫 줄의 마디 자리로 옮겨 가며 나가므로 갈래 번호는 달라질 수 있다. 대신 "한 갈래에 같이 있던 것들"이
    // 그대로 한 갈래에 있는지를 본다.
    private static string Describe(BmsParseResult r)
    {
        var c = CultureInfo.InvariantCulture;
        var lines = new List<string> { $"BPM {r.Bpm.ToString("R", c)} 제목 {r.Chart.Header.Title}" };
        var width = WavKey.WidthOf(r.Chart);

        var notes = r.Chart.Notes.Select(n => (n.BranchId, Text: string.Format(
            c, "노트 {0}:{1}:{2:0.000000}:{3}", n.Measure, n.LaneId, n.Position, n.WavKey.PadLeft(width, '0'))));
        var raws = r.Chart.PreservedLines.Select(p => (p.BranchId, Text: p.Wav is null
            ? "보존 " + p.Text
            : $"갈래 키음 {p.Wav.Key.PadLeft(width, '0')} {p.Wav.SourceText}"));
        lines.AddRange(notes.Concat(raws)
            .GroupBy(x => x.BranchId)
            .Select(g => (g.Key == 0 ? "[블록 밖]\n" : "[갈래]\n") + string.Join("\n", g.Select(x => x.Text).Order(StringComparer.Ordinal)))
            .Order(StringComparer.Ordinal));
        lines.AddRange(r.WavItems
            .GroupBy(w => w.Key.PadLeft(width, '0')).Select(g => $"키음 {g.Key} {g.Last().SourceText}").Order(StringComparer.Ordinal));
        lines.AddRange(r.Chart.MeasureLengths
            .Select(m => string.Format(c, "길이 {0}={1:R}", m.Key, m.Value)).Order(StringComparer.Ordinal));
        lines.AddRange(r.Chart.BpmChanges
            .Select(b => string.Format(c, "변속 {0}:{1:0.000000}={2:R}", b.Measure, b.Position, b.Bpm)).Order(StringComparer.Ordinal));

        return string.Join("\n", lines);
    }

    private static string BuildChart(Random random)
    {
        var threeDigits = random.Next(4) == 0;
        var text = new List<string> { "#TITLE fuzz", $"#BPM {random.Next(60, 300)}" };

        string Key() => WavKey.Format(random.Next(1, 40), threeDigits ? 3 : 2);
        string Data(int slots)
        {
            var empty = new string('0', threeDigits ? 3 : 2);
            return string.Concat(Enumerable.Range(0, slots).Select(_ => random.Next(3) == 0 ? Key() : empty));
        }

        string Line()
        {
            var measure = random.Next(0, 12).ToString("000", CultureInfo.InvariantCulture);
            return random.Next(22) switch
            {
                0 => $"#WAV{Key()} 폴더/키음{random.Next(9)}.wav",
                1 => $"#WAV{Key()} a b.wav",
                2 => $"#BMP{random.Next(1, 9):00} bg.png",
                3 => $"#BPM{random.Next(1, 9):00} {random.Next(50, 400)}.5",
                4 => $"#STOP{random.Next(1, 9):00} 48",
                5 => $"#{measure}02:{(random.Next(1, 8) / 4.0).ToString(CultureInfo.InvariantCulture)}",
                6 => $"#{measure}03:{random.Next(40, 255):X2}00",
                7 => $"#{measure}08:{random.Next(1, 9):00}00",
                8 => $"#{measure}01:{Data(random.Next(1, 9))}",
                9 => $"#{measure}51:{Data(4)}",
                10 => "* 설명 줄 " + random.Next(100),
                11 => random.Next(5) switch { 0 => "#", 1 => "#WAV", 2 => $"#{measure}13:", 3 => $"#{measure}13:0", _ => "#" + measure + "1" },
                12 => "#TOTAL 300",
                13 => "#UNKNOWN 값 " + random.Next(9),
                _ => $"#{measure}{new[] { "13", "14", "15", "16", "18", "11" }[random.Next(6)]}:{Data(new[] { 1, 2, 3, 4, 6, 8, 12, 16, 7 }[random.Next(9)])}",
            };
        }

        void Block(int depth)
        {
            if (random.Next(4) == 0)
            {
                text.Add("#SWITCH 3");
                for (var i = 1; i <= random.Next(1, 4); i++)
                {
                    text.Add("#CASE " + i);
                    Body(depth + 1);
                    if (random.Next(3) > 0)
                        text.Add("#SKIP");
                }
                if (random.Next(2) == 0)
                {
                    text.Add("#DEF");
                    Body(depth + 1);
                }
                text.Add("#ENDSW");
                return;
            }

            text.Add("#RANDOM 2");
            for (var i = 1; i <= 2; i++)
            {
                text.Add("#IF " + i);
                Body(depth + 1);
                if (random.Next(5) == 0)
                {
                    text.Add("#ELSE");
                    Body(depth + 1);
                }
                text.Add("#ENDIF");
            }
            if (random.Next(3) > 0)
                text.Add("#ENDRANDOM");
        }

        void Body(int depth)
        {
            for (var i = random.Next(0, 5); i > 0; i--)
            {
                if (depth < 3 && random.Next(8) == 0)
                    Block(depth);
                else
                    text.Add(Line());
            }
        }

        for (var i = random.Next(3, 30); i > 0; i--)
        {
            if (random.Next(10) == 0)
                Block(0);
            else
                text.Add(Line());
        }

        return string.Join("\r\n", text);
    }
}
