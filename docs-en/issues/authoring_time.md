[한국어](../../docs/issues/authoring_time.md) · [English](authoring_time.md) · [日本語](../../docs-ja/issues/authoring_time.md) · [简体中文](../../docs-zh-CN/issues/authoring_time.md)

> This is a translation of the Korean document.

# ⏱️ Chart Authoring Time — Warnings & Improvement Tasks

> [!WARNING]
> **You can create custom charts with this editor. However, it is still being polished.**
>
> Following each game's integration guide produces valid charts in-game. Saving is also safe (atomic save + immediate `.bak` + 10-generation `backups/`).
> Below are measured logs, an analysis of where that time goes, and **current improvement status & remaining tasks**.
> *(In a second measurement on 2026-10-19, 479 notes dropped by more than half to ~2 hours; measurements for the other 3 games remain to be done.)*

There is one reason for keeping this document: **"can be made" and "pleasant to use" are two different things.**
Reading only a guide shows the former; you only discover the latter after spending 4 hours actually using it.
We keep that fact right next to the guides.

---

## 📊 Measured Logs

| Date | Game | Scale | Time Taken |
|:---|:---|:---|:---|
| 2026-09-05 | **Muse Dash** | ~340 notes | **~4 hours** (notes as plain colored circles) |
| 2026-10-19 | **Muse Dash** (summertime (Arrange ver.)) | ~479 notes | **~2 hours** (with note icons visible, creator report; more notes than September yet 2 hours shorter) |
| — | Sixtar Gate: STARTRAIL | — | *Not tested yet* |
| — | Sixtar Gate: STARGAZER | — | *Not tested yet* |
| — | GUNVOLT RECORDS Cychronicle | — | *Not tested yet* |

> [!NOTE]
> **How to read the second row (2026-10-19).** Between the first row (September) and this one, the pair checker, `Ctrl+Z`, keyboard BMS import, and note images
> were all added. Therefore we **do not attribute the 4 hours → 2 hours drop solely to note images**.
> To isolate the effect of images alone, the same workflow would need to be timed without images (solid circles). The "Time breakdown" table below keeps the September baseline as-is.

### Time Breakdown (Estimated)

| Phase | Estimate | Notes |
|:---|:---:|:---|
| Audio · BPM · offset alignment | 20–30 min | First real use of ⚡ Auto-fit Offset |
| Preparing & registering `#WAV` filenames (UID) | 20–30 min | Separate file needed per object type |
| **Placing 340 notes** | **50–70 min** | 8–12 s per note including brush switching |
| **Long-note & masher pairing and debugging** | **40–60 min** | |
| **In-game verification → finding cause → returning** | **50–70 min** | 385 log lines on battle entry |
| Rework caused by lacking Undo | 20–30 min | |

**Placement itself took around an hour. Another two hours went into "checking whether they were placed correctly."**
Making note placement faster comes second to **making what was placed visible on screen.**

> [!NOTE]
> **Since 2026-09-20, four rows in the table above may look very different:**
> * **Audio · BPM · offset (20–30 min)** — Importing keyboard BMS reads BPM & tempo changes from the source and opens audio in the same folder together.
>   Because the source chart was authored to that audio, almost no beat syncing is needed (2026-09-21).
> * **Placing 340 notes (50–70 min)** — Importing keyboard BMS lays down the rhythm skeleton in one pass
>   ([🎹 Keyboard BMS Downmix](../guides/keyboard_bms_downmix.md)).
> * **Pairing and debugging (40–60 min)** — The pair checker catches breaks before launching the game (Item 2 below).
> * **Rework from no Undo (20–30 min)** — `Ctrl+Z` has been added (Item 3 below).
>
> **The per-phase breakdown table below is kept at the September baseline.** In the 2026-10-19 re-measurement, total time fell from 4 hours → 2 hours (479 notes), but per-phase timings were not recorded separately.

---

## 🔍 Where the Time Goes

### 1. Note Types Are Invisible on Screen

Several games **store note types in `#WAV` rather than on the note itself.**

