[한국어](../../docs/guides/release_checklist.md) · [English](release_checklist.md) · [日本語](../../docs-ja/guides/release_checklist.md) · [简体中文](../../docs-zh-CN/guides/release_checklist.md)

> This is a translation of the Korean document.

# ✅ Pre-Release Checklist (Before Putting Into the Game)

> [!NOTE]
> * Written: **2026-09-24** · Updated: **2026-12-01** · Target version `0.2.3`
> * These are things that look fine in the editor yet **break only in-game**. If even one slips through, you only discover it after launching the game—and that round-trip ate the most charting time (→ [authoring_time.md](../issues/authoring_time.md)).
> * Skim from top to bottom right before saving. Almost all of them can be verified **inside the editor**.

---

## 🔟 Ten-Line Summary

| # | What to check | Where to look in the editor | If wrong in-game |
|:--:|:---|:---|:---|
| 1 | Audio offset is **0.0 ms** | Right panel **Audio Offset** number | Everything is shifted by that many ms |
| 2 | Hold pairs: **No issues** | Bottom status bar `Hold pairs: N · No issues` | Holds/mashers connect wrongly or drop |
| 3 | **0 notes** on `16`, `11`, `12` lanes | Those rows must **not appear** in 📊 Statistics per-lane list | Those notes are silently dropped |
| 4 | No `(Unregistered key)` | 📊 Statistics per-keysound list | Notes with unknown object type |
| 5 | Ground/air UIDs match intent | Pick per ID in 🎛️ Control Panel and check on the grid | Ground note spawns in air (or vice versa) |
| 6 | BPM changes written as `#xxx08` | Search `03:` in a text editor | Mid-song BPM changes are ignored |
| 7 | Check Title & BPM | HEADER panel | Wrong song select metadata or speed |
| 8 | Keysound files are in place | Click **Test Play** in keysound list | Note sound effects do not play |
| 9 | Save → Reopen → Counts match | 📊 Statistics total count, bottom hold-pair count | Note loss during save (rare) |
| 10 | No unsaved `*` marker | Title bar | Just-edited changes aren't in the file |

---

## 1. Reset Audio Offset to 0

The editor's **Audio Offset** is display-only and ignored by the game. It is written to the file only as an editor-specific line `#BMSEDITER_OFFSET`.
If you placed notes aligned to the waveform with a non-zero offset, notes will appear **that many ms late** (or early if `−`) relative to audio in-game.

