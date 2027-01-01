# Experimental: one new thing to do in every tier

**Status 2027-01-01: an idea to think about. NOT in the game, NOT part of the tier plan (`docs/GDD.md` 4.6), nothing calculated.** Sarp: "sounds cool plan these but seperately as like experimental I'll have to think more on those". Nobody builds this or puts it into 4.6 before Sarp decides. All names and numbers below are first guesses of ours.

**Why:** a new tier should not only mean bigger numbers. Each one gives the player one new way to earn more, and the ones before stay useful.

**Rules for all five**
- One new thing per tier, explained in one short sentence when the tier's first train is built.
- It lives in windows that exist (map, town card, Fleet manager, Contracts, Builds). New pieces are sprites and prefabs, not UI made by code.
- Nobody has to do it. A player who ignores it gets through the tier, only slower.
- It works the same while the game is closed. Trains never wait for each other.
- It can be switched off in one setting, so each can be tested alone.
- All five together may bring about +10 to 15% income per tier. More would shorten the tiers, as with contracts.

| Tier | New thing | The player thinks about | State |
|---|---|---|---|
| 1 | Town contracts | what does this town want? | fixed contracts are in the game, town orders are planned (`town_orders.md`) |
| 2 | Builds and sectors | which direction, which road next? | builds are in the game, roads opened by use are in the plan (GDD 4.6) |
| 3 | Connections | where should my lines meet? | new |
| 4 | Grand project | which region do I make great? | new |
| 5 | Combining two builds | which two strengths fit together? | new |

## Tier 1: town contracts
- The first order comes right after the first Tier 1 train and asks for something the starting line doesn't bring.
- Nothing more to design here than in `town_orders.md`.

## Tier 2: builds and sectors
- The Builds page opens, and the map shows the first closed roads with what opens them: contracts of the town next to them, and stops there.
- New here: each closed road names the build it suits best, so both choices are made together.

## Tier 3: connections (the one to try first)
- Sarp, 2027-01-01: moving lines around for better meeting points is "cool", not too much to manage.
- **Rule:** two lines that stop in the same town are connected there. Both earn a bonus in that town if they fit together.
- **What fits:** lines that do different jobs. A short line feeds a long one, and freight and passengers don't get in each other's way.

  | Pair | Why | First guess |
  |---|---|---|
  | short passenger line + long passenger line | commuters change to the long train | +20% on passengers in that town for both |
  | freight line + freight line with other goods | goods are loaded from one train to the other | +20% on freight in that town for both |
  | passenger line + freight line | no exchange, but no crowding | as today |
  | two lines of the same kind | they want the same people | crowded, as today |

- **Limits:** each line counts one connection per town and at most two in all. So five lines give a handful of good knots and not everything in one town.
- **Against today's rule:** lines that share a town split its traffic ("busy towns"). That stays. The connection bonus is bigger than that loss only for pairs that fit.
- **On screen:** a small link mark on the town on the map, one line on the town card ("Connected: Line 1 and Line 3, +20%"), and the gain in the line preview before the player saves a route.
- **In the code:** works out from the lines like `FleetManager.GetTraffic`, so live trips, time away and the estimate use the same number. Nothing to save.
- **Risk:** the best network could be the same in every game. Different town wishes and the limit of two should prevent that. The playtest has to show it.

## Tier 4: a grand project per region
Sarp, 2027-01-01: "more like a region thingie". Our reading: region = the four sectors of Pine Valley, which Sarp called regions before. The project belongs to the whole region, not to one town.

- The player picks a region. **All its towns help build:** what trains bring to any of them counts. Only one project runs at a time, over about three days. Later the other regions can get theirs too, so a game can end up with all four.
- Three stages. Each finished stage shows on the strip and gives a part of the bonus, so there is something to see on the way.

  | Region | Leans to | Project | Needs | Lasting bonus in all its towns (first guess) |
  |---|---|---|---|---|
  | Lakeshore | City Lines | Grand Station | passengers | shorter stops and more room for lines before a town gets crowded |
  | Quarryside | Freight Baron | Freight Harbour | cargo, one kind of goods per stage | more pay for freight brought there |
  | Southfields | Special Carrier | Secure Depot | valuables, liquids or fragile goods | more special orders |
  | High Moors | Grand Tour | Grand Hotel | passengers from long rides | more pay for comfortable rides |

- Any build can do any project. Its own one goes quickest.
- **Watch out:** regions are mixed on purpose, so that a train isn't good in one of them only (Sarp, 2026-12-30). So the bonus is small, and it counts for every train that stops there, also for lines that only pass through the region.
- A region has to be open first. That fits the roads that open by use.
- Freight Baron has no models of its own in Tier 4 in the plan. The harbour gives it something to do in exactly that tier.
- It fills the empty day the calculation found in Tier 4.
- Deliveries count on top of their pay. Nothing is taken away and nothing expires.
- **In the code:** a saved entry per region with stage and progress, counted from the same events as contracts. Older saves start without one.
- **Art:** 4 buildings with 3 stages each, 12 pictures. To try it, one building is enough. Open: in which town of the region it stands on the strip.

## Tier 5: combining two builds
- With all four builds open, the player picks a second one beside the main one. The pair gets one bonus that neither has alone.

  | Pair | Plays like (first guess) |
  |---|---|
  | City Lines + Freight Baron | freight wagons no longer slow down stops on short lines |
  | City Lines + Grand Tour | short lines fill the long trains, connections count more |
  | City Lines + Special Carrier | small urgent deliveries on fast trains |
  | Freight Baron + Special Carrier | one train carries bulk and valuables without losing pay |
  | Freight Baron + Grand Tour | long trains with both halves full |
  | Grand Tour + Special Carrier | long trips without a stop pay more for both |

- **Changing the second build is not free** (Sarp, 2027-01-01). First guess: the same price as changing a build today, in minutes of income.
- **Open:** how it fits the five build points. Today a player can already split them over two paths (3 + 2).

## How to try them out
1. Calculate connections on the real map with five lines: how much do good knots bring, and do the four builds want different ones?
2. If that is fun on paper, build only connections in a project copy and let the playtest bot run with and without them.
3. Then one grand project (Grand Station) the same way.
4. Combining builds last. It needs Tier 5, which Sarp hasn't decided on.

## Sarp's answers (2027-01-01)
1. Moving lines around for a better meeting point: cool, not too much.
2. The grand project belongs to a region, not to a town.
3. The second build in Tier 5 is not free to change.

Still open: whether and when any of this is calculated or built, and whether Tier 5 comes at all.
