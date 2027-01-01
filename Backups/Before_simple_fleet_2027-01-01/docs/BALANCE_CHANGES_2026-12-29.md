# Tier balance, 2026-12-29: every changed value

Old value → new value. Anything not listed is unchanged: town prices, fares, contract rewards, wagon effect percentages, resting, lever, horn, busy towns, station bonuses, Manager line counts, trip lengths and the away curve.

## Rules

| Rule | Old | New |
|---|---|---|
| Levels kept when a locomotive is swapped | 0% | 67% (rounded down; kept levels are not refunded) |
| Wagon capacity per level | +16% | +12% |
| Travel time per passive salvage roll | 90 s | 60 s |
| Growth of level materials per level | ×1.3 | ×1.12 |
| Iron Mare base speed | 17 | 18 |
| Welfare 1 / 2 / 3 / 4 / 5 (cargo) | 300 / 2,500 / 30,000 / 350,000 / 3,000,000 | 100 / 700 / 5,000 / 100,000 / 1,800,000 |
| Manager Lv.12 / 13 / 14 / 15 (total XP) | 18,000 / 30,000 / 48,000 / 72,000 | 13,000 / 18,000 / 24,000 / 40,000 |

## Tier multipliers (`Data/EconomyScaling.asset`)

| | T0 | T1 | T2 | T3 | T4 |
|---|---|---|---|---|---|
| Money, old | 3 | 20 | 60 | 150 | 250 |
| Money, new | 3 | 7 | 30 | 75 | 175 |
| Materials, old | 1 | 1.25 | 1.5 | 1.75 | 2 |
| Materials, new | 0.5 | 1 | 1.25 | 1.5 | 1.75 |
| Research time, old | 1 | 1.5 | 3 | 5 | 4 |
| Research time, new | 1 | 0.5 | 0.4 | 0.4 | 0.3 |
| Wagon capacity, new (was 1) | 1 | 1.1 | 1.35 | 2 | 2.4 |
| Level price, new (was 1, on top of money) | 1 | 0.25 | 0.25 | 0.25 | 0.4 |
| Level materials, new (was 1, on top of materials) | 1 | 0.5 | 0.3 | 0.25 | 0.25 |

## Locomotives

| Model | Build price | Build materials | First level price |
|---|---|---|---|
| Diesel Bullet | $3.9M → $1.95M | 45 + 52 → 39 + 45 | $780K → $97.5K |
| Diesel Mule | $3.9M → $1.95M | 77 + 21 → 50 + 34 | $780K → $97.5K |
| Diesel Ranger | $3.6M → $1.8M | 52 + 42 → 45 + 36 | $720K → $90K |
| Diesel Workhorse | $3M → $1.5M | 52 + 35 → 45 + 30 | $600K → $75K |
| Eco Shunter | $2.7M → $1.35M | 35 + 21 → 30 + 18 | $540K → $67.5K |
| Electric Express | $22.5M → $15.7M | 100 + 120 → 88 + 105 | $4.5M → $1.26M |
| Electric Freighter | $22.5M → $15.7M | 180 + 60 → 126 + 84 | $4.5M → $1.26M |
| Endurance Switcher | $540 | 4 + 4 → 2 + 2 | $150 |
| Iron Comet | $44K → $15.4K | 15 + 10 → 12 + 8 | $8.8K → $770 |
| Iron Mare | $30K → $10.5K | 12 + 7 → 10 + 6 | $6K → $520 |
| Iron Ox | $44K → $15.4K | 20 + 5 → 16 + 4 | $8.8K → $770 |
| Metro Sprinter | $20M → $14M | 80 + 100 → 70 + 88 | $4M → $1.12M |
| Red Tank Engine | $450 | 2 → 1 | $140 |
| Solar Runner | $17.5M → $12.2M | 80 + 60 → 70 + 52 | $3.5M → $980K |
| Steel Arrow | $480K → $240K | 27 + 21 → 22 + 17 | $96K → $12K |
| Steel Duke | $360K → $180K | 30 + 18 → 25 + 15 | $72K → $9K |
| Steel Pacer | $450K → $225K | 30 + 18 → 25 + 15 | $90K → $11.2K |
| Steel Sprinter | $450K → $225K | 24 + 24 → 20 + 20 | $90K → $11.2K |
| Steel Titan | $480K → $240K | 42 + 12 → 27 + 18 | $96K → $12K |

