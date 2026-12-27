using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using bms_editer.Models;

namespace bms_editer.Services;

// 파일 하나를 읽어낸 결과. BPM 과 마디 수는 Chart 안에 들어 있다.
// 키음 목록만 따로 나오는데, 정의된 순서를 그대로 지켜야 해서
// 순서가 없는 Chart.WavTable 로는 대신할 수 없기 때문이다.
//
// Encoding 은 이 파일을 어떤 인코딩으로 읽어냈는지다. 저장할 때 같은 인코딩으로
// 되돌려 써야 원본이 갈아치워지지 않는다.
public sealed record BmsParseResult(BmsChart Chart, IReadOnlyList<BmsWavItem> WavItems, Encoding Encoding)
{
    public double Bpm => Chart.Header.Bpm;
    public int MeasureCount => Chart.MeasureCount;
}

public static partial class BmsParser
{
    [GeneratedRegex(@"^#WAV([0-9a-zA-Z]{2,3})\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WavRegex();

    [GeneratedRegex(@"^#TITLE\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"^#ARTIST\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ArtistRegex();

    [GeneratedRegex(@"^#BPM\s+([0-9\.]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BpmRegex();

    // #BPMxx 확장 BPM 표. "#BPM " 과 달리 번호가 붙으므로 위 정규식과 겹치지 않는다.
    // 이 줄은 원문 보존 대상으로도 남는다(IsConsumedHeader 에 넣지 않는다).
    // 읽어두는 이유는 저장이 아니라 채널 08 의 BPM 변화를 풀어내기 위해서다.
    [GeneratedRegex(@"^#BPM([0-9a-zA-Z]{2})\s+([0-9\.]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ExtendedBpmRegex();

    [GeneratedRegex(@"^#GENRE\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GenreRegex();

    // #PLAYLEVEL 과 겹치지 않는다. "#PLAYER" 뒤에는 반드시 공백이 와야 한다.
    [GeneratedRegex(@"^#PLAYER\s+([0-9]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlayerRegex();

    [GeneratedRegex(@"^#RANK\s+([0-9]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RankRegex();

    [GeneratedRegex(@"^#PLAYLEVEL\s+(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlayLevelRegex();

    [GeneratedRegex(@"^#BMSEDITER_OFFSET\s+([-+0-9\.]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AudioOffsetRegex();

    // 저장하는 쪽(BmsWriter)이 갈래 안에 오프셋 줄이 있는지 볼 때 쓴다.
    internal static bool IsAudioOffsetHeader(string line) => AudioOffsetRegex().IsMatch(line.Trim());

    // 마디는 보통 세 자리지만, 규격을 넘겨 네 자리를 쓰는 차트가 실제로 있다.
    // 세 자리로만 받으면 해석에 실패해서 "에디터가 모르는 줄"이 되고,
    // 저장할 때 데이터 줄이 아니라 파일 맨 위 헤더 블록으로 끌려 올라갔다.
    [GeneratedRegex(@"^#([0-9]{3,})([0-9a-zA-Z]{2}):(.*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DataRegex();

    // 갈래를 나누는 제어 줄. 어느 갈래가 뽑힐지는 해석하지 않고, 줄마다 어느 갈래 안에 있는지(BranchId)만 적는다.
    [GeneratedRegex(
        @"^#(?:RANDOM|SETRANDOM|ENDRANDOM|RONDAM|IF|ELSEIF|ELSE|ENDIF|SWITCH|SETSWITCH|CASE|SKIP|DEF|ENDSW)(?:\s|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ControlFlowRegex();

    [GeneratedRegex(@"^\s*#BASE\s+62\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Base62Regex();

    // 번호에 소문자가 든 정의 줄이나 데이터 줄. 마디 길이(02)·BPM(03, 16진) 채널의 값은 번호가 아니라서 뺀다.
    // 대소문자를 가려야 하므로 IgnoreCase 를 붙이지 않는다.
    [GeneratedRegex(@"^\s*#(?:(?:[Ww][Aa][Vv]|[Bb][Mm][Pp]|[Bb][Pp][Mm]|[Ss][Tt][Oo][Pp])(?=\w*[a-z])[0-9a-zA-Z]{2,3}\s|[0-9]{3,}(?!0[23])[0-9a-zA-Z]{2}:.*[a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex LowercaseKeyRegex();

    public const int MaxMeasureNumber = 9999;

    private static readonly HashSet<string> SupportedChannels = new(StringComparer.OrdinalIgnoreCase)
    {
        "16", "11", "12", "13", "14", "15", "18"
    };

    // 예전에는 반환값 하나에 out 3개였다. 그중 BPM 과 마디 수는 차트 안에도 같은 값이
    // 들어 있어서, 호출한 쪽이 어느 쪽을 믿어야 하는지 매번 헷갈렸다.
    // 이제 차트를 다 채워서 하나로 돌려준다.
    // baseDirectory: 키음 상대 경로의 기준 폴더. 자동 저장본처럼 원본 폴더 밖에 있는 파일을 읽을 때 넘긴다.
    public static BmsParseResult Parse(string filePath, string? baseDirectory = null)
    {
        if (!File.Exists(filePath))
        {
            var empty = new BmsChart();
            empty.Header.Bpm = 120.0;
            empty.MeasureCount = 32;
            return new BmsParseResult(empty, new List<BmsWavItem>(), DefaultEncoding);
        }

        // 적힌 경로에 파일이 없을 때만 만든다. 대부분의 차트는 적힌 그대로라 폴더를 훑을 일이 없다.
        // 파일을 바이트로 한 번만 읽고 인코딩을 가려낸다. 어느 인코딩으로 읽었는지는
        // 결과에 실어 보내, 저장할 때 그대로 되돌려 쓴다.
        var (rawLines, encoding, newLine, directory, media) = ReadLinesWithMetadata(filePath, baseDirectory);
        return ParseLines(rawLines, encoding, directory, media, newLine);
    }

    internal static (string[] Lines, Encoding Encoding, string NewLine, string Directory, MediaLookup Media) ReadLinesWithMetadata(
        string filePath, string? baseDirectory = null)
    {
        var directory = baseDirectory ?? Path.GetDirectoryName(filePath) ?? "";
        var media = new MediaLookup(directory);
        var (lines, encoding, newLine) = ReadAllLines(filePath, media);
        return (lines, encoding, newLine, directory, media);
    }

    internal static BmsParseResult ParseLines(
        string[] rawLines,
        Encoding encoding,
        string directory,
        MediaLookup? media = null,
        string newLine = "\r\n")
    {
        ThrowIfCaseSensitiveKeys(rawLines);

        var chart = new BmsChart { NewLine = newLine };
        var wavItems = new List<BmsWavItem>();
        var internedCodes = new Dictionary<string, string>(StringComparer.Ordinal);
        var internLookup = internedCodes.GetAlternateLookup<ReadOnlySpan<char>>();
        media ??= new MediaLookup(directory);

        var maxMeasure = 0;

        // 1단계: WAV 정의 및 기본 메타데이터 수집 (BmsParser.Headers.cs)
        var headers = new HeaderReader(chart, wavItems, media);
        var headerBranches = new BranchTracker();

        for (var lineIndex = 0; lineIndex < rawLines.Length; lineIndex++)
        {
            var line = rawLines[lineIndex].Trim();
            if (string.IsNullOrEmpty(line) || !line.StartsWith('#')) continue;

            // 데이터 줄(#00111:...)은 2단계 몫이다. 헤더 정규식 열 개를 줄마다 헛돌리지 않는다.
            if (line.Length > 1 && char.IsAsciiDigit(line[1])) continue;

            if (!headerBranches.TryAdvance(line))
                headers.Read(line, lineIndex, isConditional: headerBranches.Current > 0);
        }

        headers.ApplyConditionalFallbacks();
        var has3DigitWav = headers.Has3DigitWav;

        // 2단계: 채보 데이터(노트) 및 제어문 파싱
        var currentMeasure = 0;
        var branches = new BranchTracker();

        for (var lineIndex = 0; lineIndex < rawLines.Length; lineIndex++)
        {
            var rawLine = rawLines[lineIndex];
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line))
                continue;

            // '#' 로 시작하지 않는 줄은 주석이다(`*----` 같은 구분선이 흔하다).
            // 예전에는 원문 보존 대상에서 빠져 저장할 때 통째로 사라졌다.
            if (!line.StartsWith('#'))
            {
                chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = branches.Current > 0 ? currentMeasure : -1,
                    Order = lineIndex,
                    BranchId = branches.Current,
                });
                continue;
            }

            var dataMatch = DataRegex().Match(line);

            // 숫자가 int 범위나 허용 마디 상한(9999)을 넘는 마디 번호. 줄 하나 때문에 파일 전체를 못 여는 일이 없게 보존줄로 넘긴다.
            var measureNum = 0;
            if (!dataMatch.Success || !int.TryParse(dataMatch.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out measureNum) || measureNum > MaxMeasureNumber)
            {
                // 갈래를 나누는 제어 줄
                if (branches.TryAdvance(line))
                {
                    chart.HasConditionalBlocks = true;
                    chart.PreservedLines.Add(new BmsRawLine
                    {
                        Text = line,
                        Measure = currentMeasure,
                        Order = lineIndex,
                        BranchId = branches.Current,
                        IsControlFlow = true,
                    });
                    continue;
                }

                // 데이터 줄도 아니고 1단계에서 읽어간 헤더도 아니면 에디터가 모르는 줄이다.
                // 조건 분기(#IF~#ENDIF) 안의 확장 줄은 분기 소속을 유지해 호이스팅을 막는다.
                //
                // 갈래 안의 헤더는 1단계에서 읽어간 것이라도 원문을 그 자리에 보관한다. 예전에는 #IF 안의
                // #WAV·#TITLE·#BPM 이 저장할 때 블록 밖으로 옮겨지고 같은 번호는 마지막 갈래 것만 남아,
                // 갈래마다 다른 키음을 쓰는 차트가 열었다 저장만 해도 망가졌다(v0.2.20).
                if (branches.Current > 0 || !IsConsumedHeader(line))
                {
                    chart.PreservedLines.Add(new BmsRawLine
                    {
                        Text = line,
                        Measure = branches.Current > 0 ? currentMeasure : -1,
                        Order = lineIndex,
                        BranchId = branches.Current,
                        Wav = headers.GetConditionalWav(lineIndex),
                    });
                }
                continue;
            }

            var channel = dataMatch.Groups[2].Value; // 예: "11", "12" ...
            var dataStr = dataMatch.Groups[3].Value.Trim();
            currentMeasure = measureNum;

            // 편집 대상은 1P 건반 채널(16-11-12-13-14-15-18)뿐이다.
            // 나머지(BGM·마디 길이·BPM 변화·STOP·BGA·롱노트·2P 등)는 원문 그대로 보관한다.
            if (!SupportedChannels.Contains(channel))
            {
                chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = measureNum,
                    Order = lineIndex,
                    BranchId = branches.Current,
                });

                // 건반이 없는 뒷마디까지 그리드가 이어지도록 마디 수에도 반영한다.
                maxMeasure = Math.Max(maxMeasure, measureNum);

                // 편집 대상은 아니지만 격자·재생 시각을 맞추려면 읽어는 둬야 하는 채널들.
                // 원문 보존은 위에서 이미 했으므로 저장에는 영향이 없다.
                ReadTimingChannel(chart, measureNum, channel, dataStr);
                continue;
            }

            maxMeasure = Math.Max(maxMeasure, measureNum);

            // 데이터에 영숫자 아닌 글자가 섞인 줄(#00113:0101 뒤에 붙은 글, 01 02 처럼 띄어 쓴 데이터)은
            // 노트로 읽지 않고 원문 그대로 둔다. 예전에는 두 자리씩 잘라 "0 " 같은 번호의 노트를 만들어서,
            // 저장하면 그 노트가 다시 써지고 마지막 글자까지 잘려 원래 노트가 사라졌다.
            // 원문 그대로 두면 게임이 그 줄을 읽는 방식도 바뀌지 않는다.
            if (!IsPlainData(dataStr))
            {
                chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = measureNum,
                    Order = lineIndex,
                    BranchId = branches.Current,
                });
                continue;
            }

            // 데이터 자르기 단위 크기 결정 (2자리 또는 3자리)
            var chunkSize = DetermineChunkSize(dataStr, has3DigitWav, headers.Has2DigitWav, chart.WavTable);

            // 끝에 남는 자투리(칸 하나가 못 되는 글자)는 버린다. 칸 수는 꽉 찬 칸만 센다.
            //
            // 예전에는 칸마다 문자열을 잘라 목록에 담은 뒤 빈 칸("00")을 걸렀다. 데이터 줄은 대부분
            // 빈 칸이라, 큰 차트를 열 때 버릴 문자열만 수십만 개 만들었다. 이제 노트가 있는 칸만 자른다.
            var totalChunks = dataStr.Length / chunkSize;
            for (var index = 0; index < totalChunks; index++)
            {
                var slot = dataStr.AsSpan(index * chunkSize, chunkSize);

                // 빈 데이터("00", "000") 건너뛰기
                if (!slot.ContainsAnyExcept('0')) continue;

                var code = InternUpperCode(slot, internLookup);
                var position = (double)index / totalChunks;
                chart.Notes.Add(new BmsNote
                {
                    Measure = measureNum,
                    LaneId = channel,
                    Position = position,
                    WavKey = code,
                    Type = NoteType.Normal,
                    BranchId = branches.Current,
                    SourceLineOrder = lineIndex,
                });
            }
        }

        var measureCount = Math.Max(32, maxMeasure + 1);
        chart.Header.Bpm = headers.Bpm ?? 120.0;
        chart.MeasureCount = measureCount;
        return new BmsParseResult(chart, wavItems, encoding);
    }

    private static bool IsPlainData(string data)
    {
        foreach (var c in data)
        {
            if (!char.IsAsciiLetterOrDigit(c))
                return false;
        }

        return true;
    }

    // #BASE 62 는 번호의 대소문자를 구분한다(aa 와 AA 가 다른 키음). 에디터는 36진 번호만 알아서 전부 대문자로 읽는다.
    //
    // 그대로 열면 aa 와 AA 가 한 키음으로 합쳐지고, 저장하면 #WAV·노트는 대문자가 되는데 BGM 같은 보존 줄은
    // 소문자로 남아 없는 번호를 가리킨다. 편집한 뒤에 저장을 막으면 작업이 날아가므로 여는 자리에서 알린다.
    // #BASE 62 라고 적혀 있어도 소문자 번호를 안 쓰면 36진 차트와 같으니 그대로 연다.
    private static void ThrowIfCaseSensitiveKeys(string[] rawLines)
    {
        if (!Array.Exists(rawLines, static line => Base62Regex().IsMatch(line)))
            return;

        if (Array.Exists(rawLines, static line => LowercaseKeyRegex().IsMatch(line)))
        {
            throw new NotSupportedException(
                "이 차트는 번호의 대소문자를 구분하는 #BASE 62 형식입니다. 이 에디터는 36진 번호(01~ZZ)만 다룰 수 있어, " +
                "열어서 저장하면 서로 다른 키음이 하나로 합쳐집니다. 원본을 지키려고 열지 않았습니다.");
        }
    }


    // 1단계에서 이미 읽어간(= 저장할 때 에디터가 새로 써주는) 헤더인지 판별한다.
    // 여기서 false 인 줄만 원문 보관 대상이 된다.
    private static bool IsConsumedHeader(string line) =>
        WavRegex().IsMatch(line)
        || TitleRegex().IsMatch(line)
        || ArtistRegex().IsMatch(line)
        || BpmRegex().IsMatch(line)
        || GenreRegex().IsMatch(line)
        || PlayerRegex().IsMatch(line)
        || RankRegex().IsMatch(line)
        || PlayLevelRegex().IsMatch(line)
        || AudioOffsetRegex().IsMatch(line);

    // 시간축을 바꾸는 채널을 읽어 차트에 담는다.
    //
    // 이 줄들은 예전에도 원문 그대로 보존돼서 저장하면 되돌아왔다. 문제는 **읽는 쪽**이었다.
    // 아무도 해석하지 않아서 격자·노트 위치·키음 타이밍이 전부 단일 BPM 과 4/4 를 가정했고,
    // 박자나 BPM 이 바뀌는 차트는 그 지점 이후로 화면과 소리가 어긋났다.
    private static void ReadTimingChannel(BmsChart chart, int measure, string channel, string data)
    {
        // 02: 마디 길이 배율. 슬롯이 아니라 실수 하나가 통째로 온다. (#00002:0.75)
        if (string.Equals(channel, "02", StringComparison.OrdinalIgnoreCase))
        {
            if (double.TryParse(data, NumberStyles.Float, CultureInfo.InvariantCulture, out var length)
                && double.IsFinite(length) && length > 0)
                chart.MeasureLengths[measure] = length;
            return;
        }

        // 03: 16진수 두 자리를 그대로 BPM 으로 쓴다. 정수만 되고 255가 한계다.
        if (string.Equals(channel, "03", StringComparison.OrdinalIgnoreCase))
        {
            var span = data.AsSpan();
            var count = span.Length / 2;
            for (var i = 0; i < count; i++)
            {
                var slot = span.Slice(i * 2, 2);
                if (slot[0] == '0' && slot[1] == '0')
                    continue;

                if (int.TryParse(slot, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var bpm) && bpm > 0)
                    chart.BpmChanges.Add(new BpmChange(measure, (double)i / count, bpm));
            }
            return;
        }

        // 08: base-36 번호로 #BPMxx 표를 가리킨다. 소수점도 되고 255도 넘는다.
        if (string.Equals(channel, "08", StringComparison.OrdinalIgnoreCase))
        {
            var span = data.AsSpan();
            var count = span.Length / 2;
            var bpmLookup = chart.BpmTable.GetAlternateLookup<ReadOnlySpan<char>>();
            for (var i = 0; i < count; i++)
            {
                var slot = span.Slice(i * 2, 2);
                if (slot[0] == '0' && slot[1] == '0')
                    continue;

                if (bpmLookup.TryGetValue(slot, out var bpm) && bpm > 0)
                    chart.BpmChanges.Add(new BpmChange(measure, (double)i / count, bpm));
            }
        }
    }

    // 같은 키음 코드("01", "0A" 등)가 수백~수천 번 반복되므로, 파일당 한 번만 대문자 문자열을 만든다.
    private static string InternUpperCode(
        ReadOnlySpan<char> slot,
        Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> internLookup)
    {
        Span<char> upper = slot.Length <= 8 ? stackalloc char[slot.Length] : new char[slot.Length];
        slot.ToUpperInvariant(upper);
        if (internLookup.TryGetValue(upper, out var existing))
            return existing;

        var created = new string(upper);
        internLookup[upper] = created;
        return created;
    }

    internal static int DetermineChunkSize(string dataStr, bool has3DigitWav, bool has2DigitWav, Dictionary<string, string> wavTable)
    {
        if (!has3DigitWav)
            return 2;

        if (dataStr.Length % 3 == 0 && dataStr.Length % 2 != 0)
            return 3;

        // 키음이 전부 3자리로 적힌 파일(에디터가 저장한 3자리 차트는 늘 그렇다)은 줄도 3자리다.
        // 예전에는 아래처럼 표에 있는 번호를 세어서, 정의되지 않은 번호만 있는 줄은 0 대 0 이 되어 2자리로 잘렸다.
        // 저장하고 다시 열면 그 노트들의 자리와 번호가 바뀌어 있었다.
        if (dataStr.Length % 3 == 0 && !has2DigitWav)
            return 3;

        if (dataStr.Length % 6 == 0)
        {
            var span = dataStr.AsSpan();
            var lookup = wavTable.GetAlternateLookup<ReadOnlySpan<char>>();
            var matchCount2 = 0;
            var matchCount3 = 0;

            for (var i = 0; i < span.Length; i += 2)
            {
                if (span[i] == '0' && span[i + 1] == '0')
                    continue;

                if (lookup.ContainsKey(span.Slice(i, 2)))
                    matchCount2++;
            }

            for (var i = 0; i < span.Length; i += 3)
            {
                if (span[i] == '0' && span[i + 1] == '0' && span[i + 2] == '0')
                    continue;

                if (lookup.ContainsKey(span.Slice(i, 3)))
                    matchCount3++;
            }

            if (matchCount3 > matchCount2)
            {
                return 3;
            }
        }

        return 2;
    }
}
