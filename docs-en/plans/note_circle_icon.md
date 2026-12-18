[한국어](../../docs/plans/note_circle_icon.md) · [English](note_circle_icon.md) · [日本語](../../docs-ja/plans/note_circle_icon.md) · [简体中文](../../docs-zh-CN/plans/note_circle_icon.md)

> This is a translation of the Korean document.

# 🟢 Putting Images Inside Circular Notes — Feasibility & Sizing

> [!NOTE]
> * Written: **2026-09-13**
> * Status: **Implemented (started 2026-10-17; expanded to scenes 1–12 & bosses on 2026-10-18).** The creator succeeded in extracting images from the game and loading them into this tool. The remaining issue is **distribution**—see "Distribution" below. §3 below was the proposal; the actual implementation works as follows:
>   * **Matched by UID.** Leading 6 digits of keysound filename (`zzxxyy`) → `note_icons/<UID>.png` beside the exe; otherwise falls back to the old solid circle ([`NoteIcons.cs`](../../muse%20dash%20bms%20editer/Services/NoteIcons.cs)).
>   * **Diameter increased to 30 px** (only the size part of §3-1 Phase 2). Neighbor spacing (§1-2) is not enforced yet—16th-note streams overlap at zoom 4.
>   * **Cleaned on load**: drop-shadow removal · head-only crop for hanging hammers · margin trimming. Raw rendered PNGs can be dropped in directly.
>   * **Per-type scale** lives in a code lookup (`ScaleByKind`). Currently only `0112` (wide horizontally) uses `38/30`.
>   * Images are **not committed to the repository** (`note_icons/` is in `.gitignore`). Placing them in the project folder copies them alongside build output, while `publish` excludes them.
>   * **Top/bottom entry direction** (`yy` `07`, `10`, `13`, `16`) gets a triangle badge; **boss choreography notes** (type `01`) get text on the icon. Boss bodies also get art.
>   * **Hearts, music notes, and scene-transition art added (2026-10-19).** Hearts `000201`·`000204`, music notes `000301`·`000304` (same art for ground/air), scene transitions `000401`–`000410`·`000412` (`scene_N` = scene N; 11 does not exist). Verified in the editor with `hwa2.bms` (not yet in-game). Search order: `%LocalAppData%\muse dash bms editer\note_icons` → `note_icons` next to exe → working/dev folder → embedded resources.
>   * Remaining: `0105` air bar. Holds are intentionally kept without icons.
>   * **Distribution (as of v0.2.3)**: The public repo and **#2 (Release)** exe exclude game art and use an external `note_icons/` folder, while only **#1 (Personal)** single-file exe embeds game art via `EmbedNoteIcons=true` (Git-ignored). Without images, notes show as solid circles.
> * Parent plan: **P2 · Display** of [🗺️ muse_dash_specialization.md](muse_dash_specialization.md)

Muse Dash has many note (monster) types, so we want to place **per-type images inside the circular notes** on the grid.
This document records ① whether the current rendering logic supports it, and ② **what aspect ratio and pixel dimensions** the image files need.

---

## 0. Conclusion

| Question | Answer |
|:---|:---|
| Does it work? | **Yes.** Actually rendered and verified down to pixel values (§4) |
| Crisp and readable? | **Not at 15 px (current)** — looks like a blob of color and dark art disappears against the black grid. **Enlarging bold-outline, bright art to 30 px** makes it recognizable (2026-09-13, visually checked 3 placeholder icons on the grid background) |
| Aspect ratio | **1:1 (square)** |
| Source size | **64×64 px recommended** · 32×32 px minimum |
| Format | **PNG, transparent background** |
| Rendering method | **Pre-bake circular bitmaps once per size—never clip per note** — clipping per note is slow (§4) |
| Click / selection code | **No changes needed.** Independent of image size (§1-3) |

---

## 1. Current Logic (Verified in Code)

### 1-1. Circle Size

[`NoteGridControl.Render`](../../muse%20dash%20bms%20editer/Views/Controls/NoteGridControl.cs) uses the same formula in both vertical and horizontal views:

```csharp
var radius = Math.Min(7.5, (laneThickness - 4) / 2);   // laneThickness = LaneWidth(40) × HorizontalZoom
context.DrawEllipse(noteBrush, NoteOutlinePen, center, radius, radius);   // Outline: 1 px black
```

So **diameter = `min(15, 40 × HorizontalZoom − 4)` px**.

| Horizontal Zoom | Lane Width | Circle Diameter |
|:---:|:---:|:---:|
| 0.25 (min) | 10 px | 6 px |
| 0.40 | 16 px | 12 px |
| **0.475 or higher** | 19 px or higher | **15 px (cap)** |
| 1.50 (default then; current default 2.00) | 60 px | **15 px** |
| 4.00 (max) | 160 px | 15 px |

> **By default, circles are capped at 15 px.** Widening lanes does not enlarge them (`7.5` cap is hardcoded).
> Because the 1 px outline covers the edge, **actual visible image width is ~14 px**.

