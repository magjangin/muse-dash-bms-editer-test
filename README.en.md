[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README.

# 🎵 Muse Dash BMS Editer

**A dedicated editor for making Muse Dash custom charts as BMS files.**

Place notes while looking at the audio waveform, and save them according to Muse Dash's rules.
It catches **hold and masher pairs**, which ordinary BMS editors cannot show, before you even launch the game,
and **automatically converts keyboard BMS (4K/5K/7K) found online into Muse Dash's two lanes**, laying down the rhythm skeleton in one go.

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)
![Avalonia 12](https://img.shields.io/badge/Avalonia_UI-12-8B44AC)
![Windows](https://img.shields.io/badge/platform-Windows-0078D4)
![version](https://img.shields.io/badge/version-0.2.32-lightgrey)
![status](https://img.shields.io/badge/status-testing-orange)

> [!NOTE]
> **This is an unofficial fan-made tool in the testing stage.** It works as far as making and saving charts,
> but it is still being polished, so finishing one song takes a long time (→ see **Current limitations** below).

---

## 🤔 Why a dedicated editor?

The Muse Dash custom chart mod reads BMS files. BMS files can be opened in ordinary BMS editors too,
but Muse Dash **records the note type not in the note itself but in the `#WAV` file name.**

```
#WAV01 011001_normal.wav     ← Regular enemy
#WAV02 010201_hold.wav       ← Hold     (digits 3–4 of the 6-digit UID at the start of the file name are 02)
#WAV03 010401_sandbag.wav    ← Masher   (digits 3–4 are 04)
#WAV04 000201_hp_heart.wav   ← Heart    (the first 4 digits are 0002 — not a hold even though digits 3–4 are 02)
```

So in an ordinary editor, **enemies, hearts, holds, and mashers all look like the same dot**.
Holds are paired by the rule "on the same lane, odd-numbered ones are starts and even-numbered ones are ends,"
so if even one is missing, every pair after it goes out of alignment. Until now, you could only find this out **by launching the game**.

This editor knows Muse Dash's rules.

| | Ordinary BMS editor | This editor |
|:---|:---|:---|
| Holds & mashers | Start and end shown as separate dots | Pairs them and draws them **as a body** (holds yellow · mashers pink) |
| When a pair is broken | Discovered in the game | Shows a list of broken measures **before you launch the game** |
| Starting a new chart | Place notes one by one | Import a keyboard BMS and **generate the rhythm skeleton automatically** |
| BPM changes & time signature changes | Varies by editor | Reads `#xxx03`·`#xxx08`·`#xxx02` to keep the grid, waveform, and playback position aligned, and leaves them exactly as written when saving |

---

## ✨ Features

### 🎹 Automatic conversion from keyboard BMS to Muse Dash's 2 lanes
- With just one 4K/5K/7K BMS of the same song, you get **ground (`13`) and air (`14`) placement plus holds** in one go. No Muse Dash chart or WAV files are needed.
- For 4K, keys 1 and 2 → ground, keys 3 and 4 → air. For 7K, the left side → ground, the right side → air, and the middle is distributed alternately.
- If notes lean toward one lane, the balance is corrected automatically (measured over 20 songs: average ground ratio 50.7%).
- Long notes become hold starts and ends on the same output lane, and simultaneous hits or overlapping holds are moved to the opposite lane.
- If the source folder has audio (`.ogg`) or video, they are **opened together** so you can listen right away.
- Title, BPM, BPM changes, and measure lengths are imported too, and a single `Ctrl+Z` undoes the whole import.
- 📖 [Keyboard BMS downmix guide](docs-en/guides/keyboard_bms_downmix.md)

### 🔗 Hold & masher pair checker
- Identifies holds and mashers by the 6-digit UID in the `#WAV` file name, and pairs them in the order they appear on the same lane.
- Correct pairs are drawn as bodies on the grid, and misaligned spots are marked with **orange dotted lines**.
- Shows a list of measures with broken pairs; selecting a row jumps to that spot.

### 🎧 Timing alignment while watching the waveform
- Draws the **waveform** of the OGG audio next to the grid.
- When you open audio, it measures an **automatic BPM** (iBMSC method · precise) and tells you whether this song **can be aligned by the waveform or needs to be checked by ear**.
- **⚡ Automatic offset alignment**: analyzes the attacks in the audio and calculates the offset that best fits a 16th-note grid.
  The offset is applied **only to the editor view** and is not reflected in the game. Use the measured amount to fix the audio itself (→ [Beat sync guide](docs-en/guides/beat_sync_workflow.md#1-shifted-by-a-constant-amount-from-start-to-finish)).
- You can listen at a slower playback speed of **0.1x – 1.0x** to check by ear.
- 🔁 **Loop section (A-B)**: set the start with `[` and the end with `]`, and only that section repeats. `L` toggles it on/off (if no section is set, it uses the measure of the selected note, otherwise the measure where the cursor is). You no longer need to scrub back every time you fix a few measures.
- Note keysounds are mixed in and played in real time (WAV/OGG, chords and rapid hits supported). You can also mute just the keysounds and listen to the audio alone.
- Shows the BGA video in sync with the playback position.
- 📖 [Beat sync workflow guide](docs-en/guides/beat_sync_workflow.md)

### ✏️ Editing tools
- Grid snap on/off (turn it off to place tuplets), vertical/horizontal view toggle, square/circle note shapes.
- 🖼️ Once you import note images, enemies, bosses, hearts, music notes, and scene transitions appear **exactly as they look in the game**, and notes that appear from above or below get a **direction triangle**.
  Turning on the **Show note speed** checkbox in the right panel (below **Hide unused channels**) also shows a speed (1–3) number badge at the top-left of each image (off by default).
- **Undo / Redo** (`Ctrl+Z` · `Ctrl+Y`) — reverts notes and the keysound table together.
- 🧰 Conditional search · bulk delete · bulk replace · measure move/copy · **Change section scene** (switches note keysounds to those of that scene and also inserts the scene transition note)
- 🎛️ Control panel: select notes by lane or keysound all at once to focus, preview, or replace them
- 📊 Note statistics by lane and keysound

### 💾 Saving without breaking the original
- Automatically detects the encoding (UTF-8 / BOM / Shift_JIS / CP949) and **keeps it as is**.
- Restores the original measure divisions using the least common multiple (LCM), so simply opening and saving gives content identical to the original.
- Preserves `#RANDOM` / `#IF` / `#SWITCH` conditional branch blocks in their original structure and order.
  (Header lines such as `#WAV` and `#BMP` and comments written inside a block are moved up to the header at the top of the file.)
- Writes to a temporary file first and then replaces the original (atomic save), keeping the previous state as `.bak`.

### ⏱️ Precise timeline
- Conversion between measure position and time is handled in one place (`ChartTimeline`). The basic formula is `time = tick × 240 / bpm`.
- The grid, waveform, and playback position stay aligned even with mid-song BPM changes (`#BPMxx` / `#xxx08`) and time signature changes (`#xxx02`).

---

## 🛠️ Workflow for making one chart

```
① Start             Import keyboard BMS (Edit → Import Keyboard BMS)  or  New + open OGG
                      ↓
② Align timing      Enter BPM → measure the drift with ⚡ offset (fix the audio) → check by listening at slow speed
                      ↓
③ Place notes       Place notes on the ground (13) · air (14) lanes / refine the skeleton
                      ↓
④ Assign types      Set hearts · obstacles · ghosts · bosses, etc. via #WAV UID
                      ↓
⑤ Check pairs       Check broken pairs in the hold summary at the top and the list
                      ↓
⑥ Save              Ctrl+S → check in the game with the Muse Dash custom chart mod
```

Muse Dash's BMS rules (channels, UIDs, hold pairs, BPM) are summarized in the 📖 [Muse Dash integration guide](docs-en/guides/muse_dash.md).

| Channel | Role |
|:---:|:---|
| `13` | Ground lane |
| `14` | Air lane |
| `15` | Boss entrance/exit |
| `18` | Boss attack |

> The game reads `13` and `14` as the same note channel; ground/air is decided by the last two digits of the `#WAV` UID.
> `13` = ground · `14` = air is this editor's convention. However, hold and masher pairs are counted separately per channel.

---

## ⌨️ Keyboard shortcuts

| Key | Action |
|:---|:---|
| `Ctrl+N` / `Ctrl+O` | New / Open |
| `Ctrl+S` / `Ctrl+Shift+S` | Save / Save As |
| `Ctrl+Z` / `Ctrl+Y` (`Ctrl+Shift+Z`) | Undo / Redo |
| `Space` | Play / Stop |
| `[` / `]` / `L` | Section start (A) / section end (B) / toggle section loop |
| `↑` `↓` `←` `→` | Move the selected note (time · lane) |
| `Delete` | Delete the selected note |
| `G` / `D` | Toggle snap to grid / toggle vertical position lock |
| `E` | Switch between edit / select mode |
| `1` `2` `3` `4` `6` `8` | Grid division 4 · 8 · 12 · 16 · 24 · 32 |
| `Ctrl` + wheel | Vertical zoom centered on the mouse position |
| `Esc` | Clear selection (in a secondary window, closes that window) |

For all mouse controls and secondary windows, see the 📖 [User manual](docs-en/guides/editor_manual.md); if you get stuck, see 🧯 [Troubleshooting](docs-en/guides/troubleshooting.md);
and before putting a chart into the game, see the ✅ [Checklist](docs-en/guides/release_checklist.md).

---

## 🚀 Building and running

### Requirements
- **Windows** (uses Win32 `waveOut` for audio playback and WebView2 for video)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

### Two distribution builds

| File | Icon | Contents |
|:---|:---:|:---|
| `publish/personal/muse dash 1 bms editer 1.exe` | Gold · 1 | Note images **embedded in a single exe** (personal use, not uploaded to the repository) |
| `publish/release/muse dash 1 bms editer 2.exe` | Blue · 2 | exe without embedded images + a `note_icons/` folder next to it |

You can also tell them apart by `(1. 개인용)` ("1. Personal") / `(2. 릴리즈용)` ("2. Release") at the end of the window title.
Because of how .NET single-file apps work, **the exe will not run if you rename it yourself** — the name is set by the publish profile.

### Commands

```powershell
# Run
dotnet run --project "muse dash bms editer/muse dash bms editer.csproj"

# Tests (714 unit and integration tests, including headless window checks)
dotnet test "muse dash bms editer.slnx"

# [Recommended] Build everything at once (builds both #1 personal and #2 release)
.\build_publish.bat

# Or publish per profile:
# 1) #1 personal exe (gold icon, single exe with 100% embedded assets) → publish/personal/muse dash 1 bms editer 1.exe
dotnet publish "muse dash bms editer/muse dash bms editer.csproj" -p:PublishProfile=personal

# 2) #2 release exe (blue icon, package with a separate asset folder) → publish/release/muse dash 1 bms editer 2.exe
dotnet publish "muse dash bms editer/muse dash bms editer.csproj" -p:PublishProfile=release
```

---

## ⚠️ Current limitations

Written down honestly. Details are in the [Known issues](docs-en/issues/known_issues.md), [Chart authoring time](docs-en/issues/authoring_time.md),
and [Real-world usability review](docs-en/issues/usability_review.md) documents.

- **It still takes a long time.** A 340-note Muse Dash chart took about 4 hours, and more than half of that went into "checking that the notes were placed correctly."
  After downmixing, pair checking, undo, and note images were added, a 479-note chart took about 2 hours (measured on 2026-10-19 → [Chart authoring time](docs-en/issues/authoring_time.md)).
- **Note images are not included in the distribution builds.** They are extracted from the game, so they are not included in the repository or the builds; without them, notes appear as solid-color circles.
  You need to make the images yourself: render the notes and bosses from the game bundles with [Spine Support Tool](https://github.com/magjangin/spine-support-tool),
  then choose that render folder in the editor under **Edit → Import note images...**, and they are created automatically in `%LOCALAPPDATA%\muse dash bms editer\note_icons`.
  (You must own Muse Dash, and use the images you make for personal purposes only.)
- **The downmix result is a rhythm skeleton.** The built-in converter only extracts the ground/air rhythm skeleton and holds from a keyboard BMS.
  An organic CLI pipeline that also applies scene enemies, effects, climax transitions, and a 1:1 circle cover in one pass is provided separately in `tools/` (`downmix_variety_master.py`, `convert_circle_cover.py`).
- **`#RANDOM` branches are only preserved.** You cannot pick a branch to view or edit.
- **Windows only.**

---

## 📂 Project structure

```
muse dash bms editer/
├── Models/          BMS chart, header, notes, BPM changes, game profile
├── Services/        Parser/writer, timeline, audio decoding and playback, safe file saving
│   ├── Downmix/     Keyboard BMS → 2-lane conversion
│   └── Holds/       Hold & masher pairing
├── ViewModels/      MVVM view models (CommunityToolkit.Mvvm)
├── Views/           Windows and grid, waveform, and video controls
└── Profiles/        Per-game hold pairing rules (JSON, embedded in the exe)
muse dash bms editer.Tests/   xUnit + Avalonia Headless tests (714)
tools/                        Python CLI tools for organic downmix · 1:1 circle cover
docs/                         Design principles, per-game guides, plans, issue records
```

For an explanation of the code structure, see 📖 [code_explanation.md](docs-en/architecture/code_explanation.md); for the full list of documents, see 📖 [docs/README.md](docs-en/README.md).

---

## 📜 Notes

- This project is an **unofficial fan-made tool** and is not affiliated with PeroPeroGames. Muse Dash is a trademark of PeroPeroGames.
- This repository **does not contain any game files, audio, or charts.**
- **The mod that loads the BMS you make into the game is not included in this repository.**
- This project started as a general-purpose BMS editor for several rhythm games and was later narrowed down to Muse Dash only,
  so `docs/guides/` still contains guides for other games such as Sixtar Gate and GUNVOLT RECORDS Cychronicle.
