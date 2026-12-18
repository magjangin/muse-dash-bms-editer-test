[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean document.

# 📚 BMS Editer Documentation Index

The official documentation hub covering the architecture, technical implementation principles, per-game modding & integration guides, feature specifications, and issue tracking for the BMS Editer project.

> [!TIP]
> **If you came here to use the editor, read these three first:**
> * 📖 [User Manual](guides/editor_manual.en.md) — What each button does, plus all mouse, keyboard, and auxiliary window controls
> * 🧯 [Troubleshooting](guides/troubleshooting.en.md) — Won't open · no sound · keys go to the wrong place · looks different in-game
> * ✅ [Pre-Release Checklist](guides/release_checklist.en.md) — Ten lines to skim right before saving

---

## 📁 Folder Structure

```
docs/
├── README.md                          # [Current file] Full documentation index & navigation guide
├── architecture/                      # Architecture and core engine implementation principles
│   ├── code_explanation.md            # Full source structure and per-class/module detailed reference
│   ├── bpm_sync_principles.md         # BPM change (#xxx03/#xxx08) & time signature (#xxx02) sync principles
│   └── video_ogg_principles.md        # Low-level audio/video integration & onset detection principles
├── guides/                            # 🎮 Workflow guides and per-game modding/chart injection guides
│   ├── editor_manual.md               # 📖 User manual — layout, mouse/keyboard controls, auxiliary windows, save/undo
│   ├── troubleshooting.md             # 🧯 Troubleshooting — causes & immediate actions by symptom (with workarounds)
│   ├── release_checklist.md           # ✅ Pre-release checklist — issues that look fine in the editor but break in-game
│   ├── beat_sync_workflow.md          # Step-by-step beat sync workflow using waveform, BPM, and playback speed
│   ├── keyboard_bms_downmix.md        # 🎹 Keyboard BMS (4K/5K/7K) → Muse Dash 2-lane import rules & measurements
│   ├── sixtar_gate_startrail.md       # Sixtar Gate: STARTRAIL (Mono) custom chart & keysound injection guide
│   ├── sixtar_gate_stargazer.md       # Sixtar Gate: STARGAZER (Il2Cpp) metadata & chart injection guide
│   ├── muse_dash.md                   # Muse Dash (Il2Cpp) custom chart mapping & permanent preservation guide
│   └── gunvolt_records_cychronicle.md # GUNVOLT RECORDS Cychronicle (Mono) 6-lane chart & flick/fairy guide
├── specifications/                    # Specifications & behavioral standards
│   └── grid_specification.md          # In-measure grid subdivision rules & default behavior specification
├── plans/                             # 🗺️ Pre-implementation plans (separating verified facts from assumptions)
│   ├── muse_dash_specialization.md    # Muse Dash specialization plan — verified pairing rules, phases (P0–P4), risks
│   └── note_circle_icon.md            # Images inside circular notes — feasibility, size (1:1, 64×64), speed tests
└── issues/                            # Quality management and issue tracking
    ├── known_issues.md                # Bug fix logs, open tasks, and real-environment verification checklists
    ├── authoring_time.md              # ⏱️ Chart authoring time warnings · measured logs · improvement candidates
    └── usability_review.md            # 🧭 Real-world usability review — 🛡️ Safety guards (S) · friction points (U-1–U-18)

tools/                                 # (Repository root) Python helper CLI utilities
├── downmix_variety_master.py          # 🎹 Keyboard BMS -> Muse Dash organic downmix CLI (phrases, boss, climax effects)
└── convert_circle_cover.py            # 🖼️ 1:1 circular cover (cover.png) generator for the in-game disc UI
```

---

## 📑 Detailed Document Summaries

### 1. System Architecture & Principles (`architecture/`)
* **[code_explanation.md](architecture/code_explanation.en.md)**: A code reference explaining the responsibilities and architectural data flow of every source file in `Models`, `Services`, `ViewModels`, and `Views/Controls`.
* **[bpm_sync_principles.md](architecture/bpm_sync_principles.en.md)**: Covers how `ChartTimeline` unifies measure-position ↔ absolute-time conversion and the mathematical principles that keep the grid, waveform, and playhead tightly synchronized across time signature changes and variable BPMs.
* **[video_ogg_principles.md](architecture/video_ogg_principles.en.md)**: Explains Win32 `waveOut` low-latency audio streaming, `NVorbis`-based background decoding, energy-rate-based audio onset detection, and the `WebView2` real-time video timeline lock algorithm.

### 2. Workflow & Per-Game Modding Guides (`guides/`)
* **[editor_manual.md](guides/editor_manual.en.md)**: 📖 **User manual.** Brings together screen layout and grid color meanings, ✏️ select/edit modes, all mouse & keyboard controls (including arrow-key movement rules), playback, the four auxiliary windows (🧰 Search · 🎨 Palette · 📊 Statistics · 🎛️ Control Panel), keysound/HEADER/grid settings, undo scope, and open/save behavior. Also documents **cases where keys go to the wrong place** and their workarounds.
* **[troubleshooting.md](guides/troubleshooting.en.md)**: 🧯 **Troubleshooting.** Organizes "Failed to open file (Access denied)", keysounds not audible, `Space` pressing another button, reading hold-checker 🔴 messages, save warnings and `.bak`, and cases that behave differently only in-game in **Symptom → Cause → Action** order. Includes workarounds for editor defects until they are fixed.
* **[release_checklist.md](guides/release_checklist.en.md)**: ✅ **Pre-release checklist.** Summarizes into ten items—zero audio offset · zero hold-pair issues · lanes ignored by the game (`16`, `11`, `12`) · unregistered keysound IDs · ground/air UIDs · `#xxx03` BPM changes · keysound file locations · reopening after save to compare counts—along with **where to look inside the editor**.
* **[keyboard_bms_downmix.md](guides/keyboard_bms_downmix.en.md)**: 🎹 **Usage and rules for importing keyboard BMS (4K/5K/7K) folded into Muse Dash's two lanes (ground `13` · air `14`)**. Covers read channels, reading long notes strictly as start/end notes (via the game profile's keysound values/file names), lane distribution, what is transferred vs. dropped, auto-generated keysound definitions, and measurements across 20 real charts (96.4% survival rate · 0 pair issues). **The output is a rhythm skeleton, not a finished chart.**
* **[beat_sync_workflow.md](guides/beat_sync_workflow.en.md)**: Workflow guide for aligning the grid onto a fixed waveform. Covers **how to lower playback speed (0.1x–1.0x) and verify by ear when the waveform alone cannot reveal misalignment**, as well as distinguishing causes by symptom (audio offset / decimal BPM / BPM changes, time signatures, `#STOP` / onset confidence).
* **[sixtar_gate_startrail.md](guides/sixtar_gate_startrail.en.md)**: Guide for mapping BMS Editer lanes to Solar (4K) / Lunar (5K+Gate) modes and injecting long notes (`02`/`03`) and gate open/close (`04`/`05`) in Unity Mono-based *Sixtar Gate: STARTRAIL* (`sxtg2`).
* **[sixtar_gate_stargazer.md](guides/sixtar_gate_stargazer.en.md)**: Guide for 4-way rotating lanes (`16, 12, 13, 11`), `#WAV` filename-based long-note detection, and fraction-lossless `Area/BeatInfo` injection in Il2Cpp-based *Sixtar Gate: STARGAZER*.
* **[muse_dash.md](guides/muse_dash.en.md)**: Guide for chart mapping (`13, 14, 15, 18`), 6-digit UID object assignment, automatic hold/masher matching, and permanent preservation (Archive) for Il2Cpp-based *Muse Dash*'s 2-lane (ground/air) structure.
* **[gunvolt_records_cychronicle.md](guides/gunvolt_records_cychronicle.en.md)**: Guide for left/right 6-lane mapping (`16, 11, 12` vs `14, 15, 18`), 8-way flicks (`03–0A`), and fairy arcs (`11–18`, `1A/1B`) in Unity Mono-based *GUNVOLT RECORDS Cychronicle* (`GRC2`).

