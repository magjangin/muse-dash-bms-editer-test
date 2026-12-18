[한국어](../../docs/plans/muse_dash_specialization.md) · [English](muse_dash_specialization.md) · [日本語](../../docs-ja/plans/muse_dash_specialization.md) · [简体中文](../../docs-zh-CN/plans/muse_dash_specialization.md)

> This is a translation of the Korean document.

# 🗺️ Muse Dash Specialization Plan

> [!NOTE]
> * Created: **2026-09-12**
> * Target repository: `H:\source\repos\muse dash bms editer` (hereafter **this repo**)
> * Status: **Started (2026-09-20).** P1, P3, and half of P2 went in, plus an **unplanned downmixer**.
>   Check the [§4 Progress](#progress-2026-09-21) table first to see what actually landed. The body below is **kept as written before starting.**
> * This plan covers **only Muse Dash**. The other 4 games are out of scope (→ [§3](#3--what-we-are-not-doing)).

This document writes down **"what is confirmed and what is still a guess"** before **"what we will build."**
If [⏱️ authoring_time.en.md](../issues/authoring_time.md) recorded what we learned only after spending 4 hours,
this document records **what to do next before starting**. We revise it whenever something turns out wrong.

---

## 0. One-Line Summary

Fix the fact that **every note looks like the exact same dot on screen**.
Compute pairs (hold, sandbag, boss in/out) using the **exact same rules as the game**, draw them on the grid, and point out mismatches.
Do not modify chart files.

---

## 1. Current State (Measured)

| Item | Value | How Verified |
|:---|:---|:---|
| Code | **Byte-identical across every `.cs`/`.axaml` file** to `H:\source\repos\bms editer` | Per-file MD5 comparison, 0 diffs |
| Differences | Only **2 lines** in `.csproj` (`<Product>`, `<Description>`) | `diff` |
| Namespaces | All `bms_editer.*` (unchanged) | `grep "^namespace"` |
| git | **Not a git repo** (has `.gitignore` only, no `.git`) | `ls -a` |
| Build | 0 errors · 2 warnings (`MSB3277`, pre-existing benign) | `dotnet build` |
| Tests | **All 154 passing** | `dotnet test` |
| Muse Dash-specific code | **0 lines** | — |

> [!IMPORTANT]
> **This repo is a copy, not a fork.** Because there is no git, fixes from upstream don't flow in,
> and fixes made here don't flow back. Before starting, we need to decide the first item in [§7](#7--still-undecided).

---

## 2. Confirmed Facts and Unconfirmed Questions

### 2-1. ✅ Confirmed from Source

All verified by reading `muse dash test/Bms/` inside mod repo `H:\source\repos\muse dash test`.
**(Different repo, so paths are written without links.)**

| # | Fact | Evidence |
|:--:|:---|:---|
| F-1 | The game reads **only 4 channels: `13`, `14`, `15`, `18`** | `ChannelToLaneMap` in `BmsParser.cs` |
| F-2 | There are **exactly 2 pairing machines** | `BmsNoteMatcher` (hold/sandbag) · `BmsBossSwapPlanner` (in/out) |
| F-3 | Holds & sandbags are **independent per channel**, **odd = start / even = end** | `BmsNoteMatcher.MatchSpecialNotes` |
| F-4 | Holds and sandbags **count separate sequences** (2 pending slots) | `activeHoldStart` · `activeSandbagStart` |
| F-5 | Type digits are **0-based `offset 2, length 2`** (3rd–4th chars) | `Uid.Substring(2, 2)` in `BmsWavParser` |
| F-6 | Prefix is **`offset 0, length 4`** and **takes priority over type digits** | `UidPrefixNoteType` lookup before `XxNoteType` |
| F-7 | in/out has **no channel filter** — merged across all channels | `foreach (var note in chart.Notes)` in `BuildSwapEvents` |
| F-8 | in/out order is **out → in** (opposite of holds) | `pendingOutNote` populated on `out` |
| F-9 | The in/out pending slot **overwrites** — consecutive `out`s drop the earlier one | `pendingOutNote = note` (not a list) |
| F-10 | in/out has two identifiers: **UID `0101`/`0102`** and **filename `boss_in`/`boss_out`**; both are valid | `XxyyTransitionMap` · `ApplyFallbackNoteType` |
| F-11 | Even if paired, **no event is created and pending is simply cleared** if `BossName`/`BossScene` is unresolved | `BuildSwapAction` returns empty string |
| F-12 | `boss_swap` is **single-shot**, not paired | `NoteType = 0`, hardcoded `swap:0401_boss:4` |

#### F-6 is the single most important line in this plan

| Example UID | prefix4 | xx | Actual |
|:---|:---:|:---:|:---|
| `000201_hp_heart` | `0002` | `02` | **Heart.** Not a hold |
| `000401_scene` | `0004` | `04` | **Scene switch.** Not a sandbag |
| `010201_hold` | `0102` | `02` | Hold ✅ |

> [!CAUTION]
> **Checking `xx` first drops hearts into the hold sequence, flipping every hold after it.**
> The classifier MUST check **prefix first**. That single order decides the entire output.

### 2-2. 🔴 Bug discovered while drafting this plan (unrelated to holds)

**Saving a chart that has two overlapping lines in the same measure and channel loses notes.**

Reproduced directly with a temporary test (deleted after checking; existing 154 tests still pass).

```
Input:  #00113:01000000
        #00113:02000000

Parser → 2 notes (m=1 lane=13 pos=0, wav=01 / wav=02)
Writer → #00113:02          ← note 01 silently vanishes
```

The cause is that [`BmsWriter`](../../muse%20dash%20bms%20editer/Services/BmsWriter.cs)
groups by `GroupBy((Measure, BranchId, LaneId))` to emit one line per measure and overwrites `slots[index] = code`.
**None of the existing 154 tests cover this case.**

For pairing, the implication is singular: when two notes sit at the exact same spot, **pair order is undefined,
so don't try to guess a pair — flag it 🔴 and step back** (→ [§4 P3](#p3--checker)).

### 2-3. ⬜ Unconfirmed

| # | Unknown | Impact on Plan |
|:--:|:---|:---|
| U-1 | How much authoring time drawing bodies **actually** saves | Premise of this entire plan. **Still a hypothesis until measured** |
| U-2 | How the game handles a zero-length hold | Needed to decide 🟡 diagnostic severity |
| U-3 | When out and in land on the same tick and channel | The mod's `List.Sort` is unstable, so **order is undefined**. Flagged 🟡 only |
| U-4 | Putting hold-type keysounds on channel `15` | `BmsNoteMatcher` ignores channel, so it likely pairs, **but unclear whether it has any game effect** |

> [!WARNING]
> **If U-1 isn't closed, this plan ends with "feels nicer."**
> Right after finishing P2, create another chart of the same scale (300–350 notes), time it,
> and add the **second row** to the [authoring_time.en.md measured table](../issues/authoring_time.md). This is not optional.

---

## 3. 🚫 What We Are Not Doing

| Not Doing | Why |
|:---|:---|
| Profiles for the other 4 games | All are unverified (⬜). Finish one properly first, generalize later |
| Implementing Strategy ①·② | Muse Dash doesn't use them. Don't carry bugs for dead code |
| `nestingPolicy` (Fifo/Lifo/Reject) | Muse Dash holds are pure toggles; **there is nowhere for a nesting policy to apply** |
| Mutating notes to construct holds | Leave `Chart.Notes` untouched. Only layer a derived table on top |
| Drag / 2-click hold placement | **Undo comes first.** Any feature that mutates files waits until after Undo |
| Onset auto-placement | Onsets can't detect holds. It misses the core bottleneck |
| Pairs inside conditional blocks | Saving is already blocked. Only separate by `BranchId` |
| Standard LN (`51~59`) · `#LNOBJ` | Muse Dash doesn't use them. Pass through verbatim |

> [!NOTE]
> **On 2026-09-20, the first and last rows of the table above were partially broken** by 🎹 [Keyboard BMS Downmix](../guides/keyboard_bms_downmix.md).
>
> * **Other game profiles** — The downmixer uses the 5 games (STARTRAIL, Gunvolt, STARGAZER, Deplight, UNBEATABLE) **only when reading source charts**.
>   **Outputting to Muse Dash still uses only Muse Dash rules**, and the converted result is fed to the pair checker to confirm 0 issues.
>   The hazard was "judging a Muse Dash chart by unverified game rules," not **reading someone else's chart.**
>   On 2026-09-21, it reads not just long-note rules but also **each game's lane layout** (Gunvolt left/right, STARTRAIL lane order, STARGAZER 4 directions)
>   from the profiles. Values came from `GameOracles.cs` (ported game parsers) in the original repo; **no field was guessed.**
> * **Standard LN · `#LNOBJ`** — Still passed through verbatim for Muse Dash charts.
>   Only **when importing keyboard BMS** are they read, since there they are the actual long notes.
> * **Conditional blocks** — The table above says *"saving is already blocked,"* **but that guard is now gone.**
>   Branches are now written out separately (→ [known_issues.en.md A](../issues/known_issues.md#-a-handling-conditional-blocks-properly)).
>   The limitation that there is no UI to **selectively view** a branch remains.

---

## 4. Phases

Each phase must be **useful on its own**, sliced so stopping midway causes zero harm.
P0–P3 are **read-and-display only**, making them safe even without Undo.

### Progress (2026-09-21)

The P0–P4 prose below is **kept verbatim from before starting.** What actually shipped is this table:

| Phase | Status | What Shipped / What Didn't |
|:---|:---:|:---|
| **P0** Narrow lanes + classifier | 🔶 Half | Classifier ✅ (`HoldRoleClassifier` · [`Profiles/muse_dash.json`](../../muse%20dash%20bms%20editer/Profiles/muse_dash.json), prefix-first). **Editable lanes are still 7** (`16,11,12,13,14,15,18`) and **no palette type badges yet** |
| **P1** Pairing engine | 🔶 Half | Holds & sandbags ✅ (`HoldPairingEngine`, built with a chart-level interface). **No boss in/out machine yet** |
| **P2** Visualization | 🔶 Half | Hold & sandbag **bodies** ✅ (hold yellow · sandbag pink · mismatched orange dashed). **in/out connector lines ❌.** Per-type icons shipped using UID images (Scenes 1–12 · Boss · Heart · Music Note · Scene Switch; image files live outside repo) (→ [note_circle_icon.en.md](note_circle_icon.md)) |
| **P3** Checker | 🔶 Half | Broken measure list ✅ · clicking a row jumps grid there ✅ · 0 issues across 4 real charts. **in/out diagnostics ❌** (because P1 lacks that machine) |
| **P4-1** Undo / Redo | ✅ Done | `Ctrl+Z` · `Ctrl+Y`. Snapshot-based — no edit path can be missed |
| **(Unplanned)** 🎹 Keyboard BMS Downmix | ✅ Done | Not in the original plan. Touches row 1 of §3 "Not Doing," so it's noted there. Added **per-game lane layouts** (profiles) and **bias balancing** (`LanePlanner`) on 2026-09-21, bringing ground bias from 76.9% → **50.7%** → [keyboard_bms_downmix.en.md](../guides/keyboard_bms_downmix.md) |

> [!NOTE]
> **Follow-up note (v0.2.3 check)**: The 2026-10-19 second authoring-time measurement and v0.1.3/v0.2.x follow-up changes were added to [authoring_time.en.md](../issues/authoring_time.md).
> However, follow-up verification tasks remain for the downmixer/hold pairing (P0/P1) and live editing/presentation (P3), so overall completion remains open.

### P0 · Narrow Lanes + Classifier

| | |
|:---|:---|
| Size | **Small** |
| Changes | `LaneDefinition` · 1 new classifier file · Palette display |
| File edits | ❌ None |

* Narrow editable lanes to **`13`, `14`, `15`, `18`** (F-1).
  Currently `16`, `11`, and `12` are also shown, **and notes placed there vanish silently in-game.**
  Because [`Chart.Lanes`](../../muse%20dash%20bms%20editer/Models/LaneDefinition.cs) is data-driven, grid, Search, and Stats follow automatically.
* Build the UID classifier: **prefix4 → xx → Normal order** (F-6).
* Add **type badges** to [`BmsWavItem.DisplayText`](../../muse%20dash%20bms%20editer/Models/BmsWavItem.cs).

> [!NOTE]
> **Badges are NOT `▶Start`/`■End`.**
> In Muse Dash, a single keysound is neither start nor end — just **"hold-type"**. Start/end comes from sequence position,
> so it cannot be written on the palette. Badges are `Hold` · `Sandbag` · `Heart` · `Obstacle` · `Ghost` · `Boss In` · `Boss Out`.
> (Where `hold_pairing_spec.md` §8 in the original repo wrote `▶Start`/`■End`, that was for Strategy ①②.)

**Done criteria**: Only 4 lanes appear · `010201_hold.wav` displays as `Hold` in the palette · `000201_hp_heart.wav` displays as `Heart` (**not `Hold`**).

---

### P1 · Pairing Engine

| | |
|:---|:---|
| Size | **Medium** |
| Changes | New engine file · 1 call inside `NotifyNotesChanged()` |
| File edits | ❌ None |

```csharp
// Only "points to" two notes. Chart.Notes stays untouched.
public readonly record struct PairLink(BmsNote Head, BmsNote Tail, PairKind Kind);
public enum PairKind { Hold, Sandbag, BossInOut }

// Chart-level, not lane-level. See warning below.
PairingResult PairChart(BmsChart chart, PairingContext context);
```

> [!IMPORTANT]
> **The interface must be chart-level, not lane-level.**
> `hold_pairing_spec.md` §4 in the original repo pinned it to `PairLane(laneNotes, ...)`,
> **which cannot represent in/out because in/out crosses channels** (F-7).
> Grouping by lane is an implementation **detail** of holds, not the interface. Getting this right now avoids
> rewriting the engine twice later.

Implement two separate state machines:

| | Hold / Sandbag | in/out |
|:---|:---|:---|
| Grouping scope | Per channel | **Whole chart** |
| Order | Start → End | **out → in** |
| Pending state | Toggle (never exceeds 1) | **Overwrite** — record evicted `out` for diagnostics |
| Type split | Hold / Sandbag separate | Single machine |

Recompute in **one place only**: [`NotifyNotesChanged()`](../../muse%20dash%20bms%20editer/ViewModels/MainWindowViewModel.Editing.cs).
Confirmed all 9 edit paths flow through it. Reuse `GetSortedNotes()` right next to it for sorting.

**Done criteria**: Opening the measured chart (340 notes) outputs hold, sandbag, and in/out pair counts · **Opening and immediately saving yields identical bytes**.

---

### P2 · Visualization ← **Heart of This Plan**

| | |
|:---|:---|
| Size | **Medium** |
| Changes | [`NoteGridControl.Render`](../../muse%20dash%20bms%20editer/Views/Controls/NoteGridControl.cs) |
| File edits | ❌ None |

* **Hold & Sandbag**: Connect start to end inside the lane with a **body bar**.
* **in/out**: Draw **connector lines across lanes**. Cannot reuse the body drawing code (F-7).
* Distinct shapes/colors by note type (Obstacle, Ghost, Heart).
  How to render **per-type icons** inside circle notes and recommended image dimensions (1:1, 64×64) are
  documented separately in [🟢 note_circle_icon.en.md](note_circle_icon.md).
* Orphans show **dashed cap + warning color** with no body.
* Compute start and end coordinates **independently** via `ChartTimeline.SecondsAt()`.
  Using per-measure linear interpolation misaligns body ends across BPM or meter changes.
* Remember the grid has **both vertical and horizontal views**; draw in both.

> [!NOTE]
> **Why visualization comes before the checker (P3).**
> In occurrence-order pairing, *"the first broken spot"* **cannot be determined from the file alone.** If there is an even number of holds,
> `(1,2)(3,4)(5,6)…` is structurally valid everywhere, and the file carries no record of which pairing the author intended.
> You can't point at "the broken spot" when nothing is structurally broken.
>
> Instead, **drawing the bodies makes it instantly obvious to the eye that measures 47–49 are the hold and 50–52 are empty.**
> Four hours were wasted not because the error was undetectable, **but because nothing was visible on screen.**

**Done criteria**: Holds render as bars in the 340-note chart · Body ends across BPM changes meet the end note · **Build another chart of the same scale, time it, and add the second row to [authoring_time.en.md](../issues/authoring_time.md)** (U-1).

---

### P3 · Checker

| | |
|:---|:---|
| Size | **Medium** |
| Changes | Diagnostics list panel · status display |
| File edits | ❌ None |

| Diagnostic | What happens in-game | Severity |
|:---|:---|:---:|
| `OrphanHead` | Unpaired hold/sandbag start → **demoted to tap note** | 🔴 |
| `OverwrittenOut` | Another `out` while `out` pending → **earlier `out` silently disappears** | 🔴 |
| `UnresolvedBossTarget` | Paired, yet **no event spawns** (F-11) | 🔴 |
| `OrphanOut` / `OrphanIn` | Unpaired boss transition → nothing happens | 🔴 |
| `ReversedInOut` | `in` placed before `out` → **entirely invalid** | 🔴 |
| `DuplicateAtSamePosition` | Pair order undefined + **one note disappears on save** (2-2) | 🔴 |
| Implausible body length | **Visual symptom** of shifted sequence | 🟡 |
| Zero-length hold | U-2 unconfirmed | 🟡 |

> [!IMPORTANT]
> **in/out diagnostics are more valuable than hold diagnostics.**
> When holds fail, the game logs `[BmsMatcher.Bug]`. **in/out prints zero log lines.**
> `UnresolvedBossTarget` in particular simply causes the `Boss Swap Candidate` log line **not to appear at all**,
> so you spend ages figuring out what's missing.

Phrase diagnostic messages as **"what happens in-game," not "what the editor couldn't do"** — the middle column above is the exact phrasing.
Clicking an entry scrolls the grid there — `SetNoteSelection(..., NoteSelectionSource.Search)` already exists.
Never **block saving** even when 🔴 errors exist; pairs are naturally incomplete mid-charting.

**Done criteria**: 0 🔴 diagnostics on the 340-note chart, and 0 pairing warnings in the game log (1 game run).

---

### P4 · Later (Out of Scope, Order Only)

1. ~~**Undo / Redo**~~ — ✅ **Completed 2026-09-20.** Prerequisite for every feature that edits files, and immediately afterward Downmix (a whole-document overhaul) landed on top of it
2. 2-click hold placement — so pairs can't break structurally
3. ~~Writer duplicate-note bug (2-2)~~ — ✅ **Completed in 0.1.4.** Multiple `#MMMCC:` lines are written when ≥2 notes share a measure/channel/slot
4. Generalizing other game profiles — **after** Muse Dash closes with real measurements

---

## 5. Risks

| Risk | Level | Mitigation |
|:---|:---:|:---|
| **Inverting classifier order** (prefix vs `xx`) | 🔴 High | Pin Heart & Scene-Switch UIDs **in unit tests from day 1** |
| Bodies becoming "confidently wrong visualization" | 🔴 High | Muse Dash is the only game verified in real runs. **Reason we exclude other games** |
| Implementing in/out with hold intuition | 🟠 Medium | Pin cross-channel, reversed order, and overwrite **in the spec table** (§4 P1) |
| Fear of experimenting without Undo | 🟠 Medium | P0–P3 **do not modify files**. Turn them off if wrong |
| Leaving U-1 open and never knowing actual speedup | 🟠 Medium | Put **timing measurement into P2 Done criteria**. Not done until timed |
| Copy and original drifting further apart | 🟡 Low | Decide §7 item #1 **before** starting |

### Where This Plan Could Be Wrong

* **U-1 is an assumption.** That drawing bodies speeds up charting is a **hypothesis**,
  estimated from the note that half of 4 hours went to verification round-trips, not a measured delta. If timing doesn't drop after P2, re-plan P3 onward.
* **One 340-note chart is all our measurement.** Time breakdown isn't guaranteed to generalize across other songs/difficulties.
* **in/out occurs rarely**, so felt impact may be modest. Its high value comes from **silent failures**, not frequency; re-prioritizing by frequency would drop it lower.

---

## 6. Documentation Cleanup (Separate Track)

Independent of code, so it can be done **anytime, in any order.**

| # | Issue | Size |
|:--:|:---|:---:|
| ~~D-1~~ | ✅ **Completed 2026-09-13.** Fixed 41 broken links (`code_explanation.md` 34 · `grid_specification.md` 3 · `authoring_time.md` 2 · `known_issues.md` 2) to relative paths inside this repo's `muse dash bms editer/`. Confirmed all 58 relative links in `docs/` open cleanly | — |
| ~~D-2~~ | ✅ Completed alongside D-1. Removed absolute `file:///h:/source/repos/...` paths. The 3 in `grid_specification.md` are inside **code block comments**, so kept as plain-text paths (`// muse dash bms editer/...`) rather than clickable links | — |
| ~~D-3~~ | ✅ **Completed 2026-09-21.** Verified §A, §B, and §D against code and updated them — §A changed *"refuses save"* → **now writes per-branch** (noting remaining limitation of no branch selector UI); §B changed `PlaySound` → **polyphonic `waveOut` mixer** (`PlaySound` only fallback on decode failure); §D split the 4 sub-items into ✅/❌ (label caching and array copy fixed; `PlaceNote` linear search & per-edit re-aggregation remain) | Medium |
| ~~D-4~~ | ✅ **Completed 2026-09-21.** Added the actual count (**224 passing**, verified 2026-09-21) to the top of `known_issues.md`. Kept older numbers (107→114→125) as history | Small |
| D-5 | 3 documents present in upstream are **missing** — `hold_pairing_spec.md` · `game_profiles.md` · `guides/deflate.md` | Small |
| D-6 | **in/out pairing rules are documented nowhere.** [`guides/muse_dash.en.md`](../guides/muse_dash.md) describes channel 15 in one line as *"Boss entry & exit events,"* **omitting reverse order, cross-channel scope, `boss_in`/`boss_out` keywords, and UID `0101`/`0102`** | Medium |
| ~~D-7~~ | ✅ **Completed 2026-09-21.** Added the two `plans/` docs to the folder tree and summary in `docs/README.md` | Small |
| D-8 | **Docs lag behind features.** The 3 items shipped on 2026-09-20 (Undo, Pair Checker, Downmixer) reached `docs/` only the next day, while only root `README.md` was updated the same day | Small |

> **D-6 wasn't stale — it was missing from the very beginning.** Unlike D-1–D-5.

---

## 7. 🚧 Still Undecided

In the order answers are needed before starting:

| # | Decision | Why First |
|:--:|:---|:---|
| **Q-1** | **Which repository to work in** — this copy / original `bms editer` / both | All code and docs depend on it. Also determines where §2-3 U-1 timing results get recorded |
| **Q-2** | Whether to make this copy an **independent fork** (`git init` · rename namespaces) | Follows immediately if Q-1 is "this copy" |
| **Q-3** | Whether to also push **spec updates to upstream** | `PairChart` interface changes and the in/out section are **game-agnostic specs**, so updating only here causes divergence again |
| **Q-4** | **When** to fix the writer duplicate-note bug (2-2) | Independent of holds, so anytime works. Pairs with P3's `DuplicateAtSamePosition` diagnostic |

> [!NOTE]
> **Better not to start P0 until Q-1 is settled.**
> Working in the copy and porting to upstream later has to be done by hand, and since this repo lacks git,
> **there would be no way to track what changed.**

---

Related docs: [⏱️ authoring_time.en.md](../issues/authoring_time.md) (timings & candidates) · [🎮 muse_dash.en.md](../guides/muse_dash.md) (channel & UID rules) · [known_issues.en.md](../issues/known_issues.md) (remaining work) · [bpm_sync_principles.en.md](../architecture/bpm_sync_principles.md) (time conversion rules)
