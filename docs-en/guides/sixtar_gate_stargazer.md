[한국어](../../docs/guides/sixtar_gate_stargazer.md) · [English](sixtar_gate_stargazer.md) · [日本語](../../docs-ja/guides/sixtar_gate_stargazer.md) · [简体中文](../../docs-zh-CN/guides/sixtar_gate_stargazer.md)

> This is a translation of the Korean document.

# Sixtar Gate: STARGAZER BMS Authoring & Integration Guide

Based on `src/Bms/BmsChart.cs`, `HookNoteProbes.BmsInject.cs`, and `docs/REFERENCE_BMS_CONVERSION.md` from the actual mod project `H:\source\repos\STARGAZER custom chart`, this document explains **the rules for authoring BMS charts to inject into STARGAZER**.

> [!WARNING]
> **Direct authoring (exporting) custom charts for this game has not been measured in the editor yet.**
> Files authored following the rules below will work in-game, but long-note (filename-based) pair checking is implemented exclusively for Muse Dash (`hwa2`).
> See **[⏱️ Chart Authoring Time](../issues/authoring_time.md)** for related analysis.

---

## 🧭 1. STARGAZER Channels ↔ Direction Mapping (`BmsChannelLaneOrder`)

STARGAZER uses a 4-way rotating lane system (Top / Right / Bottom / Left). `STARGAZER custom chart` maps BMS channels **clockwise starting from channel 16 (Top)**.

| BMS Editer Lane ID | BMS Channel | STARGAZER In-Game Direction | Notes |
|:---:|:---:|:---:|:---|
| **16** | `#xxx16` | **Top** | Reference start |
| **12** | `#xxx12` | **Right** | 90° clockwise |
| **13** | `#xxx13` | **Bottom** | 180° clockwise |
| **11** | `#xxx11` | **Left** | 270° clockwise |

> [!IMPORTANT]
> * In code, `BmsChannelLaneOrder = { 16, 12, 13, 11 }`.
> * Notes placed on any other channel (`14, 15, 18`, etc.) are automatically skipped by the parser, and per-channel skip counts are logged.
> * Therefore, when authoring charts for STARGAZER in BMS Editer, use **only the 4 lanes `16, 12, 13, 11`**.

---

## 🎯 2. Long Note (Hold) Authoring Rules — Based on `#WAV` Filenames

Instead of numeric sound IDs, the STARGAZER mod identifies long-note start/end via **keywords in the filename registered under `#WAV`**.

| Filename Condition (case-insensitive) | Detected Note Type | Il2Cpp `NoteProperty.linked` |
|:---|:---:|:---:|
| `hold` + (`시작` or `start`) | **HoldStart** | `StartPoint` |
| `hold` + (`끝` or `end`) | **HoldEnd** | `EndPoint` |
| Any other filename | **Normal (regular tap)** | `None` |

### Long Note Example
```bms
#WAV01 normal.wav
#WAV02 hold_start.wav      <-- contains 'hold' and 'start' (HoldStart)
#WAV03 hold_end.wav        <-- contains 'hold' and 'end' (HoldEnd)

* Place a long note on Right (channel 12) in measure 005:
#00512:0200000003000000
```
* `HoldStart` and `HoldEnd` must form pairs on the same lane.
* Cross-measure holds (spanning across measures) also split their start and end into separate `Area` objects and inject cleanly.

---

## 📐 3. Position Mapping Principle — Lossless Fraction Preservation

* STARGAZER's engine does not compute time in seconds; it treats a measure as an `Area` (4 beats) and directly uses **fractional relative positions (`BeatIndex / BeatSplit`)**:
  $$\text{beatIndex} = \frac{\text{slot index} \times \text{beats per measure}}{\text{GCD}}, \quad \text{beatSplit} = \frac{\text{slot count}}{\text{GCD}}$$
* Because zero floating-point rounding error occurs, snapping notes onto grid subdivisions (16-split, 24-split, etc.) in BMS Editer places them on the in-game track with 100% precision.

---

## ⚠️ 4. Caveats & Limitations

* **Audio File**: BGM channel (`#xxx01`) is ignored; audio uses a single `music.ogg` file inside the song folder.
* **Fixed Tempo**: The current mod engine reads only the single `#BPM nnn` header and does not support mid-song BPM changes (`#xxx03`, `#xxx08`), measure-length changes (`#xxx02`), or `#STOP`, so author charts in fixed 4/4 time.