### 3. Specifications & Behavioral Standards (`specifications/`)
* **[grid_specification.md](specifications/grid_specification.en.md)**: Defines the default 16-subdivision-per-measure (16th-note snap) grid rendering rules, zoom scaling, and beat-line classification logic.

### 4. Pre-Implementation Plans (`plans/`)
* **[muse_dash_specialization.md](plans/muse_dash_specialization.en.md)**: 🗺️ Muse Dash specialization plan. Records 12 pairing rules verified from mod sources (F-1–F-12), phased rollout order (P0–P4), risks, **points where this plan could be wrong**, and undecided choices (Q-1–Q-4). **A document that states "what is confirmed and what is still a guess" first.**
* **[note_circle_icon.md](plans/note_circle_icon.en.md)**: 🟢 How to render per-type images inside grid note circles. Verified down to actual pixels via the headless renderer (feasibility · 1:1 64×64 recommended · pre-baking is fastest) and **implemented via UID-based note images (`NoteIcons.cs`, `NoteIconImporter.cs`).**

### 5. Issues & Quality Management (`issues/`)
* **[known_issues.md](issues/known_issues.en.md)**: Comprehensive record of resolved potential issues (conditional block preservation, native keysound mixing, render integrity, 🎛️ Control Panel, Undo · Hold Pair Checker · 🎹 Keyboard BMS Downmix, v0.1.6–v0.2.4 audit & optimization history), remaining open tasks, and real-environment verification logs.
* **[usability_review.md](issues/usability_review.en.md)**: 🧭 **Real-world usability review (started 2026-09-24, reflecting v0.1.5–v0.2.4 completions).** Organizes **🛡️ Safety Guards (S-1–S-8)** and **🧭 Usability (U-1–U-18)** from 🥇 to 🥉, along with implementation status and source locations.
* **[authoring_time.md](issues/authoring_time.en.md)**: ⚠️ **Chart authoring time measurements and improvement log.** Summarizes the first measurement (Muse Dash 340 notes = ~4 hours), the second measurement after adding pair checking, undo, and note images (479 notes = ~2 hours on 2026-10-19), and remaining improvement candidates.

### 6. CLI Helper Utilities (`tools/`)
* **[downmix_variety_master.py](../tools/downmix_variety_master.py)**: Standalone Python CLI that converts keyboard BMS into a Muse Dash chart (`hwa2.bms`) with 2–3-hit phrase clustering, long-span section themes, boss choreography, and climax scene transitions.
* **[convert_circle_cover.py](../tools/convert_circle_cover.py)**: Python CLI that backs up a song folder's `cover.png` to `cover_orig.png` and atomically applies a centered square crop + 4× supersampled anti-aliased circular mask.
