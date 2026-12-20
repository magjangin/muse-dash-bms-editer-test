[한국어](../../docs/issues/known_issues.md) · [English](known_issues.md) · [日本語](../../docs-ja/issues/known_issues.md) · [简体中文](../../docs-zh-CN/issues/known_issues.md)

> This is a translation of the Korean document.

# BMS Editor - Known Issues Requiring Verification

This document collects **suspected behaviors and confirmed bugs** found by reading through the codebase.
We verify them one by one through actual use, and completed items are logged in the [Verification Log](#-verification-log) below.

* Baseline commit: `d297291` (2026-09-02)
* Severity legend
  * 🔴 **Reproduced** — Actually reproduced via test code. Causes data corruption.
  * 🟠 **Confirmed in code** — Verified by reading the code. Immediately obvious when clicked.
  * 🟡 **Needs verification** — Suspected behavior. Needs verification in real use.

> ✅ **4 core improvement tasks (A, B, D, F) and keysound engine stabilization completed**
> * **A. Conditional blocks (`#RANDOM`/`#IF`/`#SWITCH`)**: Tracks branch context (`BranchId`) and line order (`Order`), supporting safe saving via per-branch output in the writer.
> * **B. Keysound mixing playback**: Pre-decodes WAV (8/16/24/32-bit PCM, IEEE Float, Extensible) and OGG (`WavDecoder`), supporting multi-channel (`waveOut`) mixing playback via direct native header control in `KeySoundPlayer` (supports chords and rapid successive hits).
> * **D. Rendering and memory optimization**: Caches text shaping (`FormattedText`), eliminates `Notes` array allocations, optimizes `NoteStats` to single-pass aggregation, separates `OverlayLayer`, and restores viewport culling (`TimelineRange`).
> * **F. 🎛️ Control Panel**: Kept the 📊 Stats window (read-only) intact and added a toolbox to the toolbar that inherits the same aggregation. From one place, you can pick a lane/keysound row to batch-select and focus on the grid,
>   preview keysounds, and batch-replace or delete numbers (with confirmation). Revived the [previously deferred item](#-revived-finding-notes-by-keysounds-from-aggregation).
> Tests grew from 107 → 114 → 125.

> ✅ **Three additions on 2026-09-20 alone** (Muse Dash specialization → [plans/muse_dash_specialization.en.md](../plans/muse_dash_specialization.md))
> * **↩️ Undo / Redo**: `Ctrl+Z` · `Ctrl+Y`. Snapshot-based so no edit path can be missed (see [C](#-c-undo--redo) below).
> * **🔗 Hold pair checker**: Distinguishes holds and sandbags by `#WAV` UID, draws **bodies** on the grid, and lists broken measures **before launching the game**.
> * **🎹 Keyboard BMS downmix**: Folds 4K/5K/7K BMS into two Muse Dash lanes. Tested on 20 real songs · 0 pairing issues
>   → [guides/keyboard_bms_downmix.en.md](../guides/keyboard_bms_downmix.md).
> Tests increased to **224**, all passing (verified 2026-09-21).

> 📌 **Current test count: 714, all passing** (verified 2026-12-20 via `dotnet test -c Release`, v0.2.32). The counts above (107 → 125 → 224 → 464 → 476 → 493 → 500 → 507 → 511 → 518 → 537 → 554 → 581 → 586 → 589 → 592 → 595 → 598 → 603 → 610 → 617 → 621 → 628 → 633 → 639 → 641 → 648 → 651 → 670 → 676 → 709 → 710) are historical checkpoints.

> ✅ **2026-09-21 addition — Downmixer follows each game's screen layout**
> Brought in Gunvolt's left/right (`IsLeft`), Sixtar Gate: STARTRAIL's lane order, and Sixtar Gate: STARGAZER's 4 directions
> from `GameOracles.cs` (test oracles ported from the game mod parsers) in the original `bms editer` repository
> into the `downmix` field of [`Profiles/*.json`](../../muse%20dash%20bms%20editer/Profiles).
> This replaces guessing left/right from channel numbers. **Channels the game itself does not read as notes (Gunvolt `13`) are now dropped too.**
> Ground bias dropped from 76.9% → **72.1%** (Gunvolt 66.8% → **60.1%**) with **0 lane relocations**.
>
> **Bias balancing** (`LanePlanner`) was then layered on top: if ground ratio falls outside 45–55%, the heaviest lane on the biased side
> is routed **alternatingly**. Across 20 songs, ground ratio is **50.7%**, all 20 within 45–55%, while note, hold, and dropped counts stay unchanged.

---

## 🎯 Remaining Work (Recommended Order)

| Priority | Item | Size | Why Here |
|----------|------|------|----------|
| **1** | [⏱️ Chart authoring takes too long](authoring_time.md) | Large | 🔴 **Confirmed by measurement.** ~4 hours for 340 Muse Dash notes, over half spent on verification round-trips. Root cause is that note types are invisible on screen; analysis and improvement candidates are collected in a **separate document** |
| ~~**2**~~ | ~~[C. Undo / Redo](#-c-undo--redo)~~ | — | ✅ **Completed 2026-09-20.** Ctrl+Z / Ctrl+Y · Menu · Toolbar. Snapshot-based so no edit path can be missed |
| **2** | [🎹 Actually finish one song from a downmixed skeleton](../guides/keyboard_bms_downmix.md) | Medium | ✅ **2nd measurement completed (2026-10-19).** Recorded on the second row of [authoring_time.en.md](authoring_time.md) that a 479-note chart dropped to ~**2 hours** |
| ~~**3**~~ | ~~[🎹 Downmix results skewed heavily toward ground](../guides/keyboard_bms_downmix.md)~~ | — | ✅ **Resolved 2026-09-21.** 76.9% → 72.1% (game layout) → **50.7%** (bias balancing). **All** 20 songs within 45–55%, note/hold/dropped counts unchanged, and collisions dropped from 1,330 → 756 |
| **4** | [25-2. Video overflows outside ScrollViewer](#-25-2-video-overflows-outside-scrollviewer) | Small | 🔶 **Fixed; only real-app confirmation remains.** Clips bounds to the visible area |
| **5** | [🧭 Usability review — 🛡️ S · U-1~U-18](usability_review.md) | Several small | ✅ **Safety guards (S-1~S-8) and most usability items (U-1~U-18) completed.** Remaining: ◐ U-2's 🎨 Palette (preserving keyboard navigation intent) |

---

## 🔧 A. Handling Conditional Blocks Properly

> [!NOTE]
> ✅ **Completed.** Charts containing `#RANDOM`/`#IF`/`#SWITCH` can now **be saved**.
> Notes carry their branch context via `BranchId`, and
> [`BmsWriter`](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs) groups by `(Measure, BranchId, LaneId)` to
> **write each branch separately.** Conditional lines carry their original line order and stay in place.
> `SaveBms` **no longer** has a guard blocking saves.

### 🟡 Remaining limitation — Cannot selectively view a branch

The editor draws **all notes inside conditional blocks on one screen**. When branch 1 and branch 2 occupy the same position,
they **overlap visually**, and there is **no way to pick** which branch you are currently editing — no UI reads `BranchId`.
Newly placed notes go outside branches (`BranchId = 0`).

Conditional charts are **safe to open and save**, but **not yet suited for editing inside branches.**
This is also why 🎹 [Keyboard BMS Downmix](../guides/keyboard_bms_downmix.md) rejects conditional charts.

### 🗒️ What was dangerous (corruption record before blocking)

The editor reads keyboard lines inside conditional blocks as ordinary notes.
When saving, notes in the same measure and lane are merged onto one line, turning mutually exclusive patterns from different branches into
**one pattern where everything always appears at once**. Conditional directives themselves also got pulled up into the header block instead of remaining in the data block.

```
=== Original ===                === Saved result before blocking ===
#00101:01                       #RANDOM 2
#RANDOM 2                       #IF 1
#IF 1                           #ENDIF          <-- empty shell
#00111:01000000                 #IF 2
#ENDIF                          #ENDIF          <-- empty shell
#IF 2                           #WAV01 a.wav
#00111:00001000                 #00101:01
#ENDIF                          #00111:0110     <-- both branches merged into one
```

**How it was fixed**: Notes are tagged with branch context (`BranchId`), and the writer outputs each branch separately.
Preserved lines also track their original line order so conditional lines keep their positions — see NOTE above.

---

## 🔊 B. Keysound Mixing Playback

> [!NOTE]
> ✅ **Completed.** [KeySoundPlayer.cs](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs)
> **sums multiple sounds into its own `waveOut` stream** (polyphonic).
> WAV (8/16/24/32-bit PCM · IEEE Float · Extensible) and OGG are **pre-decoded to PCM**,
> and a mixer thread adds live voices (`_activeVoices`) while preventing clipping.
> **Neither chords nor long keysounds cut out.**
> `PlaySound` remains only as a **last-resort fallback when decoding fails** (`PlaySoundFallback`).

Below is a **record of the previous state**, kept to explain why this item existed.

* Previously, a single Win32 `PlaySound(SND_ASYNC)` call meant **every new sound cut off the previous one**
* For chords at the same position, **only the last note** was heard, and long keysounds got cut off at the next note
* Every note hit re-read from disk by file path (there was no pre-decoded PCM)

What played back was not the song, just "the latest notes," making audio review of the chart impossible.

---

## ↩️ C. Undo / Redo

> [!NOTE]
> ✅ **Completed 2026-09-20.** `Ctrl+Z` / `Ctrl+Y` (also accepts `Ctrl+Shift+Z`) · Edit menu · ↩ ↪ on the toolbar.
> The menu shows what will be undone — e.g. "Undo (Delete Notes)".

Dangerous combinations (where [Delete] in Search deletes hundreds at once, and [Batch Change Number] runs immediately
without confirmation) can now be undone.

### How it was built — Whole-document snapshots instead of per-command inverse ops

The original idea written down was "insert command logging into every edit method." **That approach was not used.**
Whenever a new editing feature is added, you have to write its inverse operation as well — the exact failure mode this repo has repeatedly suffered from
(writing the same logic in two places and updating only one).

Instead, **at the single chokepoint all edit paths pass through** ([`NotifyNotesChanged`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs)),
a snapshot of the document is taken as a whole. No edit path can be missed.

| What is captured | Why |
|:---|:---|
| All notes (**clones**) | Move and keysound replacement mutate `BmsNote` in place. Storing references alone would mutate the undo state too |
| Keysound list · `#WAV` table | Undoing only notes would leave ghost notes pointing to deleted keysound IDs |
| Selection (by index) | Makes it obvious what was undone. Selection changes alone do not push history entries; they just ride along |

What is NOT captured: **Header (title, BPM, difficulty) and view settings (zoom, view orientation)**. Having BPM jump back to an old value when undoing a note edit would be more surprising.

* Cap: **100 steps** ([`EditHistory.MaxDepth`](../../muse%20dash%20bms%20editer/Services/EditHistory.cs)). Oldest entries are dropped when exceeded
* History is cleared when opening a new document or clearing the chart so old document notes never pop back in
* Measured cost: **483 ms for 100 edits + 100 undos on a 1,000-note chart** (~2.4 ms each,
  including re-running hold pair detection)

---

## 📉 D. Viewport Culling

> [!NOTE]
> ✅ **Resolved (`b253759`).** Separated the playback cursor into an overlay control, and grid/waveform only draw the visible range.
> On 180s · 2,688 notes (headless Debug) when the cursor is on screen, **frame time dropped from 31–34 ms → ~1.2 ms**, and scrolling from ~9.5 ms → ~5.5 ms.
> Unlike the culling attempt that was once added and reverted, there is now a test that **renders an actual window and checks pixels** to make sure scrolling never produces blank screens (`TimelineRenderingTests`).

| Item | Status |
|------|--------|
| Redrawing entire grid/waveform during playback | ✅ **Eliminated.** Only cursor, flashes, and drag rectangle are redrawn by `OverlayLayer` |
| Drawing all grid lines/notes/waveform | ✅ **Visible range only.** 256px margin before/after. Background is not clipped because it must receive clicks (onset vertical lines removed in `6c1276f`) |
| Measure label `FormattedText` | ✅ **Cached.** `OggWaveformControl._measureLabelCache` (per measure) · `NoteGridControl._laneHeaderFormattedTextCache` (lane headers) |
| Per-note geometry, brush, and render option allocations | ✅ **Eliminated** |
| Linear search in `MeasurePositionAt` | ✅ **Binary search** |
| `Notes` property allocating an array copy every access | ✅ **Eliminated.** `_notesCache` built once in `NotifyNotesChanged()`, and `SelectedNotes` likewise via `_selectedNotesCache` |
| Regex per note in hold pair recalculation | ✅ **Once per keysound ID** |
| Linear search for note lookup | ⬜ **Unchanged.** `Chart.Notes.Find` in [`PlaceNote`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) runs once per click, so it isn't noticeable |

---

## 🟡 25-2. Video Overflows Outside ScrollViewer

[VideoPreviewControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/VideoPreviewControl.cs) is
a native window (HWND), so Avalonia's `ClipToBounds` has no effect.
`_controller.Bounds` is computed solely from coordinates, so scrolling the right panel causes the origin to leave the panel.
The video can overflow above the toolbar.

> 🔶 **Fixed (`b253759`).** Receives the visible region via `EffectiveViewportChanged`, passes only that clipped rectangle to `Bounds`, and hides when completely out of view.
> While partially clipped, the video shrinks to fit the remaining space. WebView2 cannot run headless, so **real-app verification remains.**

**How to verify**: With a video open, scroll the right panel up and down.

**Fix direction**: Clip `Bounds` to the intersection rectangle with the parent's visible viewport,
and set `IsVisible = false` when completely outside.

---

## 🎛️ Revived: Finding Notes by Keysounds from Aggregation

This feature once existed in the Stats window and was **removed**. Now it has been rebuilt as a separate **🎛️ Control Panel** window.
(`ControlPanelViewModel` · `ControlPanelWindow`)

### Why it was shelved previously

During development it spun its wheels three times, each for a different reason.

| Attempt | What went wrong |
|---------|-----------------|
| 1 | Bound commands via `{Binding $parent[ItemsControl].((vm:NoteStatsViewModel)DataContext).…}`, which **silently failed** under compiled bindings. Clicking buttons with null `Command` did nothing, while builds and runtime raised no exceptions |
| 2 | Button styles (`Background`, `BorderBrush`) were **hidden behind the Fluent theme's Button template** and didn't appear on screen. Without visual affordance, nobody would even think to click them |
| 3 | Switching to `ListBox` worked, but if selected notes were off-screen it was still hard to tell whether the click did anything. Patching it by scrolling the grid there and adding explanatory labels piled non-stats responsibilities onto the Stats window |

### What was done differently this time

| Previous pitfall | New design |
|------------------|------------|
| Pulling commands via ancestor binding inside list items | **No commands inside list items.** Selected row is received solely via `SelectedItem` (`SelectedLaneStat` · `SelectedWavStat`), and all clickable buttons live **outside** the list. The window's `DataContext` is directly the ViewModel, so bindings don't skip a single level |
| Buttons hidden by theme templates | With no buttons inside list items, there's nowhere for them to be obscured. The selected row is highlighted with the same blue (`#3B6FD4`) as Search and Palette |
| Unable to tell if off-screen notes were selected | Selection notifies with `NoteSelectionSource.Search` to **scroll straight to that spot** (`ScrollToRatioRequested`), and prints the result on a status line at the bottom (`StatusMessage`) |
| ViewModel healthy, UI disconnected | Added tests (`WindowSmokeTests`) that open the actual window and verify **all 6 action buttons have non-null `Command`s attached** |

Potential overlap with the Search window was split cleanly:
**"Act directly from 'how many of this ID are there?'"** belongs to the Control Panel,
while **"find by combining conditions"** (measure range, note type, multiple lanes) remains the Search window's job.
Batch actions in the Control Panel always target **a single selected row**.

> 📊 The Stats window **was kept read-only**, preventing accidental clicks from modifying hundreds of notes while just checking numbers,
> and aggregation logic lives in `NoteStatsViewModel` alone so numbers between the two windows never diverge.

> Even after Undo was added ([C](#-c-undo--redo)), **batch deletion in the Control Panel asks first.**
> If no confirmation dialog is available (`ConfirmAsync` absent), it deletes nothing.

### 🅿️ For later consideration: Top lane selection row in the panel

The "Per-lane note count + [Select Lane Notes]" box is **left as a placeholder to revisit visually.**
Currently you can only pick one lane at a time, so the column toggles in the Search window are better for picking multiple lanes together.
Moreover, editable lanes are fixed to `16,11,12,13,14,15,18`, so the lane count itself may change later.
**We'll decide what shape it should take then.** Until then it stays as is.

Things to consider together: multi-selection (multiple lanes at once), 1P/2P grouping display, and splitting responsibilities with Search window lane filters.

---

## 🟡 Adding Keysounds: File Picker Accepts OGG, Drag-and-Drop Only Accepts WAV

(Discovered during the 2026-11-14 commit-history audit. Code was not modified.)

The **Add Keysound** file picker in the right panel and 🎨 Palette accepts `*.wav` and `*.ogg`
(OGG support was added to Palette in `3460d95`). However, dropping files onto the window
([MainWindow.Desktop.cs](../../muse%20dash%20bms%20editer/Views/MainWindow.Desktop.cs)) opens `.ogg` as **background audio**,
and only accepts `.wav` as keysounds.

**How to verify**: Drag and drop one OGG keysound file onto the window. Instead of the keysound table, the background song changes.

**Decision needed**: Whether to keep the intentional distinction (one OGG = background song), or accept multiple dropped files / drops onto the palette as keysounds.

---

## ✅ Verification Log

Items verified in code and tests that still **need clicking in the real app to be 100% certain**.
Only fixed items involving UI, audio, or input remain here.

| # | Item | What to verify | Result | Date |
|---|------|----------------|--------|------|
| ~~27~~ | ~~Onset marker positions~~ | Removed onset vertical lines on the waveform altogether in `6c1276f` and replaced with `GridFitAdvisor` guidance | ➖ **Removed** | — |
| 2 | Snap to Grid off | With it unchecked, whether notes placed between grid lines stay there | | |
| 3 | Lock Vertical Position | With it checked, whether arrow keys block time movement while allowing lane movement | | |
| 4 | Tuplet movement | Moving a 12th-division triplet under 16th division preserves its triplet timing | | |
| 7-1 | Window shortcuts | Delete, arrow keys, and Space still work after touching the Palette | | |
| 13 | Close confirmation | Clicking X after edits pops up the 3-choice prompt; closes immediately if clean | | |
| 14·35 | Meter & BPM changes | Grid, notes, and keysounds align with audio in charts with meter/BPM changes | | |
| 24 | Scrubbing | Middle-button drag doesn't stutter and plays from that spot on release | | |
| 25-2 | Video clipping | Whether video overflows when scrolling the right panel | | |
| 29 | Play/Stop | Toolbar buttons and Space work | | |
| 31 | Horizontal zoom | Moving the slider immediately adjusts grid width | | |
| 32 | Waveform scrub coordinates | After maximizing the window, clicking a point on the waveform plays from that position | | |
| 33 | OGG loading | Opening a 5-minute track does not freeze the window | | |
| 36 | Ctrl/Shift selection | Ctrl+drag in Edit mode selects and adds to existing selection | | |
| 37 | Open Folder | Choosing a folder with no BMS changes nothing | | |
| 38 | Control Panel batch select | Selecting a lane/keysound row in 🎛️ and clicking [Select] scrolls the grid there and highlights notes red | | |
| 39 | Control Panel preview | Clicking a keysound row plays audio, and re-aggregating during edits does not auto-play | | |
| 40 | 🎹 Downmix import | Importing a real keyboard chart shows ground/air notes and **hold bodies** on the grid, summary numbers match the grid, and one `Ctrl+Z` reverts everything | 🔶 **Auto-verified + partial real-app check.** Imported `rise` (STARTRAIL) and checked rendered grid pixels: 255 ground · 265 air · 22 hold pairs · 0 pairing issues, bodies connect head to tail, single undo → 0 notes. User imported `zero two` (Gunvolt) in the app and verified dialog counts match reality. **Visual inspection of the grid remains** | 2026-09-21 |
| 41 | Downmix result save | After importing, saved file contains **no keyboard channels or `#LNOBJ`/`#LNTYPE`** (excluding `13`·`14` — post-conversion these are Muse Dash ground/air) | ✅ **Passed.** Save → reopen preserves note counts and hold pairs with 0 issues | 2026-09-21 |

---

## 🗒️ Already Fixed

| Commit | Item | Description |
|--------|------|-------------|
| `f86a58c` | — | Waveform peak bucket truncation causing cumulative timeline drift (53 ms at 2-minute mark) |
| `15a867f` | — | BGM, measure lengths, BPM changes, and extended headers lost on save (23 of 36 lines lost → 1 line) |
| `e19c25b` | — | Playback cursor using wall clock and running ahead of actual audio (~12 ms + drift) |
| `80c26b6` | — | **"No test project"** — added parser/writer round-trip and grid line calculation tests |
| `3a026fe` | 10 | New documents saving as `#PLAYER 2` (Couple) |
| `3a026fe` | — | Grid line calculation duplicated in four places → unified into `TimelineControlBase.EnumerateGridLines` |
| `3a026fe` | — | Secondary windows duplicating unsubscribe logic → extracted to `OwnerObservingViewModel` |
| `6e8fcf8` | **20** | Non-atomic saves → `SafeFileWriter`. Writes fully to temp file before swapping and leaving `.bak` |
| `6e8fcf8` | **8·9·19** | Three encoding bugs → single byte read, checking BOM → strict UTF-8 → CP932/CP949, using `#WAV` file existence in folder as #1 evidence, preserving detected encoding on save |
| `6e8fcf8` | **11·1** | Two 3-digit key bugs → preserving `keyWidth` in both table and note keys, matching `GetNextWavKey` to chart key width |
| `6e8fcf8` | **16** | Guessed `#WAV` paths overwriting original values → reverts to original text unless resolved via guesswork |
| `6e8fcf8` | **18** | `#RANDOM`/`#IF` chart corruption → **blocked save** for 0 corruption; true resolution stayed in [A](#-a-handling-conditional-blocks-properly) |
| `c910519` | **27** | Onset markers alone using `i/(count-1)`, shifting 12–15 ms early at song end. Unified rule in `OggPeakLoader.GetBucketRatio` |
| `c910519` | **21** | Exceptions during playback crashing the app |
| `c910519` | **22** | Failed OGG load wiping out already-loaded audio |
| `c910519` | **24** | Scrubbing reopening audio device on every mouse move; cursor-only during drag, play once on release |
| `c910519` | **29** | Missing Play/Stop buttons (commands existed with no UI trigger) |
| `c910519` | **7-1** | Delete/arrow keys only working when grid had focus; added Ctrl+S/O/N, Esc, Space too |
| `c910519` | **37** | Folders without BMS leaving old chart with new audio |
| `14b1fc8` | **13** | Closing window with X silently discarding unsaved changes |
| `14b1fc8` | **26-6** | 2-button `ConfirmWindow` limit → 3-choice Save / Don't Save / Cancel |
| `14b1fc8` | — | Added dirty tracking and title bar (`filename*`), plus fixing spurious prompts when clean |
| `b48cc23` | **12·7-2·30** | No owner for measure count; floored by max of audio and chart, plus Measure Count input box |
| `b48cc23` | **4** | Arrow key nudging forcing snap to current grid |
| `b48cc23` | **5·6** | Group move partially moving or overlapping → moves nothing if any note can't move |
| `b48cc23` | **23** | Deleting a keysound leaving orphaned notes → prompts before deleting |
| `b48cc23` | **7-4** | `[Add Keysound]` silently failing |
| `f2a4ec5` | **14·35** | Meter & BPM changes ignored everywhere → unified into `ChartTimeline`; grid, notes, clicks, and playback all query it |
| `f2a4ec5` | **31** | Horizontal zoom missing from `AffectsMeasure`, failing to resize width |
| `7d02c36` | **2·3** | "Snap to Grid" and "Lock Vertical Position" checkboxes doing nothing |
| `7d02c36` | **15** | "Long" and "Hide" filters never enabling → locked only until matching notes exist |
| `7d02c36` | **7-3** | Right-click delete tolerance 50× wider than placement → nearest note within half a grid cell |
| `7d02c36` | **7-6** | In-file comments wiped on save |
| `7d02c36` | **26-1** | Duplicate `#WAV` expanding into two lines |
| `7d02c36` | **26-2** | Blank headers absent from original being emitted |
| `7d02c36` | **26-3** | Measure ≥1000 lines pulled into header block |
| `7d02c36` | **26-4** | Search window key width frozen at window open time |
| `7d02c36` | **26-5** | Save dialog failing on forbidden filename chars in song title |
| `f33007e` | **33** | Decoding OGG twice synchronously and freezing UI → once via `OggDecoder` on `Task.Run` |
| `f33007e` | **17** | Decoder emitting slightly more samples than `TotalSamples` failing entire load |
| `f33007e` | **28** | Stats and Palette re-aggregating once per keysound on chart open (301× → 2×) |
| `4106152` | **36·26-7** | Unable to select in Edit mode and missing Ctrl/Shift multi-select |
| `4106152` | **25-1** | Sending 30 IPC calls/sec to video → throttled to once per 0.2s |
| `4106152` | **25-3** | WebView2 controller leaking if detached during initialization |
| `4106152` | **32** | Third timeline-length branch (`Bounds`) unified into formula |
| `4106152` | **34** | README claiming opposite of actual behavior (claimed mixing playback → documented limitation) |
| `4106152` | **7-5** | Save success feedback → `*` clearing in title bar |
| `4106152` | — | Wired empty stub menus to real commands, cleaned unused members and `.gitignore` typo |
| `d297291` | — | Shared pens and brushes instead of allocating per render |
| `8b44887` | **D** | Viewport culling & render/allocation optimizations (visible-range grid/notes/waveform, removed `Notes` array allocs, single-pass `NoteStats`) |
| `594d4f5` | **B** | Pre-decoding WAV/OGG to PCM & multi-channel `KeySoundPlayer` mixing playback (chords & rapid hits) |
| `7ec07f1` | **A** | Preserving `#RANDOM`/`#IF`/`#SWITCH` branch context (`BranchId`) & per-branch output in writer |
| `10e1937` | **D** | Completely removed unstable manual viewport culling to restore render integrity (grid lines and notes always 100% intact) |
| `ea93c56` | — | Simplified toolbar by removing redundant Play/Stop (triangle/square) buttons |
| `f8756bd` | **B** | Direct unmanaged native header pointer control in `KeySoundPlayer` & `WAVE_FORMAT_EXTENSIBLE` support |
| `45cc589` | **S-3·S-8** | Losing edits after crash → auto-save & recovery; blindly overwriting externally edited files → prompt before save |
| `b253759` | **D** | Frame drops during playback: cursor overlay control + visible-range drawing |
| `b253759` | — | Playback state getting stuck at end of song → also checks device buffer completion flag |
| `b253759` | — | Playback timer hitting disk for unseen/missing keysounds and stuttering cursor |
| `b253759` | — | Keysound backlog bursting out all at once when failed audio device recovered |
| `b253759` | — | UI freezing at end of OGG load for waveform peak calculation & on chart open for note icon loading |
| `b253759` | — | Published single-file (`… 1.exe` / `… 2.exe`) failing to find window icon and showing default icon |
| `b253759` | — | Undoing measure duplication or scene/speed swap losing original selection |
| `b784684` | **F** | Added **🎛️ Control Panel**: select lane/keysound row to batch-select & focus on grid, preview keysound, batch-replace ID, batch-delete after confirm (📊 Stats stays read-only, sharing `NoteStatsViewModel` aggregation) |
| `b784684` | — | `LaneNoteStat.LaneId` receiving `lane.Header` → carries channel ID and display name separately |
| `b784684` | — | Base-36 keysound ID helpers duplicated across ViewModels → unified in `Services/WavKey` |
| `b784684` | — | Selected note highlight on grid changed from yellow → **red** (drag selection rectangle stays yellow) |
| `v0.2.3` | — | Full audit, bottlenecks, stability/tooling/build fixes: `KeySoundPlayer` lock-free mixing/clamping & blocking 0-sample silent fallback, `WavDecoder` 44.1 kHz fast path & odd OGG boundary fix, `PreciseBpmDetector` fused 1x/2x/4x DFT & biquad unrolling, `ChartTimeline` lock-free snapshots, `NoteIconImage` 1 MB buffer removal, `SceneSwap` O(1) key alloc & `_byUid` update, `BmsParser` `#IF` branch preservation & zero-alloc empty slots, `BmsWriter` `0.9999995` endpoint guard & denominator fast path, `KeyboardChartReader` Startrail `Gate` removal & `#WAVCMD` guard, `MuseDashKeyResolver` speeds 1–3, `DownmixEngine` O(1) hold checks, `HoldRoleClassifier` `UNBEATABLE` missing `ParityBreak` check, `TimelineControlBase` high-BPM infinite loop fix, `NoteGridControl` `AffectsMeasure` optimization, `WavPaletteWindow` zero containers for hidden `WrapPanel`, `VideoPreviewControl` triple navigation & no-video JS alloc removal, unified `ClearAudio()` & resetting `CurrentFilePath` on downmix, `tools/*.py` CLI-ification & parity fixes, `build_*.ps1` 2nd-run delete crash fix & `win-x64.pubxml` cleanup |
| `v0.2.2` | — | Added organic downmix master pipeline (`tools/downmix_variety_master.py`) & 1:1 circular cover tool (`tools/convert_circle_cover.py`) |
| `v0.2.1` | — | Single-tempo chart `ChartTimeline` O(1) fast path, `BmsChart.BpmTable`/`WavTable` `OrdinalIgnoreCase` unification, `PreciseBpmDetector` rotator normalization divide-by-zero guard |
| `v0.2.0` | — | `KeySoundPlayer.MixOneBuffer` gain 0/256 fast path, `GetSortedNotes` integer measure-first `Array.Sort`, `BulkObservableCollection` `EnsureCapacity` |
| `v0.1.9` | — | `SafeFileWriter`/`AppSettings`/`AutoSaveStore` `ReadOnly` clearing & 3x backoff retry for AV/sync locks, `ChartTimeline` pre-normalization, `NoteGridControl` sorting/count fixes, `#BMSEDITER_OFFSET` `double.IsFinite` guard |
| `v0.1.8` | — | Full file audit #3 (update/fault tolerance): temporarily locked WAV decode failure permanently cached until reopen → retry after 2s; older version wiping newer `settings.json` fields → preserve via `[JsonExtensionData]` & keep schema version; orphaned `<chart>.<32chars>.tmp` / `settings.json.*.tmp` from power loss → cleanup; autosaves with missing/corrupt `meta.json` hidden from recovery → recover as "Untitled" & clean empty chartless autosave dirs |
| `v0.1.7` | — | Full file audit #2: auto-repair stale Explorer association when update moves/renames exe (`FileAssociation.RepairIfStale`, only if registered exe missing) & notify Explorer (`SHCNE_ASSOCCHANGED`); cap undo history by note budget (600k, min 10 steps) in addition to 100 steps to prevent OOM on huge charts; avoid keysound burst after UI hitch (only last 0.25s) & duplicate firing on backward device cursor; split same-measure/channel lines on save instead of rounding positions when divisor LCM exceeds 1920 |
| `v0.1.6` | — | Full-audit update resilience & bottlenecks: `ChartTimeline` NaN/Infinity/thread safety, `AppSettings` schema version/clamping/corrupt backup, `KeySoundPlayer` `waveOutWrite` recovery/voice cap/double-copy removal, `OggAudioPlayer` handle leak fix on throw, `WavDecoder` reversed chunk/OOM guard, `VideoPreviewControl` lazy init/reattach Bounds restore/race prevention, removing duplicate recalculations on open/undo, `NoteGridControl` render hoisting & `PointerCaptureLost` drag unsticking, multi-monitor window bounds restore & multi-file drag-and-drop |

---

## 🚫 False Alarms (Verified Working)

Items suspected during inspection that turned out normal when tested. Kept so the same suspicion isn't revisited.

| What was suspected | Result |
|--------------------|--------|
| `#PLAYER` round-trip off by one (file uses 1/2/3, combo box starts at 0) | **Normal.** `Player - 1` in `PullHeaderFromChart` and `player + 1` in `BmsWriter` form a matched pair. 1→0→1, 2→1→2, 3→2→3 all round-trip accurately |
| Trailing characters truncated if data line length isn't divisible by chunk size | **It does truncate**, but only on malformed non-spec inputs (e.g., 9-char data → reads 4 tokens and drops last 1 char). Low priority |
| Build warning `MSB3277` (WindowsBase 4.0 vs 5.0) | **Resolved.** Removed unused `WebView2.Wpf`/`WinForms` references in `RemoveWebView2DesktopWrapperReferences` target in `.csproj` and `.Tests.csproj`, bringing Release/Test build warnings to **0** |
