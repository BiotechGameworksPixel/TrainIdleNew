# Train Idle – Architecture (Phase 0–5b, Widget HUD, Research & Pixel-Art Scene/Prefab Pipeline)

## Platform Target: PC / Steam Bottom-of-Screen Desktop Widget

- **Always ticking in background:** `PlayerSettings.runInBackground = true` and `Application.runInBackground = true` so trains run continuously while the player works in other desktop windows.
- **Desktop Overlay Window (`DesktopWidgetWindow`):**
  - On Windows standalone (`UNITY_STANDALONE_WIN && !UNITY_EDITOR`), docks a borderless (`WS_POPUP`), always-on-top (`WS_EX_TOPMOST`), DWM-transparent (`DwmExtendFrameIntoClientArea`) window across the primary monitor's work area (`SPI_GETWORKAREA`, sitting right above the Windows taskbar).
  - Dynamically toggles `WS_EX_TRANSPARENT` click-through whenever the cursor is over a registered HUD rect (left rail, strip, train rail, control panel, map, open panel — `SetHitRegions`), so clicking desktop icons above the train passes straight through to Windows.
  - Press **F11** (or **Settings ▸ Desktop preview / overlay**) to switch between desktop overlay and standard windowed mode.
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
  - `Prefabs/UI/`: `PF_MapStationPin.prefab` (`MapStationPinView`), `PF_MiniMapDevice.prefab` (`MiniMapWidgetView`), plus `Prefabs/UI/Widget/`: `PF_UiListRow`, `PF_LeftRail`, `PF_TrainRail`, `PF_ControlPanel` and `PF_Panel_{Profile,Shop,Quests,Settings,Inventory,Train,Route}` (built by `WidgetHudBuilder`).
  - All composite and leaf prefabs are instantiated directly inside `WidgetCanvas` in `Assets/_Project/Scenes/Bootstrap.unity` with wired `[SerializeField]` Inspector slots — visible, selectable, and draggable in Edit Mode before pressing Play.

## Assemblies (`Assets/_Project/Scripts`)

