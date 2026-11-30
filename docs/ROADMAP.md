# Train Idle – Development Roadmap

**Platform:** paid premium game on Steam (PC / Windows), played as a bottom-of-screen desktop widget. No ads, no in-app purchases.

The roadmap is built around one rule: **prove the core loop is fun before building the breadth** (regions, wagon types, inventory depth). Phases 0–3 are complete. A playtest on 2026-11-05 found that the P2 and P3 exit criteria were not met yet, so **Phase 3.5 (Playtest Fix-Up)** comes before any new feature work.

```mermaid
flowchart LR
  P0["P0 Foundations ✅"] --> P1["P1 Core Loop ✅"]
  P1 --> P2["P2 Economy ✅"]
  P2 --> P3["P3 Resources ✅"]
  P3 --> P35["P3.5 Playtest Fix-Up"]
  P35 --> P4["P4 Welfare & Rail Gating"]
  P4 --> P5["P5 Locomotive Progression"]
  P5 --> P6["P6 Multi-Train & Manager"]
  P6 --> P7["P7 Wagon Variety"]
  P7 --> P8["P8 UI, Audio & Polish"]
  P8 --> P9["P9 Balance, Content, Launch"]
  S["Steam & Widget track (parallel)"] -.-> P8
  S -.-> P9
```

---

## Progression Pacing Targets
These targets drive every balance decision. Check them with the Economy & Curve Simulator and the automated pacing test (see P3.5).

| Stage | Target time (active play) | Notes |
|---|---|---|
| Tier 0 (tutorial set) | A couple of minutes | Maxed inside the tutorial; teaches the upgrade wall |
| Tier 1 | Easy (exception) | Short, still welcoming |
| Tier 2 | At least 45 min | |
| Tier 3 | ~1–2 h | |
| Tier 4 | ~3–4 h | |
| Later tiers | grows to a max of ~6–8 h per tier | |

- The curve is slightly exponential, offset by the player running more train lines over time.
- Idle/offline play always makes progress; active play is faster but never required.

**Trip length targets** (at base speed; faster trains shorten them)

| Leg | Target |
|---|---|
| Station to station | 5–10 min |
| Long track | up to ~20 min |
| 5-station ping-pong line, one way | ~1 h |

Today a trip takes ~10 s, so track lengths, speeds and income per trip need rescaling (P3.5).

---

## Phase 0 – Foundations ✅ Completed
Platform decided (PC/Steam desktop widget), project structure, assembly definitions, ScriptableObject data, tick/event bus/save/offline systems, BigNumber.

## Phase 1 – Core Loop Vertical Slice ✅ Completed
One train, routes (ping-pong and loop), movement with acceleration/braking, docking, income, buy-wagon, desktop widget window, placeholder map.

## Phase 2 – Economy & Upgrades ✅ Completed (exit criterion moved to P3.5)
Income formulas, town development, upgrade levels and set cap, buy/sell wagons, wear and maintenance, balance simulator.

## Phase 3 – Resources, Cargo & Inventory ✅ Completed (exit criterion moved to P3.5)
Shared cargo weight, auto-restock, +10% overload and jettison, trackside pickups, travel events, Universal Storage, list-based inventory UI, contracts.

---

## Phase 3.5 – Playtest Fix-Up (1–2 wks) ✅ Completed (2026-11-06)
*Result: legs take ~6 min, an active player reaches the Tier 0 wall in ~24 min, an idle player checking in every 30 min in ~90 min, and a hands-off train never stops (it settles at its Condition Floor). Checked by `PacingRegressionTests`. Follow-up: repair costs are only ~0.3% of income, so repairing is not yet a real decision (tune in P5 with Tier 1 prices).*

Findings from the 2026-11-05 playtest: an active player maxed the Tier 1 set in **2 minutes** with nothing left to spend on; a hands-off train **stopped for good after 4.4 minutes**; materials piled up (~840) with no use.

**Maintenance rework (no more breakdowns)**
- Remove the breakdown halt. Trains never stop because of wear.
- Speed penalty: **0.5% slower per 1% condition lost** (60% condition → 20% slower).
- New locomotive stat **Condition Floor** (30–60%): condition can't drop below it. Set per locomotive/role (sturdy = high floor, fast/fragile = low floor).
- Show it in the UI: current slowdown %, floor, and "repair to regain X% speed".
- **Auto-Repair mechanic:** triggers when docking below 85%, costs 50% of a normal repair. Build it with an "unlocked" flag that is **on in dev builds**; the quest that unlocks it comes later (Open Question 9).
- Settle Self Sustaining wear: GDD says −40%, data says −60%.

**Trip length rescale**
- Rescale track lengths and base speeds so legs take 5–10 min (long tracks ~20 min) at base speed.
- Rescale income per trip, wear per distance, dock time and pickup/event intervals to the longer trips.
- Make sure the bottom-strip view still looks alive during a 10-minute leg (scenery, pickups, events).

