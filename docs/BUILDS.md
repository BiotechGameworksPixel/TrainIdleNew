# Builds

*Design of 2026-12-29, in the game since that day; tuning goes on. "Shared names" below is the contract between the research/town work, the locomotive types and the wagon types.*

A build is the direction the player takes the railway, like a class in an RPG. There are four paths. Each has its own locomotives, wagons and towns, a bonus that grows with commitment, and a price: something the other paths do better.

> Planned, not in the game: builds open tier by tier (two in Tier 2, three in Tiers 3 and 4, all in a new Tier 5), columns with one to five subtiers, shared upgrades, 5 train lines. See `docs/GDD.md` 4.6.

## The four paths

| Path (id) | Plays like | Locomotive types | Wagon types | Towns that ask for it | What you give up |
|---|---|---|---|---|---|
| **Freight Baron** (`freight`) | Few long, heavy trains with one kind of goods | Heavy Hauler | Heavy Flatbed, Fullback, Versatile | Trade hub, Mining camp, Industrial town, Farming village | Passenger pay |
| **City Lines** (`city`) | Many quick trips with full trains | Express, Rapid Transit | Max Capacity, Coach | Commuter town, Industrial town, Boomtown | Pay on long rides, freight pay |
| **Grand Tour** (`tour`) | Long comfortable rides, few guests who pay a lot | Long Runner, Fullride | Sleeper, Dining Salon, Tourist, Luxury | Resort, Upscale city, Artisan town | Freight pay |
| **Special Carrier** (`valley`) | Special freight for a few towns, long trips without a stop | Self Sustaining, Shortstack | Liquid Tanker, Vault, Careful Van | Artisan town, Upscale city, Farming village, Boomtown | Speed of the other trains; few customers |

Standard locomotives, Boxcars, Coaches and the special wagons belong to nobody and stay open to everyone.

## Choosing: the Builds page in Research

- A fourth page in the Research window, one lane per path with five ranks each.
- A rank costs a **build point**, no money and no time. Points come from the main line of the tree: Iron Mare 1, Steel Duke 1, Diesel Engines 1, Electrification 2. That is **5 points for 20 ranks**: one path to the end (5), or two paths (3 + 2).
- Ranks open that path's models: **Tier 1 is free to try, Tier 2 needs rank 1, Tier 3 needs rank 2, Tier 4 needs rank 3.** So one path reaches Tier 4, and a second one Tier 3 at most.
- Every rank changes the whole railway: a bonus for that path's types and a small loss elsewhere. Rank 3 and rank 5 are the big ones.
- **Changing the build:** points can be taken back for a price (30 minutes of the current income, `GameBalance.buildResetMinutes`). Researched models stay researched.
- **Older saves** get their points for what they have already researched, and keep every model.

## When builds start: Tiers 0 to 2 (Sarp's direction 2026-12-30, in the game since 2026-12-31)

Sarp's words in short: Tier 0 is the tutorial and takes no effort. Tier 1 is much the same with some exceptions and teaches the game. The game opens up at Tier 2: many lines to manage, research that is neither easy nor quick, and a player who works out what they need from the map and the regions they have unlocked.

| | Now (widget bot, 2026-12-30, City Lines) | Proposed |
|---|---|---|
| Tier 0 | 0.67 h, three lines, first build rank before the first Tier 1 train | About 10 min, one line, starter towns only, Iron Mare is the only goal, no Builds page |
| Tier 1 | All 22 towns open by 1.7 h, 3 special locomotives and most wagons to research | One line, later two or three. Standard models plus one sample wagon per path. No build points |
| Tier 2 | Research takes 20 to 28 min, 4 projects at once | Builds page opens with the first Steel Duke. Path locomotives start here. Sectors are opened one by one. Fewer projects at once, longer and dearer |

- Build points stay 5 in all: Steel Duke 2 (now Iron Mare 1 + Steel Duke 1), Diesel Engines 1, Electrification 2.
- The regions to unlock from Tier 2 on are the four sectors of Pine Valley (Sarp confirmed, 2026-12-30). The later regions are not playable yet.
- Older saves keep every town, model and rank they have.
- The numbers are starting values; the bot has to confirm them.

