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

*Decided 2026-12-28:* tiers are timed in **open hours**: only the time the widget is open counts. A tier lasts from its first locomotive to the first one of the next tier. The playtest bot reports this clock ("Tiers in open hours").

| Stage | Target (open hours) | Before (2026-12-28, Widget bot) | Now (2026-12-29): Widget / Engaged / Casual |
|---|---|---|---|
| Tier 0 (tutorial set) | 10 min (*proposed: 25-30 min until the short tutorial track exists*) | 2.7 h | 0.7 / 0.8 / 0.9 h |
| Tier 1 | 1 h | 3.3 h | 1.3 / 1.4 / 3.2 h |
| Tier 2 | 3 h | 11.3 h | 3.7 / 3.0 / 2.0 h |
| Tier 3 | 6 h | 18.7 h | 7.0 / 6.8 / 6.0 h |
| Tier 4 (up to The Golden Spike) | 8 h | not finished in 14 days | 5.3 / 11.4 / 9.0 h |
| Later tiers | at most 8 h each | | |

- The curve is slightly exponential, offset by the player running more train lines over time.
- Idle/offline play always makes progress; active play is faster but never required.

**Measured by the playtest bot (2026-12-14, before the tier balance of 2026-12-29, so out of date; 10 days).** "Widget" = open 9 h a day with a glance every 20 min, closed overnight (offline capped at 12 h). Times are hours of game time; d = day. Checked by `ProgressionTests.WidgetPlayer_ReachesEachTierOnSchedule`.

| Milestone | Engaged (12 h/day, every 6 min) | Widget (9 h/day, every 20 min) | Casual (6 h/day, every 90 min) |
|---|---|---|---|
| 2nd line | 0.2 h | 0.3 h | 0.3 h |
| Tier 0 maxed | 1.4 h | 1.7 h | 2.5 h |
| Iron Mare (T1) researched | 2.1 h | 2.5 h | 4.5 h |
| Steel Duke (T2) researched | 4.8 h | 5.4 h | 8.2 h |
| Diesel Engines | d2 | d1 (17 h) | d2 |
| First Diesel line | d3 | d3 | d3 |
| Electrification | d4 | d3 | d4 |
| First Tier 4 line | d5 | d5 | d5 |
| Manager Lv.15 | d8 | d7 | d8–9 |
| Welfare 5 / The Golden Spike | after d10 | d7 | after d10 |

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
Shared cargo weight, auto-restock, +10% overload and jettison, trackside pickups, travel events (both removed since), Universal Storage, list-based inventory UI, contracts.

---

## Phase 3.5 – Playtest Fix-Up (1–2 wks) ✅ Completed (2026-11-06)
*Result: legs take ~6 min, an active player reaches the Tier 0 wall in ~24 min, an idle player checking in every 30 min in ~90 min, and a hands-off train never stops (it settles at its Condition Floor). Checked by `PacingRegressionTests`. Follow-up: repair costs are only ~0.3% of income, so repairing is not yet a real decision (tune in P5 with Tier 1 prices).*

Findings from the 2026-11-05 playtest: an active player maxed the Tier 1 set in **2 minutes** with nothing left to spend on; a hands-off train **stopped for good after 4.4 minutes**; materials piled up (~840) with no use.

**Maintenance rework (no more breakdowns)** *(since 2026-12-28 a train can break down again, but only from driving at full speed for too long)*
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
- More Pine Valley content: extra stations/tracks to unlock as welfare grows, more contracts and random decisions.

**Exit:** Pine Valley has a clear sequence of unlocks driven by welfare and rail level.

---

