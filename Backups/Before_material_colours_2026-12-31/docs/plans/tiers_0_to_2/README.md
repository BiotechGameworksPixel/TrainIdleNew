# Tiers 0 to 2: ready to build (prepared 2026-12-30, waits until Sarp clearly says to put it into the game)

**In the game since 2026-12-31.** Don't run `apply.py --apply` again; change the game's files directly. State before: `Backups/Before_Tiers0to2_2026-12-31_1710`.

Design and numbers: `docs/BUILDS.md`, "Calculated values". Everything is in `apply.py`, `varied.py` and `special.py` (Special Carrier; build rhythms, late parts, materials; run by `apply.py`); nothing of it is in the game yet.

1. Ask for a turn in Unity. Unity must not be in Play mode and nobody else may be saving scripts.
2. `python docs/plans/tiers_0_to_2/apply.py` checks that every edit still fits and compiles a copy. If another change got in the way, it names the place; fix that edit in the script.
3. `python docs/plans/tiers_0_to_2/apply.py --apply` backs up to `Backups/Before_Tiers0to2_<date>/` and writes.
4. Let Unity import and compile, read the console.
5. Run the EditMode tests (only if Sarp allows tests by then). New ones: `TierPlanTests`. Likely to need new limits: the two Tier 0 wall times in `PacingRegressionTests` (the first track is much shorter).
6. Look at it in the game on a spare save slot: the four new contracts, a project waiting in line (also after closing the game), the longer rows on the Builds page and the longer message when opening a sector (do they fit?), Builds tab before and after Iron Mare, a locked town in each sector (two clicks open a sector), the "New ground" line in the Research window.
7. Playtests: done in a copy outside Unity (`--to <copy>`), results in `docs/BUILDS.md`. Weakest numbers: Tier 1 income, the three lines before Steel Duke, know-how needed (4 and 8).
8. Update the GDD, `docs/BUILDS.md` ("not in the game" notes) and the roadmap.

Tiers 3 and 4 keep their numbers (checked on paper, see `docs/BUILDS.md`). The menu items that rebuild Manager levels or trees still hold the old numbers, so don't use them.
Existing saves: models, towns, trains and build ranks stay. Research slots do not: up to three fewer (now 2 + levels 3 and 7).

Graphs of the plan: `page/index.html` (made by `page/build.py` from `page/playtests.json`, `page/materials.py` and `page/template.html`).

## Timings for a 3-hour demo (2026-12-31, only in a copy)

`python docs/plans/tiers_0_to_2/demo.py <folder of a copy that already has the plan>` makes Tier 1 and Tier 2 shorter and cheaper for a demo build. The game itself keeps the normal timings. Bot, four builds, a glance every 6, 8 and 10 minutes: direction after 18 min, first Steel Duke train after 55 to 93 min, the build's own Tier 2 locomotive after 1 h 42 to 2 h 30, the first Tier 3 train only after 3 h 07 or later, so Diesel Engines can be the teaser at the end. Not played by a person yet. A demo build still needs an end screen and a stop at Tier 3.