### A rhythm for every build (Sarp, 2026-12-30/31: in the game since 2026-12-31)

Newer than the calculated values below; where the two differ, this counts. Numbers: `docs/plans/tiers_0_to_2/varied.py`.

- **The first build point comes with the Iron Mare** (Tier 1), the second with the Steel Duke. Tier 1 has something for every path without the Steel Duke: Iron Comet, Iron Ox, Iron Parlor, Padded Van.
- **Strong times.** City leads in Tier 1, Freight from the end of Tier 2, the Special Carrier around the end of Tier 3 (its third rank gives the Eco Shunter +30% pay), Grand Tour in Tier 4. Part of it is extra pay of single locomotives (`PAY` in varied.py).
- **Own wagons.** With its first rank a build's locomotives earn more with the build's own kinds of wagon: City +65%, Freight +80%, Grand Tour +60%, Special Carrier +30% (it lives on its orders instead). That is why an old wagon of the right kind stays better than a new ordinary one.
- **Special Carrier instead of Valley Builder (Sarp, 2026-12-31: "a couple ones that'd want it but it'd pay good, long ways without stopping").** `special.py`. The path keeps the id `valley`, its models and its sector.
  - Six towns want special freight: Millbrook (liquids) and Watchtower (fragile, from town level 2) from the start, then Goldenfield, Highmoor, Willow Bend and Eastbrook. Amberley, Fernhill, Ironvale and Copperton ask for something else now.
  - The order bonus for liquids, valuables and fragile goods grows with the trip from stop to stop: x1 up to 5000, x4 from 12000 (`longTrip`, `longTripFactor` in TownServices). With rank 1 (+90% on these orders) that is +67% to +268% on the special part of the load.
  - A town has orders for about one such train (`specialOrders` 0.5 freight points); more trains share the bonus. Without this every train went between Highmoor and Eastbrook.
  - Ranks: Courier Office, Direct Trains (faster, 30% less rest, instead of town growth), Armored Escort, Priority Cargo, Special Carrier. A bit of town growth stays in rank 5.
- **No full set (Sarp, 2026-12-31).** City gets locomotives first: Steel Arrow with Iron Double-Deckers until Diesel Engines, Diesel Bullet with Steel Double-Deckers until Electrification, Electric Express only after the Electric Double-Decker. Freight gets wagons first: Titan needs the Steel Flatbed, Mule the Diesel-Era Fullback, Electric Freighter the Mega Flatbed. Valley: Steel Terrier with Padded Vans in Tier 2, Eco Shunter needs the Strongbox Car, Climate Van comes with Electrification, Solar Runner needs the Bullion Vault. Grand Tour: Steel Grandee with Iron Parlors in Tier 2, Diesel Grandee only with Electrification, Ranger needs the Couchette Sleeper, Voyager the Electric Grand Sleeper.
- **Materials.** Every model and upgrade from Tier 1 on costs steel and gears (the Iron Mare only steel). Freight and Valley use more steel, City and Grand Tour more gears; also for building and levelling. Trains bring a material every 25 s of travel instead of 60 s.
- **Changing the build** is possible every 15 minutes instead of 30, and models of tiers below the best locomotive take only 40% of their research time (`olderTierResearchFactor`). Know-how needed: 4 in Tier 1, 8 in Tier 2.

Playtest bot, widget player, average of three runs (a glance every 18, 20 and 22 minutes; single runs differ by up to 30%), income per minute:

| Played hour | City | Freight | Special Carrier | Grand Tour | No build | Switching |
|---|---|---|---|---|---|---|
| 2 | 159K | 77K | 83K | 68K | 87K | 161K |
| 4 | 268K | 457K | 348K | 307K | 260K | 342K |
| 6 | 952K | 1.5M | 1.0M | 786K | 701K | 1.6M |
| 9 | 2.1M | 2.1M | 3.1M | 3.1M | 1.2M | 2.2M |
| 21 | 8.6M | 10.5M | 23.4M | 19.1M | 1.7M | 10.9M |
| 25 | 17.9M | 18.9M | 31.4M | 34.9M | 1.9M | 30.1M |

