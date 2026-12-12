using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 테스트를 돌리는 동안 스피커로 소리가 나가지 않는지 본다(SilentTestRun).
public sealed class SilentOutputTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [DllImport("winmm.dll")]
    private static extern int waveOutGetNumDevs();

    private static bool WantsSound => Environment.GetEnvironmentVariable("BMSEDITER_TEST_SOUND") == "1";

    [Fact]
    public void 테스트는_무음으로_돈다() => Assert.Equal(!WantsSound, AudioOutput.Muted);

    [Fact]
    public void 사람이_직접_실행한_환경에서는_소리가_켜진다()
    {
        Assert.False(AudioOutput.ShouldMuteByDefault(_ => null));
    }

    [Theory]
    [InlineData("ANTIGRAVITY_AGENT", "1")]
    [InlineData("CLAUDECODE", "1")]
    [InlineData("CODEX_THREAD_ID", "thread-1")]
    [InlineData("CI", "true")]
    public void 에이전트나_CI_환경에서는_별도_설정_없이도_자동_무음이다(string key, string value)
    {
        Assert.True(AudioOutput.ShouldMuteByDefault(k => k == key ? value : null));
    }

    [Fact]
    public void 명시적_환경_변수는_에이전트_자동_판정보다_우선한다()
    {
        Assert.False(AudioOutput.ShouldMuteByDefault(k => k switch
        {
            "ANTIGRAVITY_AGENT" => "1",
            AudioOutput.MuteVariable => "0",
            _ => null,
        }));
        Assert.True(AudioOutput.ShouldMuteByDefault(k => k == AudioOutput.MuteVariable ? "1" : null));
    }

    // 가장 큰 소리를 넣어도 장치 버퍼는 0 이고, 소리는 평소처럼 끝까지 흘러간다.
    [Fact]
    public void 키음은_끝까지_흐르지만_장치로는_무음만_나간다()
    {
        if (WantsSound || waveOutGetNumDevs() == 0)
            return;

        var path = Path.Combine(Path.GetTempPath(), $"bms-silent-{Guid.NewGuid():N}.wav");
        WriteLoudWav(path);
        try
        {
            using var player = new KeySoundPlayer();
            var voices = (ICollection)typeof(KeySoundPlayer).GetField("_activeVoices", Private)!.GetValue(player)!;
            var buffers = (IntPtr[])typeof(KeySoundPlayer).GetField("_buffers", Private)!.GetValue(player)!;

            player.Play(path);
            SpinWait.SpinUntil(() => voices.Count > 0, 2000);

            Assert.True(SpinWait.SpinUntil(() => voices.Count == 0, 5000), "키음이 끝나지 않았습니다.");

            // 소리가 버퍼 셋보다 길어서 이때는 셋 다 한 번 이상 채워졌고, 방금 채운 것에 소리의 끝부분이 들어 있다.
            // (채우기 전의 버퍼는 초기화되지 않은 메모리라 0 이 아닐 수 있다)
            var samples = new short[256];
            foreach (var buffer in buffers)
            {
                Marshal.Copy(buffer, samples, 0, samples.Length);
                Assert.All(samples, sample => Assert.Equal(0, sample));
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void 배경음도_장치로는_무음만_나간다()
    {
        if (WantsSound)
            return;

        var loud = new byte[44100 * 4];
        Array.Fill(loud, (byte)0x7F);
        using var player = new OggAudioPlayer(new OggAudioData(loud, 44100, 2, 1.0));
        try
        {
            player.Play(0);
        }
        catch (InvalidOperationException)
        {
            return; // 출력 장치가 없는 PC
        }

        var handle = (GCHandle)typeof(OggAudioPlayer).GetField("_dataHandle", Private)!.GetValue(player)!;
        Assert.All((byte[])handle.Target!, sample => Assert.Equal(0, sample));
        Assert.Equal(0x7F, loud[0]); // 원본은 건드리지 않는다
    }

    private static void WriteLoudWav(string path)
    {
        const int dataSize = 44100 / 4 * 4;
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + dataSize);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(44100);
        writer.Write(44100 * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataSize);
        for (var i = 0; i < dataSize / 2; i++)
            writer.Write(short.MaxValue);
    }
}
