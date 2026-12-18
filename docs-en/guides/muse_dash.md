[한국어](../../docs/guides/muse_dash.md) · [English](muse_dash.md) · [日本語](../../docs-ja/guides/muse_dash.md) · [简体中文](../../docs-zh-CN/guides/muse_dash.md)

> This is a translation of the Korean document.

# Muse Dash BMS Authoring & Integration Guide

Based on the implementation specification in `muse dash test/Bms/BmsParser.cs`, `BmsNoteMatcher.cs`, and `BmsWavParser.cs` from the actual mod project `H:\source\repos\muse dash test`, this document explains **the rules for authoring custom BMS charts to inject into Muse Dash**.

> [!NOTE]
> **Chart Authoring Status**: With the hold/masher pair checker, `Ctrl+Z` undo, keyboard BMS import, and note icons & speed badges all built in, a 2026-10-19 re-measurement brought a 479-note chart down to about **2 hours**.
> See **[⏱️ Chart Authoring Time](../issues/authoring_time.md)** for detailed measurements and remaining tasks.

> [!TIP]
> **You don't have to place everything by hand from scratch.** If you have a keyboard BMS (4K/5K/7K) of the same song,
> **Edit (E) → `Import Keyboard BMS (Downmix)`** gives you ground (`13`) & air (`14`) placement plus holds in one go.
> Since the output is only a **rhythm skeleton**, a human adds the object types from §2 below (hearts, obstacles, bosses) on top.
> → **[🎹 Keyboard BMS → Muse Dash 2-Lane Import](keyboard_bms_downmix.md)**

---

## 🎵 1. Muse Dash Channel Mapping (`ChannelToLaneMap`)

The Muse Dash mod parser reads **only four channels: `13`, `14`, `15`, and `18`**.

| BMS Editer Lane ID | BMS Channel | `BmsLane` Enum | Role |
|:---:|:---:|:---:|:---|
| **13** | `#xxx13` | **`BmsLane.Note`** | **Regular note channel.** This editor and the downmixer place **ground** notes here |
| **14** | `#xxx14` | **`BmsLane.Note`** | **Regular note channel.** This editor and the downmixer place **air** notes here |
| **15** | `#xxx15` | **`BmsLane.BossInOut`** | **Boss entrance and exit events** |
| **18** | `#xxx18` | **`BmsLane.BossAction`** | **Boss attack actions / pattern projectiles** |

> [!IMPORTANT]
> **Ground vs. air is decided by the `#WAV` UID, not the channel.** The mod reads `13` and `14` identically as `BmsLane.Note`,
> and decides whether a note spawns on the ground or in the air from the last two digits of the UID (→ [§2 Table](#-2-specifying-object-types-via-the-6-digit-uid-in-wav-filenames)).
> `13` = ground · `14` = air is a **convention** used by this editor for readability. Even if you place an air UID on `13`, it spawns in the air in-game.
>
> Still, the channel matters: **hold and masher pairs are counted separately per channel** (→ [§3](#-3-hold-and-masher-sandbag-authoring-rules-bmsnotematcher)).
> If an overlapping ground hold and air hold are placed in the same channel, their pairs will cross and break.

The editor grid also shows lanes `16`, `11`, and `12`, which are **ignored by the game**. Notes placed there are silently dropped in-game without warning.

---

## 🏷️ 2. Specifying Object Types via the 6-Digit UID in `#WAV` Filenames

Muse Dash determines the type of enemy or obstacle from the **leading 6-digit numeric UID in the `#WAV` filename**.
The six digits form three pairs of two digits:

| Position | Example (`010204`) | Meaning |
|:---:|:---:|:---|
| Digits 1–2 | `01` | Scene number |
| **Digits 3–4** | `02` | **Type** (see §2.2 below). Zero-indexed `Substring(2, 2)` in code |
| Digits 5–6 | `04` | Variant. **`04`–`06` · `10`–`12` · `16`–`18` (speeds 1–3 each) = air; all others = ground** (mod's `ResolveBmsPathway`) |

### 2.1 Priority Prefix Mapping (First 4 Digits)
* `0002xx`: **HP Recovery Heart** (SFX: `sfx_hp`)
* `0003xx`: **Music Note / Score Note** (SFX: `sfx_score`)
* `0004xx`: **Scene Switch Toggle**

### 2.2 UID Digits 3–4 (`xx`) Object Type Mapping
* `xx02xx`: **Hold / Long Note** (`NoteType = 3`)
* `xx03xx` or `xx09xx`: **Obstacle / Boss Gear** (`NoteType = 2`)
* `xx04xx`: **Masher / Sandbag (Multi-hit)** (`NoteType = 8`)
* `xx17xx`: **Ghost** (`NoteType = 4`)
* All others: **Normal Enemy (Normal Note)** (`NoteType = 1`)

### 2.3 Offset Delta Time (`_dt`) Option
You can append `_dt[seconds]` to the end of the filename to add a fine timing offset (e.g., `051001_dt0.7.wav`).

---

## 🥊 3. Hold and Masher (Sandbag) Authoring Rules (`BmsNoteMatcher`)

* **Odd-numbered = Start, Even-numbered = End**:
  * On the same channel, whenever keysounds classified as `NoteType = 3` (Hold) or `NoteType = 8` (Masher) appear, the first note becomes the start and the next note automatically pairs as the end.
  * Once paired, the time delta (`Duration`) and tick length (`LengthInTicks`) between the two notes are automatically calculated and injected into the game.

---

## ⏱️ 4. Time Calculation Formula & BPM Change Rules

* **Basic Tick Time Formula**:
  $$\text{time += (tick\_delta)} \times 4 \times \frac{60}{\text{BPM}} \quad \left(\text{i.e., } \text{tick} \times \frac{240}{\text{BPM}}\right)$$
* **Writing BPM Changes**:
  * [Important] **Channel `03` (direct BPM change) is not supported.** Using channel `03` logs a warning and is ignored.
  * To change BPM mid-song, you must **declare `#BPMxx [value]` and use channel `#xxx08:[code]`**.
  * This editor has **no UI for inserting mid-song BPM changes**. Existing BPM change lines in a file are read into the grid and
    written back **verbatim** on save. Because `#xxx03` lines are also left intact rather than converted to `08`,
    charts using `03` (including those imported from keyboard BMS) must be rewritten to `#BPMxx` + `#xxx08` in a text editor for the game to apply them.

---

## 📝 5. Example Muse Dash BMS Text

```bms
#TITLE Muse Dash Custom Track
#ARTIST Modder
#BPM 135
#BPM01 160

* WAV definitions: leading 6-digit UID specifies monster type
#WAV01 010101_small_ground.wav    <-- Regular ground enemy
#WAV02 010201_hold_ground.wav     <-- Ground hold (digits 3–4 are 02)
#WAV03 010401_sandbag.wav         <-- Masher (digits 3–4 are 04)
#WAV04 000201_hp_heart.wav        <-- Heart (first 4 digits are 0002)

* Measure 001: Ground enemy tap and hold (channel 13)
#00113:0100020000000200

* Measure 002: Speed up to BPM 160 via channel 08
#00208:01000000
```
