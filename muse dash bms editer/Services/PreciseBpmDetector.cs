using System;
using System.Threading.Tasks;

namespace bms_editer.Services;

// 소수점까지 재는 BPM 측정. iBMSC 방식(IbmscBpmDetector)과 나란히 보여 주려고 만들었다.
//
// 1) 어택 곡선: 모노 표본을 다섯 대역(<150, 150~600, 600~2.5k, 2.5k~8k, >8kHz)으로 나눠
//    5ms 마다 log 에너지가 늘어난 양만 더한다. 대역을 나누는 이유는 마스터링된 곡의 전대역 음량이
//    거의 평평해서, 한 줄로 보면 킥·하이햇 어택이 묻히기 때문이다.
// 2) BPM 후보마다 어택 곡선과 복소 지수(cos + sin)의 내적 **크기**를 본다. iBMSC 처럼 cos 만 쓰면
//    박이 곡 0초에서 시작하지 않는 곡은 위상이 어긋나 엉뚱한 BPM 이 뽑힌다(With: 164 → 123).
// 3) 같은 곡에서 2배·4배 박도 함께 울리므로 점수 = |X(b)| + ½|X(2b)| + ¼|X(4b)|. 이걸 안 하면
//    반 박(82 같은 값)이나 엇박 성분이 이긴다.
// 4) 60~199.99 를 0.05 간격으로 훑고, 가장 좋은 곳 ±0.06 을 0.002 간격으로 다시 훑는다.
//
// 리듬게임에 쓰는 곡은 200 BPM 미만으로 본다(사용자 기준). 그래서 범위를 그 안으로 묶는다.
//
// 검증(2026-11-09, H:\muse dash hwa\hwa 11곡): 차트 BPM 과 모두 ±0.35 안. 정수 차트 대비
// 대부분 ±0.01, your reality 104.76(차트 105), 아기상어 114.66(차트 115).
// 2026-12-07 개선:
//   - 44,100Hz 등에서 Math.Round(sr * 0.005) 반올림으로 생기던 0.23% 시간축 오차를 GetActualHopSeconds로 제거
//   - 저·중역 킥/스네어 대역 가중치 + detrend 경계 분모(to - from) 보정
//   - 비영(non-zero) 온셋 압축 순회 + 완만한 템포 가중치 + 3점 포물선 보간으로 서브-0.001 BPM 정밀도 확보
public static class PreciseBpmDetector
{
    public const double MinBpm = 60.0;
    public const double MaxBpm = 199.99;

    // 어택 곡선 한 칸의 기준 길이. GridFitAdvisor 도 같은 곡선을 쓴다.
    public const double HopSeconds = 0.005;
    private const double CoarseStep = 0.05;
    private const double FineSpan = 0.08;
    private const double FineStep = 0.002;
    private const double DetrendSeconds = 0.5;

    private static readonly (double? Low, double? High, double Weight)[] Bands =
    [
        (null, 150.0, 1.35),
        (150.0, 600.0, 1.20),
        (600.0, 2500.0, 1.05),
        (2500.0, 8000.0, 0.85),
        (8000.0, null, 0.60),
    ];

    /// <summary>
    /// 샘플레이트에서 실제 반올림된 홉 샘플 수에 대응하는 정확한 홉 시간(초)을 반환한다.
    /// (예: 44100Hz -> 220 / 44100 = 0.00498866s; 고정 0.005s 가정 시 +0.23% BPM 오차 발생)
    /// </summary>
    public static double GetActualHopSeconds(int sampleRate)
    {
        if (sampleRate <= 0)
            return HopSeconds;
        var hop = Math.Max(1, (int)Math.Round(sampleRate * HopSeconds));
        return (double)hop / sampleRate;
    }

    // 고르지 못하면(무음·너무 짧음) 0.
    public static double Detect(OggAudioData data) =>
        Detect(BuildOnsetCurve(data), GetActualHopSeconds(data.SampleRate));

    public static double Detect(float[] onsets) =>
        Detect(onsets, HopSeconds);

