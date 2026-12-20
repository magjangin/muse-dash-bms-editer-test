[한국어](../../docs/architecture/code_explanation.md) · [English](code_explanation.md) · [日本語](../../docs-ja/architecture/code_explanation.md) · [简体中文](../../docs-zh-CN/architecture/code_explanation.md)

> This is a translation of the Korean document.

# Code Explanation

This document explains the role of each source file that makes up the editor and how data flows between files.
Whenever you add or remove a file, please update this table as well.

---

## 🧭 0. Overview of Data Flow

```
Open      BmsParser ──> BmsChart (notes · preserved lines · keysound table · BPM changes · measure lengths)
                          │
                          ▼
Edit      Grid click · Search window · Control panel ──> Editing methods on MainWindowViewModel
                          │
                          ▼  Every edit passes through a single choke point: NotifyNotesChanged
          ├─ EditHistory        Records undo slot (full document snapshot)
          ├─ HoldPairingEngine  Re-evaluates hold & masher pairs (muse_dash profile)
          └─ UI Refresh         Grid · Statistics · Control Panel

Render    ChartTimeline (measure position <-> seconds) ──> NoteGridControl · OggWaveformControl

Save      BmsWriter ──> SafeFileWriter (preserves original encoding · temp file then atomic replace · .bak)

Import    KeyboardChartReader ──> LanePlanner ──> DownmixEngine ──> Replaces entire document (single undo step)
```

---

## 📂 1. Models (Data Models)

| File | Role & Core Structure |
| :--- | :--- |
| **[BmsChart.cs](../../muse%20dash%20bms%20editer/Models/BmsChart.cs)** | Container for the entire document. Holds `Header`, `Notes`, `WavTable`, extended BPM table (`BpmTable`), measure length multipliers (`MeasureLengths`), `BpmChanges`, unedited original lines (`PreservedLines`), and whether conditional blocks were present (`HasConditionalBlocks`). Collections are replaced only in `ReplaceContentWith` / `Clear`. |
| **[BmsHeader.cs](../../muse%20dash%20bms%20editer/Models/BmsHeader.cs)** | Title · artist · genre · base BPM · `#PLAYER` (file value 1/2/3) · `#RANK` · level · audio offset (`AudioOffsetMs`, editor-only `#BMSEDITER_OFFSET`). Extended headers are kept in preserved lines rather than stored here. |
| **[BmsNote.cs](../../muse%20dash%20bms%20editer/Models/BmsNote.cs)** | A single note. Holds `Measure`, `LaneId`, in-measure `Position` (`0.0–1.0`), `WavKey`, conditional `BranchId` (`0` = outside branches), and `SourceLineOrder`. The parser always sets `Type` to `Normal`—holds are derived by pair checking rather than mutating notes. Event arguments exchanged by the grid and search (`NotePlacementArgs`, `NoteSelectionArgs`, `NoteCopyResult`, `NoteMoveDirection`, `NoteSelectionSource`) also live here. |
| **[BpmChange.cs](../../muse%20dash%20bms%20editer/Models/BpmChange.cs)** | A single mid-song BPM change (measure, in-measure position, new BPM). Treated uniformly whether it came from `#xxx03` or `#xxx08`. |
| **[BmsRawLine.cs](../../muse%20dash%20bms%20editer/Models/BmsRawLine.cs)** | Original lines written back verbatim without editor interpretation (BGM, BPM changes, 2P channels, extended headers, comments, conditional control lines, etc.). Tracks original line `Order`, `BranchId`, and `IsControlFlow`. |
| **[BmsWavItem.cs](../../muse%20dash%20bms%20editer/Models/BmsWavItem.cs)** | One row in the keysound list. Separately holds the actual playback path (`FilePath`), the raw text written in the file (`SourceText`), and whether a matching filename was guessed in a subfolder (`IsPathGuessed`), so guessed paths are never baked into the saved file. |
| **[LaneDefinition.cs](../../muse%20dash%20bms%20editer/Models/LaneDefinition.cs)** | List of lanes shown on the grid. Default is `16 · 11 · 12 · 13 · 14 · 15 · 18`. Muse Dash only reads channels `13 · 14 · 15 · 18`; the others remain from the keyboard editor days. |
| **[GameProfile.cs](../../muse%20dash%20bms%20editer/Models/GameProfile.cs)** | Rules for one game: `HoldRule` (kind, channel, `HoldRoleRule` for distinguishing starts/ends, `HoldPairingPolicy`, `HoldScope`), `UidTable` for determining types by UID, `DownmixLayout` for downmix screen mapping, and `ProfileVerification` confidence level. Loaded from `Profiles/*.json`. |
| **[HoldModels.cs](../../muse%20dash%20bms%20editer/Models/HoldModels.cs)** | Pair-check results: `HoldLink` (merely points to head/tail notes), `HoldDiagnostic` (orphan start/end, reversed order, etc.), and `HoldPairingResult` combining both. |
| **[WavSearch.cs](../../muse%20dash%20bms%20editer/Models/WavSearch.cs)** | Helper for keysound filename cleanup (`CleanName`, `DisplayName`), `SceneLabel`, trait extraction (`Traits`), and space-separated / Korean initial-consonant search matching (`Matches`). |