## Wagons

| Model | Build price | Build materials | First level price | Capacity |
|---|---|---|---|---|
| Air-Ride Van | $3.85M → $2.69M | 72 → 38 + 25 | $1.57M → $440K | 46 → 110 |
| Armored Vault | $750K → $375K | 38 + 17 → 29 + 19 | $338K → $42.2K | 24 → 48 |
| Brake Van | $540 | 1 + 1 | $240 | 0 |
| Bullion Vault | $4.5M → $3.15M | 72 + 48 → 63 + 42 | $2.03M → $568K | 34 → 82 |
| Chemical Tanker | $630K → $315K | 28 + 14 → 22 + 14 | $283K → $35.4K | 42 → 84 |
| Climate Van | $577.5K → $289K | 31 → 16 + 11 | $236K → $29.5K | 33 → 66 |
| Diesel-Era Boxcar | $525K → $262K | 31 → 16 + 11 | $236K → $29.5K | 50 → 100 |
| Diesel-Era Coach | $525K → $262K | 14 + 14 → 12 + 12 | $236K → $29.5K | 36 → 72 |
| Couchette Sleeper | $600K → $300K | 10 + 17 → 9 + 15 | $270K → $33.8K | 18 → 36 |
| Dining Car | $72K → $36K | 3 + 12 → 2 + 10 | $32.4K → $4.05K | 4 → 5 |
| Electric-Era Boxcar | $3.5M → $2.45M | 72 → 38 + 25 | $1.57M → $440K | 70 → 168 |
| Electric Commuter | $3.5M → $2.45M | 32 + 32 → 28 + 28 | $1.57M → $440K | 120 → 288 |
| Grand Parlor | $630K → $315K | 7 + 24 → 6 + 21 | $283K → $35.4K | 12 → 24 |
| Insulated Van | $59.4K → $29.7K | 12 → 10 | $24.4K → $3.05K | 24 → 32 |
| Iron Coach | $5.2K → $1.82K | 3 → 2 | $2.4K → $210 | 20 → 22 |
| Iron Flatbed | $6.8K → $2.38K | 7 → 6 | $3.07K → $270 | 34 → 37 |
| Iron Hopper | $5.6K → $1.96K | 3 → 2 | $2.6K → $230 | 26 → 29 |
| Iron Parlor | $6.4K → $2.24K | 7 → 6 | $2.88K → $250 | 9 → 10 |
| Parlor Car | $280 | 2 + 1 → 1 + 1 | $160 | 7 |
| Mega Flatbed | $3.75M → $2.62M | 88 → 46 + 31 | $1.69M → $473K | 90 → 216 |
| Night Sleeper | $7.2K → $2.52K | 2 + 5 → 2 + 4 | $3.23K → $280 | 10 → 11 |
| Observation Car | $60K → $30K | 3 + 9 → 2 + 7 | $27K → $3.38K | 12 → 16 |
| Oil Tanker | $72K → $36K | 12 + 6 → 10 + 5 | $32.4K → $4.05K | 30 → 40 |
| Padded Van | $6.16K → $2.16K | 3 → 2 | $2.6K → $230 | 17 → 19 |
| Panorama Dome | $570K → $285K | 7 + 17 → 6 + 15 | $257K → $32.1K | 18 → 36 |
| Passenger Coach | $120 | 1 | $84 | 14 |
| Picnic Coach | $6K → $2.1K | 3 → 2 | $2.7K → $240 | 14 → 15 |
| Royal Dining Salon | $4.5M → $3.15M | 20 + 60 → 18 + 52 | $2.03M → $568K | 6 → 14 |
| Skyline Tourist | $3.75M → $2.62M | 24 + 40 → 21 + 35 | $1.69M → $473K | 24 → 58 |
| Steel Boxcar | $54K → $27K | 12 → 10 | $24.4K → $3.05K | 36 → 49 |
| Steel Commuter | $54K → $27K | 4 + 6 → 3 + 5 | $24.4K → $3.05K | 28 → 38 |
| Steel Flatbed | $60K → $30K | 15 → 12 | $27K → $3.38K | 48 → 65 |
| Steel Sleeper | $66K → $33K | 4 + 9 → 3 + 7 | $29.8K → $3.72K | 14 → 19 |
| Strongbox Car | $90K → $45K | 15 + 9 → 12 + 7 | $40.6K → $5.08K | 16 → 22 |
| Timber Boxcar | $140 | 1 | $96 | 16 |
| Tinker Wagon | $8.4K → $2.94K | 5 + 2 → 4 + 2 | $3.78K → $330 | 8 → 9 |
| Water Tanker | $6.4K → $2.24K | 5 + 2 → 4 + 2 | $2.88K → $250 | 20 → 22 |
| Workshop Car | $675K → $338K | 24 + 24 → 21 + 21 | $304K → $38K | 10 → 20 |

