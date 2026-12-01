using System;
using System.Collections.Generic;
using System.Linq;
using bms_editer.Models;

namespace bms_editer.Services;

// "마디 위치 <-> 시각(초)" 변환을 맡는 한 곳.
//
// 왜 따로 두는가:
// 예전에는 격자·노트·재생이 각자 `240.0 / Bpm` 을 써서 시각을 계산했다. 셋 다 단일 BPM
// 하나만 봤기 때문에
//   * #xxx02(박자 변경)가 섞인 차트는 그 마디부터 격자가 소리와 어긋나고,
//   * #xxx03/#xxx08(BPM 변화)이 있는 차트는 변화 지점 이후가 통째로 어긋났다.
// 파일은 보존줄로 살아남으니 저장해도 안 상하지만, "열어보면 틀리게 보이는" 상태라
// 그걸 믿고 씽크를 맞추는 순간 진짜로 상한다.
//
// 규칙을 한 곳에 두고 격자·노트·재생이 모두 여기에 물어보게 한다.
public sealed class ChartTimeline
{
    // 무한 루프 방지용 상한. 규격상 마디는 세 자리지만 여유를 둔다.
    private const int MaxMeasure = 10000;

    private readonly double _baseBpm;
    private readonly Dictionary<int, double> _measureLengths;

    // 마디별 BPM 변화. 변화가 있는 마디만 담는다(대부분의 마디에는 없다).
    private readonly Dictionary<int, List<BpmChange>> _changesByMeasure;

    // 마디 경계의 누적 시각과 그 순간의 BPM. 필요한 만큼만 늘려 가며 채운다.
    // 이미 채워진 구간의 조회는 불변 스냅샷을 락 없이 읽고, 확장이 필요할 때만 _gate 를 잡는다.
    private sealed record MeasureCacheSnapshot(double[] StartSeconds, double[] BpmAtStart);

    private readonly object _gate = new();
    private readonly List<double> _measureStartSeconds = new() { 0.0 };
    private readonly List<double> _bpmAtMeasureStart;
    private volatile MeasureCacheSnapshot _snapshot;

    public ChartTimeline(double baseBpm, IReadOnlyDictionary<int, double> measureLengths, IEnumerable<BpmChange> bpmChanges)
    {
        _baseBpm = double.IsFinite(baseBpm) && baseBpm > 0 ? baseBpm : 120.0;
        _measureLengths = measureLengths
            .Where(kv => double.IsFinite(kv.Value) && kv.Value > 0 && Math.Abs(kv.Value - 1.0) > 1e-12)
            .ToDictionary(kv => kv.Key, kv => kv.Value);
        _bpmAtMeasureStart = new List<double> { _baseBpm };
        _snapshot = new MeasureCacheSnapshot(new[] { 0.0 }, new[] { _baseBpm });

        _changesByMeasure = bpmChanges
            .Where(c => c.Measure >= 0 && double.IsFinite(c.Bpm) && c.Bpm > 0 && double.IsFinite(c.Position))
            .Select(c => new BpmChange(c.Measure, Math.Clamp(c.Position, 0.0, 1.0), c.Bpm))
            .GroupBy(c => c.Measure)
            .ToDictionary(g => g.Key, g => g.OrderBy(c => c.Position).ToList());

        HasBpmChanges = _changesByMeasure.Count > 0;
        HasMeasureLengthChanges = _measureLengths.Count > 0;
    }

    // BPM 도 마디 길이도 바뀌지 않는 보통의 차트.
    public static ChartTimeline Uniform(double bpm) =>
        new(bpm, new Dictionary<int, double>(), Array.Empty<BpmChange>());

    public static ChartTimeline FromChart(BmsChart chart, double baseBpm) =>
        new(baseBpm, chart.MeasureLengths, chart.BpmChanges);

    // 둘 다 false 면 예전의 단순 계산(240/BPM)과 결과가 완전히 같다.
    public bool HasBpmChanges { get; }
    public bool HasMeasureLengthChanges { get; }

    public double BaseBpm => _baseBpm;

    // 마디 하나의 길이 배율. 1.0 이 4/4다. (#xxx02)
    public double GetMeasureLength(int measure) =>
        _measureLengths.TryGetValue(measure, out var length) && length > 0 ? length : 1.0;

    // 마디 위치(마디 + 마디 안 0~1)를 곡 시작부터의 초로 바꾼다.
    public double SecondsAt(double measurePosition)
    {
        if (!double.IsFinite(measurePosition) || measurePosition <= 0)
            return 0;

        // 변속이나 박자 변경이 없는 일반 차트의 O(1) Fast Path (락 및 배열 조회 제거)
        if (!HasBpmChanges && !HasMeasureLengthChanges)
            return measurePosition * (240.0 / _baseBpm);

        var floored = Math.Floor(measurePosition);
        var measure = floored >= MaxMeasure ? MaxMeasure : (int)floored;
        var position = floored >= MaxMeasure ? 0.0 : measurePosition - measure;

        double seconds;
        double bpm;
        var snap = _snapshot;
        if (measure < snap.StartSeconds.Length)
        {
            seconds = snap.StartSeconds[measure];
            bpm = snap.BpmAtStart[measure];
        }
        else
        {
            lock (_gate)
            {
                EnsureBoundaryLocked(measure);
                seconds = _measureStartSeconds[measure];
                bpm = _bpmAtMeasureStart[measure];
            }
        }
        var cursor = 0.0;

        if (_changesByMeasure.TryGetValue(measure, out var changes))
        {
            foreach (var change in changes)
            {
                var at = change.Position;
                if (at >= position)
                    break;

                if (at > cursor)
                {
                    seconds += SpanSeconds(measure, at - cursor, bpm);
                    cursor = at;
                }

                bpm = change.Bpm;
            }
        }

        return seconds + SpanSeconds(measure, position - cursor, bpm);
    }

