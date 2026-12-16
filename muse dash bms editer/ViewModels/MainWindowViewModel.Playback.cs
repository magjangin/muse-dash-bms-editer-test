using System;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using bms_editer.Models;
using bms_editer.Services;

namespace bms_editer.ViewModels;

public sealed partial class MainWindowViewModel
{
    [RelayCommand]
    private void Play()
    {
        if (_audioPlayer is null)
        {
            UserMessageRequested?.Invoke("재생할 음원이 없습니다. 먼저 OGG 를 여십시오.");
            return;
        }

        // 구간 반복이 켜져 있으면 커서가 구간 안일 때만 그 자리에서, 밖이면 구간 시작(A)에서 튼다.
        if (TryGetLoopSeconds(out var loopStart, out var loopEnd))
        {
            PlayFrom(LoopPlayStart(IsPlaybackCursorVisible ? PlaybackPositionSeconds : loopStart, loopStart, loopEnd));
            return;
        }

        PlayFrom(ResolvePlayStartSeconds());
    }

    internal double ResolvePlayStartSeconds() =>
        IsPlaybackCursorVisible && PlaybackPositionSeconds < OggDurationSeconds - 0.01
            ? PlaybackPositionSeconds
            : 0;

    // 사용자에게 알려야 할 일. 예전에는 재생에 실패해도 LastErrorMessage 에 담기만 하고
    // 띄우는 곳이 없어서, 스페이스를 눌러도 아무 반응이 없는 것처럼 보였다.
    public event Action<string>? UserMessageRequested;

    [RelayCommand]
    private void Stop()
    {
        StopPlayback(resetCursor: false);
    }

    // 스페이스바 한 키로 재생/정지를 오간다. 편집하면서 가장 자주 하는 동작이다.
    [RelayCommand]
    private void TogglePlayback()
    {
        if (IsPlaying)
            StopPlayback(resetCursor: false);
        else
            Play();
    }

    // 드래그하는 동안에는 커서만 옮긴다.
    //
    // 예전에는 마우스가 움직일 때마다 PlayFrom 을 불렀다. 초당 100번 넘게 들어오는
    // 이벤트마다 오디오 장치를 닫았다 다시 열고(딸깍거림) 노트 전체를 다시 정렬했다.
    public void ScrubPreview(double ratio)
    {
        if (OggDurationSeconds <= 0)
            return;

        StopPlayback(resetCursor: false);
        PlaybackPositionSeconds = Math.Clamp(ratio, 0, 1) * OggDurationSeconds;
        IsPlaybackCursorVisible = true;
    }

    // 버튼을 뗄 때 한 번만 실제로 재생을 옮긴다.
    public void ScrubCommit(double ratio)
    {
        if (_audioPlayer is null || OggDurationSeconds <= 0)
            return;

        PlayFrom(Math.Clamp(ratio, 0, 1) * OggDurationSeconds);
    }

    public void StopPlaybackAtCurrentPosition() => StopPlayback(resetCursor: false);

    // 재생을 시작한다. 오디오 장치를 열 수 없으면(장치 없음·다른 앱이 독점) false.
    //
    // 예전에는 OggAudioPlayer 가 던진 예외를 아무도 받지 않아서, 재생 버튼 한 번에
    // 앱이 그대로 죽고 편집 중이던 내용이 전부 사라졌다.
    private bool PlayFrom(double seconds)
    {
        if (_audioPlayer is null)
            return false;

        var startSeconds = Math.Clamp(seconds, 0, OggDurationSeconds);
        _ = GetSortedNotesWithSeconds();

        try
        {
            _audioPlayer.Play(startSeconds, PlaybackSpeed);
        }
        catch (Exception ex)
        {
            StopPlayback(resetCursor: false);
            LastErrorMessage = $"재생을 시작하지 못했습니다.\n\n{ex.Message}";
            System.Diagnostics.Debug.WriteLine($"재생 실패: {ex.Message}");
            UserMessageRequested?.Invoke(LastErrorMessage);
            return false;
        }

        _playbackStall.Reset();
        _playbackStartSeconds = startSeconds;
        _playbackStartedAt = DateTimeOffset.UtcNow;
        PlaybackPositionSeconds = startSeconds;
        _lastPlaybackPositionSeconds = startSeconds;
        IsPlaybackCursorVisible = true;
        IsPlaying = true;
        _playbackTimer.Start();
        LastErrorMessage = null;
        return true;
    }

