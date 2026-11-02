# Train Idle – Architecture (Phase 0, Phase 1, Phase 2, Phase 3 & Pixel-Art Scene/Prefab Pipeline)

## Platform Target: PC / Steam Bottom-of-Screen Desktop Widget

- **Always ticking in background:** `PlayerSettings.runInBackground = true` and `Application.runInBackground = true` so trains run continuously while the player works in other desktop windows.
- **Desktop Overlay Window (`DesktopWidgetWindow`):**
  - On Windows standalone (`UNITY_STANDALONE_WIN && !UNITY_EDITOR`), docks a borderless (`WS_POPUP`), always-on-top (`WS_EX_TOPMOST`), DWM-transparent (`DwmExtendFrameIntoClientArea`) window across the primary monitor's work area (`SPI_GETWORKAREA`, sitting right above the Windows taskbar).
  - Dynamically toggles `WS_EX_TRANSPARENT` click-through whenever the cursor is above the bottom train strip / right mini-map / expanded management drawer, so clicking desktop icons above the train passes straight through to Windows.
  - Press **F11** (or click **Sky / Alpha** in the management drawer) to switch between desktop overlay and standard windowed mode.
  - Requires `PlayerSettings.preserveFramebufferAlpha = true`, `PlayerSettings.useFlipModelSwapchain = false`, `QualitySettings.antiAliasing = 0`, and `Camera.allowHDR = false` / `Camera.allowMSAA = false` (configured automatically by `TrainIdle ▸ Setup ▸ Configure PC Desktop Widget Settings`).

## Pixel-Art Asset, Prefab & Scene-First UI Pipeline

- **Auto Pixel-Art Import (`PixelArtSpritePostprocessor`):**
  - Any brand-new texture dropped anywhere under `Assets/_Project/Art/` is automatically imported as `TextureImporterType.Sprite`, `FilterMode.Point`, `mipmapEnabled = false`, `TextureImporterCompression.Uncompressed` (RGBA32), `spritePixelsPerUnit = 16f` so pixel art never looks blurry or compressed.
  - Existing textures and artist overrides (`importSettingsMissing == false`) are never clobbered.
- **Placeholder Pixel-Art Sprites (`Assets/_Project/Art/...`):**
  - `Sprites/Trains/`: `Spr_Loco_RedTankEngine.png`, `Spr_Loco_EnduranceSwitcher.png`, `Spr_Wagon_PassengerCoach.png`, `Spr_Wagon_LuxuryParlor.png`, `Spr_Wagon_TimberBoxcar.png`, `Spr_Fx_SteamPuff.png`.
  - `Sprites/World/`: `Spr_Station_Depot.png`, `Spr_Bg_Mountain.png`, `Spr_Bg_Cloud.png`, `Spr_Bg_PineTree.png`, `Spr_Bg_GrassStrip.png`, `Spr_Bg_RailTie.png`, `Spr_Bg_SteelRail.png`, `Spr_World_GroundSalvage.png`.
  - `Sprites/Items/`: `Spr_Res_GeneralCrates.png`, `Spr_Res_ResinLumber.png`, `Spr_Res_ScrapSteel.png`, `Spr_Res_BrassGears.png`.
  - `UI/`: 9-slice UI panels/cards/buttons/device bezel (`Spr_UI_Panel9Slice.png`, `Spr_UI_Card9Slice.png`, `Spr_UI_Button9Slice.png`, `Spr_UI_DeviceFrame9Slice.png`) plus `Spr_Map_PineValleyBg.png`, `Spr_Map_StationPin.png`, `Spr_Map_TrainMarker.png`.
  - Existing `.png` files on disk are **never overwritten** unless explicitly reset via `TrainIdle ▸ Art & Prefabs ▸ Force Reset Placeholder Pixel Art PNGs`.
- **Modular Prefabs (`Assets/_Project/Prefabs/...`) & Pre-Built Scene (`Bootstrap.unity`):**
  - `Prefabs/Trains/`: `PF_LocomotiveView.prefab` (`LocomotiveVisualView`), `PF_WagonView.prefab` (`WagonVisualView`).
  - `Prefabs/World/`: `PF_StationDepotView.prefab` (`StationVisualView`), `PF_GroundPickupView.prefab` (`GroundPickupVisualView`), `PF_BottomTrainStrip.prefab` (`BottomStripWorldView`).
  - `Prefabs/UI/`: `PF_MapStationPin.prefab` (`MapStationPinView`), `PF_MiniMapDevice.prefab` (`MiniMapWidgetView`), `PF_CompactHudPill.prefab`, `PF_FullManagementDrawer.prefab` (2-tab Fleet/Routes & Cargo/Storage/Quests drawer), `PF_WagonListRow.prefab` (`WagonRowItemView`), `PF_ShopWagonButton.prefab` & `PF_RouteStopButton.prefab` (`ActionButtonItemView`), `PF_CargoStackRow.prefab` (`CargoStackRowView`), `PF_QuestRow.prefab` (`QuestRowItemView`).
  - All composite and leaf prefabs are instantiated directly inside `WidgetCanvas` in `Assets/_Project/Scenes/Bootstrap.unity` with wired `[SerializeField]` Inspector slots — visible, selectable, and draggable in Edit Mode before pressing Play.