    public static double Detect(float[] onsets, double hopSeconds)
    {
        if (onsets.Length < 4 || !double.IsFinite(hopSeconds) || hopSeconds <= 0)
            return 0.0;

        var total = 0.0;
        var nonZeroCount = 0;
        for (var i = 0; i < onsets.Length; i++)
        {
            var v = onsets[i];
            if (!float.IsFinite(v))
                return 0.0;
            if (v > 0f)
            {
                total += v;
                nonZeroCount++;
            }
        }
        if (!double.IsFinite(total) || total <= 0 || nonZeroCount == 0)
            return 0.0;

        // 0이 아닌 프레임만 압축해 Score 내 분기·회전 계산을 줄인다.
        var nzIndices = new int[nonZeroCount];
        var nzValues = new double[nonZeroCount];
        var pos = 0;
        for (var i = 0; i < onsets.Length; i++)
        {
            var v = onsets[i];
            if (v > 0f && float.IsFinite(v))
            {
                nzIndices[pos] = i;
                nzValues[pos] = v;
                pos++;
            }
        }

        var coarseCount = (int)Math.Floor((MaxBpm - MinBpm) / CoarseStep) + 1;
        var coarse = new double[coarseCount];
        Parallel.For(0, coarseCount, i =>
            coarse[i] = WeightedScore(nzIndices, nzValues, hopSeconds, MinBpm + (i * CoarseStep)));

        var bestIndex = 0;
        for (var i = 1; i < coarseCount; i++)
        {
            if (coarse[i] > coarse[bestIndex])
                bestIndex = i;
        }

        var center = MinBpm + (bestIndex * CoarseStep);
        var fineCount = (int)Math.Round(2 * FineSpan / FineStep) + 1;
        var fine = new double[fineCount];
        Parallel.For(0, fineCount, i =>
        {
            var bpm = center - FineSpan + (i * FineStep);
            fine[i] = bpm >= MinBpm && bpm <= MaxBpm
                ? WeightedScore(nzIndices, nzValues, hopSeconds, bpm)
                : double.NegativeInfinity;
        });

        var bestFine = 0;
        for (var i = 1; i < fineCount; i++)
        {
            if (fine[i] > fine[bestFine])
                bestFine = i;
        }

        var refinedBpm = center - FineSpan + (bestFine * FineStep);
        if (bestFine > 0 && bestFine < fineCount - 1)
        {
            var y0 = fine[bestFine - 1];
            var y1 = fine[bestFine];
            var y2 = fine[bestFine + 1];
            if (double.IsFinite(y0) && double.IsFinite(y1) && double.IsFinite(y2))
            {
                var denom = y0 - (2.0 * y1) + y2;
                if (denom < -1e-12)
                {
                    var delta = 0.5 * (y0 - y2) / denom;
                    if (Math.Abs(delta) <= 1.0)
                        refinedBpm += delta * FineStep;
                }
            }
        }

        return Math.Clamp(refinedBpm, MinBpm, MaxBpm);
    }

    // 극저속 반박(60~80 BPM) 오판을 줄이기 위한 완만한 로그노말 템포 사전 가중치 (95~175 BPM 구간은 거의 평탄)
    private static double TempoPrior(double bpm)
    {
        var z = Math.Log(bpm / 128.0) / 0.55;
        return 0.90 + (0.10 * Math.Exp(-0.5 * z * z));
    }

    private static double WeightedScore(int[] nzIndices, double[] nzValues, double hopSeconds, double bpm) =>
        Score(nzIndices, nzValues, hopSeconds, bpm) * TempoPrior(bpm);

    // |Σ o[n]·e^(-i·2π·(bpm/60)·n·hop)| 를 1x·2x·4x 에 대해 비영(non-zero) 샘플만 순회하며 계산한다.
    private static double Score(int[] nzIndices, double[] nzValues, double hopSeconds, double bpm)
    {
        var omega = -2.0 * Math.PI * (bpm / 60.0) * hopSeconds;
        double re1 = 0, im1 = 0, re2 = 0, im2 = 0, re4 = 0, im4 = 0;

        for (var k = 0; k < nzIndices.Length; k++)
        {
            var o = nzValues[k];
            var theta = omega * nzIndices[k];
            var (rotSin, rotCos) = Math.SinCos(theta);

            re1 += o * rotCos;
            im1 += o * rotSin;

            var c2 = (rotCos * rotCos) - (rotSin * rotSin);
            var s2 = 2.0 * rotCos * rotSin;
            re2 += o * c2;
            im2 += o * s2;

            var c4 = (c2 * c2) - (s2 * s2);
            var s4 = 2.0 * c2 * s2;
            re4 += o * c4;
            im4 += o * s4;
        }

        return Math.Sqrt((re1 * re1) + (im1 * im1))
            + (0.5 * Math.Sqrt((re2 * re2) + (im2 * im2)))
            + (0.25 * Math.Sqrt((re4 * re4) + (im4 * im4)));
    }

