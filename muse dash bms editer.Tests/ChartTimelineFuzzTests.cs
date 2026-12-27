using System;
using System.Collections.Generic;
using System.Linq;
using bms_editer.Models;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 박자·BPM 이 바뀌는 무작위 차트에서 마디 위치 ↔ 초 변환(ChartTimeline)의 성질을 본다.
//   * 따로 짠 단순 적분(참조)과 초가 같다
//   * 초는 위치를 따라 줄지 않는다(단조)
//   * 위치 → 초 → 위치가 제자리로 돌아온다
// 격자·파형·재생 커서·키음 예약이 모두 이 변환 하나를 쓴다(docs/architecture/bpm_sync_principles.md).
public sealed class ChartTimelineFuzzTests
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 200;

    private static int FirstSeed => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_START"), out var s) && s > 0 ? s : 1;

    [Fact]
    public void 무작위_변속_변박에서_초_변환은_참조와_같고_단조이며_되돌아온다()
    {
        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var random = new Random(seed);
            var baseBpm = random.Next(40, 400) + (random.Next(2) == 0 ? 0.5 : 0);
            var lengths = new Dictionary<int, double>();
            for (var i = random.Next(0, 8); i > 0; i--)
                lengths[random.Next(0, 30)] = new[] { 0.25, 0.5, 0.75, 1.25, 1.5, 0.125, 3.0 }[random.Next(7)];

            var changes = new List<BpmChange>();
            for (var i = random.Next(0, 25); i > 0; i--)
            {
                // 마디 처음·끝(0, 1)과 같은 자리 겹침도 일부러 만든다.
                var position = random.Next(5) switch { 0 => 0.0, 1 => 1.0, _ => random.Next(0, 16) / 16.0 };
                changes.Add(new BpmChange(random.Next(0, 30), position, random.Next(20, 600) + (random.Next(4) * 0.25)));
            }

            var timeline = new ChartTimeline(baseBpm, lengths, changes);
            var context = $"씨앗 {seed}";

            var previousSeconds = 0.0;
            for (var step = 0; step <= 35 * 64; step++)
            {
                var position = step / 64.0;
                var seconds = timeline.SecondsAt(position);
                var expected = ReferenceSeconds(baseBpm, lengths, changes, position);

                Assert.True(Math.Abs(seconds - expected) <= 1e-9 * Math.Max(1, expected), $"{context}: {position} 의 초 {seconds} ≠ 참조 {expected}");
                Assert.True(seconds >= previousSeconds - 1e-12, $"{context}: {position} 에서 초가 줄었다 {previousSeconds} → {seconds}");
                previousSeconds = seconds;

                var back = timeline.MeasurePositionAt(seconds);
                Assert.True(Math.Abs(back - position) <= 1e-9, $"{context}: {position} → {seconds}초 → {back}");
            }
        }
    }

    // 마디마다, 그 안의 변속을 자리 순(같은 자리는 적힌 순)으로 적용하며 구간 시간을 더한다.
    private static double ReferenceSeconds(double baseBpm, Dictionary<int, double> lengths, List<BpmChange> changes, double target)
    {
        var bpm = baseBpm;
        var seconds = 0.0;
        var last = (int)Math.Floor(target);
        for (var measure = 0; measure <= last; measure++)
        {
            var length = lengths.TryGetValue(measure, out var l) ? l : 1.0;
            var end = measure == last ? target - measure : 1.0;
            var cursor = 0.0;
            foreach (var change in changes.Where(c => c.Measure == measure).OrderBy(c => c.Position))
            {
                if (measure == last && change.Position >= end)
                    break;

                seconds += (change.Position - cursor) * 4 * length * 60 / bpm;
                cursor = change.Position;
                bpm = change.Bpm;
            }

            seconds += (end - cursor) * 4 * length * 60 / bpm;
        }

        return seconds;
    }
}
