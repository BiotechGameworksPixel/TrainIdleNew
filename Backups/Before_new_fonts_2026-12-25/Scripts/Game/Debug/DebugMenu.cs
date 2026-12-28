#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrainIdle.Game
{
    /// <summary>
    /// F1 debug menu (Editor and Development builds only). Tabs:
    /// Game (time speed, fast-forward, welcome-back test), Money (money, materials), Trains (arrive / leave now, wear,
    /// levels, free locomotives), World (town levels, region welfare, new-line bonus, locks), Progress (manager XP,
    /// research, contracts), Events (pickups, travel events, parallax events, station birds, notifications),
    /// Save (save, reload, backup / restore, wipe and start fresh, open folder, reset settings) and View (menu size,
    /// stats HUD, widget mode). Creates itself; nothing to place in the scene.
    /// </summary>
    public sealed class DebugMenu : MonoBehaviour
    {
        private enum Tab { Game, Money, Trains, World, Progress, Events, Save, View }

        public static DebugMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        /// <summary>Screen point (bottom-left origin) over the open menu? (So the strip's drag-to-look ignores it.)</summary>
        public static bool ContainsScreenPoint(Vector2 screen) => Instance != null && Instance.IsOverMenu(screen);

        /// <summary>Open or close the menu from code (tests, other tools).</summary>
        public static void SetOpen(bool value) { if (Instance != null) Instance.open = value; }

        /// <summary>Tab shown: 0 Game, 1 Money, 2 Trains, 3 World, 4 Progress, 5 Events, 6 Save, 7 View.</summary>
        public static int CurrentTab
        {
            get => Instance != null ? (int)Instance.tab : 0;
            set { if (Instance != null) { Instance.tab = (Tab)Mathf.Clamp(value, 0, 7); Instance.scroll = Vector2.zero; } }
        }

        /// <summary>Exceptions caught while drawing a tab since start (a tab that throws shows the error inline too).</summary>
        public static int DrawErrors { get; private set; }

        private bool open;
        private Tab tab = Tab.Game;
        private Rect window = new Rect(40f, 40f, 560f, 640f);
        private Vector2 scroll;
        private float scale = 1f;
        private bool showHud;
        private string status = "";
        private float statusUntil;
        private bool confirmWipe;
        private float fps, fpsTimer; private int fpsFrames;
        private bool f1WasDown;
        private string moneyField = "1000000";
        private GUIStyle header, small, statusStyle;

        private const string PrefScale = "TrainIdle.Debug.Scale", PrefHud = "TrainIdle.Debug.Hud", PrefTab = "TrainIdle.Debug.Tab";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("[DebugMenu]");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugMenu>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            scale = PlayerPrefs.GetFloat(PrefScale, 1f);
            showHud = PlayerPrefs.GetInt(PrefHud, 0) == 1;
            tab = (Tab)Mathf.Clamp(PlayerPrefs.GetInt(PrefTab, 0), 0, 7);
            DesktopWidgetWindow.ExtraInteractive = IsOverMenu;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            DesktopWidgetWindow.ExtraInteractive = null;
        }

        // ------------------------------------------------------------------ Input & frame

        private void Update()
        {
            fpsFrames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f) { fps = fpsFrames / fpsTimer; fpsFrames = 0; fpsTimer = 0f; }

            bool pressed = Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // In widget mode the game window often isn't focused: also take F1 while the pointer is over the widget.
            bool down = Win32Desktop.IsKeyDown(0x70);
            DesktopWidgetWindow dw = DesktopWidgetWindow.Instance;
            if (down && !f1WasDown && !pressed && dw != null && (dw.PointerOverWidget || open)) pressed = true;
            f1WasDown = down;
#endif
            if (pressed) open = !open;
            if (open && DesktopWidgetWindow.Instance != null) DesktopWidgetWindow.Instance.NoteActivity();
        }

        /// <summary>Screen point (bottom-left origin) over the menu? Tells the widget window not to click through.</summary>
        private bool IsOverMenu(Vector2 screenPos)
        {
            if (!open) return false;
            Vector2 gui = new Vector2(screenPos.x, Screen.height - screenPos.y) / Scale;
            return window.Contains(gui);
        }

        private float Scale => Mathf.Max(0.5f, Screen.height / 1080f) * scale;

        private void Say(string message)
        {
            status = message;
            statusUntil = Time.unscaledTime + 4f;
            Debug.Log("[Debug] " + message);
        }

        // ------------------------------------------------------------------ GUI

        private void OnGUI()
        {
            if (!open && !showHud) return;
            EnsureStyles();
            float s = Scale;
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            GameContext ctx = GameContext.Current;
            if (showHud && ctx != null) DrawHud(ctx);
            if (open)
            {
                window.width = Mathf.Clamp(window.width, 420f, Screen.width / s);
                window.height = Mathf.Clamp(window.height, 300f, Screen.height / s - 10f);
                window = GUI.Window(0x7D1, window, DrawWindow, "TrainIdle debug  (F1)");
                window.x = Mathf.Clamp(window.x, -window.width + 80f, Screen.width / s - 80f);
                window.y = Mathf.Clamp(window.y, 0f, Screen.height / s - 30f);
            }
            GUI.matrix = old;
        }

        private void EnsureStyles()
        {
            if (header != null) return;
            header = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 13 };
            header.normal.textColor = new Color(1f, 0.85f, 0.4f);
            small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
            small.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            statusStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, wordWrap = true, fontSize = 12 };
            statusStyle.normal.textColor = new Color(0.6f, 1f, 0.6f);
        }

        private void DrawHud(GameContext ctx)
        {
            BigNumber perMin = BigNumber.Zero;
            foreach (TrainState t in ctx.Fleet.Trains) perMin = perMin + ctx.Fleet.EstimateIncomePerMinute(t);
            string text = $"{fps:0} fps · sim ×{ctx.Ticks.TimeScale:0.##} · ${ctx.Wallet.Money} · +${perMin}/min · {ctx.Fleet.Trains.Count} train(s)";
            GUI.Box(new Rect(8f, 8f, 520f, 24f), text, statusStyle);
        }

        private void DrawWindow(int id)
        {
            GameContext ctx = GameContext.Current;
            GUILayout.BeginHorizontal();
            string[] names = Enum.GetNames(typeof(Tab));
            int nt = GUILayout.Toolbar((int)tab, names, GUILayout.Height(24f));
            if (nt != (int)tab) { tab = (Tab)nt; PlayerPrefs.SetInt(PrefTab, nt); scroll = Vector2.zero; }
            GUILayout.EndHorizontal();

            if (Time.unscaledTime < statusUntil && !string.IsNullOrEmpty(status)) GUILayout.Box(status, statusStyle);

            scroll = GUILayout.BeginScrollView(scroll);
            if (ctx == null && tab != Tab.View)
            {
                GUILayout.Label("No game running (GameContext is empty). Enter Play mode from the Bootstrap scene.", small);
            }
            else
            {
                try
                {
                    switch (tab)
                    {
                        case Tab.Game: GameTab(ctx); break;
                        case Tab.Money: MoneyTab(ctx); break;
                        case Tab.Trains: TrainsTab(ctx); break;
                        case Tab.World: WorldTab(ctx); break;
                        case Tab.Progress: ProgressTab(ctx); break;
                        case Tab.Events: EventsTab(ctx); break;
                        case Tab.Save: SaveTab(ctx); break;
                        case Tab.View: ViewTab(); break;
                    }
                }
                catch (ExitGUIException) { throw; }
                catch (Exception ex)
                {
                    DrawErrors++;
                    GUILayout.Label("Error: " + ex.Message, small);
                    Debug.LogException(ex);
                }
            }
            GUILayout.EndScrollView();

            // Resize grip
            Rect grip = new Rect(window.width - 18f, window.height - 18f, 16f, 16f);
            GUI.Label(grip, "◢", small);
            Event e = Event.current;
            if (e.type == EventType.MouseDrag && grip.Contains(e.mousePosition - e.delta))
            {
                window.width += e.delta.x;
                window.height += e.delta.y;
                e.Use();
            }
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 20f));
        }

        private static void H(string text, GUIStyle style)
        {
            GUILayout.Space(6f);
            GUILayout.Label(text, style);
        }

        private static bool B(string label, float width = 0f) =>
            width > 0f ? GUILayout.Button(label, GUILayout.Width(width)) : GUILayout.Button(label);

        // ------------------------------------------------------------------ Game

        private static readonly double[] Speeds = { 0d, 1d, 2d, 5d, 10d, 25d, 50d, 100d };

        private void GameTab(GameContext ctx)
        {
            H("Info", header);
            GUILayout.Label($"FPS {fps:0} (target {Application.targetFrameRate}) · simulated {FormatTime(ctx.Ticks.SimulatedSeconds)} · speed ×{ctx.Ticks.TimeScale:0.##}");
            GUILayout.Label($"Money ${ctx.Wallet.Money} (lifetime ${ctx.Wallet.LifetimeEarned}) · {ctx.Fleet.Trains.Count} train(s) · manager level {ctx.Manager.Level}");

            H("Game speed", header);
            GUILayout.BeginHorizontal();
            foreach (double sp in Speeds)
            {
                bool on = Math.Abs(ctx.Ticks.TimeScale - sp) < 0.001d;
                if (GUILayout.Toggle(on, sp == 0d ? "Pause" : $"×{sp:0}", GUI.skin.button) && !on) { ctx.Ticks.TimeScale = sp; Say(sp == 0d ? "Paused" : $"Speed ×{sp:0}"); }
            }
            GUILayout.EndHorizontal();
            GUILayout.Label("Above ×8 the strip scenery stops speeding up (the simulation still does). Max ≈ 50 ticks per frame.", small);

            H("Skip ahead (runs the simulation)", header);
            GUILayout.BeginHorizontal();
            foreach ((string label, double secs) in new[] { ("1 min", 60d), ("10 min", 600d), ("1 hour", 3600d), ("4 hours", 14400d), ("12 hours", 43200d) })
                if (B(label)) { BigNumber before = ctx.Wallet.Money; ctx.Ticks.FastForward(secs); Say($"Skipped {label}: +${ctx.Wallet.Money - before}"); }
            GUILayout.EndHorizontal();

            H("Welcome back (as if you were away)", header);
            GUILayout.BeginHorizontal();
            foreach ((string label, double hours) in new[] { ("30 min", 0.5d), ("2 hours", 2d), ("8 hours", 8d), ("16 hours", 16d), ("2 days", 48d) })
                if (B(label))
                {
                    AwayReport r = ctx.CatchUp(DateTime.UtcNow.AddHours(-hours));
                    Say($"Away {label}: worth {FormatTime(r.Time.SimulatedSeconds)} of work, +${r.Earned}");
                }
            GUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ Money & materials

        private void MoneyTab(GameContext ctx)
        {
            H($"Money: ${ctx.Wallet.Money}", header);
            GUILayout.BeginHorizontal();
            foreach ((string label, double amount) in new[] { ("+1K", 1e3), ("+1M", 1e6), ("+1B", 1e9), ("+1T", 1e12), ("+1Qa", 1e15), ("+1Qi", 1e18) })
                if (B(label)) { ctx.Wallet.Add(new BigNumber(amount)); Say($"Money {label}"); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (B("×10")) { ctx.Wallet.Add(ctx.Wallet.Money * new BigNumber(9d)); Say("Money ×10"); }
            if (B("Set to 0")) { ctx.Wallet.TrySpend(ctx.Wallet.Money); Say("Money set to 0"); }
            moneyField = GUILayout.TextField(moneyField, GUILayout.Width(120f));
            if (B("Add", 60f) && double.TryParse(moneyField, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v))
            { ctx.Wallet.Add(new BigNumber(v)); Say($"Added ${new BigNumber(v)}"); }
            GUILayout.EndHorizontal();

            H("Materials & goods (warehouse)", header);
            List<ResourceDef> res = ctx.Definitions.All<ResourceDef>().OrderBy(r => r.DisplayName).ToList();
            GUILayout.BeginHorizontal();
            if (B("+1000 of everything")) { foreach (ResourceDef r in res) ctx.Inventory.Add(r, 1000); Say("+1000 of every resource"); }
            if (B("Empty warehouse")) { foreach (ResourceDef r in res) { long n = ctx.Inventory.GetAmount(r); if (n > 0) ctx.Inventory.TryConsume(r, n); } Say("Warehouse emptied"); }
            GUILayout.EndHorizontal();
            foreach (ResourceDef r in res)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{r.DisplayName}", GUILayout.Width(170f));
                GUILayout.Label(ctx.Inventory.GetAmount(r).ToString("N0"), GUILayout.Width(90f));
                foreach (long n in new long[] { 10, 100, 1000, 100000 })
                    if (B("+" + (n >= 1000 ? (n / 1000) + "K" : n.ToString()), 52f)) ctx.Inventory.Add(r, n);
                if (B("0", 28f)) { long have = ctx.Inventory.GetAmount(r); if (have > 0) ctx.Inventory.TryConsume(r, have); }
                GUILayout.EndHorizontal();
            }
        }

        // ------------------------------------------------------------------ Trains

        private void TrainsTab(GameContext ctx)
        {
            FleetManager fleet = ctx.Fleet;
            TrainState train = fleet.GetSelectedTrain();
            GUILayout.BeginHorizontal();
            if (B("◀", 30f)) fleet.SelectNextTrain(-1);
            GUILayout.Label(train != null ? $"{train.name} (#{train.id})" : "No train", header);
            if (B("▶", 30f)) fleet.SelectNextTrain(1);
            GUILayout.FlexibleSpace();
            GUILayout.Label($"{fleet.Trains.Count} / {fleet.MaxTrains} trains");
            GUILayout.EndHorizontal();
            if (train == null) return;

            LocomotiveDef loco = fleet.GetLocomotive(train);
            StationDef at = fleet.GetCurrentStation(train);
            TrackDef track = fleet.GetCurrentTrack(train);
            string where = train.docked
                ? $"Docked at {(at != null ? at.DisplayName : "?")} · leaves in {train.dockRemaining:0.0}s"
                : $"On {(track != null ? track.DisplayName : "?")} · {fleet.GetNormalizedProgress(train) * 100f:0}% · {fleet.GetCurrentSpeed(train):0.0} u/s · arrives in {FormatTime(fleet.GetSecondsToNextStop(train))}";
            GUILayout.Label(where);
            GUILayout.Label($"{(loco != null ? loco.DisplayName : "?")} Lv {train.locomotiveLevel}/{fleet.GetLocomotiveMaxLevel(train)} · {train.wagons.Count} wagon(s) · condition {train.condition * 100d:0}% · trips {train.tripsCompleted} · ${fleet.EstimateIncomePerMinute(train)}/min");

            H("Movement", header);
            GUILayout.BeginHorizontal();
            if (B("Arrive in 5 s") && !train.docked) { train.segmentTime = Math.Max(train.segmentTime, fleet.GetCurrentProfile(train).TotalTime - 5d); Say("Arriving in 5 s"); }
            if (B("Arrive now") && !train.docked) { train.segmentTime = fleet.GetCurrentProfile(train).TotalTime - 0.01d; Say("Arriving now"); }
            if (B("Leave station now") && train.docked) { train.dockRemaining = 0d; Say("Leaving the station"); }
            if (B("Halfway") && !train.docked) { var p = fleet.GetCurrentProfile(train); train.segmentTime = p.TimeAtPosition(p.Distance * 0.5d); Say("Jumped to halfway"); }
            GUILayout.EndHorizontal();
            if (B("Shudder now (vibration test)")) { foreach (BottomStripWorldView v in FindObjectsByType<BottomStripWorldView>(FindObjectsSortMode.None)) v.TriggerShudder(); Say("Shudder"); }

            H("Condition & levels", header);
            GUILayout.BeginHorizontal();
            if (B("Wear to floor")) { train.condition = fleet.GetConditionFloor(train); Changed(train, "Worn down to the floor"); }
            if (B("Wear −25%")) { train.condition = Math.Max(fleet.GetConditionFloor(train), train.condition - 0.25d); Changed(train, "Condition −25%"); }
            if (B("Repair (free)")) { train.condition = 1d; Changed(train, "Repaired"); }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (B("Loco +1 level")) { train.locomotiveLevel = Mathf.Min(fleet.GetLocomotiveMaxLevel(train), train.locomotiveLevel + 1); Changed(train, $"Loco level {train.locomotiveLevel}"); }
            if (B("Loco max level")) { train.locomotiveLevel = fleet.GetLocomotiveMaxLevel(train); Changed(train, $"Loco level {train.locomotiveLevel}"); }
            if (B("Wagons max level"))
            {
                List<WagonDef> defs = fleet.GetWagonDefs(train);
                for (int i = 0; i < train.wagons.Count && i < defs.Count; i++) train.wagons[i].level = fleet.GetWagonMaxLevel(defs[i]);
                Changed(train, "Wagons at max level");
            }
            if (B("Reset levels")) { train.locomotiveLevel = 0; foreach (WagonState w in train.wagons) w.level = 0; Changed(train, "Levels reset"); }
            GUILayout.EndHorizontal();

            H("Add a wagon (free)", header);
            List<WagonDef> wagons = ctx.Definitions.All<WagonDef>().ToList();
            Grid(wagons, w => w.DisplayName, w =>
            {
                string block = fleet.GetWagonAttachBlockReason(train, w);
                if (block != null) { Say("Can't attach: " + block); return; }
                GiveCost(ctx, fleet.GetWagonSellRefund(w) * new BigNumber(10d), null);
                Say(fleet.TryBuyWagon(train.id, w, out string reason) ? $"Added {w.DisplayName}" : "Couldn't: " + reason);
            });

            H("New train with locomotive (free; at this train's station)", header);
            List<LocomotiveDef> locos = ctx.Definitions.All<LocomotiveDef>().OrderBy(l => l.BaseSpeed).ToList();
            Grid(locos, l => l.DisplayName, l =>
            {
                GiveCost(ctx, new BigNumber(l.CraftMoney), l.CraftMaterials);
                string stationId = at != null ? at.Id : (train.route.stops.Count > 0 ? train.route.stops[0] : null);
                Say(fleet.TryCraftLocomotive(l, stationId, out string reason, out TrainState made) ? $"New train: {made.name}" : "Couldn't: " + reason);
            });
            GUILayout.Label("Gives the money and materials first. Train-line limit, station and welfare rules still apply.", small);
        }

        private void Changed(TrainState t, string message)
        {
            EventBus.Publish(new FleetChanged(t.id));
            Say(message);
        }

        private static void GiveCost(GameContext ctx, BigNumber money, IReadOnlyList<ResourceAmount> materials)
        {
            ctx.Wallet.Add(money);
            if (materials == null) return;
            foreach (ResourceAmount m in materials)
                if (m.resource != null) ctx.Inventory.Add(m.resource, m.amount);
        }

        private void Grid<T>(List<T> items, Func<T, string> label, Action<T> click, int columns = 3)
        {
            for (int i = 0; i < items.Count; i += columns)
            {
                GUILayout.BeginHorizontal();
                for (int k = i; k < Math.Min(items.Count, i + columns); k++)
                    if (B(label(items[k]))) click(items[k]);
                GUILayout.EndHorizontal();
            }
        }

        // ------------------------------------------------------------------ World

        private void WorldTab(GameContext ctx)
        {
            H("Regions (welfare → rail level)", header);
            foreach (RegionDef r in ctx.Definitions.All<RegionDef>().OrderBy(r => r.MapOrder))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{r.DisplayName}: welfare {ctx.Development.GetRegionWelfareLevel(r)} · rail {ctx.Development.GetRegionRailLevel(r)} · {ctx.Development.GetRegionWelfareProgress01(r) * 100f:0}%", GUILayout.Width(330f));
                StationDef any = ctx.Network.Stations.FirstOrDefault(s => s.Region == r);
                if (B("+1 welfare", 90f) && any != null)
                {
                    double need = ctx.Development.GetRegionNextCargoTarget(r) - ctx.Development.GetRegionCargo(r.Id);
                    ctx.Development.RecordCargoDelivery(any, Math.Max(1d, need + 1d));
                    ctx.Access.AnnounceNewUnlocks();
                    Say($"{r.DisplayName}: welfare {ctx.Development.GetRegionWelfareLevel(r)}");
                }
                GUILayout.EndHorizontal();
            }

            H("Stations (town level)", header);
            TrainState train = ctx.Fleet.GetSelectedTrain();
            StationDef here = train != null ? ctx.Fleet.GetCurrentStation(train) : null;
            foreach (StationDef s in ctx.Network.Stations.OrderBy(s => s.DisplayName))
            {
                GUILayout.BeginHorizontal();
                string lockReason = ctx.Access.GetStationLockReason(s);
                GUILayout.Label($"{s.DisplayName}{(s == here ? " ◀" : "")}  Lv {ctx.Development.GetStationLevel(s)}{(lockReason != null ? "  🔒 " + lockReason : "")}", small, GUILayout.Width(330f));
                if (B("+1 Lv", 54f)) { ctx.Development.RecordCargoDelivery(s, s.TownCargoPerLevel * (ctx.Development.GetStationLevel(s) + 1)); ctx.Access.AnnounceNewUnlocks(); }
                if (B("New line", 70f)) { ctx.NewLines.Start(s.Id); Say($"New-line bonus started at {s.DisplayName}"); }
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("+1 Lv delivers enough cargo for the next level (also counts towards the region's welfare).", small);
        }

        // ------------------------------------------------------------------ Progress

        private void ProgressTab(GameContext ctx)
        {
            ManagerProgression m = ctx.Manager;
            m.GetLevelProgress(out double into, out double needed);
            H($"Manager level {m.Level}/{m.MaxLevel} · {into:0}/{needed:0} XP", header);
            GUILayout.BeginHorizontal();
            if (B("+100 XP")) m.AddXp(100d, "Debug");
            if (B("+10K XP")) m.AddXp(10000d, "Debug");
            if (B("Level up") && !m.IsMaxLevel) { m.GetLevelProgress(out double a, out double b); m.AddXp(Math.Max(1d, b - a + 0.5d), "Debug"); Say($"Manager level {m.Level}"); }
            if (B("Max level")) { for (int i = 0; i < 200 && !m.IsMaxLevel; i++) { m.GetLevelProgress(out double a, out double b); m.AddXp(Math.Max(1d, b - a + 0.5d), "Debug"); } Say($"Manager level {m.Level}"); }
            GUILayout.EndHorizontal();

            H($"Research ({ctx.Tech.Active.Count} running)", header);
            foreach (ActiveResearch a in ctx.Tech.Active) GUILayout.Label($"• {a.id}: {a.Progress01 * 100f:0}% · {a.remaining:0}s left", small);
            GUILayout.BeginHorizontal();
            if (B("Finish running research")) { int n = ctx.Tech.Active.Count; ctx.Tech.Simulate(1e9); Say($"Finished {n} research project(s)"); }
            if (B("Research all available (free)")) Say(ResearchAll(ctx));
            GUILayout.EndHorizontal();
            GUILayout.Label("'Research all' repeats: give the cost, start every available slot, finish it — until nothing new opens up.", small);

            H($"Contracts ({ctx.Quests.CountClaimableQuests()} ready to claim)", header);
            if (B("Claim all ready contracts"))
            {
                int n = 0;
                foreach (QuestDef q in ctx.Quests.GetActiveAndClaimableQuests().ToList())
                    if (ctx.Quests.CanClaim(q) && ctx.Quests.TryClaim(q, out _)) n++;
                Say($"Claimed {n} contract(s)");
            }
            foreach (QuestDef q in ctx.Quests.GetActiveAndClaimableQuests())
            {
                GUILayout.Label($"{q.DisplayName}{(ctx.Quests.CanClaim(q) ? "  ✔ ready" : "")}", small);
                for (int i = 0; i < 4; i++)
                {
                    string line;
                    try { line = ctx.Quests.FormatObjectiveLine(q, i); } catch { break; }
                    if (string.IsNullOrEmpty(line)) break;
                    GUILayout.Label("    " + line, small);
                }
            }
        }

        private static string ResearchAll(GameContext ctx)
        {
            int done = 0;
            for (int round = 0; round < 40; round++)
            {
                int started = 0;
                foreach (TechTab t in Enum.GetValues(typeof(TechTab)))
                {
                    TechTreeDef tree = ctx.Tech.GetTree(t);
                    if (tree == null) continue;
                    foreach (TechSlot slot in tree.Slots)
                    {
                        if (slot == null || ctx.Tech.GetSlotState(tree, slot) != TechSlotState.Available) continue;
                        GiveCost(ctx, ctx.Tech.GetSlotMoneyCost(slot), slot.materials);
                        if (ctx.Tech.TryStartSlot(slot.id, out _)) started++;
                    }
                }
                ctx.Tech.Simulate(1e9);
                done += started;
                if (started == 0) break;
            }
            return done > 0 ? $"Researched {done} slot(s)" : "Nothing available to research (rail level / contracts may gate the rest)";
        }

        // ------------------------------------------------------------------ Events

        private void EventsTab(GameContext ctx)
        {
            H("Ground pickups", header);
            List<ResourceDef> res = ctx.Definitions.All<ResourceDef>().OrderBy(r => r.DisplayName).ToList();
            Grid(res, r => r.DisplayName, r => { ctx.Encounters.ForceSpawnGroundPickup(r, 25); Say($"Pickup: 25 {r.DisplayName}"); });

            H("Travel events", header);
            List<TravelEventDef> evs = ctx.Definitions.All<TravelEventDef>().ToList();
            if (evs.Count == 0) GUILayout.Label("No travel events defined.", small);
            Grid(evs, e => e.DisplayName, e => { ctx.Encounters.ForceSpawnTravelEvent(e); Say($"Travel event: {e.DisplayName}"); }, 2);

            H("Scenery events (parallax 'Occasional' layers)", header);
            ParallaxBackgroundView view = FindFirstObjectByType<ParallaxBackgroundView>();
            ParallaxBackgroundDef bg = view != null ? view.ActiveBackground : null;
            if (bg == null) GUILayout.Label("No parallax background.", small);
            else
            {
                List<ParallaxLayerDef> occ = bg.layers.Where(l => l != null && l.mode == ParallaxLayerMode.Occasional).ToList();
                if (occ.Count == 0) GUILayout.Label($"{bg.DisplayName} has no Occasional layers.", small);
                Grid(occ, l => l.name, l => Say(view.TriggerEvent(l.name) ? $"Triggered {l.name}" : $"{l.name}: not shown"));
            }

            H("Station birds", header);
            StationWildlifeView[] birds = FindObjectsByType<StationWildlifeView>(FindObjectsSortMode.None);
            GUILayout.BeginHorizontal();
            if (B("Startle")) { foreach (StationWildlifeView b in birds) b.StartleAll(b.transform.position + Vector3.left * 1000f); Say("Birds startled"); }
            if (B("A bird comes back")) { int n = 0; foreach (StationWildlifeView b in birds) if (b.Flock.CallOneBack(-9999f)) n++; Say(n > 0 ? "A bird flies in" : "No free perch / no visit"); }
            GUILayout.EndHorizontal();
            GUILayout.Label(birds.Length == 0 ? "No station on screen." : $"{birds.Sum(b => b.Flock.Birds.Count)} bird(s) at the visible station(s).", small);

            H("Desktop", header);
            GUILayout.BeginHorizontal();
            if (B("Test notification")) { DesktopWidgetWindow.Instance?.NotifyFromGame("Debug: test notification"); Say("Notification sent"); }
            if (B("Attention badge ×3")) DesktopWidgetWindow.Instance?.ReportAttention(3);
            if (B("Clear badge")) DesktopWidgetWindow.Instance?.ReportAttention(0);
            GUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ Save

        private void SaveTab(GameContext ctx)
        {
            SaveSystem files = ctx.Saves.Files;
            List<SaveBackup> backups = files.Backups();
            H($"Save file (slot {SaveSlots.Game.Current})", header);
            GUILayout.Label(files.FilePath, small);
            GUILayout.Label($"Last save: {(ctx.Saves.LastSaveUtc.HasValue ? ctx.Saves.LastSaveUtc.Value.ToLocalTime().ToString("HH:mm:ss") : "never")} · {backups.Count} backups{(backups.Count > 0 ? $", newest {backups[0].Time:dd MMM HH:mm}" : "")}", small);
            GUILayout.BeginHorizontal();
            if (B("Save now")) Say(ctx.Saves.Save() ? "Saved" : "Saving failed, see the console");
            if (B("Reload save")) { Say("Reloading…"); GameBootstrap.Restart(false); }
            if (B("Open save folder")) Application.OpenURL("file:///" + files.Folder.Replace('\\', '/'));
            GUILayout.EndHorizontal();

            H("Backup", header);
            GUILayout.BeginHorizontal();
            if (B("Back up current save"))
            {
                ctx.Saves.Save();
                SaveBackup made = files.Backup(own: true);
                Say(made != null ? $"Backed up as {Path.GetFileName(made.Path)}" : "Nothing to back up");
            }
            GUI.enabled = backups.Count > 0;
            if (B("Load newest backup"))
            {
                files.Restore(backups[0]);
                GameBootstrap.Restart(false, saveFirst: false);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.Label("All backups and slots: Settings ▸ Saves.", small);

            H("Reset", header);
            GUILayout.BeginHorizontal();
            Color bg = GUI.backgroundColor;
            GUI.backgroundColor = confirmWipe ? new Color(1f, 0.35f, 0.35f) : new Color(1f, 0.7f, 0.5f);
            if (B(confirmWipe ? "Click again: WIPE SAVE and start fresh" : "Wipe save & start a new game"))
            {
                if (!confirmWipe) confirmWipe = true;
                else { confirmWipe = false; GameBootstrap.Restart(true); }
            }
            GUI.backgroundColor = bg;
            if (confirmWipe && B("Cancel", 70f)) confirmWipe = false;
            GUILayout.EndHorizontal();
            GUILayout.Label("The old game is backed up first.", small);
            GUILayout.BeginHorizontal();
            if (B("Reset widget settings")) { WidgetSettingsStore.ResetToDefaults(); Say("Widget settings reset to defaults"); }
            if (B("Clear debug prefs")) { PlayerPrefs.DeleteKey(PrefScale); PlayerPrefs.DeleteKey(PrefHud); PlayerPrefs.DeleteKey(PrefTab); scale = 1f; showHud = false; Say("Debug menu settings cleared"); }
            GUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ View

        private void ViewTab()
        {
            H("Debug menu", header);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Size {scale:0.00}×", GUILayout.Width(90f));
            float ns = GUILayout.HorizontalSlider(scale, 0.6f, 2f);
            if (!Mathf.Approximately(ns, scale)) { scale = Mathf.Round(ns * 20f) / 20f; PlayerPrefs.SetFloat(PrefScale, scale); }
            GUILayout.EndHorizontal();
            bool hud = GUILayout.Toggle(showHud, " Stats bar (FPS, speed, money, income) — stays on when the menu is closed");
            if (hud != showHud) { showHud = hud; PlayerPrefs.SetInt(PrefHud, hud ? 1 : 0); }

            H("Scene zoom (also in Settings ▸ Look)", header);
            WidgetSettings ws = WidgetSettingsStore.Current;
            GUILayout.BeginHorizontal();
            foreach (int pct in WidgetSettings.SceneZoomSteps)
            {
                bool on = ws.sceneZoomPercent == pct;
                string label = pct == 0 ? $"Default ({UI.BottomStripWorldView.DefaultZoomInScene * 100f:0}%)" : pct + "%";
                if (GUILayout.Toggle(on, label, GUI.skin.button) && !on)
                {
                    WidgetSettingsStore.Edit(st => st.sceneZoomPercent = pct);
                    Say("Scene zoom " + label);
                }
            }
            GUILayout.EndHorizontal();

            H("Widget window", header);
            DesktopWidgetWindow dw = DesktopWidgetWindow.Instance;
            if (dw == null) { GUILayout.Label("No desktop widget window.", small); return; }
            GUILayout.Label($"Overlay mode {(dw.IsOverlayActive ? "on" : "off")} · locked {dw.IsLocked} · always on top {dw.IsAlwaysOnTop} · hidden {dw.IsHidden}", small);
            GUILayout.BeginHorizontal();
            if (B("Toggle widget mode (F11)")) dw.ToggleOverlayMode();
            if (B("Toggle lock")) dw.ToggleLocked();
            if (B("Toggle always on top")) dw.ToggleAlwaysOnTop();
            GUILayout.EndHorizontal();
        }

        private static string FormatTime(double s)
        {
            if (s < 60d) return $"{s:0.#}s";
            if (s < 3600d) return $"{(int)(s / 60)}m {(int)(s % 60):00}s";
            return $"{(int)(s / 3600)}h {(int)(s % 3600 / 60):00}m";
        }
    }
}
#endif