```
TrainIdle.Core    pure game-agnostic infrastructure (BigNumber, EventBus, TickSystem, OfflineProgress, Save)
      ▲
TrainIdle.Data    ScriptableObject definitions with gameplay stats + pixel-art visual fields
      ▲
TrainIdle.Game    runtime simulation, desktop window controller, and [SerializeField] scene/prefab widget UI
      ▲
TrainIdle.Editor  Content & UI Hub, pixel-art/prefab builders, setup & balance tools, headless test runner   TrainIdle.Tests.EditMode  unit + pacing tests (87 tests)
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
| `TrainStats` | Aggregates locomotive & wagon capacities, weighted comfort, level scaling, wear rate (`LocomotiveRole.SelfSustaining` & per-wagon slots), the locomotive's `ConditionFloor`, and `StatModifier`s. |
| `NetworkAccess` | Phase 4 unlock rules, derived from Welfare + claimed contracts (no save data): stations open at `StationDef.requiredWelfareLevel` and/or after `unlockQuests`; tracks need both stations open and `TrackDef.requiredRailLevel`; locomotives need `LocomotiveDef.RequiredRailLevel` and the region's biome. `ValidateRouteAccess` is enforced by `FleetManager.TrySetRoute`; `Get…LockReason` returns player-facing text; publishes `StationUnlocked` / `TrackUnlocked` (baseline reset after loading a save so only new unlocks are announced). |
| `DevelopmentManager` | Persists cumulative cargo delivered per station (Town Development levels & payout multiplier) and per region (Welfare & Railroad levels), publishing `TownLevelChanged` and `RegionWelfareChanged`. |
| `InventoryManager` | Persists global **Universal Storage** (`ISaveable`), enforces shared per-train cargo hold weight between `Delivery` and `UpgradeMaterial` stacks, supports `+10%` mid-route **Overloading** (`overloadBufferRatio`) with automatic lowest-value-per-weight `Delivery` jettison beyond max overload, handles docked Store/Withdraw transfers, and spends Universal Storage materials for crafting, upgrades, and contract turn-ins. |
| `FleetManager` | Simulates trains across segments & docking, auto-restocks station `Supplies` (`Delivery` items) into free normal cargo weight, unloads `Delivery` stacks on arrival for money (including `+25%` `demandedDeliveryBonus` when matching `StationDef.Demands`) & Town/Region Welfare credit, processes `autoStoreMaterialsAtStop` / `storeMaterialsNextStop`, tracks exact `double` piecewise-linear distance wear, and enforces money + material costs on upgrades and wagon crafting. **Trains never break down:** every 1% condition lost = `speedLossPerConditionLost` (0.5%) slower, and condition can't drop below the locomotive's `conditionFloor` (30–60%). Repairing mid-route costs `emergencyRepairMultiplier` more than docked. Station **Auto-Repair** (below `autoRepairTriggerCondition`, at `autoRepairCostMultiplier` of the price) is gated by `AutoRepairUnlocked` / `UnlockAutoRepair()` (saved; `GameBalance.autoRepairUnlockedAtStart` until its quest exists). Old saves with broken-down trains are lifted to the floor on load. |
| `EncounterManager` | Spawns clickable trackside salvage crates (`ActiveGroundPickup`) scrolling along the bottom rails, triggers data-driven 2-choice `TravelEventDef` encounters that never freeze an AFK desktop-widget train (auto-resolving safe Choice B on expiry), and gives every running train **passive salvage** (+1 upgrade material per `salvageTravelSecondsPerRoll` of travel, live and offline) into Universal Storage, summarised after an offline return. |
| `QuestManager` | Persists active & completed `QuestDef` contracts (`DeliverResource`, `GatherResource` milestone & turn-in modes, `TransportPassengers`, `UpgradeAnyTrain`, `ReachWelfareLevel`), prerequisite chains, Conductor XP, and money + Universal Storage resource rewards. |
| `WidgetHudController` | The HUD: left rail (Profile, Shop, Quests, Settings), train rail (Inventory, Train & Upgrades, Switch Train, Research), map money tab and route icon, one pop-up `WidgetPanel` at a time, rail badges, feedback toast, and the click-through hit regions. |
| `WidgetPanel` + 7 panels | `InventoryPanel`, `TrainPanel`, `RoutePanel`, `QuestsPanel`, `ProfilePanel`, `ShopPanel`, `SettingsPanel`. Each has two `PanelColumn`s (header, info, `UiBar`, pooled `UiListRow`s, `UiButton` footer) and refreshes twice a second while open. Rows refill without hiding unchanged buttons so clicks are never cancelled. |
| `TechTreeDef` (Data) | One **tab** of the Research window (`TechTab` Locomotives / PassengerWagons / CargoWagons, `tabOrder`). `lanes` (column, width, tint), `tiers` (tier → label + `TrainSetDef`), `eras` (from/to tier, `gateSlotId`, may be on another tab), `slots` (`TechSlot`: Model or Milestone, item, lane / tier / subColumn, `researchedAtStart`, `prerequisites`, `anyOfPrerequisites`, `exclusiveGroup`, `requirements` (`TechRequirement`), `reveal`, money / materials / `researchSeconds`, `upgrades` (`TechUpgrade`), `grantsResearchSlots`, `grantsTrainLines`, `unlocksAutoRepair`, `obsoletes`, `legacyNodeIds`, `designerNotes`). `Validate()` per tab; `DefinitionDatabase.Validate` adds cross-tab checks (ids unique across tabs, era gates, SlotResearched / obsoletes targets). Old Phase 5 assets are read via `FormerlySerializedAs` + `legacyNodes` for migration only. |
| `TechTreeLayout` (Data) | Pixel layout shared by the game grid and the editor designer: row tops (with an era header strip before each era), `SlotRect` (gate milestones sit in the header), `LaneRect`, `TierLabelRect`, `TryCellAt`, `ConnectorPoints` (elbow lines). Top-left origin, y down. |
| `TechTreeManager` (Game) | `ISaveable` (`techTree`: researched slots, upgrade ranks, active projects) + `ISimulated` (projects tick live and offline). Slot states Hidden / Silhouette / Locked / Available / Researching / Researched with a lock reason. `TryStartSlot` / `TryStartUpgrade` (research slots, `researchSpeed`, ahead-of-time penalty), `CancelResearch` (refund). `IsItemUnlocked` gates crafting/attaching in `FleetManager`; `IsItemObsolete`; `BonusTrainLines` feed `MaxTrains`. `GetModifiers(model)` → `TrainStats.Calculate`: locomotive upgrades train-wide; wagon upgrades per copy for Seats / Comfort / Cargo / Passive Income, other stats once per model. Old saves: node ranks keep their ids; `legacyNodeIds` mark migrated slots researched. |
| Research UI | `TechTreePanel` (WidgetPanel, `WidgetPanelId.Research`): tab `UiButton`s, status text, `TechTreeGridView` (ScrollRect content of era frames, lane headers, tier labels, connector images, `TechSlotCard`s) and the detail `PanelColumn`. Sprites: `UiTheme` ▸ Research / tech tree slots. |
| Train lines (FleetManager) | `TryCraftLocomotive` starts a new train at a station (limit `GameBalance.maxTrains`). `SelectedTrainId` / `SelectNextTrain` drive the HUD, strip and map. `GetWagonAttachBlockReason`: set unlocked, wagon tier ≤ locomotive tier, free slot of the wagon's category (`LocomotiveDef.passengerSlots` / `cargoSlots`; both 0 = legacy shared `wagonSlots`). |
| `UiTheme` (Data) | One asset with every HUD sprite slot (panels, buttons, rails, icons, bars, map, control panel, strip, stars) plus font and text colours. Each slot has its own PNG in `Art/UI/Theme/`; swap the PNG or point the slot at another sprite, then run `TrainIdle ▸ UI ▸ Rebuild Widget UI`. Theme PNGs are imported at 50 PPU (2× pixels) only the first time, so your own import settings stay. |
| `BottomStripWorldView` / `MiniMapWidgetView` | Train strip (train, wagons, depot, parallax, trackside pickup, payout toast) and the map device (zoom states, pins, track lines from `UiTheme.mapTrackLine` / `mapRouteHighlight`). |
| `ContentAndUiHubWindow` | Centralized UI Toolkit EditorWindow (`TrainIdle ▸ Content & UI Hub`) for live Inspector editing & creation of all Trains, Wagons, Cities, Regions, Tracks, Sets, Resources, Quests, Travel Events, GameBalance, pop-up panel preview, Rebuild Widget UI, Map Pin syncing, and bulk `.ttf`/`.otf` Pixel Font swapping. |
| `EconomyBalanceWindow` | UI Toolkit EditorWindow (`TrainIdle ▸ Balance ▸ Economy & Curve Simulator`) evaluating per-level upgrade costs, gross/wear/net income per minute, payback time, headless playthrough-to-wall simulation, and CSV export. |

## Editor Menu (`TrainIdle`)

- `TrainIdle ▸ Content & UI Hub` – Unified dashboard for editing/creating all Trains, Wagons, Cities, Regions, Tracks, Sets, GameBalance, Scene UI, Prefabs, and Pixel Fonts.
- `TrainIdle ▸ Balance ▸ Economy & Curve Simulator` – Economy curve evaluator, playthrough-to-wall simulator, and CSV exporter.
- `TrainIdle ▸ Art & Prefabs ▸ Generate Missing Placeholder Pixel Art` – Generates any missing `.png` sprites under `Assets/_Project/Art/` without overwriting existing files.
- `TrainIdle ▸ Art & Prefabs ▸ Rebuild UI & Train Prefabs` – Rebuilds modular `.prefab` assets under `Assets/_Project/Prefabs/`.
- `TrainIdle ▸ UI ▸ Rebuild Widget UI` – Imports the theme sprites, fills `UiTheme`, rebuilds the HUD prefabs, re-skins the strip and map prefabs, and installs the HUD into `WidgetCanvas` in the open scene (removes any old pill/drawer).
- `TrainIdle ▸ UI ▸ Select UI Theme` – Pings `Data/UiTheme.asset`.
- `TrainIdle ▸ Tech Tree ▸ Designer` – HOI4-style editor for the Research tabs: drag boxes between cells (drop on a box to swap), Ctrl/Cmd-click a box then another for a required link (+Shift = any-of), right-click a cell to add a new locomotive / wagon / special wagon / milestone (creates the asset, copying a neighbour's stats) or an existing model, right-click a box for links, reveal, start state, era gate, duplicate, delete. The right pane shows problems, tab settings (lanes, tier rows, eras), every slot field and the model asset's own stats inline. Double-clicking a `TechTreeDef` opens it here.
- `TrainIdle ▸ Tech Tree ▸ Create or Migrate Example Trees` – Creates Tier 1–4 sets, the example models and the three tabs; migrates old Phase 5 tree nodes into model upgrades (same ids, your edited values kept) and trashes the old tree assets. Never overwrites existing tabs. `Reset Example Trees (overwrite)` restores factory values.
- `TrainIdle ▸ Setup ▸ Create Bootstrap Scene` – Configures PC widget settings, ensures starter data & sprites, rebuilds Prefabs & `DefinitionDatabase`, and populates `Scenes/Bootstrap.unity` with live Prefab instances.
- `TrainIdle ▸ Setup ▸ Ensure Starter Content & Pixel Sprites` – Ensures starter assets & fallback sprites exist while preserving custom stats and custom sprites.
- `TrainIdle ▸ Definitions ▸ Rebuild Database` – Scans all `GameDefinition` assets into `DefinitionDatabase.asset` and validates IDs.
- `TrainIdle ▸ Save ▸ Delete Save File / Open Save Folder`
- `TrainIdle ▸ Tests ▸ Run EditMode Tests (Headless)` – Runs all EditMode tests without the Test Runner window and writes `Temp/TrainIdleTestResults.txt` (tests using `LogAssert` are reported as skipped; run those in the Test Runner).

## Pacing Tests
`PacingRegressionTests` play the real content assets with bots and check the roadmap's pacing targets: legs take 5–20 min at base speed, a hands-off train keeps earning for 6 h, an active player reaches the Tier 0 wall in 10–60 min, an idle player checking in every 30 min reaches it within 30–180 min, and Lv.3+ upgrades need materials. Update these numbers together with `docs/ROADMAP.md` when re-balancing.

## Debug Tools
**Settings ▸ Developer** (time scale 1×/5×/20×/60×, simulate +1h offline, save now) only appears in the Editor and Development builds.
