using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using bms_editer.Models;
using bms_editer.Services;
using bms_editer.ViewModels;
using bms_editer.Views.Controls;
using Xunit;
using Xunit.Abstractions;

namespace bms_editer.Tests;

// 구간 반복(A-B) 재생. (MainWindowViewModel.Loop.cs — rhythm bms editer 에서 옮겨 왔다)
public sealed class LoopPlaybackTests(ITestOutputHelper output)
{
    // BPM 120 · 4/4 이면 한 마디가 2초다. 10초짜리 무음이면 5마디.
    private static MainWindowViewModel CreatePlayerVm(double seconds = 10.0)
    {
        const int sampleRate = 8000;
        var frames = (int)(seconds * sampleRate);
        var vm = new MainWindowViewModel();
        vm.UseAudioForTest(new OggAudioData(new byte[frames * 4], sampleRate, 2, seconds));
        vm.Bpm = 120;
        return vm;
    }

    private static void PutCursor(MainWindowViewModel vm, double seconds)
    {
        vm.PlaybackPositionSeconds = seconds;
        vm.IsPlaybackCursorVisible = true;
    }

    [Theory]
    [InlineData(0.0, "#000")]
    [InlineData(12.0, "#012")]
    [InlineData(12.1875, "#012 +3/16")]
    [InlineData(3.5, "#003 +1/2")]
    [InlineData(1.0 / 3.0, "#000 +1/3")]
    [InlineData(double.NaN, "-")]
    public void 마디_위치는_파형_라벨과_같은_꼴로_적는다(double position, string expected)
    {
        Assert.Equal(expected, MainWindowViewModel.FormatMeasurePosition(position));
    }

    [Fact]
    public void 처음에는_구간이_없고_꺼져_있다()
    {
        using var vm = CreatePlayerVm();

        Assert.False(vm.IsLoopEnabled);
        Assert.False(vm.HasLoopRange);
        Assert.False(vm.TryGetLoopSeconds(out _, out _));
        Assert.Contains("구간 없음", vm.LoopRangeText);
    }

    [Fact]
    public void A와_B를_커서로_정하면_구간이_켜지고_마디_위치로_남는다()
    {
        using var vm = CreatePlayerVm();

        PutCursor(vm, 2.0);
        vm.SetLoopStartAtCursorCommand.Execute(null);
        Assert.Equal(1.0, vm.LoopStartPosition, 9);
        Assert.False(vm.IsLoopEnabled); // 끝이 아직 없다

        PutCursor(vm, 6.0);
        vm.SetLoopEndAtCursorCommand.Execute(null);
        Assert.Equal(3.0, vm.LoopEndPosition, 9);

        Assert.True(vm.IsLoopEnabled);
        Assert.True(vm.IsLoopActive);
        Assert.Contains("#001 ~ #003", vm.LoopRangeText);
        Assert.Contains("4.00초", vm.LoopRangeText);

        Assert.True(vm.TryGetLoopSeconds(out var start, out var end));
        Assert.Equal(2.0, start, 6);
        Assert.Equal(6.0, end, 6);
    }

    [Fact]
    public void 격자에_맞추기가_켜져_있으면_가까운_격자_칸에_붙는다()
    {
        using var vm = CreatePlayerVm();
        vm.SnapToGrid = true;
        vm.BeatSplit = 16;

        // 2.1초 = 1.05마디. 16분할이면 1.0625(=17/16)가 가장 가깝다.
        PutCursor(vm, 2.1);
        vm.SetLoopStartAtCursorCommand.Execute(null);
        Assert.Equal(17.0 / 16.0, vm.LoopStartPosition, 9);

        vm.SnapToGrid = false;
        vm.SetLoopStartAtCursorCommand.Execute(null);
        Assert.Equal(1.05, vm.LoopStartPosition, 9);
    }

