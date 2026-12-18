[한국어](../../docs/architecture/bpm_sync_principles.md) · [English](../../docs-en/architecture/bpm_sync_principles.md) · [日本語](bpm_sync_principles.md) · [简体中文](../../docs-zh-CN/architecture/bpm_sync_principles.md)

> このドキュメントは韓国語版の翻訳です。

# BPM 設定によるグリッド・波形同期の原理 (BPM & Grid Sync Principles)

このドキュメントは、BPM を変更したり曲の途中で BPM や拍子が変わったりするとき、オーディオ波形と小節グリッド線・ノーツが画面上でどのように噛み合うかを説明します。
コード片は実際のコードから抜き出したものです。コードが変わったら、このコード片も合わせて更新してください。

---

## 📌 核心要約 (Core Concept)

1. **オーディオ波形は動きません。** 画面の長さは曲の長さ（秒）だけで決まり、波形はその上に秒単位で固定されます。
2. **グリッド線とノーツは BPM に応じて伸縮します。** 小節位置を秒に変換するルールは `ChartTimeline` の 1 か所だけにあり、グリッド・ノーツ・クリック・再生・キー音がすべてそこに問い合わせます。
3. 基本式は **`時刻(秒) = tick × 240 / bpm`** です（tick = 小節 + 小節内位置、4/4 の 1 小節 = 4 拍 = 240/bpm 秒）。
   曲途中の BPM 変化（`#xxx03`・`#xxx08`）や拍子変更（`#xxx02`）は、この式を **区間ごとにつなぎ合わせて** 計算します。

---

## 💻 詳細な連動メカニズム

### 1. 画面の長さは曲の長さだけで決まる

音源がある場合、タイムラインの長さは曲の長さ（`DurationSeconds`）とズーム設定だけで計算します。**式に BPM は含まれません。**
そのため、BPM を変えても波形が伸び縮みすることはありません。

```csharp
// TimelineControlBase.ComputeTimelineLength (コントロールの GetTimelineHeight と MainWindow が共通で呼ぶ)
public static double ComputeTimelineLength(
    double durationSeconds, int measureCount, double rowHeight, double verticalZoom, int beatSplit, int gridMeasure)
{
    var spacingScale = GridSpacingScale(beatSplit, gridMeasure);   // max(1, BeatSplit / GridMeasure)
    if (durationSeconds > 0)
        return Math.Max(1.0, durationSeconds * rowHeight * verticalZoom * spacingScale / 2.0);

    return measureCount * rowHeight * verticalZoom * spacingScale;   // 音源がないときは小節数基準
}
```

画面上の位置は常に **「曲全体のうち何 % か」** で決まります。縦表示では下が 0 秒なので比率を反転させます。

```csharp
// TimelineControlBase.ToTimelinePosition
protected double ToTimelinePosition(double ratio, double timelineLength) =>
    IsHorizontalView ? ratio * timelineLength : (1.0 - ratio) * timelineLength;
```

### 2. 小節位置 → 秒: `ChartTimeline`

1 つの区間内では BPM が一定なので、`拍数 × 60 / bpm` で数えます。小節長倍率（`#xxx02`）が拍数を増減させます。

```csharp
// ChartTimeline.SpanSeconds — 小節内で measureFraction が占める時間
var beats = 4.0 * GetMeasureLength(measure) * measureFraction;
return beats * 60.0 / bpm;
```

`SecondsAt(tick)` は小節境界ごとに累積時刻とその瞬間の BPM を記録しておき（`EnsureBoundary`）、
小節内に BPM 変化があれば変化地点まで区切って加算します。

```csharp
// ChartTimeline.SecondsAt (要約)
var seconds = _measureStartSeconds[measure];     // この小節が始まる時刻 (前の小節までの合計)
var bpm = _bpmAtMeasureStart[measure];           // この小節が始まるときの BPM
var cursor = 0.0;

foreach (var change in changesInThisMeasure)     // 小節内の BPM 変化を位置順に
{
    if (change.Position >= position) break;
    seconds += SpanSeconds(measure, change.Position - cursor, bpm);
    cursor = change.Position;
    bpm = change.Bpm;
}

return seconds + SpanSeconds(measure, position - cursor, bpm);
```

BPM 変化も小節長変化もない譜面では、v0.2.1 から **O(1) Fast Path**（`!HasBpmChanges && !HasMeasureLengthChanges`）によりロック取得や配列参照なしで `tick × 240 / bpm` を即座に返します（`ChartTimelineTests`、`AuditV021Tests`）。変速や変拍子のある譜面は、不変な `MeasureCacheSnapshot` をロックなしで二分探索し、キャッシュ拡張が必要なときだけ `_gate` を取得して更新します（v0.2.3）。
逆方向（`MeasurePositionAt`、秒 → 小節位置）はクリックした位置を小節へ戻すときに使います。

