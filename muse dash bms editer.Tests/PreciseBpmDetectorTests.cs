using System;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

public sealed class PreciseBpmDetectorTests
{
    private static OggAudioData BuildClickTrack(double bpm, int sampleRate, int beats, double offsetSeconds)
    {
        var secondsPerBeat = 60.0 / bpm;
        var durationSeconds = offsetSeconds + ((beats + 1) * secondsPerBeat);
        var totalFrames = (int)Math.Ceiling(durationSeconds * sampleRate);
        var pcm = new byte[totalFrames * 2]; // 16-bit mono
        var samples = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(pcm.AsSpan());

        var pulseLen = Math.Max(1, (int)(0.018 * sampleRate));
        for (var b = 0; b < beats; b++)
        {
            var start = (int)Math.Round((offsetSeconds + (b * secondsPerBeat)) * sampleRate);
            for (var k = 0; k < pulseLen && start + k < totalFrames; k++)
            {
                if (start + k < 0)
                    continue;
                var env = Math.Exp(-6.0 * k / pulseLen);
                // 저역 킥(90Hz) + 중역 스네어 성분(800Hz) 혼합으로 다대역 어택 생성
                var val = env * ((0.65 * Math.Sin(2.0 * Math.PI * 90.0 * k / sampleRate))
                    + (0.35 * Math.Sin(2.0 * Math.PI * 800.0 * k / sampleRate)));
                samples[start + k] = (short)Math.Clamp(val * 28000.0, short.MinValue, short.MaxValue);
            }
        }

        return new OggAudioData(pcm, sampleRate, 1, durationSeconds);
    }

    [Theory]
    [InlineData(95.50, 44100, 0.37)]
    [InlineData(120.00, 44100, 0.13)]
    [InlineData(128.37, 44100, 0.41)]
    [InlineData(140.00, 44100, 0.25)]
    [InlineData(175.25, 44100, 0.19)]
    [InlineData(128.37, 48000, 0.33)]
    [InlineData(152.60, 48000, 0.21)]
    public void Detect_AccurateAcrossSampleRatesAndFractionalBpms(double expectedBpm, int sampleRate, double offsetSeconds)
    {
        var audio = BuildClickTrack(expectedBpm, sampleRate, beats: 96, offsetSeconds);
        var detected = PreciseBpmDetector.Detect(audio);

        Assert.InRange(detected, expectedBpm - 0.03, expectedBpm + 0.03);
    }

    [Fact]
    public void Detect_ReturnsZeroOnSilenceOrTooShortInput()
    {
        Assert.Equal(0.0, PreciseBpmDetector.Detect(Array.Empty<float>()));
        Assert.Equal(0.0, PreciseBpmDetector.Detect(new float[100]));
        Assert.Equal(0.0, PreciseBpmDetector.Detect(new OggAudioData(new byte[400], 44100, 1, 0.005)));
    }

    [Fact]
    public void GetActualHopSeconds_Corrects44100HzRoundingError()
    {
        var actual44100 = PreciseBpmDetector.GetActualHopSeconds(44100);
        Assert.Equal(220.0 / 44100.0, actual44100, precision: 10);
        Assert.NotEqual(PreciseBpmDetector.HopSeconds, actual44100);

        var actual48000 = PreciseBpmDetector.GetActualHopSeconds(48000);
        Assert.Equal(0.005, actual48000, precision: 10);
    }
}
