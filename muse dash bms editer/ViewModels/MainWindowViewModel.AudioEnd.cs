using bms_editer.Models;

namespace bms_editer.ViewModels;

// 음원이 끝난 뒤에 놓인 노트를 알린다.
//
// 음원이 있으면 격자의 길이가 곧 곡 길이라, 그 뒤의 노트는 화면에도 안 보이고 재생에서도 안 울린다.
// 그런데 파일에는 그대로 남아서 통계의 노트 수와 검색·삭제에는 잡힌다. 다른 곡의 음원을 잘못 물렸을 때도
// 똑같이 조용히 잘려 보였다. 격자를 늘려 보여 주는 대신, 몇 개가 어디부터 있는지를 상태 표시줄에 적는다.
// (노트를 둘 자리는 곡 안이므로 격자 길이의 기준을 음원에서 떼면 스크럽·파형·스크롤이 전부 같이 바뀌어야 한다)
public sealed partial class MainWindowViewModel
{
    // 없으면 null. 상태 표시줄이 이 값이 있을 때만 칸을 보인다.
    public string? NotesPastAudioText { get; private set; }

    public bool HasNotesPastAudio => NotesPastAudioText is not null;

    partial void OnOggDurationSecondsChanged(double value) => UpdateNotesPastAudio();

    private void UpdateNotesPastAudio()
    {
        var text = BuildNotesPastAudioText();
        if (text == NotesPastAudioText)
            return;

        NotesPastAudioText = text;
        OnPropertyChanged(nameof(NotesPastAudioText));
        OnPropertyChanged(nameof(HasNotesPastAudio));
    }

    private string? BuildNotesPastAudioText()
    {
        if (OggDurationSeconds <= 0 || Chart.Notes.Count == 0)
            return null;

        // 노트마다 시각을 구하지 않고, 곡 끝을 마디 위치로 한 번만 옮겨 견준다. 편집할 때마다 불리는 자리다.
        var end = Timeline.MeasurePositionAt(OggDurationSeconds) + PositionEpsilon;
        var count = 0;
        BmsNote? first = null;

        foreach (var note in Chart.Notes)
        {
            if (note.Measure + note.Position <= end)
                continue;

            count++;
            if (first is null || note.Measure < first.Measure)
                first = note;
        }

        return first is null ? null : $"⚠ 음원 끝 뒤 노트 {count}개 ({first.Measure}마디부터)";
    }
}