Circle mode is opt-in via checkbox *"Change squares to circles"* (`IsCircleNoteShape`, off by default).
Square mode defaults to **56×6 px**, leaving no room for an image. **Images are drawn only in circle mode.**

### 1-2. Spacing Between Neighboring Notes on the Same Lane — Circles Overlap if Larger

One grid cell lasts `240 / (BPM × split)` seconds, and screen pixels per second equal
`RowHeight × VerticalZoom × (split / GridMeasure) / 2` ([`TimelineControlBase.GetTimelineHeight`](../../muse%20dash%20bms%20editer/Views/Controls/TimelineControlBase.cs)).
Multiplying them **cancels out `split`**. Substituting defaults (`RowHeight 16`, `GridMeasure 4`):

```
With audio:     Cell spacing (px) = 480 × VerticalZoom / BPM
Without audio:  Cell spacing (px) = 4 × VerticalZoom            (independent of BPM)
```

Table based on the vertical zoom slider range then (**10 – 16**, default **10**; current range is **1 – 32**) with audio loaded (to keep a 1 px gap between circles: **diameter ≤ spacing − 2**):

| BPM | Vertical Zoom 10 (default): spacing → max diameter | Vertical Zoom 16 (max): spacing → max diameter |
|:---:|:---:|:---:|
| 100 | 48.0 → **46** | 76.8 → **75** |
| 120 | 40.0 → **38** | 64.0 → **62** |
| 150 | 32.0 → **30** | 51.2 → **49** |
| 180 | 26.7 → **24** | 42.7 → **40** |
| 200 | 24.0 → **22** | 38.4 → **36** |
| 240 | 20.0 → **18** | 32.0 → **30** |

> [!WARNING]
> **Even the 15 px circle already overlaps in some cases.**
> At vertical zoom 8 above **BPM 226**, or vertical zoom 4 above **BPM 113**, **16th-note streams on the same lane** overlap.
> Solid colors hide it, but **images look smeared together**.
> (Table assumes "grid cells at the current split." Notes placed closer overlap sooner.)

### 1-3. Clicks & Selection Are Independent of Image Size

| Action | What it checks | Affected by image size? |
|:---|:---|:---:|
| Left-click placement | Clicked **grid coordinate** → snapped to measure/position | ❌ No |
| Right-click deletion | Closest note to grid coordinate | ❌ No |
| Drag selection | Whether note **center** lies inside rectangle | ❌ No |
| Selection highlight border | `±7 px` rectangle around note center | ⚠️ **Must grow along with circle size** |

Because the selection highlight rectangle is 14 px tall, even 15 px circles stick out by 0.5 px. When resizing, set it to `diameter + 4`.

---

## 2. 🖼️ Image File Specification — Reference for Asset Creation

| Item | Value | Reason |
|:---|:---|:---|
| **Aspect Ratio** | **1:1** | Circular cells are square |
| **Recommended Size** | **64×64 px** | Covers future max 30 px (§3) × 200% Windows DPI = 60 physical pixels **without upscaling** |
| **Minimum Size** | 32×32 px | Current 15 px × 200% = 30 physical pixels |
| Larger sources | Up to 128×128 is fine | Downscaled to display size on load (§3-2) so memory isn't an issue, though nothing is gained |
| **Format** | **PNG, transparent background** | Outside of circle must stay transparent so grid lines show through |
| **Margins** | Keep key detail inside **center ~85–90% circle** (~56 px circle on 64 px) | Four corners get clipped and the outer 1 px is covered by the black outline |
| Orientation | Same orientation for both vertical & horizontal views (**no rotation**) | Code does not rotate images |

> [!IMPORTANT]
> **Visible size is ~14 px.** Fine detail drawn at 64 px almost completely vanishes.
> Emphasizing **silhouette and primary colors** works far better than facial expressions or small patterns.
> Similar-looking monsters may become **indistinguishable** at 15 px (→ §5 unverified items).

### Why Size Splits Into Logical vs. Physical Pixels

`15 px` in code is **logical pixels**. When Windows display scaling applies, physical pixels scale up accordingly:

| Windows Scale | Physical px for 15 px circle | When enlarged to 30 px |
|:---:|:---:|:---:|
| 100% | 15 | 30 |
| 125% | 19 | 38 |
| 150% | 23 | 45 |
| 200% | 30 | **60** |

The recommended `64×64` covers **the largest value in this table (60)** with zero upscaling.

---

## 3. 🛠️ Implementation Approach (Proposal)

### 3-1. Sizing — Split Into Two Phases

| Phase | Diameter | What changes | Risk |
|:---:|:---|:---|:---:|
| **Phase 1** | **Keep 15 px** | Swap solid fill → image only | Low |
| Phase 2 (optional) | `min(laneWidth − 4, cellSpacing − 2, 30)` | Circle size formula & selection border | Medium |

