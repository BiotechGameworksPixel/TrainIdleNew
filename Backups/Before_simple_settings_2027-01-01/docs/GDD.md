# Train Idle – Game Design Document (GDD)

## 1. High Concept & Platform
- **Genre:** PC / Steam Bottom-of-Screen Desktop Widget Idle & Management Game (with *Dredge*-inspired cargo/resource management and *Dispatch*-inspired route/fleet management).
- **Core Fantasy:** You play the conductor and manager of a growing railway network. You start with a single starter train (1 Locomotive, 1 Passenger Wagon, 1 Cargo Wagon) and expand into managing multiple trains, upgrading each independently, maintaining their condition, delivering goods, transporting passengers, and developing towns and regions.
- **Desktop Widget Format:**
  - Sits along the bottom strip of the player's Windows desktop (`WS_POPUP`, `WS_EX_TOPMOST`, DWM alpha click-through above the widget) so trains chug along the bottom of the screen while the player works or plays other games.
  - Press `F11` (or use Settings ▸ Window) to switch between the transparent desktop widget and a normal window with a full sky.

---

## 2. Core Gameplay Loop
1. **Acquire & Route:** Start with the first train (`1 Locomotive + 1 Passenger Wagon + 1 Cargo Wagon`). Set a route between stations (`Ping-Pong A ↔ B ↔ C` or `Loop A → B → C → A`). A train that gets a new route finishes its trip, then drives empty to the new first stop and starts there.
2. **Travel & Events:** While travelling, the train accelerates, cruises, and brakes along track segments. The player can resolve 2-choice travel encounters—or leave the game idling (an event that isn't answered within 60 s takes Choice B by itself). Events only come up while the game is open; while it is closed the trains still collect salvage. Bigger choices for the whole railway are the **decisions** (section 7).
3. **Dock & Earn:** At each station the train stops, passengers get off and freight is unloaded, then the next ones get on. That takes a while (about 23 s with the first train, see section 5, Stops and the horn); the **horn** makes it five times faster, and halves a rest at the end of the line. At each stop:
   - **Passengers** disembark and pay by seats, distance and comfort, weighed by what the town wants (section 6, Town traits), its Town Development, busy towns and the station bonus.
   - **Deliveries** unload for money (`+25%` bonus if matching the station's `Demands`; how carefully the wagons carry it counts too, see Town traits) and build up **Town Development** and **Region Welfare**.
   - **Universal Storage** becomes accessible while docked so the player can store gathered upgrade materials (`Scrap Steel`, `Brass Gears`) and free up cargo weight for new station deliveries.
4. **Upgrade, Maintain & Expand:** Spend money and stored materials to upgrade locomotives/wagons, buy new wagons, end rests early or buy a Check-Up, complete contracts, raise Region Welfare (Railroad Level), and unlock new regions and locomotive sets.

---

## 3. UI & Map States
The widget sits along the bottom of the desktop, left to right:
1. **Left rail:** Contracts (the star; a red exclamation mark for claimable contracts / events), Shop (wagons for the selected train, locomotives that start new lines), Profile (the conductor's cap: money, all your train lines, Manager level, region), Settings. Small buttons above it hide the widget, lock it and keep it on top.
2. **Bottom train strip:** the current train with parallax, stations, day and night and weather.
   - **Towns:** open country between stations. A town comes into the picture from the side as the train gets near, and leaves on the other side after it. Houses are always solid: they never fade, appear or vanish in view (a level gained while the town is in view shows on the next visit). A new town (Lv.0) is a few houses at its station; every town level adds houses and spreads them further out, until a Lv.10 town fills the whole strip. Stations carry no name sign (names are on the map).
   - **Day, night and weather:** a day takes 30 minutes (or follows the PC's clock with the real moon), with golden hour, full moon and 8 moon phases. It can also stay at day, golden hour or night, or be off. Weather is clear, fair, cloudy, windy, rain, storm, snow (more in real winter and cold regions) and fog. Only for the eye, it never changes income. Can be calmed or switched off in Settings ▸ Look. At night the lit windows live *(2026-12-30)*: now and then one dims for a while, a house light goes out, someone passes a window of a house or station, or walks through a passenger wagon from window to window. Every window has its own timing; Reduce motion keeps them still.
   - **Sky:** fills the strip between the button columns, up to just under their top. The player can make it higher, up to the top of the windows (Settings ▸ Look ▸ Sky height, normal 10%). On the desktop, clicks go through the high part of the sky to what lies behind it.
   - **Camera:** the mouse wheel over the strip zooms the scene; sun and moon keep their place on the screen. Dragging looks around, and everything shifts by its distance, clouds, balloons and birds too. A click on the train opens the Fleet manager.
3. **Right rail:** **Map** (the big map, where routes are planned and towns opened), **Fleet manager** (everything about the line on the strip; a red exclamation mark when a line needs attention), **Inventory** (cargo hold + Universal Storage), **Research** (the tech tree window, see §4.5). A click on the train or T opens the Fleet manager too.
4. **Console:** drives the selected train. From the top: the **horn** button, the levers with their round buttons, the wear, the speed. The knob under the round buttons = wear ("Worn 43%"; while a lever is moved it shows the speed or brake instead), left lever = brake, right lever = speed (section 5), each with a small button that puts it back. The horn button has only its picture, no word. The screen at the bottom is the **speed meter** *(2026-12-30, bigger since 2027-01-01)*: how fast the train is going right now, in large digits with **km/h** beside them, without decimals. It follows the levers and the wear, and is 0 while the train stands. The corner map doesn't have it.
5. **Map device:** +/− zoom; a click on a station opens the big Map window, and so do the Map button on the right rail and M. The money tab on top and the map icon on the screen are gone *(2027-01-01)*: the money is in the Profile. It follows the selected train. Below it are the **line arrows and a plate** with the name of the line (or of the town under the mouse). The arrow at its edge puts the map away, and the train strip gets wider.
   - **Corner map** *(2026-12-29)*: the small button on the map's upper rim leaves only the map device in a corner of the screen, for when the full widget is too much. A hood over the map shows the wear slider; the map and the line arrows stay. Rails, levers, horn and train strip are away, the trains keep working. The same button brings everything back. Right or left corner: Settings ▸ Window.
   - **Zoom** is smooth, from the whole world (Pine Valley with its open towns and their neighbours, and the later regions under a haze, named but without stations) to twice the map's own size. The wheel zooms, dragging moves the map, and after a while it goes back to the train. One more + at the closest shows the train's name, status and money per minute.

**Windows** open above the strip: Map, Fleet manager, Inventory, Shop, Research, Contracts, Profile, Settings, and Welcome back. Each has its own size *(2026-12-30)*: Profile (three tabs) and Contracts are narrow with one column, the Shop and the Map are wide, Research is the widest. The height follows what is inside, up to a limit; longer lists scroll. When a window changes its height, its title stays where it is. Each also stands on its own board *(2026-12-31)*: Profile green with brass, Shop under a striped awning, Contracts cork, Settings steel, Inventory a crate, Fleet manager locomotive red with a gold line, Map parchment, Research blueprint blue. Welcome back keeps the plain one. In the Settings, the open tab is the one with the lighter inside. They can be dragged by their header, snap to each other and remember their place. Several can be open at once, or one at a time, as set in Settings ▸ Panels. Esc closes the top one. The small **i** button starts a tour of the window: a frame goes around one button or number at a time, and a small plate beside it says what it is for. Prev and Next go through the steps, the X or Esc ends it. The window works as usual meanwhile and trains keep running. The tour changes tabs and scrolls lists by itself; when something isn't there yet for a new player, it points at the place where it will be. Holding the mouse on something shows a tooltip.

**What windows say** *(2026-12-31)*: as little as possible. **Money per minute** is the main number, and a window shows only what helps to decide something. Where a number comes from is in the tooltip. What the player can see anyway (a status, a done requirement, an obvious setting) isn't written, and a wagon has no description: its seats or cargo, one word (Comfort, Crowds, Careful, Bulk) and its effect say it all. Sums from 10 up have no cents.

**Stat boxes** *(2026-12-31)*: stats that belong together stand in one cream box, one stat per line, so they differ from normal text. In the Shop, what a locomotive or wagon can do (speed, wagons, seats, cargo, quality, what a special wagon does) stands in a greenish box, and what it changes and takes in the cream one *(2027-01-01)*. "Takes" and "Pays" stand in front of the box as plain brown-red text, and the box holds only the materials, money and XP; in the narrow Research column the word stands above the box. The text has a colour. Green: money coming in and bonuses. Red: losses, drawbacks, and what you have of a material you are short of. Scrap Steel is blue-gray and Brass Gears are bronze in every window, XP is a brighter blue. Blue: speed. Plum: seats, cargo and wagon slots. Brown: costs. Dark: one-word qualities, counts and times. Names (except those materials), status texts, tooltips and messages have no box. A small picture stands in front of every amount of Scrap Steel and Brass Gears in all windows: a scrap piece, a gear *(2027-01-01)*. Money has none, its $ is enough. The upgrades in the Research column show only the picture and the number of the materials, because the names don't fit there. Messages and tooltips have no pictures.

**Big Map window**: the map, and on its narrow right side what one run of the line's route brings (there and back, or once around the loop): **time per run**, **money per run** and **efficiency** (money per minute, stops and rests included). The route itself is outlined on the map. Holding the mouse on a town shows its card with what it wants. Clicking a locked neighbour opens it for its price.

**Route window** *(2026-12-31, beside the map)*: opens with **New route**, a click on a town, or **Edit route** (starts with the stops the line has). Click the towns on the map in the order the train should visit them; towns on the way are filled in along the shortest track, greyed out: the train drives through them *(2026-12-30)*. Clicking a grey town in the list makes it a stop, clicking it again undoes that; the ends of the line always stop. The same goes for the way back of a loop. Choose Ping-Pong or Loop, then Apply, Clear or Cancel; closing the window cancels too. Meanwhile the map's side shows the numbers of the plan and how much more or less that is than now.

**Keys** (can be changed, game in front): M Map, F or T Fleet manager, I Inventory, B Shop, R Research, Q Contracts, P Profile, O Settings, H horn. Fixed: F11 widget / window. From any app: Ctrl+Alt+W show / hide, Ctrl+Alt+C corner map, Ctrl+Alt+L lock, Ctrl+Alt+T always on top.

Every visual comes from a named sprite slot in `UiTheme`, so art can be swapped without code.

---

## 4. Trains & Wagons

### 4.1 Locomotive
- Determines base speed, acceleration, wagon slot capacity, **Condition Floor** (see §5), and biome compatibility (e.g., cold/hot regions require specific locomotives).
- **Research (see §4.5):** every locomotive and wagon model is a box in the HOI4-style Research window. Researching it unlocks crafting; its own upgrades (e.g. Express Valves vs Sturdy Boiler vs Heavy Coupling) live inside the box.
- **New locomotive = new train line:** crafting a locomotive starts its own train, with no wagons and no route yet. Running several lines is a core part of the game; it keeps later, slower tiers busy.
- **Shop window:** one tab per kind of thing (Locomotives, Passenger, Cargo, Special). Each model is a card with its picture, its tier in bold (Tier 0 dark, 1 green, 2 blue, 3 purple, 4 rust orange), room (seats, cargo or wagons) and one word on what it is good at, what it changes in money per minute or why it can't be bought yet, the materials it takes, and a yellow buy button with the price. The tooltip says what a locomotive is good at and what a swap does. Models that can be researched next show a blue Research button.
- **Button colours:** yellow costs money (wagons, locomotives, level upgrades, research, finishing a rest, a Check-Up), and is grey while it can't be paid or something is missing. Orange is a window's main action, green claims, blue opens another place, red sells, cancels or resets. The light one with an eye shows a line's train on the strip (Profile).
- **Swap & retire:** a newer locomotive can be *swapped* in front of an existing line (Shop ▸ Swap): the new one takes over **67% of the old one's level** (rounded down, up to its own cap), the route and every wagon that still fits are kept. The old locomotive and the wagons that don't fit go to the Inventory (2027-01-01, before that they were sold). A whole line can also be *retired* (Fleet manager) for 50% of everything invested.
- **Slots per category:** each locomotive has passenger slots and cargo slots (e.g. Red Tank 3 + 1, Iron Mare 3 + 2).
- **26 locomotives in five tiers:** Tier 0 Red Tank Engine, Endurance Switcher; Tier 1 Iron Mare, Iron Ox, Iron Comet, Iron Terrier; Tier 2 Steel Duke, Steel Titan, Steel Arrow, Steel Pacer, Steel Sprinter, Steel Terrier, Steel Grandee; Tier 3 Diesel Workhorse, Diesel Mule, Diesel Bullet, Diesel Ranger, Eco Shunter, Diesel Grandee; Tier 4 Electric Express, Electric Freighter, Metro Sprinter, Solar Runner, Electric Voyager, Electric Terrier, Electric Grandee.
- **Tier rule:** a locomotive can pull wagons of its own tier or older (older wagons stay capped at their old set limit), never newer. So the new tier's locomotive must come first.
- **Crafting & Sets:**
  - Crafted and upgraded with money and materials (`Scrap Steel`, `Brass Gears`). To build a locomotive, its model must be researched, a train line must be free, and the region needs enough **Welfare**: level 1 for Tier 1, 2 for Tier 2, 3 for Tier 3, 4 for Tier 4. It doesn't matter in which town.
  - **Material costs:** upgrade levels 1–2 cost money only (easy start). From **Lv.3 upward**, every locomotive and wagon upgrade also costs materials (12% more per level), and **all crafting** (new wagons and locomotives) costs materials. This gives passive salvage, events and Universal Storage a purpose from the first session.
  - **Locomotive Sets & Upgrade Wall:** Upgrading all parts in a set hits the set's level cap (`Set Upgrade Wall`): **Lv.6, 8, 10, 12 and 14** for Tiers 0 to 4 (Steel Pacer 12). Crafting the next set's locomotive unlocks the next tier of wagons.
- **What a level gives:** a locomotive level +10% speed, a wagon level +12% capacity. Each level costs 22–28% more money than the one before.
- **Prices (2026-12-29):** the standard locomotive and coach of each tier. The other models of a tier are in the same range, up to about twice as much for special wagons. All values are in `docs/BALANCE_CHANGES_2026-12-29.md`.

  | Tier | Locomotive | Build | First level | Coach | Build | First level | Seats |
  |---|---|---|---|---|---|---|---|
  | 0 | Red Tank Engine | $450 | $140 | Passenger Coach | $120 | $84 | 14 |
  | 1 | Iron Mare | $2.5K | $520 | Iron Coach | $1.82K | $210 | 22 |
  | 2 | Steel Duke | $180K | $9K | Steel Commuter | $27K | $3.05K | 38 |
  | 3 | Diesel Workhorse | $1.5M | $75K | Diesel-Era Coach | $262K | $29.5K | 72 |
  | 4 | Metro Sprinter | $14M | $1.12M | Electric Commuter | $2.45M | $440K | 288 |

- **Locomotive Types (`LocomotiveRole`):**
  - *(2026-12-29)* A type earns about as much as the all-rounder (Standard) of its tier on an ordinary line and clearly more on the line it is made for. A leg is the track between two stops.
  - **Heavy Hauler:** Four to nine cargo wagons, one or two passenger wagons, slow. For towns that want bulk loads.
  - **Express:** About twice as fast as a Standard, but few wagons, more wear and a low Condition Floor. Refuses flatbeds, fullbacks, combis and tankers.
  - **Long Runner:** +45% speed on legs of 8000 and more, -15% on legs up to 5000, in between a blend. Rests little.
  - **Rapid Transit:** +35% speed on legs up to 5000 (nothing extra from 8000), strong acceleration, stops 70% shorter.
  - **Self Sustaining:** Wears much less (`-60%`; Solar Runner `-75%`), high Condition Floor, -20% cargo and few cargo wagons.
  - **Shortstack:** +80% room in Short wagons (tankers, vaults, careful vans).
  - **Fullride:** Only one cargo wagon, but the only type that pulls Long wagons.
- **Sub-types** (one of two, researched in a locomotive's box from Tier 2): **Comfort Rider** pays +40% on the Luxury wagons' share of the fares. **Eco Loco** makes the model 40% cheaper to build and to upgrade, without any other bonus. Trade-in money follows the lower price.

### 4.2 Passenger Wagons
- **Primary Purpose:** Generate money.
- **Comfort vs. Capacity Split:** Standard coaches prioritize extra passenger count with lower comfort; Luxury parlors prioritize high comfort/luxury with fewer seats. Each town favours one or the other (section 6, Town traits).
- **Passenger Wagon Types:**
  - **Coach:** The plain one: most seats, ordinary comfort.
  - **Sleeper:** Its seats earn +40–55% on legs of 7000, and more in step with the length (twice as long = twice the bonus); nothing on shorter legs (Pine Valley: Millbrook ↔ Cedar Falls / Oakridge, Goldenfield ↔ Oakridge, Northgate ↔ Highmoor, Thornbury ↔ Stillwater, Willow Bend ↔ Copperton, Watchtower ↔ Summit). Tiers 1 to 3, and long ones at Tiers 2 and 4.
  - **Dining Salon:** Few seats, and levels don't add any; they raise the bonus instead: +40–45% on every fare of the train at Lv.0. Each further salon on the same train adds half as much as the one before (100%, 50%, 25%; the best one counts fully), so one or two are enough. Worth its slot from about three other passenger wagons on.
  - **Luxury (Parlors):** High comfort, and up to about +20% more on a line of luxurious towns: the bonus × the average comfort pay of all stations of the line above an ordinary town. One rough town on the line spoils it.
  - **Max Capacity (Double-Deckers, Tiers 1 to 4):** More seats than a coach but cramped (comfort 0.53–0.57). The seats earn up to +110%, the fuller the train. How full it is comes from the town where people get on: its passenger demand, up to half more where it leans to Crowds, less when many of your lines share the town.
  - **Tourist:** Its seats earn +70–120% on scenic legs, the only scenic bonus. Scenic tracks: Lakeside ↔ Watchtower, Watchtower ↔ Summit, Highmoor ↔ Summit, Rosewater ↔ Summit and Northgate ↔ Highmoor (Picnic Coach at Tier 1, Observation Car, Panorama Dome, Skyline Tourist).
  - Effects grow a little with each wagon level. Seat effects count for the wagon's share of the train's seats, so mixing changes the result.

- **Length:** tankers, vaults and careful vans are **Short** (they suit a Shortstack). Steel Grand Sleeper, Grand Saloon and Starlight Sleeper are **Long**: about 1.7 times the room of the normal model, and only a Fullride pulls them. All others are Standard.

### 4.3 Cargo Wagons
- **Primary Purpose:** Build Town Development & Region Welfare to unlock new routes/regions, while providing steady base delivery income.
- **Shared Weight Capacity:** Cargo max weight is shared between:
  - **Special Resources (`UpgradeMaterial`):** Upgrade and crafting materials (`Scrap Steel`, `Brass Gears`) gathered by running trains (passive salvage) and from quests. They go straight to Universal Storage.
  - **Deliveries (`Delivery`):** Commercial freight (`General Crates`, `Resin Lumber`) automatically restocked to fill remaining normal capacity when docked at a station.
- **Overloading (`+5–10%` Buffer & Jettison):**
  - While docked, the train auto-loads deliveries up to `100%` normal capacity.
  - Nothing is picked up on the way any more, and loading from storage (Load 1) never goes past `100%`. A train is only overloaded when it loses room, for example by selling a wagon.
- **Care:** every cargo wagon has a Care value. It counts in towns that want careful handling and hardly in towns that want bulk (section 6, Town traits).
- **Cargo Wagon Types:**
  - **Heavy Flatbed:** Higher weight capacity, each one slows the train 5%.
  - **Liquid Tanker:** Its cargo grows towns +100–160% faster (Water Tanker at Tier 1, Oil, Chemical).
  - **Careful Van:** Carries less, but with high Care, for towns with delicate freight (Padded Van at Tier 1, Insulated, Climate, Air-Ride).
  - **Vault:** Its cargo earns +6–7% per town level of the destination, so it shines in developed regions.
  - **Fullback (Tiers 1 to 4):** 80% of a boxcar's room, but half as much again (1.2 boxcars) while everything in the hold is one kind of goods. Materials left in the hold or a Versatile's second goods take the extra room away. Rough handling (Care 0.7).
  - **Versatile (Combis, Tiers 1 and 3):** Loads 30% over its capacity and slows the train 5% each. Where a town supplies two kinds of goods it carries both: its own room takes what the next town pays most for, the overload takes the other. Everything else on the train loads the town's first goods.

### 4.4 Special Wagons
- **Primary Purpose:** Buff specific gameplay systems.
- **Special Wagon Types:**
  - **Caboose (Brake Van, Tier 0):** +50% Conductor XP per trip and a little less wear. Uses any free slot (passenger or cargo).
  - **Crafting Wagon (Tinker Wagon T1, Workshop Car T3):** while the train travels, turns Scrap Steel from Universal Storage into Brass Gears (every 2500 distance; faster with levels): 3 steel into 1 gear in the Tinker Wagon, 2 into 2 in the Workshop Car. It only uses spare steel: it works while Universal Storage holds more Scrap Steel than Brass Gears and waits otherwise, so it never eats the steel the next tier needs.
- **Builds (Pine Valley, Tier 1):** Luxury parlors for mid legs, Tourist coaches for the Lakeside ↔ Watchtower scenic line, Sleepers for the long Millbrook lines, Commuter coaches for Oakridge ↔ Ironvale, and a Water Tanker freight train that earns less but grows towns fastest.

---

### 4.5 Research (tech tree)
- **Window:** Research button on the right rail. Tabs along the top: **Locomotives**, **Passenger Wagons**, **Cargo Wagons**, **Builds** (below). Special wagons sit on the tab of the wagon type they serve (Dining Car → Passenger, Workshop Car → Cargo).
- **Layout (like HOI4):** rows are tiers (Rusty Steam, Iron Works, Steel Age, Diesel, Electric), columns are lanes (Standard / Express / Heavy Hauler / Long Runner / Rapid Transit / Self Sustaining / Shortstack / Fullride; Coach / Max Capacity / Parlor / Sleeper / Dining / Tourist; Boxcar / Flatbed / Fullback / Versatile / Careful / Tanker / Vault / Crafting / Crew). Lines connect prerequisites (solid = required, dotted = one of). **Eras** (Diesel, Electric) are framed blocks that need their **gate milestone** first; wagon tabs use the Locomotives milestone.
- **Zoom:** mouse wheel towards the pointer or + and − on the board, on every tab; drag to move. Zoomed far out the boxes show only their picture, and holding the mouse on one says its name and price.
- **A box = a model.** Researching it lets you craft it in the Shop. It costs money + materials and **time** (now 8–13 min per model in Tier 1, 20–28 min in Tier 2, 48–60 min in Tier 3, 1.2–1.8 h in Tier 4); projects run in **research slots** (1 at the start, a 2nd with Rail Telegraph, a 3rd with Diesel Engines, more at Manager Lv.11 and 15) and keep running offline. One more project can wait in line. From Tier 1 on, models and upgrades cost steel and gears too (the Iron Mare only steel).
  - **Know-how (2026-12-31):** a new tier takes up to 5 times as long at first. Every model or upgrade researched in the current tier makes it quicker, back to normal at 4 (Tier 1) or 8 (Tier 2). Models below the best researched locomotive's tier take only 40% of their time, so changing the build catches up. Researching a tier above your best Railroad Level takes longer.
- **Unlock conditions:** prerequisites, "one of" prerequisites, exclusive choices, and requirements: the rank of a build path, welfare level, railroad level, finished contract, another tab's box, owning N of a model, a model at level N, N train lines, lifetime earnings, an upgrade researched. Boxes can be visible, a "???" silhouette, or hidden until reachable.
- **Upgrades inside a box:** ranked upgrades for that model (they apply to every copy), with exclusive lines and level requirements.
- **Milestones:** boxes without a model that open eras and give rewards (+research slot, +train line). Now: Rail Telegraph (Tier 1, +1 research slot), Diesel Engines (opens Tier 3, +1 research slot), Electrification (opens Tier 4, +1 train line).
- **Builds:** the fourth tab is the player's direction, like a class in an RPG (full design: [BUILDS.md](BUILDS.md)). Four paths with five ranks each: **Freight Baron, City Lines, Grand Tour, Special Carrier** (id `valley`, called Valley Builder until 2026-12-31). A rank costs one **build point**, no money and no time. Points come with Iron Mare (1), Steel Duke (1), Diesel Engines (1) and Electrification (2): 5 points for 20 ranks.
  - A path's specialist models need its rank: Tier 2 rank 1, Tier 3 rank 2, Tier 4 rank 3. Tier 1 is free to try. Standard locomotives, boxcars, coaches and special wagons are open to everyone. Tier 4 has no Standard locomotive, so one path at rank 3 leads there.
  - Every rank changes the whole railway: better pay or trains for the path's own types, and in ranks 1, 3 and 5 a loss elsewhere.
  - **Changing the build:** all points back for a price in minutes of the railway's income (`GameBalance.buildResetMinutes`). Researched models stay.
  - **No build has a full set (2026-12-31):** some of its models come a tier late, so old wagons stay behind new locomotives. A build's locomotives earn 30 to 80% more with the build's own kinds of wagon, old ones included.
  - **Special Carrier:** liquids, valuables and fragile goods for a few towns, paid best on long trips without a stop.
- **Wagon specialisation:** the last choice in most wagon boxes is **Town Specialist** (+25% on what towns add for their standing orders) or a general bonus (more room, or more comfort).
- **Obsolete:** a newer model can retire an old one from crafting; running trains keep going.
- **Per model:** level cap (from its set, or its own override) and which wagon kinds a locomotive can pull (the Express ones refuse flatbeds, fullbacks, combis and tankers; the Metro Sprinter pulls only standard, coach and Max Capacity wagons; Long wagons need a Fullride).

### 4.6 Planned: one train at a time, steps and shared upgrades (Sarp, 2027-01-01)

> **NOT in the game.** Nobody builds this until Sarp says so. Until then sections 4.1 to 4.5 and 6 describe the game as it is. Anyone who adds a locomotive, a wagon, an upgrade or a train line should know where it is heading. Calculated so far, never played: `docs/plans/tier_climb/`.

**What Sarp wants**
- The player moves up bit by bit. The first new train of a tier is the hardest, the next ones are easier, the last ones much easier.
- Income over time looks like stairs: a steep climb while the trains change one by one, then a slow road until the next tier opens.
- "Should I take my next locomotive to the new tier, or let the wagons catch up?" is a real choice.
- Few train lines, each one a big step. Not 4 at the beginning and not 20 at the end.
- Every tier has rows of its own (for example three), so a tier change isn't sharp.
- Upgrades carry over from row to row, like a technology for that tier's trains. Every column and every tier has its own, and some are shared by several columns.

**Proposed rules (ours; Sarp said on 2027-01-01 that 5 train lines are okay for now, the rest isn't confirmed)**
- **Steps I, II, III:** every column has three steps in Tiers 1 to 4. Step I is the big jump (locomotive x1.5, wagons x1.28), II and III are smaller (locomotive x1.15, wagons x1.2 each). Step II needs a train on step I, step III one on step II.
- **Series price:** the 1st, 2nd, 3rd, 4th and 5th locomotive of the same tier and step cost 100%, 60%, 40%, 30% and 25%. Any column counts. Wagons of a step follow the same row of prices, counted by train.
- **Next tier:** its milestone needs step III and costs about 27, 72 and 168 minutes of the whole railway's income for Tiers 2, 3 and 4.
- **Train lines:** 1 in Tier 0, then one more per tier: 5 in all. It comes with step II of its tier. Today's lines from Manager levels and from Electrification go away. What happens to older saves with more lines is open.
- **Workshop (our idea):** it builds one locomotive at a time, also while the game is closed. The first one of a tier takes 1.5, 4.5, 9 and 12 minutes (Tiers 1 to 4), the next ones less, by the series price's percentages. Wagons are instant. Without it, a night away pays for a whole tier and up to 9 locomotives (steps I to III) are bought in the first 15 minutes, with it at most 3.
- **Steel and gears:** five lines bring in half as much as ten. A tier should take about half of what its trains bring: 13, 54, 134 and 210 pieces for a tier's first locomotive, close to today's prices. At 70% the builds wait, because each one mostly uses one of the two.
- **Builds differ in what grows:** City Lines gets more from locomotive steps (x1.25 on the growth, in logarithms) and less from wagons (x0.85), Freight Baron more from wagons (x1.3) and less from locomotives (x0.85), Grand Tour more from upgrades (x1.32), and the Special Carrier earns most with its first trains (130%, 110%, 95%, 85%, 80%). So each has its own best buying order.
- **Each build leads once:** about 25% above the average in its tier (City 1, Freight 2, Special Carrier 3, Grand Tour 4, there about 30%), about 10% below in most others. Compared with the 2026-12-31 playtests that means:

  | Pay compared with now | Tier 1 | Tier 2 | Tier 3 | Tier 4 |
  |---|---|---|---|---|
  | City Lines | -19% | -8% | +0% | +28% |
  | Freight Baron | +12% | -5% | -19% | +20% |
  | Special Carrier | +6% | -8% | +15% | -31% |
  | Grand Tour | +17% | +29% | +3% | +4% |

**Shared upgrades**
- An upgrade belongs to a tier, not to a model. Researched once, it counts for steps I, II and III of every column that has it, on all trains. It doesn't carry over to the next tier.
- Each column has four per tier: one for the **whole tier**, **two shared** with other columns, and **one of its own**. Starting values: +3%, +5%, +8% and +14% income. The first two come during the climb, the others on the quiet road to the next tier, so income still rises a little there. The real effects (speed, pay, wear) still have to be chosen.
- The names below are suggestions.

  | Column | Whole tier | Strong Couplings | Light Rods | Big Tender | Smooth Springs | Quick Doors | Its own |
  |---|---|---|---|---|---|---|---|
  | Standard | x | x | x | | | | x |
  | Heavy Hauler | x | x | | x | | | x |
  | Express | x | | x | | x | | x |
  | Rapid Transit | x | | x | | | x | x |
  | Long Runner | x | | | x | x | | x |
  | Fullride | x | x | | | x | | x |
  | Shortstack | x | x | | | | x | x |
  | Self Sustaining | x | | | x | | x | x |

- The two main columns of every build share an upgrade: City Lines (Express, Rapid Transit), Freight Baron (Standard, Heavy Hauler), Grand Tour (Long Runner, Fullride), Special Carrier (Shortstack, Self Sustaining). Two columns then need 6 upgrades. Today two Tier 2 models have up to 12.
- Wagon columns get the same system (names are suggestions too). Every wagon column of a build shares an upgrade with another one of that build. All columns of a build need 12 to 14 upgrades per tier, locomotives and wagons together, instead of 16 to 24.

  | Column | Whole tier | Wide Doors | Soft Seats | Light Bodies | Fine Fittings | Quiet Ride | Heavy Axles | Strong Straps | Its own |
  |---|---|---|---|---|---|---|---|---|---|
  | Coach | x | x | x |  |  |  |  |  | x |
  | Max Capacity | x | x |  | x |  |  |  |  | x |
  | Luxury | x |  | x |  | x |  |  |  | x |
  | Sleeper | x |  | x |  |  | x |  |  | x |
  | Dining | x |  |  |  | x | x |  |  | x |
  | Tourist | x |  | x |  | x |  |  |  | x |
  | Boxcar | x | x |  |  |  |  | x |  | x |
  | Flatbed | x |  |  |  |  |  | x | x | x |
  | Fullback | x |  |  | x |  |  | x |  | x |
  | Versatile | x |  |  | x |  |  |  | x | x |
  | Careful Van | x |  |  |  |  | x |  | x | x |
  | Tanker | x |  |  |  |  |  | x | x | x |
  | Vault | x | x |  |  |  |  |  | x | x |

- They replace today's upgrades inside each box. Ids of researched upgrades are in saves, so old ones need a translation. New enum values only at the end.

**Ideas from the fun research (ours, 2027-01-01; Sarp hasn't decided on any of them)**
- Why: the plan has up to 82 minutes with nothing new at the end of Tier 3, 34 of its 94 income jumps are under 5%, and the order of buying hardly changes anything (about 10 minutes in 10 hours).
- Calculated together (`python fun.py` in `docs/plans/tier_climb/`), the tier times stay:
  1. **Fleet goals:** +15% for the whole railway when all trains are on step I of a tier, +10% when all are on step III. Not more, or going ahead early is punished.
  2. **Road to the next tier in three projects** beside the research, the first two give +10% each.
  3. **Six upgrades per tier, not eight:** three for locomotives, three for wagons (+6%, +10%, +14%).
- Not calculated: the last upgrade of a set is a choice of one of two; one new thing to do per tier (Tier 3: lines that meet in a town feed each other, Tier 4: a grand project per build); a long job for the night with a choice at Welcome back; a train book to fill in.
- Left out on purpose: a reset that starts over, more currencies, rewards that expire, random loot.

**Open:** pictures for steps II and III (or the same picture with a mark), what happens to locomotive and wagon levels, older saves, and a real playtest of all these numbers.

## 5. Maintenance & Wear
- Trains lose **Condition** per kilometer travelled, scaled by wagon count and locomotive role.
- **Wear alone never stops a train** (only driving at full speed for too long does, see Driving by hand). Wear slows it down, and at the end of the line it rests (below):
  - Every **1% of condition lost = 0.5% slower** (100% condition = full speed, 80% = 10% slower, 60% = 20% slower).
  - Condition can't drop below the locomotive's **Condition Floor** stat (between **40% and 60%** depending on the locomotive; research can change it). At the floor the train keeps running at its slowest speed (30% slower at a 40% floor, 20% slower at a 60% floor).
  - Sturdy locomotives (e.g. Self Sustaining) get a high floor; fast or fragile ones (e.g. Express) get a low floor.
  - In later tiers, where trips take tens of minutes, a worn train visibly costs time on every delivery and adds latency to the whole line. That makes maintenance a choice about efficiency, not a chore.
- **Resting at the end of the line** *(decided 2026-12-25)*: at the ends of its line (both ends of a Ping-Pong, the first stop of a Loop) a worn train docks and rests until it is at `100%` again. Twice as worn = four times as long, so a long line rests longer but not more often. Every locomotive has its own **Rest Minutes** (the time for one worn down to 40%): long runners and self-sustaining ones rest briefly, express ones long. On 2027-01-01 all of them were cut to 70%, which makes up for the Auto-Repair that was taken out, so lines earn about the same.
  - **Resting is free, it only costs time.** Paying ends a rest at once, for 80% of what the train would earn in that time.
  - **Check-Up:** no repair; for 30 min of driving the train is 12% faster and wears half as fast. Costs 5 min of the line's income.
- **Driving by hand** *(decided 2026-12-28; replaces "trains never break down")*: two levers on the console, for the selected line.
  - **Speed** (right, kept per line): middle = normal, up to 150%, down to 50%. Wear per distance = speed^1.5, so 150% wears 1.8 times as fast and rests grow with the square of that. Short lines earn more a bit faster, long lines are best at normal speed.
  - **Too fast:** above 125% the engine heats up. After 15 min of driving at 150% (longer if slower) the train **breaks down**: passengers and freight are lost, it stands for a minute, drives back empty to the first station of its line and rests there, worn out. There is a warning at 70% heat. Afterwards the lever is back in the middle, so an unattended train loses this once, not all night.
  - **Too slow:** below 75%, after 2 min of patience and fully after 12 min: 40% fewer passengers who pay 30% less, ordinary freight -10%, **delicate freight goes bad (-90%)**. Delicate = freight for towns that want careful handling (now Watchtower Pass, Highmoor, Summit Lodge, Stillwater, Rosewater Spa and Amberley).
  - **Brake** (left): up to 75% slower, never a full stop. For looking at the scenery and taking pictures; it isn't saved and lets go when another line is chosen.
- **Stops and the horn** *(decided 2026-12-29)*: a train carries people and goods, so it stops at every station of its line to drop them off and take on more.
  - **How long:** 8 s for doors and signals + 10 s + 2 s per passenger wagon + 3 s per cargo wagon, for a train at speed 14. Faster trains also load faster (twice as fast = half the time, except the 8 s), so a stop stays the same share of a trip in every tier. Unloading comes first (45%), then loading. A train going empty to a new line only stops 8 s.
  - **Nobody has to do anything:** the train loads and leaves by itself, live and offline. Fares were raised by 4% to make up for the longer stops, so an unattended line earns what it did before.
  - **The horn** (button on the console, or H; for the selected line): the rest of the stop goes **5 times faster**. Once per stop. Blown up to 15 s before arriving it already counts for that stop. On the open track it is only a sound. Always blowing it at stops brings about 2-8% more than never; shortening every rest comes on top (about 8-12% on two mid-game lines that rest 15-22% of the time).
  - **At the end of the line it halves the rest that is left** *(2026-12-30)*, at once and once per rest (`GameBalance.hornRestCut`, 0.5). The train still gets to 100%, only faster, and paying to end the rest costs less in step. Resting runs at the same time as loading, so one click hurries both. Blown before arriving it only counts for the loading; the rest needs a click of its own.
  - **What you see and hear:** people and porters with crates in front of the train (they run after the horn), a plate "Unloading 17s" / "Loading 8s" / "All aboard! 2s", the horn button lit while it is useful (also during a rest it can still shorten), the shown rest time drops at the click, steam from the whistle, the birds fly off. Steam whistle for Tiers 0-2, diesel and electric horns after that.
- **Driving through** *(decided 2026-12-30)*: a town a line only passes through doesn't slow the train down. Nobody gets on or off, it pays nothing, gets no traffic and no freight, and doesn't count for the station bonus. The trip goes from stop to stop: it is paid for its whole length by what the next stop wants, so rules about long and short legs (Long Runner, Rapid Transit, night trains) look at that length. The scenic bonus counts for the share of the way on scenic tracks. The train can't turn round at a town it passes, and needs two stops at least. Lines from before this stop everywhere, as they did.
- **Busy towns** *(decided 2026-12-28)*: your lines share the traffic of the towns they visit. Every line brings 2 points of traffic, split into passengers and freight by its wagons and over its towns by how often it stops there. A town takes 1 point of each at full pay; above that, pay there is divided by 1 + 0.5 × the extra points. One line never crowds its own towns, long lines spread their traffic, and nothing waits or queues. The town card, the plan and the Fleet manager say how much is lost.
- **New station bonus:** deliveries to a newly opened station pay up to twice as much; the extra fades out over 3 hours.
- **Station bonus:** a line that stops at more stations pays more on every trip: 3 stations +21%, 4 +35%, 5 +44%, up to +60%. Together with resting this is the route puzzle: many stations, little wear, and no stops at towns that don't suit the train.

---

## 6. Regions, Welfare & Manager Progression
- **Region Welfare & Railroad Level:**
  - Delivering cargo increases the region's **Welfare Level**, which upgrades the **Railroad Level**.
  - The Railroad Level gates which locomotive tiers are allowed on that region's tracks (preventing players from skipping progression with an endgame train on undeveloped rails).
  - **Pine Valley needs** 100 / 700 / 5,000 / 100,000 / 1,800,000 delivered cargo for Welfare 1 to 5.
- **Manager (Conductor) Level** (Phase 6, `Data/ManagerLevels.asset`):
  - **XP from:** every paid trip, every delivery, contracts, research (models count more in later tiers), crafting a new train line, town level-ups and region Welfare level-ups. Works offline too. A Brake Van on the train adds to the XP of its trips.
  - **15 levels with titles** (Trainee Conductor → Railway Tycoon), at 0 / 40 / 110 / 220 / 450 / 900 / 1,600 / 2,600 / 4,000 / 6,000 / 9,000 / 13,000 / 18,000 / 24,000 / 40,000 XP. Each level has fixed rewards from one table: **+1 train line** (start with 1, 9 at the top; research adds one more), **+1 research slot**, **research speed** and money bonuses.
  - Research boxes can require a Manager level. Region expansion gating comes with the world map.
- **Fleet manager** (right rail, F, T or a click on the train) *(2026-12-31, replaces the Train window and the Train lines window)*: everything about the one line on the strip. It follows the line arrows.
  - **Name of the line** *(2027-01-01)*: the pencil beside it opens a field (up to 18 letters). Enter or a click elsewhere keeps the new name, Esc the old one, and an empty field brings "Train 2" back. Every text that mentions the line uses the name: Profile, console, map, Shop, Inventory and messages.
  - **Left, the line:** where the train is, money per minute and condition, then what the line needs ("Needs you", bold and red), and its **bonuses**: one sum for each thing that is better (green) or worse (red). The tooltip lists where they come from. Below that the rest (Finish, only while it rests) and Check-Up with its price; what it does comes up over the button. The texts stand on the window, without boxes *(2027-01-01)*.
  - **Bottom** *(2027-01-01)*: Retire in the middle, which asks "Are you sure?" before it sells the train, and Shop and Tech Tree at the right end.
  - **Right, the parts:** one box for the locomotive and one for each wagon: picture, level in the top right corner (dark at 0, blue once leveled up, gold at the highest level; the Inventory's spares use the same colours), speed or room, what the next level brings in money per minute and the materials it takes. Researched upgrades and bonuses for that kind of wagon are in the tooltip. Buttons: Up, a wrench (shows the model in the tech tree) and Take off for wagons, which puts the wagon in the Inventory.
- **Profile** (left rail), three tabs:
  - **Lines:** money, income, how many train lines are in use, and every train line with its income per minute and a red exclamation mark on its top right corner, like on an app's icon, when it needs the player *(2027-01-01)*. What is wrong stands in the Fleet manager under "Needs you": *no route*, *overloaded*, *materials in hold* (store them), *running hot* (breaks down soon), *too slow* (pays less), *broken down* (starts again by itself), and the hints *free wagon slot* and *line too long* (the train reaches its Condition Floor on the way). Every line has the same two buttons *(2027-01-01)*: Fleet opens it in the Fleet manager, and the light one with an eye shows its train on the strip (pressed in on the line that is showing). The button at the bottom starts a new line; without a free one the list says what brings the next.
  - **Manager:** level, XP and the rewards of the next three levels.
  - **Region:** Welfare, the freight it still needs, and bonuses of new stations.
  - Lines that need attention also get a pulsing red exclamation mark on the map, and one (no count) on the Fleet manager's rail button.
- **Contracts:** 23 goals with a reward; they also give Manager XP, and one opens a station. Claim them in the Contracts window, which shows nothing else. What a contract pays stands at the right end of its row, at most two lines high: money and XP, and beside them the materials as picture and number (the tooltip has their names). A finished one has its Claim! button there.
- **Inventory & Universal Storage:**
  - The Inventory window has two tabs. **Trains and Wagons** lists only spares: locomotives and wagons that are on no train. *Use* puts one on the train on the strip, and a locomotive that is replaced comes back here. *Sell* pays 50% of the build money, for a locomotive also of the levels paid for on it. A spare keeps its level and its wear, so switching is no free repair, and its levels count only once for a newer locomotive. A locomotive bought without a free train line goes here too, and the Shop starts a new line with a spare for free once there is one. Buttons filter the list (All, Locomotives, Passenger, Cargo, Special) and one sort button goes through Tier, Level and Name. The arrow button on its left turns the order around. **Materials** shows the train's cargo hold and Universal Storage.
  - Each train has its own onboard storage limited by its cargo wagons.
  - At station stops, the player can move excess upgrade materials into **Universal Storage** so they are safe and available for crafting/upgrades across all cities. **Auto-store** does it at every stop by itself.
- **Current scope:** the game launches development with **one region (Pine Valley)**. The world map and further regions come later (see §9).
- **Unlocks inside a region (2026-12-28):** the map shows open stations and the locked ones a track joins to them, nothing further away. A locked neighbour is **opened by clicking it on the big map and paying its price** (easy for now: $500 to $40K, by distance; `StationDef.openPrice`). Reaching a station's **Welfare Level** or claiming its **contract** opens it for free. A station that only a track with a higher **Railroad Level** leads to can't be bought yet. Locomotives need the Railroad Level and the right biome. The game announces each new station; older saves keep every station they already used.
- **Pine Valley today: 22 towns, 37 tracks.** Open at the start: Oakridge Depot, Lakeside Crossing, Millbrook Mill, Watchtower Pass. Next to them: Fernhill, Goldenfield, Willow Bend, Ironvale Quarry (or contract "Survey the Quarry Line"), Cedar Falls (or Welfare 1), Northgate, Copperton, Highmoor, Summit Lodge (or Welfare 2; the direct 18-min scenic track needs Rail Lv.2). Towns outside Lakeshore and the four starters need their sector first (below). Further out: Foxhollow, Maple Junction, Westport, Sunnyside, Stillwater, Eastbrook Market, Amberley, Thornbury, Rosewater Spa.
- **Sectors (2026-12-30):** Pine Valley has four, named and bordered on the map and named on every town card. Each leans to one build path, and each has towns of other kinds in it, so the towns a build wants lie in several sectors and a good line crosses them. There is no bonus for staying inside one. Lakeshore is open from the start. From the Steel Duke on the player opens the other three for money, in any order: $250K, $900K, $4M.

  | Sector | Leans to | Its towns | The odd ones out |
  |---|---|---|---|
  | Quarryside (southwest) | Freight Baron | Ironvale Quarry, Maple Junction, Westport | Goldenfield (liquids), Foxhollow (tourists) |
  | Lakeshore (northwest) | City Lines | Lakeside Crossing, Northgate, Thornbury, Fernhill | Oakridge Depot (freight), Stillwater (night trains) |
  | High Moors (northeast) | Grand Tour | Watchtower Pass, Summit Lodge, Rosewater Spa | Highmoor (fragile goods), Cedar Falls (mill workers) |
  | Southfields (southeast) | Special Carrier | Millbrook Mill, Willow Bend, Eastbrook Market | Copperton (freight), Sunnyside (commuters), Amberley (first class) |
- **Later regions on the map:** Frosthorn Range (north, cold), Redrock Mesa (east, hot), Greywall Highlands (south, mountain), Saltwind Coast (west). Names are placeholders.
- **Standing orders:** every town asks for one service, and from town level 2 for a second one: commuter trains, night trains (legs of 6000+), sightseeing, first class, bulk freight, mixed goods, liquids, valuables or fragile goods. It pays 22% extra (+1.5% per town level, times the service's own factor) on the part of the train's load that provides it. **Special freight** (liquids, valuables, fragile goods) is wanted by six towns only: Millbrook, Watchtower, Goldenfield, Highmoor, Willow Bend, Eastbrook. Its bonus grows with the trip from stop to stop, x1 up to 5000 and x4 from 12000, and a town has orders for about one such train; more share the bonus. Shown on the town card and in the route list. Numbers and wagon kinds: `Data/TownServices.asset`; what each town asks for: the Services list on its StationDef.
- **Town traits:** what a town wants is set by two sliders, shown on its town card. They give different lines a different "best train".
  - **Passengers, Comfort ↔ Crowds:** towards Comfort, parlors and other comfortable wagons pay; towards Crowds, seats pay.
  - **Cargo, Careful ↔ Bulk:** towards Careful, freight carried with Care pays (Careful Vans) and rough wagons earn less; towards Bulk, every tonne pays more and Care doesn't matter.
  - Each trait sets both sliders and how many travellers and how much freight there are. With every town level the passenger slider moves a little towards Comfort.

  | Trait | Wants | Towns |
  |---|---|---|
  | Trade hub | bulk freight | Oakridge Depot, Maple Junction, Westport |
  | Industrial town | bulk freight, crowds | Cedar Falls, Thornbury, Westport |
  | Mining camp | the most bulk, few and rough passengers | Ironvale Quarry, Copperton |
  | Farming village | bulk freight, few passengers | Millbrook Mill, Goldenfield |
  | Commuter town | crowds, a bit less freight | Lakeside Crossing, Northgate, Sunnyside |
  | Artisan town | very careful freight | Highmoor, Willow Bend, Eastbrook Market, Watchtower Pass |
  | Resort | comfort, little but careful freight | Summit Lodge, Stillwater, Rosewater Spa, Foxhollow, Watchtower Pass |
  | Upscale city | the most comfort, careful freight; gets posher twice as fast | Amberley, Rosewater Spa |
  | Boomtown | busy, gets posher fastest | Fernhill |

---

## 7. Progression Pacing
- **Clock** *(decided 2026-12-28)*: tiers are timed in open hours, the time the widget is open. A tier lasts from its first locomotive to the first one of the next tier; Tier 4 ends with the contract "The Golden Spike". Later tiers: at most 8 h each.

  | Tier | Target | Playtest bot, 2026-12-29 (widget / very active / casual player) |
  |---|---|---|
  | 0 | 10 min | 0.7 / 0.8 / 0.9 h |
  | 1 | 1 h | 1.3 / 1.4 / 3.2 h |
  | 2 | 3 h | 3.7 / 3.0 / 2.0 h |
  | 3 | 6 h | 7.0 / 6.8 / 6.0 h |
  | 4 | 8 h | 5.3 / 11.4 / 9.0 h |

- **Tier 0 (tutorial set):** the player starts with a Tier 0 train in the tutorial, on a **short tutorial track** (Oakridge Depot to Lakeside Crossing, 1200 long, about 1.5 minutes), and learns the upgrade wall there before moving to the real 5–10 minute legs.

### Trip Lengths
- Stations are **5–10 min apart** at base speed; longer tracks take up to **~20 min**.
- Example: a ping-pong line visiting 5 stations takes **about 1 hour one way**.
- Faster trains (upgrades, Express locomotives) shorten these times. Wear-slowdown lengthens them, which is why maintenance matters.
- Trips are long, so random decisions (section 7) and the parallax view fill the time between stations.
- The curve is slightly exponential, offset by the player running **more train lines** as they progress, so total progress speeds up even as each tier costs more.
- Idle (AFK/offline) play should always make progress. Active play (events, contracts, ending rests early) should be faster but never required.
- **Time away** (game closed or PC asleep): the trains do 100% of their work for the first 2 h, then less and less: 50% at 8 h, nothing more after 24 h. The curve is on GameBalance ▸ Away Rewards. Coming back opens a **Welcome back** window: money, trips, materials, towns, research, contracts.
- **Passive salvage:** every train with a route slowly collects upgrade materials, also while it stops or rests (live and offline, currently 1 per 25 s of travel) straight into Universal Storage. Contracts give more. (Clickable trackside pickups were removed on 2026-12-28, travel events on 2027-01-01: the random decisions of section 7 took their place.)

---

### Decisions (random occurrences) *(2026-12-30)*
Now and then something happens on the railway and a small pop-up asks the player to decide: the name of the event in big letters, a short description and two small buttons. Resting the mouse on a button shows what that answer does and for how long. There are 36: 24 trade-offs, 6 clear answers, 4 good, 2 bad. The best answer usually depends on the player's build.

| Kind | Share | What it is |
|---|---|---|
| Trade-off | 68% | both answers help one thing and hurt another, e.g. +20% fares and -12% freight pay, or the other way round |
| Clear answer | 15% | one answer is simply better for whoever reads it |
| Good news | 13% | both answers only help |
| Bad luck | 4% | both answers hurt a little |

- **When:** the first one 10 minutes into a new game, then 20 to 35 minutes of open time after each answer. Only one waits at a time, and the last 10 don't come up again. Some need a Manager level, a number of lines or a kind of wagon.
- **Effects** are for the whole railway, mostly 20 to 60 minutes: pay, seats, comfort, cargo room, speed, wear, stops, rests, town growth. An answer can also give or cost money (measured in minutes of income), give upgrade materials, or repair or wear the trains at once. Wagon slots and prices never change.
- **No pressure:** the window opens by itself and folds away after a minute without use. An orange **Decide!** button stays on the train strip until the player answers. Not answering costs nothing and trains never stop for it. In corner mode, over a fullscreen app, or with the widget hidden or locked it doesn't open by itself; there is a message and the button. Settings ▸ Notifications ▸ "Decisions pop up" turns the pop-up off.
- **What is going on** shows as small chips beside the button: picture and time left. Under the mouse a chip grows to the side and shows the event's name and a bar; after a second a tooltip shows the effects.
- **Time away:** effects keep running with the trains and end at the same moment as in the open game. New decisions only come up while the game is open.

---

## 8. Platform & Business
- **Paid premium game on Steam (PC / Windows).** No ads, no in-app purchases.
- **Steam features for launch** (not built yet)**:** Achievements, Steam Cloud saves, Rich Presence (e.g. "Running 3 trains in Pine Valley").
- **Settings in the game:**
  - **Window:** widget or window, corner map and which corner, monitor, always on top, lock, tray icon, taskbar button, Start with Windows, hide or stay quiet while a fullscreen app runs.
  - **Panels, Size and position:** how windows open, snap and close; UI size (every step is as big as it says, up to what fits on the screen; Crisp pixels keeps to perfectly sharp sizes only), width, alignment, distance from the taskbar. The widget keeps to the free area of the screen, wherever the taskbar is, and leaves the last 2 pixels free where the taskbar hides automatically, so it still slides out. At start there is no logo or empty window: the game loads invisibly and appears when it is in place and drawn (after 20 seconds at the latest, if loading gets stuck).
  - **Look:** opacity, fading when idle, scene zoom, sky height, less motion, day and night, day length, weather.
  - **Notifications, Performance:** which messages come up, quiet hours; frame rate in use and idle, battery saver.
  - **Audio, Game:** volume for master, music and effects, mute; number format, autosave.
  - **Hotkeys, Controls:** keys that work from any app, and keys for the windows and the horn.
  - **Saves:** 3 save slots, each with dated backups.

---

## 9. Maybe Later (ideas parked for future decisions)
- **Track traffic:** at launch, trains run independently (no collisions, no signals, trains pass through each other). Options to revisit later:
  - **Station queuing:** trains run freely but wait if a platform is busy. Light extra logic, small strategy layer.
  - **Signals & blocks:** real track occupancy and signals. Much more work; turns routing into a Dispatch-style puzzle.
- **World map & more regions:** playable Regions 2+ (the map already shows them under a haze) and biome-locked locomotives.
- **Endgame:** prestige reset vs. no prestige with content updates/DLC regions. Decide in P9.