Earned after ten hours: switching (City; City + Freight; Freight + Grand Tour) $670M, Special Carrier $630M, Freight $626M, Grand Tour $617M, City $561M, no build $387M.

### Calculated values (2026-12-30, on paper; where they differ from the rhythm above, that one is in the game)

Worked out from the game's prices and the widget bot's income of 2026-12-30. Income in brackets is an estimate.

**Tier 0, 10 minutes, one train (about $4.3K earned + $2.1K from contracts; $4.3K to spend)**

| What | Now | New |
|---|---|---|
| Tutorial track | none, shortest leg 4400 (over 5 min) | 1200 long, a trip about 1.5 min |
| Iron Mare research | $10.5K, 6 steel + 4 gears, 10 min, Red Tank Lv.6 | $1.2K, 1 steel, 2 min, Red Tank Lv.3 |
| Iron Mare build | $10.5K, 10 steel + 6 gears, town level 1 | $2.5K, 2 steel + 2 gears, no town level |
| Second line | Manager Lv.2 | comes with Iron Mare (the third at Manager Lv.3) |

**Tier 1, 60 minutes, two then three lines (about $0.7M earned; Steel Duke takes $450K of it)**

| What | Now | New |
|---|---|---|
| Research slots | 2, then 3 at Manager Lv.3 | 1 |
| Researches | 3 locomotives, 11 wagons | Iron Coach and Iron Hopper, plus samples: Iron Fullback, Iron Double-Decker, Night Sleeper, Water Tanker. Time for about 3 of the 4 |
| Towns | all 22 | the 4 starters and the rest of Lakeshore, 8 in all |
| Steel Duke research | $180K, 24 min | $270K, 20 min, needs three lines |
| Steel Duke build | $180K, town level 2 | $180K, town level 1 (level 2 came only after 1 h 15 min even with all 22 towns) |

**Tier 2, 3 hours, five to six lines (about $9.5M earned)**

| What | Now | New |
|---|---|---|
| Steel Duke gives | 1 build point | 2 build points, Builds page, +1 line (moved from Electrification), the first sector choice |
| Research slots | 4 to 5 | 1, then 2 with Rail Telegraph (10 min, needs Steel Duke) |
| First path locomotives (Iron Ox, Iron Comet, Iron Terrier) | Tier 1, 12.5 min | $15.4K, 10 min, rank 1 |
| Path locomotives | $225K to 240K, 28 min | twice the price, 45 min |
| Path wagons | $126K to 180K, 20 to 24 min | twice the price, 40 min |
| Steel Boxcar, Steel Commuter | $120K, 20 min | $240K, 35 min |
| Diesel Engines, Diesel Workhorse | $1.88M and $1.5M, 48 min | same price, 25 min each with full know-how (see below) |
| Sectors | none to open | Quarryside, Southfields, High Moors in any order: $250K, $900K, $4M |

- Corrected on 2026-12-30 with a timetable (`docs/plans/tiers_0_to_2/page/timetable.py`): Diesel Engines and Diesel Workhorse run one after the other, so with 50 minutes each and three times the path prices Tier 2 took 4 h 15 min. Now 25 minutes each and twice the prices.
- One path (Freight Baron as the example) with four small upgrades: about $5.1M, half of the income, Tier 3 after 3 h 10 min. Without the upgrades 4 h 5 min. Straight for Tier 3 without a path 5 h. A second path as well: 4 h 15 min and $1.2M more. That is the choice.
- Quarryside, Southfields and High Moors cost $5.2M together. With one path and trains to buy, two of them fit into Tier 2; the third is for Tier 3.
- All three sectors touch the starting towns (Oakridge, Millbrook, Watchtower), so any order works.
- Research slots later: 3 with Diesel Engines, 4 at Manager Lv.11, 5 at Lv.15 (now 8 in all). The slots of Lv.3 and Lv.7 go. Train lines stay 10 in all.
- Weakest numbers: income with fewer towns and lines, and Tier 0, which leaves out town bonuses. Tiers 3 and 4 were not recalculated.