## Pre-P5 – Integrity Check & UI Overhaul ✅
- ✅ Integrity check (2026-11-06): no missing scripts or broken asset links in the scene, prefabs or data; definition database validates (36 definitions).
- ✅ New-line bonus (Open Question 12) and Phase 4 content added to the factory-defaults tool.
- ✅ UI overhaul (2026-11-05), following the approved layout: left rail (Profile · Shop · Quests · Settings) | bottom train strip | train rail (Inventory · Locomotive & Wagons with maintenance · 2 free slots) | control panel (decoration) | always-open map with a money tab, +/− zoom and a route icon top-left. One pop-up panel at a time; rail badges for claimable contracts, events, overload and wear.
- ✅ Sprite slots: every HUD visual uses its own named placeholder sprite from `Data/UiTheme.asset` (45 PNGs in `Art/UI/Theme/`). White-pixel images in the scene went from 73 to 1 (the invisible click area on the trackside pickup). `TrainIdle ▸ UI ▸ Rebuild Widget UI` rebuilds it.
- ✅ Stops and the horn (2026-12-29): trains unload and load at every station, the horn on the console makes it 5 times faster; first sounds in the game. Tier times unchanged (Widget bot: 2.7 / 3.3 / 11.7 / 18.3 open hours). 407/407 EditMode tests pass; not yet tried in Play mode or a Windows build.
- ✅ The horn shortens rests (2026-12-30): a click halves the rest that is left, once per rest. Tried in Play mode, at a stop and at a rest; the horn, line, driving and route tests pass. Not yet tried in a Windows build; tier times with a player who always blows it are not measured.
- ✅ Corner map (2026-12-29): only the map device with the wear slider, in the right or left corner of the screen; button, tray menu, Settings and Ctrl+Alt+C. Not yet tried in a Windows build.
- ✅ Shop tabs and cards (2026-12-29): Locomotives, Passenger, Cargo and Special, a card per model with short stats, yellow buy buttons.
- ✅ Inventory tabs (2026-12-29): Trains and Wagons with filter and sort buttons, and Materials (cargo hold and Universal Storage). Since 2026-12-30 one sort button with an arrow button for the direction. Since 2027-01-01 it lists only spares: replaced locomotives and wagons taken off a train are kept and can be used again or sold.
- ✅ Console levers (2026-12-28): brake and speed for the selected line, breakdowns from full speed, bored passengers and spoiled freight when too slow (GDD, section 5).
- Later: Shop ▸ Locomotives shows "Soon" until Phase 5; the free train-rail slot became Research in Phase 5b.

## Phase 5 – Locomotive Progression ⬅ IN PROGRESS
*Decided 2026-11-06:* every tier has its own **tech tree** with three branches (Locomotive, Passenger, Cargo) on top of the level upgrades, merged into one Train tab. Branches have exclusive **lines** (pick one specialisation). A **capstone node** unlocks the next tier's set; its locomotive must be crafted first, and it unlocks that tier's wagons. Older locomotives can't pull newer-tier wagons; newer ones can pull older wagons (capped at their old wall). **Crafting a locomotive starts a new train line** (multiple lines are a core selling point). Locomotives have **passenger and cargo slots** separately.

Built (code, awaiting a compile and test run in Unity):
- `TechTreeDef` assets (one per set) and `TechTreeManager` (ranks, lines, `line:` prerequisites, welfare and locomotive-level requirements, money and material costs per rank, stat effects per branch, capstone unlocks, Auto-Repair unlock flag, save).
- Slots per category, set/tier rules for wagons, `TryCraftLocomotive` → new train (limit `GameBalance.maxTrains`, 4 until Phase 6), train selection.
- HUD: Train & Tech Tree tab, switch-train button on the train rail, Shop crafts locomotives, Profile lists train lines, map shows every train.
- Content: Tier 0 tree (13 nodes, capstone "Tier 1 Blueprint"), Tier 1 Iron Works set (Iron Mare locomotive, Iron Coach, Iron Hopper) and its tree (10 nodes). `TrainIdle ▸ Setup ▸ Ensure Phase 5 Content`.
- Tests: `Phase5TechTreeTests` (11).

### Phase 5b – HOI4-style Research screen ✅ (2026-11-30, compiled, 109/109 EditMode tests pass)
*Decided 2026-11-30:* the tech tree is its own **Research** window (train rail, 4th button) with **tabs along the top**: Locomotives, Passenger Wagons, Cargo Wagons. Special wagons live on the tab of the wagon type they serve (e.g. the Dining Car on Passenger). Each tab looks like the HOI4 tree: tier rows top to bottom, lanes (roles / wagon kinds) left to right, connectors from prerequisites, and framed **eras** (Diesel, Electric) opened by a **gate milestone**. Every box is a **model**: researching it **unlocks crafting** it. Research costs money + materials **and time**, runs in **research slots** (2 at start) and keeps running offline. The old stat nodes now live **inside** the model they upgrade.
- Data: `TechTreeDef` = one tab (lanes, tier rows with their set, eras, slots). `TechSlot`: model or milestone, lane / tier / sub-column, researched at start, prerequisites (all) + any-of prerequisites, exclusive group, requirements, reveal (visible / silhouette / hidden), money + materials + seconds, upgrades, rewards (research slots, train lines, auto-repair), obsoletes, legacy ids, designer notes. `TechUpgrade`: ranks, cost growth, time growth, prerequisites / `line:`, exclusive line, required model level, requirements, effects.
- Requirement types: Welfare level, Railroad level, Contract completed, Slot researched (any tab), Model owned ×N, Model at level N, Train lines ≥ N, Lifetime earnings, Upgrade researched.
- Per model (on the asset): speed, acceleration, passenger / cargo slots, **allowed wagon kinds**, **level cap override**, craft cost, maintenance, condition floor, capacity, comfort, passive income.
- `GameBalance` Research: `researchSlots`, `researchSpeed`, `aheadOfTimePenaltyPerTier` (researching above your best railroad level takes longer), `researchCancelRefund`.
- Runtime UI: `TechTreePanel` (tabs, status line, scrolling grid with the same `TechTreeLayout` as the editor, detail pane with stats / checklist / upgrades / Research–Cancel–Craft), `TechSlotCard`, `TechTreeGridView`, Shop "Research ▸" buttons, Train panel "Tech" shortcuts, rail badge when a slot is free and something is researchable.
- Tools: `TrainIdle ▸ Tech Tree ▸ Designer` (drag boxes, Ctrl-click links, right-click to add models / milestones, inline model stats, validation) and `Create or Migrate Example Trees` (3 tabs, tiers 0–4, ~45 models, every requirement type used once). Old Phase 5 saves migrate (same upgrade ids; `t0_capstone` → Iron Mare / Iron Coach / Iron Hopper).

