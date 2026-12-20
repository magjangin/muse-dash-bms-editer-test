[한국어](../../docs/issues/usability_review.md) · [English](usability_review.md) · [日本語](../../docs-ja/issues/usability_review.md) · [简体中文](../../docs-zh-CN/issues/usability_review.md)

> This is a translation of the Korean document.

# 🧭 Usability Review — Things You Run Into While Using It (2026-09-24)

> [!NOTE]
> * Review date: **2026-09-24** · Baseline commit `9a6a010` · Inspected with all 229 tests passing
> * Method: Read the entire source and **actually reproduced** suspicious interactions (feeding mouse/key input into a headless window, or running the parser on real folders)
> * While [known_issues.en.md](known_issues.md) collects "things where the code is wrong," this document collects **"things where the code runs as written, yet the user gets stuck."**
>   Improvement candidates already covered in other documents (clipboard, drag-move, A-B loop, etc.) are not repeated here → [At the bottom](#-already-in-other-documents)
> * Workarounds until fixed are in [🧯 troubleshooting.en.md](../guides/troubleshooting.md).
> * **Progress status (2026-11-07, code verified at commit `10d0e0e`)** — ✅ = fixed, ◐ = partially fixed. Unmarked items were not re-checked in this pass.
>   ✅ S-7 · ✅ U-10 · ◐ U-11 (`G`·`D` keys added; ✏️ toggle key and number-key grid divisions not yet) · ✅ U-12 (offset handling in `10d0e0e`; length formula later unified into `TimelineControlBase.ComputeTimelineLength`) · ✅ U-13 (no longer caches "file missing") · ◐ U-18 (`Esc` close for Stats & Control Panel only)
> * **Progress status (2026-11-09, commit `b253759`)** — ◐ S-1 (logging, continue using, and mixer exception isolation done; **emergency save remains paired with S-3**) · ✅ S-2 · ✅ U-1 · ◐ U-2 (right-panel keysound list only; 🎨 Palette unchanged) · ✅ U-3 · ✅ U-4 · ✅ U-5 · ✅ U-6 · ✅ U-7 · ◐ U-16 (cut keysounds on stop only; no volume control) · ◐ U-18 (re-placing same cell · multi-add keysounds · Search measure range)
> * **Progress status (2026-11-09, commit `45cc589`)** — ✅ S-1 (including emergency save) · ✅ S-3 · ✅ S-4 (`backups\` 10 generations + original on open) · ✅ S-5 (prompt when >20 items) · ✅ S-8 · ✅ U-8 · ✅ U-9 · ✅ U-11 · ✅ U-14 · ✅ U-15 · ✅ U-16 · ✅ U-17 · ✅ U-18. What remains is ◐ U-2's 🎨 Palette (left as a keyboard-browsable window as intended by the docs).
> * **Further refinements (v0.2.3)** — ✅ S-1 (emergency save & WebView cleanup on `Closed`, plus re-entry/hidden-window guards) · ✅ U-6 (`Path.TrimEndingDirectorySeparator` normalization and shallow/reparse-point guards) · ✅ U-16 (preserve tail on natural song end; stop immediately on manual stop or new file open) · ✅ [Audio] `KeySoundPlayer` clipping-free `int[]` summing and consistent `ResetDocumentState` audio state.

**Split into two groups.**

* **🛡️ Safety Guards (S)** — Ensuring **your work survives** if the app crashes or you misclick. Because this tool takes ~4 hours per song ([authoring_time.en.md](authoring_time.md)), these come **first**.
  Numbering follows the initial list. S-6 was skipped in that list and left blank; S-8 was added during this review.
* **🧭 Usability (U)** — Everyday friction. Ranked by impact from 🥇 → 🥉.

**Verified** column — 🔴 **Reproduced** (verified by actually running it) · 🟠 **Confirmed in code** (certain from reading code; immediately obvious on click)

**Size** column — Effort to fix. **Small** = tens of lines in one file, **Medium** = a new feature

---

## 🎯 At a Glance

### 🛡️ Safety Guards — Never Lose Work ★ Highest Priority (1–2 days total)

| # | Task | Current State | Verified | Size |
|:--:|:---|:---|:--:|:--:|
| [S-3](#s-3-auto-save) | ✅ **Auto-save.** Saves every 60s to `%LocalAppData%\muse dash bms editer\autosave\` (latest 5). Prompts to recover on next launch | ~~`Ctrl+S` only~~ → implemented in `45cc589` | 🟠 | Medium |
| [S-1](#s-1-global-exception-handling) | ✅ **Global exception handling.** Catches UI & background exceptions: log → emergency save → Continue / Exit prompt | ~~No handler~~ → implemented in `b253759`/`45cc589` | 🟠 | Medium |
| [S-2](#s-2-log-location) | ✅ **Log location.** Moved under `%LocalAppData%\muse dash bms editer\logs\` (latest 20 kept) | ~~exe dir `crash.log`~~ → implemented in `b253759` | 🟠 | Small |
| [S-4](#s-4-only-one-bak-copy) | ✅ **Generational backups.** Keeps latest 10 generations + `original.bms` at open time under `backups\` | ~~Overwriting single `.bak`~~ → implemented in `45cc589` | 🟠 | Small |
| [S-5](#s-5-no-confirmation-for-batch-operations) | ✅ **Batch op confirmation.** Prompts when deleting or renumbering >20 notes | ~~Immediate execution~~ → implemented in `45cc589` | 🟠 | Small |
| [S-7](#s-7-race-with-mixer-thread-on-exit) | ✅ **Exit crash.** Frees buffers only after the mixer thread has completely exited | ~~Waiting 300 ms then freeing~~ → `10d0e0e` waits until thread finishes | 🟠 | Small |
| [S-8](#s-8-accidentally-overwriting-a-file-edited-externally) | ✅ **External modification detection.** Alerts on external changes and protects Save/Open | ~~Blindly overwrites~~ → implemented in `45cc589` | 🟠 | Small |

### 🥇 Hit Every Day & Easy to Fix

| # | Friction | Verified | Size |
|:--:|:---|:--:|:--:|
| [U-1](#u-1-space-goes-to-the-last-clicked-button) | ✅ (`b253759`) Fixed so `Space` triggers playback even after focusing buttons/checkboxes | 🔴 | Small |
| [U-2](#u-2-arrow-keys-change-the-brush-after-picking-a-brush) | ◐ (`b253759`) Fixed arrow-key focus in the right-panel keysound list (🎨 Palette keeps keyboard navigation) | 🟠 | Small |
| [U-3](#u-3-ctrls-does-not-work-when-focused-in-a-text-box) | ✅ (`b253759`) Shortcuts such as `Ctrl+S` work properly even while editing Title/BPM fields | 🟠 | Small |
| [U-4](#u-4-clicking-anywhere-during-playback-stops-playback) | ✅ (`b253759`) Keeps playing while interacting with scrollbars, sliders, and other UI controls | 🟠 | Small |
| [U-5](#u-5-silent-failure-when-playback-fails) | ✅ (`b253759`) Displays a user alert when playback fails due to audio device issues | 🟠 | Small |
| [U-6](#u-6-scanning-the-entire-folder-tree-under-the-chart-causes-hangs-or-failures) | ✅ (`b253759`, enhanced v0.2.3) Async, capped, normalized scan on drive roots and large folders | 🔴 | Small |
| [U-7](#u-7-opening-with-ctrlo-leaves-playback-and-previous-audio-running) | ✅ (`b253759`, enhanced v0.2.3) Stops playback and clears previous audio with `ClearAudio()` when opening a new chart/file | 🟠 | Small |

### 🥈 Cuts Workflow Steps

| # | Friction | Verified | Size |
|:--:|:---|:--:|:--:|
| [U-8](#u-8-new-charts-start-with-an-empty-keysound-table) | ✅ (`45cc589`) Added menu item to import keysound table from another chart | 🟠 | Small |
| [U-9](#u-9-missing-keysound-files-are-not-visible-in-the-list) | ✅ (`45cc589`) Improved indicator for missing keysound files in the list | 🟠 | Small |
| [U-10](#u-10-the-long-filter-in-search-is-permanently-locked) | ✅ (`10d0e0e`, uses `IsHoldNote`) Enabled the "Long" filter in Search | 🟠 | Small |
| [U-11](#u-11-shortcut-keys-g-d-written-in-labels-do-not-exist) | ✅ (`10d0e0e`·`45cc589`) Added `G`·`D` keys, ✏️ toggle (`E`), and number keys for grid division (`1~8`) | 🟠 | Small |
| [U-12](#u-12-middle-button-scrub-is-shifted-by-audio-offset) | ✅ (`10d0e0e`, `ComputeTimelineLength`) Accounted for offset and unified timeline length formula | 🟠 | Small |
| [U-13](#u-13-keysound-files-added-later-require-restarting-the-app-to-play) | ✅ (`KeySoundPlayer.GetOrLoad`) Caches missing files for only 2s and retries (decode failures uncached) | 🟠 | Small |

### 🥉 Nice to Have

| # | Friction | Verified | Size |
|:--:|:---|:--:|:--:|
| [U-14](#u-14-settings-are-not-saved) | ✅ (`45cc589`) Persists zoom, view orientation, playback speed, window bounds, etc. in `settings.json` | 🟠 | Medium |
| [U-15](#u-15-no-recent-files-or-drag-and-drop) | ✅ (`45cc589`) Added recent files menu and window drag-and-drop | 🟠 | Small |
| [U-16](#u-16-cannot-lower-keysound-volume-and-keysounds-keep-ringing-after-stop) | ✅ (`b253759`·`45cc589`·v0.2.3) Keysound volume slider and `StopAll()` on manual stop | 🟠 | Small |
| [U-17](#u-17-vertical-zoom-only-spans-a-2x-range) | ✅ (`45cc589`) Expanded vertical zoom range (`1~32`) and added `Ctrl+Wheel` zoom | 🟠 | Small |
| [U-18](#u-18-small-annoyances) | ✅ (`b253759`·`45cc589`) Multi-add keysounds · Esc close · re-placing same cell · search measure cap (`9999`) · clearer toggle text | 🟠 | Small |

---

## 🛡️ Safety Guard Details

> [!IMPORTANT]
> **Build S-3, S-1, and S-2 as a single unit.** All three use the same folder (`%LocalAppData%\muse dash bms editer\`),
> and S-1's "emergency save" simply calls S-3's auto-save function — implementing them separately would duplicate logic.
> Video preview (WebView2) already uses this folder ([`VideoPreviewControl`](../../muse%20dash%20bms%20editer/Views/Controls/VideoPreviewControl.cs)).
> To distinguish from the original `bms editer` app, the actual code currently uses `%LocalAppData%\muse dash bms editer\`.

### S-3. Auto-save

* **Now** — Saving is `Ctrl+S` only. Undo (100 steps) protects against **editing mistakes**, not crashes — if the app closes unexpectedly, the undo history vanishes with it.
* **Why it matters** — One song takes ~4 hours. A single crash wipes everything since the last save, forcing the user to pay a constant mental tax of spamming save.
* **Fix direction**
  1. When `IsDirty`, write to `autosave\` **every 1–3 minutes**. Keep only the **latest few** per document (e.g., 5).
  2. Delete that document's auto-saves upon clean save (`MarkClean`) or closing with "Don't Save." That way, **anything still there on next launch is proof of an abnormal exit.**
  3. On next launch, if anything remains, ask **"Recover?"** — showing original path, save timestamp, and note count.
  4. Undo history isn't recovered; the recovered state becomes the new floor for undo.
* ⚠️ **Trap — `#WAV` relative paths.** [`BmsWriter.Write`](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs) computes keysound relative paths **relative to the save path passed in**.
  If you pass the auto-save folder, paths break relative to it and zero keysounds load upon recovery.
  Generate the content **relative to the original chart path** (passing the original path to the writer) and write only the bytes to the auto-save folder, storing the original path in a tiny sidecar JSON.
  Recovery also needs to resolve against the original folder, and [`BmsParser.Parse`](../../muse%20dash%20bms%20editer/Services/BmsParser.cs) currently only parses relative to **the file's folder**, so an entry point taking "content + base folder" is needed.

### S-1. Global exception handling

* **Now** — There is no centralized exception handler (`Dispatcher.UIThread.UnhandledException`, `AppDomain.CurrentDomain.UnhandledException`, and `TaskScheduler.UnobservedTaskException` are all absent).
  * **12 menu/button handlers are `async void`** (`MainWindow` 9 · `WavPaletteWindow` 1 · `VideoPreviewControl` 2). One uncaught exception kills the app immediately.
  * The keysound mixer thread ([`KeySoundPlayer.AudioLoop`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs)) has no `try/catch` around its loop. A background thread exception **terminates the process immediately.**
  * The `try/catch` in [`Program.Main`](../../muse%20dash%20bms%20editer/Program.cs) logs and **rethrows** — giving no chance to save.
* **Fix direction** — Order is **Log (S-2) → Emergency save (S-3 function) → Prompt**.
  * UI thread exceptions (`Dispatcher.UIThread.UnhandledException`): can be kept alive with `e.Handled = true`, so ask **"Save and Exit? / Continue Using"**.
  * Background exceptions (`AppDomain…UnhandledException`): unrecoverable, so log + emergency save and exit.
  * Never rethrow if emergency save fails; a failure inside the handler must not mask the original cause.
  * Wrap the mixer thread loop in its own `try/catch` so it **only mutes audio and keeps the app alive.**

### S-2. Log location

* **Now** — Writes `crash.log` in the **exe folder** (`AppDomain.CurrentDomain.BaseDirectory`).
  * If installed in a read-only location like `Program Files`, `File.WriteAllText` throws inside **`catch`** and **masks the original exception.**
  * Overwrites every time (only keeping one run) and only catches exceptions that bubble all the way up to `Main`.
* **Fix direction** (✅ implemented — folder `muse dash bms editer`, keeps latest 20) — Write to `%LocalAppData%\muse dash bms editer\logs\crash-yyyyMMdd-HHmmss.log` and swallow write failures. Invoked from the S-1 handler.
  Logging version, open file path, and last invoked command on one line each makes bug reports easy to reproduce.

### S-4. Only one `.bak` copy

* **Now** — [`SafeFileWriter`](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs) leaves **one** `chart.bms.bak` via `File.Replace`, overwriting it on every save.
  On drives where `Replace` isn't supported (e.g., network drives), `.bak` isn't even created.
* **Why it matters** — The moment you notice *"I saved a mistake **two saves ago**,"* the original content is gone. Undo disappears when the app closes, so it cannot cover this case.
* **Fix direction** — Either option works.
  * (A) Keep the **latest 10** in `%LocalAppData%\muse dash bms editer\backups\<chart-hash>\yyyyMMdd-HHmmss.bms` (✅ implemented), while [`SafeFileWriter`](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs) continues leaving the immediate prior `<chart>.bms.bak` next to the chart via `File.Replace`.
  * (B) Let S-3 auto-save handle generations and leave `.bak` as-is.
  * Either way, preserve **the original as opened** (state right before first save) separately — that is the one you want back most often.

### S-5. No confirmation for batch operations

* **Now**
  * 🧰 Search window's **[Delete]** and **[Replace Number]**, and 🎛️ Control Panel's **[Batch Replace]** execute immediately on click.
  * Only 🎛️ Control Panel's **[Batch Delete]** prompts first ([`DeleteWavNotesAsync`](../../muse%20dash%20bms%20editer/ViewModels/ControlPanelViewModel.cs)).
* **Why it matters** — Forgetting one lane toggle in a filter can alter hundreds of notes at once. Undo can recover it, **only if you notice.**
  If the altered notes are off-screen, you keep editing unaware, burying the undo step further away.
* **Fix direction** — When targets exceed a **threshold (e.g. 20 notes)**, prompt `"Delete N notes / Change N numbers?"`.
  Use the same mechanism as Control Panel (`Owner.ConfirmAsync`), and **do nothing** if no dialog can be shown.
  Afterwards, select the modified notes and scroll there so the user immediately sees the result.

### S-7. Race with mixer thread on exit

* **Now** — [`KeySoundPlayer.Dispose`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs) sets `_isDisposed` and waits **only 300 ms** for the mixer thread,
  then unconditionally runs `CloseWaveOut()`, native buffer `FreeHGlobal`, and `_wakeEvent.Dispose()`.
  * If the thread is still running, it **writes to freed buffers** (`Marshal.Copy`), calls `waveOut*` on closed handles, or waits on a disposed event and crashes.
  * `CloseWaveOut` can also be called from two threads concurrently (`_waveOut` has no lock).
* **Why it matters** — Rare, happening only on close when the audio driver is slow to return. Since save confirmation already completed, files are safe.
  Still, a background thread exception **crashes the process at shutdown**, and once S-1 exists it triggers **false emergency saves.**
* **Fix direction** — Wait **until the thread finishes**. The loop sleeps at most 30 ms at a time, so it exits quickly.
  If a timeout is kept, **skip freeing** when timed out (memory leaks during process exit are harmless).
  Restrict device cleanup solely to the mixer thread, and dispose the wait event only after the thread has ended.

### S-8. Accidentally overwriting a file edited externally

* **Now** — Never checks whether an opened file changed on disk (neither timestamp check nor `FileSystemWatcher`). Saving unconditionally overwrites.
* **Why it matters** — Because this editor lacks UI for mid-song BPM changes, the docs explicitly instruct users to **edit the file in a text editor**
  ([release_checklist.en.md §6](../guides/release_checklist.md#6-mid-song-bpm-changes) — `#xxx03` → `#xxx08`, [beat_sync_workflow.en.md](../guides/beat_sync_workflow.md) — `#00002` first measure length).
  If you edit in a text editor while the chart is open, come back, and press `Ctrl+S`, **your text-editor changes vanish silently.**
  They remain in `.bak` once, until the next save overwrites even that (S-4).
* **Fix direction** — Record the file's **last-modified timestamp and size** on open and save. Right before saving, if it changed on disk,
  ask **"Modified externally — Overwrite / Reload (discard editor edits) / Cancel"**.
  Checking on window activation (`Activated`) to warn early is even better.
* **Workaround** — Save in the editor **before** editing externally, and reopen the file in the editor **after** external edits.

---

## 🥇 Detailed Breakdown

### U-1. `Space` goes to the last clicked button

* **Now** — Clicking a toolbar button or right-panel checkbox with the mouse **leaves keyboard focus on that control**.
  Pressing `Space` afterward triggers the focused button first **instead of toggling playback.**
  Reproduced in headless tests by clicking ✏️ then sending `Space` — `IsEditMode` flipped `True → False`.
* **Why it matters** — `Space` is the single most-pressed key. Turning on ✏️ and pressing `Space` to listen turns Edit mode right back off;
  after clicking "Horizontal View," it flips the view; after **Open**, it re-opens the file dialog. Behavior becomes unpredictable.
* **Fix direction** — [`MainWindow.OnKeyDown`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) runs during bubbling, so buttons eat `Space` first.
  Attach a **tunnel-phase `KeyDown` handler** on the window so `Space` always toggles play/stop unless inside a text input.
  Or set `Focusable="False"` on toolbar/panel `Button`s, `ToggleButton`s, and `CheckBox`es (they are mouse-only controls).
  Easy to guard with a headless test — the exact repro snippet becomes the test.
* **Workaround** — Right-click an empty spot on the grid before pressing `Space`.

### U-2. Arrow keys change the brush after picking a brush

* **Now** — [`OnKeyDown`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) passes arrow keys and `Delete` through whenever focus is inside a `ListBox`.
  Because the right-panel keysound list is also a `ListBox`, pressing arrows right after selecting a brush **moves up/down the list = switches your brush.** Same in 🎨 Palette.
* **Why it matters** — "Pick brush → select note → nudge with arrow keys" is a very common sequence, and the brush silently switches mid-sequence.
  The next note you place becomes **the wrong note type**, with no hint on the grid (since type only shows in filenames).
* **Fix direction** — When picking from the keysound list **by mouse**, immediately return focus to the grid.
  Leave keyboard browsing of the list to 🎨 Palette.

### U-3. `Ctrl+S` does not work when focused in a text box

* **Now** — [`OnKeyDown`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) skips **everything including `Ctrl` chords** when focus is inside a `TextBox`.
  This affects Title, Artist, Level boxes, AND **numeric fields like BPM and Measure Count** (which embed a `TextBox`).
* **Why it matters** — "Edit BPM and hit `Ctrl+S`" **does nothing with zero feedback.** Easy to assume it saved.
* **Fix direction** — Handle `Ctrl+S`, `Ctrl+Shift+S`, `Ctrl+O`, and `Ctrl+N` **before** the `TextBox` early-return.
  Keep `Ctrl+Z`/`Y` inside text boxes since they conflict with text editing undo/redo.
  Numeric fields (`NumberBox` / `NumericUpDown`) only commit values on `Enter` or focus loss, so move focus to the grid before saving/closing so **the edited value is committed first**.

### U-4. Clicking anywhere during playback stops playback

* **Now** — [`OnWindowPointerPressedTunnel`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) intercepts clicks across the entire window in the tunnel phase
  and **unconditionally** stops playback — even when dragging scrollbars, sliders, menus, or lists.
* **Why it matters** — You cannot scroll ahead while listening or tweak playback speed/offset on the fly.
  This is why the [Beat Sync Workflow Guide](../guides/beat_sync_workflow.md) had to tell users *"adjust speed first, play second."*
* **Fix direction** — Restrict stop-on-click to **the grid and waveform (`EditorSurface`)**, excluding scrollbars within them.
  Playback speed already supports live updates during playback (`OnPlaybackSpeedChanged` → restarts after 80 ms).

### U-5. Silent failure when playback fails

* **Now** — [`PlayFrom`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Playback.cs) puts the reason into `LastErrorMessage` and returns `false` if opening the audio device fails,
  **yet nothing displays that message.**
* **Why it matters** — If no audio device is available or another app has exclusive access, pressing `Space` appears to do nothing. Users cannot tell whether it's U-1, missing audio, or a device failure.
* **Fix direction** — Add an event to notify the window of playback failures and show it via [`ConfirmWindow.ShowMessageAsync`](../../muse%20dash%20bms%20editer/Views/ConfirmWindow.axaml.cs).
  When no audio file is loaded, a single line like `"Open an OGG file first"` suffices.

### U-6. Scanning the entire folder tree under the chart causes hangs or failures

* **Now** — [`BmsParser.BuildFileNameIndex`](../../muse%20dash%20bms%20editer/Services/BmsParser.cs) scans **everything** under the chart's folder with `SearchOption.AllDirectories`. That throws if it encounters a single unreadable subfolder.
  Reproduced in the real parser using a temp directory with an unreadable subfolder, triggering **`UnauthorizedAccessException` open failure**.
  On this PC, `H:\System Volume Information` is unreadable, so charts placed directly in `H:\` fail to open.
* **Why it matters** — Extracting a chart onto Desktop or drive root is common. The error dialog shows an English path exception, obscuring the cause.
  If a parent folder contains huge subfolders, the UI thread **freezes** until scanning finishes (`LoadBms` is synchronous).
* **Fix direction** — Switch to `new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 3 }`,
  and defer building the index **until a declared path actually fails to resolve on disk**. Most charts resolve directly without scanning.
  [`KeyboardChartReader`](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChartReader.cs) (keyboard BMS import) uses the same helper, so fixing it fixes both.

### U-7. Opening with `Ctrl+O` leaves playback and previous audio running

* **Now** — [`LoadBms`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs) neither stops playback nor touches audio/video.
* **Why it matters**
  * Pressing `Ctrl+O` mid-playback → the previous song's audio keeps playing, and **the old chart's note IDs trigger sounds from the new chart's keysound table**.
  * Opening another song leaves **the old waveform on screen**, keeping measure count stretched to the previous song's length.
* **Fix direction** — Call `StopPlayback(resetCursor: true)` at the top of `LoadBms`.
  If the chart folder contains audio, detect it via [`FolderMedia`](../../muse%20dash%20bms%20editer/Services/FolderMedia.cs) and **open or offer to open it** (Open Folder and Keyboard BMS Import already do this).

---

## 🥈 Details

### U-8. New charts start with an empty keysound table

* **Now** — Starting with **New** leaves the `#WAV` table empty. Placing Muse Dash notes requires adding UID-named WAVs **one by one**.
  Yet [`ImportKeysoundsFrom`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Downmix.cs) — **code to import an entire keysound table from another Muse Dash chart** — already exists, **and nothing calls it** (`HasMuseDashKeysounds` likewise).
* **Why it matters** — Blocks the very first step of the `"New Song = New + Open OGG"` workflow ([README](../../README.en.md) `"Workflow for Creating a Chart"`).
* **Fix direction** — Add **Edit → "Import Keysound Table from Another Chart..."** calling that method.
  Since it **replaces the entire table**, prompt for confirmation if notes already exist (same spirit as S-5). Undo captures the keysound table, so `Ctrl+Z` restores it.

### U-9. Missing keysound files are not visible in the list

* **Now** — The keysound list only displays `#01: filename.wav`. You cannot see whether the file exists on disk or which folder it resolves to.
* **Why it matters** — If you copy a chart and forget the scene WAV folder, the editor just stays **silent without explaining why**, and you only find out inside the game.
* **Fix direction** — Check file existence once on load, tag missing entries with ⚠️, and show the resolved path in a tooltip.
  Adding a **"Missing File"** section next to `(Unregistered IDs)` in 📊 Stats has the same payoff.

### U-10. The "Long" filter in Search is permanently locked

* **Now** — [`NoteSearchViewModel`](../../muse%20dash%20bms%20editer/ViewModels/NoteSearchViewModel.cs) detects long notes via `NoteType.LongStart/LongEnd`.
  Because this editor parses Muse Dash notes **all as `Normal`** (holds are determined by filenames), that filter never activates.
  Meanwhile, [`IsHoldNote`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Holds.cs) even has a comment saying *"used by Search & Stats,"* **yet nothing calls it.**
* **Why it matters** — "Select only holds to delete/move/re-ID" is one of the most useful filters for Muse Dash, yet the button sits permanently disabled.
* **Fix direction** — Point `isLong` to `_owner.IsHoldNote(note)`, and unlock the filter whenever at least one pair exists. Rename "Long" → **"Hold · Sandbag"**.

### U-11. Shortcut keys (G) (D) written in labels do not exist

* **Now** — Checkbox labels in [MainWindow.axaml](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml) say `(G)` and `(D)`, yet `HandleEditorKey` does not handle those keys.
  There is also no key to toggle ✏️ Edit/Select mode.
* **Why it matters** — Users see `(G)` / `(D)` and press them; when nothing happens, they think it's a focus bug (compounded by U-1/U-2).
  ✏️ is the most frequently toggled switch, forcing constant mouse trips and triggering U-1 every time.
* **Fix direction** — `G` = Snap to Grid, `D` = Lock Vertical Position, `E` (or `Tab`) = toggle ✏️. Mapping number keys (`1`=4, `2`=8, `3`=12, `4`=16, `6`=24, `8`=32) to grid divisions would also cut mouse round-trips on tuplets.

### U-12. Middle-button scrub is shifted by audio offset

* **Now** — Waveform scrubbing subtracts offset via [`AudioSecondsAtRatio`](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs),
  whereas middle-button dragging on the grid ([`ScrubFromEditorSurface`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs)) and **Follow Playhead** do not subtract offset.
  The timeline length formula (`GetTimelineLength`) also duplicates the formula from `TimelineControlBase.GetTimelineHeight`.
* **Why it matters** — With +50 ms offset, the cursor lands dozens of pixels away from the mouse. This happens during the exact interaction used most when dialing in audio offset.
* **Fix direction** — Use the control's `AudioRatio` / `AudioSecondsAtRatio` in both places, and centralize the timeline length formula in one place.

### U-13. Keysound files added later require restarting the app to play

* **Now** — [`KeySoundPlayer`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs) caches decode results by file path, **and caches failures (file missing) as `null` too**.
  Even opening a different chart does not clear this cache.
* **Why it matters** — "No sound → put file in folder → still no sound." Users easily assume they copied the wrong file.
* **Fix direction** — Don't cache failures (retry on next play), or clear the cache on chart open.

---

## 🥉 Details

### U-14. Settings are not saved

Vertical/horizontal zoom, horizontal view, circle notes, playback speed, keysound mute, follow playhead, palette icon size, window size/position, and last opened folder
all **reset to defaults on every launch.** Only HEADER and offset live in the file.
→ Saved into `%LocalAppData%\muse dash bms editer\settings.json` and loaded on startup (✅ implemented). Same directory as 🛡️ S-3's auto-save folder.

### U-15. No recent files or drag-and-drop

Users have to browse via dialog every time, even though chart work is mostly resuming an existing project.
→ **File → Recent Files** list (saved in U-14 settings) plus window drag-and-drop: `.bms` → open · folder → open folder · `.ogg` → audio · `.wav` → add keysound.

### U-16. Cannot lower keysound volume, and keysounds keep ringing after stop

Keysounds only have 🔊/🔇. When mixed with BGM, you cannot adjust keysounds if they're too loud or quiet.
Stopping playback also never calls [`KeySoundPlayer.StopAll`](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs), so **already-triggered keysounds keep playing to the end** (only called in tests).
→ Add a keysound volume slider in the right panel (single multiply in the mixer) and call `StopAll()` in `StopPlayback`.

### U-17. Vertical zoom only spans a 2x range

The vertical zoom slider is **10–16** (moved up from 4–8 so note sprites would be larger). This makes it hard to see overall song flow on one screen or spread out 192nd subdivisions. There is also no `Ctrl+Wheel` zoom.
→ Widen range (e.g., 1–32) and support `Ctrl+Wheel` zooming around the cursor on the grid.

### U-18. Small annoyances

| Issue | Where | Fix direction |
|:---|:---|:---|
| Right-panel **[Add Keysound]** allows only one `.wav` at a time (🎨 Palette allows multiple; OGG keysounds already play) | [`MainWindow.OnAddWavClick`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs) | `AllowMultiple = true`, include `*.ogg` in filter |
| ✅ ~~📊 Stats and 🎛️ Control Panel don't close with `Esc`~~ (`OnKeyDown` added to both in `10d0e0e`) | `NoteStatsWindow` · `ControlPanelWindow` | — |
| Re-placing the **same keysound** on the same cell pushes an undo entry and marks `*` | [`PlaceNote`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) | If keysound matches, just play sound without pushing history |
| 🧰 Search measure range capped at `0~999` — parser supports 4-digit measures | [`NoteSearchWindow.axaml`](../../muse%20dash%20bms%20editer/Views/NoteSearchWindow.axaml) | Match maximum to `MeasureCount` |
| Keysound button reads **"🔇 Mute Keysounds"** even while muted, making current state ambiguous | [`KeySoundToggleText`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.cs) | State-based label: "🔊 Keysounds On" / "🔇 Keysounds Off" |

---

## 📌 Already in Other Documents

These are already documented elsewhere, so only references are listed here.

| Topic | Where |
|:---|:---|
| Visually distinguishing hearts, obstacles, and ghosts on the grid | [authoring_time.en.md A-2](authoring_time.md) · [note_circle_icon.en.md](../plans/note_circle_icon.md) |
| Drag-placing hold start to end in one motion | [authoring_time.en.md A-3](authoring_time.md) |
| Clipboard (`Ctrl+C/X/V`) · Mirror · Lane rotation | [authoring_time.en.md B-2](authoring_time.md) |
| A-B section loop playback | [authoring_time.en.md B-3](authoring_time.md) |
| Dragging notes with the mouse to move them | [authoring_time.en.md B-4](authoring_time.md) |
| Keyboard input · live recording | [authoring_time.en.md B-5](authoring_time.md) |
| Two lines in same measure/channel → note loss on save | [muse_dash_specialization.en.md §2-2](../plans/muse_dash_specialization.md#2-2--bug-discovered-while-drafting-this-plan-unrelated-to-holds) |
| Video overflowing outside panel bounds | [known_issues.en.md 25-2](known_issues.md#-25-2-video-overflows-outside-scrollviewer) |

---

## 🔧 Appendix — Code Findings Not Directly Visible to Users

Code-level findings from the same review. They don't cause immediate UX pain, but will trip up upcoming features.

| Finding | Where | Why care |
|:---|:---|:---|
| ✅ (`b253759`) **Redrawing entire grid 30×/sec** during playback (cursor lives on the same control as the grid) | `AffectsRender` on `PlaybackPositionSeconds` in [`TimelineControlBase`](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs) | Instead of the reverted viewport culling (→ [known_issues D](known_issues.md#-d-viewport-culling)), **splitting just the cursor into a thin overlay control** eliminates the cost without disturbing render output |
| ✅ HEADER sync — `PullHeaderFromChart` / `CopyHeaderTo` consistently round-trip TITLE, ARTIST, GENRE, LEVEL, BPM, PLAYER, RANK, and AudioOffsetMs (`BmsWriter.Write` retains 7 parameters) | [`MainWindowViewModel.FileIO.cs`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs) · [`BmsWriter.cs`](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs) | Undo/save mismatch resolved as of `v0.2.x` |
| Undo compares **action name strings** (`"Import Keyboard BMS"`) to decide full-document restore; clones whole document on every edit | [`MainWindowViewModel.History.cs`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.History.cs) | Renaming the string breaks it silently. A "restore document" flag on snapshots solves both |
| ✅ (`b253759`) Undoing Measure Copy restores **empty selection** instead of original notes | [`CopyNotesByMeasureOffset`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs) — selection changed before recording | Swapping two lines fixes it |
| Outdated test packages (`Microsoft.NET.Test.Sdk` 17.3.3 · `xunit` 2.4.2). *(Later in v0.2.x, WAV decoder, recovery, rendering, and audit tests were expanded greatly to 554 passing tests; only minor gaps like Measure Copy UI E2E remain)* | [Test csproj](../../muse%20dash%20bms%20editer.Tests/muse%20dash%20bms%20editer.Tests.csproj) | |
| Stale notes — old references in plans docs *(the old `win-x64.pubxml` was removed in v0.2.3, and dead links `hold_pairing_spec.md` · `game_profiles.md` in code comments were updated to real docs in v0.2.4)* | [personal.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/personal.pubxml) · [release.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/release.pubxml) · [muse_dash_specialization.en.md §7](../plans/muse_dash_specialization.md) | |

---

## 🗺️ Recommended Order

1. **🛡️ S-3 · S-1 · S-2 as one unit** — Create the auto-save folder, have the exception handler call its emergency-save function, and write logs there. 1–2 days. **This alone protects 4-hour charts.**
2. **🛡️ S-8 · S-5** — Both small, both prevent "silently losing edits." S-8 is mandatory as long as docs tell users to open a text editor.
3. **🛡️ S-7 · S-4** — Put S-7 right after S-1 (prevents false emergency saves).
4. **U-1 · U-2 · U-3 together** — All three are "keys go to the wrong place" inside one file ([`MainWindow.axaml.cs`](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml.cs)). Easy to lock down with headless tests.
5. **U-4 · U-5 · U-7 · U-16** — Playback side. Also small, hit every day.
6. **U-6 · U-13 · U-9** — File open and keysound file side.
7. **U-8 · U-10 · U-11** — Wiring existing code or binding keys, giving the highest ROI per line.