**Economy & materials**
- Treat the current starter set as **Tier 0 (tutorial)**: maxed within a couple of minutes.
- New upgrade cost curves to hit the pacing targets above (Tier 2 ≥ 45 min).
- Materials required from **Lv.3+ upgrades** and for **all crafting** (wagons, later locomotives).
- Offline salvage should scale with distance actually travelled.

**Hygiene**
- Hide debug buttons (`+1h Offline`, `Speed`, `Save`) behind a development-build flag.
- Remove Unity template leftovers (`SampleScene`, `TutorialInfo`, `Readme.asset`).
- Turn the headless playtest into an automated **pacing regression test** (AFK + active bot, checks time-to-wall and that an AFK train always keeps earning).

**Exit:** legs take 5–10 min at base speed; Tier 0 maxes in minutes and Tier 2 takes ≥ 45 min; a hands-off train never stops earning; pickups and storage have a clear use.

---

## Phase 4 – Welfare & Rail Gating, single region (2–3 wks) ✅ Completed (2026-11-06)
*Result: `NetworkAccess` gates stations (Welfare level / contracts), tracks (Railroad Level) and locomotives (Railroad Level + biome) with plain-language reasons in the route builder and map. Pine Valley grew from 4 to 7 stations: Cedar Falls (Welfare 1), Ironvale Quarry (contract "Survey the Quarry Line"), Summit Lodge (Welfare 2, 18-min scenic Rail Lv.2 track). Each station has a passenger mix (volume vs luxury). Playtest: Cedar Falls and Ironvale open after ~45–60 min, Summit Lodge after ~2.5–3 h; all 6 contracts done within 6 h. Follow-up: opening a station doesn't raise income per minute by itself (see Open Question 12).*

Scope: **Pine Valley only.** The world map and new regions are deferred (see "Later").
- Railroad level gates which locomotive tiers can run on the region's tracks (`requiredRailLevel`).
- Route validation with clear UI feedback ("this train can't run here because…").
- Unlock gates for stations/tracks inside the region (contracts, welfare, manager level).
- Region suitability for passenger types (luxury vs capacity).
- More Pine Valley content: extra stations/tracks to unlock as welfare grows, more contracts and travel events.

**Exit:** Pine Valley has a clear sequence of unlocks driven by welfare and rail level.

---

## Pre-P5 – Integrity Check & UI Overhaul ✅
- ✅ Integrity check (2026-11-06): no missing scripts or broken asset links in the scene, prefabs or data; definition database validates (36 definitions).
- ✅ New-line bonus (Open Question 12) and Phase 4 content added to the factory-defaults tool.
- ✅ UI overhaul (2026-11-05), following the approved layout: left rail (Profile · Shop · Quests · Settings) | bottom train strip | train rail (Inventory · Locomotive & Wagons with maintenance · 2 free slots) | control panel (decoration) | always-open map with a money tab, +/− zoom and a route icon top-left. One pop-up panel at a time; rail badges for claimable contracts, events, overload and wear.
- ✅ Sprite slots: every HUD visual uses its own named placeholder sprite from `Data/UiTheme.asset` (45 PNGs in `Art/UI/Theme/`). White-pixel images in the scene went from 73 to 1 (the invisible click area on the trackside pickup). `TrainIdle ▸ UI ▸ Rebuild Widget UI` rebuilds it.
- Later: the control panel is decoration only for now; Shop ▸ Locomotives shows "Soon" until Phase 5; the two free train-rail slots wait for new features.

## Phase 5 – Locomotive Progression ⬅ NEXT

- Crafting new locomotives from money + materials, **only in developed enough stations** (`canCraftLocomotives`, `requiredWelfareToCraft`).
- Tier 2 and Tier 3 sets; finishing a set unlocks the next set's wagons.
- Locomotive roles as stat modifiers: Heavy Hauler, Express, Long Runner, Rapid Transit, Self Sustaining (each with its own Condition Floor).
- Capacity and slot rules per locomotive.
- Resolve Open Questions 2 and 3.

**Exit:** a full progression ladder through the first 3 sets that matches the pacing targets.

---

## Phase 6 – Multi-Train & Manager (2–3 wks)
- Manager (Conductor) level from XP; levels gate train count (`maxTrains`) and unlocks.
- Fleet UI: train list, status, condition/slowdown, next stop, income per minute.
- Per-train upgrades and routes.
- **Traffic: trains run independently** (no collisions or signals). Queuing and signals are parked in the GDD under "Maybe Later".
- "Needs attention" indicators (worn, full storage, idle).

**Exit:** managing 3–5 trains is smooth and uncluttered.

---

## Phase 7 – Wagon Variety & Special Wagons (3 wks)
- Cargo: Heavy Flatbed, Liquid Tanker, Vault.
- Passenger: Sleeper, Dining Salon, Tourist (scenic tracks are already tagged).
- Special: Caboose (XP), Crafting wagon.
- Shared `WagonEffect` system so new wagons are data, not code.

**Exit:** at least 2 viable train builds in Pine Valley.

---

