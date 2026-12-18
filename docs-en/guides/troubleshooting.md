[한국어](../../docs/guides/troubleshooting.md) · [English](troubleshooting.md) · [日本語](../../docs-ja/guides/troubleshooting.md) · [简体中文](../../docs-zh-CN/guides/troubleshooting.md)

> This is a translation of the Korean document.

# 🧯 Troubleshooting — Find by Symptom

> [!NOTE]
> * Written: **2026-09-24** · Updated: **2026-12-01** · Target version `0.2.3`
> * Organizes **"why did this happen, and what should I do right now?"** by symptom. Full controls are in [📖 editor_manual.md](editor_manual.md).
> * Items marked **(Defect)** at the end of the heading and ⚠️ denote **editor defects**, whose fix direction is documented in [🧭 usability_review.md](../issues/usability_review.md). Here we list workarounds until they are fixed.

## 🗂️ Quick Jump

| Category | Symptoms |
|:---|:---|
| [📂 Opening](#-opening) | Can't open file · garbled text · folder says no charts · can't open OGG |
| [🔇 Sound & Playback](#-sound--playback) | `Space` won't play · keysounds silent · wrong keysound · playback keeps stopping · keysound rings after stop |
| [👆 Keyboard & Mouse](#-keyboard--mouse) | Keys go to wrong place · notes won't place · won't delete · arrow keys won't move · cursor offset from mouse |
| [🔗 Hold Checker](#-the-hold-checker-shows-an-issue) | How to read 🔴 · 🟡 messages |
| [💾 Saving](#-saving) | Save failed · UTF-8 warning · `.bak` file · note count dropped after saving · external text edits disappeared |
| [🎮 In-Game](#-behaves-differently-in-game) | Missing notes · shifted sync · BPM changes ignored · no sound |
| [🎬 Video](#-video) | Video won't play · overflows outside panel |
| [💥 App Closed](#-the-app-closed-unexpectedly) | Can I recover my work? |

---

## 📂 Opening

### ~~"Failed to open file … Access to the path '…' is denied"~~ (Fixed in 0.1.5)

Unreadable folders are skipped. Subfolder scanning runs **only when the file isn't at the declared path**, and only 3 levels deep.

### Titles or Filenames Look Garbled

**Cause** — When guessing encoding (Shift_JIS / CP949), the editor's strongest evidence is **whether the files listed under `#WAV` actually exist in the folder**.
If you copied only `.bms` without its keysound files, that evidence is missing so it guesses from character shapes and occasionally misses.

**Action** — Keep `.bms` inside **its original folder alongside its keysound files** when opening.

### "No BMS charts in this folder" (Open Folder)

Open Folder checks **only directly inside the selected folder** for `.bms`, `.bme`, `.bml`. It does not scan subfolders or `.pms`.
Select the folder directly containing the chart, or pick the chart via **File → Open**. Your current work is untouched if none are found.

### Failed to Load OGG

* Only **OGG (Vorbis)** audio is supported. Convert MP3/WAV to OGG before opening.
* Even on failure, **any previously loaded audio remains loaded**.

### ~~After Updating, Double-Clicking `.bms` Says "File not found"~~ (Fixed in 0.1.7)

Explorer file associations store **the exe path at registration time**. Unzipping a new version into a different folder or renaming the exe (changed to `muse dash 1 bms editer N.exe` in 0.1.6) caused Explorer to look for the old path.
Since `0.1.7`, launching the new exe **directly once** automatically repairs stale associations whose old exe no longer exists. If the old exe is still there, it assumes you want to keep it—in that case click **File → Register BMS File Association in Explorer...** again.

### ~~Re-exported a Keysound WAV, Still Silent~~ (Fixed in 0.1.8)

Previously, if a WAV was briefly locked by a DAW export, OneDrive sync, or antivirus scan when first read, the failure was cached so that keysound stayed silent **until reopening the chart**.
Since `0.1.8`, failures are not cached and are retried after 2 seconds. If it still doesn't play, the file itself is corrupt (verify with **Test Play** in the keysound list).

### Leftover `chartname.bms.(long hex).tmp` in Song Folder

Leftover artifact from a power loss or forced termination mid-save. The original chart is intact (replaced only after finishing the temp write). Since `0.1.8`, the next save automatically cleans up leftovers **older than 1 hour**. You can also delete them manually.

### ~~Opened Another Chart, Previous Song's Waveform Still Showing~~ (Fixed in 0.1.5 · Improved in 0.2.3)

**File → Open** also loads audio/video from that chart's folder.
If there is no OGG in that folder, the previous song's audio and waveform are cleanly unloaded (`ClearAudio`, 0.2.3). Use **Open OGG** to load new audio.

---

## 🔇 Sound & Playback

### Pressing `Space` Does Not Start Playback

Check in order from the top:

1. **Have you opened an audio file (OGG)?** Playback cannot start without audio. There is no standalone keysound-only playback.
2. **Is the cursor inside a text box?** Then `Space` types a space character.
3. **Playback device issue** — If no audio device is available or another app holds exclusive mode, a dialog explains the reason. Release exclusive mode or check your audio device.

### Cannot Hear Keysounds

| What to check | How |
|:---|:---|
| 🔊 Keysound audio is off | If the right-panel keysound button reads **🔇 Keysound Audio Off**, it is muted. Click it to switch to **🔊 Keysound Audio On** |
| Notes use an **unregistered key** | If 📊 Statistics' per-keysound list shows `(Unregistered key)`, those notes have no sound |
| File declared in `#WAV` is missing | Select it in the keysound list and click **Test Play**. If silent, the file is missing or unreadable |
| Unsupported format | Mixed playback supports WAV (8/16/24/32-bit PCM · 32-bit float) and OGG only. Others (ADPCM, etc.) fall back to Windows default playback, which cannot play chords and cuts off prior sounds |

> [!TIP]
> **If you added or re-exported keysound files later, just play again after 2 seconds.**
> Since `0.1.4` for missing files and `0.1.8` for decode failures, errors are not cached permanently and retry after 2 seconds, so no app restart is needed.

### ~~Opened Another Chart During Playback and Wrong Keysounds Played~~ (Fixed in 0.1.5)

Opening a chart stops playback first.

### Playback Keeps Stopping

Clicking **on the grid or waveform** during playback stops playback on the spot (except the middle button).
Scrollbars, sliders, and menus do not stop playback, so you can adjust playback speed or offset while listening.

### ~~Keysounds Keep Ringing After Stopping~~ (Fixed in 0.1.5)

Stopping playback manually cuts off active keysounds immediately. (When ending naturally at song end, the final keysound rings out.)

If you see `"Playback stopped because the audio device stopped responding"`, check your headset/speaker connection and press `Space` again.
This appears after waking from sleep or unplugging a device; the cursor remains right where it stopped (v0.2.29).

---

## 👆 Keyboard & Mouse

### ~~Pressing `Space` Triggered Something Else~~ (Fixed in 0.1.5)

Even after clicking a button or checkbox, `Space` plays/stops. It only types a space when a text box has focus.

### Arrow Keys Changed Keysound (Brush) Instead of Moving Notes (Defect)

The right-panel keysound list **is fixed** (focus returns to the grid after picking with the mouse).
🎨 The Palette window still keeps focus after picking a tile, so arrow keys move the Palette selection (= brush).

### ~~`Ctrl+S` Didn't Work After Editing Title or BPM~~ (Fixed in 0.1.5)

`Ctrl+S`, `Ctrl+O`, and `Ctrl+N` now work even while a text box has focus. Values typed into numeric boxes are committed before saving.
Note that `Ctrl+Z` inside a text box performs **text undo**, not note undo.

### Clicking Does Not Place Notes

1. **Is ✏️ enabled?** When off, clicking selects instead of placing.
2. **Have you selected a keysound (brush)?** Pick one in the keysound list or 🎨 Palette first.
3. **Are you holding `Ctrl`/`Shift`?** That switches to selection even in Edit Mode.
4. If a note already occupies that cell, clicking **changes its keysound** rather than adding a second note.

### Right-Click Does Not Delete

Right-click deletes only notes **within half a grid cell**. At very fine splits like 192, that window becomes tiny.

* Lower Beat split to around 16 and right-click again, or
* Drag-select in Select Mode and press `Delete`.

Right-click also searches **only within the same measure**. If an un-snapped note (like a tuplet) sits right against a measure end,
the click may snap to beat 0 of the next measure and miss it. Drag-select + `Delete` works reliably there too.

### Arrow Keys Don't Move Selected Notes

* **All-or-nothing rule:** If even one selected note would overlap another note, go out of measure bounds, or hit a lane edge (left of `16`, right of `18`), nothing moves.
* **Vertical Lock (`D`)** blocks time movement if turned on.
* Keyboard focus may still be on a list or slider → [See above](#arrow-keys-changed-keysound-brush-instead-of-moving-notes-defect).

### ~~Middle-Button Drag Moves Cursor Offset From Mouse~~ (Fixed in 0.1.4)

Up to `0.1.3`, middle-button dragging on the grid shifted the cursor by the audio offset when non-zero. Fixed in `0.1.4` to match waveform clicks.

---

## 🔗 The Hold Checker Shows an Issue

The **Hold Inspector** above the right panel appears only when issues exist. Clicking a row selects that note and jumps the grid to it.
Muse Dash determines holds and mashers **per channel in chronological order: odd = Start, even = End**. Words like "start/end" in filenames do not define pairing.
Holds and mashers are counted separately, and each channel (`13`, `14`, `15`, `18`) is counted separately.

| Message | Meaning | Action |
|:---|:---|:---|
| 🔴 *Filename says 'end' but order pairs it as start* (or vice versa) | **First** spot where filename tag and parity diverge. Usually one note was missed or added **somewhere earlier**, flipping every pair after it | Inspect holds on the same channel **just before** this note. Fixing or removing one note fixes everything downstream at once |
| 🔴 *No matching end note for hold start* | Hold count on that channel is **odd**, leaving the final start unpaired | Place an end note or delete the orphan start. In-game logs a "failed to find pair" warning |
| 🟡 *Start and end are at the same position* | Zero-length hold | Move the end later unless intentional |

* **Orange dotted outlines** on the grid mark 🔴 notes. 🟡 items appear in the list only.
* Aim for `Hold pairs: N · No issues` in the bottom status bar.
* Seeing a body (yellow/pink) means **the pair is valid**; if a body connects two wrong notes, an earlier pair shifted.
* Placing `profiles\muse_dash.json` next to the exe **overrides the built-in pairing rules**. If pairing differs from the game, try removing that file first.
  (If that file has syntax errors, it is ignored and built-in rules are used.)

---

## 💾 Saving

### "Failed to save"

Shows the reason: read-only file, locked by another program, or lacking write permission.
**Even when saving fails, the original file is untouched**—replacement happens only after finishing writing to a temp file. Save As elsewhere and resolve the lock.

### "Saved as UTF-8 because characters cannot be represented in original encoding (…)"

Occurs when a Shift_JIS or CP949 chart receives characters outside that encoding (e.g., Korean title in a Shift_JIS chart).
Saving in the original encoding would turn them into `?`, so it switched to UTF-8. **The file is completely valid.**
If the original encoding is strictly required, remove those characters and save again.

### A `chartname.bms.bak` File Appeared

**The content from right before your save.** One `.bak` stays in the song folder, plus the last 10 generations and initial `original.bms` are stored in `%LocalAppData%\muse dash bms editer\backups\`.
If the latest save went wrong, open `.bak` or a file from the backups folder to restore. Safe to delete if unneeded.

### ~~Note count dropped after saving~~ (Fixed in 0.1.4)

Up to `0.1.3`, **when a file had two lines for the same measure and channel with notes at the same position**, saving overwrote one of them (→ [muse_dash_specialization.md §2-2](../plans/muse_dash_specialization.md#2-2--bug-discovered-while-drafting-this-plan-unrelated-to-holds)).
Since `0.1.4`, overlapping notes on the same measure/channel/position split across multiple `#MMMCC:` lines so no notes are lost.
Since `0.1.7`, even when **unusual splits like 7-tuplets mix with fine notes like 1/384** so the LCM exceeds 1920, lines are split without rounding so note positions never drift.

### ~~Edits Made in a Text Editor Disappeared~~ (Fixed in 0.1.5)

If the open file changes externally, returning to the window notifies you, and saving prompts **Overwrite / Reload / Cancel**.
Even if you overwrite by mistake, up to 10 prior generations remain in `%LocalAppData%\muse dash bms editer\backups\`.

---

## 🎮 Behaves Differently In-Game

| Symptom | Cause | Action |
|:---|:---|:---|
| Notes visible in editor don't appear in-game | Lanes `16`, `11`, `12` **are ignored by the game** | Move them to `13` (ground) / `14` (air). Seeing `16`, `11`, `12` in 📊 Statistics means notes exist there |
| Everything in-game is shifted evenly | **Audio Offset** applies only inside the editor | Edit the audio by the offset amount and reset offset to 0 (→ [beat_sync_workflow.md](beat_sync_workflow.md#1-shifted-by-a-constant-amount-from-start-to-finish)) |
| Mid-song BPM changes ignored in-game | Mod does not read `#xxx03` | Rewrite to `#BPMxx` + `#xxx08` in a text editor (→ [muse_dash.md §4](muse_dash.md)) |
| Holds connect wrongly | Pair parity is broken | Clear all 🔴 items in [Hold Checker](#-the-hold-checker-shows-an-issue) |
| Ground note spawns in air | Ground/air is decided by **last two digits of UID, not channel** | Check keysound; `04`–`06`, `10`–`12`, `16`–`18` are air |
| Note SFX don't play | Missing file at `#WAV` path | When moving a chart, **move its scene WAV folders too**; paths are relative to the chart |

See [✅ release_checklist.md](release_checklist.md) for a one-pass checklist before testing in-game.

---

## 🎬 Video

| Symptom | Action |
|:---|:---|
| "This video format/codec is not supported in preview" | Convert to **MP4 (H.264) or WebM** |
| "Video engine initialization failed" · "Video engine error" | Uses Microsoft Edge **WebView2 Runtime**; verify it is installed |
| Video overflows outside right panel when scrolling (fixed, verifying in live app) | Known issue (→ [known_issues.md 25-2](../issues/known_issues.md#-25-2-video-overflows-outside-scrollviewer)). Keep the right panel scrolled to the top |

---

## 💥 The App Closed Unexpectedly

* **Auto-save runs every 1 minute.** Next launch offers a **Recover Work** dialog. Recovering does not overwrite the original file until you save.
* If the saved file looks broken, check the adjacent **`.bak`** or `%LocalAppData%\muse dash bms editer\backups\` (10 generations + `original.bms`).
* If **`%LocalAppData%\muse dash bms editer\logs\`** has a `crash-date-time.log`, it records the cause—attach it when reporting bugs. Only the **latest 20 logs** are kept.
* Errors during click handlers show a dialog instead of crashing. **If that dialog appears, save immediately.**