| Game | Where note type is stored |
|:---|:---|
| Muse Dash | Leading **6-digit UID** of `#WAV` filename (`xx02xx` = hold, `xx04xx` = masher …) |
| STARGAZER | `#WAV` **filename** determines long notes |
| STARTRAIL | **Keysound value** (Note Value) |
| GUNVOLT | **Keysound code** (hexadecimal) |

Since **2026-09-20, this editor knows Muse Dash's rules**
([`Profiles/muse_dash.json`](../../muse%20dash%20bms%20editer/Profiles/muse_dash.json)).
Holds and mashers are paired and drawn **as bodies** on the grid (part of A-2).

> **However, notes themselves are still parsed without types.** Types are inferred from keysound filename (UID) purely to draw icons on top (solid dots without icons).
> [`BmsParser`](../../muse%20dash%20bms%20editer/Services/BmsParser.cs) still parses all keyboard channels as
> `NoteType.Normal`, keeping pairing as derived metadata layered on top
> (leaving notes untouched so original-file preservation never breaks).
> Per-type icons are covered separately in [note_circle_icon.md](../plans/note_circle_icon.md).

### 2. Pair Misalignment Only Surfaces After Launching the Game

In Muse Dash, holds and mashers follow **odd-numbered = Start, even-numbered = End on the same channel**
(mod's `BmsNoteMatcher`).

> [!CAUTION]
> **Inserting one hold in the middle flips Start ↔ End for every hold after it.**
> You fix measure 47, and everything breaks from measure 60 onward. Cause and symptom are far apart.

And the only place reporting this was **a single line in the game log**, and only for the last unmatched one per channel:

```
[BmsMatcher.Bug] Hold matching warning: failed to find pair (end note) for Tick ... on channel 13.
```

> [!NOTE]
> ✅ **Resolved 2026-09-20.** The editor now checks pairs after every edit (A-1).
> When a pair breaks, the inspector list appears on the right, and selecting a row jumps the grid to that measure.
> **Caught before launching the game.** Verified on 4 real charts with 0 issues on all four.

Previously, because the editor didn't know this rule, **it stayed silent until save.**
Validation was pushed entirely onto "launch the game," costing several minutes per round-trip.

### 3. ~~No Undo~~ → ✅ Added 2026-09-20

> Without Undo, you couldn't use bulk edits boldly. Instead you read confirmation dialogs carefully, made file copies,
> and visually re-checked results. **That defensive overhead clung to every step.**

`Ctrl+Z` / `Ctrl+Y` is now implemented ([known_issues.md Item C](known_issues.md#-c-undo--redo)).
The "20–30 min rework from no Undo" in the table above **needs to be re-measured in the next test.**
It should be much lower, though until measured it's an estimate rather than a number.

---

## 🎮 Per-Game Pain Points Expected

Since the other three haven't been authored end-to-end yet, these are **expectations** (will be updated once verified):

| Game | Measured | Particular concern |
|:---|:---:|:---|
| **Muse Dash** | ✅ 4 hours | Hold/masher **pairing rules**. UID overlap between `0004` (scene switch) and `xx=04` (masher) |
| **STARGAZER** | ⬜ | Identifies long notes by **filename**; same "invisible note type" issue expected as Muse Dash |
| **STARTRAIL** | ⬜ | Long-note channels (`02`/`03`) + gate open/close (`04`/`05`) are **outside editable channels**, preserved verbatim only |
| **GUNVOLT** | ⬜ | 8-way flicks (`03–0A`) and fairy arcs ride on **keysound codes**, likewise invisible on screen |

> [!NOTE]
> All four games share the same pattern: **"types live on the keysound side, and the editor doesn't know them."**
> So improvements can likely be solved with **one shared architecture** rather than per-game hacks → Proposal A below.

---

## 🛠️ Improvement Candidates (Under Consideration · Unconfirmed)

### A. Game Profiles — Teaching the Editor Game Semantics

Store keysound → note-type mapping rules in **JSON profile files** loaded by the editor.
Adding a game means adding a profile. A-1 through A-4 below all flow from this:

| # | Item | Details |
|:---:|:---|:---|
| ~~**A-1**~~ | ~~Pair Linter~~ | ✅ **Completed 2026-09-20.** Checks on every edit and lists broken pairs |
| **A-2** | **Per-Type Rendering** | 🔶 **More than halfway.** Holds & mashers render as bodies; others render as UID images if present (hearts, music notes, and scene switches now have images too) |
| **A-3** | **Drag-to-Place Long Notes** | Dragging start → end generates both paired notes automatically so pairs structurally never break |
| **A-4** | **Lane & Palette Profiles** | Hide unused lanes per game and group the palette by **meaning** instead of filename |

Cost-benefit order was **A-1 → A-2 → A-3**, so A-1 shipped first.
Most of A-2 (per-type icons) is now in place via UID images extracted from the game; remaining distribution questions are covered in [note_circle_icon.md](../plans/note_circle_icon.md).

### B. Editing Speed Itself

| # | Item | Why |
|:---:|:---|:---|
| ~~**B-1**~~ | ~~Undo / Redo~~ | ✅ **Completed 2026-09-20.** Essential before using other edits boldly |
| **B-2** | **Clipboard (Ctrl+C/X/V) · Mirror · Lane Rotate** | Currently only measure-level copy via Search |
| **B-3** | **A-B Section Loop Playback** | Eliminates scrubbing back every time a few measures are checked |
| **B-4** | **Drag Notes with Mouse** | Currently movement is select + arrow keys only |
| **B-5** | **Keyboard Entry · Real-Time Recording** | Easy to layer onto the existing 0.1–1.0x speed playback |

### C. Borrowing Existing Charts — Keyboard BMS Downmix

| # | Item | Details |
|:---:|:---|:---|
| ~~**C-1**~~ | ~~Keyboard BMS (4K/5K/7K) → 2-Lane Conversion~~ | ✅ **Completed 2026-09-20.** Pick one source file to fold into ground & air. Measured across 20 songs · 96.4% survival · **0 pair errors** → [🎹 keyboard_bms_downmix.md](../guides/keyboard_bms_downmix.md) |
| **C-2** | **Layering Types onto Converted Output** | Output contains **normal notes and holds only**; hearts, obstacles, and bosses are still added manually (→ A-2) |
| **C-3** | **Finish a Full Song from the Skeleton** | First recorded in the 2026-10-19 second measurement (*summertime (Arrange ver.)*, 479 notes = ~2 hours) |

> [!NOTE]
> **How this differs from "On Hold" below.** Onset auto-charting was shelved because *"onsets cannot detect long notes,
> and long notes were exactly what ate all the time."*
> Keyboard BMS files are **already human-authored charts**, so long notes are explicitly written in the file—it does not sidestep the real bottleneck.

### 🅿️ On Hold: Onset Auto-Charting

Automatic note placement from waveform onsets is **shelved.**
Because onsets only detect "when sound spikes," **they cannot detect long notes.**
Yet in the measurement above, long notes were what took the time—so it misses the core problem.

---

## 🚧 Workarounds in the Meantime

Ways to spend less time with the current editor:

* **Borrow a rhythm skeleton instead of placing from scratch.** If a keyboard BMS of the same song exists,
  use Edit (E) → `Import Keyboard BMS (Downmix)` to get ground & air placement in one shot,
  then layer note types (hearts, obstacles, bosses) on top → [🎹 keyboard_bms_downmix.md](../guides/keyboard_bms_downmix.md).
* **Always place long notes in complete start → end pairs; avoid inserting in the middle.** If you must insert later,
  **re-check every pair after that point**.
* Place hold-heavy sections **last**, so earlier edits don't scramble downstream pairs.
* ~~Keep separate file backups before big bulk edits.~~ With Undo (`EditHistory`) implemented, this workaround is no longer necessary.
  On save, [`SafeFileWriter`](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs) leaves the previous `<chart>.bms.bak` beside the chart while also keeping the latest 10 generations and initial `original.bms` under `%LocalAppData%\muse dash bms editer\backups\`.
* Keep game logs on **summary only** and enable Verbose only when needed.
  (From Muse Dash mod `0.10.5`, battle entry logs dropped from 385 lines → 5 lines.)

---

Related documents: [known_issues.md](known_issues.md) (all remaining work) · [beat_sync_workflow.md](../guides/beat_sync_workflow.md) (beat syncing)
