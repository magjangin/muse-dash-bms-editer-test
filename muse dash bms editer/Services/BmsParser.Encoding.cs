using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace bms_editer.Services;

public static partial class BmsParser
{
    // ── 인코딩 감지 ────────────────────────────────────────────────────────────
    //
    // 예전에는 "UTF-8 로 읽어보고 앞 100줄에 U+FFFD 가 있으면 CP949 로 다시 읽기" 였다.
    // 구멍이 셋이었다.
    //   * Shift_JIS(CP932) 갈래가 없어서 야생 차트 대부분이 엉뚱한 한글로 읽혔다.
    //     제목뿐 아니라 #WAV 파일명까지 깨져서 키음이 하나도 안 붙었다.
    //   * CP949 는 Shift_JIS 바이트를 오류 없이 삼켜서 U+FFFD 검사에 걸리지도 않았다.
    //   * 앞 100줄만 봐서, 비ASCII 글자가 그 뒤에 처음 나오면 재시도가 아예 안 돌았다.
    //     (#WAV 가 수백 줄이고 헤더는 영문인 차트가 여기에 딱 걸린다)
    //
    // 이제 바이트로 한 번만 읽고 BOM -> UTF-8(엄격) -> CP932/CP949 순으로 가른다.
    // 줄 수 제한이 사라졌고, 고른 인코딩을 그대로 들고 나가 저장에 쓴다.

    private static readonly Encoding DefaultEncoding = new UTF8Encoding(false);

    // 한 바이트라도 어긋나면 예외를 던지는 UTF-8. 조용히 U+FFFD 로 때우면 감지가 안 된다.
    private static readonly Encoding StrictUtf8 =
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // 인코딩을 가릴 때만 쓰는, #WAV/#BMP 줄의 파일명 추출용.
    [GeneratedRegex(@"^#(?:WAV|BMP)[0-9a-zA-Z]{2,3}\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MediaLineRegex();

    // 노트만 훑어보려는 쪽(건반 BMS 다운믹서)이 쓰는 입구.
    //
    // 같은 인코딩 판별을 두 벌 적지 않으려고 연다. 야생 BMS 는 Shift_JIS 가 흔한데,
    // 그 판별이 여기 한 곳에만 있어야 한쪽만 고치는 일이 안 생긴다.
    public static string[] ReadLinesForAnalysis(string filePath)
    {
        if (!File.Exists(filePath))
            return Array.Empty<string>();

        var directory = Path.GetDirectoryName(filePath) ?? "";
        var (lines, _, _) = ReadAllLines(filePath, new MediaLookup(directory));
        return lines;
    }

    private const long MaxChartFileBytes = 50L * 1024 * 1024;

    private static (string[] Lines, Encoding Encoding, string NewLine) ReadAllLines(
        string filePath, MediaLookup media)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        var fileInfo = new FileInfo(filePath);
        if (fileInfo.Length > MaxChartFileBytes)
            throw new InvalidDataException($"BMS 파일 크기가 허용 한도({MaxChartFileBytes / (1024 * 1024)}MB)를 초과합니다.");

        var bytes = File.ReadAllBytes(filePath);

        if (TryReadByBom(bytes, out var bomText, out var bomEncoding))
            return (SplitLines(bomText), bomEncoding, DetectNewLine(bomText));

        var newLine = DetectNewLine(bytes);

        // UTF-8 로 한 글자도 어긋나지 않고 읽히면 UTF-8 이다.
        // CP932/CP949 로 쓴 한글·일본어가 우연히 올바른 UTF-8 이 되는 일은 사실상 없다.
        if (TryDecodeStrict(bytes, StrictUtf8, out var utf8Text))
            return (SplitLines(utf8Text), DefaultEncoding, newLine);

        // UTF-8 인데 몇 바이트만 깨졌다. 옛 인코딩으로 넘기면 파일 전체가 깨진 채 열리고 저장된다.
        if (LooksLikeDamagedUtf8(bytes))
            return (SplitLines(DefaultEncoding.GetString(bytes)), DefaultEncoding, newLine);

        var (legacyLines, legacyEncoding) = DecodeLegacy(bytes, media);
        return (legacyLines, legacyEncoding, newLine);
    }

    private static string DetectNewLine(string text)
    {
        var lf = text.IndexOf('\n');
        if (lf < 0)
            return "\r\n";

        return lf > 0 && text[lf - 1] == '\r' ? "\r\n" : "\n";
    }

    private static string DetectNewLine(byte[] bytes)
    {
        var lf = Array.IndexOf(bytes, (byte)'\n');
        if (lf < 0)
            return "\r\n";

        return lf > 0 && bytes[lf - 1] == (byte)'\r' ? "\r\n" : "\n";
    }

    /// <summary>
    /// UTF-8 파일의 몇 바이트만 깨진 것인지. 비ASCII 바이트의 4분의 3 넘게가 올바른 3바이트 이상 묶음(한글·가나·한자)이면 그렇게 본다.
    /// 이런 파일을 옛 인코딩으로 읽으면 멀쩡한 글자까지 모두 깨지고, 그대로 저장하면 원본이 망가진다.
    /// </summary>
    internal static bool LooksLikeDamagedUtf8(byte[] bytes)
    {
        int total = 0, valid = 0, rareKorean = 0, korean = 0;
        for (var i = 0; i < bytes.Length; i++)
        {
            var b = bytes[i];
            if (b < 0x80)
                continue;

            var length = b switch { >= 0xC2 and <= 0xDF => 2, >= 0xE0 and <= 0xEF => 3, >= 0xF0 and <= 0xF4 => 4, _ => 1 };
            var matched = 1;
            while (matched < length && i + matched < bytes.Length && (bytes[i + matched] & 0xC0) == 0x80)
                matched++;

            total += matched;
            if (length > 2 && matched == length)
                valid += length;
            i += matched - 1;
        }

        // CP949 로 읽어 모두 흔한 한글(완성형)이면 한국어 파일이다. UTF-8 로도 우연히 맞는 짧은 글을 거른다.
        for (var i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] < 0x80)
                continue;
            korean++;
            if (bytes[i] < 0xA1 || (i + 1 < bytes.Length && bytes[i + 1] < 0xA1))
                rareKorean++;
            i++;
        }