Next for Phase 5b: real art per model (placeholders are tinted starter sprites), a balance pass of research times / costs with the Economy simulator, a "research queue" (auto-start next), and hooking `WagonKind` specials (Dining multiplier, Crafting wagon, Tourist scenic bonus) into the simulation.

Original scope / still to do:
- Crafting new locomotives from money + materials, **only in developed enough stations** (`canCraftLocomotives`, `requiredWelfareToCraft`).
- Tier 2 and Tier 3 sets; finishing a set unlocks the next set's wagons.
- Locomotive roles as stat modifiers: Heavy Hauler, Express, Long Runner, Rapid Transit, Self Sustaining (each with its own Condition Floor).
- Capacity and slot rules per locomotive.
- Tier 2 set and tree, then a pacing pass so Tier 1 is easy and Tier 2 takes ≥ 45 min (pacing tests).
- Repair cost scaling (Open Question 11).

**Exit:** a full progression ladder through the first 3 sets that matches the pacing targets.

---

## Phase 6 – Multi-Train & Manager ✅ (2026-11-30, compiled, 120/120 EditMode tests pass)
*Decided 2026-11-30:* Manager XP comes from trips, deliveries, contracts, research & crafting, and welfare level-ups. Levels use a **fixed unlock table** (one asset). The **Fleet** panel opens from the Switch Train button (a small arrow still cycles lines). Attention flags: worn, no route, overloaded / materials in hold, free wagon slot — also shown on the map.
- `ManagerLevelsDef` (`Data/ManagerLevels.asset`, assigned in GameBalance ▸ Manager Levels): XP per source and 15 levels (titles, +train lines, +research slots, research speed, Auto-Repair at Lv.4, money). Train lines start at 1; `GameBalance.maxTrains` is only the fallback without a table. Research milestones still add lines on top.
- `ManagerProgression` (save key `manager`): listens to the simulation's events (live and offline), grants each level once, toasts level-ups. **Old saves rebuild their XP** from contracts, trips, extra lines, research and town levels (no money / toasts for rebuilt levels).
- New tech requirement **Manager level**.
- `TrainAttentionRules` + `FleetPanel` + Fleet rail badge + pulsing map badges (since 2027-01-01 all badges are one red exclamation mark, no counts). Profile and Contracts show the Manager level.
- Tools: `TrainIdle ▸ Setup ▸ Ensure Manager Levels` / `Reset Manager Levels (overwrite)`; also run by Ensure Starter Content.
- Open Question 9 answered: **Auto-Repair unlocks at Manager Lv.4** (`autoRepairUnlockedAtStart` is now off; saves that already had it keep it).
- Rough pacing on paper (needs a playtest): Lv.2 (2nd line) ≈ 20–30 min, 3 lines ≈ 2–3 h, 4 lines ≈ 5–6 h.

Still to do for Phase 6: playtest the XP curve with 3–5 lines; per-line route templates / copy route; "auto-store materials" per line to reduce clicks; sort/filter in the Fleet list once there are many lines.

**Exit:** managing 3–5 trains is smooth and uncluttered.

---

