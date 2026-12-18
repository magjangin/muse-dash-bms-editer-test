[한국어](../../docs/specifications/grid_specification.md) · [English](../../docs-en/specifications/grid_specification.md) · [日本語](grid_specification.md) · [简体中文](../../docs-zh-CN/specifications/grid_specification.md)

> このドキュメントは韓国語版の翻訳です。

# グリッド分割仕様書 (Grid Split Specification)

このドキュメントは、小節 (Measure) の中を何マスに分割し、そのマスをどのように描画し、クリックした位置をどのマスにスナップさせるかを定義します。
コード片は実際のコードから抜き出したものです。コードが変わったら、このコード片も合わせて更新してください。

---

## 📌 基本要件: 1 小節あたり 16 マス

エディタを初めて起動するか **新規作成** をすると、1 小節は **16 マス（16 分音符単位）** に分割されます。

* **定義**: 4/4 拍子 1 小節を 16 等分します。右パネルには `ビート 16 / 小節 4` と表示されます。
* **目的**: 最も一般的な 16 ビットグリッドへノーツが正確に吸着するようにします。
* 連符は `12/4`・`24/4` のようにビート数を変えるか、**グリッドに合わせる** をオフにして配置します。

| 設定 | ビューモデルプロパティ | デフォルト値 | 範囲 |
|:---|:---|:---:|:---:|
| ビート（1 小節のマス数） | `BeatSplit` | 16 | 1 ～ 192 |
| 小節（拍数） | `GridMeasure` | 4 | 1 ～ 48 |
| 縦ズーム | `VerticalZoom` | 10 | 1 ～ 32 |
| グリッド横ズーム（レーン幅） | `HorizontalZoom` | 2 | 0.25 ～ 4 |
| グリッドに合わせる | `SnapToGrid` | オン | — |

---

## 💻 コアコード (Core Code Snippets)

### 1. デフォルト値の定義

コントロール側のデフォルト値は `TimelineControlBase` のスタイルプロパティに、ドキュメント側のデフォルト値はビューモデルにあります。
新規作成はこの両方の値を明示的にリセットします。

```csharp
// muse dash bms editer/Views/Controls/TimelineControlBase.cs
public static readonly StyledProperty<int> BeatSplitProperty =
    AvaloniaProperty.Register<TimelineControlBase, int>(nameof(BeatSplit), 16);

public static readonly StyledProperty<int> GridMeasureProperty =
    AvaloniaProperty.Register<TimelineControlBase, int>(nameof(GridMeasure), 4);

// muse dash bms editer/ViewModels/MainWindowViewModel.FileIO.cs — NewFileAsync
// 新しい譜面は仕様基準値である 16 分割グリッドで開始する。
BeatSplit = 16;
GridMeasure = 4;
```

### 2. 線の 3 種類

| 種類 | 条件 | 描画するペン |
|:---|:---|:---|
| 小節線 | マス番号が `BeatSplit` の倍数 | 白の太線 |
| 拍線 | `BeatSplit` が `GridMeasure` で割り切れ、マス番号が `BeatSplit / GridMeasure` の倍数 | 明るい灰色 |
| 補助線 | それ以外 | 暗い灰色 |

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

例: `16/4` は 4 マスごとに拍線、`12/4` は 3 マスごとに拍線、`10/4` は割り切れないため拍線はなく小節線と補助線のみを描画します。

### 3. グリッド線の列挙 — 1 か所のみで

グリッド線位置を求める箇所は `TimelineControlBase.EnumerateGridLines` の 1 つだけです。グリッド (`NoteGridControl`) と波形 (`OggWaveformControl`) が共有します。

```csharp
// muse dash bms editer/Views/Controls/TimelineControlBase.cs
protected IEnumerable<GridLine> EnumerateGridLines(double timelineLength, TimelineRange range)
{
    var split = Math.Max(1, BeatSplit);

    // 背景音源があれば画面全体が曲の長さを意味するため、見える時間範囲だけを二分探索して走査する。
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
        // 音源がなければ小節の高さがそのまま画面の高さになる。
        var rowHeight = RowHeight * VerticalZoom * GetGridSpacingScale();

        for (var measure = startMeasure; measure <= endMeasure; measure++)
        {
            for (var beat = 0; beat < split; beat++)
            {
                var measurePosition = measure + (beat / (double)split);
                var offset = measurePosition * rowHeight;
                var position = IsHorizontalView ? offset : timelineLength - offset;
                // ... 範囲チェック後に GridLine として返す
            }
        }
    }
}
```

