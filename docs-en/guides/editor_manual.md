[한국어](../../docs/guides/editor_manual.md) · [English](editor_manual.md) · [日本語](../../docs-ja/guides/editor_manual.md) · [简体中文](../../docs-zh-CN/guides/editor_manual.md)

> This is a translation of the Korean document.

# 📖 User Manual — Screen Layout & Controls at a Glance

> [!NOTE]
> * Written: **2026-09-24** · Updated: **2026-12-01** · Target version `0.2.3`
> * This document covers only **"what happens when you click where."** Principles and rules live in other docs:
>   * Muse Dash channels, UIDs, hold rules → [🎮 muse_dash.md](muse_dash.md)
>   * Syncing beats to waveform → [🎚️ beat_sync_workflow.md](beat_sync_workflow.md)
>   * Getting a skeleton from keyboard BMS → [🎹 keyboard_bms_downmix.md](keyboard_bms_downmix.md)
>   * When stuck → [🧯 troubleshooting.md](troubleshooting.md) · Before putting into the game → [✅ release_checklist.md](release_checklist.md)

---

## 1. Screen Layout

```
┌ Menu ─ File(F) · Edit(E) · Playback(P) · Media(M) ─────────────────────────────┐
├ Toolbar ─ New Open Save │ ↩ ↪ │ 📊 ✏️ 🧰 🎨 🎛️ │ Open OGG · Open Video · Open Folder ┤
├──────────┬─────────────────────────────┬────────────────────────────────┤
│ Waveform │ Grid                        │ Right Panel                    │
│          │ 16 11 12 13 14 15 18        │  · Hold Inspector (when errors)│
│          │                             │  · Video Preview               │
│          │ (Vertical view: 0s at bottom│  · HEADER (Title·BPM·Level …)  │
│          │                             │  · Grid Settings (Zoom·Speed…) │
│          │                             │  · Keysound (#WAV) List        │
├──────────┴─────────────────────────────┴────────────────────────────────┤
└ Status Bar ─ BPM · Grid · OGG · Video · Hold Pair Summary ──────────────────────┘
```

