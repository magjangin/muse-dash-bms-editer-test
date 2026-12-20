using System;
using System.IO;
using System.Runtime.InteropServices;

namespace bms_editer.Services;

public sealed record PcmAudioData(short[] Samples, int SampleRate, int Channels)
{
    public int FrameCount => Channels > 0 ? Samples.Length / Channels : 0;
}

public static class WavDecoder
{
    public const int TargetSampleRate = 44100;
    public const int TargetChannels = 2;

    public static PcmAudioData? Decode(string filePath) => Decode(filePath, out _);

    internal static PcmAudioData? Decode(string filePath, out bool isValidSilent) =>
        Decode(filePath, out isValidSilent, MaxDataChunkBytes);

    // 키음 하나에 512MB 를 넘는 PCM 은 없다. 손상된 헤더나 잘못 고른 파일을 통째로 메모리에 올리지 않는다.
    internal const long MaxDataChunkBytes = 512L * 1024 * 1024;

    internal static PcmAudioData? Decode(string filePath, out bool isValidSilent, long maxDataChunkBytes)
    {
        isValidSilent = false;
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return null;

        var ext = Path.GetExtension(filePath);
        if (string.Equals(ext, ".ogg", StringComparison.OrdinalIgnoreCase))
            return DecodeOgg(filePath);

        try
        {
            using var stream = File.OpenRead(filePath);
            using var reader = new BinaryReader(stream);

            if (stream.Length < 12)
                return null;

            var riff = reader.ReadBytes(4);
            if (riff[0] != 'R' || riff[1] != 'I' || riff[2] != 'F' || riff[3] != 'F')
                return null;

            reader.ReadInt32(); // fileSize

            var wave = reader.ReadBytes(4);
            if (wave[0] != 'W' || wave[1] != 'A' || wave[2] != 'V' || wave[3] != 'E')
                return null;

            short audioFormat = 0;
            short channels = 0;
            int sampleRate = 0;
            short bitsPerSample = 0;
            byte[]? dataBytes = null;

            while (stream.Position + 8 <= stream.Length)
            {
                var chunkIdBytes = reader.ReadBytes(4);
                var chunkId = System.Text.Encoding.ASCII.GetString(chunkIdBytes);
                var chunkSize = reader.ReadInt32();

                // 녹음을 끝맺지 못한(스트리밍) WAV 는 data 크기 칸이 0xFFFFFFFF(-1) 로 남는다. 0 은 정상 무음 더미일 수 있어 그대로 둔다.
                // 예전에는 이런 파일을 통째로 버렸다. data 는 보통 마지막 청크라 파일 끝까지를 소리로 본다.
                var isOpenEndedData = chunkId == "data" && chunkSize < 0;
                if (chunkSize < 0 && !isOpenEndedData)
                    break;

                var safeChunkSize = isOpenEndedData
                    ? (int)Math.Min(int.MaxValue, stream.Length - stream.Position)
                    : (int)Math.Min((long)chunkSize, stream.Length - stream.Position);

                if (chunkId == "fmt ")
                {
                    if (safeChunkSize < 16)
                        return null;

                    audioFormat = reader.ReadInt16();
                    channels = reader.ReadInt16();
                    sampleRate = reader.ReadInt32();
                    reader.ReadInt32(); // byteRate
                    reader.ReadInt16(); // blockAlign
                    bitsPerSample = reader.ReadInt16();

                    var readBytes = 16;

                    // WAVE_FORMAT_EXTENSIBLE (0xFFFE) 처리
                    if ((audioFormat == -2 || audioFormat == unchecked((short)0xFFFE)) && safeChunkSize >= 18)
                    {
                        var extraSize = reader.ReadInt16();
                        readBytes += 2;
                        if (extraSize >= 22 && safeChunkSize >= 40)
                        {
                            reader.ReadInt16(); // validBitsPerSample
                            reader.ReadInt32(); // channelMask
                            var subFormatTag = reader.ReadInt16(); // 첫 2바이트가 GUID 포맷 (1 = PCM, 3 = Float)
                            reader.ReadBytes(14); // 나머지 14바이트 GUID
                            readBytes += 22;
                            audioFormat = subFormatTag;
                        }
                    }

                    var remaining = Math.Max(0, safeChunkSize - readBytes);
                    if (remaining > 0)
                    {
                        if (stream.CanSeek)
                            stream.Seek(remaining, SeekOrigin.Current);
                        else
                            reader.ReadBytes(remaining);
                    }

                    if (dataBytes is not null)
                        break;
                }
                else if (chunkId == "data")
                {
                    if (safeChunkSize > maxDataChunkBytes)
                        return null;

                    dataBytes = reader.ReadBytes(safeChunkSize);
                    if (isOpenEndedData)
                        break;
                    if (channels > 0 && sampleRate > 0)
                        break;
                }
                else
                {
                    if (stream.CanSeek)
                        stream.Seek(safeChunkSize, SeekOrigin.Current);
                    else
                        reader.ReadBytes(safeChunkSize);
                }

                // RIFF 청크 2바이트 워드 패딩 처리
                if (chunkSize > 0 && (chunkSize & 1) != 0 && stream.Position < stream.Length)
                {
                    stream.Position++;
                }
            }

            if (dataBytes is null || channels <= 0 || sampleRate <= 0 || bitsPerSample <= 0)
                return null;

            // PCM(1) 또는 IEEE Float(3) 지원
            if (audioFormat != 1 && audioFormat != 3)
                return null;

            // 비정상 저샘플링 헤더(예: 1Hz OOM 방지)는 float 변환 전에 조기 차단한다.
            if (sampleRate < MinSupportedSampleRate)
                return new PcmAudioData(Array.Empty<short>(), TargetSampleRate, TargetChannels);

            var bytesPerFrame = (bitsPerSample / 8) * channels;
            if (bytesPerFrame <= 0)
                return null;

            var totalFrames = dataBytes.Length / bytesPerFrame;
            if (totalFrames == 0)
            {
                isValidSilent = true;
                return null;
            }

            // 가장 흔한 44.1kHz 16-bit PCM(모노/스테레오)은 float 변환·리샘플링 없이 바로 short[] 로 옮긴다.
            if (audioFormat == 1 && bitsPerSample == 16 && sampleRate == TargetSampleRate && (channels == 1 || channels == 2))
            {
                var fastShorts = ExtractPcm16Stereo44100(dataBytes, channels);
                return fastShorts is null || fastShorts.Length == 0
                    ? null
                    : new PcmAudioData(fastShorts, TargetSampleRate, TargetChannels);
            }

            var sourceFrames = ExtractFrames(dataBytes, audioFormat, channels, bitsPerSample);
            if (sourceFrames is null || sourceFrames.Length == 0)
                return null;

            var resampled = ResampleToStereo44100(sourceFrames, channels, sampleRate);
            return new PcmAudioData(resampled, TargetSampleRate, TargetChannels);
        }
        catch
        {
            return null;
        }
    }

