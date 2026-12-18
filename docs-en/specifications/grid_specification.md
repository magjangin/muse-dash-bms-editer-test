[한국어](../../docs/specifications/grid_specification.md) · [English](grid_specification.md) · [日本語](../../docs-ja/specifications/grid_specification.md) · [简体中文](../../docs-zh-CN/specifications/grid_specification.md)

> This is a translation of the Korean document.

# Grid Split Specification

This document defines how a measure is divided into cells, how those cells are drawn, and which cell a clicked position snaps to.
The code snippets are taken directly from the actual source code. If the code changes, please update these snippets as well.

---

## 📌 Basic Requirement: 16 Cells per Measure

When you launch the editor or select **New**, each measure is divided into **16 cells (16th-note resolution)**.

* **Definition**: Divides one 4/4 measure into 16 equal parts. In the right panel this is shown as `Beat 16 / Measure 4`.
* **Purpose**: Ensures notes snap accurately to the most common 16-beat grid.
* For tuplets, either change the beat count such as `12/4` · `24/4`, or turn off **Snap to grid** and place them freely.

| Setting | ViewModel Property | Default | Range |
|:---|:---|:---:|:---:|
| Beat (cells per measure) | `BeatSplit` | 16 | 1 – 192 |
| Measure (beats per measure) | `GridMeasure` | 4 | 1 – 48 |
| Vertical Zoom | `VerticalZoom` | 10 | 1 – 32 |
| Grid Horizontal Zoom (lane width) | `HorizontalZoom` | 2 | 0.25 – 4 |
| Snap to Grid | `SnapToGrid` | On | — |

---

## 💻 Core Code Snippets

### 1. Default Definitions

Control-side defaults live in styled properties on `TimelineControlBase`, while document-side defaults live in the ViewModel.
Creating a new chart explicitly resets both values.

```csharp
// muse dash bms editer/Views/Controls/TimelineControlBase.cs
public static readonly StyledProperty<int> BeatSplitProperty =
    AvaloniaProperty.Register<TimelineControlBase, int>(nameof(BeatSplit), 16);

public static readonly StyledProperty<int> GridMeasureProperty =
    AvaloniaProperty.Register<TimelineControlBase, int>(nameof(GridMeasure), 4);

// muse dash bms editer/ViewModels/MainWindowViewModel.FileIO.cs — NewFileAsync
// A new chart starts with the specification default of a 16-split grid.
BeatSplit = 16;
GridMeasure = 4;
```

### 2. Three Kinds of Grid Lines

| Kind | Condition | Pen Used |
|:---|:---|:---|
| Measure line | Cell index is a multiple of `BeatSplit` | Thick white line |
| Beat line | `BeatSplit` is divisible by `GridMeasure`, and cell index is a multiple of `BeatSplit / GridMeasure` | Light gray |
| Sub-beat line | Everything else | Dark gray |

```csharp
// muse dash bms editer/Views/Controls/TimelineControlBase.cs
private GridLineKind ClassifyGridLine(int index, int split) =>
    Mod(index, split) == 0
        ? GridLineKind.Measure
        : IsMeasureBeatLine(index, split, GridMeasure)
            ? GridLineKind.Beat
            : GridLineKind.SubBeat;

protected static bool IsMeasureBeatLine(int index, int split, int gridMeasure)
{
    if (gridMeasure <= 0 || split < gridMeasure || split % gridMeasure != 0)
        return false;

    return Mod(index, split / gridMeasure) == 0;
}
```

Example: `16/4` draws a beat line every 4 cells, `12/4` every 3 cells, and `10/4` is not evenly divisible so it draws only measure lines and sub-beat lines without beat lines.

### 3. Enumerating Grid Lines — In One Place Only

`TimelineControlBase.EnumerateGridLines` is the single place that computes grid-line positions. Both the grid (`NoteGridControl`) and the waveform (`OggWaveformControl`) share it.

```csharp
// muse dash bms editer/Views/Controls/TimelineControlBase.cs
protected IEnumerable<GridLine> EnumerateGridLines(double timelineLength, TimelineRange range)
{
    var split = Math.Max(1, BeatSplit);

    // When background audio is present, the whole view represents song duration, so binary-search and scan only the visible time range.
    if (DurationSeconds > 0 && Bpm > 0)
    {
        var timeline = EffectiveTimeline;
        var prevSeconds = -1.0;

        for (var index = startIndex; ; index++)
        {
            var measurePosition = (double)index / split;
            if (measurePosition > BmsParser.MaxMeasureNumber + 1)
                yield break;

            var seconds = timeline.SecondsAt(measurePosition);
            if (seconds > DurationSeconds || seconds <= prevSeconds)
                yield break;
            prevSeconds = seconds;

            var position = ToTimelinePosition(seconds / DurationSeconds, timelineLength);
            if (!range.Contains(position))
                continue;

            yield return new GridLine(position, ClassifyGridLine(index, split), index / split, seconds);
        }
    }
    else
    {
        // Without audio, measure height directly defines screen height.
        var rowHeight = RowHeight * VerticalZoom * GetGridSpacingScale();

        for (var measure = startMeasure; measure <= endMeasure; measure++)
        {
            for (var beat = 0; beat < split; beat++)
            {
                var measurePosition = measure + (beat / (double)split);
                var offset = measurePosition * rowHeight;
                var position = IsHorizontalView ? offset : timelineLength - offset;
                // ... check range and yield as GridLine
            }
        }
    }
}
```