**Upgrades of researched models (Sarp, 2026-12-30: they should take time and a slot, so the player weighs them against going forward)**

They already take time and a research slot in the game. It goes unnoticed because there are up to 8 slots, which stand empty most of the time. With 1 to 2 slots it becomes a real choice.

| Upgrade | Share of the model's research time | Path locomotive in Tier 2 (45 min) | Path wagon in Tier 2 (40 min) |
|---|---|---|---|
| Ranks 1 / 2 / 3 | 25% / 33% / 42% | 11 / 15 / 19 min | 10 / 13 / 17 min |
| Layout or fit-out (one of two) | 50% | 23 min | 20 min |
| Overhauled Frame | 60% | 27 min | none |
| Sub-type (one of two) | 25% | 11 min | none |
| Everything | | 106 min | 60 min |

- The shares are the ones in the game; the longer times follow from the longer model research. Prices stay.
- Tier 2 has about 350 slot minutes in 3 hours. One path with four small upgrades uses about 310 of them, so not much more fits before Tier 3.
- Beyond those four: finishing one path locomotive (about 95 more minutes) means Tier 3 about 86 minutes later.
- Tier 1 (one slot): 25 minutes are left after the standard wagons and Steel Duke. They go to about three sample wagons or to the first two Iron Mare ranks (8 + 10 min).
- Tier 0: the first Red Tank Engine rank takes 1 minute (now 3), so the tutorial can show it.
- Steel Duke's own upgrades keep today's times (56 minutes in all). The Iron Mare's upgrades too, although the Mare itself is researched in 2 minutes.
- Train levels bought in the Inventory stay instant.

**Research speed follows the player's progress (Sarp, 2026-12-30): know-how**

Sarp wants the next tier to be possible but far too slow at first, so the player turns to upgrades and comes back when it is easy.

- Every researched model and every upgrade rank of the current tier counts 1 know-how. The next tier takes 5 times as long without any, and the normal time with enough. Tier 1 needs 5, Tiers 2 and 3 need 10. The tutorial has none of this.
- It counts for everything of the next tier until its first locomotive is researched. The time is fixed when a project starts.
- It replaces the old "ahead of its time" rule. Manager levels still speed up all research: +10% at Lv.5, Lv.7 (new) and Lv.9, +15% at Lv.13.

| Diesel Engines, started | Know-how | Time |
|---|---|---|
| right after Steel Duke | 1 of 10 | 1 h 55 min |
| after one path's models | 6 of 10 | 1 h 5 min |
| after four upgrades more | 10 of 10 | 25 min |

- After one path's models, four small upgrades cost about 40 slot minutes and save 80 on Diesel Engines and Diesel Workhorse. So upgrading is the quicker way, and the trains earn more meanwhile.

**Gaps found when walking through the plan as a player (2026-12-30), all in the prepared changes**

| Gap | Fix |
|---|---|
| Steel Duke needed town level 2, which comes too late with 8 towns | town level 1 |
| Iron Mare needed more steel than ten minutes bring | 3 steel instead of 5 |
| Trips on the short first track would bring XP and Welfare four times as fast, so it would beat every real line for ever | trips under 4400 count in proportion |
| With one or two slots, a night or a working day would waste most of the research time | one project can wait in line, paid at once; it starts by itself, also while the game is closed |
| Nothing leads the player into Tier 2 | four contracts: research Steel Duke, choose a build rank, open a sector, open all sectors |
| The build choice and the sector choice did not show what belongs together | the Builds page names the sector with most towns for each path; the map describes a sector before it is paid for |
| Several texts and tours described the old game | rewritten |

