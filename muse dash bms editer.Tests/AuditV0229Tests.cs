using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using bms_editer.Services;
using bms_editer.ViewModels;
using Xunit;

namespace bms_editer.Tests;

// v0.2.29: 재생 중 오디오 장치가 응답을 멈추면(절전 복귀·장치 분리) 앱을 다시 켤 때까지 키음이 안 나던 문제.
//
// 실제 장치를 열어 waveOutPause 로 세운다. 버퍼 완료 신호가 오지 않고 재생 위치가 얼어붙는 것까지 같다.
// 출력 장치가 없는 PC 에서는 아무것도 확인하지 않고 끝난다. 소리는 전부 무음이다.
public sealed class AuditV0229Tests : IDisposable
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0229-" + Guid.NewGuid().ToString("N"));

    public AuditV0229Tests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    [DllImport("winmm.dll")]
    private static extern int waveOutGetNumDevs();

    [DllImport("winmm.dll")]
    private static extern int waveOutPause(IntPtr handle);

    private static IntPtr DeviceOf(object owner) =>
        (IntPtr)owner.GetType().GetField("_waveOut", Private)!.GetValue(owner)!;

    private static bool WaitUntil(Func<bool> condition, int milliseconds)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < milliseconds)
        {
            if (condition())
                return true;
            Thread.Sleep(10);
        }
        return condition();
    }

    private string WriteSilentWav(string name, double seconds)
    {
        var path = Path.Combine(_dir, name);
        var data = new byte[(int)(44100 * seconds) * 4];
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + data.Length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(44100);
        writer.Write(44100 * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(data.Length);
        writer.Write(data);
        return path;
    }

    [Fact]
    public void 장치가_멈추면_키음_장치를_다시_열어_다음_소리를_낸다()
    {
        if (waveOutGetNumDevs() == 0)
            return;

        using var player = new KeySoundPlayer();
        var voices = (ICollection)typeof(KeySoundPlayer).GetField("_activeVoices", Private)!.GetValue(player)!;

        player.Play(WriteSilentWav("long.wav", 10));
        if (!WaitUntil(() => DeviceOf(player) != IntPtr.Zero, 3000))
            return; // 다른 앱이 장치를 독점하고 있다

        Assert.Equal(0, waveOutPause(DeviceOf(player)));

        // 10초짜리 소리가 아직 남아 있어야 할 때 버려졌다면, 멈춘 것을 알아챈 것이다.
        Assert.True(WaitUntil(() => voices.Count == 0, 5000), "멈춘 장치를 계속 기다립니다.");

        player.Play(WriteSilentWav("short.wav", 0.2));
        Assert.True(WaitUntil(() => voices.Count > 0, 2000), "새 소리가 들어가지 않았습니다.");
        Assert.True(WaitUntil(() => voices.Count == 0, 3000), "다시 연 장치가 소리를 내지 못합니다.");
    }

    [Fact]
    public void 장치가_멈추면_배경음_재생을_멈추고_알린다()
    {
        if (waveOutGetNumDevs() == 0)
            return;

        using var vm = new MainWindowViewModel();
        var audio = new OggAudioPlayer(new OggAudioData(new byte[44100 * 4 * 30], 44100, 2, 30.0));
        typeof(MainWindowViewModel).GetField("_audioPlayer", Private)!.SetValue(vm, audio);
        vm.OggDurationSeconds = 30;

        string? message = null;
        vm.UserMessageRequested += text => message = text;
        var tick = typeof(MainWindowViewModel).GetMethod("UpdatePlaybackPosition", Private)!;
        bool Tick(Func<bool> condition, int milliseconds) =>
            WaitUntil(() => { tick.Invoke(vm, null); return condition(); }, milliseconds);

        vm.PlayCommand.Execute(null);
        if (!vm.IsPlaying)
            return; // 다른 앱이 장치를 독점하고 있다

        Assert.True(Tick(() => vm.PlaybackPositionSeconds > 0.2, 5000), "재생 위치가 나아가지 않습니다.");
        Assert.Equal(0, waveOutPause(DeviceOf(audio)));
        Assert.True(Tick(() => !vm.IsPlaying, 6000), "멈춘 장치를 계속 재생 중으로 봅니다.");

        Assert.Contains("오디오 장치", message);
        Assert.True(vm.IsPlaybackCursorVisible);
        Assert.InRange(vm.PlaybackPositionSeconds, 0.2, 3.0);

        // 다시 누르면 멈춘 자리에서 이어진다.
        var stoppedAt = vm.PlaybackPositionSeconds;
        vm.PlayCommand.Execute(null);
        Assert.True(Tick(() => vm.PlaybackPositionSeconds > stoppedAt + 0.1, 5000), "다시 재생되지 않습니다.");
    }

    [Fact]
    public void 값이_바뀌는_동안은_오래_걸려도_멈춘_것으로_보지_않는다()
    {
        var stall = new StallDetector(1000);

        Assert.False(stall.Update(0, 0));
        Assert.False(stall.Update(0, 999));
        Assert.False(stall.Update(0.5, 5000));   // 화면이 한참 막혔다 풀려도 값이 나아갔으면 괜찮다
        Assert.False(stall.Update(0.5, 5999));
        Assert.True(stall.Update(0.5, 6000));

        stall.Reset();
        Assert.False(stall.Update(0.5, 9000));
    }
}