## Assemblies (`Assets/_Project/Scripts`)

```
TrainIdle.Core    pure game-agnostic infrastructure (BigNumber, EventBus, TickSystem, OfflineProgress, Save)
      ▲
TrainIdle.Data    ScriptableObject definitions with gameplay stats + pixel-art visual fields
      ▲
TrainIdle.Game    runtime simulation, desktop window controller, and [SerializeField] scene/prefab widget UI
      ▲
TrainIdle.Editor  Content & UI Hub, pixel-art/prefab builders, setup & balance tools   TrainIdle.Tests.EditMode  unit tests (68 tests)
```

## Core, Phase 1, Phase 2 & Phase 3 Systems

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
| `InventoryManager` | Persists global **Universal Storage** (`ISaveable`), enforces shared per-train cargo hold weight between `Delivery` and `UpgradeMaterial` stacks, supports `+10%` mid-route **Overloading** (`overloadBufferRatio`) with automatic lowest-value-per-weight `Delivery` jettison beyond max overload, handles docked Store/Withdraw transfers, and spends Universal Storage materials for crafting, upgrades, and contract turn-ins. |
| `FleetManager` | Simulates trains across segments & docking, auto-restocks station `Supplies` (`Delivery` items) into free normal cargo weight, unloads `Delivery` stacks on arrival for money (including `+25%` `demandedDeliveryBonus` when matching `StationDef.Demands`) & Town/Region Welfare credit, processes `autoStoreMaterialsAtStop` / `storeMaterialsNextStop`, tracks exact `double` piecewise-linear distance wear & mid-leg breakdown halts, and enforces money + material costs on upgrades and wagon crafting. |
| `EncounterManager` | Spawns clickable trackside salvage crates (`ActiveGroundPickup`) scrolling along the bottom rails, triggers data-driven 2-choice `TravelEventDef` encounters that never freeze an AFK desktop-widget train (auto-resolving safe Choice B on expiry), and rolls bounded offline salvage into Universal Storage on `OfflineProgressApplied`. |
| `QuestManager` | Persists active & completed `QuestDef` contracts (`DeliverResource`, `GatherResource` milestone & turn-in modes, `TransportPassengers`, `UpgradeAnyTrain`, `ReachWelfareLevel`), prerequisite chains, Conductor XP, and money + Universal Storage resource rewards. |
| `TrainWidgetHud` / `BottomStripWorldView` / `MiniMapWidgetView` | `[SerializeField]` scene-and-prefab-driven widget controllers binding pre-built Scene UI, 2-tab Management Drawer (`Fleet, Maintenance & Routes` ↔ `Cargo, Storage & Quests`), trackside salvage pickups, train/wagon/depot visuals, parallax tiles, and draggable mini-map city pins without overriding Edit-Mode layout tweaks. |
| `ContentAndUiHubWindow` | Centralized UI Toolkit EditorWindow (`TrainIdle ▸ Content & UI Hub`) for live Inspector editing & creation of all Trains, Wagons, Cities, Regions, Tracks, Sets, Resources, Quests, Travel Events, GameBalance, Scene UI & Drawer Tab preview toggling, Map Pin syncing, and bulk `.ttf`/`.otf` Pixel Font swapping. |
| `EconomyBalanceWindow` | UI Toolkit EditorWindow (`TrainIdle ▸ Balance ▸ Economy & Curve Simulator`) evaluating per-level upgrade costs, gross/wear/net income per minute, payback time, headless playthrough-to-wall simulation, and CSV export. |

## Editor Menu (`TrainIdle`)

- `TrainIdle ▸ Content & UI Hub` – Unified dashboard for editing/creating all Trains, Wagons, Cities, Regions, Tracks, Sets, GameBalance, Scene UI, Prefabs, and Pixel Fonts.
- `TrainIdle ▸ Balance ▸ Economy & Curve Simulator` – Economy curve evaluator, playthrough-to-wall simulator, and CSV exporter.
- `TrainIdle ▸ Art & Prefabs ▸ Generate Missing Placeholder Pixel Art` – Generates any missing `.png` sprites under `Assets/_Project/Art/` without overwriting existing files.
- `TrainIdle ▸ Art & Prefabs ▸ Rebuild UI & Train Prefabs` – Rebuilds modular `.prefab` assets under `Assets/_Project/Prefabs/`.
- `TrainIdle ▸ Setup ▸ Create Bootstrap Scene` – Configures PC widget settings, ensures starter data & sprites, rebuilds Prefabs & `DefinitionDatabase`, and populates `Scenes/Bootstrap.unity` with live Prefab instances.
- `TrainIdle ▸ Setup ▸ Ensure Starter Content & Pixel Sprites` – Ensures starter assets & fallback sprites exist while preserving custom stats and custom sprites.
- `TrainIdle ▸ Definitions ▸ Rebuild Database` – Scans all `GameDefinition` assets into `DefinitionDatabase.asset` and validates IDs.
- `TrainIdle ▸ Save ▸ Delete Save File / Open Save Folder`
