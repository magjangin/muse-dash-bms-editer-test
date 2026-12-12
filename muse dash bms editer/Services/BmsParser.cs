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
        var (rawLines, encoding, newLine, directory, mediaPathIndex) = ReadLinesWithMetadata(filePath, baseDirectory);
        return ParseLines(rawLines, encoding, directory, mediaPathIndex, newLine);
    }

    internal static (string[] Lines, Encoding Encoding, string NewLine, string Directory, Lazy<Dictionary<string, string>> MediaPathIndex) ReadLinesWithMetadata(
        string filePath, string? baseDirectory = null)
    {
        var directory = baseDirectory ?? Path.GetDirectoryName(filePath) ?? "";
        var mediaPathIndex = new Lazy<Dictionary<string, string>>(() => BuildFileNameIndex(directory));
        var (lines, encoding, newLine) = ReadAllLines(filePath, directory, mediaPathIndex);
        return (lines, encoding, newLine, directory, mediaPathIndex);
    }

    internal static BmsParseResult ParseLines(
        string[] rawLines,
        Encoding encoding,
        string directory,
        Lazy<Dictionary<string, string>>? mediaPathIndex = null,
        string newLine = "\r\n")
    {
        var chart = new BmsChart { NewLine = newLine };
        var parsedBpm = 120.0;
        var wavItems = new List<BmsWavItem>();
        var internedCodes = new Dictionary<string, string>(StringComparer.Ordinal);
        var internLookup = internedCodes.GetAlternateLookup<ReadOnlySpan<char>>();
        mediaPathIndex ??= new Lazy<Dictionary<string, string>>(() => BuildFileNameIndex(directory));

        var maxMeasure = 0;
        var has3DigitWav = false;

        // 1단계: WAV 정의 및 기본 메타데이터 수집
        foreach (var rawLine in rawLines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || !line.StartsWith('#')) continue;

            // 데이터 줄(#00111:...)은 2단계 몫이다. 헤더 정규식 열 개를 줄마다 헛돌리지 않는다.
            if (line.Length > 1 && char.IsAsciiDigit(line[1])) continue;

            // 95% 이상을 차지하는 #WAV 줄을 가장 먼저 검사해 헤더 판별 비용을 줄인다.
            var wavMatch = WavRegex().Match(line);
            if (wavMatch.Success)
            {
                var key = wavMatch.Groups[1].Value.ToUpperInvariant();
                var wavFile = wavMatch.Groups[2].Value.Trim();

                if (key.Length == 3)
                {
                    has3DigitWav = true;
                }

                var absoluteWavPath = ResolveMediaPath(directory, wavFile, mediaPathIndex, out var pathGuessed, out var fileExists);
                chart.WavTable[key] = absoluteWavPath;

                var item = new BmsWavItem
                {
                    Key = key,
                    FilePath = absoluteWavPath,
                    SourceText = wavFile,
                    IsPathGuessed = pathGuessed,
                };
                item.SeedFileExists(fileExists);
                wavItems.Add(item);
                continue;
            }

            var titleMatch = TitleRegex().Match(line);
            if (titleMatch.Success)
            {
                chart.Header.Title = titleMatch.Groups[1].Value.Trim();
                continue;
            }

            var artistMatch = ArtistRegex().Match(line);
            if (artistMatch.Success)
            {
                chart.Header.Artist = artistMatch.Groups[1].Value.Trim();
                continue;
            }

            var bpmMatch = BpmRegex().Match(line);
            if (bpmMatch.Success)
            {
                if (double.TryParse(bpmMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var tempBpm)
                    && double.IsFinite(tempBpm) && tempBpm > 0)
                {
                    parsedBpm = tempBpm;
                }
                continue;
            }

            var extendedBpmMatch = ExtendedBpmRegex().Match(line);
            if (extendedBpmMatch.Success)
            {
                if (double.TryParse(extendedBpmMatch.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var tableBpm)
                    && double.IsFinite(tableBpm) && tableBpm > 0)
                {
                    chart.BpmTable[extendedBpmMatch.Groups[1].Value.ToUpperInvariant()] = tableBpm;
                }
                continue;
            }

            var genreMatch = GenreRegex().Match(line);
            if (genreMatch.Success)
            {
                chart.Header.Genre = genreMatch.Groups[1].Value.Trim();
                continue;
            }

            // #PLAYER 는 1(Single)/2(Couple)/3(Double). 파일 값을 그대로 담아둔다.
            var playerMatch = PlayerRegex().Match(line);
            if (playerMatch.Success)
            {
                if (int.TryParse(playerMatch.Groups[1].Value, out var tempPlayer))
                    chart.Header.Player = tempPlayer;
                continue;
            }

            var rankMatch = RankRegex().Match(line);
            if (rankMatch.Success)
            {
                if (int.TryParse(rankMatch.Groups[1].Value, out var tempRank))
                    chart.Header.Rank = tempRank;
                continue;
            }

            var playLevelMatch = PlayLevelRegex().Match(line);
            if (playLevelMatch.Success)
            {
                chart.Header.Level = playLevelMatch.Groups[1].Value.Trim();
                continue;
            }

            var audioOffsetMatch = AudioOffsetRegex().Match(line);
            if (audioOffsetMatch.Success)
            {
                if (double.TryParse(audioOffsetMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var tempOffset)
                    && double.IsFinite(tempOffset))
                    chart.Header.AudioOffsetMs = tempOffset;
            }
        }

        // 2단계: 채보 데이터(노트) 및 제어문 파싱
        var currentMeasure = 0;
        var currentBranchId = 0;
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
                    Measure = currentBranchId > 0 ? currentMeasure : -1,
                    Order = lineIndex,
                    BranchId = currentBranchId,
                });
                continue;
            }

            var dataMatch = DataRegex().Match(line);

            // 숫자가 int 범위나 허용 마디 상한(9999)을 넘는 마디 번호. 줄 하나 때문에 파일 전체를 못 여는 일이 없게 보존줄로 넘긴다.
            var measureNum = 0;
            if (!dataMatch.Success || !int.TryParse(dataMatch.Groups[1].Value, out measureNum) || measureNum > MaxMeasureNumber)
            {
                // 갈래를 나누는 제어 줄
                if (ControlFlowRegex().IsMatch(line))
                {
                    chart.HasConditionalBlocks = true;
                    currentBranchId = branches.Apply(ControlKeyword(line));

                    chart.PreservedLines.Add(new BmsRawLine
                    {
                        Text = line,
                        Measure = currentMeasure,
                        Order = lineIndex,
                        BranchId = currentBranchId,
                        IsControlFlow = true,
                    });
                    continue;
                }

                // 데이터 줄도 아니고 1단계에서 읽어간 헤더도 아니면 에디터가 모르는 줄이다.
                // 조건 분기(#IF~#ENDIF) 안의 확장 줄은 분기 소속을 유지해 호이스팅을 막는다.
                if (!IsConsumedHeader(line))
                {
                    chart.PreservedLines.Add(new BmsRawLine
                    {
                        Text = line,
                        Measure = currentBranchId > 0 ? currentMeasure : -1,
                        Order = lineIndex,
                        BranchId = currentBranchId,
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
                    BranchId = currentBranchId,
                });

                // 건반이 없는 뒷마디까지 그리드가 이어지도록 마디 수에도 반영한다.
                maxMeasure = Math.Max(maxMeasure, measureNum);

                // 편집 대상은 아니지만 격자·재생 시각을 맞추려면 읽어는 둬야 하는 채널들.
                // 원문 보존은 위에서 이미 했으므로 저장에는 영향이 없다.
                ReadTimingChannel(chart, measureNum, channel, dataStr);
                continue;
            }

            maxMeasure = Math.Max(maxMeasure, measureNum);

            // 데이터 자르기 단위 크기 결정 (2자리 또는 3자리)
            var chunkSize = DetermineChunkSize(dataStr, has3DigitWav, chart.WavTable);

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
                    BranchId = currentBranchId,
                    SourceLineOrder = lineIndex,
                });
            }
        }

        var measureCount = Math.Max(32, maxMeasure + 1);
        chart.Header.Bpm = parsedBpm;
        chart.MeasureCount = measureCount;
        return new BmsParseResult(chart, wavItems, encoding);
    }

    // 제어 줄의 낱말만 대문자로. "#IF 1" -> "IF", "#endsw" -> "ENDSW".
    private static string ControlKeyword(string line)
    {
        var end = 1;
        while (end < line.Length && char.IsAsciiLetter(line[end]))
            end++;

        return line.Length > 1 && line[0] == '#' ? line[1..end].ToUpperInvariant() : string.Empty;
    }

    // 조건 블록 안에서 "지금 어느 갈래인가"를 따라간다.
    //
    // #IF 는 갈래 하나를 열고 #ENDIF 가 닫는다. #SWITCH 는 틀만 열고, 그 안의 #CASE·#DEF 가
    // 나올 때마다 **앞 CASE 를 닫고** 새 갈래로 갈아탄다. 예전에는 CASE 마다 갈래를 쌓기만 해서
    // CASE 가 둘 이상이면 #ENDSW 뒤에도 첫 CASE 갈래가 남았다. SWITCH 뒤의 노트가 전부 그 갈래로
    // 읽혀, SWITCH 를 사이에 둔 홀드 짝이 끊겼다(짝은 갈래별로 따로 센다).
    private sealed class BranchTracker
    {
        private readonly Stack<(bool IsSwitch, int BranchId)> _frames = new();
        private int _nextBranchId = 1;

        private int Current => _frames.Count > 0 ? _frames.Peek().BranchId : 0;

        public int Apply(string keyword)
        {
            switch (keyword)
            {
                case "IF":
                    _frames.Push((false, _nextBranchId++));
                    break;

                case "ELSEIF" or "ELSE" when _frames.Count > 0 && !_frames.Peek().IsSwitch:
                    _frames.Pop();
                    _frames.Push((false, _nextBranchId++));
                    break;

                case "ENDIF" when _frames.Count > 0 && !_frames.Peek().IsSwitch:
                    _frames.Pop();
                    break;

                // CASE 가 나오기 전까지는 바깥 갈래 그대로다.
                case "SWITCH" or "SETSWITCH":
                    _frames.Push((true, Current));
                    break;

                // 앞 CASE(또는 SWITCH 틀)를 닫고 새 갈래를 연다. 닫히지 않은 #IF 가 남아 있으면 같이 닫는다.
                case "CASE" or "DEF":
                    PopThroughSwitch();
                    _frames.Push((true, _nextBranchId++));
                    break;

                case "ENDSW":
                    PopThroughSwitch();
                    break;
            }

            return Current;
        }

        private void PopThroughSwitch()
        {
            while (_frames.Count > 0)
            {
                if (_frames.Pop().IsSwitch)
                    return;
            }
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

    internal static int DetermineChunkSize(string dataStr, bool has3DigitWav, Dictionary<string, string> wavTable)
    {
        if (!has3DigitWav)
            return 2;

        if (dataStr.Length % 3 == 0 && dataStr.Length % 2 != 0)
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

    private const int MaxMediaSearchDepth = 3;
    private const int MaxMediaSearchFiles = 100_000;

    private static Dictionary<string, string> BuildFileNameIndex(string directory)
    {
        var index = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(directory))
            return index;

        var normalizedDirectory = Path.TrimEndingDirectorySeparator(directory);

        // 권한 없는 폴더(드라이브 맨 위의 System Volume Information 등) 하나 때문에 차트를 못 열면 안 된다.
        // 깊이와 개수도 막아 둔다. 드라이브 맨 위에 둔 차트를 열면 디스크 전체를 훑게 된다.
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MaxRecursionDepth = MaxMediaSearchDepth,
            AttributesToSkip = 0,
        };

        var scanned = 0;
        foreach (var path in Directory.EnumerateFiles(directory, "*", options))
        {
            if (++scanned > MaxMediaSearchFiles)
                break;

            var fileName = Path.GetFileName(path);
            var isTopLevel = string.Equals(Path.GetDirectoryName(path), normalizedDirectory, StringComparison.OrdinalIgnoreCase);
            if (!index.ContainsKey(fileName) || isTopLevel)
                index[fileName] = path;
        }

        return index;
    }

    // guessed: 적힌 자리에 파일이 없어서 같은 이름을 하위 폴더에서 찾아 붙였는지.
    // 부르는 쪽이 이 결과를 저장 파일에 박지 않도록 구분해서 알려준다.
    private static string ResolveMediaPath(
        string baseDirectory, string mediaPath, Lazy<Dictionary<string, string>> fileNameIndex, out bool guessed, out bool fileExists)
    {
        guessed = false;
        fileExists = false;

        try
        {
            if (Path.IsPathRooted(mediaPath))
            {
                fileExists = File.Exists(mediaPath);
                return mediaPath;
            }

            var directPath = Path.GetFullPath(Path.Combine(baseDirectory, mediaPath));
            if (File.Exists(directPath))
            {
                fileExists = true;
                return directPath;
            }

            var fileName = Path.GetFileName(mediaPath);
            if (!string.IsNullOrEmpty(fileName) && fileNameIndex.Value.TryGetValue(fileName, out var indexedPath))
            {
                guessed = true;
                fileExists = true;
                return indexedPath;
            }

            return directPath;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // 잘못된 경로 문자가 섞인 #WAV 줄 하나로 차트 열기 전체가 실패하지 않게 원문을 유지한다.
            return mediaPath;
        }
    }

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
        var (lines, _, _) = ReadAllLines(filePath, directory, new Lazy<Dictionary<string, string>>(() => BuildFileNameIndex(directory)));
        return lines;
    }

    private const long MaxChartFileBytes = 50L * 1024 * 1024;

    private static (string[] Lines, Encoding Encoding, string NewLine) ReadAllLines(
        string filePath, string directory, Lazy<Dictionary<string, string>> fileNameIndex)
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

        var (legacyLines, legacyEncoding) = DecodeLegacy(bytes, directory, fileNameIndex);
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

    private static bool TryReadByBom(byte[] bytes, out string text, out Encoding encoding)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            text = new UTF8Encoding(false).GetString(bytes, 3, bytes.Length - 3);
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
        byte[] bytes, string directory, Lazy<Dictionary<string, string>> fileNameIndex)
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
            var directResolved = CountResolvableMedia(lines, directory, fileNameIndex: null);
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
            ? CountResolvableMedia(best.Lines, directory, fileNameIndex)
            : best.DirectResolved;

        for (var i = 1; i < candidates.Count; i++)
        {
            var cur = candidates[i];
            var resolved = allDirectMiss
                ? CountResolvableMedia(cur.Lines, directory, fileNameIndex)
                : cur.DirectResolved;

            if (resolved > bestResolved || (resolved == bestResolved && cur.Score > best.Score))
            {
                best = cur;
                bestResolved = resolved;
            }
        }

        return (best.Lines, best.Encoding);
    }

    private static int CountResolvableMedia(string[] lines, string directory, Lazy<Dictionary<string, string>>? fileNameIndex)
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
                if (directory.Length > 0 && File.Exists(Path.Combine(directory, mediaPath)))
                {
                    found++;
                    continue;
                }

                if (fileNameIndex is not null && fileNameIndex.Value.ContainsKey(Path.GetFileName(mediaPath)))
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
            if (c == '�')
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