## Art tooling – Parallax Simulator ✅ (2026-11-30, compiled, 124/124 EditMode tests pass)
- `ParallaxBackgroundDef` (layers: Tile / Stretch / Scatter, parallax, drift, Y, scale, gaps, flip, tint, in front of train) + `ParallaxBackgroundView` in the bottom strip; live reload while editing in Play mode.
- `TrainIdle ▸ Art ▸ Parallax Simulator` with "Use in game" and "Drive game"; regions can override the background.
- Placeholder content from the old TrainIdler project: AutumnForest layers (`Art/Parallax/AutumnForest`) and train/wagon sheets (`Art/Trains/TrainIdler`, simulator preview only — game defs untouched).
- 2026-12-01: simulator redesign — logarithmic parallax slider (0.001→0.01 gets as much room as 0.1→1), nudges/presets, drag-to-move in the preview, depth map, checks, sort by depth, PNG export, shortcuts, Undo; 128/128 EditMode tests pass.
- 2026-12-01 (later): several sprites per layer (weights, no-repeat, sequence, animation, sheet splitting), per-copy variation, Occasional layers (random times, groups, fades, own movement, presets, game trigger API), preview zoom/pan/pixel grid; AutumnForest got an example "Wildlife" layer (Animals.png split into 13 sprites); 134/134 EditMode tests pass.
- Still to do: final parallax art per region; decide whether game trains move to 1:1 pixel scale with the parallax art (TrainIdler locos are ~96–117 px wide vs. the current 132 px train visual).

---

## Phase 7 – Wagon Variety & Special Wagons ✅ (2026-12-04, compiled, 150/150 EditMode tests pass)
- Shared **`WagonEffect`** system (`WagonDef.effects`, data only): Passenger Income (Dining), Long Ride Fare (Sleeper), Scenic Fare (Tourist), Town Value Cargo (Vault), Development Boost (Tanker), Manager XP (Caboose), Convert Material (Crafting). Each effect has a value + value per wagon level, so upgrading a special wagon makes its effect stronger. Seat / cargo effects count for **that wagon's share** of the train's seats or cargo; Dining and Caboose are train-wide.
- Cargo: Heavy Flatbeds now slow the train (Speed ×0.95 each); Tankers grow towns faster (+100–160% of their cargo); Vaults pay +10–18% per destination town level.
- Passenger: Sleepers +50–80% on legs ≥ 7000; Dining +12–20% on every fare; Tourist +120–200% on scenic legs.
- Special: **Brake Van** (Tier 0 caboose, Crew lane on the Cargo tab, any free slot): +50% Conductor XP per trip (+5%/level, own XP source "Caboose crews"), −10% wear. **Tinker Wagon** (Tier 1) and Workshop Car (Tier 3): turn Scrap Steel from Universal Storage into Brass Gears every 2500 distance travelled (live and offline; waits at 100% without steel).
- New early wagons so Pine Valley has choices at Tier 1: **Picnic Coach** (Tourist), **Water Tanker**, **Tinker Wagon**; plus the Tier 0 Brake Van.
- UI: Shop rows, Train rows (with crafting progress), the Train info ("Special wagons: …") and Research details describe the effects. `FleetManager.EstimateTownGrowthPerMinute` / `EstimateTripsPerMinute`.
- Tools: `TrainIdle ▸ Setup ▸ Ensure Wagon Effects` / `Reset Wagon Effects (overwrite)`; also run by Ensure Starter Content and the example trees, which add the new slots to existing tabs without touching research progress.
- Tests: `Phase7WagonTests` (8): share-weighted math, level scaling, descriptions, real content, Tinker conversion + stall, Brake Van XP, tanker growth, and the exit check.

**Exit:** at least 2 viable train builds in Pine Valley — ✅ checked by `PineValley_HasAtLeastTwoViableTier1Builds` (Tier 1, Lv.0, 5 wagons): **four** different builds win at least one track — Luxury parlors (plain mid legs and the Summit line), Tourist Picnic Coaches (Lakeside ↔ Watchtower, scenic), Sleepers (Millbrook ↔ Cedar Falls / Oakridge, long), Commuter coaches (Oakridge ↔ Ironvale) — and the Water Tanker freight build grows towns ~20% faster than any other build while earning ~55% of the best line.

Still to do for Phase 7: real sprites for the new wagons (they use tinted placeholders); playtest the effect values; toast or log for crafted parts (`WagonWorkDone` event is ready).

---