#### 例 — 小節 2 の真ん中で BPM 120 → 240

| tick | 計算 | 時刻 |
|:---:|:---|---:|
| 2.0 | 2 × 240 / 120 | 4.0 s |
| 2.5 | 4.0 + 0.5 × 240 / 120 | 5.0 s |
| 3.0 | 5.0 + 0.5 × 240 / 240 | 5.5 s |
| 4.0 | 5.5 + 1 × 240 / 240 | 6.5 s |

### 3. グリッド線

グリッド 1 マスは `1 / BeatSplit` 小節です。各マスごとに `SecondsAt` で時刻を求めて画面位置に変換します。
BPM が高いと同じマスがより早い時刻になり **グリッドが密になり**、低いと **粗くなります。**

```csharp
// TimelineControlBase.EnumerateGridLines — 音源があるとき (ビューポートカリング + 高 BPM ループガード含む)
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
    // visibleRange 内の小節線 / 拍線 / 補助線を振り分けて GridLine として返す
}
```

`NoteGridControl` と `OggWaveformControl` が **同じ列挙関数** を使うため、2 つのコントロールのグリッドがずれることはありません。
波形側の小節線横の `#003 (5.7600s)` ラベルの秒数もここから得た値です。

### 4. ノーツ

ノーツもグリッドと **同じ関数** で時刻を求めます。そのため BPM を変えると、ノーツが自分のグリッド線に貼り付いたまま一緒に動きます。

```csharp
// NoteGridControl.TimelineAxis.PositionOf (要約)
if (DurationSeconds > 0 && Bpm > 0)
{
    var seconds = Timeline.SecondsAt(note.Measure + note.Position);
    return ToTimelinePosition(seconds / DurationSeconds, Length, IsHorizontal);
}
```

ホールド胴体も頭と尻尾の位置を **それぞれ** この関数で求めます。小節単位で線形補間すると、BPM 変化区間をまたぐ胴体の終端が尻尾ノーツとずれてしまいます。
再生中のキー音も `Timeline.SecondsAt` で「この 16ms の間に鳴るノーツ」を探します（`MainWindowViewModel.PlayNotesInTimeRange`）。

### 5. 波形

波形は画面の 1 ブロック（2px）ごとに **そのブロックが覆う時間区間** を直接計算し、その区間に掛かるピークバケットの最大値を描画します。
BPM が入り込む余地がないため、波形はその場に留まります。バケットと時刻の対応ルールは `OggPeakLoader.GetBucketRange` の 1 か所にあります。

```csharp
// OggWaveformControl.DrawBlockWaveform (要約)
var startRatio = tPos / timelineLength;
var endRatio = (tPos + blockLength) / timelineLength;
if (!isHorizontal)
    (startRatio, endRatio) = (1.0 - endRatio, 1.0 - startRatio);

startRatio -= offsetRatio;   // 音源オフセット (下記 6)
endRatio -= offsetRatio;

var half = GetDisplayPeak(peaks, startRatio, endRatio) * maxAmplitude;
```

### 6. 音源オフセット

オフセットは **音源に由来するものだけ**（波形・再生カーソル）をタイムライン上でずらした値です。グリッドやノーツ、`ChartTimeline` には触れません。

```csharp
// TimelineControlBase
public double AudioRatio(double audioSeconds) =>
    DurationSeconds <= 0 ? 0.0 : (audioSeconds + AudioOffsetSeconds) / DurationSeconds;
```

再生中のキー音は `音源時刻 + オフセット` 区間のノーツを鳴らすため、ずれた波形と一緒に動きます。

> [!WARNING]
> オフセットは `#BMSEDITER_OFFSET` というエディタ専用行として保存され、**ゲームは読み込みません。**
> オフセットを掛けたまま合わせたノーツは、ゲーム内でその分だけずれます。使い方は [beat_sync_workflow.md](../guides/beat_sync_workflow.md#1-最初から最後まで一定量だけずれている) をご覧ください。

---

## 🔁 BPM を変更したときに起きること

`MainWindowViewModel.OnBpmChanged` が順番に処理します。

1. `Chart.Header.Bpm` に書き込み、ドキュメントを変更済みとしてマークします。
2. 時間軸を破棄します（`InvalidateTimeline`）。次に誰かが `Timeline` を参照したときに新しい BPM で再構築します。
3. 音源の長さが新しい BPM で必要とする小節数だけは確保します（縮小はしません）。
4. グリッドが緑色に 1 回点滅します（`FlashGridSync`）。再描画された合図です。

関連ドキュメント: [grid_specification.md](../specifications/grid_specification.md)（グリッド分割ルール） · [beat_sync_workflow.md](../guides/beat_sync_workflow.md)（タイミング合わせの作業手順）