Build materials are listed in the order the game stores them (steel and gears).

## Research (models and milestones)

| Tier | Project | Price | Time |
|---|---|---|---|
| T1 | Iron Hopper | $18K → $6.3K | 22.5 min → 7.5 min |
| T1 | Iron Flatbed | $24K → $8.4K | 30 min → 10 min |
| T1 | Water Tanker | $20K → $7K | 22.5 min → 7.5 min |
| T1 | Tinker Wagon | $24K → $8.4K | 30 min → 10 min |
| T1 | Padded Van | $19.8K → $6.93K | 24.8 min → 8.2 min |
| T1 | Iron Mare | $30K → $10.5K | 30 min → 10 min |
| T1 | Iron Comet | $44K → $15.4K | 37.5 min → 12.5 min |
| T1 | Iron Ox | $44K → $15.4K | 37.5 min → 12.5 min |
| T1 | Rail Telegraph | $60K → $21K | 1 h → 20 min |
| T1 | Iron Coach | $18K → $6.3K | 22.5 min → 7.5 min |
| T1 | Iron Parlor | $22K → $7.7K | 22.5 min → 7.5 min |
| T1 | Night Sleeper | $28K → $9.8K | 30 min → 10 min |
| T1 | Picnic Coach | $18K → $6.3K | 22.5 min → 7.5 min |
| T2 | Steel Boxcar | $240K → $120K | 2.5 h → 20 min |
| T2 | Steel Flatbed | $270K → $135K | 2.5 h → 20 min |
| T2 | Oil Tanker | $300K → $150K | 3 h → 24 min |
| T2 | Strongbox Car | $360K → $180K | 3 h → 24 min |
| T2 | Insulated Van | $264K → $132K | 2.75 h → 22 min |
| T2 | Steel Duke | $360K → $180K | 3 h → 24 min |
| T2 | Steel Arrow | $480K → $240K | 3.5 h → 28 min |
| T2 | Steel Titan | $480K → $240K | 3.5 h → 28 min |
| T2 | Steel Pacer | $450K → $225K | 3.5 h → 28 min |
| T2 | Steel Sprinter | $450K → $225K | 3.5 h → 28 min |
| T2 | Steel Commuter | $240K → $120K | 2.5 h → 20 min |
| T2 | Dining Car | $300K → $150K | 3 h → 24 min |
| T2 | Steel Sleeper | $270K → $135K | 2.5 h → 20 min |
| T2 | Observation Car | $252K → $126K | 2.5 h → 20 min |
| T3 | Diesel-Era Boxcar | $2.25M → $1.12M | 10 h → 48 min |
| T3 | Chemical Tanker | $2.7M → $1.35M | 10 h → 48 min |
| T3 | Armored Vault | $3.3M → $1.65M | 12.5 h → 1 h |
| T3 | Workshop Car | $3M → $1.5M | 12.5 h → 1 h |
| T3 | Climate Van | $2.48M → $1.24M | 11 h → 52.8 min |
| T3 | Diesel Engines | $3.75M → $1.88M | 10 h → 48 min |
| T3 | Diesel Workhorse | $3M → $1.5M | 10 h → 48 min |
| T3 | Diesel Bullet | $3.9M → $1.95M | 12.5 h → 1 h |
| T3 | Diesel Mule | $3.9M → $1.95M | 12.5 h → 1 h |
| T3 | Diesel Ranger | $3.6M → $1.8M | 12.5 h → 1 h |
| T3 | Eco Shunter | $2.7M → $1.35M | 10 h → 48 min |
| T3 | Diesel-Era Coach | $2.25M → $1.12M | 10 h → 48 min |
| T3 | Grand Parlor | $2.7M → $1.35M | 10 h → 48 min |
| T3 | Couchette Sleeper | $2.55M → $1.28M | 10 h → 48 min |
| T3 | Panorama Dome | $2.4M → $1.2M | 10 h → 48 min |
| T4 | Electric-Era Boxcar | $15M → $10.5M | 16 h → 1.2 h |
| T4 | Mega Flatbed | $16.3M → $11.4M | 16 h → 1.2 h |
| T4 | Bullion Vault | $22.5M → $15.7M | 20 h → 1.5 h |
| T4 | Air-Ride Van | $16.5M → $11.5M | 17.6 h → 1.32 h |
| T4 | Electrification | $30M → $21M | 24 h → 1.8 h |
| T4 | Electric Express | $22.5M → $15.7M | 24 h → 1.8 h |
| T4 | Electric Freighter | $22.5M → $15.7M | 24 h → 1.8 h |
| T4 | Metro Sprinter | $20M → $14M | 20 h → 1.5 h |
| T4 | Solar Runner | $17.5M → $12.2M | 20 h → 1.5 h |
| T4 | Electric Commuter | $15M → $10.5M | 16 h → 1.2 h |
| T4 | Royal Dining Salon | $18.7M → $13.1M | 20 h → 1.5 h |
| T4 | Skyline Tourist | $16.3M → $11.4M | 16 h → 1.2 h |