    private static short[]? ExtractPcm16Stereo44100(byte[] data, int channels)
    {
        var totalSamples = data.Length / sizeof(short);
        var frames = totalSamples / channels;
        if (frames <= 0 || frames > MaxResampledFrames)
            return null;

        var src = MemoryMarshal.Cast<byte, short>(data.AsSpan(0, frames * channels * sizeof(short)));
        if (channels == 2)
            return src.ToArray();

        var output = new short[frames * TargetChannels];
        for (var i = 0; i < frames; i++)
        {
            var s = src[i];
            output[i * 2] = s;
            output[i * 2 + 1] = s;
        }
        return output;
    }

    private static PcmAudioData? DecodeOgg(string filePath)
    {
        try
        {
            var data = OggDecoder.Decode(filePath);
            if (data.Pcm16.Length == 0 || data.SampleRate < MinSupportedSampleRate || data.Channels <= 0)
                return null;

            var totalShorts = data.Pcm16.Length / sizeof(short);
            var frameCount = totalShorts / data.Channels;
            if (frameCount == 0 || frameCount > MaxResampledFrames)
                return null;

            var usableSamples = frameCount * data.Channels;
            var shorts = MemoryMarshal.Cast<byte, short>(data.Pcm16.AsSpan(0, usableSamples * sizeof(short)));

            if (data.SampleRate == TargetSampleRate && (data.Channels == 1 || data.Channels == 2))
            {
                if (data.Channels == 2)
                    return new PcmAudioData(shorts.ToArray(), TargetSampleRate, TargetChannels);

                var stereo = new short[frameCount * TargetChannels];
                for (var i = 0; i < frameCount; i++)
                {
                    var s = shorts[i];
                    stereo[i * 2] = s;
                    stereo[i * 2 + 1] = s;
                }
                return new PcmAudioData(stereo, TargetSampleRate, TargetChannels);
            }

            var sourceFrames = new float[usableSamples];
            for (var i = 0; i < usableSamples; i++)
                sourceFrames[i] = shorts[i] / 32768f;

            var resampled = ResampleToStereo44100(sourceFrames, data.Channels, data.SampleRate);
            return new PcmAudioData(resampled, TargetSampleRate, TargetChannels);
        }
        catch
        {
            return null;
        }
    }

