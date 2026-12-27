using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 다운로드한 차트는 잘린 파일, 다른 형식, 깨진 바이트가 섞인 파일일 수 있다.
// BMS 처럼 생긴 줄과 무작위 바이트(NUL·잘린 UTF-8·제어 문자·아주 큰 숫자)를 섞은 파일을 열고 저장해도,
// 파서와 저장기는 정해진 거절(#BASE 62 의 NotSupportedException) 말고는 예외를 내지 않아야 한다.
// 열기에서 예외가 새면 앱은 "열 수 없음"이 아니라 오류 창으로 끝난다.
public sealed class ParserGarbageFuzzTests : IDisposable
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 300;

    private static int FirstSeed => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_START"), out var s) && s > 0 ? s : 1;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "bms-garbage-" + Guid.NewGuid().ToString("N"));

    public ParserGarbageFuzzTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    private static readonly string[] Shapes =
    [
        "#BPM {n}", "#BPM{h} {n}", "#WAV{h} {w}.wav", "#WAV{h} ", "#{m}{c}:{d}", "#{m}02:{n}", "#{m}03:{d}", "#{m}08:{d}",
        "#{m}09:{d}", "#STOP{h} {n}", "#LNOBJ {h}", "#RANDOM {n}", "#IF {n}", "#ENDIF", "#SWITCH {n}", "#CASE {n}", "#SKIP",
        "#DEF", "#ENDSW", "#BASE {n}", "#TITLE {w}", "#BMSEDITER_OFFSET {n}", "#LNTYPE {n}", "#{m}{c}:", "#:", "#", "",
    ];

    private static readonly string[] Numbers =
    [
        "0", "-1", "1e308", "-1e308", "NaN", "Infinity", "99999999999999999999", "0.0000001", "1,5", "120.", ".5", "+3", "",
        "2147483648", "-2147483649", "１２０",
    ];

    [Fact]
    public void 깨진_바이트가_섞인_파일도_열고_저장할_때_예외가_새지_않는다()
    {
        var opened = 0;
        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var random = new Random(seed);
            var path = Path.Combine(_dir, $"g{seed}.bms");
            File.WriteAllBytes(path, Content(random));

            BmsParseResult result;
            try
            {
                result = BmsParser.Parse(path);
            }
            catch (NotSupportedException)
            {
                continue;
            }
            catch (Exception ex)
            {
                Assert.Fail($"씨앗 {seed}: 열기가 {ex.GetType().Name} 를 던졌다 {ex.Message}\n{ex.StackTrace}");
                return;
            }

            opened++;
            try
            {
                var h = result.Chart.Header;
                var text = BmsWriter.Write(result.Chart, h.Title, h.Artist, h.Genre, result.Chart.Header.Bpm, h.Player, h.Rank, h.Level, result.WavItems, path);
                File.WriteAllText(path, text, new UTF8Encoding(false));
                BmsParser.Parse(path);
            }
            catch (Exception ex)
            {
                Assert.Fail($"씨앗 {seed}: 저장하고 다시 열 때 {ex.GetType().Name} 를 던졌다 {ex.Message}\n{ex.StackTrace}");
            }
        }

        Assert.True(opened > Rounds / 2, $"{Rounds}개 중 {opened}개만 열렸다");
    }

    private static byte[] Content(Random random)
    {
        var bytes = new List<byte>();
        if (random.Next(4) == 0)
            bytes.AddRange([0xEF, 0xBB, 0xBF]);

        for (var i = random.Next(1, 80); i > 0; i--)
        {
            if (random.Next(5) == 0)
            {
                var junk = new byte[random.Next(0, 40)];
                random.NextBytes(junk);
                bytes.AddRange(junk);
            }
            else
            {
                bytes.AddRange(Encoding.UTF8.GetBytes(Fill(Shapes[random.Next(Shapes.Length)], random)));
            }

            bytes.AddRange(random.Next(6) switch
            {
                0 => "\n"u8.ToArray(),
                1 => "\r"u8.ToArray(),
                2 => "\0"u8.ToArray(),
                _ => "\r\n"u8.ToArray(),
            });
        }

        return bytes.ToArray();
    }

    private static string Fill(string shape, Random random)
    {
        const string hex = "0123456789ABCDEFZzaz";
        string Pick(int len) => new(Enumerable.Range(0, len).Select(_ => hex[random.Next(hex.Length)]).ToArray());

        return shape
            .Replace("{n}", Numbers[random.Next(Numbers.Length)])
            .Replace("{h}", Pick(random.Next(0, 4)))
            .Replace("{w}", random.Next(3) == 0 ? "..\\..\\x" : random.Next(2) == 0 ? new string('a', random.Next(0, 300)) : "a")
            .Replace("{m}", random.Next(4) == 0 ? new string('9', random.Next(3, 12)) : random.Next(0, 1000).ToString("000"))
            .Replace("{c}", random.Next(3) == 0 ? Pick(2) : new[] { "11", "12", "13", "16", "51", "01", "04" }[random.Next(7)])
            .Replace("{d}", random.Next(5) == 0 ? Pick(random.Next(0, 9)) : Pick(random.Next(1, 40) * 2));
    }
}