Upgrades inside a project changed by the same tier multipliers (price, materials, time; at least 30 s).

## Locomotive types (later on 2026-12-29)

Speed, acceleration, slots (passenger + cargo) and Rest Minutes. Models that are not listed did not change here.

| Model | Speed | Acceleration | Slots | Rest | Type numbers |
|---|---|---|---|---|---|
| Iron Ox | 14 → 15 | 8 | 1 + 4 | 24 → 22 |  |
| Iron Comet | 21 → 36 | 11 → 19 | 2 + 1 | 19 → 11 |  |
| Iron Terrier | 16 | 10 | 1 + 3 | 19.5 | new, Short wagons ×1.8 |
| Steel Titan | 17 → 15 | 9 | 1 + 6 | 20 → 22 |  |
| Steel Arrow | 26 → 40 | 14 → 22 | 3 + 1 | 15.5 → 10 |  |
| Steel Pacer | 22 → 19.5 | 10 | 3 + 2 | 8.5 | legs: short ×0.85, long ×1.45 |
| Steel Sprinter | 19 → 22 | 20 → 22 | 4 + 1 | 14.5 → 13 | legs: short ×1.35, long ×1, stops ×.3 |
| Steel Terrier | 18 | 12 | 2 + 3 | 16 | new, Short wagons ×1.8 |
| Steel Grandee | 18.5 | 11 | 4 + 1 | 14 | new |
| Diesel Mule | 22 → 23 | 12 | 2 + 7 | 15.5 → 14.5 |  |
| Diesel Bullet | 34 → 57 | 18 → 30 | 4 + 1 | 12 → 7 |  |
| Diesel Ranger | 29 → 25.5 | 14 | 4 + 3 | 6.5 | legs: short ×0.85, long ×1.45 |
| Eco Shunter | 21 → 29 | 13 → 15 | 3 + 2 → 5 + 2 | 10.5 → 9 | cargo ×.8 |
| Diesel Grandee | 33 | 17 | 5 + 1 | 10.5 | new |
| Electric Express | 44 → 65 | 24 → 35 | 5 + 1 | 9 → 6 |  |
| Electric Freighter | 30 → 38 | 16 → 20 | 2 + 9 | 11.5 |  |
| Metro Sprinter | 32 → 36 | 34 → 36 | 7 + 0 | 8.5 → 8 | legs: short ×1.35, long ×1, stops ×.3 |
| Solar Runner | 30 → 31 | 16 → 17 | 4 + 3 → 6 + 3 | 7 | cargo ×.8 |
| Electric Voyager | 35 | 17 | 5 + 3 | 5.5 | new, legs: short ×0.85, long ×1.45 |
| Electric Terrier | 37 | 20 | 3 + 6 | 9.5 | new, Short wagons ×1.8 |
| Electric Grandee | 40 | 21 | 6 + 1 | 8.5 | new |

