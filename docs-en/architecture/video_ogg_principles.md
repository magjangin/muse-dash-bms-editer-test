[한국어](../../docs/architecture/video_ogg_principles.md) · [English](video_ogg_principles.md) · [日本語](../../docs-ja/architecture/video_ogg_principles.md) · [简体中文](../../docs-zh-CN/architecture/video_ogg_principles.md)

> This is a translation of the Korean document.

# BMS Editor - Video & OGG Audio Processing Principles

This document explains the core technical principles behind rendering background video (BGA) previews and playing/visualizing OGG audio at low latency in the BMS Editor.

---

## 🎥 1. Video Preview (BGA Sync) Principles

To achieve high-performance video playback inside the cross-platform Avalonia UI framework, the video preview leverages **Microsoft WebView2 (Chromium-based WebView)**.

### ① Native Window Handle Binding & Bounds Synchronization
- `VideoPreviewControl` acquires the TopLevel window's platform handle (Win32 Window Handle) via **lazy initialization** only when a video is actually set (`LoadVideo` or reattaching while a video is active). For charts without video, no WebView2 process is spawned.
- It creates a `CoreWebView2Controller` through `CoreWebView2Environment` and attaches it as a child of that window handle.
- Whenever layout updates (`OnLayoutUpdated`, `EffectiveViewportChanged`), it converts the control's editor coordinates to absolute coordinates relative to the window handle, clips to the intersection with the parent scroll viewport, and applies **Display DPI Scale** to synchronize `Bounds` and `IsVisible`.

### ② Bypassing CORS & Local File Security Policies (Virtual Host Mapping)
- To load large local video files quickly while bypassing web standard security restrictions such as CORS, it uses WebView2's **virtual host folder mapping**.
- The local directory containing the video file is mapped to a virtual origin `bms-video-preview.local`, and internally requested as `https://bms-video-preview.local/video_name.mp4` so the HTML5 video player can load it safely.

### ③ JavaScript Interaction & Frame Synchronization
- Whenever the playback timestamp updates from the ViewModel, C# sends an asynchronous script command (`ExecuteScriptAsync`) to the WebView2 engine.
- It compares the HTML5 `<video>` element's `currentTime` in the browser against the editor's internal playback timer in real time.
- Only when the difference exceeds a **time tolerance** does it immediately correct `currentTime`, while aligning `play()` and `pause()` states for tight frame synchronization.

---

## 🎵 2. OGG Audio Playback & Analysis Principles

Background audio (OGG) combines a **Vorbis decoder library** with **Windows low-level audio API P/Invoke** to minimize audio latency and maximize chart placement sync.

### ① Vorbis Decoding (PCM Conversion)
- Since OGG is a compressed format, `VorbisReader` from the **NVorbis** library reads the compressed stream.
- A decoding loop decompresses the entire audio sample stream in memory directly into a **16-bit linear PCM (Pulse Code Modulation) byte array**.

### ② Direct Windows `waveOut` API Control (Ultra-Low-Latency Playback)
- To talk directly to the audio device, native functions in Windows multimedia API `winmm.dll` (`waveOut*`) are bound via the C# source generator (`[LibraryImport]`).
- **Memory Pinning**: `GCHandle.Alloc(..., GCHandleType.Pinned)` pins the decoded PCM byte buffer in memory so the garbage collector (GC) cannot move its address.
- **Partial Buffer Playback (Scrubbing Support)**: Any arbitrary start time (in seconds) requested by the user is converted into a byte offset aligned to the audio `BlockAlign`. Passing that memory address in a `WaveHeader` struct to `waveOutPrepareHeader` and `waveOutWrite` pushes it straight into the sound driver's playback queue with minimal latency.

### ③ Downsampled Waveform & Onset Detection
- **Waveform Amplitude Extraction**: `OggPeakLoader` computes the analysis bucket density based on song duration (default: 80 buckets/sec). Within each time block, it calculates RMS (Root Mean Square) energy and peak maximum and blends them with a weighted average to produce normalized `0.0–1.0` waveform data for rendering.
- **Onset Analysis**: To catch transients such as drum hits or synth attacks where volume jumps suddenly, an onset algorithm compares instantaneous energy rise against a local moving-average weight. These detected onsets are used **solely** as input for **⚡ Auto-fit Offset** (`TryDetectAudioOffsetMs`).
  - ❌ Previously, onsets were drawn as vertical lines over the waveform (removed in `6c1276f`). On songs where the audio fits the grid yet the lines looked off (e.g., *With* at 164 BPM), they actually clouded judgment. **Do not draw them again.** Instead, the grid-fit advisor in ④ below simply tells you whether you can align by waveform or should listen by ear.

### ④ Auto BPM & Grid-Fit Advice (`IbmscBpmDetector` · `PreciseBpmDetector` · `GridFitAdvisor`)
When loading audio, these run together in the background via `Parallel.Invoke` on the single decoded sample buffer (`LoadOggAsync`). Results are display-only and are never written to `#BPM`.
- **iBMSC Method**: Ported identically to iBMSC MD's auto-BPM detector (left channel, 50 ms bins, cosine-only score), differing only in range (`60–199.99`) and step (`0.01`). Because it only uses cosine, if beats don't start near `0s` it can output an off value and its decimals cannot be trusted.
- **Precise**: Sums 5 ms log-energy increases across five frequency bands (`<150 · 150–600 · 600–2.5k · 2.5k–8k · >8kHz`) into an attack curve, takes the complex exponential (`cos + sin`) inner-product magnitude, and adds `2×` and `4×` beat multiples with `½` and `¼` weights. It scans at `0.05` steps and refines `±0.06` around the peak at `0.002` steps.
- **Grid-Fit Advice**: Extracts strong peaks from the same attack curve, and whenever BPM, offset, or timeline changes, checks per 8-measure segment whether attacks cluster toward one side of the 16th-note grid (circular mean). If **3 or more consecutive segments** have concentration `R ≥ 0.5` and bias `≥ 25 ms` to the same side, it advises "Listen by ear".
  - ❌ An earlier rule ("fraction of attacks within ±15 ms of grid lines") falsely flagged rubato, swing, and triplet songs as "listen by ear". The rule checks for "sustained directional drift", not "scatter".
