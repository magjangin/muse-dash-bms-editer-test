[한국어](../../docs/guides/keyboard_bms_downmix.md) · [English](keyboard_bms_downmix.md) · [日本語](../../docs-ja/guides/keyboard_bms_downmix.md) · [简体中文](../../docs-zh-CN/guides/keyboard_bms_downmix.md)

> This is a translation of the Korean document.

# 🎹 Keyboard BMS → Muse Dash 2-Lane Import (Downmix)

> [!NOTE]
> * Written: **2026-09-21** (feature added: 2026-09-20)
> * Status: **Code complete · Passed 20 measured songs · Live in-game playtest pending** (→ [§7](#7--not-yet-verified))
> * Code: 5 files in [`Services/Downmix/`](../../muse%20dash%20bms%20editer/Services/Downmix) (reader `KeyboardChartReader` · planner `LanePlanner` · folder `DownmixEngine` · keysound `MuseDashKeyResolver`) ·
>   [`MainWindowViewModel.Downmix.cs`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Downmix.cs) ·
>   32 tests in [`DownmixTests.cs`](../../muse%20dash%20bms%20editer.Tests/DownmixTests.cs) ·
>   [`DownmixRealChartTests.cs`](../../muse%20dash%20bms%20editer.Tests/DownmixRealChartTests.cs) (runs a real chart all the way through grid rendering and save) ·
>   Organic CLI helpers [`tools/downmix_variety_master.py`](../../tools/downmix_variety_master.py) · [`tools/convert_circle_cover.py`](../../tools/convert_circle_cover.py)

Opens a **keyboard-style BMS (4K/5K/7K)**—tens of thousands of which already exist online—and folds it into Muse Dash's two lanes
(**ground `13` · air `14`**). You don't have to place the rhythm by hand from scratch.

> [!IMPORTANT]
> **What comes out is a rhythm skeleton, not a finished chart.**
> Keyboard BMS files contain **zero information** about Muse Dash note types such as hearts, obstacles, ghosts, or bosses.
> The converted result consists solely of normal notes and holds; a human adds note types on top.

---

## 0. One-Line Summary

| Question | Answer |
|:---|:---|
| Where is it? | **Edit (E) menu → `Import Keyboard BMS (Downmix)...`** |
| What do I need? | **Just one source keyboard BMS.** No Muse Dash chart or WAV files required |
| What comes out? | Normal notes and holds on lanes `13` & `14`. Title, BPM, BPM changes, and measure lengths are imported too |
| Audio & video? | **Opened together if present in the source folder** (`.ogg`, `.mp4`, etc.). Since the source chart matches that audio, you can listen right away |
| Keysounds? | Auto-generates and attaches Muse Dash note **definitions** (6 `#WAV` lines) |
| Note SFX files? | **Separate.** Does not create or copy actual WAV audio files (→ [§5](#5-auto-generated-keysound-definitions)) |
| Undoable? | **Yes. One `Ctrl+Z`** reverts notes and headers back to before import (opened audio/video stays loaded) |

---

## 1. How to Use

1. **Edit (E)** → `Import Keyboard BMS (Downmix)...`
2. Pick a source file (`.bms`, `.bme`, `.bml`, `.pms`).
3. If the current document has notes, a **confirmation dialog** appears — *"Delete all N notes and replace with converted results?"*
4. A **result dialog** reports ground/air note counts, hold pairs, lane mapping (plus adjusted lanes), moved/dropped counts, and pair-check summary.
5. If you don't like it, press **`Ctrl+Z` once** — notes and headers revert (opened audio/video stays loaded).

> **Whole-folder media loading (2026-09-21).** Looks for audio (`.ogg`) and video in the same folder as the chosen chart and opens them together.
> Selection follows the same rules as Open Folder — a file matching the folder name first, otherwise first alphabetically
> ([`FolderMedia`](../../muse%20dash%20bms%20editer/Services/FolderMedia.cs)). No files are copied.
> Even if the audio is corrupt, **the import does not fail** — the notes still load and the reason is shown in the result dialog.

> [!CAUTION]
> **Import overwrites the current chart.** It does not layer on top of existing notes.
> Layering would make it impossible to tell which notes came from conversion, and after import `CurrentFilePath` is cleared so you never accidentally overwrite an existing chart.
> (The older pre-0.1.3 duplicate-note writer bug has been fixed → [muse_dash_specialization.md §2-2](../plans/muse_dash_specialization.md).)

### Rejection Cases

| Message | Meaning |
|:---|:---|
| *"No keyboard notes found in that file"* | No notes on 1P keyboard channels (`11–19`) |
| *"A BMS with conditional branches must have its branch resolved first..."* | `#RANDOM`/`#IF` chart; import a resolved single-branch file |
| *"Conversion result is empty"* | All keyboard notes were filtered out |
| *"Stopped import because confirmation dialog could not be shown"* | Never overwrites without confirmation |

---

## 2. What Gets Read

### 2-1. Keyboard Channels — Left-to-Right Screen Order

| Left ← | | | | | | | → Right |
|:---:|:---:|:---:|:---:|:---:|:---:|:---:|:---:|
| `16` | `11` | `12` | `13` | `14` | `15` | `18` | `19` |

`16` (scratch) is treated as **leftmost**. This ordering directly drives lane distribution ([§3](#3-where-notes-fold--lane-distribution)).
**2P lanes (`21–29` · `61–69`) are skipped** — Muse Dash has nowhere to put them. Noted once in the result dialog.

### 2-2. Long Notes — Read Strictly as Start & End Notes

Source games (STARTRAIL, STARGAZER, GUNVOLT, etc.) encode long notes as **start notes and end notes placed on keyboard channels**.
Which note is start vs. end is determined by keysound value or `#WAV` filename, as defined in the game profile (→ [§2-3](#2-3-game-profiles--games-that-encode-long-notes-on-keysounds)).

Two standard BMS long-note notations are **not read**:

| Notation | Behavior | Why |
|:---|:---|:---|
| **Channels `51–59`** | Skipped; skipped count shown in result dialog | Ignored by those source games. Reading them would create **holds that never existed in-game** |
| **`#LNOBJ xx`** | Ignored; slots with key `xx` remain normal notes | Likewise ignored by those source games |

Charts from unrecognized games output **only normal notes** with no holds.

> **Changed 2026-09-21.** Initially both notations were parsed as long notes. Across all 20 measured songs neither appeared once
> (all 165 holds came via game profiles), and if a game-folder chart happened to contain them it could fabricate non-existent holds, so they were removed. After removal, all 20-song stats remain identical to [§6](#6--measurements-re-measured-2026-09-21).

### 2-3. Game Profiles — Games That Encode Long Notes on Keysounds

Several rhythm games encode long notes **in keysounds rather than channels**. Because those rules already live in
[`Profiles/*.json`](../../muse%20dash%20bms%20editer/Profiles) alongside `HoldPairingEngine`,
**the downmixer borrows them directly instead of duplicating rules.**

```
Chart path → GameProfileCatalog.DetectFromPath (detect game from folder name)
           → HoldPairingEngine.Pair with that game's rules
           → Tag paired notes as long-note start/end
           → Downmixer converts to Muse Dash holds
```

| Game | How long notes are encoded | Basis |
|:---|:---|:---:|
| Sixtar Gate: STARTRAIL | Keysound value `02` = start · `03` = end | Source |
| GUNVOLT RECORDS Cychronicle | Keysound code `02` = start · `19` = end · Fairy `11–18` → `1A`/`1B` | Source |
| Sixtar Gate: STARGAZER | `#WAV` filename | Assumed |
| DEFLATE · UNBEATABLE | `#WAV` filename | Source |

Three judgment calls made here:

* **Gates are not converted to holds.** STARTRAIL gates (`04`/`05`) are stage open/close effects, not notes the player holds. GUNVOLT fairies *are* player notes and are converted.
* **Cross-channel pairs are dropped.** Pairs spanning across lanes like gates cannot be represented as Muse Dash holds.
* **Unknown games do not interpret keysound values.** In generic BMS, keysound `02` is just another sound—reading it as a hold would **invent phantom holds**. Locked down by unit tests.

All dropped items are reported in the result dialog.

---

## 3. Where Notes Fold — Lane Distribution

**If a profile specifies that game's screen layout, it is followed.** Channel-number guessing is used only as a fallback.

### 3-1. When a Game Profile Specifies Layout (Added 2026-09-21)

| Game | Ground `13` | Alternating | Air `14` | Source Reference |
|:---|:---|:---:|:---|:---|
| **GUNVOLT RECORDS Cychronicle** | `16` `11` `12` (left 3 lanes) | — | `14` `15` `18` (right 3 lanes) | `(Lane, IsLeft)` in `ChannelToLaneMap` |
| **Sixtar Gate: STARTRAIL** | `16` `11` `12` | `13` | `14` `15` `18` | `LaneMapping` `16`=0 … `18`=6 (left → right) |
| **Sixtar Gate: STARGAZER** | `13` (bottom) | `12` (right) · `11` (left) | `16` (top) | `BmsChannelLaneOrder` — **4-way**, not left/right |
| **DEFLATE** | `11` `12` `13` | `14` | `15` `18` `19` | `bms-custom` 7-key left → right order (excl. scratch) |
| **UNBEATABLE** | `11` | `12` `13` | `14` | 5-key layout (excl. `18` turn-event channel) |

Values live in the `downmix` block of [`Profiles/*.json`](../../muse%20dash%20bms%20editer/Profiles), with rationale recorded under `source`.
All 5 currently supported game profiles define `downmix` layouts; only generic 4K/5K/7K BMS charts fall back to §3-2 below.

> The first line of the result dialog tells you which rule was used —
> `Lane mapping (GUNVOLT RECORDS Cychronicle layout): 16 → Ground · 11 → Ground · …`

> [!IMPORTANT]
> **Channels not read as notes by that game are dropped.** GUNVOLT ignores `13`; STARGAZER ignores `14`, `15`, and `18`.
> Turning those lines into notes would create **notes that don't exist in the game**.
> The dropped count is shown in the result dialog.

### 3-2. Without a Profile — Guess by Channel Number

**Left half → Ground, Right half → Air, odd middle key → Alternating.** `16` is always Ground.

| Source | Ground `13` | Alternating | Air `14` |
|:---|:---|:---:|:---|
| **4K** (`11–14`) | `11` `12` | — | `13` `14` |
| **5K** (`11–15`) | `11` `12` | `13` | `14` `15` |
| **7K** (`11–15`, `18`, `19`) | `11` `12` `13` | `14` | `15` `18` `19` |
| Scratch | `16` | — | — |

> Even if some keys are empty, **physical left/right positions are preserved**. Compressing unused channels would change lane assignments from song to song in the same game.

**Why split left vs. right?** Mapping left hand / right hand directly to ground / air turns left-right keyboard trills into
**ground-air alternating hits** in Muse Dash instead of collapsing into single-lane jackhammers.

### 3-3. If Still Skewed — Switch the Heavy Lane to Alternating

Even with accurate layouts, **if the source chart heavily favors one hand**, the output skews.
In measurements, a single scratch/gate lane accounted for **43%** of an entire song's notes (`16` in *rise*).
Folding directly would turn it into nonstop ground mashing—**difficulty that didn't exist in the original**.

So one balancing pass runs at the end:

```
If ground ratio is outside 45–55%:
  → Pick the single heaviest lane on the overloaded side and switch it to alternating
  → Re-measure; stop if balance does not improve
```

* **Never flips a lane wholesale to the opposite side.** Doing so just recreates the same jackhammer on the other lane.
  Switching to alternating turns single-lane streams into ground-air alternation—**the actual pattern played in Muse Dash**.
* Picks the heaviest lane first, breaking ties by channel number. **Deterministic: running the same chart again always produces the exact same output.**
* Adjusted lanes are logged in the result dialog and labeled like `16 → Alternating (skew fix)` to distinguish them from layout-defined alternating lanes.

> [!NOTE]
> **Effect (20 measured songs):** Ground ratio improved from **72.1% → 50.7%**, with **all 20 songs** landing within 45–55% (`47.8%–54.8%`).
> Note counts, hold counts, and dropped counts **did not change by a single note**, while lane collisions (moves) dropped from 1,088 to **756**.

---

## 4. What Moves and What Drops

Muse Dash has **only two hands (ground and air)**. Copying 3–5-key chords verbatim creates unplayable patterns.

| Situation | Action |
|:---|:---|
| Target lane's **slot is already taken** | **Move to the opposite lane** (*Moved* in result dialog) |
| Opposite lane is also taken | **Drop** — 3+ simultaneous notes (*Dropped* in result dialog) |
| **A hold is passing through** that lane | Cannot place anything; one hand cannot hold two things |
| Holds overlap and block both lanes | **Drop that hold** |
| **Zero-length** hold | Drop |

Hold starts and ends are **always emitted on the same lane**. Because Muse Dash determines start vs. end by **order** on a channel,
having another hold slip in between produces `Start · Start · End · End` and flips every pair after it.
Thus, the overlap rules double as a **pair safety guard**—tests feed every converted result straight into the pair checker to confirm 0 errors.

---

## 5. Auto-Generated Keysound Definitions

Import keeps the source `#WAV` table intact (referenced by BGM) and **writes 6 new Muse Dash note definitions into free slots.**

| Use | UID | Filename |
|:---|:---:|:---|
| Ground normal | `011001` | `1번 씬 wav폴더\011001_일반 노트1 지상 노멀_dt1.48.wav` |
| Air normal | `011004` | `1번 씬 wav폴더\011004_일반 노트1 공중 노멀_dt1.48.wav` |
| Ground hold start / end | `010201` | `...\010201_홀드 지상 시작 노트_dt1.48.wav` · `...끝 노트...` |
| Air hold start / end | `010204` | `...\010204_홀드 공중 시작 노트_dt1.48.wav` · `...끝 노트...` |

* **Scene is fixed to `01`**, and speed follows **Import Note Speed** (1–3, default 1) in the **Edit (E)** menu. To use another scene or speed, use Change Section Scene / Change Speed in 🧰 Search or the Keysound Palette after importing.
* *Start*/*End* in filenames **does not determine pairing**; pairing is determined by order on the same channel (→ [muse_dash.md](muse_dash.md)). Names are for human readability.
* Source **keyboard data lines and `#LNOBJ`/`#LNTYPE` headers are stripped from preserved lines** so keyboard channels don't leak out when saving.

> [!WARNING]
> **Audio files are separate.** This feature creates only note **definitions**.
> For sound in preview and in-game, that scene's **WAV folder must sit next to the chart folder**.
> Audio files themselves are neither generated nor copied.

### 5-1. Organic Presentation CLI Pipeline (`tools/`, v0.2.2+)

While the built-in converter generates a pure rhythm skeleton, standalone Python CLIs used for actual in-game custom chart production are also included under `tools/`:

* **[`tools/downmix_variety_master.py`](../../tools/downmix_variety_master.py)**: Generates `hwa2.bms` with 2–3-hit phrase clustering (suppressing mechanical 1:1 zigzags), avoidance of gear-hitting overlaps, per-measure motion direction consistency, 12–16-measure section themes, boss choreography, and climax scene transitions (supports both 2-digit and 3-digit `#WAV` inputs).
  ```bash
  python tools/downmix_variety_master.py --input chart.bms --output hwa2.bms --template template.bms --title "Song Title" --artist "Artist" --bpm 150 --scene 6 --climax-measure 115 --climax-scene 2
  ```
* **[`tools/convert_circle_cover.py`](../../tools/convert_circle_cover.py)** (requires `Pillow`): Validates decoding of `cover.png` in song folders, backs it up as `cover_orig.png`, and applies a centered 1:1 square crop + 4× supersampled circular mask for the in-game disc UI.
  ```bash
  python tools/convert_circle_cover.py "H:\...\song_folder1" "H:\...\song_folder2"
  ```

---

## 6. 📊 Measurements (Re-measured 2026-09-21)

Test `실제_건반_차트를_변환해도_짝이_맞는다` runs across both folders below and **feeds every converted chart into the pair checker.**

```
H:\Sixtar Gate STARTRAIL custom mode\hwa                    (15 songs)
H:\steam\steamapps\common\GUNVOLT RECORDS Cychronicle\hwa   (5 songs)
```

| Song | Keyboard Notes | → Notes | Ground | Air | Ground % | Holds | Moved | Dropped | Pair Errors |
|:---|---:|---:|---:|---:|---:|---:|---:|---:|:---:|
| Discotic Night | 557 | 497 | 250 | 247 | 50.3% | 2 | 52 | 56 | **0** |
| Lovely | 483 | 452 | 222 | 230 | 49.1% | 10 | 42 | 27 | **0** |
| MARENOIA | 392 | 341 | 168 | 173 | 49.3% | 15 | 20 | 25 | **0** |
| blue | 362 | 349 | 178 | 171 | 51.0% | 10 | 42 | 13 | **0** |
| il vento d'oro | 1172 | 1116 | 534 | 582 | 47.8% | 24 | 126 | 26 | **0** |
| press start | 527 | 465 | 227 | 238 | 48.8% | 4 | 41 | 62 | **0** |
| rise | 521 | 520 | 255 | 265 | 49.0% | 22 | 25 | 1 | **0** |
| so cute | 308 | 300 | 153 | 147 | 51.0% | 0 | 33 | 8 | **0** |
| どりーむもーど | 556 | 544 | 271 | 273 | 49.8% | 3 | 53 | 12 | **0** |
| みむかｩわナイストライ | 610 | 593 | 308 | 285 | 51.9% | 0 | 43 | 17 | **0** |
| シルエット | 1082 | 1055 | 542 | 513 | 51.4% | 9 | 87 | 27 | **0** |
| 남자를 몰라 | 690 | 676 | 338 | 338 | 50.0% | 5 | 51 | 14 | **0** |
| 네 마음을 해킹 | 719 | 708 | 343 | 365 | 48.4% | 4 | 53 | 11 | **0** |
| 미소의 세상 너에게만 | 258 | 254 | 125 | 129 | 49.2% | 6 | 5 | 4 | **0** |
| 하얀 그리움 | 639 | 619 | 325 | 294 | 52.5% | 14 | 51 | 14 | **0** |
| shut up | 361 | 361 | 189 | 172 | 52.4% | 12 | 8 | 0 | **0** |
| summertime (Arrange ver.) | 227 | 227 | 124 | 103 | 54.6% | 3 | 0 | 0 | **0** |
| zero two | 573 | 573 | 307 | 266 | 53.6% | 15 | 12 | 0 | **0** |
| どりーむもーど (GUNVOLT) | 362 | 362 | 195 | 167 | 53.9% | 4 | 0 | 0 | **0** |
| みむかわナイストライ (GUNVOLT) | 487 | 487 | 267 | 220 | 54.8% | 3 | 12 | 0 | **0** |
| **Total (20 songs)** | **10,886** | **10,499** | **5,321** | **5,178** | **50.7%** | **165** | **756** | **317** | **0** |

### Four Takeaways

* **96.4% survival rate** (10,886 → 10,499). All 317 dropped notes were **3+ simultaneous chords**.
  Lowest survival was MARENOIA (87.0%) & press start (88.2%); highest was rise (99.8%).
* **0 dropped notes across all 5 GUNVOLT songs** — minimal chords mean lossless 1:1 folding.
* 🟢 **Balanced in three steps:**

  | Step | Ground % | Moved |
  |:---|---:|---:|
  | Guess by channel number (2026-09-20) | 76.9% | 1,330 |
  | Follow game layout (2026-09-21) | 72.1% | 1,088 |
  | **Switch skewed lanes to alternating** (current) | **50.7%** | **756** |

  **All 20 songs landed within 45–55%** (lowest: il vento d'oro 47.8% · highest: みむかわナイストライ 54.8%).
  Across all three steps, **note counts, hold counts, and dropped counts never changed**—the same notes simply moved to better lanes,
  while lane collisions (moves) dropped by **nearly half**.
* **All 5 GUNVOLT songs are lossless** — 0 drops, and 3 of them had 0 moves too.
* **Hold bodies actually render.** Imported *rise* and verified rendered grid pixels (`DownmixRealChartTests`), plus save → reopen round-trip with 0 pair issues.

---

## 7. ⬜ Not Yet Verified

| # | Unknown | How to verify |
|:---:|:---|:---|
| **U-1** | **Converted results haven't been playtested inside the game yet.** Pair checking reports 0 errors and grid rendering works, but *playability* is another question | Put one song into Muse Dash and play it start to finish |
| ~~U-2~~ | ✅ **Resolved 2026-09-21.** Ground skew improved 76.9% → 72.1% → **50.7%**, all 20 songs within 45–55% ([§3-3](#3-3-if-still-skewed--switch-the-heavy-lane-to-alternating)). The remaining question *"are alternating-converted patterns fun to play?"* closes together with U-1 | — |
| U-3 | **How much authoring time actually drops** — In [authoring_time.md](../issues/authoring_time.md) 2026-10-19 measurement, a 479-note chart dropped to ~2 hours (combined effect of pair checker, `Ctrl+Z`, downmix, note icons) | Separate measurement needed for downmix alone |
| U-4 | Keyboard charts with heavy BPM changes / time signature changes | Convert one such chart and verify grid vs. audio sync |

---

Related documents: [muse_dash.md](muse_dash.md) (Muse Dash channels, UIDs, pairing rules) ·
[sixtar_gate_startrail.md](sixtar_gate_startrail.md) · [gunvolt_records_cychronicle.md](gunvolt_records_cychronicle.md) (source game rules) ·
[authoring_time.md](../issues/authoring_time.md) (authoring time logs) · [known_issues.md](../issues/known_issues.md) (remaining work)