Checked and fine as it is: each of the four sample wagons has a town that asks for it among the first 8 (Liquids only in Millbrook, night trains only in Stillwater for $12K). Three lines before Steel Duke: Manager Lv.3 comes a few minutes after Iron Mare. Town level 3 for Diesel Engines came after 2.3 to 2.8 hours in the last playtests, and is needed after about 4.

Tiers 3 and 4: the current prices and times can stay. One path needs about 420 of 1080 slot minutes in Tier 3 and its upgrades another 720, so not everything fits. A second path is closed by the build points (3 in Tier 3, each path needs rank 2). Electrification waits for town level 4, which came after about 10 hours, the planned end of Tier 3.

**Ready to build:** `docs/plans/tiers_0_to_2/` holds all changes as one checked script and the step list.

## Towns: standing orders

- Every town asks for one service from the start and for a second one from town level 2 (it was 3 until 2026-12-30). They come from its character (a mining camp asks for bulk freight, a resort for long comfortable rides).
- A train that brings that service is paid a bonus on the part of its load that provides it. The bonus grows with the town level, so a line that keeps serving a town earns more and more.
- The two sliders (Comfort/Crowds, Careful/Bulk) stay as they are.

| Service (`TownService`) | Counts | Wants |
|---|---|---|
| `CommuterRuns` | seats | Coach, Max Capacity |
| `NightTrains` | seats | Sleeper, on legs of 6000+ |
| `Sightseeing` | seats | Tourist |
| `FirstClass` | seats | Luxury, Dining Salon |
| `BulkFreight` | cargo | Heavy Flatbed, Fullback |
| `MixedGoods` | cargo | Versatile, Standard boxcar |
| `Liquids` | cargo | Liquid Tanker |
| `Valuables` | cargo | Vault |
| `FragileGoods` | cargo | Careful Van |

Dining Salons have hardly any seats, so they count by making the whole train First Class in part (config: share per wagon): 25% for the first, half as much for each further one, so salons alone are never a full First Class train.

## Towns: sectors

Pine Valley has four sectors: Quarryside leans to Freight Baron, Lakeshore to City Lines, High Moors to Grand Tour, Southfields to the Special Carrier. Every sector also has towns of two or more other kinds, and every path finds its towns in at least three sectors. That is on purpose (Sarp, 2026-12-30): a train must not be good in one sector only. So there is no bonus for staying inside a sector. The town list is in `docs/GDD.md`, section 6; the table that sets it is `SectorContent.cs`; `SectorTests` guard the mix.

## Shared names (all threads)

The enum values and `WagonDef.Length` are in the code now, all append-only. Fill them in; don't renumber.

- `WagonKind`: `Versatile` = 12, `Fullback` = 13, `MaxCapacity` = 14.
- `LocomotiveRole`: `Shortstack` = 6, `Fullride` = 7.
- `WagonLength` { `Standard` = 0, `Short` = 1, `Long` = 2 }, field `WagonDef.Length`.
- `StatType` after `RestTime` (15): `PassengerPay` 16, `CargoPay` 17, `ServicePay` 18, `LuxuryPay` 19, `BuildPrice` 20. Append after these.
- `WagonEffectType` after `ConvertMaterial` (6): `Overload`, `SingleGoodsCapacity`, `FullTrainFare`, `LuxuryLineFare` (wagon thread adds them).
- Town and path rules look at `WagonKind` and `LocomotiveRole` only. A new model with the right kind works at once.

## Rules decided

