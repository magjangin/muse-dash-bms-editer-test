[한국어](../../docs/guides/sixtar_gate_startrail.md) · [English](sixtar_gate_startrail.md) · [日本語](../../docs-ja/guides/sixtar_gate_startrail.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_startrail.md)

> This is a translation of the Korean document.

# Sixtar Gate: STARTRAIL (`sxtg2`) BMS Authoring & Integration Guide

Based on `sxtg2-mod/Loaders/BmsParser.cs` and `02-systems/LANE_EXTRACTION.md` from the actual mod project `H:\source\repos\sxtg2`, this document explains **the rules for authoring custom STARTRAIL charts in BMS Editer**.

> [!WARNING]
> **Direct authoring (exporting) custom charts for this game has not been measured in the editor yet.**
> Files authored following the rules below will work in-game, but long-note and gate-channel pair checking is implemented exclusively for Muse Dash (`hwa2`).
> See **[⏱️ Chart Authoring Time](../issues/authoring_time.md)** for related analysis.

> [!NOTE]
> **The reverse direction already works.** Importing charts from this game **into Muse Dash** has been automated since 2026-09-20.
> It reads keysound values `02`/`03` long notes into holds, and skips gates (`04`/`05`) since they are stage effects.
> Across all 15 measured songs, there were 0 pair issues → **[🎹 Keyboard BMS → Muse Dash 2-Lane Import](keyboard_bms_downmix.md)**

---

## 🎮 1. STARTRAIL (`sxtg2`) Channel & Lane Mapping

`sxtg2`'s BMS parser maps BMS data channels (`16, 11–15, 18, 04, 05`) directly into the game's internal `laneData` dictionary (lanes 0–9).

### 📌 Channel ↔ Lane Table (`LaneMapping`)

| BMS Editer Lane ID | BMS Channel | Internal Lane Index | STARTRAIL In-Game Judgment Lane |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Lane 0** | **Blue Gate (gate lane)** |
| **11** | `#xxx11` | **Lane 1** | **Key 1** (1P Key 1) |
| **12** | `#xxx12` | **Lane 2** | **Key 2** (1P Key 2) |
| **13** | `#xxx13` | **Lane 3** | **Key 3** (Lunar mode center key) |
| **14** | `#xxx14` | **Lane 4** | **Key 4** (1P Key 4) |
| **15** | `#xxx15` | **Lane 5** | **Key 5** (1P Key 5) |
| **18** | `#xxx18` | **Lane 6** | **Red Gate (special gate/shift)** |
| *(Special)* | `#xxx04`, `#xxx05` | **Lane 9** | **Gate Open / Close (full gate toggle)** |

> [!TIP]
> * When authoring **Solar mode (4K)**: use keys `11, 12, 14, 15` and `16` (Gate) (leave center lane `13` empty).
> * When authoring **Lunar mode (5K + Gate)**: use all keys `11, 12, 13, 14, 15`, plus `16` (Blue Gate) and `18` (Red Gate).

---

## 🎵 2. Note Types by Keysound Value (`NoteTypeMapping`)

The STARTRAIL parser determines note behavior from the keysound ID (Base-36 code) placed in each slot.

| Keysound Code (2-digit) | 3-digit Code | `NoteType` | Behavior |
|:---:|:---:|:---:|:---|
| **`01`** | `001` | **Normal** | **Regular tap note** |
| **`02`** | `002` | **Long** | **Hold Start** |
| **`03`** | `003` | **HoldEnd** | **Hold End** — parser pairs with preceding `02`, calculates duration, and injects into the game |
| **`04`** | `004` | **Open** | **Gate Open** (gate-open effect, auto-assigned to Lane 9) |
| **`05`** | `005` | **Close** | **Gate Close** (gate-close effect, auto-assigned to Lane 9) |

### Long Note Authoring Example
To place a long note on a lane (e.g., Key 1 `#xxx11`):
* Place keysound `02` at the start position
* Place keysound `03` at the end position
* The parser (`PairHoldNotes`) pairs `02` and `03` chronologically on the same lane to build the long-note object. (Unmatched start/end pairs log a Warning.)

---

## ⏱️ 3. Time Calculation Formula & BPM

`sxtg2`'s `BmsParser.cs` directly uses the proportional tick formula:

$$\text{Time (s)} = \left(\text{Measure} + \frac{\text{Index}}{\text{ObjectCount}}\right) \times \frac{240}{\text{BPM}}$$

* Reads BMS header `#BPM nnn` as the base tempo.
* When you set the grid to 16-split (default) or 12/24/32-split in BMS Editer and place notes, `ObjectCount` is automatically serialized via LCM subdivision, keeping 100% sub-millisecond sync with STARTRAIL's in-game audio.

---

## 📝 4. Example BMS Text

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

*------------------ Measure 000: Gate open and intro
#00004:04000000
#00016:0100010001000100

*------------------ Measure 001: Key 1 long note + Gate taps
#00111:0200000003000000
#00116:0000010000000100
```
