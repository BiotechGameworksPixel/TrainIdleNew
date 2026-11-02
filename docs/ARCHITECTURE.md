# Train Idle – Architecture (Phase 0 & Phase 1)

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
TrainIdle.Editor  editor setup & database tools       TrainIdle.Tests.EditMode  unit tests (50 tests)
```

## Core & Phase 1 Systems

| System | Purpose |
|---|---|
| `BigNumber` | Money/resource values beyond `double` range, 14 significant digits, JSON-serializable. |
| `EventBus` | Typed struct events (`EventBus.Publish/Subscribe`) decoupling simulation from UI. |
| `TickSystem` + `ISimulated` | Fixed-step live simulation + bounded-step `FastForward` for offline catch-up. |
| `SaveSystem` / `SaveManager` | Atomic JSON save with `.bak` fallback and per-module `ISaveable` snapshots. |
| `TravelProfile` | Analytic accelerate → cruise → brake curve; exact and step-size independent. |
| `RailNetwork` | Station & track graph, `PingPong` (`A ↔ B ↔ C`) and `Loop` (`A → B → C → A`) route validation. |
| `TrainStats` | Aggregates locomotive & wagon capacities, weighted comfort, level scaling, and `StatModifier`s. |
| `FleetManager` | Simulates trains across segments & docking, pays trip + passive cargo income, handles upgrades, wagon shop, and routes. |
| `TrainWidgetHud` / `BottomStripWorldView` / `MiniMapWidgetView` | Temporary placeholder bottom-of-screen widget visuals & buttons (2 UI modes + 3 map zoom states), isolated in `TrainIdle.Game.UI` so final art/prefabs can replace them cleanly. |

## Editor Menu (`TrainIdle`)

- `TrainIdle ▸ Setup ▸ Create Bootstrap Scene` – Configures PC widget settings, generates starter Phase 1 data assets, rebuilds `DefinitionDatabase`, and builds `Scenes/Bootstrap.unity`.
- `TrainIdle ▸ Setup ▸ Generate Starter Content (Phase 1)` – Creates/updates starter sets, locomotive, wagons, stations, tracks, region, and `GameBalance.asset`.
- `TrainIdle ▸ Setup ▸ Configure PC Desktop Widget Settings` – Applies `PlayerSettings` for background execution and DWM alpha transparency.
- `TrainIdle ▸ Definitions ▸ Rebuild Database` – Scans all `GameDefinition` assets into `DefinitionDatabase.asset` and validates IDs.
- `TrainIdle ▸ Save ▸ Delete Save File / Open Save Folder`