* **音源があるとき**: マスの時刻を `ChartTimeline.SecondsAt` に問い合わせます。BPM 変化・拍子変更があってもグリッドが音と一致します。→ [bpm_sync_principles.md](../architecture/bpm_sync_principles.md)
* **音源がないとき**: すべての小節を同じ高さで描画します。時間ではなく小節数が基準です。

描画側は受け取った線を種類別のペンで引くだけです。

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

### 4. クリック位置をマスへ吸着 (スナップ)

クリック位置をまず **小節位置 (tick)** に戻し、グリッドに合わせるがオンなら最も近いマスへ丸めます。
描画側と同じ時間軸 (`MeasurePositionAt`) を使うため、BPM 変化区間でも見えているマスに吸着します。

```csharp
// muse dash bms editer/Views/Controls/NoteGridControl.cs — OnPointerPressed
var ratio = Math.Clamp(IsHorizontalView ? (tPos / timelineLength) : (1.0 - (tPos / timelineLength)), 0.0, 1.0);

var clickedMeasurePosition = DurationSeconds > 0
    ? EffectiveTimeline.MeasurePositionAt(ratio * DurationSeconds)
    : ratio * MeasureCount;

if (SnapToGrid)
{
    var totalStepIndex = (int)Math.Round(clickedMeasurePosition * split);

    // 末尾をクリックしても最後のマスに配置されるよう引き戻す。
    totalStepIndex = Math.Clamp(totalStepIndex, 0, (MeasureCount * split) - 1);

    measure = totalStepIndex / split;
    position = (double)(totalStepIndex % split) / split;
}
else
{
    // グリッドに合わせるをオフにするとクリックした位置そのまま。連符などグリッドで表せない位置を取るのに使う。
    var clamped = Math.Clamp(clickedMeasurePosition, 0, Math.Max(0, MeasureCount - 1e-4));
    measure = (int)Math.Floor(clamped);
    position = clamped - measure;
}
```

* **左クリック**: その位置に選択中のキー音でノーツを配置します（同じ位置にあればキー音だけ変更）。
* **右クリック**: そのレーンで **グリッド半マス以内の最も近いノーツ 1 つ** を削除します（`MainWindowViewModel.RemoveNote`）。
* **方向キーでの移動**: 時間軸に沿って **1 マス分だけ動かし、グリッドへ再吸着させません**。12 分割で置いた連符を 16 分割で移動しても連符が維持されます。

---

## 🔍 拡大 / 縮小比率

タイムラインの長さは `TimelineControlBase.ComputeTimelineLength` の 1 式で決まります。コントロールの `GetTimelineHeight` は自身のプロパティを渡してこの関数を呼びます。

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

`BeatSplit / GridMeasure` が乗算されるため、**ビート数を増やすとタイムラインも一緒に伸びてマスの間隔が保たれます。**
デフォルト値（`RowHeight 16`、縦ズーム 10、`16/4`）における 1 マスの間隔は次のとおりです。

| 状況 | マス間隔 | デフォルト値で |
|:---|:---|:---|
| 音源があるとき | `480 × 縦ズーム ÷ BPM` px（分割数に無関係） | BPM 120 → **40px**、BPM 200 → **24px** |
| 音源がないとき | `RowHeight × 縦ズーム ÷ GridMeasure` px | **40px**（BPM 無関係） |

* **縦ズーム**は時間軸の長さだけを変えます。波形の振幅は **波形横ズーム** が別で担当します。
* **グリッド横ズーム**はレーン幅（`40 × 横ズーム` px）だけを変えます。
* タイムラインの長さを計算する式は `TimelineControlBase.ComputeTimelineLength` の 1 か所だけにあり、グリッド・波形コントロールと `MainWindow.GetTimelineLength`（スクロール追従・中ボタンスクラブ用）のすべてがこの関数を呼びます。

関連ドキュメント: [bpm_sync_principles.md](../architecture/bpm_sync_principles.md)（小節 ↔ 秒変換） · [note_circle_icon.md](../plans/note_circle_icon.md)（マス間隔とノーツサイズ）
