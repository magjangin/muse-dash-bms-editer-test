[한국어](../../docs/architecture/bpm_sync_principles.md) · [English](../../docs-en/architecture/bpm_sync_principles.md) · [日本語](../../docs-ja/architecture/bpm_sync_principles.md) · [简体中文](bpm_sync_principles.md)

> 本文档为韩语原版的翻译。

# 根据 BPM 设置进行网格与波形同步的原理 (BPM & Grid Sync Principles)

本文档说明在修改 BPM 或曲目中途发生 BPM、节拍变化时，音频波形、小节网格线与音符如何在画面上保持同步对齐。
代码片段摘自实际源码。若代码发生改动，请一并更新这些片段。

---

## 📌 核心概念 (Core Concept)

1. **音频波形不会移动。** 画面长度仅由曲目时长（秒）决定，波形按秒固定在其上。
2. **网格线和音符会随 BPM 伸缩。** 将小节位置换算为秒的规则仅存在于 `ChartTimeline` 这一处，网格、音符、点击、播放与键音全部向它查询。
3. 基本公式为 **`时间(秒) = tick × 240 / bpm`**（tick = 小节 + 小节内位置，4/4 拍一小节 = 4 拍 = 240/bpm 秒）。
   曲目中途的 BPM 变化（`#xxx03` · `#xxx08`）与变拍（`#xxx02`）通过将此公式**按区间分段拼接**进行计算。

---

## 💻 详细联动机制

### 1. 画面长度仅由曲目时长决定

存在音频时，时间轴长度仅根据曲目时长（`DurationSeconds`）与缩放设置计算。**公式中没有 BPM。**
因此即使更改 BPM，波形也不会拉伸或缩短。

```csharp
// TimelineControlBase.ComputeTimelineLength (控件的 GetTimelineHeight 与 MainWindow 共同调用)
public static double ComputeTimelineLength(
    double durationSeconds, int measureCount, double rowHeight, double verticalZoom, int beatSplit, int gridMeasure)
{
    var spacingScale = GridSpacingScale(beatSplit, gridMeasure);   // max(1, BeatSplit / GridMeasure)
    if (durationSeconds > 0)
        return Math.Max(1.0, durationSeconds * rowHeight * verticalZoom * spacingScale / 2.0);

    return measureCount * rowHeight * verticalZoom * spacingScale;   // 无音频时以小节数为基准
}
```

画面位置始终按 **“占整首曲目的百分之多少”** 来确定。纵向视图中底部为 0 秒，因此会将比例反转。

```csharp
// TimelineControlBase.ToTimelinePosition
protected double ToTimelinePosition(double ratio, double timelineLength) =>
    IsHorizontalView ? ratio * timelineLength : (1.0 - ratio) * timelineLength;
```

### 2. 小节位置 → 秒：`ChartTimeline`

同一区间内 BPM 恒定，因此按 `拍数 × 60 / bpm` 计算。小节长度倍率（`#xxx02`）会增减拍数。

```csharp
// ChartTimeline.SpanSeconds — 小节内 measureFraction 所占用的时间
var beats = 4.0 * GetMeasureLength(measure) * measureFraction;
return beats * 60.0 / bpm;
```

`SecondsAt(tick)` 会在每个小节边界缓存累计时间及该时刻的 BPM（`EnsureBoundary`），
若小节内存在 BPM 变化，则分段累加至各个变化点。

```csharp
// ChartTimeline.SecondsAt (摘要)
var seconds = _measureStartSeconds[measure];     // 本小节开始的时间 (前面各小节之和)
var bpm = _bpmAtMeasureStart[measure];           // 本小节开始时的 BPM
var cursor = 0.0;

foreach (var change in changesInThisMeasure)     // 按位置顺序遍历小节内的 BPM 变化
{
    if (change.Position >= position) break;
    seconds += SpanSeconds(measure, change.Position - cursor, bpm);
    cursor = change.Position;
    bpm = change.Bpm;
}

return seconds + SpanSeconds(measure, position - cursor, bpm);
```

对于既无 BPM 变化也无小节长度变化的谱面，自 v0.2.1 起通过 **O(1) 快速路径**（`!HasBpmChanges && !HasMeasureLengthChanges`）直接返回 `tick × 240 / bpm`，无需获取锁或查询数组（`ChartTimelineTests`、`AuditV021Tests`）。包含变速或变拍的谱面会对不可变 `MeasureCacheSnapshot` 进行无锁二分查找，仅在需要扩展缓存时才获取 `_gate` 更新（v0.2.3）。
反方向（`MeasurePositionAt`，秒 → 小节位置）用于将点击的位置换算回小节坐标。