**Only four lanes—`13`, `14`, `15`, and `18`—are read by the game.** Lanes `16`, `11`, and `12` are visible on the grid,
but notes placed there are silently dropped in-game without warning (→ [muse_dash.md §1](muse_dash.md#-1-muse-dash-channel-mapping-channeltolanemap)).

### Colors on the Grid

| Appearance | Meaning |
|:---|:---|
| White / Blue / Red square (or circle) | Note. Color is determined purely by **lane**, unrelated to note type (`16` red · `12`, `14`, `18` blue · rest white) |
| Yellow body | Paired **Hold** |
| Pink body | Paired **Masher (Sandbag)** |
| Orange dotted outline | Note with a broken pair (→ [Troubleshooting § Hold Checker](troubleshooting.md#-the-hold-checker-shows-an-issue)) |
| Red outline | Selected note |
| Yellow rectangle | Active marquee selection box |
| Green line | Playback cursor |
| Entire grid flashes green once | Grid redrawn after changing BPM or offset with audio loaded |

> Turning on **Change squares to circles** and importing note images (`note_icons`) renders enemies, bosses, hearts, music notes, and scene transitions with their per-type game art (without images, they appear as solid dots distinguished only by keysound filename UID).
>
> Small badges appear in the top-right corner of note art:
> * **Direction triangle**: Notes entering from above/below. Rider (`16`) `yy` `07`–`12` enter from below (opposite of other types). For scene transitions (`0004yy`), `yy` is a scene number so no triangle is drawn.
> * **Boss text**: Reads the last two digits of boss-action notes (`xx`=`01`) per the mod's convention. Regardless of scene, `07`/`08` = Ranged 1 start/end, `09`/`10` = Ranged 2 start/end (differs from official game data scene numbers 07/08).
>
> Speed (1–3) is not shown on the grid by default (if speed 2/3 art is missing, speed 1 art is shared).
> Enabling **Show note speed** in the right panel (below **Hide unused channels**) adds a numeric badge (`1` green · `2` blue · `3` red) at the **top-left** of each image, and this setting persists across launches. When off, check via keysound name (UID) or the Palette's speed filter.

---

## 2. Two Modes — ✏️ Off vs. ✏️ On

The **✏️** button on the toolbar is the mode switch.

| On the grid | ✏️ Off (Select Mode) | ✏️ On (Edit Mode) |
|:---|:---|:---|
| Left-click / drag | **Select** notes inside dragged box | **Place note** in that cell (using selected keysound) |
| Right-click | Nothing | **Delete closest note** within half a grid cell |
| `Ctrl`/`Shift` + left-drag | **Add/toggle** to current selection | Same — selection also works in Edit Mode |

* **You must have a keysound (brush) selected to place notes in Edit Mode.** Clicking with none selected does nothing.
* Clicking a cell that already has a note **replaces that note's keysound with the active brush** instead of stacking.
* Opening 🎨 Keysound Palette or picking a keysound in the Palette **automatically turns ✏️ on**.
* Turning off **Snap to grid** in the right panel places notes at the exact clicked coordinate (for tuplets). When on, notes snap to the nearest grid step.
* Drag selection selects notes whose **center** falls inside the box.
* Placing or deleting during playback stops playback first.

---

## 3. All Mouse Controls

| Where | Action | Result |
|:---|:---|:---|
| Grid | Left/right-click, drag | See §2 table above |
| Waveform | Left-click / drag | Moves playback cursor while dragging; **starts playing from there on release** |
| Over grid/waveform | Middle-button drag | Same as above |
| Grid/waveform area | Left/right-click during playback | **Stops playback on the spot.** Clicking scrollbars, speed slider, menus, or toolbar keeps playback running |
| Grid | Mouse wheel | Scrolls without stopping playback |
| Hold Inspector list | Click a row | Selects that note and jumps the grid to it |

---

## 4. Keyboard

| Key | Action |
|:---|:---|
| `Ctrl+N` · `Ctrl+O` | New · Open |
| `Ctrl+S` · `Ctrl+Shift+S` | Save · Save As |
| `Ctrl+Z` · `Ctrl+Y` (`Ctrl+Shift+Z`) | Undo · Redo |
| `Space` | Play / Stop |
| `[` · `]` · `L` | Section start (A) · Section end (B) · Toggle section loop (§5) |
| `↑` `↓` `←` `→` | Move selected notes (see table below) |
| `Delete` | Delete selected notes |
| `G` · `D` | Toggle Snap to Grid · Toggle Vertical Position Lock |
| `E` | Switch between Edit / Select mode |
| `1` `2` `3` `4` `6` `8` | Set grid split to 4 · 8 · 12 · 16 · 24 · 32 |
| `Esc` | Clear selection (in the 4 auxiliary windows, closes that window) |

### Moving Notes with Arrow Keys

| | Vertical View (Default) | Horizontal View |
|:---|:---|:---|
| Later in time | `↑` | `→` |
| Earlier in time | `↓` | `←` |
| Change lane | `←` `→` | `↑` `↓` |

* Moves by **one current grid step** at a time. At beat split 16, that is 1/16 measure.
  Because it shifts by that delta without re-snapping to grid lines, **tuplets stay tuplets.**
* Lane order matches screen order: `16 → 11 → 12 → 13 → 14 → 15 → 18`.
* **All-or-nothing rule:** if even one selected note would overlap another note, go out of measure bounds, or hit a lane edge, none of the notes move—preserving pattern shape.
* Enabling **Vertical Lock (`D`)** blocks time movement and allows lane changes only.

> [!WARNING]
> **Keys can go to the wrong place.** Key input goes first to whichever control was clicked last (has focus).
>
> | What you just touched | Key pressed next | What actually happens |
> |:---|:---|:---|
> | 🎨 Palette · ComboBox · Slider | Arrow keys · `Delete` | Handled by that control. **In Palette, arrow keys change the active keysound (brush)** |
> | Text boxes like Title / BPM | `Ctrl+Z` · `Space` | Undoes text / inserts a space. `Ctrl+S` · `Ctrl+O` · `Ctrl+N` still work normally |
>
> **Right-click an empty spot on the grid** to return keyboard focus to the grid. In either mode, clicking an empty spot deletes nothing.
> (→ [Usability Review U-1 · U-2 · U-3](../issues/usability_review.md))

---

## 5. Playback

* **`Space`** — Starts from **the playback cursor** if visible, or from **0 s** if not. Stopping leaves the cursor where it stopped.
* **Click the waveform to play from that spot** — fastest way to audition a specific measure.
* **Playback requires audio (OGG).** There is no standalone keysound-only chart playback.
* **Playback Speed** (0.1x–1.0x) — Background audio drops in pitch too, while keysounds play at normal speed (→ [beat_sync_workflow.md](beat_sync_workflow.md#what-changes-when-you-lower-playback-speed)).
  Moving the slider during playback does not stop playback; after an 80 ms debounce it continues at the new speed.
* **Keysound Audio** button — Mute to hear only the background track. Balance volume against background audio with the **Keysound Volume** slider.
  Label **🔊 Keysound Audio On** means on; **🔇 Keysound Audio Off** means **off**.
* **Follow Playhead** — Scrolls the grid toward the cursor whenever it leaves the middle half of the viewport.
* Stopping manually **cuts off currently ringing keysounds immediately.** (When ending naturally at song end, the final keysound rings out.)
* Notes placed after the audio ends are hidden from the grid. If any exist, the status bar warns **⚠ N notes after audio end**.
* Video follows play, stop, and playback speed.

### 🔁 Section Loop (A-B)

Eliminates the stop → scrub back loop whenever you tweak a few measures and audition them.

* **`[`** sets loop **start (A)** at the playback cursor, **`]`** sets **end (B)**. If Snap to Grid (`G`) is on, they snap to the nearest grid step. Once both are set, looping turns on automatically. You can press them while playing.
* **`L`** toggles looping on/off. Turning it on when no range is set uses **the measures spanned by selected notes**, or **the measure under the cursor** if nothing is selected. Turning it off preserves the A-B range.
* The **🔁 Section Loop** box in the right panel and the **Playback menu** expose the same commands plus [Selected Measures] and [Clear], displaying the range like `#001 +1/2 ~ #002 +3/4 (2.24s)`.
* Pressing `Space` with loop on starts from the cursor if inside the range, or from **A** if outside. Clicking past the range to start playback will not wrap back.
* Shown on both waveform and grid as **an orange band with A/B lines** (dim gray dotted lines when off).
* Because bounds are stored as **measure positions**, changing BPM or offset keeps pointing to the same measures. **Not saved to files**, and cleared when opening another chart or creating a new one.
* A range extending past audio end wraps at audio end.

---

## 6. Four Auxiliary Windows

All four windows **can stay open while you keep editing the grid**, and only one instance per type opens at a time.

| Window | What it does | When to use |
|:---|:---|:---|
| **🧰 Search / Delete / Replace** | **Select · delete · rekey · shift-copy measures · change section scene · change speed** for notes matching criteria (selection, lane, measure range, ID range) | Combining filters like "measures 12–20, lane `14`, IDs `0A`–`0F`", copying a chorus later, or switching one section's scene/speed |
| **🎨 Keysound Palette** | Pick brushes on a wide grid · search by ID/filename · batch-add files · 4 view sizes (List to Extra Large Icons) | When a chart has many keysounds and the sidebar list feels cramped |
| **📊 Note Statistics** | Counts per lane & per keysound. **Read-only** | Checking numbers safely without accidentally changing anything |
| **🎛️ Control Panel** | Pick a row to **select all matching notes · preview · batch replace · batch delete (with confirmation)** | Jumping straight from "how many of this ID and where?" to editing. Double-clicking a row selects them immediately |

Good to know:

* **[Delete]** in 🧰 Search **prompts for confirmation if more than 20 notes match** (20 or fewer delete immediately and can be undone with `Ctrl+Z`). Batch delete in 🎛️ Control Panel always prompts first.
* The **"Long" filter** in 🧰 Search enables when hold/masher pairs exist and filters paired notes. The **"Hide" filter** enables only when hidden notes exist.
* Measure range in 🧰 Search is `0`–`9999`.
* 🧰 **Move/Copy Measures** skips cells that already have a note or fall outside measure bounds and reports the skipped count. Copied notes remain selected.
* 🧰 **Change Section Scene** converts notes inside the measure range to the chosen scene's **matching keysound** (differing only in the first two UID digits, e.g., `011001` → `051001`).
  * When UIDs match across distinct keysounds (like hold start/end or boss projectiles "with boss action / without boss"), pairs are matched by **filename**. If unmatchable, it leaves them untouched and notifies you instead of guessing.
  * Hearts, music notes, and scene transitions (`00xxxx`) are scene-independent and left untouched.
  * **Insert scene transition at start measure**: places a scene-transition note (`0004xx`) at beat 1 of the first measure on lane `13` (or `14` if occupied), replacing any existing transition at that spot.
  * **Return to original scene when done**: places a transition at beat 1 of the measure after the range returning to the scene of the first note after the range, unless a transition already exists in between.
  * If both `13` and `14` are occupied at beat 1, it notifies you that the transition could not be placed—insert it manually.
  * If the keysound table lacks that scene's keysound, it **writes a new definition** using the same path pattern (`5번 씬 wav폴더\051001_...`). It does not create audio files, so previewing requires that scene's WAV folder.
  * Column, ID range, and selection filters still apply. Converted notes and newly inserted transition notes stay selected, and one `Ctrl+Z` reverts everything.
* 🧰 **Change Speed** converts matching notes to the selected speed (1–3) of the **same keysound** (differing only in the last two UID digits, e.g., ground `011001` → `011003`, air `011004` → `011006`). Adds new `#WAV` definitions if missing; skips scene-transition and boss-choreography notes that have no speed (`Ctrl+Z` reverts everything in one step).
* 🔗 Double-clicking a `.bms` in File Explorer opens it in the already-running window (single instance). Use File(F) → **Unregister BMS File Association from Explorer** to revert.
* ⌨️ **Import Keyboard BMS** uses the **Import Note Speed** (1–3) configured under **Edit(E)** when generating definitions.
* **Import Keysound Table from Another Chart...** (**Edit(E)** menu) copies `#WAV` definitions directly from another Muse Dash chart.
* Per-keysound lists in Statistics and Control Panel **show only IDs actually used by notes**. Seeing `(Unregistered key)` means some notes reference an ID without a `#WAV` definition.
* All four auxiliary windows (🧰 Search · 🎨 Palette · 📊 Note Statistics · 🎛️ Control Panel) close with `Esc`.

---

## 7. Keysounds (`#WAV`) — Brushes for Placing Notes

In Muse Dash, **the leading 6 digits (UID) of the keysound filename determine the note type** (→ [muse_dash.md §2](muse_dash.md)).
Thus, "which keysound you picked" directly means "which note type you place."

| Button | What it does |
|:---|:---|
| **Add Keysound** | Selects WAV · OGG files and registers them starting from the lowest free keysound ID (matching 2-digit/3-digit chart width). Both the right panel and 🎨 Palette support multi-select, and a batch added together undoes in one `Ctrl+Z`. If a missing file is hit mid-batch, it stops there while keeping earlier ones. Drag-and-drop onto the window currently accepts `.wav` only |
| **Delete Keysound** | Prompts first if any notes use that ID. Deleting turns those notes into silent "ghost notes" |
| **Test Play** | Previews the selected keysound |

* Starting with **New** leaves the **keysound table empty**. You must add WAV files named with Muse Dash UIDs before placing notes.
  Using Import Keyboard BMS auto-generates 6 definitions for normal notes and holds (→ [keyboard_bms_downmix.md §5](keyboard_bms_downmix.md#5-auto-generated-keysound-definitions)).
* On save, `#WAV` paths are written **relative to the chart file**. When moving a chart to another folder, move its scene WAV folders too.
* If a file wasn't at its declared path and was resolved by searching subfolders, saving **preserves the originally written path verbatim**.
* Playable keysound formats: WAV (8/16/24/32-bit PCM · 32-bit float) and OGG. Other WAV formats fall back to Windows default playback, which cannot mix chords and cuts off previous sounds.

---

## 8. HEADER and Grid Settings

### HEADER

Edit `#TITLE`, `#ARTIST`, `#GENRE`, `#BPM`, `#PLAYER`, `#RANK`, and `#LEVEL`. Empty text fields (Title, Artist, Genre, Level) are omitted when writing the file.

* **BPM accepts up to 4 decimal places.** Changing it flashes the grid green once, redraws, and moves placed notes along with the grid.
* There is **no UI to insert mid-song BPM or time-signature changes.** Existing entries in a file are read onto the grid and preserved verbatim on save.
* **Auto BPM** (below `#BPM` box): Measured when opening audio (OGG) and shown like `iBMSC 120.30 · Precise 120.00`. **Not applied automatically**—pick the right value and enter it into `#BPM` yourself. Shows `"Shown after opening OGG"` without audio, or `-` if undetectable.
  * **iBMSC**: Exact port of iBMSC's auto-BPM formula scanning at 0.01 steps. If beats don't start near 0 s it can report off-multiples (e.g., 3/4×), and **decimals are unreliable** (even a dead-accurate 120 BPM click can read `120.30`).
  * **Precise**: Scans a five-band attack curve down to 0.002 resolution. Trust this one for decimals.
  * Both scan **60–199.99 BPM** only; values ≥ 200 are not detected.
* **Grid-Fit Advice** (colored box below Auto BPM): Checks whether audio attacks drift consistently to one side of the 16th-note grid at the current BPM & offset, updating whenever either changes:
  * Green — **Safe to align by waveform.**
  * Brown — **Listen by ear while aligning.** A song where the audio fits even though the waveform looks off. Shifting offset or notes to match the waveform here will actually break sync. Lower playback speed to ~0.3x and listen.
  * Hidden if no audio is loaded or too few attacks exist. Raw drift numbers are intentionally hidden.

### Grid Settings

| Setting | Range | Meaning |
|:---|:---:|:---|
| Measures | 1–10000 | Automatically ensures enough measures for audio length and placed notes; cannot shrink below that (min 32) |
| Beat / Measure | 1–192 / 1–48 | Grid subdivision. Use `12/4` · `24/4` for tuplets (→ [grid_specification.md](../specifications/grid_specification.md)) |
| Vertical Zoom | 1–32 | Timeline length. Also adjustable with `Ctrl+Wheel` over the grid |
| Grid Horizontal Zoom | 0.25–4 | Lane width |
| Waveform Horizontal Zoom | 0.25–4 | Waveform **amplitude** scale. Raise to spot kicks in quiet songs |
| Playback Speed | 0.1–1.0 | Listening speed only; does not alter chart |
| Audio Offset | −200 to +200 ms | Shifts audio on timeline. **Not applied in-game** (→ [beat_sync_workflow.md](beat_sync_workflow.md#-note-audio-offset-is-not-applied-in-game)) |
| ⚡ Auto-fit Offset · Reset 0 | — | Finds offset aligning onsets best to 16th-note grid / resets to 0 |
| Follow Playhead · Snap to Grid (G) · Vertical Lock (D) · Horizontal View · Circle Notes · Hide Unused Channels · Show Note Speed | On / Off | See §2–§5 above. `G` and `D` also toggle via keyboard |

> [!NOTE]
> **View & grid settings are saved automatically.** Zoom, orientation, playback speed, keysound audio/volume, note shape, Show Note Speed, Hide Unused Channels, window bounds, and recent files
> are saved in `%LocalAppData%\muse dash bms editer\settings.json` and persist across launches.
> Inside the chart file itself, only HEADER and Audio Offset (`#BMSEDITER_OFFSET`) are stored.

---

## 9. Undo / Redo (`Ctrl+Z` / `Ctrl+Y`)

| Undone | Not Undone |
|:---|:---|
| Notes (place, delete, move, replace keysound, copy) · Keysound table · Selection at that time | **HEADER** fields (Title, BPM) · **View settings** (zoom, orientation) |

* Exception: Undoing **Import Keyboard BMS** also restores the HEADER from before the import; audio/video opened alongside remains loaded.
* Up to **100 steps** (automatically scaled on huge charts under the 600,000-note `MaxTotalNotes` memory budget while always keeping at least 10 steps). Older entries drop once exceeded.
* **Opening a file or creating a New chart clears history.** Saving does *not* clear history, so you can undo even after saving (save again to write changes).
* The Edit menu shows what will be undone — e.g., `"Undo (Delete Notes)"`.

---

## 10. Opening and Saving

### Opening

| Method | What it opens |
|:---|:---|
| **Open** (`Ctrl+O`) | A single BMS file (`.bms`, `.bme`, `.bml`). **Also opens matching audio (`.ogg`) and video in the same folder** (if absent, unloads audio/video from the previous song) |
| **Open Folder** | Opens chart, OGG, and video **directly inside** the chosen folder. For each kind, prefers a file matching the folder name, otherwise first alphabetically. Changes nothing if no chart exists in the folder |
| **Open OGG** · **Open Video** | Replaces only audio or video. Audio supports **OGG only** (convert MP3 first) |
| **Import Keyboard BMS** | Edit menu. Clears current notes and fills with converted results (→ [keyboard_bms_downmix.md](keyboard_bms_downmix.md)) |

* Encoding (UTF-8 / BOM / Shift_JIS / CP949) is auto-detected and preserved on save.
* Video plays through WebView2; **MP4 (H.264) or WebM** is recommended.

### Saving

* Unsaved changes add **`*`** before the filename in the title bar; saving clears it.
* Saving a new document for the first time asks for a filename, defaulting from `#TITLE`.
* Saves write completely to a temporary file first and then replace atomically. The previous version remains as `OriginalName.bms.bak` in the song folder, plus the last 10 generations and initial `original.bms` are archived in `%LocalAppData%\muse dash bms editer\backups\`.
* If characters don't fit the original encoding (e.g., Korean title in a Shift_JIS chart), it **saves as UTF-8 and notifies you.**
* Lines not managed by the editor (BGM, BPM changes, `#RANDOM` blocks, comments, etc.) are written back verbatim.
* Closing with unsaved changes prompts **Save & Close / Don't Save / Cancel**.

> [!CAUTION]
> **Auto-save runs every 1 minute.** After an abnormal exit, the next launch offers to recover your work. Even so, `Ctrl+S` remains the safest habit.
