using System;
using System.IO;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// v0.2.19: 녹음을 끝맺지 못한 WAV(data 크기 0xFFFFFFFF)와 지나치게 큰 data 청크.
public sealed class AuditV0219Tests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-audit-0219-" + Guid.NewGuid().ToString("N"));

    public AuditV0219Tests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    // 44.1kHz 16bit 모노. dataSizeField 로 data 크기 칸에 적힐 값을 고른다.
    private string WriteWav(string name, short[] samples, int dataSizeField)
    {
        var path = Path.Combine(_dir, name);
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8.ToArray());
        writer.Write(36 + samples.Length * 2);
        writer.Write("WAVE"u8.ToArray());
        writer.Write("fmt "u8.ToArray());
        writer.Write(16);
        writer.Write((short)1);      // PCM
        writer.Write((short)1);      // 모노
        writer.Write(44100);
        writer.Write(44100 * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8.ToArray());
        writer.Write(dataSizeField);
        foreach (var s in samples)
            writer.Write(s);
        return path;
    }

    [Fact]
    public void data_크기가_0xFFFFFFFF_인_스트리밍_WAV_는_파일_끝까지_읽는다()
    {
        var samples = new short[] { 1000, -1000, 2000, -2000, 3000 };
        var path = WriteWav("open.wav", samples, dataSizeField: -1);

        var pcm = WavDecoder.Decode(path);

        Assert.NotNull(pcm);
        Assert.Equal(samples.Length, pcm!.FrameCount);
        Assert.Equal(1000, pcm.Samples[0]);
        Assert.Equal(1000, pcm.Samples[1]); // 모노 → 스테레오 복제
        Assert.Equal(3000, pcm.Samples[^1]);
    }

    [Fact]
    public void data_크기가_0_인_더미_WAV_는_여전히_정상_무음이다()
    {
        var path = WriteWav("silent.wav", Array.Empty<short>(), dataSizeField: 0);

        var pcm = WavDecoder.Decode(path, out var isValidSilent);

        Assert.Null(pcm);
        Assert.True(isValidSilent);
    }

    [Fact]
    public void 상한을_넘는_data_청크는_메모리에_올리지_않는다()
    {
        var samples = new short[64];
        var path = WriteWav("big.wav", samples, dataSizeField: samples.Length * 2);

        Assert.NotNull(WavDecoder.Decode(path, out _, maxDataChunkBytes: 1024));
        Assert.Null(WavDecoder.Decode(path, out _, maxDataChunkBytes: 16));
    }
}
