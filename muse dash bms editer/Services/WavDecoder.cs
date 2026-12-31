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
            // DAW 가 같은 파일을 열어 둔 채여도 읽고, 읽는 동안 다시 쓰거나 지울 수 있게 잠그지 않는다.
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new BinaryReader(stream);

            return ReadRiffHeader(reader) && ReadChunks(reader, maxDataChunkBytes) is var (format, data)
                ? ToStereo44100(format, data, out isValidSilent)
                : null;
        }
        catch
        {
            return null;
        }
    }

    private readonly record struct WavFormat(short Tag, short Channels, int SampleRate, short BitsPerSample);

    private static bool ReadRiffHeader(BinaryReader reader)
    {
        if (reader.BaseStream.Length < 12)
            return false;

        if (!reader.ReadBytes(4).AsSpan().SequenceEqual("RIFF"u8))
            return false;

        reader.ReadInt32(); // fileSize
        return reader.ReadBytes(4).AsSpan().SequenceEqual("WAVE"u8);
    }

    // fmt 청크 하나를 읽고 청크 끝까지 넘긴다. 크기가 모자라면 null.
    private static WavFormat? ReadFormatChunk(BinaryReader reader, int chunkSize)
    {
        if (chunkSize < 16)
            return null;

        var tag = reader.ReadInt16();
        var channels = reader.ReadInt16();
        var sampleRate = reader.ReadInt32();
        reader.ReadInt32(); // byteRate
        reader.ReadInt16(); // blockAlign
        var bitsPerSample = reader.ReadInt16();

        var readBytes = 16;

        // WAVE_FORMAT_EXTENSIBLE (0xFFFE) 처리
        if (tag == unchecked((short)0xFFFE) && chunkSize >= 18)
        {
            var extraSize = reader.ReadInt16();
            readBytes += 2;
            if (extraSize >= 22 && chunkSize >= 40)
            {
                reader.ReadInt16(); // validBitsPerSample
                reader.ReadInt32(); // channelMask
                tag = reader.ReadInt16(); // 첫 2바이트가 GUID 포맷 (1 = PCM, 3 = Float)
                reader.BaseStream.Seek(14, SeekOrigin.Current); // 나머지 14바이트 GUID
                readBytes += 22;
            }
        }

        if (chunkSize > readBytes)
            reader.BaseStream.Seek(chunkSize - readBytes, SeekOrigin.Current);

        return new WavFormat(tag, channels, sampleRate, bitsPerSample);
    }

    // 청크를 차례로 훑어 형식(fmt)과 소리(data)를 찾는다. 둘 중 하나라도 없거나 상한을 넘으면 null.
    private static (WavFormat Format, byte[] Data)? ReadChunks(BinaryReader reader, long maxDataChunkBytes)
    {
        var stream = reader.BaseStream;
        WavFormat format = default;
        byte[]? data = null;

        while (stream.Position + 8 <= stream.Length)
        {
            var chunkId = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));
            var chunkSize = reader.ReadInt32();

            // 녹음을 끝맺지 못한(스트리밍) WAV 는 data 크기 칸이 0xFFFFFFFF(-1) 로 남는다. 0 은 정상 무음 더미일 수 있어 그대로 둔다.
            // 예전에는 이런 파일을 통째로 버렸다. data 는 보통 마지막 청크라 파일 끝까지를 소리로 본다.
            var isOpenEndedData = chunkId == "data" && chunkSize < 0;
            if (chunkSize < 0 && !isOpenEndedData)
                break;

            var safeChunkSize = (int)Math.Min(isOpenEndedData ? int.MaxValue : chunkSize, stream.Length - stream.Position);

            if (chunkId == "fmt ")
            {
                if (ReadFormatChunk(reader, safeChunkSize) is not { } parsed)
                    return null;

                format = parsed;
                if (data is not null)
                    break;
            }
            else if (chunkId == "data")
            {
                if (safeChunkSize > maxDataChunkBytes)
                    return null;

                data = reader.ReadBytes(safeChunkSize);
                if (isOpenEndedData || (format.Channels > 0 && format.SampleRate > 0))
                    break;
            }
            else
            {
                stream.Seek(safeChunkSize, SeekOrigin.Current);
            }

            // RIFF 청크 2바이트 워드 패딩 처리
            if ((chunkSize & 1) != 0 && stream.Position < stream.Length)
                stream.Position++;
        }

        return data is null || format.Channels <= 0 || format.SampleRate <= 0 || format.BitsPerSample <= 0
            ? null
            : (format, data);
    }

    // 소리를 44.1kHz 16비트 스테레오로 맞춘다. 표본이 하나도 없는 정상 파일이면 isValidSilent 로 알린다.
    private static PcmAudioData? ToStereo44100(WavFormat format, byte[] data, out bool isValidSilent)
    {
        isValidSilent = false;

        // PCM(1) 또는 IEEE Float(3) 지원
        if (format.Tag != 1 && format.Tag != 3)
            return null;

        // 비정상 저샘플링 헤더(예: 1Hz OOM 방지)는 float 변환 전에 조기 차단한다.
        if (format.SampleRate < MinSupportedSampleRate)
            return new PcmAudioData(Array.Empty<short>(), TargetSampleRate, TargetChannels);

        var bytesPerFrame = (format.BitsPerSample / 8) * format.Channels;
        if (bytesPerFrame <= 0)
            return null;

        if (data.Length / bytesPerFrame == 0)
        {
            isValidSilent = true;
            return null;
        }

        // 가장 흔한 44.1kHz 16-bit PCM(모노/스테레오)은 float 변환·리샘플링 없이 바로 short[] 로 옮긴다.
        if (format is { Tag: 1, BitsPerSample: 16, SampleRate: TargetSampleRate, Channels: 1 or 2 })
        {
            var fastShorts = ExtractPcm16Stereo44100(data, format.Channels);
            return fastShorts is null || fastShorts.Length == 0
                ? null
                : new PcmAudioData(fastShorts, TargetSampleRate, TargetChannels);
        }

        var sourceFrames = ExtractFrames(data, format.Tag, format.Channels, format.BitsPerSample);
        if (sourceFrames is null || sourceFrames.Length == 0)
            return null;

        var resampled = ResampleToStereo44100(sourceFrames, format.Channels, format.SampleRate);
        return new PcmAudioData(resampled, TargetSampleRate, TargetChannels);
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
