# Builds

*Design of 2026-12-29, in the game since that day; tuning goes on. "Shared names" below is the contract between the research/town work, the locomotive types and the wagon types.*

A build is the direction the player takes the railway, like a class in an RPG. There are four paths. Each has its own locomotives, wagons and towns, a bonus that grows with commitment, and a price: something the other paths do better.

## The four paths

| Path (id) | Plays like | Locomotive types | Wagon types | Towns that ask for it | What you give up |
|---|---|---|---|---|---|
| **Freight Baron** (`freight`) | Few long, heavy trains with one kind of goods | Heavy Hauler | Heavy Flatbed, Fullback, Versatile | Trade hub, Mining camp, Industrial town, Farming village | Passenger pay |
| **City Lines** (`city`) | Many quick trips with full trains | Express, Rapid Transit | Max Capacity, Coach | Commuter town, Industrial town, Boomtown | Pay on long rides, freight pay |
| **Grand Tour** (`tour`) | Long comfortable rides, few guests who pay a lot | Long Runner, Fullride | Sleeper, Dining Salon, Tourist, Luxury | Resort, Upscale city, Artisan town | Freight pay |
| **Valley Builder** (`valley`) | Grows towns first, earns from rich towns later | Self Sustaining, Shortstack | Liquid Tanker, Vault, Careful Van | Artisan town, Upscale city, Farming village, Boomtown | Speed; earns little until towns have grown |

Standard locomotives, Boxcars, Coaches and the special wagons belong to nobody and stay open to everyone.

## Choosing: the Builds page in Research

- A fourth page in the Research window, one lane per path with five ranks each.
- A rank costs a **build point**, no money and no time. Points come from the main line of the tree: Iron Mare 1, Steel Duke 1, Diesel Engines 1, Electrification 2. That is **5 points for 20 ranks**: one path to the end (5), or two paths (3 + 2).
- Ranks open that path's models: **Tier 1 is free to try, Tier 2 needs rank 1, Tier 3 needs rank 2, Tier 4 needs rank 3.** So one path reaches Tier 4, and a second one Tier 3 at most.
- Every rank changes the whole railway: a bonus for that path's types and a small loss elsewhere. Rank 3 and rank 5 are the big ones.
- **Changing the build:** points can be taken back for a price (30 minutes of the current income, `GameBalance.buildResetMinutes`). Researched models stay researched.
- **Older saves** get their points for what they have already researched, and keep every model.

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

Pine Valley has four sectors: Quarryside leans to Freight Baron, Lakeshore to City Lines, High Moors to Grand Tour, Southfields to Valley Builder. Every sector also has towns of two or more other kinds, and every path finds its towns in at least three sectors. That is on purpose (Sarp, 2026-12-30): a train must not be good in one sector only. So there is no bonus for staying inside a sector. The town list is in `docs/GDD.md`, section 6; the table that sets it is `SectorContent.cs`; `SectorTests` guard the mix.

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

| Tier | Freight Baron | City Lines | Grand Tour | Valley Builder |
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
