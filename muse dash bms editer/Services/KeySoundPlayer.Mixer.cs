using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace bms_editer.Services;

public sealed unsafe partial class KeySoundPlayer
{
    private void StartAudioWorker()
    {
        _playbackThread = new Thread(AudioLoop)
        {
            IsBackground = true,
            Name = "KeySoundPlayer_Mixer",

            // 믹서가 밀리면 소리가 끊긴다. 일은 짧으니 우선순위를 올려도 다른 쪽에 부담이 없다.
            Priority = ThreadPriority.AboveNormal,
        };
        _playbackThread.Start();
    }

    private void AudioLoop()
    {
        var mixBuffer = new int[BufferFrames * Channels];
        var shortBuffer = new short[BufferFrames * Channels];
        var currentBufferIndex = 0;
        var silentBuffersCount = 0;

        while (!IsDisposed)
        {
            // 백그라운드 스레드의 예외는 프로세스를 그대로 끝낸다. 소리만 포기하고 앱은 살린다.
            try
            {
                MixOneBuffer(mixBuffer, shortBuffer, ref currentBufferIndex, ref silentBuffersCount);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"키음 믹서 오류: {ex}");
                StopAll();
                CloseWaveOut();
                Thread.Sleep(100);
            }
        }

        CloseWaveOut();
    }

    internal static void ApplyGainAndClamp(int[] mixBuffer, short[] shortBuffer, int gain)
    {
        if (gain <= 0)
        {
            Array.Clear(shortBuffer, 0, shortBuffer.Length);
            return;
        }

        if (gain == 256)
        {
            // 기본 볼륨(100%): 곱셈·비트 쉬프트 생략 Fast Path + 최종 1회 클램핑
            for (var i = 0; i < shortBuffer.Length; i++)
                shortBuffer[i] = (short)Math.Clamp(mixBuffer[i], short.MinValue, short.MaxValue);
            return;
        }

        // 볼륨 스케일링 + 최종 1회 클램핑
        for (var i = 0; i < shortBuffer.Length; i++)
            shortBuffer[i] = (short)Math.Clamp((mixBuffer[i] * gain) >> 8, short.MinValue, short.MaxValue);
    }

    private void MixOneBuffer(int[] mixBuffer, short[] shortBuffer, ref int currentBufferIndex, ref int silentBuffersCount)
    {
        bool hasVoices;
        lock (_lock)
        {
            hasVoices = _activeVoices.Count > 0;
        }

        if (!hasVoices && silentBuffersCount >= BufferCount && AreAllHeadersDone())
        {
            // 활성 보이스가 없고 잔여 버퍼도 모두 재생 완료된 경우 대기
            CloseWaveOut();
            _wakeEvent.WaitOne(500);
            return;
        }

        if (!EnsureWaveOutOpen())
        {
            // 장치를 못 열면 보이스가 소비되지 않고 쌓이다가, 장치가 돌아오는 순간 한꺼번에 터진다.
            StopAll();
            Thread.Sleep(30);
            return;
        }

        var hdr = (WaveHeader*)_headerPtrs[currentBufferIndex];

        // 현재 버퍼가 재생 완료될 때까지 대기 (드라이버 스레드가 갱신하므로 Volatile 읽기)
        var flags = Volatile.Read(ref hdr->Flags);
        if ((flags & WHDR_DONE) == 0 && (flags & WHDR_PREPARED) != 0)
        {
            if (_bufferStall.Update(_submittedBuffers, Environment.TickCount64))
            {
                // 장치가 멈췄다. 이미 늦은 소리는 버리고 닫는다. 다음 소리가 날 때 다시 연다.
                _bufferStall.Reset();
                StopAll();
                CloseWaveOut();
                return;
            }

            Thread.Sleep(3);
            return;
        }

        var gain = _gain;
        bool mixedAnyVoice;

        // 락 안에서는 int 누적만 수행해 보이스별 중간 클램핑 왜곡과 락 점유 시간을 없앤다.
        if (gain == 0)
        {
            lock (_lock)
            {
                mixedAnyVoice = _activeVoices.Count > 0;
                for (var v = _activeVoices.Count - 1; v >= 0; v--)
                {
                    var voice = _activeVoices[v];
                    var samplesToCopy = Math.Min(voice.Samples.Length - voice.Position, shortBuffer.Length);
                    voice.Position += samplesToCopy;
                    if (voice.Position >= voice.Samples.Length)
                        _activeVoices.RemoveAt(v);
                }
            }

            Array.Clear(shortBuffer, 0, shortBuffer.Length);
        }
        else
        {
            Array.Clear(mixBuffer, 0, mixBuffer.Length);

            lock (_lock)
            {
                mixedAnyVoice = _activeVoices.Count > 0;
                for (var v = _activeVoices.Count - 1; v >= 0; v--)
                {
                    var voice = _activeVoices[v];
                    var remainingSamples = voice.Samples.Length - voice.Position;
                    var samplesToCopy = Math.Min(remainingSamples, mixBuffer.Length);
                    var src = voice.Samples.AsSpan(voice.Position, samplesToCopy);

                    for (var i = 0; i < src.Length; i++)
                        mixBuffer[i] += src[i];

                    voice.Position += samplesToCopy;
                    if (voice.Position >= voice.Samples.Length)
                        _activeVoices.RemoveAt(v);
                }
            }

            if (!mixedAnyVoice)
            {
                Array.Clear(shortBuffer, 0, shortBuffer.Length);
            }
            else
            {
                ApplyGainAndClamp(mixBuffer, shortBuffer, gain);
            }
        }

        silentBuffersCount = mixedAnyVoice ? 0 : silentBuffersCount + 1;

        if (AudioOutput.Muted)
            Array.Clear(shortBuffer);

        // short[] 를 중간 byte[] 없이 네이티브 버퍼에 바로 복사
        Marshal.Copy(shortBuffer, 0, _buffers[currentBufferIndex], shortBuffer.Length);

        // 헤더가 이미 준비되어 있으면 Unprepare/Prepare 커널 호출 없이 재사용한다.
        hdr->Data = _buffers[currentBufferIndex];
        hdr->BufferLength = BufferFrames * BlockAlign;
        hdr->BytesRecorded = 0;

        var writeRes = 0;
        if ((Volatile.Read(ref hdr->Flags) & WHDR_PREPARED) == 0)
        {
            hdr->Flags = 0;
            writeRes = WaveOutPrepareHeader(_waveOut, _headerPtrs[currentBufferIndex], sizeof(WaveHeader));
        }
        else
        {
            hdr->Flags &= ~WHDR_DONE;
        }

        if (writeRes == 0)
            writeRes = WaveOutWrite(_waveOut, _headerPtrs[currentBufferIndex], sizeof(WaveHeader));

        if (writeRes != 0)
        {
            // 장치 분리·독점 등으로 쓰기가 실패하면 WHDR_DONE 이 영영 오지 않으므로 장치를 닫고 다음 루프에서 재오픈한다.
            StopAll();
            CloseWaveOut();
            Thread.Sleep(50);
            return;
        }

        _submittedBuffers++;
        currentBufferIndex = (currentBufferIndex + 1) % BufferCount;
    }

    private bool EnsureWaveOutOpen()
    {
        if (_waveOut != IntPtr.Zero)
            return true;

        try
        {
            var format = new WaveFormat
            {
                FormatTag = 1,
                Channels = Channels,
                SamplesPerSec = SampleRate,
                BitsPerSample = BitsPerSample,
                BlockAlign = (short)BlockAlign,
                AvgBytesPerSec = SampleRate * BlockAlign,
                Size = 0,
            };

            var res = WaveOutOpen(out _waveOut, -1, ref format, IntPtr.Zero, IntPtr.Zero, 0);
            if (res != 0 || _waveOut == IntPtr.Zero)
                return false;

            for (var i = 0; i < BufferCount; i++)
            {
                var hdr = (WaveHeader*)_headerPtrs[i];
                hdr->Data = _buffers[i];
                hdr->BufferLength = BufferFrames * BlockAlign;
                hdr->BytesRecorded = 0;
                hdr->Flags = 0;
                if (WaveOutPrepareHeader(_waveOut, _headerPtrs[i], sizeof(WaveHeader)) == 0)
                    hdr->Flags |= WHDR_DONE;
                else
                    hdr->Flags = WHDR_DONE;
            }

            return true;
        }
        catch
        {
            CloseWaveOut();
            return false;
        }
    }

    private void CloseWaveOut()
    {
        if (_waveOut == IntPtr.Zero)
            return;

        try
        {
            WaveOutReset(_waveOut);

            for (var i = 0; i < BufferCount; i++)
            {
                var hdr = (WaveHeader*)_headerPtrs[i];
                if ((hdr->Flags & WHDR_PREPARED) != 0)
                {
                    WaveOutUnprepareHeader(_waveOut, _headerPtrs[i], sizeof(WaveHeader));
                }
            }

            WaveOutClose(_waveOut);
        }
        catch
        {
            // 무시
        }
        finally
        {
            _waveOut = IntPtr.Zero;
        }
    }

    private bool AreAllHeadersDone()
    {
        for (var i = 0; i < BufferCount; i++)
        {
            var hdr = (WaveHeader*)_headerPtrs[i];
            var flags = Volatile.Read(ref hdr->Flags);
            if ((flags & WHDR_PREPARED) != 0 && (flags & WHDR_DONE) == 0)
                return false;
        }

        return true;
    }

    private const int WHDR_DONE = 0x00000001;
    private const int WHDR_PREPARED = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormat
    {
        public short FormatTag;
        public short Channels;
        public int SamplesPerSec;
        public int AvgBytesPerSec;
        public short BlockAlign;
        public short BitsPerSample;
        public short Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public int BufferLength;
        public int BytesRecorded;
        public IntPtr User;
        public int Flags;
        public int Loops;
        public IntPtr Next;
        public IntPtr Reserved;
    }

    [LibraryImport("winmm.dll", EntryPoint = "waveOutOpen")]
    private static partial int WaveOutOpen(out IntPtr hWaveOut, int deviceId, ref WaveFormat format, IntPtr callback, IntPtr instance, int flags);

    [LibraryImport("winmm.dll", EntryPoint = "waveOutPrepareHeader")]
    private static partial int WaveOutPrepareHeader(IntPtr hWaveOut, IntPtr header, int headerSize);

    [LibraryImport("winmm.dll", EntryPoint = "waveOutWrite")]
    private static partial int WaveOutWrite(IntPtr hWaveOut, IntPtr header, int headerSize);

    [LibraryImport("winmm.dll", EntryPoint = "waveOutReset")]
    private static partial int WaveOutReset(IntPtr hWaveOut);

    [LibraryImport("winmm.dll", EntryPoint = "waveOutUnprepareHeader")]
    private static partial int WaveOutUnprepareHeader(IntPtr hWaveOut, IntPtr header, int headerSize);

    [LibraryImport("winmm.dll", EntryPoint = "waveOutClose")]
    private static partial int WaveOutClose(IntPtr hWaveOut);

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int PlaySound(string pszSound, IntPtr hmod, int fdwSound);
}
