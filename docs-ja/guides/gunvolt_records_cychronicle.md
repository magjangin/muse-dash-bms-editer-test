[한국어](../../docs/guides/gunvolt_records_cychronicle.md) · [English](../../docs-en/guides/gunvolt_records_cychronicle.md) · [日本語](gunvolt_records_cychronicle.md) · [简体中文](../../docs-zh-CN/guides/gunvolt_records_cychronicle.md)

> このドキュメントは韓国語版の翻訳です。

# 蒼き雷霆 ガンヴォルト 鎖環（ギブス）/ GUNVOLT RECORDS Cychronicle (GRC2) BMS 作成および連携ガイド

このドキュメントは、実際の MOD プロジェクト `H:\source\repos\GRC2` の `GRC2/Parsers/BmsNoteDataParser.cs`、`Converters/BmsNoteConverter.cs`、`GRC 리드미/bms/BMS_파싱_및_변환_로직_가이드.md` 実装仕様に基づき、**GUNVOLT RECORDS Cychronicle（Unity Mono ベース）に注入するカスタム BMS 譜面の作成ルール**を案内します。

> [!WARNING]
> **このゲームのカスタム譜面の直接作成（エクスポート）は、まだエディタで実測していません。**
> 下のルール通りにファイルを作成すれば成果物は動作しますが、フリック・フェアリーのペア検査は Muse Dash (`hwa2`) 専用としてのみ実装されています。
> 関連する分析は **[⏱️ 譜面作成時間](../issues/authoring_time.md)** をご参照ください。

> [!NOTE]
> **逆方向はすでに対応しています。** このゲームの譜面を **Muse Dash に読み込む機能** は 2026-09-20 から自動です。
> キー音コード `02`/`19` のホールドとフェアリーアーク (`11～18` → `1A`/`1B`) を読み取ってホールドへ変換します。
> 実測 5 曲は同時押しがなく **破棄 0 で 1:1 変換** → **[🎹 鍵盤 BMS → Muse Dash 2 レーン読み込み](keyboard_bms_downmix.md)**

---

## 🎮 1. 左/右レーン ↔ BMS チャンネルマッピング (`ChannelToLaneMap`)

GUNVOLT RECORDS は画面の左右 2 領域それぞれに 3 つのサブレーン（計 6 レーン）を使用します。BMS Editer の 6 レーンが 1:1 で対応します。

| BMS Editer レーン ID | BMS チャンネル | 判定領域 (`IsLeft`) | サブレーン (`Lane`) | 位置名称 |
|:---:|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **左 (Left)** | **Lane 0** | **Left 1 (内側)** |
| **11** | `#xxx11` | **左 (Left)** | **Lane 1** | **Left 2 (中央)** |
| **12** | `#xxx12` | **左 (Left)** | **Lane 2** | **Left 3 (外側)** |
| **14** | `#xxx14` | **右 (Right)** | **Lane 0** | **Right 1 (内側)** |
| **15** | `#xxx15` | **右 (Right)** | **Lane 1** | **Right 2 (中央)** |
| **18** | `#xxx18` | **右 (Right)** | **Lane 2** | **Right 3 (外側)** |

> [!TIP]
> BMS Editer の `13` 番レーンは GUNVOLT RECORDS パーサーにマッピングされないため、GRC2 譜面制作時は **`16, 11, 12`（左 3 レーン）と `14, 15, 18`（右 3 レーン）** の計 6 レーンを使用してください。

---

## 🎯 2. キー音コード (16 進数) によるノーツタイプ (`NoteType`)

GUNVOLT RECORDS パーサーは 16 進数のスロットコード値でタッチ、ホールド、8 方向フリック、フェアリーアークノーツを判別します。

### 2.1 基本タッチおよびホールドノーツ
* **`01`**: **Touch (通常の単発タッチノーツ)**
* **`02`**: **Hold (ホールド開始)**
* **`19`**: **HoldEnd (ホールド終了)**
  * 同一チャンネル（同じレーン + 同じ左右領域）で `02` と `19` が時刻順に 1:1 でペアを組み `Duration` が計算されます。

### 2.2 フリックノーツ (`03` ～ `0A`: 8 方向 Flick)
| コード | 方向 | 意味 | コード | 方向 | 意味 |
|:---:|:---:|:---|:---:|:---:|:---|
| **`03`** | `Left` | 左 (←) | **`07`** | `Right` | 右 (→) |
| **`04`** | `LeftUp` | 左上 (↖) | **`08`** | `RightDown` | 右下 (↘) |
| **`05`** | `Up` | 上 (↑) | **`09`** | `Down` | 下 (↓) |
| **`06`** | `RightUp` | 右上 (↗) | **`0A`** | `LeftDown` | 左下 (↙) |

### 2.3 フェアリーアークノーツ (`11` ～ `18` 開始、`1A`/`1B` 終了)
* **フェアリー開始 (`11`～`18`)**: 反時計回り（11=Left, 12=LeftUp, 13=Up, 14=RightUp, 15=Right, 16=RightDown, 17=Down, 18=LeftDown）
* **フェアリー終了**:
  * **`1A`**: **FairyEnd (Left ターン回転)**
  * **`1B`**: **FairyEnd (Right ターン回転)**
* パーサーの `FairyNoteProcessor` が同一レーン内で Start (`11～18`) と End (`1A/1B`) を FIFO キューで結び、連結カーブを構成します。

---

## ⏱️ 3. 時間およびサンプル計算公式

$$\text{Time (秒)} = \text{Tick} \times 4 \times \frac{60}{\text{BPM}} = \text{Tick} \times \frac{240}{\text{BPM}}$$
$$\text{perfectSample} = \text{Time} \times 48000 \quad (48\text{kHz オーディオサンプル基準})$$

* 1 小節 = 4 拍（4/4 拍子基準）
* BMS Editer で小節分割グリッドに合わせて配置すると、MOD の `NoteCreateDataBuilder` が 48,000Hz の精密サンプル座標へ自動変換してゲーム内に注入します。

---

## 📝 4. 実際の BMS テキスト例

```bms
#TITLE Cyan's Melody
#ARTIST Morpho
#BPM 160
#PLAYER 1

*------------------ 小節 001: 左レーン 2 (11) 通常タッチおよびフリック
#00111:0100050001000300    <-- タッチ(01)、上フリック(05)、タッチ(01)、左フリック(03)

*------------------ 小節 002: 右レーン 1 (14) ホールドノーツ (02 開始 -> 19 終了)
#00214:0200000000001900

*------------------ 小節 003: 左レーン 3 (12) フェアリーアーク (13 上方向開始 -> 1A Left ターン終了)
#00312:130000001A000000
```