* **With audio**: Queries `ChartTimeline.SecondsAt` for each cell's timestamp. Even with BPM changes or time signature changes, the grid stays aligned with the audio. → [bpm_sync_principles.md](../architecture/bpm_sync_principles.md)
* **Without audio**: Draws every measure at the same height, based on measure count rather than seconds.

The renderer simply draws each returned line with the pen for its kind:

```csharp
// muse dash bms editer/Views/Controls/NoteGridControl.cs — Render
foreach (var line in EnumerateGridLines(timelineLength, range))
{
    var pen = line.Kind switch
    {
        GridLineKind.Measure => MeasurePen,
        GridLineKind.Beat => BeatPen,
        _ => SubBeatPen,
    };

    if (isHorizontal)
        context.DrawLine(pen, new Point(line.Position, 0), new Point(line.Position, totalHeight));
    else
        context.DrawLine(pen, new Point(0, line.Position), new Point(totalWidth, line.Position));
}
```

### 4. Snapping Clicked Positions to Cells (Snap)

The clicked coordinate is first converted back to a **measure position (tick)**, and if Snap to Grid is enabled, rounded to the nearest cell.
Because it uses the same timeline axis (`MeasurePositionAt`) as rendering, clicks snap accurately to the visible cells even across BPM-change segments.

```csharp
// muse dash bms editer/Views/Controls/NoteGridControl.cs — OnPointerPressed
var ratio = Math.Clamp(IsHorizontalView ? (tPos / timelineLength) : (1.0 - (tPos / timelineLength)), 0.0, 1.0);

var clickedMeasurePosition = DurationSeconds > 0
    ? EffectiveTimeline.MeasurePositionAt(ratio * DurationSeconds)
    : ratio * MeasureCount;

if (SnapToGrid)
{
    var totalStepIndex = (int)Math.Round(clickedMeasurePosition * split);

    // Clamp so even clicking the very end places the note in the last valid cell.
    totalStepIndex = Math.Clamp(totalStepIndex, 0, (MeasureCount * split) - 1);

    measure = totalStepIndex / split;
    position = (double)(totalStepIndex % split) / split;
}
else
{
    // With snap off, use the exact clicked position—useful for tuplets that cannot be expressed on the current grid.
    var clamped = Math.Clamp(clickedMeasurePosition, 0, Math.Max(0, MeasureCount - 1e-4));
    measure = (int)Math.Floor(clamped);
    position = clamped - measure;
}
```

* **Left-click**: Places a note with the selected keysound at that position (if a note is already there, updates its keysound only).
* **Right-click**: Deletes **the closest note within half a grid cell** on that lane (`MainWindowViewModel.RemoveNote`).
* **Moving with arrow keys**: Shifts by **one grid step along the timeline without re-snapping to the grid**. Tuplets placed in 12-split stay intact even when nudged in 16-split.

---

## 🔍 Zoom Scaling

Timeline length is determined by a single formula: `TimelineControlBase.ComputeTimelineLength`. Each control's `GetTimelineHeight` passes its own properties to this method.

```csharp
// muse dash bms editer/Views/Controls/TimelineControlBase.cs
public static double ComputeTimelineLength(
    double durationSeconds, int measureCount, double rowHeight, double verticalZoom, int beatSplit, int gridMeasure)
{
    var spacingScale = GridSpacingScale(beatSplit, gridMeasure);
    if (durationSeconds > 0)
        return Math.Max(1.0, durationSeconds * rowHeight * verticalZoom * spacingScale / 2.0);

    return measureCount * rowHeight * verticalZoom * spacingScale;
}

public static double GridSpacingScale(int beatSplit, int gridMeasure) =>
    Math.Max(1.0, beatSplit / (double)Math.Max(1, gridMeasure));
```

Because `BeatSplit / GridMeasure` is multiplied in, **increasing the beat subdivision also lengthens the timeline so cell spacing stays constant.**
At the default settings (`RowHeight 16`, vertical zoom `10`, `16/4`), the spacing of a single cell is:

| Condition | Cell Spacing | At Default Settings |
|:---|:---|:---|
| With audio | `480 × VerticalZoom ÷ BPM` px (independent of split) | BPM 120 → **40 px**, BPM 200 → **24 px** |
| Without audio | `RowHeight × VerticalZoom ÷ GridMeasure` px | **40 px** (independent of BPM) |

* **Vertical zoom** changes only the timeline length. Waveform amplitude is handled separately by **waveform horizontal zoom**.
* **Grid horizontal zoom** changes only lane width (`40 × HorizontalZoom` px).
* The formula computing timeline length exists solely in `TimelineControlBase.ComputeTimelineLength`. Both the grid/waveform controls and `MainWindow.GetTimelineLength` (for scroll following and middle-button scrubbing) call this method.

Related documents: [bpm_sync_principles.md](../architecture/bpm_sync_principles.md) (measure ↔ seconds conversion) · [note_circle_icon.md](../plans/note_circle_icon.md) (cell spacing and note size)