    [Fact]
    public void 커서_시각에는_음원_오프셋을_더해야_격자_자리가_된다()
    {
        using var vm = CreatePlayerVm();
        vm.SnapToGrid = false;
        vm.AudioOffsetMs = 100; // 음원을 0.1초 뒤로 민다

        // 화면에서 커서는 음원 시각 + 오프셋 자리에 그려진다. 1.9초 커서는 차트 2.0초(1마디) 위에 있다.
        PutCursor(vm, 1.9);
        vm.SetLoopStartAtCursorCommand.Execute(null);
        Assert.Equal(1.0, vm.LoopStartPosition, 6);

        PutCursor(vm, 3.9);
        vm.SetLoopEndAtCursorCommand.Execute(null);
        Assert.Equal(2.0, vm.LoopEndPosition, 6);

        // 재생은 음원 시각으로 돌아간다.
        Assert.True(vm.TryGetLoopSeconds(out var start, out var end));
        Assert.Equal(1.9, start, 6);
        Assert.Equal(3.9, end, 6);
    }

    [Fact]
    public void 시작을_끝보다_뒤에_정하면_끝을_버린다()
    {
        using var vm = CreatePlayerVm();

        PutCursor(vm, 2.0);
        vm.SetLoopStartAtCursorCommand.Execute(null);
        PutCursor(vm, 4.0);
        vm.SetLoopEndAtCursorCommand.Execute(null);
        Assert.True(vm.IsLoopActive);

        PutCursor(vm, 6.0);
        vm.SetLoopStartAtCursorCommand.Execute(null);

        Assert.Equal(3.0, vm.LoopStartPosition, 9);
        Assert.True(double.IsNaN(vm.LoopEndPosition));
        Assert.False(vm.IsLoopActive);
        Assert.False(vm.TryGetLoopSeconds(out _, out _));
    }

    [Fact]
    public void 구간_없이_켜면_커서가_있는_마디_하나를_반복한다()
    {
        using var vm = CreatePlayerVm();

        PutCursor(vm, 5.0); // 2.5마디
        vm.ToggleLoopCommand.Execute(null);

        Assert.True(vm.IsLoopActive);
        Assert.Equal(2.0, vm.LoopStartPosition, 9);
        Assert.Equal(3.0, vm.LoopEndPosition, 9);

        vm.ToggleLoopCommand.Execute(null);
        Assert.False(vm.IsLoopEnabled);
        Assert.True(vm.HasLoopRange); // 끄기만 하고 구간은 남긴다
    }

    [Fact]
    public void 토글_버튼으로_켜도_L과_똑같이_구간을_만든다()
    {
        using var vm = CreatePlayerVm();

        PutCursor(vm, 1.0);
        vm.IsLoopEnabled = true; // 패널 토글 버튼의 양방향 바인딩

        Assert.True(vm.IsLoopActive);
        Assert.Equal(0.0, vm.LoopStartPosition, 9);
        Assert.Equal(1.0, vm.LoopEndPosition, 9);
    }

    [Fact]
    public void 선택한_노트가_있으면_그_노트들이_걸친_마디를_통째로_반복한다()
    {
        using var vm = CreatePlayerVm();
        vm.Chart.Notes.Add(new BmsNote { LaneId = "13", Measure = 1, Position = 0.5, WavKey = "01" });
        vm.Chart.Notes.Add(new BmsNote { LaneId = "14", Measure = 3, Position = 0.25, WavKey = "01" });
        vm.SelectAllNotesCommand.Execute(null);
        Assert.Equal(2, vm.SelectedNotes.Count);

        vm.LoopSelectedMeasuresCommand.Execute(null);

        Assert.True(vm.IsLoopActive);
        Assert.Equal(1.0, vm.LoopStartPosition, 9);
        Assert.Equal(4.0, vm.LoopEndPosition, 9);
    }

    [Fact]
    public void 선택이_없으면_선택_마디_반복은_안내만_한다()
    {
        using var vm = CreatePlayerVm();

        vm.LoopSelectedMeasuresCommand.Execute(null);

        Assert.False(vm.IsLoopEnabled);
        Assert.False(vm.HasLoopRange);
        Assert.Contains("선택", vm.DocumentNotice);
    }

