# Train Idle – Game Design Document (GDD)

## 1. High Concept & Platform
- **Genre:** PC / Steam Bottom-of-Screen Desktop Widget Idle & Management Game (with *Dredge*-inspired cargo/resource management and *Dispatch*-inspired route/fleet management).
- **Core Fantasy:** You play the conductor and manager of a growing railway network. You start with a single starter train (1 Locomotive, 1 Passenger Wagon, 1 Cargo Wagon) and expand into managing multiple trains, upgrading each independently, maintaining their condition, delivering goods, transporting passengers, and developing towns and regions.
- **Desktop Widget Format:**
  - Sits along the bottom strip of the player's Windows desktop (`WS_POPUP`, `WS_EX_TOPMOST`, DWM alpha click-through above the widget) so trains chug along the bottom of the screen while the player works or plays other games.
  - Press `F11` (or click **Sky / Alpha**) to toggle between transparent desktop overlay mode and full sky-backdrop windowed mode.

---

## 2. Core Gameplay Loop
1. **Acquire & Route:** Start with the first train (`1 Locomotive + 1 Passenger Wagon + 1 Cargo Wagon`). Set a route between stations (`Ping-Pong A ↔ B ↔ C` or `Loop A → B → C → A`). A train that gets a new route finishes its trip, then drives empty to the new first stop and starts there.
2. **Travel & Events:** While travelling, the train accelerates, cruises, and brakes along track segments. The player can resolve 2-choice travel encounters—or leave the game idling (events safely auto-resolve Choice B when AFK, and offline catch-up rolls bounded salvage).
3. **Dock & Earn:** At each station the train stops, passengers get off and freight is unloaded, then the next ones get on. That takes a while (about 23 s with the first train, see section 5, Stops and the horn); the **horn** makes it five times faster. At each stop:
   - **Passengers** disembark and pay money based on `Capacity × Distance × Comfort × Region Suitability × Town Development`.
   - **Deliveries** unload for money (`+25%` bonus if matching the station's `Demands`) and build up **Town Development** and **Region Welfare**.
   - **Universal Storage** becomes accessible while docked so the player can store gathered upgrade materials (`Scrap Steel`, `Brass Gears`) and free up cargo weight for new station deliveries.
4. **Upgrade, Maintain & Expand:** Spend money and stored materials to upgrade locomotives/wagons, buy new wagons, end rests early or buy a Check-Up, complete contracts, raise Region Welfare (Railroad Level), and unlock new regions and locomotive sets.

---

## 3. UI & Map States
The widget sits along the bottom of the desktop, left to right:
1. **Left rail (global):** Contracts (the star; badge for claimable contracts / events), Shop (wagons for the selected train, locomotives that start new lines), Profile (the conductor's cap; also lists your train lines), Settings.
2. **Bottom train strip:** the current train with parallax, stations, day and night and weather.
   - **Towns:** open country between stations. As the train arrives, a town appears house by house, first in the distance, then beside the track, and thins out again after it leaves. A new town (Lv.0) is a few houses at its station; every town level adds houses and spreads them further out, until a Lv.10 town fills the whole strip. Stations carry no name sign (names are on the map).
   - **Day, night and weather:** a day takes 30 minutes (or follows the PC's clock with the real moon), with golden hour, full moon and 8 moon phases; clear, fair, cloudy, windy, rain, storm, snow (more in real winter and cold regions) and fog. Only for the eye, it never changes income. Can be calmed or switched off in Settings ▸ Look.
3. **Train rail (selected train):** Inventory (cargo hold + Universal Storage), Train & Upgrades (level upgrades, condition, maintenance, wagons), **Fleet & Manager** (all lines + Manager level; small arrow = next line; badge "2/3" or "!N" lines needing attention), **Research** (the tech tree window, see §4.5).
4. **Control panel:** drives the selected train. Knob on top = trip progress, the **horn** button, left lever = brake, right lever = speed (section 5), arrows and plate = train line.
5. **Map device (always open):** money and income tab on top (opens Profile), +/− zoom, and a route icon top-left that opens the Route builder; clicking a station pin adds it to the draft route. It shows the map at its own size and follows the selected train; − shows the whole world.

Buttons open one pop-up panel at a time above the strip. Every visual comes from a named sprite slot in `UiTheme`, so art can be swapped without code.
   - **Map Zoom States:**
     1. **Close-Up Train View** (telemetry)
     2. **Main Region Map** (stations, tracks, welfare progress, live train marker)
     3. **Whole world** (Pine Valley with its open towns and their neighbours, and the later regions under a haze, named but without stations)

---

## 4. Trains & Wagons

### 4.1 Locomotive
- Determines base speed, acceleration, wagon slot capacity, **Condition Floor** (see §5), and biome compatibility (e.g., cold/hot regions require specific locomotives).
- **Research (see §4.5):** every locomotive and wagon model is a box in the HOI4-style Research window. Researching it unlocks crafting; its own upgrades (e.g. Express Valves vs Sturdy Boiler vs Heavy Coupling) live inside the box.
- **New locomotive = new train line:** crafting a locomotive starts its own train at the current station, with no wagons and no route yet. Running several lines is a core part of the game; it keeps later, slower tiers busy.
- **Swap & retire:** at the line limit, a newer locomotive can be *swapped* in front of an existing line (Shop ▸ Swap): the old one is traded in for 50% of its build + upgrade money, the route and every wagon that still fits are kept, the rest are sold. A whole line can also be *retired* (Train panel) for 50% of everything invested.
- **Slots per category:** each locomotive has passenger slots and cargo slots (e.g. Red Tank 3 + 1, Iron Mare 3 + 2).
- **Tier rule:** a locomotive can pull wagons of its own tier or older (older wagons stay capped at their old set limit), never newer. So the new tier's locomotive must come first.
- **Crafting & Sets:**
  - Crafted and upgraded using special resources (`Scrap Steel`, `Brass Gears`, etc.) and can only be crafted in cities that are developed enough—requiring trips back to major hubs.
  - **Material costs:** upgrade levels 1–2 cost money only (easy start). From **Lv.3 upward**, every locomotive and wagon upgrade also costs materials, and **all crafting** (new wagons and locomotives) costs materials. This gives passive salvage, events and Universal Storage a purpose from the first session.
  - **Locomotive Sets & Upgrade Wall:** Upgrading all parts in a set hits the set's level cap (`Set Upgrade Wall`). Crafting the next set's locomotive unlocks the next tier of wagons.
- **Locomotive Types (`LocomotiveRole`):**
  - **Heavy Hauler:** Carries more cargo wagons, fewer passenger wagons.
  - **Express:** Carries fewer wagons of each type, but runs much faster.
  - **Long Runner:** Gains higher speed on long rides without stopping.
  - **Rapid Transit:** Faster acceleration and 30% shorter stops.
  - **Self Sustaining:** Lower maintenance/wear rate (`-40%` wear — *current data uses -60%, settle in P3.5*), high Condition Floor, lower cargo capacity.

### 4.2 Passenger Wagons
- **Primary Purpose:** Generate money.
- **Comfort vs. Capacity Split:** Standard coaches prioritize extra passenger count with lower comfort; Luxury parlors prioritize high comfort/luxury with fewer seats. Regions favor one or the other via suitability curves.
- **Passenger Wagon Types:**
  - **Sleeper:** Its seats earn +30–50% on legs of 7000+ (Pine Valley: Millbrook ↔ Cedar Falls / Oakridge, the Summit line).
  - **Dining Salon:** Few seats, but +12–20% on every fare of the train.
  - **Tourist:** Its seats earn +70–120% on scenic legs, the only scenic bonus (Picnic Coach at Tier 1, Observation Car, Panorama Dome, Skyline Tourist).
  - Effects grow a little with each wagon level. Seat effects count for the wagon's share of the train's seats, so mixing changes the result.

### 4.3 Cargo Wagons
- **Primary Purpose:** Build Town Development & Region Welfare to unlock new routes/regions, while providing steady base delivery income.
- **Shared Weight Capacity:** Cargo max weight is shared between:
  - **Special Resources (`UpgradeMaterial`):** Upgrade and crafting materials (`Scrap Steel`, `Brass Gears`) gathered by running trains (passive salvage), from random events, and quests.
  - **Deliveries (`Delivery`):** Commercial freight (`General Crates`, `Resin Lumber`) automatically restocked to fill remaining normal capacity when docked at a station.
- **Overloading (`+5–10%` Buffer & Jettison):**
  - While docked, the train auto-loads deliveries up to `100%` normal capacity.
  - While travelling, picking up items from the ground can overload the cargo hold up to `+10%` (`110%` max weight).
  - Beyond `+10%`, each additional item from a travel event throws out carried `Deliveries` equal in weight to the excess.
- **Cargo Wagon Types:**
  - **Heavy Flatbed:** Higher weight capacity, each one slows the train 5%.
  - **Liquid Tanker:** Its cargo grows towns +100–160% faster (Water Tanker at Tier 1, Oil, Chemical).
  - **Vault:** Its cargo earns +2.5–4.5% per town level of the destination, so it shines in developed regions.

### 4.4 Special Wagons
- **Primary Purpose:** Buff specific gameplay systems.
- **Special Wagon Types:**
  - **Caboose (Brake Van, Tier 0):** +50% Conductor XP per trip and a little less wear. Uses any free slot (passenger or cargo).
  - **Crafting Wagon (Tinker Wagon T1, Workshop Car T3):** while the train travels, turns Scrap Steel from Universal Storage into Brass Gears (every 2500 distance; faster with levels). Without steel it waits.
- **Builds (Pine Valley, Tier 1):** Luxury parlors for mid legs, Tourist coaches for the Lakeside ↔ Watchtower scenic line, Sleepers for the long Millbrook lines, Commuter coaches for Oakridge ↔ Ironvale, and a Water Tanker freight train that earns less but grows towns fastest.

---

### 4.5 Research (tech tree)
- **Window:** Research button on the train rail. Tabs along the top: **Locomotives**, **Passenger Wagons**, **Cargo Wagons**. Special wagons sit on the tab of the wagon type they serve (Dining Car → Passenger, Workshop Car → Cargo).
- **Layout (like HOI4):** rows are tiers (Rusty Steam, Iron Works, Steel Age, Diesel, Electric), columns are lanes (Standard / Express / Heavy Hauler / Long Runner / Rapid Transit / Self Sustaining; Coach / Parlor / Sleeper / Dining / Tourist; Boxcar / Flatbed / Tanker / Vault / Crafting). Lines connect prerequisites (solid = required, dotted = one of). **Eras** (Diesel, Electric) are framed blocks that need their **gate milestone** first; wagon tabs use the Locomotives milestone.
- **A box = a model.** Researching it lets you craft it in the Shop. It costs money + materials and **time**; projects run in **research slots** (2 at start, more from milestones) and keep running offline. Researching a tier above your best Railroad Level takes longer.
- **Unlock conditions:** prerequisites, "one of" prerequisites, exclusive choices (Steel Pacer *or* Steel Sprinter), and requirements: welfare level, railroad level, finished contract, another tab's box, owning N of a model, a model at level N, N train lines, lifetime earnings, an upgrade researched. Boxes can be visible, a "???" silhouette, or hidden until reachable.
- **Upgrades inside a box:** ranked upgrades for that model (they apply to every copy), with exclusive lines and level requirements.
- **Milestones:** boxes without a model that open eras and give rewards (+research slot, +train line, Auto-Repair).
- **Obsolete:** a newer model can retire an old one from crafting; running trains keep going.
- **Per model:** level cap (from its set, or its own override) and which wagon kinds a locomotive can pull (e.g. Express can't pull flatbeds; Metro only coaches).

## 5. Maintenance & Wear
- Trains lose **Condition** per kilometer travelled, scaled by wagon count and locomotive role.
- **Wear alone never stops a train** (only driving at full speed for too long does, see Driving by hand). Wear slows it down, and at the end of the line it rests (below):
  - Every **1% of condition lost = 0.5% slower** (100% condition = full speed, 80% = 10% slower, 60% = 20% slower).
  - Condition can't drop below the locomotive's **Condition Floor** stat (between **30% and 60%** depending on the locomotive). At the floor the train keeps running at its slowest speed (35% slower at a 30% floor, 20% slower at a 60% floor).
  - Sturdy locomotives (e.g. Self Sustaining) get a high floor; fast or fragile ones (e.g. Express) get a low floor.
  - In later tiers, where trips take tens of minutes, a worn train visibly costs time on every delivery and adds latency to the whole line. That makes maintenance a choice about efficiency, not a chore.
- **Resting at the end of the line** *(decided 2026-12-25)*: at the ends of its line (both ends of a Ping-Pong, the first stop of a Loop) a worn train docks and rests until it is at `100%` again. Twice as worn = four times as long, so a long line rests longer but not more often. Every locomotive has its own **Rest Minutes** (the time for one worn down to 40%): long runners and self-sustaining ones rest briefly, express ones long.
  - **Resting is free, it only costs time.** Paying ends a rest at once, for 80% of what the train would earn in that time.
  - **Auto-Repair** (Manager Lv.4): a crew works on the resting train, so rests take half as long for a small fee.
  - **Check-Up:** no repair; for 30 min of driving the train is 12% faster and wears half as fast. Costs 5 min of the line's income.
- **Driving by hand** *(decided 2026-12-28; replaces "trains never break down")*: two levers on the console, for the selected line.
  - **Speed** (right, kept per line): middle = normal, up to 150%, down to 50%. Wear per distance = speed^1.5, so 150% wears 1.8 times as fast and rests grow with the square of that. Short lines earn more a bit faster, long lines are best at normal speed.
  - **Too fast:** above 125% the engine heats up. After 15 min of driving at 150% (longer if slower) the train **breaks down**: passengers and freight are lost, it stands for a minute, drives back empty to the first station of its line and rests there, worn out. There is a warning at 70% heat. Afterwards the lever is back in the middle, so an unattended train loses this once, not all night.
  - **Too slow:** below 75%, after 2 min of patience and fully after 12 min: 40% fewer passengers who pay 30% less, ordinary freight -10%, **delicate freight goes bad (-90%)**. Delicate = freight for towns that want careful handling (now Watchtower and Summit).
  - **Brake** (left): up to 75% slower, never a full stop. For looking at the scenery and taking pictures; it isn't saved and lets go when another line is chosen.
- **Stops and the horn** *(decided 2026-12-29)*: a train carries people and goods, so it stops at every station to drop them off and take on more.
  - **How long:** 8 s for doors and signals + 10 s + 2 s per passenger wagon + 3 s per cargo wagon, for a train at speed 14. Faster trains also load faster (twice as fast = half the time, except the 8 s), so a stop stays the same share of a trip in every tier. Unloading comes first (45%), then loading. A train going empty to a new line only stops 8 s.
  - **Nobody has to do anything:** the train loads and leaves by itself, live and offline. Fares were raised by 4% to make up for the longer stops, so an unattended line earns what it did before.
  - **The horn** (button on the console, or H; for the selected line): the rest of the stop goes **5 times faster**. Once per stop. Blown up to 15 s before arriving it already counts for that stop. Anywhere else it is only a sound. Always blowing it brings about 2-8% more than never.
  - **It doesn't shorten a rest** at the end of the line: resting runs at the same time as loading, and only paying ends it.
  - **What you see and hear:** people and porters with crates in front of the train (they run after the horn), a plate "Unloading 17s" / "Loading 8s" / "All aboard! 2s", the horn button lit while it is useful, steam from the whistle, the birds fly off. Steam whistle for Tiers 0-2, diesel and electric horns after that.
- **Busy towns** *(decided 2026-12-28)*: your lines share the traffic of the towns they visit. Every line brings 2 points of traffic, split into passengers and freight by its wagons and over its towns by how often it stops there. A town takes 1 point of each at full pay; above that, pay there is divided by 1 + 0.5 × the extra points. One line never crowds its own towns, long lines spread their traffic, and nothing waits or queues. The town card, the plan and the Train lines window say how much is lost.
- **Station bonus:** a line that connects more stations pays more on every trip: 3 stations +21%, 4 +35%, 5 +44%, up to +60%. Together with resting this is the route puzzle: many stations, little wear.

---

## 6. Regions, Welfare & Manager Progression
- **Region Welfare & Railroad Level:**
  - Delivering cargo increases the region's **Welfare Level**, which upgrades the **Railroad Level**.
  - The Railroad Level gates which locomotive tiers are allowed on that region's tracks (preventing players from skipping progression with an endgame train on undeveloped rails).
- **Manager (Conductor) Level** (Phase 6, `Data/ManagerLevels.asset`):
  - **XP from:** every paid trip, every delivery, contracts, research (models count more in later tiers), crafting a new train line, town level-ups and region Welfare level-ups. Works offline too. (Caboose bonus later.)
  - **15 levels with titles** (Trainee Conductor → Railway Tycoon). Each level has fixed rewards from one table: **+1 train line** (start with 1, about 9 at the top), **+1 research slot**, **research speed**, **Auto-Repair (Lv.4)** and money bonuses.
  - Research boxes can require a Manager level. Region expansion gating comes with the world map.
- **Fleet panel** (train rail, the Switch Train button; its small arrow still flips to the next line): every line with status, next stop, condition and slowdown, income per minute and **needs-attention flags** — *worn*, *no route*, *overloaded*, *materials in hold* (store them), *free wagon slot* (a hint only) — each with a one-click fix (Route, Hold, Wagon); *worn* became the hint *line too long* (the train reaches its Condition Floor on the way). The right side shows the Manager level, XP bar, the next levels' rewards and where XP came from. Lines that need attention also get a pulsing badge on the map and a "!" count on the rail button.
- **Inventory & Universal Storage:**
  - Each train has its own onboard storage limited by its cargo wagons.
  - At station stops, the player can move excess upgrade materials into **Universal Storage** so they are safe and available for crafting/upgrades across all cities.
- **Current scope:** the game launches development with **one region (Pine Valley)**. The world map and further regions come later (see §9).
- **Unlocks inside a region (2026-12-28):** the map shows open stations and the locked ones a track joins to them, nothing further away. A locked neighbour is **opened by clicking it on the big map and paying its price** (easy for now: $500 to $40K, by distance; `StationDef.openPrice`). Reaching a station's **Welfare Level** or claiming its **contract** opens it for free. A station that only a track with a higher **Railroad Level** leads to can't be bought yet. Locomotives need the Railroad Level and the right biome. The game announces each new station; older saves keep every station they already used.
- **Pine Valley today: 22 towns, 37 tracks.** Open at the start: Oakridge Depot, Lakeside Crossing, Millbrook Mill, Watchtower Pass. Next to them: Fernhill, Goldenfield, Willow Bend, Ironvale Quarry (or contract "Survey the Quarry Line"), Cedar Falls (or Welfare 1), Northgate, Copperton, Highmoor, Summit Lodge (or Welfare 2; the direct 18-min scenic track needs Rail Lv.2). Further out: Foxhollow, Maple Junction, Westport, Sunnyside, Stillwater, Eastbrook Market, Amberley, Thornbury, Rosewater Spa.
- **Later regions on the map:** Frosthorn Range (north, cold), Redrock Mesa (east, hot), Greywall Highlands (south, mountain), Saltwind Coast (west). Names are placeholders.
- **Passenger mix per station:** each station favours seat volume (Coaches) or comfort (Parlors). Mill and quarry towns favour Coaches; Watchtower Pass and especially Summit Lodge favour Parlors. This gives different lines a different "best train".

---

## 7. Progression Pacing
- **Clock** *(decided 2026-12-28)*: tiers are timed in open hours, the time the widget is open: **10 min, 1 h, 3 h, 6 h and 8 h** for Tiers 0 to 4. This replaces the times below where they differ.
- **Tier 0 (tutorial set):** the player starts with a Tier 0 train in the tutorial, on a **short tutorial track**, and maxes it within **a couple of minutes**, learning the upgrade wall before moving to the real 5–10 minute legs.
- **Tier 1:** easy, the exception to the curve.
- **Tier 2:** at least **45 min**.
- **Later tiers:** each tier takes more work, roughly **~1 h → ~2 h → ~3–4 h → …**, capping around **6–8 h per tier**.

### Trip Lengths
- Stations are **5–10 min apart** at base speed; longer tracks take up to **~20 min**.
- Example: a ping-pong line visiting 5 stations takes **about 1 hour one way**.
- Faster trains (upgrades, Express locomotives) shorten these times. Wear-slowdown lengthens them, which is why maintenance matters.
- Trips are long, so travel events and the parallax view fill the time between stations.
- The curve is slightly exponential, offset by the player running **more train lines** as they progress, so total progress speeds up even as each tier costs more.
- Idle (AFK/offline) play should always make progress. Active play (events, contracts, ending rests early) should be faster but never required.
- **Time away** (game closed or PC asleep): the trains do 100% of their work for the first 2 h, then less and less: 50% at 8 h, nothing more after 24 h. The curve is on GameBalance ▸ Away Rewards. Coming back opens a **Welcome back** window: money, trips, materials, towns, research, contracts.
- **Passive salvage:** every running train slowly collects upgrade materials while travelling (live and offline, currently 1 per 90 s of travel) straight into Universal Storage. Travel events and contracts give more. (Clickable trackside pickups were removed on 2026-12-28.)

---

## 8. Platform & Business
- **Paid premium game on Steam (PC / Windows).** No ads, no in-app purchases.
- **Steam features for launch:** Achievements, Steam Cloud saves, Rich Presence (e.g. "Running 3 trains in Pine Valley").
- **Desktop widget settings for launch:**
  - Monitor selection, widget height/scale, DPI handling, and support for a taskbar on the left/right/top.
  - Optional **Start with Windows** (launches minimised to the widget).
  - **Auto-hide or click-through while a fullscreen app/game is running.**
  - Audio volume per channel, mute when unfocused, and a toggle for toast notifications.

---

## 9. Maybe Later (ideas parked for future decisions)
- **Track traffic:** at launch, trains run independently (no collisions, no signals, trains pass through each other). Options to revisit later:
  - **Station queuing:** trains run freely but wait if a platform is busy. Light extra logic, small strategy layer.
  - **Signals & blocks:** real track occupancy and signals. Much more work; turns routing into a Dispatch-style puzzle.
- **World map & more regions:** the 3-state zoom (close-up → region → global), Regions 2+ and biome-locked locomotives.
- **Endgame:** prestige reset vs. no prestige with content updates/DLC regions. Decide in P9.