    // 테스트가 재생 타이머 한 틱을 직접 돌린다. (DispatcherTimer 는 헤드리스 xUnit 에서 돌지 않는다)
    internal void RefreshPlaybackPosition() => UpdatePlaybackPosition();

    // 테스트가 파일 없이 무음 음원을 붙인다. LoadOggAsync 는 진짜 OGG 파일을 풀어야 해서 길이를 마음대로 못 정한다.
    internal void UseAudioForTest(OggAudioData data)
    {
        StopPlayback(resetCursor: true);
        _audioPlayer?.Dispose();
        _audioPlayer = new OggAudioPlayer(data);
        OggDurationSeconds = data.DurationSeconds;
    }

    // 장치를 여는 데 걸리는 시간(블루투스는 1초 안팎)보다 넉넉하게 잡는다.
    private readonly StallDetector _playbackStall = new(thresholdMilliseconds: 3000);

    private void UpdatePlaybackPosition()
    {
        if (_audioPlayer is null)
            return;

        // 장치가 실제로 재생한 위치를 기준으로 삼는다. 벽시계를 쓰면 출력 지연만큼
        // 커서가 처음부터 앞서 나가고, 장치 클럭과도 시간이 갈수록 벌어져서
        // 화면은 맞아 보이는데 소리와는 안 맞는 상태가 된다.
        // 장치가 위치 조회를 지원하지 않을 때만 예전처럼 벽시계로 되돌아간다.
        var playedSeconds = _audioPlayer.GetPlayedSeconds();
        var currentSec = playedSeconds is { } played
            ? _playbackStartSeconds + played
            : _playbackStartSeconds + (DateTimeOffset.UtcNow - _playbackStartedAt).TotalSeconds * PlaybackSpeed;

        // 장치가 다 틀었으면 곡 끝이다. 위치 값은 드라이버에 따라 마지막 몇 샘플이 모자랄 수 있다.
        var finished = _audioPlayer.IsPlaybackFinished;
        if (finished)
            currentSec = Math.Max(currentSec, OggDurationSeconds);

        // 장치가 멈추면 위치가 얼어붙는다. 예전에는 커서가 그 자리에 선 채 재생 중 상태가 풀리지 않았다.
        if (!finished && playedSeconds is { } position && _playbackStall.Update(position, Environment.TickCount64))
        {
            StopPlayback(resetCursor: false);
            UserMessageRequested?.Invoke(
                "오디오 장치가 응답하지 않아 재생을 멈췄습니다.\n\n헤드셋·스피커 연결을 확인한 뒤 다시 재생하십시오. 커서는 멈춘 자리에 그대로 있습니다.");
            return;
        }

        // 구간 끝(B)에 닿았으면 커서를 B 너머로 옮기지 않고 시작(A)으로 되돌린다.
        // B 바로 앞까지의 키음은 먼저 울린다. A 의 키음은 PlayFrom 뒤 첫 틱이 [A, 지금) 으로 울린다.
        if (TryGetLoopSeconds(out var loopStart, out var loopEnd)
            && ShouldWrapLoop(_playbackStartSeconds, currentSec, loopStart, loopEnd))
        {
            var (tailFrom, tailTo) = KeySoundWindow(_lastPlaybackPositionSeconds, loopEnd);
            if (tailTo > tailFrom)
                PlayNotesInTimeRange(tailFrom + AudioOffsetSeconds, tailTo + AudioOffsetSeconds);

            PlayFrom(loopStart);
            return;
        }

        PlaybackPositionSeconds = currentSec;

        var (soundFrom, soundTo) = KeySoundWindow(_lastPlaybackPositionSeconds, currentSec);
        if (soundTo > soundFrom)
            PlayNotesInTimeRange(soundFrom + AudioOffsetSeconds, soundTo + AudioOffsetSeconds);

        // 장치 위치가 잠깐 뒤로 튀어도(드라이버 지터·장치 전환) 기준은 앞으로만 간다.
        // 뒤로 물리면 방금 울린 키음이 다시 울린다.
        _lastPlaybackPositionSeconds = Math.Max(_lastPlaybackPositionSeconds, currentSec);

        if (finished || PlaybackPositionSeconds >= OggDurationSeconds)
            StopPlayback(resetCursor: false, stopKeySounds: false);
    }