        return korean > 0 && rareKorean > 0 && valid * 4 > total * 3;
    }

    private static bool TryReadByBom(byte[] bytes, out string text, out Encoding encoding)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            text = DefaultEncoding.GetString(bytes, 3, bytes.Length - 3);
            encoding = new UTF8Encoding(true);
            return true;
        }

        if (bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00)
        {
            text = Encoding.UTF32.GetString(bytes, 4, bytes.Length - 4);
            encoding = Encoding.UTF32;
            return true;
        }

        if (bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF)
        {
            var utf32Be = new UTF32Encoding(bigEndian: true, byteOrderMark: true);
            text = utf32Be.GetString(bytes, 4, bytes.Length - 4);
            encoding = utf32Be;
            return true;
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            text = Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            encoding = Encoding.Unicode;
            return true;
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            text = Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            encoding = Encoding.BigEndianUnicode;
            return true;
        }

        text = string.Empty;
        encoding = DefaultEncoding;
        return false;
    }

    private static bool TryDecodeStrict(byte[] bytes, Encoding encoding, out string text)
    {
        try
        {
            text = encoding.GetString(bytes);
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            return false;
        }
    }

    // CP932(일본어)와 CP949(한국어)는 서로의 바이트열을 대부분 오류 없이 삼킨다.
    // 그래서 "디코딩에 실패했는가"로는 못 가른다. 대신 증거 두 가지를 쓴다.
    //
    //   1순위: #WAV/#BMP 파일명이 실제로 폴더에 있는가.
    //          인코딩이 틀리면 파일명이 깨져서 하나도 안 맞는다. 이게 가장 확실한 증거다.
    //   2순위: 읽어낸 글자가 말이 되는가. 한국어 바이트를 CP932 로 읽으면 반각 가타카나가
    //          잔뜩 나오는데, 실제 일본어 제목·파일명에는 거의 안 쓰인다.
    //
    // 둘 다 못 가르면 CP932 로 둔다. 야생의 BMS 차트는 Shift_JIS 가 가장 많다.
    private static (string[] Lines, Encoding Encoding) DecodeLegacy(
        byte[] bytes, MediaLookup media)
    {
        var candidates = new List<(Encoding Encoding, string[] Lines, int DirectResolved, int Score)>(2);

        foreach (var codePage in new[] { 932, 949 })
        {
            Encoding candidate;
            try
            {
                candidate = Encoding.GetEncoding(codePage);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
            {
                continue;
            }

            var text = candidate.GetString(bytes);
            var lines = SplitLines(text);
            var directResolved = CountResolvableMedia(lines, media, searchSubfolders: false);
            var score = ScoreLegacyText(text);
            candidates.Add((candidate, lines, directResolved, score));
        }

        if (candidates.Count == 0)
        {
            // CodePages 공급자가 없는 환경. 손실을 감수하고라도 읽기는 해야 한다.
            return (SplitLines(Encoding.UTF8.GetString(bytes)), DefaultEncoding);
        }

        // 두 인코딩 모두 직접 경로로 찾은 파일이 없을 때만(실제로 파일들이 하위 폴더에 흩어진 경우) 인덱스를 연다.
        var allDirectMiss = true;
        foreach (var c in candidates)
        {
            if (c.DirectResolved > 0)
            {
                allDirectMiss = false;
                break;
            }
        }

        var best = candidates[0];
        var bestResolved = allDirectMiss
            ? CountResolvableMedia(best.Lines, media, searchSubfolders: true)
            : best.DirectResolved;

        for (var i = 1; i < candidates.Count; i++)
        {
            var cur = candidates[i];
            var resolved = allDirectMiss
                ? CountResolvableMedia(cur.Lines, media, searchSubfolders: true)
                : cur.DirectResolved;

            if (resolved > bestResolved || (resolved == bestResolved && cur.Score > best.Score))
            {
                best = cur;
                bestResolved = resolved;
            }
        }

        return (best.Lines, best.Encoding);
    }

    private static int CountResolvableMedia(string[] lines, MediaLookup media, bool searchSubfolders)
    {
        var found = 0;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] != '#')
                continue;

            var match = MediaLineRegex().Match(trimmed);
            if (!match.Success)
                continue;

            var mediaPath = match.Groups[1].Value.Trim();
            if (mediaPath.Length == 0)
                continue;

            try
            {
                if (media.Directory.Length > 0 && media.Exists(Path.GetFullPath(Path.Combine(media.Directory, mediaPath))))
                {
                    found++;
                    continue;
                }

                if (searchSubfolders && media.Index.Value.ContainsKey(Path.GetFileName(mediaPath)))
                    found++;
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // 깨진 파일명에 경로로 못 쓰는 글자가 섞인 경우. 못 찾은 것으로 친다.
            }
        }

        return found;
    }

    private static int ScoreLegacyText(string text)
    {
        var score = 0;

        foreach (var c in text)
        {
            // 디코딩 실패 자리.
            if (c == '\uFFFD')
                score -= 6;
            // 반각 가타카나. 한국어 바이트를 CP932 로 읽으면 여기가 잔뜩 나온다.
            else if (c is >= '｡' and <= 'ﾟ')
                score -= 3;
            // 텍스트 한가운데의 제어 문자는 어느 쪽이든 잘못 읽은 신호다.
            else if (char.IsControl(c) && c is not ('\r' or '\n' or '\t'))
                score -= 4;
        }

        return score;
    }

    private static string[] SplitLines(string text) =>
        text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
}
