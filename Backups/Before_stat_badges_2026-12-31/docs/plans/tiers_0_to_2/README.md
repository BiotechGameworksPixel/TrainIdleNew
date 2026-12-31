# Tiers 0 to 2: ready to build (prepared 2026-12-30, waits until Sarp clearly says to put it into the game)

Design and numbers: `docs/BUILDS.md`, "Calculated values". Everything is in `apply.py` and `varied.py` (build rhythms, late parts, materials; run by `apply.py`); nothing of it is in the game yet.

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
