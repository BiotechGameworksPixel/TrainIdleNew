# Plan: longer contracts that are worth a detour (town orders)

**Status 2027-01-01: NOT in the game, nothing changed yet.** Paused because Sarp's usage limit was close. Go on only when Sarp says so. Nothing here has been calculated or tested.

**Sarp's words:** "Contracts shouldn't be a easy to complete, they should get longer by the progression. So the player will try to opt out of the max gain route to include" (the sentence stops there). Our reading: to include the towns the contract asks for. Asked in the project chat, not answered yet.

## Design (ours)
1. **Town orders**, a new kind of contract beside the 23 fixed ones, shown in the same Contracts window.
   - An order asks for freight, passengers, or (from Tier 3) one kind of goods, brought to **one town that none of the player's lines serves**. If every open town is served, the least served one.
   - Only open towns that the player's trains can reach. Arrivals at any other town don't count.
   - No deadline and no accept button. It counts by itself, also while away. An order without any progress is made anew when the player reaches the next tier.
   - Size and pay are worked out once, when the order appears, from the player's own trains, and saved with it. So they follow any income curve.
     - size = minutes of work x what the best suited train brings there per minute on a good line through that town
     - pay = (income lost by the detour + premium x that train's normal income) x minutes of work
     - prefer towns where the detour costs about 5 to 60% of that train's income
   - After a claim there is a pause before the next order.
2. **Fixed contracts that name a town count only there:** Cedar Falls Sawmill Orders and Summit Lodge Grand Opening count deliveries anywhere today. Progress in older saves stays.
3. **Longer fixed contracts:** the ones that count deliveries or passengers, after looking at when the playtest bot finishes them.

## Table (one asset, one row per tier; first guesses)

| Tier | Minutes of work, today's game | Minutes, tier climb plan (GDD 4.6) | Premium on one line | Orders at once |
|---|---|---|---|---|
| 1 | 15 | 5 | 30% | 1 |
| 2 | 45 | 60 | 35% | 2 |
| 3 | 120 | 300 | 40% | 2 |
| 4 | 240 | 600 | 50% | 3 |
| 5 | - | 840 | open | open |

Checked with the thread that plans the tiers: the plan's lengths fit its research times. **All orders together should bring about +10% of the whole railway's income.** By its calculation +5, +10 and +20% move "everything maxed" from day 16.8 to 15.8, 15.2 and 14.8. Three orders at once without a pause would be about +30%, too much, so the pause has to hold the average near +10%. XP: yes, tied to the minutes of work.

## Connection with the tier plan (GDD 4.6, not in the game)
Sarp wants roads to open by using them instead of paying: finished contracts of the towns, and trains that stop there. So an order in an open town next to a closed road or sector should count towards opening it, and so should stops in that town. Orders themselves still ask only for open towns. This applies only if the tier plan is built; today sectors cost money.

## Where it goes in the code
- `QuestObjective` (QuestDef.cs): an optional town. `QuestManager.OnResourceDelivered` and `OnPassengersTransported` compare it with the event's `StationId`, which both events already have. No new ObjectiveType needed.
- Town orders: a class of their own with their own save key, registered in `GameContext` after Fleet, Access and Quests. Older saves have no such entry and start without orders.
- Detour: `FleetManager.Sketch` + `EstimateLine(train, line)`, lines checked with `NetworkAccess.ValidateRouteAccess`. `PlaytestBot.Lines()` and `DoRoute` show how to go through the possible lines.
- Settings asset linked in `GameBalance`, like `OccurrenceSettings`.
- Window: `QuestsPanel` and `Stat.RewardsBeside` take a `QuestDef` today and need to take an order too. Also the red mark (`WidgetHudController`), `WelcomePanel`, `DebugMenu`, and XP in `ManagerProgression.OnQuestCompleted`.
- Names up to about 26 letters, goal lines up to about 40.

## Steps
1. Back up the files to `Backups/Before_town_orders_<date>/`.
2. Calculate detour, size and pay for typical fleets of Tiers 1 to 4, then set the table.
3. Town on the objective, fixed contracts, town orders, window.
4. Tests: size and pay, counting only at the right town, away time, saving, an older save with contracts in progress, and the full run. Playtest bot with a player that follows orders and one that ignores them (about +10%).
5. Play mode on a copy of Sarp's save. Update GDD section 6 and ARCHITECTURE.
