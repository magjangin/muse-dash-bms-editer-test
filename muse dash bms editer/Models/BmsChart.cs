using System.Collections.Generic;

namespace bms_editer.Models;

public sealed class BmsChart
{
    public BmsHeader Header { get; } = new();

    public IReadOnlyList<LaneDefinition> Lanes { get; set; } = LaneDefinition.CreateDefault();

    // 마디 인덱스 -> 박자 배율 (#xxx02, 기본값 1.0 = 4/4)
    public Dictionary<int, double> MeasureLengths { get; } = new();

    // #BPMxx 확장 BPM 표. 채널 08 이 이 번호를 가리킨다.
    public Dictionary<string, double> BpmTable { get; } = new(System.StringComparer.OrdinalIgnoreCase);

    // 곡 도중의 BPM 변화 (#xxx03 · #xxx08). 파일에 있던 순서와 무관하게 시각 순으로 쓴다.
    public List<BpmChange> BpmChanges { get; } = new();

    public List<BmsNote> Notes { get; } = new();

    // 편집 대상이 아닌 원본 줄(BGM·BPM 변화·BGA·2P 채널·확장 헤더 등).
    // 저장할 때 그대로 다시 내보내야 하므로 파일에 있던 순서대로 담는다.
    public List<BmsRawLine> PreservedLines { get; } = new();

    public Dictionary<string, string> WavTable { get; } = new(System.StringComparer.OrdinalIgnoreCase);

    public int MeasureCount { get; set; } = 32;

    // 원본 파일의 줄바꿈 방식(\r\n 또는 \n). 저장할 때 그대로 되돌려 쓴다.
    public string NewLine { get; set; } = "\r\n";

    // #RANDOM·#IF·#SWITCH 처럼 갈래를 나누는 줄이 파일에 있었는지.
    //
    // 저장은 된다. 노트와 보존줄이 어느 갈래에 속하는지(BranchId)를 들고 있고, BmsWriter 가
    // 조건 블록을 원래 순서대로 묶어 내보낸다. 다만 어느 갈래를 볼지 고르는 화면은 없어서
    // 갈래들이 한 화면에 겹쳐 보인다. 건반 BMS 가져오기는 이 표시를 보고 거절한다.
    public bool HasConditionalBlocks { get; set; }

    public double GetMeasureLength(int measure) =>
        MeasureLengths.TryGetValue(measure, out var length) ? length : 1.0;

    // 읽어들인 차트의 내용을 이 인스턴스로 옮긴다.
    //
    // Chart 는 뷰에 바인딩돼 있어 통째로 갈아끼울 수 없고, 그렇다고 부르는 쪽에서
    // 컬렉션을 하나씩 옮기면 새 컬렉션이 생길 때마다 빠뜨리기 쉽다. 실제로
    // MeasureLengths 가 그렇게 빠져 있었다. 옮기는 자리를 여기 하나로 모은다.
    // includeNotes 가 false 면 노트는 비워 둔다. 되돌리기 스냅샷처럼 노트를 따로 담는 쪽이
    // 전부 복제했다가 곧바로 버리지 않게 하려는 것이다.
    public void ReplaceContentWith(BmsChart source, bool includeNotes = true)
    {
        Header.CopyFrom(source.Header);
        Lanes = source.Lanes;
        MeasureCount = source.MeasureCount;
        NewLine = source.NewLine;
        HasConditionalBlocks = source.HasConditionalBlocks;

        Notes.Clear();
        if (includeNotes)
        {
            Notes.EnsureCapacity(source.Notes.Count);
            foreach (var note in source.Notes)
                Notes.Add(note.Clone());
        }

        PreservedLines.Clear();
        PreservedLines.EnsureCapacity(source.PreservedLines.Count);
        PreservedLines.AddRange(source.PreservedLines);

        BpmChanges.Clear();
        BpmChanges.EnsureCapacity(source.BpmChanges.Count);
        BpmChanges.AddRange(source.BpmChanges);

        CopyInto(source.MeasureLengths, MeasureLengths);
        CopyInto(source.WavTable, WavTable);
        CopyInto(source.BpmTable, BpmTable);
    }

    // 새로 만들기처럼 문서를 비울 때. ReplaceContentWith 와 같은 자리에 두어
    // 컬렉션이 늘어나면 양쪽을 같이 고치게 한다.
    public void Clear() => ReplaceContentWith(new BmsChart());

    private static void CopyInto<TKey, TValue>(Dictionary<TKey, TValue> source, Dictionary<TKey, TValue> target)
        where TKey : notnull
    {
        target.Clear();
        target.EnsureCapacity(source.Count);
        foreach (var (key, value) in source)
            target[key] = value;
    }
}
