[한국어](../../docs/guides/sixtar_gate_startrail.md) · [English](../../docs-en/guides/sixtar_gate_startrail.md) · [日本語](sixtar_gate_startrail.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_startrail.md)

> このドキュメントは韓国語版の翻訳です。

# Sixtar Gate: STARTRAIL (`sxtg2`) BMS 作成および連携ガイド

このドキュメントは、実際の MOD プロジェクト `H:\source\repos\sxtg2` の `sxtg2-mod/Loaders/BmsParser.cs` および `02-systems/LANE_EXTRACTION.md` 実装仕様に基づき、**BMS Editer で STARTRAIL カスタム譜面を作成するルール**を案内します。

> [!WARNING]
> **このゲームのカスタム譜面の直接作成（エクスポート）は、まだエディタで実測していません。**
> 下のルール通りにファイルを作成すれば成果物は動作しますが、ロングノーツ・ゲートチャンネルのペア検査は Muse Dash (`hwa2`) 専用としてのみ実装されています。
> 関連する分析は **[⏱️ 譜面作成時間](../issues/authoring_time.md)** をご参照ください。

> [!NOTE]
> **逆方向はすでに対応しています。** このゲームの譜面を **Muse Dash に読み込む機能** は 2026-09-20 から自動です。
> キー音値 `02`/`03` のロングノーツまで読み取ってホールドへ変換し、ゲート (`04`/`05`) はステージ演出のため移しません。
> 実測 15 曲すべてペア問題 0 件 → **[🎹 鍵盤 BMS → Muse Dash 2 レーン読み込み](keyboard_bms_downmix.md)**

---

## 🎮 1. STARTRAIL (`sxtg2`) チャンネルおよびレーンマッピング

`sxtg2` の BMS パーサーは BMS データチャンネル (`16, 11～15, 18, 04, 05`) をゲーム内部 `laneData` ディクショナリ（レーン 0～9）へ直接マッピングします。

### 📌 チャンネル ↔ レーン対応表 (`LaneMapping`)

| BMS Editer レーン ID | BMS チャンネル | ゲーム内部 Lane 番号 | STARTRAIL ゲーム内判定ライン |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Lane 0** | **Blue Gate (ゲートレーン)** |
| **11** | `#xxx11` | **Lane 1** | **鍵盤 1** (1P Key 1) |
| **12** | `#xxx12` | **Lane 2** | **鍵盤 2** (1P Key 2) |
| **13** | `#xxx13` | **Lane 3** | **鍵盤 3** (Lunar モード中央鍵盤) |
| **14** | `#xxx14` | **Lane 4** | **鍵盤 4** (1P Key 4) |
| **15** | `#xxx15` | **Lane 5** | **鍵盤 5** (1P Key 5) |
| **18** | `#xxx18` | **Lane 6** | **Red Gate (特殊ゲート/シフト)** |
| *(特殊)* | `#xxx04`, `#xxx05` | **Lane 9** | **Gate Open / Close (全体ゲート開閉)** |

> [!TIP]
> * **Solar モード (4K)** 制作時: `11, 12, 14, 15` 鍵盤と `16` (Gate) を使用します（`13` 番中央レーンは空けておく）。
> * **Lunar モード (5K + Gate)** 制作時: `11, 12, 13, 14, 15` 鍵盤すべてと `16` (Blue Gate)、`18` (Red Gate) を使用します。

---

## 🎵 2. キー音値 (Note Value) に応じたノーツタイプ (`NoteTypeMapping`)

STARTRAIL パーサーはスロットに入るキー音番号（Base-36 コード）でノーツの動作方式を判別します。

| キー音コード (2 桁) | 3 桁コード | `NoteType` | 動作説明 |
|:---:|:---:|:---:|:---|
| **`01`** | `001` | **Normal** | **通常単打ノーツ** |
| **`02`** | `002` | **Long** | **ロングノーツ開始 (Hold Start)** |
| **`03`** | `003` | **HoldEnd** | **ロングノーツ終了 (Hold End)** — パーサーが直前の `02` とペアを組み長さを計算してゲームに注入 |
| **`04`** | `004` | **Open** | **Gate Open**（ゲート開演出、Lane 9 自動指定） |
| **`05`** | `005` | **Close** | **Gate Close**（ゲート閉演出、Lane 9 自動指定） |

### ロングノーツ作成ルール例
同じレーン（例: 1 番鍵盤 `#xxx11`）にロングノーツを置くには:
* 開始地点にキー音 `02` を配置
* 終了地点にキー音 `03` を配置
* パーサー (`PairHoldNotes`) が同一レーンで時刻順に `02` と `03` をマッチングし、ロングノーツオブジェクトを完成させます。（開始/終了のペアが合わない場合はログに Warning を記録）

---

## ⏱️ 3. 時間計算式および BPM

`sxtg2` の `BmsParser.cs` はティック単位の比例公式をそのまま使用します:

$$\text{Time (秒)} = \left(\text{Measure} + \frac{\text{Index}}{\text{ObjectCount}}\right) \times \frac{240}{\text{BPM}}$$

* BMS ヘッダー `#BPM nnn` を基本テンポとして読み込みます。
* BMS Editer でグリッドを 16 分割（デフォルト）または 12/24/32 分割に設定してノーツを配置すると、`ObjectCount` が自動的に最小公倍数で分割シリアライズされるため、STARTRAIL ゲーム内オーディオと 1ms の誤差もなく完全に同期します。

---

## 📝 4. 実際の BMS テキスト例

```bms
#TITLE My Custom StarTrail Chart
#ARTIST Modder
#BPM 150
#PLAYER 1

#WAV01 normal.wav
#WAV02 hold_start.wav
#WAV03 hold_end.wav
#WAV04 gate_open.wav
#WAV05 gate_close.wav

*------------------ 小節 000: ゲート開およびイントロ
#00004:04000000
#00016:0100010001000100

*------------------ 小節 001: 1 番キーロングノーツ + ゲート単打
#00111:0200000003000000
#00116:0000010000000100
```
