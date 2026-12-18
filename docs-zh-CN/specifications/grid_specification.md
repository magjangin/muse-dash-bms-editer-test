[한국어](../../docs/specifications/grid_specification.md) · [English](../../docs-en/specifications/grid_specification.md) · [日本語](../../docs-ja/specifications/grid_specification.md) · [简体中文](grid_specification.md)

> 本文档为韩语原版的翻译。

# 网格划分规范书 (Grid Split Specification)

本文档定义一小节 (Measure) 内划分多少格、如何绘制这些网格线，以及点击位置吸附到哪一格的规则。
代码片段摘自实际源码。若代码发生改动，请一并更新这些片段。

---

## 📌 基本要求：每小节 16 格

首次启动编辑器或执行**新建**时，一个小节划分为 **16 格（16 分音符单位）**。

* **定义**：将 4/4 拍的一小节 16 等分。右侧面板显示为 `拍分 16 / 小节 4`。
* **目的**：使音符能够精确对齐最常见的 16 分音符网格。
* 连音可通过修改拍分数（如 `12/4` · `24/4`），或关闭**吸附到网格**后自由放置。

| 设置 | 视图模型属性 | 默认值 | 范围 |
|:---|:---|:---:|:---:|
| 拍分（一小节的格数） | `BeatSplit` | 16 | 1 ~ 192 |
| 小节（拍数） | `GridMeasure` | 4 | 1 ~ 48 |
| 纵向缩放 | `VerticalZoom` | 10 | 1 ~ 32 |
| 网格横向缩放（轨道宽度） | `HorizontalZoom` | 2 | 0.25 ~ 4 |
| 吸附到网格 | `SnapToGrid` | 开启 | — |

---

## 💻 核心代码 (Core Code Snippets)

### 1. 默认值定义

控件侧默认值位于 `TimelineControlBase` 的样式属性中，文档侧默认值位于视图模型中。
新建谱面会显式重置这两个值。

```csharp
// muse dash bms editer/Views/Controls/TimelineControlBase.cs
public static readonly StyledProperty<int> BeatSplitProperty =
    AvaloniaProperty.Register<TimelineControlBase, int>(nameof(BeatSplit), 16);

public static readonly StyledProperty<int> GridMeasureProperty =
    AvaloniaProperty.Register<TimelineControlBase, int>(nameof(GridMeasure), 4);

// muse dash bms editer/ViewModels/MainWindowViewModel.FileIO.cs — NewFileAsync
// 新谱面以规范基准值 16 等分网格开始。
BeatSplit = 16;
GridMeasure = 4;
```

### 2. 三种网格线

| 类型 | 条件 | 绘制画笔 |
|:---|:---|:---|
| 小节线 | 格序号是 `BeatSplit` 的倍数 | 白色粗线 |
| 拍线 | `BeatSplit` 能被 `GridMeasure` 整除，且格序号是 `BeatSplit / GridMeasure` 的倍数 | 浅灰色 |
| 辅助线 | 其余情况 | 深灰色 |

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

示例：`16/4` 每 4 格画一条拍线，`12/4` 每 3 格画一条拍线，`10/4` 无法整除，因此没有拍线，只画小节线和辅助线。

### 3. 网格线枚举 — 仅在一处实现

计算网格线位置的地方只有 `TimelineControlBase.EnumerateGridLines` 一处，网格 (`NoteGridControl`) 与波形 (`OggWaveformControl`) 共用。

```csharp
// muse dash bms editer/Views/Controls/TimelineControlBase.cs
protected IEnumerable<GridLine> EnumerateGridLines(double timelineLength, TimelineRange range)
{
    var split = Math.Max(1, BeatSplit);

    // 若存在背景音频，画面全长代表曲目时长，因此仅二分查找并扫描可见时间范围。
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
        // 无音频时，小节高度即画面高度。
        var rowHeight = RowHeight * VerticalZoom * GetGridSpacingScale();

        for (var measure = startMeasure; measure <= endMeasure; measure++)
        {
            for (var beat = 0; beat < split; beat++)
            {
                var measurePosition = measure + (beat / (double)split);
                var offset = measurePosition * rowHeight;
                var position = IsHorizontalView ? offset : timelineLength - offset;
                // ... 范围检查后产出 GridLine
            }
        }
    }
}
```

