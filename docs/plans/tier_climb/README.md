# Tier climb: mastering a tier (planned, NOT in the game)

Sarp, 2027-01-01: numbers only, no Unity, nothing goes into the game yet. The rules are in `docs/GDD.md`, section 4.6.

- `model.py`: the number model of the third calculation and all starting values. `python model.py` prints the comparisons. Time is real time, so nights and overnight researches count. `PLAYERS` holds the kinds of players, `BUILDS` the four builds, `OPEN` which build has trains in which tier.
- **Still to calculate:** fleet buff by the lowest tier, 1 to 3 upgrades each for locomotives and wagons instead of 7, all pickable in any order, no paid road projects (see GDD 4.6). Only when Sarp says to go on.
- `tree.py`: subtiers per column and tier, connections, and which pictures exist. It checks itself against `model.py`.
- `export.py` writes `data.json` (a few seconds), `build.py` puts it into `template.html` and writes `index.html` (the graph page).
- `loco_types.py`: how different the locomotive types are on six kinds of lines, today (read from the game files) and with first stronger values (`PLAN`, not balanced yet: the Heavy Hauler is still too weak in Tier 4).
- `second_calculation/`: the plan before (three steps in every column, a tier in hours) with the test of the fun ideas (`fun.py`).
- Left out: repairs, contracts, random events, towns and sectors, small level-ups, switching builds. A train's wagons count as one, a build has one locomotive and one wagon column.
- The prices are made for the model. They need the real playtest (bot in a project copy) before they go into the game.
- Report of the fun research: https://claude.ai/artifact/W56rtxkkHcRE6VGxF3rcLS