#### 示例 — 第 2 小节正中间 BPM 120 → 240

| tick | 计算 | 时间 |
|:---:|:---|---:|
| 2.0 | 2 × 240 / 120 | 4.0 s |
| 2.5 | 4.0 + 0.5 × 240 / 120 | 5.0 s |
| 3.0 | 5.0 + 0.5 × 240 / 240 | 5.5 s |
| 4.0 | 5.5 + 1 × 240 / 240 | 6.5 s |

### 3. 网格线

每个网格步长为 `1 / BeatSplit` 小节。每格通过 `SecondsAt` 求出时间并换算为画面位置。
BPM 越高，相同格数对应的时间越早，**网格就会变密**；BPM 越低则**变疏**。

```csharp
// TimelineControlBase.EnumerateGridLines — 有音频时 (含视口裁剪 + 高 BPM 循环保护)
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
    // 筛选 visibleRange 内的小节线 / 拍线 / 辅助线并产出 GridLine
}
```

`NoteGridControl` 与 `OggWaveformControl` 使用**同一个枚举函数**，因此两个控件的网格绝不会错位。
波形侧小节线旁的 `#003 (5.7600s)` 标签秒数也来自这里。

### 4. 音符

音符也使用与网格**相同的函数**计算时间。因此修改 BPM 时，音符会贴在各自的网格线上一起移动。

```csharp
// NoteGridControl.TimelineAxis.PositionOf (摘要)
if (DurationSeconds > 0 && Bpm > 0)
{
    var seconds = Timeline.SecondsAt(note.Measure + note.Position);
    return ToTimelinePosition(seconds / DurationSeconds, Length, IsHorizontal);
}
```

长按条身也会使用此函数**分别**计算头部和尾部位置。若按小节单位线性插值，跨越 BPM 变化区间的条身末端就会与尾部音符错开。
播放期间的键音同样通过 `Timeline.SecondsAt` 查找“当前这 16ms 内需要触发的音符”（`MainWindowViewModel.PlayNotesInTimeRange`）。

### 5. 波形

波形针对屏幕上的每一格（2px）直接计算**该格覆盖的时间区间**，并绘制落入该区间的峰值桶中的最大值。
由于计算过程中不涉及 BPM，因此波形会留在原位。桶与时间的对应规则集中在一处：`OggPeakLoader.GetBucketRange`。

```csharp
// OggWaveformControl.DrawBlockWaveform (摘要)
var startRatio = tPos / timelineLength;
var endRatio = (tPos + blockLength) / timelineLength;
if (!isHorizontal)
    (startRatio, endRatio) = (1.0 - endRatio, 1.0 - startRatio);

startRatio -= offsetRatio;   // 音频偏移 (见下文 6)
endRatio -= offsetRatio;

var half = GetDisplayPeak(peaks, startRatio, endRatio) * maxAmplitude;
```

### 6. 音频偏移

偏移是在时间轴上**仅平移来自音频的部分**（波形与播放光标）的值，不会触碰网格、音符或 `ChartTimeline`。

```csharp
// TimelineControlBase
public double AudioRatio(double audioSeconds) =>
    DurationSeconds <= 0 ? 0.0 : (audioSeconds + AudioOffsetSeconds) / DurationSeconds;
```

播放期间的键音会触发 `音频时间 + 偏移` 区间内的音符，因此会与偏移后的波形一起移动。

> [!WARNING]
> 偏移会以 `#BMSEDITER_OFFSET` 这条编辑器专用行保存，**游戏不会读取它。**
> 带着偏移对齐的音符在游戏中会按该偏移量错位。正确用法请参阅 [beat_sync_workflow.md](../guides/beat_sync_workflow.md#1-从头到尾偏移了固定量)。

---

## 🔁 更改 BPM 时会发生什么

`MainWindowViewModel.OnBpmChanged` 会按顺序执行以下操作：

1. 写入 `Chart.Header.Bpm` 并标记文档已修改。
2. 丢弃时间轴缓存（`InvalidateTimeline`）。下次有代码查询 `Timeline` 时，会按新 BPM 重新生成。
3. 确保小节数至少覆盖新 BPM 下音频时长所需的长度（不会缩减）。
4. 网格闪烁一次绿色（`FlashGridSync`），表示已完成重绘。

相关文档：[grid_specification.md](../specifications/grid_specification.md)（网格划分规则） · [beat_sync_workflow.md](../guides/beat_sync_workflow.md)（对齐节拍作业顺序）