    // 곡 시작부터의 초를 마디 위치로 되돌린다. 클릭한 자리를 마디로 옮길 때 쓴다.
    public double MeasurePositionAt(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0)
            return 0;

        // 변속이나 박자 변경이 없는 일반 차트의 O(1) Fast Path
        if (!HasBpmChanges && !HasMeasureLengthChanges)
            return seconds / (240.0 / _baseBpm);

        int measure;
        double remaining;
        double bpm;
        var snap = _snapshot;
        var lastKnownIndex = snap.StartSeconds.Length - 1;
        if (seconds < snap.StartSeconds[lastKnownIndex] || lastKnownIndex >= MaxMeasure)
        {
            measure = BinarySearchMeasure(snap.StartSeconds, lastKnownIndex, seconds);
            remaining = seconds - snap.StartSeconds[measure];
            bpm = snap.BpmAtStart[measure];
        }
        else
        {
            lock (_gate)
            {
                measure = FindMeasureContainingLocked(seconds);
                remaining = seconds - _measureStartSeconds[measure];
                bpm = _bpmAtMeasureStart[measure];
            }
        }
        var cursor = 0.0;

        if (_changesByMeasure.TryGetValue(measure, out var changes))
        {
            foreach (var change in changes)
            {
                var at = change.Position;
                if (at > cursor)
                {
                    var span = SpanSeconds(measure, at - cursor, bpm);
                    if (span > remaining)
                        break;

                    remaining -= span;
                    cursor = at;
                }

                bpm = change.Bpm;
            }
        }

        // 남은 시간을 지금 BPM 으로 마디 비율로 되돌린다.
        var wholeMeasureSeconds = SpanSeconds(measure, 1.0, bpm);
        if (wholeMeasureSeconds <= 0)
            return measure + cursor;

        return measure + Math.Min(1.0, cursor + (remaining / wholeMeasureSeconds));
    }

    // seconds 가 들어 있는 마디. 마디 경계는 커지기만 하므로 이진 탐색한다.
    //
    // 예전에는 0마디부터 한 칸씩 훑었다. 격자를 화면에 보이는 구간부터 그리려면
    // 렌더마다 이 값을 물어야 해서, 긴 곡에서는 여기가 그대로 병목이 된다.
    private static int BinarySearchMeasure(IReadOnlyList<double> starts, int high, double seconds)
    {
        if (high <= 0 || starts[0] >= seconds)
            return 0;

        var low = 1;
        while (low < high)
        {
            var mid = low + ((high - low) / 2);
            if (starts[mid] > seconds)
                high = mid;
            else
                low = mid + 1;
        }

        return starts[low] > seconds ? low - 1 : low;
    }

    private int FindMeasureContainingLocked(double seconds)
    {
        // seconds 를 넘는 경계가 나올 때까지 두 배씩 늘린다.
        var known = _measureStartSeconds.Count - 1;
        while (known < MaxMeasure && _measureStartSeconds[known] <= seconds)
        {
            known = Math.Min(MaxMeasure, Math.Max(16, known * 2));
            EnsureBoundaryLocked(known);
        }

        return BinarySearchMeasure(_measureStartSeconds, known, seconds);
    }

    // 마디 안에서 measureFraction 만큼이 차지하는 시간. BPM 이 일정한 구간에서만 쓴다.
    private double SpanSeconds(int measure, double measureFraction, double bpm)
    {
        if (measureFraction <= 0 || bpm <= 0)
            return 0;

        // 4/4 한 마디 = 4박. 마디 길이 배율이 그 박 수를 늘리고 줄인다.
        var beats = 4.0 * GetMeasureLength(measure) * measureFraction;
        return beats * 60.0 / bpm;
    }

    // 아직 안 구한 마디 경계까지 이어서 채운다. (호출자가 _gate 를 잡고 있어야 한다)
    private void EnsureBoundaryLocked(int measure)
    {
        if (_measureStartSeconds.Count > measure)
            return;

        // 변속·변박 차트에서 0..N 순차 조회 시 매 마디마다 ToArray 스냅샷을 재할당하는 O(N²) 병목을 막는다.
        var target = Math.Min(MaxMeasure, Math.Max(measure, Math.Max(64, (_measureStartSeconds.Count - 1) * 2)));

        while (_measureStartSeconds.Count <= target)
        {
            var previous = _measureStartSeconds.Count - 1;
            var start = _measureStartSeconds[previous];
            var bpm = _bpmAtMeasureStart[previous];
            var cursor = 0.0;

            if (_changesByMeasure.TryGetValue(previous, out var changes))
            {
                foreach (var change in changes)
                {
                    var at = change.Position;
                    if (at > cursor)
                    {
                        start += SpanSeconds(previous, at - cursor, bpm);
                        cursor = at;
                    }

                    bpm = change.Bpm;
                }
            }

            start += SpanSeconds(previous, 1.0 - cursor, bpm);

            _measureStartSeconds.Add(start);
            _bpmAtMeasureStart.Add(bpm);
        }

        _snapshot = new MeasureCacheSnapshot(_measureStartSeconds.ToArray(), _bpmAtMeasureStart.ToArray());
    }
}
