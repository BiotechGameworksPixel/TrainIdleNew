# Balance changes, 2026-12-30: sectors

The town table is in `docs/GDD.md`, section 6. Originals: `Backups/Before_sectors_2026-12-30/`.

## What towns pay

| What | Before | Now |
|---|---|---|
| Bonus for a town's order (`TownServices.asset`) | 15% | 22% (+1.5% per town level as before) |
| Second order from town level | 3 | 2 |
| Factor: commuter trains, night trains, liquids | 0.6, 1.2, 1.4 | 0.8, 1, 1 |
| Factor: valuables, fragile goods | 1.2, 1.2 | 1.8, 1.8 |
| Willow Bend, Eastbrook Market, Sunnyside | buy lumber only | also buy crates, so freight sells inside Southfields |

## Trains and ranks

| What | Before | Now |
|---|---|---|
| Room: Steel Grand Sleeper, Grand Saloon, Starlight Sleeper | 32, 41, 98 | 30, 37, 66 |
| Room: Panorama Dome, Skyline Tourist | 36, 58 | 32, 48 |
| Room: Diesel-Era, Electric Double-Decker | 79, 317 | 88, 355 |
| Room: Electric-Era Fullback, Mega Flatbed | 134, 216 | 154, 248 |
| Room: Insulated Van, Climate Van | 32, 66 | 42, 90 |
| Room: Strongbox Car, Armored Vault | 22, 48 | 32, 54 |
| Eco Shunter | 5 + 2 wagons | 5 + 3 |
| Grand Tour rank 3 and 5, passenger pay | +15%, +10% | +5%, +5% |

## Result

Widget worker, one run per build, money per minute at the end of day 3 (`docs/playtests/2026-12-30-sectors/`). One run is noisy: only trust big gaps.

| Build | Before | Now |
|---|---|---|
| Freight Baron | 10.3M | 11.1M |
| City Lines | 9.6M | 10.1M |
| Grand Tour | 12.5M | 10.5M |
| Valley Builder | 5.8M | 10.2M |
| Freight + Valley | 7.1M | 8.5M |

Freight Baron ran before the last Grand Tour rank and wagon cuts, City Lines and Grand Tour before the last Armored Vault cut. None of the three used the wagon that was cut last. Not run again: City + Tour, Tour + Valley, and the Casual and Engaged players.

Tests: the full run gave 479 passed, 1 failed, 1 skipped. The failure was the best Tier 3 fleet using only two locomotives, because the Armored Vault was too strong (70, now 54). After that change 43 tests on towns, sectors, builds and fleets passed. The full run was not repeated.
