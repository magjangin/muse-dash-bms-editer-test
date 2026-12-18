[한국어](../../docs/guides/gunvolt_records_cychronicle.md) · [English](gunvolt_records_cychronicle.md) · [日本語](../../docs-ja/guides/gunvolt_records_cychronicle.md) · [简体中文](../../docs-zh-CN/guides/gunvolt_records_cychronicle.md)

> This is a translation of the Korean document.

# GUNVOLT RECORDS Cychronicle (GRC2) BMS Authoring & Integration Guide

Based on the implementation specification in `GRC2/Parsers/BmsNoteDataParser.cs`, `Converters/BmsNoteConverter.cs`, and `GRC 리드미/bms/BMS_파싱_및_변환_로직_가이드.md` from the actual mod project `H:\source\repos\GRC2`, this document explains **the rules for authoring custom BMS charts to inject into GUNVOLT RECORDS Cychronicle (Unity Mono-based)**.

> [!WARNING]
> **Direct authoring (exporting) custom charts for this game has not been measured in the editor yet.**
> Files authored following the rules below will work in-game, but flick/fairy pair checking is implemented exclusively for Muse Dash (`hwa2`).
> See **[⏱️ Chart Authoring Time](../issues/authoring_time.md)** for related analysis.

> [!NOTE]
> **The reverse direction already works.** Importing charts from this game **into Muse Dash** has been automated since 2026-09-20.
> It reads keysound codes `02`/`19` holds and fairy arcs (`11–18` → `1A`/`1B`) and converts them into holds.
> Across 5 measured songs, there were no simultaneous hits, giving a **1:1 conversion with 0 dropped notes** → **[🎹 Keyboard BMS → Muse Dash 2-Lane Import](keyboard_bms_downmix.md)**

---

## 🎮 1. Left/Right Lanes ↔ BMS Channel Mapping (`ChannelToLaneMap`)

GUNVOLT RECORDS uses 3 sub-lanes in each of the Left and Right screen areas (6 lanes total), matching BMS Editer's 6 lanes 1:1.

| BMS Editer Lane ID | BMS Channel | Judgment Side (`IsLeft`) | Sub-lane (`Lane`) | Position Label |
|:---:|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Left** | **Lane 0** | **Left 1 (Inner)** |
| **11** | `#xxx11` | **Left** | **Lane 1** | **Left 2 (Middle)** |
| **12** | `#xxx12` | **Left** | **Lane 2** | **Left 3 (Outer)** |
| **14** | `#xxx14` | **Right** | **Lane 0** | **Right 1 (Inner)** |
| **15** | `#xxx15` | **Right** | **Lane 1** | **Right 2 (Middle)** |
| **18** | `#xxx18` | **Right** | **Lane 2** | **Right 3 (Outer)** |

> [!TIP]
> Lane `13` in BMS Editer is not mapped by the GUNVOLT RECORDS parser, so when authoring GRC2 charts use only the 6 lanes **`16, 11, 12` (left 3 lanes) and `14, 15, 18` (right 3 lanes)**.

---

## 🎯 2. Note Types by Hex Keysound Code (`NoteType`)

The GUNVOLT RECORDS parser identifies Touch, Hold, 8-way Flick, and Fairy Arc notes by their hexadecimal slot code values.

### 2.1 Basic Touch & Hold Notes
* **`01`**: **Touch (regular tap note)**
* **`02`**: **Hold (hold start)**
* **`19`**: **HoldEnd (hold end)**
  * On the same channel (same lane + same left/right side), `02` and `19` pair 1:1 chronologically to compute `Duration`.

### 2.2 Flick Notes (`03` – `0A`: 8-Way Flick)
| Code | Direction | Meaning | Code | Direction | Meaning |
|:---:|:---:|:---|:---:|:---:|:---|
| **`03`** | `Left` | Left (←) | **`07`** | `Right` | Right (→) |
| **`04`** | `LeftUp` | Up-Left (↖) | **`08`** | `RightDown` | Down-Right (↘) |
| **`05`** | `Up` | Up (↑) | **`09`** | `Down` | Down (↓) |
| **`06`** | `RightUp` | Up-Right (↗) | **`0A`** | `LeftDown` | Down-Left (↙) |

### 2.3 Fairy Arc Notes (`11`–`18` Start, `1A`/`1B` End)
* **Fairy Start (`11`–`18`)**: Counterclockwise (`11`=Left, `12`=LeftUp, `13`=Up, `14`=RightUp, `15`=Right, `16`=RightDown, `17`=Down, `18`=LeftDown)
* **Fairy End**:
  * **`1A`**: **FairyEnd (Left turn)**
  * **`1B`**: **FairyEnd (Right turn)**
* The parser's `FairyNoteProcessor` matches Start (`11–18`) and End (`1A/1B`) on the same lane via a FIFO queue and builds the connecting curve.

---

## ⏱️ 3. Time & Sample Calculation Formula

$$\text{Time (s)} = \text{Tick} \times 4 \times \frac{60}{\text{BPM}} = \text{Tick} \times \frac{240}{\text{BPM}}$$
$$\text{perfectSample} = \text{Time} \times 48000 \quad (\text{based on 48 kHz audio samples})$$

* 1 measure = 4 beats (4/4 time)
* When notes are placed on measure-subdivision grid lines in BMS Editer, the mod's `NoteCreateDataBuilder` automatically converts them to exact 48,000 Hz sample coordinates and injects them into the game.

---

## 📝 4. Example BMS Text

```bms
#TITLE Cyan's Melody
#ARTIST Morpho
#BPM 160
#PLAYER 1

*------------------ Measure 001: Left lane 2 (11) regular touch and flicks
#00111:0100050001000300    <-- Touch (01), Up flick (05), Touch (01), Left flick (03)

*------------------ Measure 002: Right lane 1 (14) hold note (02 start -> 19 end)
#00214:0200000000001900

*------------------ Measure 003: Left lane 3 (12) fairy arc (13 Up start -> 1A Left turn end)
#00312:130000001A000000
```