* **有音频时**：向 `ChartTimeline.SecondsAt` 查询每个格子的时间。即使存在 BPM 变化或变拍，网格也与声音对齐。→ [bpm_sync_principles.md](../architecture/bpm_sync_principles.md)
* **无音频时**：所有小节按相同高度绘制，以小节数而非时间为基准。

绘制端只需按线型选择对应画笔绘制即可：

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

### 4. 点击位置吸附到格 (Snap)

先将点击位置换算回**小节位置 (tick)**，若开启了吸附到网格，则四舍五入到最近的格子。
由于使用了与绘制端相同的时间轴 (`MeasurePositionAt`)，即使在 BPM 变化区间内也能准确吸附到可见的格子上。

```csharp
// muse dash bms editer/Views/Controls/NoteGridControl.cs — OnPointerPressed
var ratio = Math.Clamp(IsHorizontalView ? (tPos / timelineLength) : (1.0 - (tPos / timelineLength)), 0.0, 1.0);

var clickedMeasurePosition = DurationSeconds > 0
    ? EffectiveTimeline.MeasurePositionAt(ratio * DurationSeconds)
    : ratio * MeasureCount;

if (SnapToGrid)
{
    var totalStepIndex = (int)Math.Round(clickedMeasurePosition * split);

    // 即使点击最末端，也将其拉回最后一格以便放置。
    totalStepIndex = Math.Clamp(totalStepIndex, 0, (MeasureCount * split) - 1);

    measure = totalStepIndex / split;
    position = (double)(totalStepIndex % split) / split;
}
else
{
    // 关闭吸附时保持原点击位置，用于放置网格无法表示的连音等位置。
    var clamped = Math.Clamp(clickedMeasurePosition, 0, Math.Max(0, MeasureCount - 1e-4));
    measure = (int)Math.Floor(clamped);
    position = clamped - measure;
}
```

* **左键点击**：在该位置放置所选键音的音符（若同位置已有音符，则仅更改其键音）。
* **右键点击**：删除该轨道上**半个网格步长内最近的一个音符**（`MainWindowViewModel.RemoveNote`）。
* **方向键移动**：沿时间轴**移动一格的距离，而不会重新吸附到网格**。在 12 等分下放置的连音，即使在 16 等分下移动也能保持连音位置。

---

## 🔍 缩放比例

时间轴长度由单一公式 `TimelineControlBase.ComputeTimelineLength` 决定。控件的 `GetTimelineHeight` 会传入自身属性调用此函数。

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

由于乘上了 `BeatSplit / GridMeasure`，**增大拍分数时时间轴也会同步拉长，从而保持单格间距不变。**
在默认值（`RowHeight 16`、纵向缩放 10、`16/4`）下，单格间距如下：

| 情况 | 格间距 | 默认值下 |
|:---|:---|:---|
| 有音频时 | `480 × 纵向缩放 ÷ BPM` px（与分割数无关） | BPM 120 → **40px**，BPM 200 → **24px** |
| 无音频时 | `RowHeight × 纵向缩放 ÷ GridMeasure` px | **40px**（与 BPM 无关） |

* **纵向缩放**仅改变时间轴长度。波形振幅由**波形横向缩放**单独控制。
* **网格横向缩放**仅改变轨道宽度（`40 × 横向缩放` px）。
* 计算时间轴长度的公式仅存在于 `TimelineControlBase.ComputeTimelineLength` 这一处。网格/波形控件与 `MainWindow.GetTimelineLength`（用于滚动跟随与中键拖动）均调用此函数。

相关文档：[bpm_sync_principles.md](../architecture/bpm_sync_principles.md)（小节 ↔ 秒换算） · [note_circle_icon.md](../plans/note_circle_icon.md)（格间距与音符尺寸）
