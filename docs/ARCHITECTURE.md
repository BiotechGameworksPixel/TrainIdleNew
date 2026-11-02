# Train Idle – Architecture (Phase 0, Phase 1 & Phase 2)

## Platform Target: PC / Steam Bottom-of-Screen Desktop Widget

- **Always ticking in background:** `PlayerSettings.runInBackground = true` and `Application.runInBackground = true` so trains run continuously while the player works in other desktop windows.
- **Desktop Overlay Window (`DesktopWidgetWindow`):**
  - On Windows standalone (`UNITY_STANDALONE_WIN && !UNITY_EDITOR`), docks a borderless (`WS_POPUP`), always-on-top (`WS_EX_TOPMOST`), DWM-transparent (`DwmExtendFrameIntoClientArea`) window across the primary monitor's work area (`SPI_GETWORKAREA`, sitting right above the Windows taskbar).
  - Dynamically toggles `WS_EX_TRANSPARENT` click-through whenever the cursor is above the bottom train strip / right mini-map / expanded management drawer, so clicking desktop icons above the train passes straight through to Windows.
  - Press **F11** (or click **Sky / Alpha** in the management drawer) to switch between desktop overlay and standard windowed mode.
  - Requires `PlayerSettings.preserveFramebufferAlpha = true`, `PlayerSettings.useFlipModelSwapchain = false`, and `Camera.allowHDR = false` (configured automatically by `TrainIdle ▸ Setup ▸ Configure PC Desktop Widget Settings`).

## Assemblies (`Assets/_Project/Scripts`)

```
TrainIdle.Core    pure game-agnostic infrastructure (BigNumber, EventBus, TickSystem, OfflineProgress, Save)
      ▲
TrainIdle.Data    ScriptableObject definitions (LocomotiveDef, WagonDef, StationDef, TrackDef, RegionDef, GameBalance, ...)
      ▲
TrainIdle.Game    runtime simulation, desktop window controller, and temporary widget UI
      ▲
TrainIdle.Editor  editor setup, database & balance tools   TrainIdle.Tests.EditMode  unit tests (60 tests)
```

## Core, Phase 1 & Phase 2 Systems

| System | Purpose |
|---|---|
| `BigNumber` | Money/resource values beyond `double` range, 14 significant digits, JSON-serializable. |
| `EventBus` | Typed struct events (`EventBus.Publish/Subscribe`) decoupling simulation from UI. |
| `TickSystem` + `ISimulated` | Fixed-step live simulation + bounded-step `FastForward` for offline catch-up. |
| `SaveSystem` / `SaveManager` | Atomic JSON save with `.bak` fallback and per-module `ISaveable` snapshots. |
| `TravelProfile` | Analytic accelerate → cruise → brake curve (`PositionAt`, `SpeedAt`, and exact inverse `TimeAtPosition`); step-size independent. |
| `RailNetwork` | Station & track graph, `PingPong` (`A ↔ B ↔ C`) and `Loop` (`A → B → C → A`) route validation. |
| `TrainStats` | Aggregates locomotive & wagon capacities, weighted comfort, level scaling, wear rate (`LocomotiveRole.SelfSustaining` & per-wagon slots), and `StatModifier`s. |
| `DevelopmentManager` | Persists cumulative cargo delivered per station (Town Development levels & payout multiplier) and per region (Welfare & Railroad levels), publishing `TownLevelChanged` and `RegionWelfareChanged`. |
| `FleetManager` | Simulates trains across segments & docking, pays passenger/cargo trip + passive income (with region volume/luxury suitability, scenic bonus, and town development bonus), tracks piecewise-linear distance wear & mid-leg breakdown halts, handles proactive repair / Station Auto-Repair (`@50%` discount) / Check-Up Overhaul (`+speed`, `0.5x` wear), upgrades, wagon shop, and `SetWallStatus`. |
| `TrainWidgetHud` / `BottomStripWorldView` / `MiniMapWidgetView` | Temporary placeholder bottom-of-screen widget visuals & buttons (2 UI modes + 3 map zoom states + condition/repair/set-wall/welfare HUD), isolated in `TrainIdle.Game.UI` so final art/prefabs can replace them cleanly. |
| `EconomyBalanceWindow` | UI Toolkit EditorWindow (`TrainIdle ▸ Balance ▸ Economy & Curve Simulator`) evaluating per-level upgrade costs, gross/wear/net income per minute, payback time, headless playthrough-to-wall simulation, and CSV export. |

## Editor Menu (`TrainIdle`)

- `TrainIdle ▸ Balance ▸ Economy & Curve Simulator` – Opens the UI Toolkit economy curve evaluator, playthrough-to-wall simulator, and CSV exporter.
- `TrainIdle ▸ Setup ▸ Create Bootstrap Scene` – Configures PC widget settings, generates starter data assets, rebuilds `DefinitionDatabase`, and builds `Scenes/Bootstrap.unity`.
- `TrainIdle ▸ Setup ▸ Generate Starter Content (Phase 1)` – Creates/updates starter sets, locomotives (including `Loco_EnduranceSwitcher`), wagons, stations, tracks, region, and `GameBalance.asset`.
- `TrainIdle ▸ Setup ▸ Configure PC Desktop Widget Settings` – Applies `PlayerSettings` for background execution and DWM alpha transparency.
- `TrainIdle ▸ Definitions ▸ Rebuild Database` – Scans all `GameDefinition` assets into `DefinitionDatabase.asset` and validates IDs.
- `TrainIdle ▸ Save ▸ Delete Save File / Open Save Folder`
