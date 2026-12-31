using System;
using System.Collections.Generic;
using System.Globalization;
using bms_editer.Models;

namespace bms_editer.Services;

public static partial class BmsParser
{
    // 2단계: 채보 데이터(노트)와 제어 줄을 읽고, 에디터가 다루지 않는 줄은 원문 그대로 보관한다.
    private sealed class DataReader
    {
        private readonly BmsChart _chart;
        private readonly HeaderReader _headers;
        private readonly bool _has3DigitWav;
        private readonly BranchTracker _branches = new();
        private readonly Dictionary<string, string>.AlternateLookup<ReadOnlySpan<char>> _internedCodes =
            new Dictionary<string, string>(StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();

        // 마지막으로 읽은 데이터 줄의 마디. 제어 줄과 갈래 안의 줄이 저장될 때 놓일 자리다.
        private int _currentMeasure;

        public DataReader(BmsChart chart, HeaderReader headers)
        {
            _chart = chart;
            _headers = headers;
            _has3DigitWav = headers.Has3DigitWav;
        }

        public int MaxMeasure { get; private set; }

        // line 은 앞뒤 공백을 뺀 줄이다.
        public void Read(string line, int lineIndex)
        {
            if (line.Length == 0)
                return;

            // '#' 로 시작하지 않는 줄은 주석이다(`*----` 같은 구분선이 흔하다).
            // 예전에는 원문 보존 대상에서 빠져 저장할 때 통째로 사라졌다.
            if (!line.StartsWith('#'))
            {
                Preserve(line, UnplacedMeasure, lineIndex);
                return;
            }

            var match = DataRegex().Match(line);

            // 숫자가 int 범위나 허용 마디 상한(9999)을 넘는 마디 번호. 줄 하나 때문에 파일 전체를 못 여는 일이 없게 보존줄로 넘긴다.
            if (match.Success
                && int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var measure)
                && measure <= MaxMeasureNumber)
            {
                // 채널은 "11", "12" 처럼 두 글자다.
                ReadDataLine(line, lineIndex, measure, match.Groups[2].Value, match.Groups[3].Value.Trim());
            }
            else
            {
                ReadCommandLine(line, lineIndex);
            }
        }

        // 마디가 없는 줄(주석·헤더)이 놓일 자리. 갈래 안이면 앞 데이터 줄의 마디를 따라가고, 밖이면 헤더 영역(-1)이다.
        private int UnplacedMeasure => _branches.Current > 0 ? _currentMeasure : -1;

        private void Preserve(string line, int measure, int lineIndex) =>
            _chart.PreservedLines.Add(new BmsRawLine
            {
                Text = line,
                Measure = measure,
                Order = lineIndex,
                BranchId = _branches.Current,
            });

        private void ReadCommandLine(string line, int lineIndex)
        {
            // 갈래를 나누는 제어 줄
            if (_branches.TryAdvance(line))
            {
                _chart.HasConditionalBlocks = true;
                _chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = _currentMeasure,
                    Order = lineIndex,
                    BranchId = _branches.Current,
                    IsControlFlow = true,
                });
                return;
            }

            // 데이터 줄도 아니고 1단계에서 읽어간 헤더도 아니면 에디터가 모르는 줄이다.
            // 조건 분기(#IF~#ENDIF) 안의 확장 줄은 분기 소속을 유지해 호이스팅을 막는다.
            //
            // 갈래 안의 헤더는 1단계에서 읽어간 것이라도 원문을 그 자리에 보관한다. 예전에는 #IF 안의
            // #WAV·#TITLE·#BPM 이 저장할 때 블록 밖으로 옮겨지고 같은 번호는 마지막 갈래 것만 남아,
            // 갈래마다 다른 키음을 쓰는 차트가 열었다 저장만 해도 망가졌다(v0.2.20).
            if (_branches.Current > 0 || !IsConsumedHeader(line))
            {
                _chart.PreservedLines.Add(new BmsRawLine
                {
                    Text = line,
                    Measure = UnplacedMeasure,
                    Order = lineIndex,
                    BranchId = _branches.Current,
                    Wav = _headers.GetConditionalWav(lineIndex),
                });
            }
        }

        private void ReadDataLine(string line, int lineIndex, int measure, string channel, string data)
        {
            _currentMeasure = measure;

            // 건반이 없는 뒷마디까지 그리드가 이어지도록 보관만 하는 줄도 마디 수에 반영한다.
            MaxMeasure = Math.Max(MaxMeasure, measure);

            // 편집 대상은 1P 건반 채널(16-11-12-13-14-15-18)뿐이다.
            // 나머지(BGM·마디 길이·BPM 변화·STOP·BGA·롱노트·2P 등)는 원문 그대로 보관한다.
            if (!SupportedChannels.Contains(channel))
            {
                Preserve(line, measure, lineIndex);

                // 편집 대상은 아니지만 격자·재생 시각을 맞추려면 읽어는 둬야 하는 채널들.
                // 원문 보존은 위에서 이미 했으므로 저장에는 영향이 없다.
                ReadTimingChannel(_chart, measure, channel, data);
                return;
            }

            // 데이터에 영숫자 아닌 글자가 섞인 줄(#00113:0101 뒤에 붙은 글, 01 02 처럼 띄어 쓴 데이터)은
            // 노트로 읽지 않고 원문 그대로 둔다. 예전에는 두 자리씩 잘라 "0 " 같은 번호의 노트를 만들어서,
            // 저장하면 그 노트가 다시 써지고 마지막 글자까지 잘려 원래 노트가 사라졌다.
            // 원문 그대로 두면 게임이 그 줄을 읽는 방식도 바뀌지 않는다.
            if (!IsPlainData(data))
            {
                Preserve(line, measure, lineIndex);
                return;
            }

            AddNotes(data, measure, channel, lineIndex);
        }

        private void AddNotes(string data, int measure, string channel, int lineIndex)
        {
            // 데이터 자르기 단위 크기 결정 (2자리 또는 3자리)
            var chunkSize = DetermineChunkSize(data, _has3DigitWav, _headers.Has2DigitWav, _chart.WavTable);

            // 끝에 남는 자투리(칸 하나가 못 되는 글자)는 버린다. 칸 수는 꽉 찬 칸만 센다.
            //
            // 예전에는 칸마다 문자열을 잘라 목록에 담은 뒤 빈 칸("00")을 걸렀다. 데이터 줄은 대부분
            // 빈 칸이라, 큰 차트를 열 때 버릴 문자열만 수십만 개 만들었다. 이제 노트가 있는 칸만 자른다.
            var totalChunks = data.Length / chunkSize;
            for (var index = 0; index < totalChunks; index++)
            {
                var slot = data.AsSpan(index * chunkSize, chunkSize);

                // 빈 데이터("00", "000") 건너뛰기
                if (!slot.ContainsAnyExcept('0'))
                    continue;

                _chart.Notes.Add(new BmsNote
                {
                    Measure = measure,
                    LaneId = channel,
                    Position = (double)index / totalChunks,
                    WavKey = InternUpperCode(slot, _internedCodes),
                    Type = NoteType.Normal,
                    BranchId = _branches.Current,
                    SourceLineOrder = lineIndex,
                });
            }
        }
    }
}