* Phase 1 changes zero layout or input logic—**lets us test first whether images are readable at 15 px.**
* `cellSpacing` in Phase 2 must use **the chart's highest BPM** so notes don't overlap during speed-ups.
  [`ChartTimeline`](../../muse%20dash%20bms%20editer/Services/ChartTimeline.cs) currently exposes only `BaseBpm` and `HasBpmChanges`, so **a way to query max BPM needs to be added.**
* The cap of 30 comes from default lane width (60 px) and spacing at BPM 120, vertical zoom 8 (32 px); tunable.

### 3-2. Rendering — **Never Clip Per Note**

```
On load:   PNG → Bitmap.DecodeToWidth(displaySize × scale) → bake circular mask once → cache
On render: context.DrawImage(bakedBitmap, noteRect)        → 1 px black outline on top
```

* Cache key is **(image, physical pixel size)**. Re-baked only when zoom or window DPI scale changes size.
* Physical pixel size = `round(diameter × window RenderScaling)`.
* Types without an image **remain solid circles as before**.

Why clipping every note with `PushGeometryClip` is slow is shown in §4's measurements. *(Recorded during design; later commit `b253759` introduced `OverlayLayer` separation and viewport culling so off-screen regions and static backgrounds during playback are skipped.)*

### 3-3. Which Image to Use (Proposal · Unconfirmed)

```
note_icons/<6-digit UID>.png  → use if present
note_icons/<type>.png         → fallback by type (hold · masher · heart · obstacle · ghost · boss …)
(none)                        → solid circle as before
```

* Type detection reuses the P0 UID classifier (**prefix-first**).
* Keep the folder **externally beside the exe**; since assets are extracted from the game, keeping them out of the exe is cleaner.
* Which UID maps to which graphic is now known (§5 U-C). Type fallback images (`note_icons/<type>.png`) were not created; only 6-digit UID images are used.

---

## 4. ✅ Verification Log (2026-09-13)

Verified by **actually rendering and reading pixels** in the test project's headless renderer (Avalonia 12.0.5 + Skia).
The temporary verification tests were removed afterward.

### Does It Work?

| Check | Result (B, G, R, A) | Verdict |
|:---|:---|:---:|
| Clip 64×64 red square into circle — corner (1,1) | (0, 0, 0, **0**) transparent | ✅ |
| Same image — center (32,32) | (0, 0, 255, **255**) red | ✅ |
| Scaled down to 15 px diameter — corner / center | transparent / red | ✅ |
| Save as PNG and reload | Still 64×64 | ✅ |
| Scale to 30 px via `CreateScaledBitmap` · `DecodeToWidth` | Both 30×30 | ✅ |
| Pre-bake circular 30 px — corner / center | transparent / red | ✅ |

> Hit one failure along the way — passing a **rendered target bitmap** into `CreateScaledBitmap` throws `Invalid source bitmap type`.
> **Bitmaps loaded from PNG** work fine. Since real icons load from PNG this isn't an issue, just follow that order when baking.

### Speed — Drawing 5,000 Notes in One Frame

| Method | Per frame | vs. 33 ms playback timer |
|:---|:---:|:---|
| Clip 64 px source into a circle per note | **66.9 ms** | ❌ Over 2× budget |
| **Draw pre-baked 30 px bitmap without clipping** | **20.9 ms** | ✅ |
| (Reference) Current solid `DrawEllipse` | 34.9 ms | — |

> [!NOTE]
> **Absolute numbers are indicative only.** Headless CPU rendering differs from a real GPU window. What matters is **ordering** —
> per-note clipping is slowest, while pre-baked images are even faster than the current vector shapes.
> Scaled down to a real chart (340 notes), that's roughly 4.5 ms / 1.4 ms / 2.4 ms, indistinguishable in practice;
> **the difference shows up on songs with thousands of notes.**

---

## 5. ⬜ Unverified Items

| # | Unknown | How to verify |
|:---:|:---|:---|
| U-A | **Can monster art be recognized at 15 px?** | Implement Phase 1, capture screenshots with a few real icons; move to Phase 2 if unreadable |
| U-B | BPM range & minimum same-lane spacing in real charts | Not checked yet — Muse Dash was installed in neither Steam library (`C:\Program Files (x86)\Steam`, `H:\SteamLibrary`), so `hwa` folder charts couldn't be read; the table above substitutes BPM ranges |
| U-C | ~~Which UID corresponds to which monster graphic in-game~~ | ✅ **Resolved (2026-10-18).** Extracted art from the game and added scenes 1–12 plus bosses named by UID |
| U-D | Speed in a real GPU window | Open and play a multi-thousand-note song |

---

Related documents: [🗺️ muse_dash_specialization.md](muse_dash_specialization.md) (parent plan) · [grid_specification.md](../specifications/grid_specification.md) (grid split rules) · [known_issues.md](../issues/known_issues.md) (rendering history)
