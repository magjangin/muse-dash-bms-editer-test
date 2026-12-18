[한국어](../../docs/guides/sixtar_gate_stargazer.md) · [English](../../docs-en/guides/sixtar_gate_stargazer.md) · [日本語](sixtar_gate_stargazer.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_stargazer.md)

> このドキュメントは韓国語版の翻訳です。

# Sixtar Gate: STARGAZER BMS 作成および連携ガイド

このドキュメントは、実際の MOD プロジェクト `H:\source\repos\STARGAZER custom chart` の `src/Bms/BmsChart.cs`、`HookNoteProbes.BmsInject.cs`、および `docs/REFERENCE_BMS_CONVERSION.md` 仕様に基づき、**STARGAZER に注入する BMS 譜面の作成ルール**を案内します。

> [!WARNING]
> **このゲームのカスタム譜面の直接作成（エクスポート）は、まだエディタで実測していません。**
> 下のルール通りにファイルを作成すれば成果物は動作しますが、ロングノーツ（ファイル名ベース）のペア検査は Muse Dash (`hwa2`) 専用としてのみ実装されています。
> 関連する分析は **[⏱️ 譜面作成時間](../issues/authoring_time.md)** をご参照ください。

---

## 🧭 1. STARGAZER チャンネル ↔ 方向マッピング (`BmsChannelLaneOrder`)

STARGAZER は 4 方向（上/右/下/左）の回転型レーンを持ちます。`STARGAZER custom chart` は BMS チャンネルを **16 番（上）から時計回り** にマッピングします。

| BMS Editer レーン ID | BMS チャンネル | STARGAZER ゲーム内方向 | 備考 |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **上 (Top)** | 基準開始点 |
| **12** | `#xxx12` | **右 (Right)** | 時計回り 90° |
| **13** | `#xxx13` | **下 (Bottom)** | 時計回り 180° |
| **11** | `#xxx11` | **左 (Left)** | 時計回り 270° |

> [!IMPORTANT]
> * コード上では `BmsChannelLaneOrder = { 16, 12, 13, 11 }` と定義されています。
> * それ以外のチャンネル (`14, 15, 18` 等) に配置されたノーツはパーサーで自動的にスキップされ (Skipped)、ログにチャンネル別のスキップ数が残ります。
> * したがって STARGAZER 用譜面を作成するときは、BMS Editer で **`16, 12, 13, 11` の 4 レーンのみを使用**してください。

---

## 🎯 2. ロングノーツ (Hold) 作成ルール — `#WAV` ファイル名ベース

STARGAZER MOD はサウンド ID の数字ではなく、**`#WAV` に登録されたファイル名のキーワード**でロングノーツの開始/終了を判別します。

| ファイル名条件（大文字/小文字区別なし） | 判定ノーツ種類 | Il2Cpp `NoteProperty.linked` |
|:---|:---:|:---:|
| `hold` + (`시작` または `start`) | **HoldStart (ホールド開始)** | `StartPoint` |
| `hold` + (`끝` または `end`) | **HoldEnd (ホールド終了)** | `EndPoint` |
| その他の通常ファイル名 | **Normal (通常単打)** | `None` |

### ロングノーツ作成例
```bms
#WAV01 normal.wav
#WAV02 hold_start.wav      <-- 'hold' と 'start' を含む (ホールド開始)
#WAV03 hold_end.wav        <-- 'hold' と 'end' を含む (ホールド終了)

* 小節 005 の右 (12 番チャンネル) にロングノーツ配置:
#00512:0200000003000000
```
* 同一レーンで `HoldStart` と `HoldEnd` が必ずペア (Pair) を組む必要があります。
* ホールドが小節をまたぐ場合 (Cross-measure Hold) でも開始と終了が別々の `Area` に分割され正常に注入されます。

---

## 📐 3. 位置マッピング原理 — 分数 (Fraction) ロスレス保存

* STARGAZER のエンジンは時間を秒 (Seconds) で計算せず、小節を 1 つの `Area`（4 拍）とみなして **分数の相対位置 (`BeatIndex / BeatSplit`)** を直接使用します:
  $$\text{beatIndex} = \frac{\text{スロット番号} \times \text{小節拍数}}{\text{GCD}}, \quad \text{beatSplit} = \frac{\text{スロット数}}{\text{GCD}}$$
* 浮動小数点誤差が一切生じないため、BMS Editer で分割線（16 分割、24 分割など）に正確にスナップしてノーツを置けば、ゲーム内軌道へ 100% 精密に配置されます。

---

## ⚠️ 4. 注意事項および制限仕様

* **音源ファイル**: BGM チャンネル (`#xxx01`) は無視され、音源は曲フォルダ内の `music.ogg` 単一ファイルを使用します。
* **テンポ固定**: 現在の MOD エンジンは `#BPM nnn` ヘッダー 1 つのみを使用し、小節途中の BPM 変更 (`#xxx03`, `#xxx08`) や小節長変更 (`#xxx02`)、`#STOP` には非対応のため、固定 4/4 拍子の譜面として作成してください。