## Playtest & Progression Pass ✅ (2026-12-14, compiled, 158/158 EditMode tests pass)
A playtest bot (`TrainIdle ▸ Balance ▸ Playtest Bot`) now plays the real content as a widget player and writes a timeline to `Temp/Playtest_*.md`. The first run found:
- **Money had no use after hour 1** ($3M at the end of day 1, $9.5B by day 7): prices were tiny next to income, and the whole game (all research, Welfare 5, Manager 15, every contract) was done in ~2 days.
- **Old lines could never be replaced:** every locomotive starts a new line, so the first Tier 0 trains blocked line slots forever.
- **Most research boxes had nothing inside** (only 7 of ~60 models had upgrades).
- **Resin Lumber was asked for by research but is a delivery good** that salvage never gives, so Night Sleeper / Dining Car / Eco Shunter research could not be paid for passively.
- **Contracts ran out after ~2.5 h** (6 contracts) and **Welfare capped at 3** within 5 h.
- **`ReachManagerLevel` contracts never counted progress.**
- After rescaling prices, **upkeep priced from invested money** cost up to 115× a train's income at Tier 4.

Fixed:
- **Line management:** *Swap* in the Shop puts a locomotive in front of the selected line (old one traded in for 50% of its build + upgrade money, route and fitting wagons kept, the rest sold). *Retire line* (Train panel, two clicks) sells a line for 50% of everything invested. `FleetManager.TryReplaceLocomotive / TryRetireTrain`.
- **Tier price scaling** (`Data/EconomyScaling.asset`, `TrainIdle ▸ Balance ▸ Apply Tier Scaling`): money ×3 / ×20 / ×60 / ×150 / ×250, materials ×1–2, research time ×1 / 1.5 / 3 / 5 / 4 for Tiers 0–4. Re-applying rescales from what was applied, so the assets always hold the final prices.
- **Upkeep:** a full repair costs `repairMinutesOfIncome` (6) minutes of the train's own income (+ fee), ~7–17% of income at every tier.
- **Research:** every Tier 1+ locomotive / wagon box got upgrades (tuning ranks, a two-way layout choice, a capstone) — 163 upgrades in total. Lumber costs → Brass Gears.
- **Goals:** Welfare 4 (350k cargo) and 5 (3M); Tier 4 locomotives need Welfare 4, Electrification Railroad Lv.4; Manager XP table stretched (Lv.15 at 72k XP); 13 new contracts (A Second Line … The Golden Spike, 19 in total); `ReachManagerLevel` objectives now track the level.
- Tools: `TrainIdle ▸ Setup ▸ Ensure Progression Content`; both passes also run from Ensure Starter Content.
- Tests: `ProgressionTests` (8) incl. the widget-player schedule; the Phase 2 repair rig prices from invested money only.

Still open: the endgame after Tier 4 (maxing T4 takes ~2 weeks, Welfare 5 is the last goal) → Regions 2+ or prestige (Open Question 1/6); the Tier 0 tutorial track (P8) to bring Tier 0 down to minutes; real sprites for the new wagons; the bot plays greedy, a human may route / build differently.

---

## Fix Pass – Saves, Resting, Bigger Map, Tier Balance ⬅ IN PROGRESS (2026-12-25)
From the full review of 2026-12-25, in four phases:
1. ✅ **Saves and time away:** 3 slots, dated backups, damaged saves fall back to a good one; time away pays 100% for 2 h, 50% at 8 h, nothing after 24 h; PC sleep counts; Welcome back window.
2. ✅ **Resting and routes:** worn trains rest at the end of the line (free, paying ends it), Auto-Repair halves it, bonus for many stations, a new route is driven to instead of teleported to; income previews in Shop, Train and Map; wrong texts fixed.
3. **Tier balance** ⬅ now (*decided 2026-12-28: before the bigger map*): each tier = grind for its wagons → min-max the routes → grind to the next; income grows with tier × upgrades × number of lines.
   - ✅ **Busy towns and wagon numbers (2026-12-28):** crowded towns pay less; Vault, Tourist and Sleeper effects lowered, no second scenic bonus, Electric Commuter 48 → 120 seats, fares ×2. Best Tier 4 fleet: 1 → 7 different lines, 1 → 3 locomotives. The bot ends on 7 routes instead of 2.
   - ✅ **Tier times (2026-12-29):** a swap keeps 67% of the level; levels cheaper, so wagons are now about a third of spending (was 0.6%); research 3 to 13 times shorter in Tiers 1-4; wagon capacity ×1.1 to ×2.4 by tier; lower Welfare and late Manager goals. All values: `docs/BALANCE_CHANGES_2026-12-29.md`. The playtest bot now buys by payback, saves money and materials for the next goal, and ends Tier 4 at The Golden Spike.
   - Next: Tier 0 as a tutorial with a short track; something to spend on after The Golden Spike (the bot has billions left on day 4 and research slots stand empty).