## Wagon types (later on 2026-12-29)

New models. Prices are the plain wagon's of the tier × the factor (long ones: of the wagon they grew from).

| Model | Room | Comfort / Care | Price | Effect at Lv.0 (+ per level) |
|---|---|---|---|---|
| Iron Combi, Diesel-Era Combi | 28, 95 | 1 | ×1.2 | overload +30% (+1%), speed ×0.95 |
| Iron, Steel, Diesel-Era, Electric-Era Fullback | 23, 39, 80, 134 | 0.7 | ×1.15 | one kind of goods +50% (+1%) |
| Iron, Steel, Diesel-Era, Electric Double-Decker | 24, 42, 79, 317 | 0.57, then 0.53 | ×1.15 | full train +110% (+2%) |
| Steel Grand Sleeper (Long) | 32 | 2.1 | ×1.6 | long ride +40% (+2%) |
| Grand Saloon (Long) | 41 | 3.2 | ×1.6 | luxurious line +20% (+1%) |
| Starlight Sleeper (Long) | 98 | 2.7 | ×1.6 | long ride +55% (+2.5%) |

Changed models:

| What | Before | Now |
|---|---|---|
| Sleepers on legs over 7000 | same bonus at any length | grows in step with the length |
| Night Sleeper | +30% | +40% |
| Dining Car, Royal Dining Salon | +12% (+1%), +20% (+1.5%) | +45% (+1.5%), +40% (+1.5%); levels add no seats; each further salon on the train counts half of the one before |
| Parlors | comfort only | also luxurious line +20% (+1%) |
| Strongbox Car, Armored Vault, Bullion Vault per town level | +4.5% (+0.25%), +3% (+0.15%), +2.5% (+0.15%) | +7% (+0.2%), +6.5% (+0.2%), +6% (+0.15%) |

## Builds: rules and costs changed after the first playtests

| What | Before | Now | Why |
|---|---|---|---|
| Crafting wagons | use every piece of Scrap Steel | work only while storage holds more steel than gears | they ate the steel for the next tier (City Lines: Tier 3 took 12.3 h) |
| Several Dining Salons on one train | all count fully | 100%, 50%, 25% … (`GameBalance.furtherSalonFactor`) | four salons gave +240% on every fare |
| Dining Salons for the First class order | 25% of a full service each | 25%, 12.5%, 6% … | four salons alone were a full first class train |
| Research and build costs from Tier 2 on that were more than 65% steel | mostly or only steel | 60% steel, 40% gears, same total | Freight Baron ran out of steel while gears piled up (Tier 3 took 14.3 h) |
| Grand Tour ranks 3 and 5, pay for its own wagons | +20%, +20% | +15%, +10% | it earned about twice as much as the other builds |

New models with changed build costs (steel + gears): Steel Terrier 35 + 10 → 27 + 18, Electric Terrier 158 + 52 → 126 + 84, Diesel-Era Fullback 31 → 19 + 12, Electric-Era Fullback 72 → 43 + 29, Diesel-Era Combi 32 → 19 + 13.
