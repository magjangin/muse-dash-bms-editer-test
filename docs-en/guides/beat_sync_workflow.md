[한국어](../../docs/guides/beat_sync_workflow.md) · [English](beat_sync_workflow.md) · [日本語](../../docs-ja/guides/beat_sync_workflow.md) · [简体中文](../../docs-zh-CN/guides/beat_sync_workflow.md)

> This is a translation of the Korean document.

# Beat Sync Workflow Guide (Waveform · BPM · Playback Speed)

A guide to aligning measure lines with the beats of a song while viewing the audio waveform.
It covers what to suspect and in what order to adjust when **"the beat looks off on the waveform."**

Related documents: [bpm_sync_principles.md](../architecture/bpm_sync_principles.md) (principles) · [grid_specification.md](../specifications/grid_specification.md) (grid rules)

---

## 📌 First Things First: What Stays Fixed and What Moves

| Target | When you change BPM |
|------|---------------|
| Background audio waveform | **Never moves.** Song duration and waveform shape stay unchanged |
| Measure lines · Beat lines | **Expand and contract.** Higher BPM makes them denser |
| Notes already placed | **Move together** with the grid |

In other words, this task is **aligning the grid onto a fixed waveform**.
You do not fit the waveform to the grid—you fit the grid to the waveform.

Your visual reference is **where waveform amplitude spikes** (strong transients like kicks and snares).