4. ✅ **Bigger map (2026-12-28):** one painted world of 692 × 424 px (was 109 × 66); Pine Valley grew from 7 to 22 towns and 7 to 37 tracks; four later regions show as land with a name, no stations; locked stations show only next to open ones and are bought on the map ($500 to $40K); `previewUnlockAll` is off; busy towns are marked on the map. Bot, 14 days: every town open after 3 h, tiers unchanged (2.7 / 3.3 / 11.7 / 18.3 open hours), day-14 income $0.92M → $1.92M/min (less crowding), 7 → 10 different routes.
   - Next: real prices once the tier balance is done; the later regions as playable ones (Phase 9).

---

## Player Builds ⬅ IN PROGRESS (2026-12-29)
Four paths (Freight Baron, City Lines, Grand Tour, Special Carrier, until 2026-12-31 Valley Builder), five build points, towns with standing orders: see `docs/BUILDS.md`. In the game and compiled. Playtest results: `docs/playtests/2026-12-29-builds/`, one run per case. Hours with the game open, all seven builds:

| Player | Tier 0 | Tier 1 | Tier 2 | Tier 3 | Tier 4 |
|---|---|---|---|---|---|
| Target | 0.17 | 1 | 3 | 6 | 8 |
| Widget worker | 0.9 | 1.2 to 1.5 | 3.0 to 4.3 | 6.0 to 7.7 | 4.7 to 14.0 |
| Casual | 0.9 | 3.2 | 2.0 | 3.0 | 7.5 to 13.5 |

**Sectors (2026-12-30):** Pine Valley has four sectors with mixed towns, see `docs/BUILDS.md`. Builds now have different best lines from Tier 2 on. Numbers and new results: `docs/BALANCE_CHANGES_2026-12-30.md`.

Left to do:
- Freight + Valley still earns least (8.5M a minute at the end of day 3, the single paths 10 to 11M). Not run since the sectors: City + Tour, Tour + Valley, Casual, Engaged.
- Engaged player (12 hours a day): five of seven builds ran, results in `docs/playtests/2026-12-29-builds/engaged_not_on_page/`, not on the graph page yet. City + Tour and Tour + Valley are missing. Freight Baron and Freight + Valley both need 20.3 h for Tier 3 there (target 6): find out why.
- Full test suite on 2026-12-30: 479 passed, 1 failed, 1 skipped. The failure (Tier 3 fleet variety) is fixed and its test class passes. `WidgetPlayer_ReachesEachTierOnSchedule` was not among the failures.
- Look at the new parts on screen, on a spare save slot: Builds tab, rank details, reset, "Show path" button, Builds help topic, town cards with standing orders, map tooltips, new wagon cards in Research and Shop.
- Every run still waits for Electrification overnight, and most lines in Tier 3 still use the Diesel Workhorse, whatever the build.
- Tier 0 takes 0.9 h against a target of 10 minutes (Tier 0 as a short tutorial is still open).
- ✅ **Tiers 0 to 2 and a rhythm for every build (in the game since 2026-12-31):** short tutorial track, first build point in Tier 1, sectors opened one by one, one research slot at first, know-how, materials for research, late parts for every build, Special Carrier instead of Valley Builder. See `docs/BUILDS.md`. State before: `Backups/Before_Tiers0to2_2026-12-31_1710`.
- Demo (Sarp, 2026-12-31): about 3 hours, ending at the peak of a build. Timings: `docs/plans/tiers_0_to_2/demo.py`, only for a demo copy.
- **Planned, not in the game (Sarp, 2027-01-01):** one train masters a tier and the others follow quickly, subtiers that differ per column, builds that open tier by tier, researches for the night with a queue, a new Tier 5, weeks of playtime, 5 train lines. Rules: `docs/GDD.md` 4.6. Numbers and graphs: `docs/plans/tier_climb/`. Wait for Sarp's go.

## Random Decisions ✅ (2026-12-30, 493 tests pass)
36 events in a pop-up with two answers, see `docs/GDD.md` section 7. Add more in `OccurrenceEvents.Table.cs`.

Left to do:
- Tune how often they come up and how strong they are after playing with them. The numbers come from a rough income model of 9 sample railways, and the playtest bot doesn't answer decisions.
- Own pictures for the events; they use icons of the UI kit.

## Scenery fixes ✅ (2026-12-30, 502 tests pass)
Sun and moon stay put while zooming; clouds, balloons and birds shift when looking around; houses come and go only at the edges, always solid; sky up to the top of the button columns, or higher with Settings ▸ Scenery ▸ Sky height; blue balloons no longer glow like windows at night; Town tag in the Parallax Simulator.