- **Length:** only a Fullride pulls Long wagons. Short wagons go on anything, and Shortstack gets a large bonus on them. Short = Liquid Tankers, Vaults, Careful Vans.
- **Fullback and Max Capacity are Standard length in every tier.** If they were Long, Freight Baron and City Lines would need a Fullride from another path to use their own wagons. Long wagons are extra models for the Grand Tour.
- **Sub-types** are two upgrades in one exclusive line called `Sub-type` in a locomotive's research box, from Tier 2 on, not separate models. Comfort Rider: `LuxuryPay`. Eco Loco: `BuildPrice`. The locomotive thread makes the two stats work and says how strong; the research thread adds the upgrades to the boxes.
- **How full a train is** (Max Capacity): from the town where the passengers get on, `clamp01(passengerDemand × (1 + 0.5 × max(0, PassengerLeanAt(level))) × busyPay)`. Lakeside 1, Millbrook 0.7, Ironvale 0.56. Only Max Capacity uses it. Live trips and the estimate must use the same helper.
- **Luxurious line** (Luxury): the average comfort pay (`GetPayProfile`) over the stops of the line, minus 1, never below 0.
- **Scenic tracks and trade towns:** the research thread makes Highmoor-Summit, Rosewater-Summit and Northgate-Highmoor scenic, and lets Westport and Eastbrook Market supply two goods.
- **Liquids:** no liquid resource yet. The tanker stays the town-growth wagon until later regions need liquids, as Sarp described it.

## Models each path needs

So that no build is left without a train in any tier. **Bold** = new; please use these ids, names are yours.

| Tier | Freight Baron | City Lines | Grand Tour | Special Carrier |
|---|---|---|---|---|
| 1 loco | Iron Ox | Iron Comet | (Iron Mare) | **`iron_terrier`** Shortstack |
| 2 loco | Steel Titan | Steel Arrow, Steel Sprinter | Steel Pacer, **`steel_grandee`** Fullride | **`steel_terrier`** Shortstack |
| 3 loco | Diesel Mule | Diesel Bullet | Diesel Ranger, **`diesel_grandee`** Fullride | Eco Shunter |
| 4 loco | Electric Freighter | Electric Express, Metro Sprinter | **`electric_voyager`** Long Runner, **`electric_grandee`** Fullride | Solar Runner, **`electric_terrier`** Shortstack |
| 1 wagon | Iron Flatbed, **`iron_combi`** Versatile, **`iron_fullback`** Fullback | **`iron_highcap`** Max Capacity | Night Sleeper, Iron Parlor, Picnic Coach | Water Tanker, Padded Van |
| 2 wagon | Steel Flatbed, **`steel_fullback`** | **`steel_highcap`** | Steel Sleeper, Dining Car, Observation Car, **`steel_long_sleeper`** Sleeper, Long | Oil Tanker, Strongbox Car, Insulated Van |
| 3 wagon | **`diesel_fullback`**, **`diesel_combi`** Versatile | **`diesel_highcap`** | Couchette Sleeper, Grand Parlor, Panorama Dome, **`diesel_long_parlor`** Luxury, Long | Chemical Tanker, Armored Vault, Climate Van |
| 4 wagon | Mega Flatbed, **`electric_fullback`** | **`electric_highcap`** | Royal Dining Salon, Skyline Tourist, **`electric_long_sleeper`** Sleeper, Long | Bullion Vault, Air-Ride Van |

**Strength:** at the same tier and price, a type should earn about as much as the standard model on an ordinary line and 20 to 35% more on the line it is made for. Path ranks and standing orders come on top, so keep the types themselves modest. Metro Sprinter must also be able to pull `MaxCapacity`, and the Express locomotives must refuse `Fullback` like flatbeds.

## Who edits what

| Part | Thread |
|---|---|
| `Data/TechTrees/*`, `Data/Stations/*`, `Data/Tracks/*`, `TechTreeManager`, `TownTraits`, `StationDef`, standing orders in `FleetManager`, `PlaytestBot`, `TechTreePanel` | Research and towns |
| `Data/Locomotives/*`, `LocomotiveDef`, role and sub-type rules, Long needs a Fullride, `ModelStats` for locomotives | Locomotive types |
| `Data/Wagons/*`, `WagonDef`, `WagonEffect`, the wagon part of `TrainStats` and of the trip pay | Wagon types |

New models need a def with set, prices and materials, registered in the DefinitionDatabase. Don't edit the tech tree assets; the research thread adds the boxes as soon as a def exists. `TrainStats.cs` and `FleetManager.cs` are shared: re-read right before each small edit.