    // 타이머가 한참 늦게 돌면(모달 창·큰 차트 열기·디스크 대기로 UI 스레드가 막힘) 그 사이의
    // 키음을 한꺼번에 몰아 울리지 않는다. 예전에는 2초 멈칫하면 그 2초치 노트가 한 프레임에
    // 쏟아져 동시 보이스 상한(64)을 채우고 소리가 뭉개졌다. 늦은 만큼은 버리고 최근 구간만 울린다.
    public const double MaxKeySoundCatchUpSeconds = 0.25;

    // 이번 프레임에 울릴 구간 [from, to). 역행했으면 빈 구간을 돌려준다.
    public static (double From, double To) KeySoundWindow(double lastSeconds, double currentSeconds)
    {
        if (!double.IsFinite(lastSeconds) || !double.IsFinite(currentSeconds) || currentSeconds <= lastSeconds)
            return (currentSeconds, currentSeconds);

        return (Math.Max(lastSeconds, currentSeconds - MaxKeySoundCatchUpSeconds), currentSeconds);
    }

    private void PlayNotesInTimeRange(double start, double end)
    {
        if (!IsKeySoundEnabled || Bpm <= 0)
            return;

        var (notes, noteSeconds) = GetSortedNotesWithSeconds();
        if (notes.Length == 0)
            return;

        // 시작 지점 이상인 첫 노트를 미리 계산해 둔 시각 배열에서 이진 탐색으로 찾는다.
        var low = 0;
        var high = noteSeconds.Length - 1;
        var startIndex = noteSeconds.Length;

        while (low <= high)
        {
            var mid = low + (high - low) / 2;
            if (noteSeconds[mid] >= start)
            {
                startIndex = mid;
                high = mid - 1;
            }
            else
            {
                low = mid + 1;
            }
        }

        for (var i = startIndex; i < notes.Length; i++)
        {
            if (noteSeconds[i] >= end)
                break;

            PlayWavSound(notes[i].WavKey);
        }
    }

    private void StopPlayback(bool resetCursor, bool stopKeySounds = true)
    {
        // 재생을 멈췄는데 긴 키음이 끝까지 남아 울리면 멈춘 것처럼 들리지 않는다.
        // 수동 정지 시에만 끊고, 곡 자연 종료 시에는 마지막 노트 키음이 끝까지 울리게 둔다.
        if (stopKeySounds && IsPlaying)
            _keySoundPlayer.StopAll();

        _playbackTimer.Stop();
        _playbackSpeedDebounceTimer.Stop();
        _audioPlayer?.Stop();
        IsPlaying = false;

        if (resetCursor)
        {
            PlaybackPositionSeconds = 0;
            IsPlaybackCursorVisible = false;
        }
        else
        {
            PlaybackPositionSeconds = Math.Clamp(PlaybackPositionSeconds, 0, OggDurationSeconds);
        }
    }

    public void PlayWavSound(string key)
    {
        if (Chart.WavTable.TryGetValue(key, out var path))
            _keySoundPlayer.Play(path);
    }

    [RelayCommand]
    private void TestPlayWav()
    {
        if (SelectedWavItem is not null)
        {
            PlayWavSound(SelectedWavItem.Key);
        }
    }

    [RelayCommand]
    private void ToggleKeySound()
    {
        IsKeySoundEnabled = !IsKeySoundEnabled;
    }
}