Left to do:
- Try the click-through of the high sky in a Windows build (it only matters there).

## Calmer weather and mirrored houses ✅ (2027-01-01)
Weather lasts 25 minutes instead of 9, close trees bend about a third as far, and about half of the town houses are mirrored as a whole.

## Town hills that fill up towards a town ✅ (2026-12-31)
The houses on the TownHills get more towards a station and are only there now and then in the open; the hills themselves stay.

## Town streets with uneven spacing ✅ (2026-12-31)
Town houses stand in blocks of 1-5 (back row 1-6) with yards and open lots between them. The back row no longer repeats the front row's houses. Towards the edge the houses get fewer, with a wider gap after each one, at every size of the town.

## Rows in the Parallax Simulator ✅ (2026-12-31)
New mode Row (start, middle, end) for electric poles and fences: groups of 4-8 out in the country, one unbroken line through towns. Used by "Electric poles" in MellowForest.

## Research zoom ✅ (2026-12-30)
- Boxes in the tech tree are a third smaller in area (104 × 36 instead of 126 × 46 art pixels) with the same text size: names take up to two lines, the lock sits on the picture.
- Zoom on every page of the Research window: mouse wheel towards the pointer, + and − buttons, drag to move. Letters stay sharp at every step; far out the boxes show pictures only, with the name and price in a tooltip. New step "Zoom" in the window's tour.

## Window sizes ✅ (2026-12-30, 518 tests pass)
- Every window has its own width, and its height follows what is inside; empty space cut. Profile and Contracts show everything in one column, the Shop has three cards per row that are only as high as their text, Settings shows all pages without scrolling.

## Fleet manager ✅ (2026-12-31)
- One window for the line on the strip instead of Train and Train lines: the line with its bonuses on the left, a box for the locomotive and each wagon with level, upgrades and bonuses on the right.
- The Profile has all lines with what they need, the Manager level and the region, in three tabs.

## Window boards and Settings tabs ✅ (2026-12-31)
- Eight windows have their own board instead of one shared picture; Welcome back keeps the plain one.
- The tabs in the Settings have Sarp's border; the open one is only lighter inside.
- The settings stand right under each other, with one brown line of a pixel between them, in the thin font while the tabs keep the heavy one, and without a heading that repeats the tab (2027-01-01).
- Sarp's small pictures stand in front of Scrap Steel and Brass Gears in every window; money has none (2027-01-01). Resin Lumber has no picture yet.

## Simple Settings ✅ (2027-01-01)
- 4 tabs instead of 11 (Game, Display, Scenery, Controls), one save instead of three, no tour in the Settings. The list of what stays is in the GDD, section 8.
- All keys on one page with key caps; hotkeys can be changed and swapped there.

