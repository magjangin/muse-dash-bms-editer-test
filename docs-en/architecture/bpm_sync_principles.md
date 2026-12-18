[한국어](../../docs/architecture/bpm_sync_principles.md) · [English](bpm_sync_principles.md) · [日本語](../../docs-ja/architecture/bpm_sync_principles.md) · [简体中文](../../docs-zh-CN/architecture/bpm_sync_principles.md)

> This is a translation of the Korean document.

# Grid & Waveform Synchronization Principles by BPM Setting (BPM & Grid Sync Principles)

This document explains how the audio waveform, measure grid lines, and notes align on screen when you change the BPM or when the BPM or time signature changes mid-song.
The code snippets are taken directly from the actual source code. If the code changes, please update these snippets as well.

---

## 📌 Core Concept

1. **The audio waveform never moves.** The screen length is determined solely by the song duration (in seconds), and the waveform is fixed onto it in seconds.
2. **Grid lines and notes expand and contract according to the BPM.** The rule converting measure positions to seconds lives in a single place (`ChartTimeline`), and the grid, notes, clicks, playback, and keysounds all query it.
3. The base formula is **`time (seconds) = tick × 240 / bpm`** (where `tick = measure + position within measure`; one 4/4 measure = 4 beats = `240 / bpm` seconds).
   Mid-song BPM changes (`#xxx03` · `#xxx08`) and time signature changes (`#xxx02`) are computed by **concatenating this formula piecewise per segment**.

---

## 💻 Detailed Synchronization Mechanism

### 1. Screen Length Depends Only on Song Duration

When an audio track is loaded, the timeline length is calculated solely from the song duration (`DurationSeconds`) and zoom settings. **BPM is not in the formula.**
Therefore, changing the BPM never stretches or shrinks the waveform.

```csharp
// TimelineControlBase.ComputeTimelineLength (called by both the control's GetTimelineHeight and MainWindow)
public static double ComputeTimelineLength(
    double durationSeconds, int measureCount, double rowHeight, double verticalZoom, int beatSplit, int gridMeasure)
{
    var spacingScale = GridSpacingScale(beatSplit, gridMeasure);   // max(1, BeatSplit / GridMeasure)
    if (durationSeconds > 0)
        return Math.Max(1.0, durationSeconds * rowHeight * verticalZoom * spacingScale / 2.0);

    return measureCount * rowHeight * verticalZoom * spacingScale;   // Falls back to measure count when no audio is loaded
}
```

Screen position is always determined as **"what percentage of the entire song is this?"**. In vertical view, 0 seconds is at the bottom, so the ratio is inverted.

```csharp
// TimelineControlBase.ToTimelinePosition
protected double ToTimelinePosition(double ratio, double timelineLength) =>
    IsHorizontalView ? ratio * timelineLength : (1.0 - ratio) * timelineLength;
```

### 2. Measure Position → Seconds: `ChartTimeline`

Within a single segment, the BPM is constant, so time is counted as `beats × 60 / bpm`. The measure length multiplier (`#xxx02`) scales the number of beats.

```csharp
// ChartTimeline.SpanSeconds — time occupied by measureFraction within a measure
var beats = 4.0 * GetMeasureLength(measure) * measureFraction;
return beats * 60.0 / bpm;
```

`SecondsAt(tick)` caches the cumulative time and instantaneous BPM at each measure boundary (`EnsureBoundary`),
and if there are BPM changes inside a measure, it sums segment by segment up to each change point.

```csharp
// ChartTimeline.SecondsAt (summary)
var seconds = _measureStartSeconds[measure];     // Time when this measure starts (sum of prior measures)
var bpm = _bpmAtMeasureStart[measure];           // BPM at the start of this measure
var cursor = 0.0;

foreach (var change in changesInThisMeasure)     // In-measure BPM changes in position order
{
    if (change.Position >= position) break;
    seconds += SpanSeconds(measure, change.Position - cursor, bpm);
    cursor = change.Position;
    bpm = change.Bpm;
}

return seconds + SpanSeconds(measure, position - cursor, bpm);
```

For charts with neither BPM changes nor measure-length changes, since v0.2.1 an **O(1) Fast Path** (`!HasBpmChanges && !HasMeasureLengthChanges`) returns `tick × 240 / bpm` immediately without acquiring a lock or indexing arrays (`ChartTimelineTests`, `AuditV021Tests`). Charts with tempo or meter changes perform a lock-free binary search over an immutable `MeasureCacheSnapshot`, acquiring `_gate` only when cache expansion is needed (v0.2.3).
The reverse direction (`MeasurePositionAt`, seconds → measure position) is used to map a clicked coordinate back to a measure position.

#### Example — BPM 120 → 240 in the middle of measure 2