    // 5ms 칸마다 다섯 대역의 log 에너지 증가량 합(느린 변화는 뺌). 칸 i 는 [i·hop, (i+1)·hop) 구간이다.
    public static float[] BuildOnsetCurve(OggAudioData data)
    {
        var channels = Math.Max(1, data.Channels);
        var frames = data.FrameCount;
        var sampleRate = data.SampleRate;
        if (frames <= 0 || sampleRate <= 0)
            return [];

        var hop = Math.Max(1, (int)Math.Round(sampleRate * HopSeconds));
        var count = (int)(frames / hop);
        if (count <= 0)
            return [];

        var mono = new float[count * hop];
        var pcmSamples = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(data.Pcm16.AsSpan());
        var invScale = 1f / (32768f * channels);
        for (var i = 0; i < mono.Length; i++)
        {
            var sum = 0;
            var offset = i * channels;
            for (var c = 0; c < channels; c++)
                sum += pcmSamples[offset + c];
            mono[i] = sum * invScale;
        }

        var total = new double[count];
        Parallel.For(0, Bands.Length, () => new double[count], (b, _, local) =>
        {
            var (low, high, weight) = Bands[b];
            var hasLow = low is not null;
            var hasHigh = high is not null;
            var q0 = hasLow
                ? MakeButterworth2(sampleRate, low!.Value, highPass: true)
                : MakeButterworth2(sampleRate, high!.Value, highPass: false);
            var q1 = (hasLow && hasHigh)
                ? MakeButterworth2(sampleRate, high!.Value, highPass: false)
                : default;

            var previous = double.NaN;
            double z00 = 0, z01 = 0, z10 = 0, z11 = 0;
            var invHop = 1.0 / hop;

            if (hasLow && hasHigh)
            {
                for (var frame = 0; frame < count; frame++)
                {
                    var energy = 0.0;
                    var baseIndex = frame * hop;
                    for (var k = 0; k < hop; k++)
                    {
                        double value = mono[baseIndex + k];
                        var out0 = (q0.B0 * value) + z00;
                        z00 = (q0.B1 * value) - (q0.A1 * out0) + z01;
                        z01 = (q0.B2 * value) - (q0.A2 * out0);

                        var out1 = (q1.B0 * out0) + z10;
                        z10 = (q1.B1 * out0) - (q1.A1 * out1) + z11;
                        z11 = (q1.B2 * out0) - (q1.A2 * out1);

                        energy += out1 * out1;
                    }

                    var log = Math.Log((energy * invHop) + 1e-10);
                    if (!double.IsNaN(previous))
                        local[frame] += weight * Math.Max(0.0, log - previous);
                    previous = log;
                }
            }
            else
            {
                for (var frame = 0; frame < count; frame++)
                {
                    var energy = 0.0;
                    var baseIndex = frame * hop;
                    for (var k = 0; k < hop; k++)
                    {
                        double value = mono[baseIndex + k];
                        var out0 = (q0.B0 * value) + z00;
                        z00 = (q0.B1 * value) - (q0.A1 * out0) + z01;
                        z01 = (q0.B2 * value) - (q0.A2 * out0);

                        energy += out0 * out0;
                    }

                    var log = Math.Log((energy * invHop) + 1e-10);
                    if (!double.IsNaN(previous))
                        local[frame] += weight * Math.Max(0.0, log - previous);
                    previous = log;
                }
            }

            return local;
        },
        local =>
        {
            lock (total)
            {
                for (var i = 0; i < count; i++)
                    total[i] += local[i];
            }
        });

        // 0.5초 이동 평균을 빼서 느린 음량 변화를 지운다. 남은 것은 어택뿐이다.
        var window = Math.Max(1, (int)(DetrendSeconds / HopSeconds));
        var prefix = new double[count + 1];
        for (var i = 0; i < count; i++)
            prefix[i + 1] = prefix[i] + total[i];

        var onsets = new float[count];
        for (var i = 0; i < count; i++)
        {
            var from = Math.Max(0, i - (window / 2));
            var to = Math.Min(count, i + ((window + 1) / 2));
            var mean = (prefix[to] - prefix[from]) / Math.Max(1, to - from);
            onsets[i] = (float)Math.Max(0.0, total[i] - mean);
        }

        return onsets;
    }

    private readonly record struct Biquad(double B0, double B1, double B2, double A1, double A2);

    // 2차 버터워스(Q = 1/√2). RBJ 쿡북 계수.
    private static Biquad MakeButterworth2(int sampleRate, double cutoffHz, bool highPass)
    {
        var w0 = 2.0 * Math.PI * Math.Min(cutoffHz, sampleRate * 0.45) / sampleRate;
        var cos = Math.Cos(w0);
        var alpha = Math.Sin(w0) / (2.0 * Math.Sqrt(0.5));
        var a0 = 1.0 + alpha;
        var b0 = highPass ? (1.0 + cos) / 2.0 : (1.0 - cos) / 2.0;
        var b1 = highPass ? -(1.0 + cos) : 1.0 - cos;
        return new Biquad(b0 / a0, b1 / a0, b0 / a0, -2.0 * cos / a0, (1.0 - alpha) / a0);
    }
}