    [Fact]
    public void 지우면_구간과_반복이_모두_사라진다()
    {
        using var vm = CreatePlayerVm();
        PutCursor(vm, 1.0);
        vm.ToggleLoopCommand.Execute(null);
        Assert.True(vm.IsLoopActive);

        vm.ClearLoopCommand.Execute(null);

        Assert.False(vm.IsLoopEnabled);
        Assert.True(double.IsNaN(vm.LoopStartPosition));
        Assert.True(double.IsNaN(vm.LoopEndPosition));
    }

    [Fact]
    public async Task 새_문서를_만들면_앞_문서의_구간을_남기지_않는다()
    {
        using var vm = CreatePlayerVm();
        PutCursor(vm, 1.0);
        vm.ToggleLoopCommand.Execute(null);
        Assert.True(vm.IsLoopActive);

        await vm.NewFileCommand.ExecuteAsync(null);

        Assert.False(vm.IsLoopEnabled);
        Assert.False(vm.HasLoopRange);
    }

    [Fact]
    public void 곡_끝을_넘는_구간은_음원_끝에서_자른다()
    {
        using var vm = CreatePlayerVm(); // 10초 = 5마디

        PutCursor(vm, 8.0);
        vm.SetLoopStartAtCursorCommand.Execute(null); // 4마디 = 8초
        vm.LoopEndPosition = 7.0;                     // 14초. 곡 끝(10초)보다 뒤
        vm.IsLoopEnabled = true;

        Assert.True(vm.TryGetLoopSeconds(out var start, out var end));
        Assert.Equal(8.0, start, 6);
        Assert.Equal(10.0, end, 6);
    }

    [Fact]
    public void 곡_끝_뒤에만_있는_구간은_재생에_쓰지_않는다()
    {
        using var vm = CreatePlayerVm();
        vm.LoopStartPosition = 6.0; // 12초
        vm.LoopEndPosition = 7.0;
        vm.IsLoopEnabled = true;

        Assert.True(vm.IsLoopActive);
        Assert.False(vm.TryGetLoopSeconds(out _, out _));
    }

    [Theory]
    [InlineData(3.0, 6.0, true)]   // 구간 안에서 시작해 끝에 닿았다
    [InlineData(3.0, 6.3, true)]   // 화면이 잠깐 밀려 끝을 지나쳤다
    [InlineData(0.0, 6.0, true)]   // 구간 앞에서 시작해도 끝에 닿으면 되돌린다
    [InlineData(2.0, 5.9, false)]  // 아직 끝 전
    [InlineData(7.0, 8.0, false)]  // 구간 뒤를 눌러 튼 재생은 그대로 간다
    public void 끝에_닿은_재생만_시작으로_되돌린다(double playbackStart, double current, bool expected)
    {
        Assert.Equal(expected, MainWindowViewModel.ShouldWrapLoop(playbackStart, current, loopStart: 2.0, loopEnd: 6.0));
    }

    [Theory]
    [InlineData(3.0, 3.0)]  // 구간 안: 그 자리에서
    [InlineData(1.0, 2.0)]  // 구간 앞: 시작에서
    [InlineData(6.0, 2.0)]  // 구간 끝: 시작에서
    [InlineData(9.0, 2.0)]  // 구간 뒤: 시작에서
    public void 구간이_켜진_채_재생하면_커서가_구간_밖일_때_시작에서_튼다(double cursor, double expected)
    {
        Assert.Equal(expected, MainWindowViewModel.LoopPlayStart(cursor, loopStart: 2.0, loopEnd: 6.0), 9);
    }

