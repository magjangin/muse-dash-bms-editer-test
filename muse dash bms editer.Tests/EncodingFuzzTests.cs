using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using bms_editer.Services;
using Xunit;

namespace bms_editer.Tests;

// 일본어(CP932)·한국어(CP949)로 쓴 무작위 차트를 열어 인코딩을 맞게 가리는지, 저장하고 다시 열어도
// 제목·키음 파일명이 그대로인지 본다. 두 인코딩은 서로의 바이트를 대부분 오류 없이 삼켜서
// 판별이 휴리스틱(파일명이 실제로 있는가, 반각 가타카나가 잔뜩 나오는가)에 기대기 때문이다.
public sealed class EncodingFuzzTests : IDisposable
{
    private static int Rounds => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_ROUNDS"), out var n) ? n : 200;

    private static int FirstSeed => int.TryParse(Environment.GetEnvironmentVariable("BMS_FUZZ_START"), out var s) && s > 0 ? s : 1;

    private const string Hiragana = "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをんがぎぐげござじずぜぞだでどばびぶべぼぱぴぷぺぽゃゅょっー";
    private const string Katakana = "アイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワヲンガギグゲゴザジズゼゾダデドバビブベボパピプペポャュョッ";
    private const string Kanji = "曲星空音夜光雨風花月海山川森火水木金土日本東京恋夢心愛色白黒赤青緑歌声響鳴舞踊";
    private const string Hangul = "가나다라마바사아자차카타파하노래별하늘빛소리밤바람꿈사랑마음시간우리너나도로모보소오조초코토포호강물불꽃눈길";

    private readonly string _dir = Directory.CreateTempSubdirectory("bms-enc-fuzz-").FullName;

    static EncodingFuzzTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { }
    }

    [Fact]
    public void 무작위_일본어_한국어_차트의_인코딩을_가리고_저장해도_글자가_같다()
    {
        var compared = 0;
        for (var seed = FirstSeed; seed < FirstSeed + Rounds; seed++)
        {
            var random = new Random(seed);
            var japanese = random.Next(2) == 0;
            var encoding = Encoding.GetEncoding(japanese ? 932 : 949);
            var folder = Path.Combine(_dir, seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
            Directory.CreateDirectory(folder);

            string Word(int min, int max)
            {
                var pool = japanese
                    ? random.Next(3) switch { 0 => Hiragana, 1 => Katakana, _ => Kanji }
                    : Hangul;
                return new string(Enumerable.Range(0, random.Next(min, max + 1)).Select(_ => pool[random.Next(pool.Length)]).ToArray());
            }

            var title = Word(1, 12);
            var lines = new List<string> { "#TITLE " + title, "#BPM 150" };
            if (random.Next(2) == 0)
                lines.Add("#ARTIST " + Word(1, 8));

            // 키음 파일이 실제로 있는 차트도, 하나도 없는 차트(휴리스틱만으로 가려야 하는 경우)도 만든다.
            var withFiles = random.Next(2) == 0;
            var names = new List<string>();
            for (var i = 1; i <= random.Next(0, 6); i++)
            {
                var name = Word(1, 6) + (random.Next(3) == 0 ? " " + i : "") + ".wav";
                names.Add(name);
                lines.Add($"#WAV{i:00} {name}");
                if (withFiles)
                    File.WriteAllBytes(Path.Combine(folder, name), []);
            }

            lines.Add("#00111:" + string.Concat(Enumerable.Range(1, Math.Max(1, names.Count)).Select(i => i.ToString("00", System.Globalization.CultureInfo.InvariantCulture))));

            var path = Path.Combine(folder, "chart.bms");
            var bytes = encoding.GetBytes(string.Join("\r\n", lines) + "\r\n");
            File.WriteAllBytes(path, bytes);

            // 글자가 적으면 CP932/CP949 바이트가 우연히 올바른 UTF-8 이 된다("카" = C4 AB = "ī").
            // 키음 파일이라는 증거가 없으면 진짜 UTF-8("Café")과 구분할 길이 없으니 견주지 않는다.
            if (!withFiles && IsValidUtf8(bytes))
                continue;

            compared++;

            var context = $"씨앗 {seed} ({(japanese ? "CP932" : "CP949")}, 파일 {(withFiles ? "있음" : "없음")}) 제목 {title}";
            var first = BmsParser.Parse(path);
            Assert.True(encoding.CodePage == first.Encoding.CodePage, $"{context}: {first.Encoding.WebName} 로 읽음, 제목 {first.Chart.Header.Title}");
            Assert.Equal(title, first.Chart.Header.Title);
            Assert.Equal(names, first.WavItems.Select(w => w.SourceText).ToList());

            // 읽은 인코딩으로 다시 저장해서 다시 열어도 같아야 한다.
            var h = first.Chart.Header;
            var text = BmsWriter.Write(first.Chart, h.Title, h.Artist, h.Genre, first.Bpm, h.Player - 1, h.Rank, h.Level, first.WavItems, path);
            File.WriteAllBytes(path, first.Encoding.GetBytes(text));
            var second = BmsParser.Parse(path);

            Assert.True(encoding.CodePage == second.Encoding.CodePage, $"{context}: 저장 뒤 {second.Encoding.WebName} 로 읽음");
            Assert.Equal(title, second.Chart.Header.Title);
            Assert.Equal(h.Artist, second.Chart.Header.Artist);
            Assert.Equal(names, second.WavItems.Select(w => w.SourceText).ToList());
        }

        Assert.True(compared > Rounds * 3 / 4, $"{Rounds}개 중 {compared}개만 견줬습니다.");
    }

    private static bool IsValidUtf8(byte[] bytes)
    {
        try
        {
            new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
