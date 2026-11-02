# Train Idle – Architecture (Phase 0)

## Assemblies (`Assets/_Project/Scripts`)

```
TrainIdle.Core    pure game-agnostic infrastructure (no gameplay data)
      ▲
TrainIdle.Data    ScriptableObject definitions (locomotives, wagons, regions, ...)
      ▲
TrainIdle.Game    runtime systems + bootstrap (Wallet, GameContext, GameBootstrap)
      ▲
TrainIdle.Editor  editor-only menu tools          TrainIdle.Tests.EditMode  tests
```

Dependencies only point downwards. Put new gameplay systems (trains, routes, inventory, regions, UI) in
`TrainIdle.Game` or new assemblies that reference Core + Data.

## Core pieces

| Piece | Purpose |
|---|---|
| `BigNumber` | Money/resource values beyond `double` range, 14 significant digits, JSON-serializable. |
| `EventBus` | Typed struct events (`EventBus.Publish/Subscribe`) to decouple systems from UI. |
| `TickSystem` + `ISimulated` | Fixed-step simulation. Systems compute from elapsed `dt`, **never assume a fixed step**, so offline fast-forward works. |
| `OfflineProgress` | Away-time → simulated seconds (12 h cap, ignores negative clock jumps). |
| `SaveSystem` / `SaveManager` / `ISaveable` | Atomic JSON save with `.bak` fallback and version migration. Each module owns its own JSON blob. |
| `ITimeProvider` | Clock abstraction for tests. |

## Authoring data

Create assets via `Assets > Create > TrainIdle > ...` (put them under `Assets/_Project/Data/<Type>`), then run
**TrainIdle ▸ Definitions ▸ Rebuild Database**. The `DefinitionDatabase` looks up any definition by its stable
`Id` (auto-filled from the asset name, then frozen – never change ids after release).

## Adding a new gameplay system (pattern)

1. Plain C# class; implement `ISimulated` if it changes over time, `ISaveable` if it persists.
2. Create it in `GameContext`, then `Ticks.Register(...)` / `Saves.Register(...)`.
3. Publish changes as events; UI subscribes.
4. Write an EditMode test (use `FakeTime` + `TickSystem.FastForward`).

## Editor menu

- `TrainIdle ▸ Setup ▸ Create Bootstrap Scene` – (re)creates `Scenes/Bootstrap.unity`, sets it as build scene 0.
- `TrainIdle ▸ Save ▸ Delete Save File / Open Save Folder`
- `TrainIdle ▸ Definitions ▸ Rebuild Database`

## Open decisions (carried from the roadmap)

- Target platform / orientation (mobile assumed: autosave on pause, 60 fps cap).
- Prestige layer, track sharing between trains, grid vs list inventory.