---

## ⚙️ 2. Services (Engine)

### 2-1. File Reading & Writing

| File | Role & Key Techniques |
| :--- | :--- |
| **[BmsParser.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.cs)** | Parses BMS files into `BmsChart`. Reads bytes once and detects encoding in order: BOM → strict UTF-8 → CP932/CP949 (whether `#WAV` filenames actually exist in the folder is top evidence). Distinguishes 2-digit vs. 3-digit keysound layouts, keeps non-editable lanes as preserved lines while also parsing `#xxx02` · `#xxx03` · `#xxx08` for the timeline. `BranchTracker` follows conditional control lines and tags each line with a branch ID (`#IF`–`#ENDIF`; inside `#SWITCH`, closes the previous branch and opens a new one at each `#CASE`). Exposes `ReadLinesForAnalysis` so the downmixer shares the exact same encoding detection. |
| **[BmsParser.Headers.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.Headers.cs)** | Phase-1 header reader (`HeaderReader`). Headers inside conditional branches are preserved in place (`BmsRawLine.Wav`), while UI and playback use the non-branch value or, if absent, the first branch's value (v0.2.20). |
| **[BmsParser.MediaPaths.cs](../../muse%20dash%20bms%20editer/Services/BmsParser.MediaPaths.cs)** | Resolves keysound paths. A per-chart file lookup (`MediaLookup`) reads the folder listing once to reduce `File.Exists` round trips (v0.2.27), and searches a subfolder filename index if missing at the declared path. |
| **[BmsWriter.cs](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs)** | Serializes the document to BMS text. Omits empty header values, writes preserved headers and `#WAV` entries (keeping the last entry for duplicate keys), then writes data lines. Non-branch lines are sorted by measure → (source line, lane order), and conditional blocks are emitted **as intact chunks** in original order so outside lines never slip between `#IF` and `#ENDIF` (`GroupConditionalBlocks`). In-measure positions are subdivided by the LCM of denominators (up to 1920); if the LCM exceeds 1920, instead of rounding, notes fitting within the cap are grouped and split into multiple `#MMMCC:` lines (`SplitByResolution`). Multiple notes at the same measure, lane, and position are also split across multiple `#MMMCC:` lines rather than overwriting. |
| **[SafeFileWriter.cs](../../muse%20dash%20bms%20editer/Services/SafeFileWriter.cs)** | Writes completely to a temporary file in the same folder before replacing the original (`File.Replace`). Keeps the previous version as `.bak`, falling back to `Move(overwrite)` on drives that don't support `Replace`. Retries up to 3 times against transient locks from antivirus or cloud sync (OneDrive) and automatically clears `ReadOnly` on `.bak` and the target (v0.1.9). After saving, cleans up leftover `<chart>.<32hex>.tmp` files (artifacts of power loss mid-save) older than 1 hour (`CleanStaleTempFiles`, v0.1.8). |
| **[FolderMedia.cs](../../muse%20dash%20bms%20editer/Services/FolderMedia.cs)** | Rules for picking chart · audio (OGG) · video from a song folder: prefers a file matching the folder name, otherwise the first alphabetically. Shared by Folder Open and Keyboard BMS Import. |
| **[WavKey.cs](../../muse%20dash%20bms%20editer/Services/WavKey.cs)** | Centralizes parsing, formatting, and digit-width rules for base-36 keysound keys (`01`–`ZZ`, `001`–`ZZZ`). |
| **[FileAssociation.cs](../../muse%20dash%20bms%20editer/Services/FileAssociation.cs)** | Registers/unregisters `.bms` · `.bme` · `.bml` in the current-user registry (`HKCU\Software\Classes`). `Unregister()` only removes associations registered by this editor (leaving extensions already reassigned to another app untouched). On startup, `RepairIfStale()` rewrites the association to the current exe **only when the registered exe no longer exists**, restoring links broken by updates without disturbing existing installs. |
| **[ShellNotify.cs](../../muse%20dash%20bms%20editer/Services/ShellNotify.cs)** | Notifies Windows Explorer via `SHChangeNotify` (`FileChanged`) on file save. |
| **[NoteIconImage.cs](../../muse%20dash%20bms%20editer/Services/NoteIconImage.cs)** | Image cleanup extracted from `NoteIcons.cs` (drop-shadow removal · alpha trimming · removing and straightening hammer stems). Pure pixel math kept separate from the catalog. |
| **[NoteIcons.cs](../../muse%20dash%20bms%20editer/Services/NoteIcons.cs)** | Loads note icons (`note_icons/<UID>.png`) matching the leading 6-digit UID of `#WAV` filenames (disk/pixel work runs outside locks), cleans shadows and trims margins, and caches them. Speed 2 & 3 (`yy`) map to speed-1 icons, direction, and scale; if per-speed art is absent, they **share** the speed-1 bitmap (deduplicated so `Dispose` runs once). Scene transitions (`0004yy`) get no direction indicator. |
| **[NoteIconImporter.cs](../../muse%20dash%20bms%20editer/Services/NoteIconImporter.cs)** | Finds note, boss, heart, music note, and scene-transition PNGs from a Spine Support Tool render folder and copies them by UID into `%LOCALAPPDATA%\muse dash bms editer\note_icons`. |
| **[NoteSpeed.cs](../../muse%20dash%20bms%20editer/Services/NoteSpeed.cs)** | Holds speed (1–3) detection and conversion rules for Muse Dash notes (`NoteSpeed`). |
| **[SceneSwap.cs](../../muse%20dash%20bms%20editer/Services/SceneSwap.cs)** | Handles `SceneUid.Of` (extracting leading 6-digit UIDs, shared with `NoteIcons.UidOf` and `WavSearch`), section scene/speed conversion (`SceneWavResolver`), and start/return scene-transition note calculation (`0004xx`). |
| **[AppSettings.cs](../../muse%20dash%20bms%20editer/Services/AppSettings.cs)** | Persists preferences that shouldn't reset every launch (zoom · view orientation · circle shape · `ShowNoteSpeed` · playback speed · keysound volume · window bounds · 10 recent files) to `%LocalAppData%\muse dash bms editer\settings.json`. Supports schema versioning, range sanitization (`Sanitize`), corrupt-file backup (`.corrupt.bak`), and runs only in the real app (`EnableDesktopServices`), leaving headless tests untouched. Preserves unrecognized fields via `UnknownFields` (`[JsonExtensionData]`) and never downgrades schema version so **switching between versions never wipes settings**. Cleans `settings.json.*.tmp` older than 1 day on read (v0.1.8). |
| **[AutoSaveStore.cs](../../muse%20dash%20bms%20editer/Services/AutoSaveStore.cs)** | Atomically writes, recovers, and prunes per-session autosaves (`autosave\`, latest 5 copies, `session.lock`-protected) and pre-save backups (`backups\`, latest 10 generations + `original.bms`) under `%LocalAppData%\muse dash bms editer\`. Lists recoverable charts even if `meta.json` is missing or corrupt (as "Untitled" / note count `-1`), and cleans empty unlocked folders older than 1 day (v0.1.8). |
| **[CrashLog.cs](../../muse%20dash%20bms%20editer/Services/CrashLog.cs)** | Thread-safely writes unhandled exceptions to `%LocalAppData%\muse dash bms editer\logs\crash-yyyyMMdd-HHmmss-fff.log`, keeping only the latest 20 files. |

### 2-2. Timeline & Undo

| File | Role & Key Techniques |
| :--- | :--- |
| **[ChartTimeline.cs](../../muse%20dash%20bms%20editer/Services/ChartTimeline.cs)** | **The single source of truth for "measure position ↔ seconds" conversion.** Uses base formula `tick × 240 / bpm` and accumulates measure length multipliers (`#xxx02`) and BPM changes (`#xxx03`/`#xxx08`) at each measure boundary. Grid lines, notes, clicks, playback, and keysounds all query it. → [bpm_sync_principles.md](bpm_sync_principles.md) |
| **[EditHistory.cs](../../muse%20dash%20bms%20editer/Services/EditHistory.cs)** | Undo / Redo stack. Stores full-document snapshots (`EditSnapshot`) after each edit up to 100 entries, pruning the oldest when total notes across snapshots exceed `MaxTotalNotes` (600,000), while always guaranteeing at least `MinDepth` (10) entries. Avoids per-command inverse operations so no edit path can be missed. |

### 2-3. Audio

| File | Role & Key Techniques |
| :--- | :--- |
| **[OggDecoder.cs](../../muse%20dash%20bms%20editer/Services/OggDecoder.cs)** | Decodes background audio (OGG) once into PCM16 via NVorbis; playback and waveform share the result. Resizes the buffer and recalculates duration from actual sample count even if the decoder outputs more or fewer samples than estimated. |
| **[OggAudioPlayer.cs](../../muse%20dash%20bms%20editer/Services/OggAudioPlayer.cs)** | Calls `winmm.dll` `waveOut` directly via `[LibraryImport]`. Playback speed is implemented by changing the device sample rate, so pitch drops along with speed. Queries the audio device rather than wall clock for playback position (`GetPlayedSeconds`). |
| **[OggPeakLoader.cs](../../muse%20dash%20bms%20editer/Services/OggPeakLoader.cs)** | Generates waveform bars (80 buckets/sec, 32–100,000 buckets) and onsets. Onsets are not drawn on screen and are used solely by ⚡ Auto-fit Offset (`TryDetectAudioOffsetMs`). Centralizes the `"bucket i = i × duration ÷ count"` mapping (`GetBucketRatio` / `GetBucketRange`). |
| **[IbmscBpmDetector.cs](../../muse%20dash%20bms%20editer/Services/IbmscBpmDetector.cs)** | Exact numerical port of iBMSC MD's auto-BPM detector. Differs from the original only in range (`60–199.99`) and `0.01` step, retaining the cosine-only scoring limitations (wrong BPM if phase is shifted, unreliable decimals). |
| **[PreciseBpmDetector.cs](../../muse%20dash%20bms%20editer/Services/PreciseBpmDetector.cs)** | Sub-decimal BPM detector. Uses complex exponential inner-product magnitude plus `2×`/`4×` beat weighting on a five-band attack curve (`BuildOnsetCurve`, 5 ms bins). Shares the attack curve with `GridFitAdvisor`. |
| **[GridFitAdvisor.cs](../../muse%20dash%20bms%20editer/Services/GridFitAdvisor.cs)** | Decides between "align by waveform / listen by ear". Checks per 8-measure segment whether attacks cluster to one side of the 16th-note grid; if 3 or more consecutive segments drift ≥ 25 ms to the same side, returns `Listen`. Intentionally hides raw numbers. |
| **[KeySoundPlayer.cs](../../muse%20dash%20bms%20editer/Services/KeySoundPlayer.cs)** | Keysound mixer. Sums pre-decoded PCM into its own `waveOut` stream (44.1 kHz stereo, three ~23 ms buffers, up to 64 voices) so chords and long keysounds never cut off. Automatically reopens on device errors, falling back to Win32 `PlaySound` only for files that fail to decode. Decode failures (locked/corrupt files) are not permanently cached and are retried after 2 seconds (v0.1.8). |
| **[AudioOutput.cs](../../muse%20dash%20bms%20editer/Services/AudioOutput.cs)** | Global switch to mute device output, used for tests and automation (not exposed in the UI). |
| **[StallDetector.cs](../../muse%20dash%20bms%20editer/Services/StallDetector.cs)** | Detects silent audio device stalls via elapsed time. Shared by the keysound mixer (1 s) and background player (3 s) (v0.2.29). |
| **[WavDecoder.cs](../../muse%20dash%20bms%20editer/Services/WavDecoder.cs)** | Decodes keysound WAV (8/16/24/32-bit PCM, IEEE Float, `WAVE_FORMAT_EXTENSIBLE`) and OGG to 44.1 kHz 16-bit stereo with linear-interpolation resampling. |

### 2-4. Hold Pairing (`Services/Holds/`)

| File | Role & Key Techniques |
| :--- | :--- |
| **[GameProfileCatalog.cs](../../muse%20dash%20bms%20editer/Services/Holds/GameProfileCatalog.cs)** | Reads embedded `Profiles/*.json` and overrides matching IDs from a `profiles` folder next to the exe. Rejects incomplete profiles at load time. Infers the game from folder names in the chart path (`DetectFromPath`, used by the downmixer). |
| **[HoldPairingEngine.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldPairingEngine.cs)** | Filters matching notes per rule, groups by `(BranchId, LaneId)`, sorts chronologically, and applies the pairing policy. Never mutates `Chart.Notes`; recomputes cleanly on every edit. |
| **[HoldRoleClassifier.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldRoleClassifier.cs)** | Classifies each note as start, end, or sequence member (by keysound value / filename keyword / filename UID / base filename). For Muse Dash UIDs, `UidTypeResolver` checks **first 4 digits → digits 3–4** so hearts (`0002xx`) are never misclassified as holds. |
| **[HoldPolicies.cs](../../muse%20dash%20bms%20editer/Services/Holds/HoldPolicies.cs)** | Five pairing policies ported from game mods (`NearestUnconsumedTail`, `NearestTailShared`, `FifoQueue`, `ReplacePending`, `Alternate`) and diagnostic messages. Muse Dash uses `Alternate` (odd = start, even = end per channel). |

### 2-5. Keyboard BMS Downmix (`Services/Downmix/`)

→ See [keyboard_bms_downmix.md](../guides/keyboard_bms_downmix.md) for usage and rules

| File | Role & Key Techniques |
| :--- | :--- |
| **[KeyboardChart.cs](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChart.cs)** | Notes parsed from a keyboard chart (`KeyboardNote` — channel, position, normal/long-start/long-end) and chart summary (`KeyboardChart`). |
| **[KeyboardChartReader.cs](../../muse%20dash%20bms%20editer/Services/Downmix/KeyboardChartReader.cs)** | Reads 1P keyboard channels (`16 11 12 13 14 15 18 19`). Ignores 2P, `51–59`, and `#LNOBJ`, and drops non-note channels when a game profile is present. Uses `HoldPairingEngine` rules to tag long-note starts and ends. |
| **[LanePlanner.cs](../../muse%20dash%20bms%20editer/Services/Downmix/LanePlanner.cs)** | Assigns each channel to ground, air, or alternating in three steps: guess by channel number → override via `DownmixLayout` → switch the heavier lane to alternating if ground ratio falls outside `45–55%`. |
| **[DownmixEngine.cs](../../muse%20dash%20bms%20editer/Services/Downmix/DownmixEngine.cs)** | Places notes onto ground (`13`) and air (`14`). Moves to the opposite lane if occupied, and drops if both are occupied or spanned by an active hold. Keeps hold starts and ends in the same lane so pair parity never breaks. Produces stats (`DownmixReport`) for the summary dialog. |
| **[MuseDashKeyResolver.cs](../../muse%20dash%20bms%20editer/Services/Downmix/MuseDashKeyResolver.cs)** | Provides keysound keys for converted notes. Import uses `CreateDefinitions` to write 6 scene-1 note definitions into empty slots; `Resolve` (matching an existing keysound table) is currently used only by `HasMuseDashKeysounds` and tests. |

---

## 🎮 3. Profiles (Game Rule JSONs, Embedded in Exe)

| File | Where Used |
| :--- | :--- |
| **[muse_dash.json](../../muse%20dash%20bms%20editer/Profiles/muse_dash.json)** | **The only profile used by the editor's hold & masher pair checker** (`MainWindowViewModel.Holds`). Contains the UID table and `Alternate` rules. |
| [startrail.json](../../muse%20dash%20bms%20editer/Profiles/startrail.json) · [gunvolt.json](../../muse%20dash%20bms%20editer/Profiles/gunvolt.json) · [stargazer.json](../../muse%20dash%20bms%20editer/Profiles/stargazer.json) · [deflate.json](../../muse%20dash%20bms%20editer/Profiles/deflate.json) · [unbeatable.json](../../muse%20dash%20bms%20editer/Profiles/unbeatable.json) | **Used only when Keyboard BMS Import reads source charts.** Contain long-note rules, rationale references (`source`), and `downmix` layouts for all 5 profiles. |

---

## 🖥️ 4. ViewModels (MVVM ViewModels)

`MainWindowViewModel` is split across 13 partial files.

| File | Role & Characteristics |
| :--- | :--- |
| **[MainWindowViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.cs)** | Core hub. Handles header and grid settings bindings, `Timeline`, measure count (floored at max of audio vs. chart), audio offset and auto-fit (`TryDetectAudioOffsetMs`), dirty tracking (`IsDirty`) and window title, and `Dispose`. |
| **[MainWindowViewModel.Editing.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs)** | Note placement, deletion, movement (atomic—all stay put if any note cannot move), measure duplication, bulk keysound replacement, and selection. **All edits go through `NotifyNotesChanged`**, which triggers undo recording and hold-pair recomputation together. |
| **[MainWindowViewModel.Editing.Extended.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.Extended.cs)** | Select all (`Ctrl+A`), cut (`Ctrl+X`), copy (`Ctrl+C`), paste at cursor (`Ctrl+V`), mirror lanes (`Ctrl+M`), quantize to current grid (`Ctrl+Q`), and edit batching (`Begin/CommitNoteEditBatch`) to group drag edits into a single undo step. |
| **[MainWindowViewModel.History.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.History.cs)** | Undo / Redo commands, snapshot capture, and restoration. Restores notes, keysound table, and selection—and also headers and preserved lines when undoing a keyboard BMS import. |
| **[MainWindowViewModel.Holds.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Holds.cs)** | Re-evaluates pairs via `muse_dash` profile (`RecomputeHolds`) and exposes hold bodies (`HoldLinks`), warning notes (`HoldProblemNotes`), status bar summary, and inspector list items. |
| **[MainWindowViewModel.Loop.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Loop.cs)** | 🔁 A-B loop playback (ported from rhythm bms editer). Stores bounds as **measure positions** (`LoopStartPosition`/`LoopEndPosition`, `NaN` when unset) rather than seconds so they follow the same measures across BPM/offset edits. Cursor → measure uses `PlaybackPositionSeconds + AudioOffsetSeconds` (same formula as paste). `Playback` calls `TryGetLoopSeconds` (audio time, clamped to audio end), `ShouldWrapLoop`, and `LoopPlayStart`. Not written to files; cleared by `ResetDocumentState`. |
| **[MainWindowViewModel.Playback.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Playback.cs)** | Play / Stop, scrubbing (moves cursor only during drag, plays once on release), 16 ms timer polling device playback time to move cursor, and binary-searching keysounds in that interval. `KeySoundWindow` governs the trigger range: resets on backward seeks and caps late timer ticks to the last 0.25 s to prevent burst playback. |
| **[MainWindowViewModel.FileIO.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.FileIO.cs)** | BMS open / save (falls back to UTF-8 and notifies if characters don't fit original encoding), async OGG loading (retains existing audio on failure), video linking, and New File. `PullHeaderFromChart` and `CopyHeaderTo` live here. |
| **[MainWindowViewModel.Downmix.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Downmix.cs)** | Keyboard BMS import. Rejects charts with conditional blocks, generates note definitions, prompts before overwriting, replaces the whole document (single undo step), opens audio/video from the source folder, and formats `DescribeDownmixReport`. |
| **[MainWindowViewModel.AutoSave.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.AutoSave.cs)** | Periodic autosave timer, `EmergencySave`, `RecoverAutoSave`, external change detection (`HasExternalChange` / `ShouldNotifyExternalChange`), and settings apply/save. |
| **[MainWindowViewModel.Scenes.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Scenes.cs)** | Section scene conversion (`ConvertSectionToScene`). Converts notes within a measure range to the chosen scene's matching keysounds and inserts entry/return scene-transition notes (single undo step even if new `#WAV` entries are added). |
| **[MainWindowViewModel.Speed.cs](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Speed.cs)** | Bulk note speed conversion (`ConvertNotesToSpeed`). Switches selected notes to target speed (1–3) keysounds and adds `#WAV` definitions if needed (single undo step). |
| **[ControlPanelViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/ControlPanelViewModel.cs)** | 🎛️ Control Panel. Inherits aggregation from `NoteStatsViewModel`, selects notes by lane or keysound row on the grid and scrolls to them, and handles previewing, bulk ID replacement, and confirmed bulk deletion. |
| **[NoteStatsViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/NoteStatsViewModel.cs)** | 📊 Statistics window (read-only). Counts notes per active lane and keysound in a single loop; the single source of truth for aggregation. |
| **[NoteSearchViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/NoteSearchViewModel.cs)** | 🧰 Search / Delete / Replace window. Finds notes by measure range, keysound key range, lane, and selection state to select, delete, rekey, or shift-copy across measures. |
| **[WavPaletteViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/WavPaletteViewModel.cs)** | 🎨 Keysound Palette window. Directly reads/writes `SelectedWavItem` on the main ViewModel so it always stays synced with the sidebar brush. Includes search filter and 4 icon size levels. |
| **[WavTraitFilter.cs](../../muse%20dash%20bms%20editer/ViewModels/WavTraitFilter.cs)** | Four dropdown filters (Scene · Type · Position · Speed) shared between 🎨 Palette and 🎛️ Control Panel. |
| **[OwnerObservingViewModel.cs](../../muse%20dash%20bms%20editer/ViewModels/OwnerObservingViewModel.cs)** | Base class for auxiliary window ViewModels. Pairs main-ViewModel event subscription with unsubscription on window close. |
| **[BulkObservableCollection.cs](../../muse%20dash%20bms%20editer/ViewModels/BulkObservableCollection.cs)** | Collection that swaps all items and fires a single `Reset` notification, preventing per-keysound recomputation storms when opening a chart. |

---

## 🎨 5. Views & Controls (UI)

| File | Role & Rendering Mechanism |
| :--- | :--- |
| **[MainWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/MainWindow.axaml)** | Top-level window: menu, toolbar, grid & waveform, right panel (hold inspector, video, header, grid settings, audio offset, keysound list), and status bar. Handles window-wide shortcuts (`Ctrl+N/O/S/Z/Y`, `Space`, `Delete`, arrows, `Esc`), 3-way unsaved-changes prompt on close, single-instance-per-type auxiliary windows, middle-button scrubbing, and playhead scroll following. |
| **[TimelineControlBase.LoopRegion.cs](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.LoopRegion.cs)** | Draws the A-B loop band and A/B lines identically on both grid and waveform using `MeasurePositionToTimeline`. Draws the band below grid lines and lines above grid lines so they aren't hidden by measure lines, and draws `"A"`/`"B"` labels only on the waveform so lane-1 notes aren't obscured. |
| **[TimelineControlBase.cs](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs)** | Shared base for grid and waveform: zoom/BPM/timeline properties, `ComputeTimelineLength` (also called by `MainWindow`), `EnumerateGridLines`, offset-adjusted `AudioRatio`, playhead rendering, and BPM-change flash. → [grid_specification.md](../specifications/grid_specification.md) |
| **[NoteGridControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/NoteGridControl.cs)** | Renders the grid and notes. Draws hold/masher bodies (yellow/pink) beneath notes and orange dotted rings around broken-pair notes. Handles left-click placement (snap on/off), right-click delete, and marquee selection (additive with `Ctrl`/`Shift`, binary-searching only the time range). Clips grid and notes to **the visible viewport only** (keeping background rect unclipped to receive clicks) and caches properties once per render/hit-test via `CaptureAxis()`/`CaptureNoteStyle()`. Places entry-direction triangles at top-right of note icons (speed circles were removed as they cluttered direction) and optionally draws a top-left speed badge when `ShowNoteSpeed` is enabled (off by default, saved in `settings.json`). |
| **[OggWaveformControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/OggWaveformControl.cs)** | Draws waveform bars and `#003 (5.7600s)` measure/time labels. Onset vertical lines were removed as distracting (do not re-add). Left-click/drag moves playback position. |
| **[VideoPreviewControl.cs](../../muse%20dash%20bms%20editer/Views/Controls/VideoPreviewControl.cs)** | Embeds a WebView2 viewport next to the grid (lazy-initialized on video load), serves local files via virtual host, and syncs playback every 0.2 s. → [video_ogg_principles.md](video_ogg_principles.md) |
| **[NumberBox.cs](../../muse%20dash%20bms%20editer/Views/Controls/NumberBox.cs)** | Numeric input control avoiding Avalonia 12 `NumericUpDown`'s UIA `decimal` exception. |
| **[ConfirmWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/ConfirmWindow.axaml)** | Shared dialog for OK/Cancel, alert-only, and Save/Don't Save/Cancel 3-way prompts. Closing the window directly always returns "Cancel". |
| **[ControlPanelWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/ControlPanelWindow.axaml)** | 🎛️ Modeless Control Panel window. List items carry no click commands; all actions use explicit buttons outside the list. |
| **[NoteSearchWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/NoteSearchWindow.axaml)** | 🧰 Modeless Search / Delete / Replace window. Closes on `Esc`. |
| **[NoteStatsWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/NoteStatsWindow.axaml)** | 📊 Modeless Statistics window (read-only). |
| **[WavPaletteWindow.axaml / .cs](../../muse%20dash%20bms%20editer/Views/WavPaletteWindow.axaml)** | 🎨 Modeless Keysound Palette window. Supports adding multiple WAVs at once. |

`MainWindow` code-behind is split into 6 role-based partial files (same behavior, broken down from a single 1,100-line file):

| File | Responsibility |
| :--- | :--- |
| `MainWindow.axaml.cs` | Constructor · ViewModel wiring · close prompt · layout orientation, scroll, and playhead following on ViewModel property changes |
| `MainWindow.Files.cs` | Open · save · folder/audio/video loading · keyboard BMS import · add keysounds · file associations |
| `MainWindow.Keyboard.cs` | Shortcuts (tunneling `Space`, `Ctrl` combos, grid editing keys, single-key shortcuts) |
| `MainWindow.Tools.cs` | Opening modeless auxiliary windows (search · stats · control panel · palette) and importing note images |
| `MainWindow.Scrub.cs` | Mouse scrubbing over waveform/grid and click-to-stop during playback |
| `MainWindow.Desktop.cs` | Desktop-only services (settings · autosave · drag-and-drop · single-instance IPC receiver · external modification watcher) |

---

## 🚀 6. App Entry Point & Publishing

| File | Role |
| :--- | :--- |
| **[Program.cs](../../muse%20dash%20bms%20editer/Program.cs)** | Boots the Avalonia app. Writes unhandled exceptions to `%LocalAppData%\muse dash bms editer\logs\` (`Services/CrashLog.cs`, keeps latest 20 `crash-*.log` files). **Single instance**: checks a named mutex (`Local\MuseDashBmsEditer_SingleInstance`) for an existing window, forwards any CLI chart path over a per-session named pipe (`MuseDashBmsEditer_IpcPipe_{SessionId}`), and exits; the running instance opens it via `App.RaiseExternalOpenRequested`. |
| **[App.axaml / .cs](../../muse%20dash%20bms%20editer/App.axaml)** | Applies the Fluent theme and creates the main window. |
| **[personal.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/personal.pubxml) · [release.pubxml](../../muse%20dash%20bms%20editer/Properties/PublishProfiles/release.pubxml)** | Single-exe publish profiles for #1 Personal (`muse dash 1 bms editer 1.exe`, assets embedded) and #2 Release (`muse dash 1 bms editer 2.exe`, external assets). |

---

## 🐍 6-1. CLI Helper Utilities (`tools/`)

| File | Role |
| :--- | :--- |
| **[downmix_variety_master.py](../../tools/downmix_variety_master.py)** | Organic downmix CLI converting keyboard BMS (Sixtar Gate, etc.) into Muse Dash 2-lane charts (`hwa2.bms`). Supports phrase clustering, long-span section themes, boss choreography, climax scene transitions, and splitting measures exceeding 1920 resolution. |
| **[convert_circle_cover.py](../../tools/convert_circle_cover.py)** | Python CLI that backs up a song folder's `cover.png` to `cover_orig.png` and atomically applies a centered 1:1 crop and 4× supersampled circular mask. |

---

## 🧪 7. Tests (`muse dash bms editer.Tests/`)

xUnit + Avalonia Headless (**537** tests as of v0.2.3). Parallel execution is disabled because headless windows share one dispatcher thread (`AssemblyInfo.cs`, `HeadlessAppFixture.cs`, `HoldTestSupport.cs`).

| Group | Files |
| :--- | :--- |
| File round-trip & save safety | `BmsRoundTripTests` · `RoundTripCleanlinessTests` · `SaveIntegrityTests` (including conditional blocks) · `EncodingDetectionTests` · `AudioOffsetTests` |
| Timeline · grid · waveform | `ChartTimelineTests` · `GridLineTests` · `WaveformTimeAxisTests` · `TimelineRenderingTests` (layered controls & viewport) |
| BPM & grid fit | `IbmscBpmDetectorTests` · `GridFitAdvisorTests` · `GridFitAdviceUiTests` |
| Autosave & settings | `AutoSaveAndSettingsTests` |
| Editing · undo · dirty state | `NoteEditingTests` · `EnhancedEditingTests` · `UndoRedoTests` · `DirtyTrackingTests` |
| Hold pairing | `HoldPairingTests` · `HoldRenderingTests` (pixels) · `HoldPanelSmokeTests` |
| Note icons · scenes · speed · filters | `NoteIconTests` · `NoteIconImporterTests` · `NoteSpeedTests` · `SceneConvertTests` · `WavSearchTests` |
| Downmix | `DownmixTests` · `DownmixRealChartTests` |
| Windows & auxiliary windows | `WindowSmokeTests` · `UndoUiSmokeTests` · `ControlPanelTests` · `LoadPerformanceTests` |
| Audio · resilience · other | `KeySoundPlayerTests` · `PlaybackSpeedAndKeySoundTests` · `LoopPlaybackTests` (A-B loop: playback wrap, `[`/`]`/`L` keys, band pixels) · `FolderMediaTests` · `AuditResilienceTests` · `AuditV017Tests`–`AuditV024Tests` and per-version suites from `AuditV0216Tests` onward · `RepositoryConsistencyTests` (version, SDK, packaging rules, doc links) · `ChartFuzzTests` (600 random charts open→save→open) |

> The "real chart/asset" tests in `DownmixRealChartTests`, `DownmixTests`, `HoldPairingTests`, and `NoteIconImporterTests` read game folders (`H:\…`) on this dev PC.
> On PCs without those folders, they log one line and **pass** (not counted as skipped).