    private static float[]? ExtractFrames(byte[] data, short format, short channels, short bitsPerSample)
    {
        var bytesPerSample = bitsPerSample / 8;
        if (bytesPerSample <= 0) return null;

        var totalSamples = data.Length / bytesPerSample;
        var frames = totalSamples / channels;
        var result = new float[frames * channels];

        if (format == 1) // PCM
        {
            if (bitsPerSample == 8)
            {
                for (var i = 0; i < result.Length; i++)
                    result[i] = (data[i] - 128) / 128f;
            }
            else if (bitsPerSample == 16)
            {
                for (var i = 0; i < result.Length; i++)
                {
                    var offset = i * 2;
                    short s = (short)(data[offset] | (data[offset + 1] << 8));
                    result[i] = s / 32768f;
                }
            }
            else if (bitsPerSample == 24)
            {
                for (var i = 0; i < result.Length; i++)
                {
                    var offset = i * 3;
                    var sample24 = (data[offset] << 8) | (data[offset + 1] << 16) | (data[offset + 2] << 24);
                    result[i] = sample24 / 2147483648f;
                }
            }
            else if (bitsPerSample == 32)
            {
                for (var i = 0; i < result.Length; i++)
                {
                    var offset = i * 4;
                    var s = BitConverter.ToInt32(data, offset);
                    result[i] = s / 2147483648f;
                }
            }
            else
            {
                return null;
            }
        }
        else if (format == 3) // IEEE Float
        {
            if (bitsPerSample == 32)
            {
                for (var i = 0; i < result.Length; i++)
                    result[i] = BitConverter.ToSingle(data, i * 4);
            }
            else if (bitsPerSample == 64)
            {
                for (var i = 0; i < result.Length; i++)
                    result[i] = (float)BitConverter.ToDouble(data, i * 8);
            }
            else
            {
                return null;
            }
        }

        return result;
    }

    // 악성/손상 WAV 헤더(예: sampleRate = 1)로 인한 초대형 리샘플링 할당(OOM)을 막는다.
    private const int MinSupportedSampleRate = 1000;
    private const int MaxResampledFrames = TargetSampleRate * 60 * 30; // 최대 30분

    private static short[] ResampleToStereo44100(float[] source, int sourceChannels, int sourceSampleRate)
    {
        if (sourceChannels <= 0 || sourceSampleRate < MinSupportedSampleRate)
            return Array.Empty<short>();

        var sourceFrames = source.Length / sourceChannels;
        if (sourceFrames == 0) return Array.Empty<short>();

        int targetFrames;
        if (sourceSampleRate == TargetSampleRate)
        {
            targetFrames = sourceFrames;
        }
        else
        {
            var computed = Math.Round((double)sourceFrames * TargetSampleRate / sourceSampleRate);
            if (!double.IsFinite(computed) || computed <= 0 || computed > MaxResampledFrames)
                return Array.Empty<short>();
            targetFrames = (int)computed;
        }

        if (targetFrames > MaxResampledFrames)
            return Array.Empty<short>();

        var output = new short[targetFrames * TargetChannels];

        for (var i = 0; i < targetFrames; i++)
        {
            float l;
            float r;

            if (sourceSampleRate == TargetSampleRate)
            {
                if (sourceChannels == 1)
                {
                    l = r = source[i];
                }
                else
                {
                    l = source[i * sourceChannels];
                    r = source[i * sourceChannels + 1];
                }
            }
            else
            {
                var srcPos = (double)i * sourceSampleRate / TargetSampleRate;
                var idx0 = (int)Math.Floor(srcPos);
                var idx1 = Math.Min(idx0 + 1, sourceFrames - 1);
                var frac = (float)(srcPos - idx0);

                if (sourceChannels == 1)
                {
                    var s0 = source[idx0];
                    var s1 = source[idx1];
                    l = r = s0 + (s1 - s0) * frac;
                }
                else
                {
                    var l0 = source[idx0 * sourceChannels];
                    var l1 = source[idx1 * sourceChannels];
                    var r0 = source[idx0 * sourceChannels + 1];
                    var r1 = source[idx1 * sourceChannels + 1];

                    l = l0 + (l1 - l0) * frac;
                    r = r0 + (r1 - r0) * frac;
                }
            }

            var safeL = float.IsFinite(l) ? Math.Clamp(l, -1f, 1f) : 0f;
            var safeR = float.IsFinite(r) ? Math.Clamp(r, -1f, 1f) : 0f;
            output[i * 2] = (short)(safeL * short.MaxValue);
            output[i * 2 + 1] = (short)(safeR * short.MaxValue);
        }

        return output;
    }
}
