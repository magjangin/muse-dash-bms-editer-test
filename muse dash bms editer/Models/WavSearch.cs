using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using bms_editer.Services;

namespace bms_editer.Models;

// 키음 팔레트의 검색과 표시용 이름.
//
// 키음 파일명은 "000201_하트 지상 스피드1_dt1.48.wav" 처럼 앞의 코드와 뒤의
// 박자 보정(_dt)이 붙어 있어 눈으로 읽기에 길다. 그래서 표시할 때는 가운데
// 이름만 보이고, 검색은 파일명 전체를 대상으로 한다.
public static partial class WavSearch
{
    private static readonly char[] Initials =
    [
        'ㄱ', 'ㄲ', 'ㄴ', 'ㄷ', 'ㄸ', 'ㄹ', 'ㅁ', 'ㅂ', 'ㅃ', 'ㅅ',
        'ㅆ', 'ㅇ', 'ㅈ', 'ㅉ', 'ㅊ', 'ㅋ', 'ㅌ', 'ㅍ', 'ㅎ',
    ];

    [GeneratedRegex(@"^[0-9]+_", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingCode();

    [GeneratedRegex(@"(_boss)?_dt[0-9.]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TrailingDelta();

    [GeneratedRegex(@"^([0-9]{2})[0-9]{4}_", RegexOptions.CultureInvariant)]
    private static partial Regex SceneCode();

    [GeneratedRegex(@"^[0-9]+번 씬\s*", RegexOptions.CultureInvariant)]
    private static partial Regex SceneWords();

    [GeneratedRegex(@"스피드([0-9])", RegexOptions.CultureInvariant)]
    private static partial Regex SpeedWord();

    // 확장자, 앞의 코드, 뒤의 _dt 를 떼고 남은 이름. 규칙에 안 맞는 파일명은
    // 확장자만 떼서 그대로 돌려준다(떼고 나면 빈 문자열이 되는 경우도 마찬가지).
    public static string CleanName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        var cleaned = TrailingDelta().Replace(LeadingCode().Replace(name, string.Empty), string.Empty).Trim();
        return cleaned.Length == 0 ? name : cleaned;
    }

    // 팔레트 타일에 쓰는 이름. 씬마다 같은 이름("홀드 지상 끝 노트")이 반복되므로
    // 이름에 씬이 안 적혀 있으면 코드의 씬을 앞에 붙여 구분한다.
    public static string DisplayName(string fileName) =>
        DisplayName(fileName, CleanName(fileName), null);

    internal static string DisplayName(string fileName, WavTraits traits) =>
        DisplayName(fileName, CleanName(fileName), traits);

    private static string DisplayName(string fileName, string cleanName, WavTraits? knownTraits)
    {
        var traits = knownTraits ?? Traits(fileName, cleanName);
        return traits.Scene is > 0 && !SceneWords().IsMatch(cleanName)
            ? $"{SceneLabel(traits.Scene.Value)} · {cleanName}"
            : cleanName;
    }

    public static string SceneLabel(int scene) => scene == 0 ? "공통" : $"{scene}번 씬";

    // 파일명에서 읽은 분류. 앞에 6자리 코드가 없는 파일명은 규칙을 알 수 없어
    // 전부 null 이고, 분류 필터를 걸면 빠진다.
    // 종류는 이름의 첫 단어(뒤의 숫자는 뗀다)다. 코드 가운데 번호는 차트에 따라
    // 달라질 수 있어 쓰지 않는다.
    // 속도는 게임이 실제로 읽는 UID 끝 두 자리(NoteSpeed)에서 먼저 읽는다. 실제 키음
    // 파일명("011001_일반 노트1 지상 노멀_dt1.48.wav")에는 "스피드N" 글자가 없는 경우가
    // 대부분이라, 글자만 보면 팔레트의 스피드 드롭다운이 통째로 숨겨졌다. UID 에 속도
    // 자리가 없을 때(씬 전환·보스 연출)만 파일명의 "스피드N" 을 본다.
    public static WavTraits Traits(string fileName) =>
        Traits(fileName, CleanName(fileName));

    private static WavTraits Traits(string fileName, string cleanName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        var code = SceneCode().Match(name);
        if (!code.Success ||
            !int.TryParse(code.Groups[1].ValueSpan, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var scene))
            return default;

        var words = SceneWords().Replace(cleanName, string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var kind = words.Length > 0 ? words[0].TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9') : string.Empty;
        var speedWord = SpeedWord().Match(name);
        int? parsedSpeedWord = speedWord.Success &&
            int.TryParse(speedWord.Groups[1].ValueSpan, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var sw)
            ? sw
            : null;
        var speed = (SceneUid.Of(name) is { } uid ? NoteSpeed.Of(uid) : null) ?? parsedSpeedWord;

        return new WavTraits(
            scene,
            kind.Length == 0 ? null : kind,
            words.Contains("지상") ? "지상" : words.Contains("공중") ? "공중" : null,
            speed);
    }

    public static string[] SplitTokens(string? query) =>
        string.IsNullOrWhiteSpace(query)
            ? Array.Empty<string>()
            : query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    // 띄어쓰기로 나눈 낱말이 전부 들어 있어야 맞는다(AND).
    // 낱말은 번호, 파일명, 표시 이름(예: "1번 씬"), 초성으로 맞춰 본다. 예) "ㅎㅌ 지상" → "하트 지상".
    // 규칙은 아래 문자열판 한 곳에만 둔다. item.ShortName 은 부를 때마다 DisplayName 을 새로 계산하므로
    // 낱말마다 부르지 않는다.
    public static bool Matches(BmsWavItem item, string query) =>
        MatchesCore(item.Key, item.FileName, item.ShortName, SplitTokens(query));

    public static bool Matches(BmsWavItem item, ReadOnlySpan<string> tokens) =>
        tokens.Length == 0 || MatchesCore(item.Key, item.FileName, item.ShortName, tokens);

    public static bool Matches(string key, string fileName, string query) =>
        MatchesCore(key, fileName, null, SplitTokens(query));

    public static bool Matches(string key, string fileName, string? displayName, string query) =>
        MatchesCore(key, fileName, displayName, SplitTokens(query));

    public static bool Matches(string key, string fileName, string? displayName, ReadOnlySpan<string> tokens) =>
        tokens.Length == 0 || MatchesCore(key, fileName, displayName, tokens);

    private static bool MatchesCore(string key, string fileName, string? cachedDisplayName, ReadOnlySpan<string> tokens)
    {
        if (tokens.Length == 0)
            return true;

        // 표시 이름은 번호·파일명으로 안 맞을 때만, 그것도 한 번만 계산한다.
        var displayName = cachedDisplayName;
        foreach (var token in tokens)
        {
            if (!key.Contains(token, StringComparison.OrdinalIgnoreCase) &&
                !ContainsWithInitials(fileName, token) &&
                !ContainsWithInitials(displayName ??= DisplayName(fileName), token))
                return false;
        }

        return true;
    }

    // text 안에서 token 이 이어서 나오는지. token 의 초성 자음(ㅎ)은
    // 같은 자리의 완성형 글자(하)의 첫 자음과 맞으면 통과한다.
    private static bool ContainsWithInitials(string text, string token)
    {
        for (var start = 0; start + token.Length <= text.Length; start++)
        {
            var i = 0;
            while (i < token.Length && CharMatches(text[start + i], token[i]))
                i++;

            if (i == token.Length)
                return true;
        }

        return false;
    }

    private static bool CharMatches(char textChar, char tokenChar)
    {
        if (char.ToLowerInvariant(textChar) == char.ToLowerInvariant(tokenChar))
            return true;

        // 완성형 한글 가~힣 이고 token 쪽이 호환 자모 자음이면 초성만 본다.
        if (textChar is >= '가' and <= '힣' && tokenChar is >= 'ㄱ' and <= 'ㅎ')
            return Initials[(textChar - '가') / 588] == tokenChar;

        return false;
    }
}

public readonly record struct WavTraits(int? Scene, string? Kind, string? Position, int? Speed);