## Phase 8 – UI, Audio & Polish (3–4 wks)
- Final art pass: trains, wagons, stations, parallax layers.
- Audio: ambience, train sounds, UI feedback.
- Tutorial and onboarding (first 10 minutes), on a **short tutorial track** so the player maxes the Tier 0 set in a couple of minutes before moving to the real 5–10 minute legs.
- Performance with many trains running in the background all day (CPU/GPU budget for a widget that's always on).

---

## Steam & Desktop Widget Track (parallel, start during P4)
The widget is the game's hook, so verify it early instead of at the end.

**Desktop widget (start now)**
- Build and test the Windows overlay: transparency, click-through, always-on-top.
- Multiple monitors, DPI scaling, taskbar on left/right/top, auto-hide taskbar.
- Auto-hide or click-through while a fullscreen app/game runs.
- Settings menu: monitor, widget height/scale, Start with Windows, audio per channel, mute when unfocused, notification toggle.

**Steam integration**
- Steamworks SDK, Achievements, Steam Cloud saves (with conflict handling), Rich Presence.

**Saves**
- Save versioning and migrations for new fields as content grows (a migration hook exists in `SaveSystem`).

---

## Phase 9 – Balance, Content & Launch (4+ wks)
- Full balance pass against the pacing targets, including offline earnings.
- Content fill: contracts, travel events, Pine Valley stations.
- Decide the endgame (prestige vs. content updates) — Open Questions 1 and 6.
- Steam store page, trailer, screenshots, pricing; optional demo for Steam Next Fest.
- Closed playtest → beta → launch; crash reporting.

---

## Later (after launch scope is settled)
- **World map** with the 3-state zoom (close-up → region → global).
- **Regions 2+** with biomes (Cold, Hot, Mountain, Coastal) and biome-locked locomotives.
- Traffic options (station queuing, signals) if wanted.

---

## Milestones

| Milestone | After | Meaning |
|---|---|---|
| **M1 Playable Prototype** | P3.5 | Fun, balanced core loop with 1 train |
| **M2 Alpha** | P5 | Welfare gating and locomotive progression work end to end in Pine Valley |
| **M3 Content Alpha** | P7 | All systems and wagon types in |
| **M4 Beta** | P8 + Steam track | Polished, widget verified on real setups, Steam features in |
| **M5 Release** | P9 | Balanced and shippable |

Estimates assume a solo or very small team. Add about 30% buffer.

---

## Open Design Questions

| # | Question | Status |
|---|---|---|
| 1 | What unlocks after the last set / end of content? | Decide in P9 |
| 2 | Locomotive capacity rules for later locomotives | Open (P5) |
| 3 | When does a new locomotive become available? | Open (P5) |
| 4 | Idle vs active reward balance | Partly answered: idle always progresses, active is faster. Tune in P3.5 |
| 5 | Do trains share track? | **Decided:** independent, no collisions. Queuing/signals parked |
| 6 | Prestige layer | Decide in P9 |
| 7 | Platform and monetization | **Decided:** paid premium on Steam, PC |
| 8 | Tier pacing | **Decided:** Tier 0 tutorial ~2 min, Tier 1 easy, Tier 2 ≥ 45 min, then growing to 6–8 h |
| 9 | Which quest unlocks Auto-Repair? | Mechanic built in P3.5; the unlocking quest is decided later |
| 10 | Does the tutorial (Tier 0) need its own short track before the real 5–10 min legs? | **Decided:** yes, a short tutorial track (P8) |
| 11 | Should repair costs scale with income so repairing stays a real decision later? | Open (P5) |
| 12 | New stations don't raise income per minute. Should new lines pay a premium? | **Decided:** a temporary bonus. Deliveries to a newly opened station pay +100%, fading to +0% over 3 h of game time (`NewLineBonus`, tunable in GameBalance). |

## Known Issues
Fixed in P3.5 (from the 2026-11-05 playtest): set wall in ~2 min, hands-off train stopping forever, materials with no use, offline salvage without travel, debug buttons in release builds.

Still open:
- All 176 UI texts use Unity's built-in font; swap in a pixel font with the Content & UI Hub's font tool once you have one.
- 73 UI elements share one `Spr_UI_WhitePixel` sprite (bars, fills, map lines, sky stars), so they can't be reskinned separately yet. The UI overhaul gives each its own sprite slot.
- Repair costs are tiny compared to income (~0.3%), so repairing is an easy yes. Revisit with Tier 1 prices (P5).
- After the Tier 0 wall there is nothing to spend on until Tier 1 exists (P5); money and materials pile up.
- Tier 0 takes ~24 min without the tutorial; the short tutorial track (P8) should bring it down to a couple of minutes.

## Main Risks
- **Scope:** Dredge-style inventory plus Dispatch-style management plus idle is three games. Cut depth before breadth.
- **Desktop widget compatibility:** overlay/click-through behaviour varies across Windows setups, monitors and fullscreen games. Test on real machines early.
- **Maintenance feeling like a chore:** solved by the slowdown model and the auto-repair unlock; keep checking in playtests.
- **Progression walls:** welfare, set caps and manager level gate progress at the same time. Make sure the player always knows *which* wall they're at.