First check the **Grid-fit advice** below `#BPM` in the right panel (→ [Editor Manual §8](editor_manual.md#8-header-and-grid-settings)).
If it says "Safe to align by waveform," use the waveform; if it says **"Listen by ear while aligning," do not trust the waveform—lower the playback speed as shown below and align by ear.**

> Previously, vertical onset (attack) lines were drawn over the waveform. On songs where the audio fits the grid yet the lines looked off (such as *With*),
> they clouded judgment, so they were removed. Onsets are now used solely as input for ⚡ Auto-fit Offset.

Next to measure lines (thick white lines), **the measure number and timestamp in seconds** appear as `#003 (5.7600s)`.
These numbers are the input for the BPM calculation below.

---

## 🎚️ Core Technique: Lower Playback Speed and Listen When Off-Beat

By looking at the waveform alone, you can tell **"it's off," but rarely "by how much or in which direction."**
Each waveform bar is 12.5 ms wide, and no amount of zooming lets you see finer detail than that.
Yet the timing errors that actually matter are usually 10–30 ms.

**This is where the "Playback Speed" slider (0.1x – 1.0x) in the right panel comes in.**

Lowering playback speed stretches the **absolute duration of any timing error**.
A 20 ms drift at 1.0x just feels "slightly weird," whereas at 0.25x it becomes 80 ms—
you can clearly hear **"the note hits first and the kick comes after."**

### Choosing a Speed

| Speed | When to use |
|------|-----------|
| **1.0x** | Overall flow check. Spot sections that feel off while listening through the song |
| **0.5x** | Verify that measure start lines line up with kicks. Most BPM tuning finishes here |
| **0.25x** | When you need to tell early vs. late at 16th-note resolution |
| **0.1x** | Tuplets, snare rolls, or spots that drift only momentarily |

### How to Use It

1. Click on the waveform (or drag with the middle mouse button) to set the playback position.
2. Press `Space` to play.
3. You can adjust the speed slider **even while playing** (continues at the new speed after an 80 ms debounce).
4. Once you confirm the drift, press `Space` or click the grid/waveform to stop, then adjust the BPM.

### What changes when you lower playback speed

| | What happens | Why |
|---|---|---|
| **Background audio (OGG) pitch** | **Drops along with speed.** Sounds like slowing down a tape | Slowing is achieved by lowering the playback device sample rate, so pitch drops too |
| **Keysounds (`#WAV`)** | Play at **original speed and original pitch** | Keysounds go through a separate mixer and are unaffected by playback speed |
| **Video (BGA)** | Slows down at the same speed | |
| **Chart data** | **Nothing changes** | Playback speed is only "listening speed." It does not affect note positions, BPM, or saved output |

Having only the background audio slow down while keysounds stay crisp is actually an **advantage**.
Crisp keysounds sit on top of the stretched background track, making any mismatch immediately obvious.

However, **do not judge the beat by the pitch of the background audio.** Because pitch is lowered, the song sounds unfamiliar.
Judge strictly by **the exact moment the hit begins**.

> 🚫 **Never place notes by feel while playback speed is lowered.**
> Playback speed is only listening speed; the chart's timeline is unchanged. Always place notes relative to the grid,
> and use playback speed **only to verify alignment**.

---

## 🔍 When It Still Doesn't Match: Diagnose by Symptom

When you listen at lower playback speed, **the shape of the drift** becomes clear. Different shapes have different causes.

### 1. Shifted by a **constant amount** from start to finish

The entire song is shifted early or late as a whole. **This is not a BPM problem.**
The silence at the start of the audio file (offset) does not match the start of measure 0.

If you try to fix this by tweaking BPM, the start will match and the end will drift—**do not touch BPM.**

You can immediately measure the shift with the **"Audio Offset" slider (−200 to +200 ms)** and **⚡ Auto-fit Offset** in the right panel. Auto-fit picks the value where audio onsets (not drawn on screen) best snap onto a 16th-note grid
(since it only checks the base `#BPM`, for songs with BPM changes it is more accurate to measure within the first BPM section).

> [!WARNING]
> **The offset value is used inside the editor only.** It is saved as an editor-only line `#BMSEDITER_OFFSET`,
> and the Muse Dash mod does not read it. If you place notes with a non-zero offset, **sync in-game will be off by that many ms.**
> (→ [Note: Audio offset is not applied in-game](#-note-audio-offset-is-not-applied-in-game))

Therefore, use offset as **a ruler to measure "how far off it is,"** actually fix the shift with one of the two methods below,
then **reset the slider back to 0** ("Reset 0").

| Measured offset | Editing the audio (recommended) | Absorbing into measure 0 length |
|:---:|:---|:---|
| **+X ms** (audio beat is earlier than grid) | Prepend X ms of silence to the audio | Set `#00002:` to `1 − X ÷ (1 measure ms)` |
| **−X ms** (audio beat is later than grid) | Trim X ms from the start of the audio | Set `#00002:` to `1 + X ÷ (1 measure ms)` |

* **Edit the audio (recommended)** — In an audio editor, trim the start or prepend silence so the first beat lands on the grid.
  Since the game must use the same audio the editor sees, use the edited audio directly.
* **Absorb into measure 0 length** — Open the `.bms` in a text editor and add `#00002:` (measure length multiplier).
  This editor **reads channel `02` and reflects it on the grid**, so reopening will show the shifted grid.
  For example, if one measure is 2 s (2000 ms) and the offset is −250 ms, use `#00002:1.125`.
  (Only usable when measure 0 is empty and the song starts at measure 1.)

### 2. The start aligns, but it **gradually drifts later on**

The decimal part of the BPM is wrong. This is the most common case.
Many songs labeled `150` are actually `149.9812`.

**Read the timestamp on a measure-line label and calculate it.**

1. Find a distant, unmistakable landmark in the song (e.g., the first kick of measure 32).
2. Play at 0.25x speed to check at what exact second that kick occurs (refer to the measure label seconds where you click the waveform).
3. Calculate:

$$\text{BPM} = \frac{240 \times \text{Measure Number}}{\text{Actual Time of That Measure (seconds)}}$$

Example: if measure 32's kick lands at 51.20 s → `240 × 32 ÷ 51.20 = 150.0`.
If at 50.80 s → `151.18`.

The `#BPM` box accepts **up to four decimal places**. Enter the calculated result directly.
Once entered, the grid flashes green once and redraws.

> The farther the measure you use as a reference, the more accurate the calculation. Measuring at measure 4 amplifies error by 8×.

### 3. Suddenly goes out of sync **starting from a specific point**

Something at that spot alters the timeline.

| Cause | Channel | Does this editor read it? |
|------|------|------------------|
| BPM change (integer) | `#xxx03` | ✅ Yes. Reflected in grid, notes, and keysounds |
| BPM change (extended, decimals allowed) | `#xxx08` + `#BPMxx` | ✅ Yes |
| Time signature change | `#xxx02` | ✅ Yes |
| **Stop (`#STOP`)** | `#xxx09` + `#STOPxx` | ❌ **Not supported yet** |

The first three align automatically if present in the file.
**Only charts containing `#STOP` are an exception.** From the stop point onward, the grid is drawn **early by the stop duration**.
(The file is not harmed—saving writes the original lines back verbatim; only the screen display appears shifted.)

For charts with `#STOP`, align and check **the sections before and after the stop separately**.

### 4. Waveform peaks are completely missing or overly dense

The waveform and auto-fit onsets are **estimated from amplitude rate of change**, not from sheet music.

* Sections with pads, strings, or heavy reverb → volume changes smoothly, so **almost no peaks show**
* Sections with distorted guitar or heavy noise → **everything looks like a peak**

Do not force alignment in an unreliable section—**move to a section with clear kicks and align there.**
Since BPM applies to the whole song, aligning in any reliable section gives the same result.

---

## 👀 Display Settings That Help Visual Alignment

| Setting | What changes |
|------|-----------------|
| **Vertical Zoom** (1 – 32) | Stretches the timeline. Higher values spread the same few seconds across more screen space |
| **Waveform Horizontal Zoom** (0.25 – 4) | **Amplitude multiplier** of the waveform. Raise it to spot kicks in quiet songs |
| **Beat / Measure** | Grid subdivision. Tuplet sections need `12/4` or `24/4` to match the grid |
| **Rotate to Horizontal View** | Lays the timeline horizontally. Useful if you prefer an audio-editor style view |

> The waveform bar time resolution is capped at **80 bars/sec (= 12.5 ms)**.
> No matter how high you set Vertical Zoom, you cannot see finer detail than that.
> **That is why, when your eyes hit the limit, you must lower playback speed and switch to your ears.**

---

## ✅ Practical Step-by-Step Checklist

1. Open the folder to load the chart and audio together.
2. Enter the listed BPM value into `#BPM` to start.
3. Watch the waveform to see **whether the first kick lines up with measure 0/start**.
   * Shifted uniformly → [Symptom 1](#1-shifted-by-a-constant-amount-from-start-to-finish) (measure with ⚡ offset, fix audio or measure 0 length, then reset offset to 0).
4. **Jump to a distant measure (32, 64…)** and check whether measure lines match the kicks.
   * Drifting apart → [Symptom 2](#2-the-start-aligns-but-it-gradually-drifts-later-on) (calculate decimal BPM).
5. Lower playback speed to **0.5x** and play that spot to verify by ear.
6. If still uncertain, lower further to **0.25x → 0.1x**.
7. Once aligned, return speed to **1.0x** and play through the whole song once to verify.
8. Start placing notes.

> If you edit BPM **after** placing notes, the notes move along with the grid.
> Positions relative to the music stay preserved, but **it is safer to finish BPM tuning before placing notes.**

---

## 📎 Note: Audio offset is not applied in-game

Offset shifts **only what comes from the audio** along the timeline.

| Changing offset | What happens |
|:---|:---|
| Waveform · Playback cursor | Shift by the offset (`+` moves later) |
| When keysounds trigger during playback | Move together with the shifted audio |
| Grid · Notes · Saved note positions | **Unchanged** |
| File | Appends one editor-only line such as `#BMSEDITER_OFFSET 22.9` (omitted when 0) |

The Muse Dash mod's BMS parser does not read this line (per mod source `muse dash test/Bms/`).
In-game, the song plays from 0 s and notes spawn at their exact grid positions.
So notes aligned on the waveform with an offset of **+X ms** will appear **X ms late** relative to the audio in-game (or early if `−`).

The offset is saved in the file solely so you see the same view next time you open it.
Before saving a file for the game, fix the audio or measure 0 length per the table above and reset the offset to 0.