→ **Edit the audio** by the measured offset and **reset offset to 0** ([beat_sync_workflow.md §1](beat_sync_workflow.md#1-shifted-by-a-constant-amount-from-start-to-finish)).

## 2. Hold Pairs — 🔴 0 Issues

The bottom status bar must read `Hold pairs: N · No issues`. If there is a 🔴, the **Hold Inspector** list appears at the top of the right panel.
Fix from **the topmost (earliest) issue first**. One broken pair early on often flips every pair after it, so fixing the earliest one clears many downstream errors at once.
See [🧯 Troubleshooting § Hold Checker](troubleshooting.md#-the-hold-checker-shows-an-issue) for how to read the messages.

🟡 **Caution** (zero-length hold) does not crash the game, but check whether it was intentional.

## 3. Lanes Ignored by the Game

The mod reads only channels **`13`, `14`, `15`, and `18`**. Notes placed on `16`, `11`, or `12` are silently dropped in-game.

The 📊 **Note Statistics** per-lane list **shows only lanes that contain notes**. If you see a `16`, `11`, or `12` row, there are notes on it.
In 🎛️ Control Panel, select that lane row and click **[Select Lane Notes]** to jump the grid right to them, then use `←` `→` to move them to a valid lane.

## 4. Unregistered Keysounds

If **`(Unregistered key)`** appears in 📊 Statistics' per-keysound list, some notes reference an ID without a `#WAV` definition.
Because Muse Dash determines object type from the filename, the game cannot tell what an undefined note is.
This usually happens when notes remain after deleting a keysound, or when an undefined ID was entered via Search / Control Panel.

## 5. Ground vs. Air Is Determined by UID

While the editor separates `13` = ground and `14` = air by **convention**, the game reads both channels identically and decides ground vs. air from the **last two digits of the UID**
(`04`–`06` · `10`–`12` · `16`–`18` = air, all others = ground → [muse_dash.md §2](muse_dash.md)).
Placing an air UID on `13` still spawns it **in the air in-game**.

In 🎛️ Control Panel's per-keysound list, check filenames, pick IDs one by one, and click **[Select Keysound Notes]** to immediately see on the grid which lanes those notes sit on.

## 6. Mid-song BPM Changes

The mod **does not read `#xxx03` (direct BPM).** It only reads `#BPMxx` declarations + `#xxx08` (→ [muse_dash.md §4](muse_dash.md)).
Because the editor reads both and reflects them on the grid, **no difference is visible on screen.**
Charts imported from keyboard BMS often use `03`.

→ Open the `.bms` in a text editor and search for `03:`. Replace lines like `#00203:A0` with `#BPM01 160` + `#00208:01`
(`A0` in hex is 160).

> [!NOTE]
> **Save in the editor before editing in a text editor, and reopen in the editor afterward.**
> Since v0.1.5, if a file changes externally, the editor notifies you when returning to the window and asks Overwrite / Reload / Cancel on save
> (→ [Usability Review S-8](../issues/usability_review.md#s-8-accidentally-overwriting-a-file-edited-externally)).

## 7. HEADER

* Are `#TITLE` and `#ARTIST` set to what should appear on the song-select screen?
* Is `#BPM` set to the exact value found during beat sync (including decimals)?

## 8. Keysound Files

`#WAV` paths are saved as **paths relative to the chart file** (e.g., `1번 씬 wav폴더\011001_일반 노트1 지상 노멀_dt1.48.wav`).
If you moved the chart to another folder or used "Save As" into a new folder, **move the scene WAV folder along with it**.

Select a few entries in the keysound list (or 🎨 Palette) and click **Test Play** to confirm paths resolve.
However, if a file is missing at the written path, the editor searches subfolders for a matching filename—so even if audio plays, verify in a text editor that the written paths match verbatim.

## 9. Save → Reopen

Final check: **reopen** the saved file and verify that the numbers match.

1. Note down the **total count** in 📊 Statistics and the **hold-pair count** at the bottom.
2. Save with `Ctrl+S`.
3. Reopen the saved file with `Ctrl+O`.
4. Confirm both numbers match and 🔴 is 0.

(Versions prior to `0.1.3` had a bug where notes were overwritten in files with two lines for the same measure & channel → [🧯 Troubleshooting § Save](troubleshooting.md#note-count-dropped-after-saving-fixed-in-014)).

## 10. Did It Actually Save?

If a **`*`** precedes the filename in the title bar, there are unsaved changes.
Even if the cursor is inside a text box (Title, BPM, etc.), `Ctrl+S` saves immediately (for numeric boxes, commit the value first).

---

## ⬜ Not on This List Yet (Unknown Behavior)

The following behaviors **have not been verified in-game yet**. Once confirmed, they will be added above:

* How the mod handles charts containing `#RANDOM` / `#IF` conditional blocks
* Charts with `#STOP` (`#xxx09`) — the editor does not reflect `#STOP` on the grid (→ [beat_sync_workflow.md §3](beat_sync_workflow.md#3-suddenly-goes-out-of-sync-starting-from-a-specific-point))
* Whether song titles break in-game depending on file encoding (UTF-8 / Shift_JIS / CP949)
* Order when boss entrance and exit overlap on the same tick & channel (→ [muse_dash_specialization.md §2-3 U-3](../plans/muse_dash_specialization.md))