    private static bool WaitUntil(Func<bool> condition, int milliseconds)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < milliseconds)
        {
            if (condition())
                return true;

            Thread.Sleep(5);
        }

        return condition();
    }

    [Fact]
    public void 재생하면_구간_끝에서_시작으로_돌아가_계속_재생한다()
    {
        using var vm = CreatePlayerVm();
        vm.LoopStartPosition = 1.0;  // 2.0초
        vm.LoopEndPosition = 1.25;   // 2.5초
        vm.IsLoopEnabled = true;
        PutCursor(vm, 0.0);

        vm.PlayCommand.Execute(null);
        if (!vm.IsPlaying)
        {
            output.WriteLine("재생 장치가 없거나 다른 앱이 독점하고 있어 실제 재생 확인을 건너뜁니다.");
            return;
        }

        // 구간 밖(0초)에 있던 커서는 시작(A)에서 튼다.
        Assert.Equal(2.0, vm.PlaybackPositionSeconds, 6);

        var maxSeen = 0.0;
        var reachedNearEnd = false;
        var wrapped = false;
        WaitUntil(() =>
        {
            vm.RefreshPlaybackPosition();
            var position = vm.PlaybackPositionSeconds;
            maxSeen = Math.Max(maxSeen, position);
            if (position >= 2.3)
                reachedNearEnd = true;
            else if (reachedNearEnd && position < 2.2)
                wrapped = true;

            return wrapped;
        }, 4000);

        Assert.True(reachedNearEnd, $"구간 끝 가까이 가지 않았습니다 (최대 {maxSeen:0.000}초)");
        Assert.True(wrapped, $"구간 끝에서 시작으로 돌아가지 않았습니다 (최대 {maxSeen:0.000}초)");
        Assert.True(maxSeen < 2.5, $"커서가 구간 끝(2.5초)을 넘어 그려졌습니다 (최대 {maxSeen:0.000}초)");
        Assert.True(vm.IsPlaying, "되돌아간 뒤에도 재생 중이어야 합니다");
        output.WriteLine($"실제 재생으로 확인: 최대 {maxSeen:0.000}초에서 2.0초로 되돌아감");

        vm.StopCommand.Execute(null);
    }

    // ── 단축키 ────────────────────────────────────────────────────────────

    [Fact]
    public void 대괄호와_L_키로_구간을_정하고_끈다() => HoldTestSupport.RunOnUiThread(() =>
    {
        using var vm = CreatePlayerVm();
        vm.SnapToGrid = false;
        var window = new bms_editer.MainWindow { DataContext = vm };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        void Press(PhysicalKey key)
        {
            window.KeyPressQwerty(key, RawInputModifiers.None);
            window.KeyReleaseQwerty(key, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }

        PutCursor(vm, 2.0);
        Press(PhysicalKey.BracketLeft);
        PutCursor(vm, 4.0);
        Press(PhysicalKey.BracketRight);

        Assert.Equal(1.0, vm.LoopStartPosition, 6);
        Assert.Equal(2.0, vm.LoopEndPosition, 6);
        Assert.True(vm.IsLoopActive);

        Press(PhysicalKey.L);
        Assert.False(vm.IsLoopEnabled);

        window.Close();
    });

    // ── 그리기 ────────────────────────────────────────────────────────────

    // RowHeight 16 × VerticalZoom 1 × (BeatSplit 16 / GridMeasure 4) = 마디당 64px. 4마디 = 256px.
    private static NoteGridControl Grid(double loopStart, double loopEnd, bool enabled) => new()
    {
        Lanes = LaneDefinition.CreateDefault(),
        Notes = Array.Empty<BmsNote>(),
        MeasureCount = 4,
        RowHeight = 16,
        VerticalZoom = 1,
        HorizontalZoom = 1,
        LaneWidth = 40,
        BeatSplit = 16,
        GridMeasure = 4,
        Bpm = 120,
        LoopStartPosition = loopStart,
        LoopEndPosition = loopEnd,
        IsLoopEnabled = enabled,
    };

    private static string Artifact(string name) => Path.Combine(HoldTestSupport.ArtifactDirectory("loop"), name);

    [Fact]
    public void 켜진_구간은_격자에_주황_띠와_경계선으로_그려진다() => HoldTestSupport.RunOnUiThread(() =>
    {
        // 세로 보기는 아래가 0마디다. 1마디는 y=192, 3마디는 y=64. 격자선은 4px 간격이라 2px 어긋난 줄을 읽는다.
        // 레인 번호 글자는 맨 아래(y≈235 아래)에 있어 y=210 은 비어 있다.
        var snapshot = GridSnapshot.Capture(Grid(1.0, 3.0, enabled: true));
        snapshot.Save(Artifact("loop-enabled.png"));

        var inside = snapshot.At(60, 130);
        var outside = snapshot.At(60, 210);
        Assert.True(inside.R > outside.R + 20, $"구간 안 {inside} · 밖 {outside}");
        Assert.True(inside.R > inside.B, $"구간 안이 주황빛이 아닙니다 {inside}");

        var edge = snapshot.At(60, 192);
        Assert.True(edge.R > 200 && edge.B < 150, $"A 경계선이 마디선에 가려졌습니다 {edge}");
    });

    [Fact]
    public void 꺼진_구간은_흐린_회색으로만_남는다() => HoldTestSupport.RunOnUiThread(() =>
    {
        var enabled = GridSnapshot.Capture(Grid(1.0, 3.0, enabled: true)).At(60, 130);
        var disabledSnapshot = GridSnapshot.Capture(Grid(1.0, 3.0, enabled: false));
        disabledSnapshot.Save(Artifact("loop-disabled.png"));
        var disabled = disabledSnapshot.At(60, 130);

        Assert.True(enabled.R > disabled.R + 15, $"켜짐 {enabled} · 꺼짐 {disabled}");
        Assert.True(Math.Abs(disabled.R - disabled.G) < 20, $"꺼진 구간이 회색이 아닙니다 {disabled}");
    });

    [Fact]
    public void 구간이_없으면_아무것도_더_그리지_않는다() => HoldTestSupport.RunOnUiThread(() =>
    {
        var plain = GridSnapshot.Capture(Grid(double.NaN, double.NaN, enabled: false));
        var withLoop = GridSnapshot.Capture(Grid(1.0, 3.0, enabled: true));

        Assert.NotEqual(withLoop.At(60, 130), plain.At(60, 130));
        Assert.Equal(plain.At(60, 210), withLoop.At(60, 210)); // 구간 밖은 그대로
    });

    // 파형의 A·B 글자는 마디 라벨(11px)보다 확실히 커야 한다. 12px 일 때는 파형 막대 사이에서 잘 안 보였다.
    [Fact]
    public void 파형의_A_B_글자는_마디_라벨보다_크게_그린다() => HoldTestSupport.RunOnUiThread(() =>
    {
        var waveform = new OggWaveformControl
        {
            Width = 120,
            MeasureCount = 4,
            RowHeight = 16,
            VerticalZoom = 1,
            HorizontalZoom = 1,
            BeatSplit = 16,
            GridMeasure = 4,
            Bpm = 120,
            LoopStartPosition = 1.0,
            LoopEndPosition = 3.0,
            IsLoopEnabled = true,
        };
        var snapshot = GridSnapshot.Capture(waveform);
        snapshot.Save(Artifact("loop-waveform-labels.png"));

        // 세로 보기에서 1마디(A)는 y=192 이고 글자는 그 바로 위 오른쪽 끝에 놓인다.
        // 글자 색(주황)이 칠해진 줄 수가 곧 글자 높이다. A 선(y≈191~193)은 세지 않는다.
        var rows = 0;
        for (var y = 140; y < 190; y++)
        {
            for (var x = 60; x < 120; x++)
            {
                var c = snapshot.At(x, y);
                if (c.R > 180 && c.G > 120 && c.B < 130)
                {
                    rows++;
                    break;
                }
            }
        }

        output.WriteLine($"A 글자 높이: {rows}px");
        Assert.True(rows >= 11, $"A 글자 높이가 {rows}px 뿐입니다");
    });
}
