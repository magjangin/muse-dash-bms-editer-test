using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// v0.2.32: 풀코스 전수 감사에서 발견한 정확도·경계값·메모리 할당 개선 회귀 테스트.
public sealed class AuditV0232Tests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void GridFitAdvisor는_44100Hz_실제_홉_길이를_사용해_누적_드리프트를_막는다()
    {
        var curve = new float[2000];
        curve[1000] = 1.0f;

        var actualHop = PreciseBpmDetector.GetActualHopSeconds(44100);
        var defaultAttacks = GridFitAdvisor.FindAttacks(curve);
        var actualAttacks = GridFitAdvisor.FindAttacks(curve, actualHop);

        Assert.Single(defaultAttacks);
        Assert.Single(actualAttacks);
        Assert.Equal((1000 + 0.5) * PreciseBpmDetector.HopSeconds, defaultAttacks[0].Seconds, 9);
        Assert.Equal((1000 + 0.5) * actualHop, actualAttacks[0].Seconds, 9);
        Assert.True(defaultAttacks[0].Seconds - actualAttacks[0].Seconds > 0.01);
    }

    [Fact]
    public void WavDecoder는_지원하지_않는_저비트_PCM을_정상_무음으로_오인하지_않는다()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bms-audit-0232-{Guid.NewGuid():N}.wav");
        try
        {
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write("RIFF"u8);
                writer.Write(36 + 16);
                writer.Write("WAVEfmt "u8);
                writer.Write(16);
                writer.Write((short)1); // PCM
                writer.Write((short)1); // mono
                writer.Write(44100);
                writer.Write(22050);
                writer.Write((short)1);
                writer.Write((short)4); // bitsPerSample < 8 -> bytesPerFrame == 0
                writer.Write("data"u8);
                writer.Write(16);
                writer.Write(new byte[16]);
            }

            var decoded = WavDecoder.Decode(path, out var isValidSilent);
            Assert.Null(decoded);
            Assert.False(isValidSilent);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    [Fact]
    public void OggAudioPlayer는_무음_모드에서_반복_재생해도_무음_버퍼를_재사용한다()
    {
        if (!AudioOutput.Muted)
            return;

        var pcm = new byte[44100 * 4];
        Array.Fill(pcm, (byte)0x55);
        using var player = new OggAudioPlayer(new OggAudioData(pcm, 44100, 2, 1.0));
        try
        {
            player.Play(0);
        }
        catch (InvalidOperationException)
        {
            return; // 출력 장치가 없는 환경
        }

        var firstHandle = (GCHandle)typeof(OggAudioPlayer).GetField("_dataHandle", Private)!.GetValue(player)!;
        var firstBuffer = firstHandle.Target;

        player.Play(0);
        var secondHandle = (GCHandle)typeof(OggAudioPlayer).GetField("_dataHandle", Private)!.GetValue(player)!;
        Assert.Same(firstBuffer, secondHandle.Target);
        Assert.Equal(0x55, pcm[0]);
    }

    [Fact]
    public void KeySoundPlayer는_Dispose_후_PreloadAsync를_호출해도_안전하다()
    {
        var player = new KeySoundPlayer();
        player.Dispose();

        var ex = Record.Exception(() => player.PreloadAsync(["nonexistent.wav"]));
        Assert.Null(ex);
    }
}