## Shop in two rows ✅ (2027-01-01)
Sarp: "make it look proper. have it like 2 slot height and others go to the side".
- Two full rows of three cards; more go on to the right (wheel: one column per notch, drag, scrollbar below). The window has the same height on every tab.
- Lower cards: materials as picture and number on one line (names in the tooltip, red = not enough), at most two lines under the picture. Slots or train lines stand beside the tabs.
- Only looked at, no test run (Sarp's rule for UI changes). Still to come: the new headers and button types. State before: `Backups/Before_shop_two_rows_2027-01-01`.

## Phase 8 – UI, Audio & Polish (3–4 wks)
- Final art pass: trains, wagons, stations, parallax layers.
- ✅ Towns come up as the train arrives (since 2026-12-30 from the side instead of fading) and grow outward from the station with their level; no name sign on stations (2026-12-28, 382/382 EditMode tests pass; not yet watched in Play mode or a Windows build).
- ✅ Day, night, moon phases and weather in the strip (2026-12-28, 326/326 EditMode tests pass; not yet tried in Play mode or a Windows build).
- Audio: ambience, train sounds, UI feedback. (The horns are in since 2026-12-29, placeholders.)
- Tutorial and onboarding (first 10 minutes), on a **short tutorial track** so the player maxes the Tier 0 set in a couple of minutes before moving to the real 5–10 minute legs.
- Performance with many trains running in the background all day (CPU/GPU budget for a widget that's always on).

---

## Steam & Desktop Widget Track (parallel, start during P4)
The widget is the game's hook, so verify it early instead of at the end.

**Desktop widget** ✅ code complete (2026-12-04; player scripts compile, 142/142 EditMode tests; needs a real Windows build test)
- Done: widget / window modes, monitor choice + work-area tracking, DPI-aware scale with UI size and crisp snapping, width / alignment / lift, opacity + fade when idle, always on top, hide / show, lock (click-through), window buttons, tray icon + menu, taskbar button toggle, Start with Windows (+ start hidden), global hotkeys, idle frame rate, mute while hidden, Windows notifications while hidden, taskbar flash on attention, number format, autosave interval, backups, settings reset. Fullscreen apps: no auto-hide (player choice: always-on-top toggle + hide button).
- Invisible start (2026-12-30): no Unity logo, window hidden until placed and drawn. Measured in a Windows build: hidden while loading, and shown after 20 s when loading was made to hang. Still to confirm by eye: how the game appears.
- To test on Windows builds: transparency on several GPUs, taskbar on left/right/top (auto-hide at the bottom edge works, tried by Sarp on 2026-12-30), mixed-DPI monitors, tray after Explorer restart, Start with Windows from a Steam install path.
- Later: per-channel audio once audio exists, macOS.

**Steam integration**
- Steamworks SDK, Achievements, Steam Cloud saves (with conflict handling), Rich Presence.

**Saves**
- ✅ Versions, migrations, checksum, slots and dated backups (2026-12-25). Steam Cloud can sync the `saves/` folder.

---

## Phase 9 – Balance, Content & Launch (4+ wks)
- Full balance pass against the pacing targets, including offline earnings.
- Content fill: contracts, random decisions, Pine Valley stations.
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
| 2 | Locomotive capacity rules for later locomotives | **Decided:** passenger and cargo slots per locomotive; tech nodes can add or remove slots |
| 3 | When does a new locomotive become available? | **Decided:** a capstone node in the current tier's tech tree unlocks the next set; the locomotive is crafted first and starts a new train line |
| 4 | Idle vs active reward balance | Partly answered: idle always progresses, active is faster. Tune in P3.5 |
| 5 | Do trains share track? | **Decided:** independent, no collisions. Queuing/signals parked. Lines do share their towns' traffic: busy towns pay less (2026-12-28) |
| 6 | Prestige layer | Decide in P9 |
| 7 | Platform and monetization | **Decided:** paid premium on Steam, PC |
| 8 | Tier pacing | **Decided (2026-12-28):** open hours: 10 min, 1 h, 3 h, 6 h, 8 h for Tiers 0–4 |
| 9 | Which quest unlocks Auto-Repair? | Was Manager Lv.4 (P6). **Auto-Repair was taken out on 2027-01-01:** trains already repair while they rest. Lv.4 gives $1,500 instead. |
| 10 | Does the tutorial (Tier 0) need its own short track before the real 5–10 min legs? | **Decided:** yes, a short tutorial track (P8) |
| 11 | Should repair costs scale with income so repairing stays a real decision later? | **Decided (2026-12-25):** repairs are gone; trains rest at the end of the line for free, paying ends a rest early |
| 12 | New stations don't raise income per minute. Should new lines pay a premium? | **Decided:** a temporary bonus. Deliveries to a newly opened station pay +100%, fading to +0% over 3 h of game time (`NewLineBonus`, tunable in GameBalance). |

## Known Issues
Fixed in P3.5 (from the 2026-11-05 playtest): set wall in ~2 min, hands-off train stopping forever, materials with no use, offline salvage without travel, debug buttons in release builds.

Still open:
- UI text (pixel fonts) went one sharp step up on 2026-12-30: normal text is 0.8 and titles 1.067 of an art pixel per font pixel (`UiTheme.textPixel` / `titlePixel`, kept in proportion to the UI by `PixelText`: whole screen pixels when they are within 7%, softened edges in between). Since 2026-12-31 a UI size step no longer jumps: before, 110% was drawn 50% bigger than 100% and its text twice as big.
- 73 UI elements share one `Spr_UI_WhitePixel` sprite (bars, fills, map lines, sky stars), so they can't be reskinned separately yet. The UI overhaul gives each its own sprite slot.
- After the Tier 0 wall, the Tier 0 tech tree and a second Tier 0 line (Endurance Switcher) are now money sinks; Tier 1 prices still need a balance pass.
- Tier 0 takes ~24 min without the tutorial; the short tutorial track (P8) should bring it down to a couple of minutes.

## Main Risks
- **Scope:** Dredge-style inventory plus Dispatch-style management plus idle is three games. Cut depth before breadth.
- **Desktop widget compatibility:** overlay/click-through behaviour varies across Windows setups, monitors and fullscreen games. Test on real machines early.
- **Maintenance feeling like a chore:** solved by the slowdown model and the auto-repair unlock; keep checking in playtests.
- **Progression walls:** welfare, set caps and manager level gate progress at the same time. Make sure the player always knows *which* wall they're at.