| tick | Calculation | Time |
|:---:|:---|---:|
| 2.0 | 2 × 240 / 120 | 4.0 s |
| 2.5 | 4.0 + 0.5 × 240 / 120 | 5.0 s |
| 3.0 | 5.0 + 0.5 × 240 / 240 | 5.5 s |
| 4.0 | 5.5 + 1 × 240 / 240 | 6.5 s |

### 3. Grid Lines

One grid cell equals `1 / BeatSplit` of a measure. Each step queries `SecondsAt` for its timestamp and converts it to a screen position.
Higher BPMs map the same step to an earlier timestamp so **the grid becomes denser**, while lower BPMs make it **sparser**.

```csharp
// TimelineControlBase.EnumerateGridLines — when audio is loaded (includes viewport culling + high-BPM loop guard)
var timeline = EffectiveTimeline;
var prevSeconds = -1.0;

for (var index = 0; ; index++)
{
    var measurePosition = (double)index / split;
    if (measurePosition > BmsParser.MaxMeasureNumber + 1)
        yield break;

    var seconds = timeline.SecondsAt(measurePosition);
    if (seconds > DurationSeconds || seconds <= prevSeconds)
        yield break;
    prevSeconds = seconds;

    var position = ToTimelinePosition(seconds / DurationSeconds, timelineLength);
    // Classify measure / beat / sub-beat lines within visibleRange and yield as GridLine
}
```

`NoteGridControl` and `OggWaveformControl` use **the exact same enumeration method**, so the grids on both controls never drift out of sync.
The seconds shown in `#003 (5.7600s)` labels next to measure lines on the waveform also come from this value.

### 4. Notes

Notes also compute their timestamps using **the same function** as the grid. Thus, changing the BPM moves notes together while keeping them locked to their grid lines.

```csharp
// NoteGridControl.TimelineAxis.PositionOf (summary)
if (DurationSeconds > 0 && Bpm > 0)
{
    var seconds = Timeline.SecondsAt(note.Measure + note.Position);
    return ToTimelinePosition(seconds / DurationSeconds, Length, IsHorizontal);
}
```

Hold bodies also compute their head and tail positions **independently** with this function. Linear interpolation in measure units would cause a hold body crossing a BPM change to misalign with its tail note.
During playback, keysounds also query `Timeline.SecondsAt` to find "notes to trigger within the current 16 ms window" (`MainWindowViewModel.PlayNotesInTimeRange`).

### 5. Waveform

For each screen block (2 px), the waveform directly calculates **the time interval covered by that block** and draws the maximum value among the peak buckets overlapping that interval.
Because BPM never enters this calculation, the waveform stays stationary. The bucket-to-time mapping rule lives in one place: `OggPeakLoader.GetBucketRange`.

```csharp
// OggWaveformControl.DrawBlockWaveform (summary)
var startRatio = tPos / timelineLength;
var endRatio = (tPos + blockLength) / timelineLength;
if (!isHorizontal)
    (startRatio, endRatio) = (1.0 - endRatio, 1.0 - startRatio);

startRatio -= offsetRatio;   // Audio offset (see section 6 below)
endRatio -= offsetRatio;

var half = GetDisplayPeak(peaks, startRatio, endRatio) * maxAmplitude;
```

### 6. Audio Offset

The offset shifts **only what comes from the audio** (the waveform and playback cursor) along the timeline. It does not touch the grid, notes, or `ChartTimeline`.

```csharp
// TimelineControlBase
public double AudioRatio(double audioSeconds) =>
    DurationSeconds <= 0 ? 0.0 : (audioSeconds + AudioOffsetSeconds) / DurationSeconds;
```

During playback, keysounds trigger notes in the `audio time + offset` window, so they move together with the shifted waveform.

> [!WARNING]
> The offset is saved as an editor-only line `#BMSEDITER_OFFSET` and **is not read by the game.**
> Notes aligned with a non-zero offset will be out of sync by that amount in-game. See [beat_sync_workflow.md](../guides/beat_sync_workflow.md#1-shifted-by-a-constant-amount-from-start-to-finish) for how to use it properly.

---

## 🔁 What Happens When You Change the BPM

`MainWindowViewModel.OnBpmChanged` handles the update in order:

1. Writes the new value to `Chart.Header.Bpm` and marks the document as modified.
2. Discards the cached timeline (`InvalidateTimeline`). The next caller that queries `Timeline` rebuilds it with the new BPM.
3. Ensures the measure count covers at least what the audio length requires at the new BPM (never shrinks it).
4. Flashes the grid green once (`FlashGridSync`) to indicate it has been redrawn.

Related documents: [grid_specification.md](../specifications/grid_specification.md) (grid subdivision rules) · [beat_sync_workflow.md](../guides/beat_sync_workflow.md) (beat-sync workflow)
