using System;
using System.Collections.Generic;
using System.Globalization;
using bms_editer.Models;

namespace bms_editer.Services;

public static partial class BmsParser
{
    private enum HeaderField
    {
        None,
        Title,
        Artist,
        Bpm,
        Genre,
        Player,
        Rank,
        Level,
        AudioOffset,
    }

    // 헤더 줄을 차트에 담는다(1단계).
    //
    // 조건 블록 갈래 안의 헤더는 원문을 그 자리에 보존하고(2단계), 화면·재생에 쓸 값으로는
    // **블록 밖에 같은 헤더가 없을 때만** 처음 나온 갈래의 것을 쓴다. 블록 밖에서 같은 헤더가
    // 두 번 나오면 예전처럼 마지막 것이 이긴다.
    private sealed class HeaderReader(
        BmsChart chart,
        List<BmsWavItem> wavItems,
        MediaLookup media)
    {
        private readonly HashSet<HeaderField> _seen = new();
        private readonly List<string> _conditionalLines = new();
        private readonly Dictionary<int, BmsWavItem> _conditionalWavs = new();
        private readonly List<BmsWavItem> _conditionalWavOrder = new();

        public double? Bpm { get; private set; }
        public bool Has3DigitWav { get; private set; }
        public bool Has2DigitWav { get; private set; }

        // 갈래 안에 있던 #WAV 줄의 키음. 저장할 때 번호 자릿수와 상대 경로를 맞춰 다시 쓴다.
        public BmsWavItem? GetConditionalWav(int lineIndex) =>
            _conditionalWavs.TryGetValue(lineIndex, out var item) ? item : null;

        public void Read(string line, int lineIndex, bool isConditional)
        {
            // 95% 이상을 차지하는 #WAV 줄을 가장 먼저 가려 나머지 정규식을 헛돌리지 않는다.
            if (line.Length > 1 && line[1] is 'W' or 'w')
            {
                if (ReadWav(line) is not { } item)
                    return;

                if (!isConditional)
                {
                    AddWav(item);
                    return;
                }

                item.IsConditional = true;
                _conditionalWavs[lineIndex] = item;
                _conditionalWavOrder.Add(item);
                return;
            }

            if (isConditional)
                _conditionalLines.Add(line);
            else
                ApplyField(line, onlyIfMissing: false);
        }

        // 블록 밖에 없던 헤더만 첫 갈래의 값으로 채운다. 모든 줄을 읽은 뒤에 부른다.
        public void ApplyConditionalFallbacks()
        {
            foreach (var item in _conditionalWavOrder)
            {
                if (!chart.WavTable.ContainsKey(item.Key))
                    AddWav(item);
            }

            foreach (var line in _conditionalLines)
                ApplyField(line, onlyIfMissing: true);
        }

        private void AddWav(BmsWavItem item)
        {
            chart.WavTable[item.Key] = item.FilePath;
            wavItems.Add(item);
        }

        private BmsWavItem? ReadWav(string line)
        {
            var match = WavRegex().Match(line);
            if (!match.Success)
                return null;

            var key = match.Groups[1].Value.ToUpperInvariant();
            var wavFile = match.Groups[2].Value.Trim();

            if (key.Length == 3)
                Has3DigitWav = true;
            else
                Has2DigitWav = true;

            var absoluteWavPath = ResolveMediaPath(wavFile, media, out var pathGuessed, out var fileExists);
            var item = new BmsWavItem
            {
                Key = key,
                FilePath = absoluteWavPath,
                SourceText = wavFile,
                IsPathGuessed = pathGuessed,
            };
            item.SeedFileExists(fileExists);
            return item;
        }

        private void ApplyField(string line, bool onlyIfMissing)
        {
            // #BPMxx 확장 표는 번호마다 따로 본다.
            if (ExtendedBpmRegex().Match(line) is { Success: true } extended)
            {
                var number = extended.Groups[1].Value.ToUpperInvariant();
                if (TryParsePositive(extended.Groups[2].Value, out var tableBpm)
                    && !(onlyIfMissing && chart.BpmTable.ContainsKey(number)))
                {
                    chart.BpmTable[number] = tableBpm;
                }
                return;
            }

            var (field, value) = MatchField(line);
            if (field == HeaderField.None || (onlyIfMissing && _seen.Contains(field)))
                return;

            if (TryStore(field, value))
                _seen.Add(field);
        }

        private static (HeaderField Field, string Value) MatchField(string line)
        {
            if (TitleRegex().Match(line) is { Success: true } title) return (HeaderField.Title, title.Groups[1].Value);
            if (ArtistRegex().Match(line) is { Success: true } artist) return (HeaderField.Artist, artist.Groups[1].Value);
            if (BpmRegex().Match(line) is { Success: true } bpm) return (HeaderField.Bpm, bpm.Groups[1].Value);
            if (GenreRegex().Match(line) is { Success: true } genre) return (HeaderField.Genre, genre.Groups[1].Value);
            if (PlayerRegex().Match(line) is { Success: true } player) return (HeaderField.Player, player.Groups[1].Value);
            if (RankRegex().Match(line) is { Success: true } rank) return (HeaderField.Rank, rank.Groups[1].Value);
            if (PlayLevelRegex().Match(line) is { Success: true } level) return (HeaderField.Level, level.Groups[1].Value);
            if (AudioOffsetRegex().Match(line) is { Success: true } offset) return (HeaderField.AudioOffset, offset.Groups[1].Value);
            return (HeaderField.None, string.Empty);
        }

        private bool TryStore(HeaderField field, string value)
        {
            var header = chart.Header;
            switch (field)
            {
                case HeaderField.Title:
                    header.Title = value.Trim();
                    return true;

                case HeaderField.Artist:
                    header.Artist = value.Trim();
                    return true;

                case HeaderField.Genre:
                    header.Genre = value.Trim();
                    return true;

                case HeaderField.Level:
                    header.Level = value.Trim();
                    return true;

                case HeaderField.Bpm when TryParsePositive(value, out var bpm):
                    Bpm = bpm;
                    return true;

                // #PLAYER 는 1(Single)/2(Couple)/3(Double). 파일 값을 그대로 담아둔다.
                case HeaderField.Player when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var player):
                    header.Player = player;
                    return true;

                case HeaderField.Rank when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var rank):
                    header.Rank = rank;
                    return true;

                case HeaderField.AudioOffset when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var offset)
                                                  && double.IsFinite(offset):
                    header.AudioOffsetMs = offset;
                    return true;

                default:
                    return false;
            }
        }

        private static bool TryParsePositive(string text, out double value) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && double.IsFinite(value) && value > 0;
    }
}
