using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>How a simulated player uses the widget.</summary>
    [Serializable]
    public sealed class PlaytestProfile
    {
        public string name = "Widget worker";
        [Tooltip("Hours per day the game is open (running live on the desktop).")]
        public float liveHoursPerDay = 9f;
        [Tooltip("Minutes between glances at the widget while it is open (the bot spends money, claims, researches).")]
        public float checkInMinutes = 20f;
        [Tooltip("Extra early check-ins (minutes between them) for the first hour, like a new player exploring.")]
        public float firstHourCheckInMinutes = 3f;
        [Tooltip("Answers travel events when glancing.")]
        public bool answersEvents = true;
        public int days = 7;

        public static PlaytestProfile WidgetWorker => new PlaytestProfile();
        public static PlaytestProfile Engaged => new PlaytestProfile { name = "Engaged", liveHoursPerDay = 12f, checkInMinutes = 6f, firstHourCheckInMinutes = 1f };
        public static PlaytestProfile Casual => new PlaytestProfile { name = "Casual", liveHoursPerDay = 6f, checkInMinutes = 90f, firstHourCheckInMinutes = 10f, answersEvents = false };
    }

    /// <summary>
    /// Plays the REAL content (DefinitionDatabase + GameBalance) like a desktop-widget idle player: the game runs live
    /// for part of the day with short check-ins, then is closed (offline progress, capped like the real game).
    /// At each check-in it claims contracts, keeps research slots busy, builds new lines, picks the best route, buys
    /// and replaces wagons and upgrades. Writes a timeline of milestones and hourly snapshots to Temp/Playtest_*.md.
    /// Menu: TrainIdle ▸ Balance ▸ Playtest Bot.
    /// </summary>
    public static class PlaytestBot
    {
        private const string DatabasePath = "Assets/_Project/Data/DefinitionDatabase.asset";
        private const string BalancePath = "Assets/_Project/Data/GameBalance.asset";

        public sealed class Report
        {
            public PlaytestProfile Profile;
            public readonly List<(double played, double real, string what)> Timeline = new List<(double, double, string)>();
            public readonly List<string> Snapshots = new List<string>();
            public readonly List<string> Warnings = new List<string>();
            public int CheckIns, IdleCheckIns;
            public double ResearchSlotSecondsIdle, ResearchSlotSecondsTotal;
            public double PlayedSeconds, RealSeconds;
            public readonly Dictionary<string, double> FirstAt = new Dictionary<string, double>();
            /// <summary>The same in open hours: only the time the widget was open. The tier targets use this clock.</summary>
            public readonly Dictionary<string, double> FirstOpen = new Dictionary<string, double>();
            public double OpenSeconds;

            /// <summary>Open hours each tier should take, from its first locomotive to the next tier's (docs/ROADMAP.md).</summary>
            public static readonly double[] TierTargetHours = { 10d / 60d, 1d, 3d, 6d, 8d };

            /// <summary>Open seconds from the first locomotive of this tier to the first of the next; -1 when it wasn't finished.</summary>
            public double TierOpenSeconds(int tier) =>
                FirstOpen.TryGetValue($"tier:{tier + 1}", out double to) && (tier == 0 || FirstOpen.ContainsKey($"tier:{tier}"))
                    ? to - (tier == 0 ? 0d : FirstOpen[$"tier:{tier}"]) : -1d;
            /// <summary>Net money spent per category (research, lines, wagons, upgrades).</summary>
            public readonly Dictionary<string, double> Spent = new Dictionary<string, double>();

            public string ToMarkdown()
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine($"# Playtest — {Profile.name}");
                sb.AppendLine($"Open {Profile.liveHoursPerDay}h/day, check-in every {Profile.checkInMinutes} min, {Profile.days} days. " +
                              $"Played {PlayedSeconds / 3600d:0.0}h (real {RealSeconds / 3600d:0.0}h). Check-ins {CheckIns} ({IdleCheckIns} with nothing to do). " +
                              $"Research slots idle {(ResearchSlotSecondsTotal > 0 ? ResearchSlotSecondsIdle / ResearchSlotSecondsTotal * 100d : 0):0}% of open time.");
                sb.AppendLine();
                sb.AppendLine($"## Tiers in open hours (widget open {OpenSeconds / 3600d:0.0}h)");
                for (int i = 0; i < TierTargetHours.Length; i++)
                {
                    double took = TierOpenSeconds(i);
                    sb.AppendLine($"- Tier {i}: {(took < 0d ? "not finished" : $"{took / 3600d:0.0}h")} (target {TierTargetHours[i]:0.##}h)");
                }
                sb.AppendLine();
                sb.AppendLine("## Timeline (played h / real h)");
                foreach (var t in Timeline) sb.AppendLine($"- {t.played / 3600d,6:0.00}h / {t.real / 3600d,6:0.0}h  {t.what}");
                sb.AppendLine();
                sb.AppendLine("## Snapshots");
                foreach (string s in Snapshots) sb.AppendLine(s);
                sb.AppendLine();
                sb.AppendLine("## Spending");
                foreach (var kv in Spent.OrderByDescending(k => k.Value)) sb.AppendLine($"- {kv.Key}: ${kv.Value:N0}");
                if (Warnings.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("## Warnings");
                    foreach (string w in Warnings.Distinct()) sb.AppendLine("- " + w);
                }
                return sb.ToString();
            }
        }

        [MenuItem("TrainIdle/Balance/Playtest Bot (Widget worker, 7 days)", priority = 51)]
        public static void RunWidgetWorkerFromMenu() => RunAndSave(PlaytestProfile.WidgetWorker);

        [MenuItem("TrainIdle/Balance/Playtest Bot (Engaged, 7 days)", priority = 52)]
        public static void RunEngagedFromMenu() => RunAndSave(PlaytestProfile.Engaged);

        [MenuItem("TrainIdle/Balance/Playtest Bot (Casual, 7 days)", priority = 53)]
        public static void RunCasualFromMenu() => RunAndSave(PlaytestProfile.Casual);

        public static string RunAndSave(PlaytestProfile profile)
        {
            Report r = Run(profile);
            string md = r.ToMarkdown();
            string path = $"Temp/Playtest_{profile.name.Replace(' ', '_')}.md";
            File.WriteAllText(path, md);
            Debug.Log($"[TrainIdle] Playtest '{profile.name}' written to {path}");
            return md;
        }

        public static Report Run(PlaytestProfile profile) => Run(profile, null);

        /// <param name="inspect">Optional look at the final game state before it is thrown away (balance debugging).</param>
        public static Report Run(PlaytestProfile profile, Action<GameContext, Report> inspect)
        {
            DefinitionDatabase db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            GameBalance balance = AssetDatabase.LoadAssetAtPath<GameBalance>(BalancePath);
            string savePath = Path.Combine(Path.GetTempPath(), $"trainidle_playtest_{Guid.NewGuid():N}.json");
            EventBus.Clear();
            GameContext ctx = new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(savePath));
            Bot bot = new Bot(ctx, profile);
            try
            {
                ctx.Fleet.EnsureStarterFleet(grantStartingMoney: true);
                bot.Play();
                inspect?.Invoke(ctx, bot.Report);
                return bot.Report;
            }
            finally
            {
                bot.Dispose();
                ctx.Dispose();
                new SaveSystem(savePath).Delete();
                EventBus.Clear();
            }
        }

        // ==================================================================== Bot

        private sealed class Bot : IDisposable
        {
            private readonly GameContext ctx;
            private readonly PlaytestProfile p;
            public readonly Report Report = new Report();
            private double played, real, open;
            private int lastManagerLevel = 1, lastWelfare;
            private readonly HashSet<string> seen = new HashSet<string>();
            private double lastSnapshot = -1d;

            public Bot(GameContext context, PlaytestProfile profile)
            {
                ctx = context;
                p = profile;
                Report.Profile = profile;
                EventBus.Subscribe<ResearchChanged>(OnResearch);
                EventBus.Subscribe<QuestCompleted>(OnQuest);
            }

            public void Dispose()
            {
                EventBus.Unsubscribe<ResearchChanged>(OnResearch);
                EventBus.Unsubscribe<QuestCompleted>(OnQuest);
            }

            private void OnResearch(ResearchChanged e)
            {
                if (!e.Completed && ctx.Tech.TryFindSlot(e.Id, out _, out TechSlot started) && started.kind == TechSlotKind.Milestone)
                    Mark($"start:{e.Id}", $"Started research {started.Title}");
                if (ctx.Tech.TryFindSlot(e.Id, out _, out TechSlot s) && ctx.Tech.IsSlotResearched(e.Id)) Mark($"researched:{e.Id}", $"Researched {s.Title} (T{s.tier} {s.kind})");
                else if (ctx.Tech.TryFindUpgrade(e.Id, out _, out TechSlot slot, out TechUpgrade u) && ctx.Tech.GetUpgradeRank(e.Id) > 0)
                    Mark($"upgrade:{e.Id}:{ctx.Tech.GetUpgradeRank(e.Id)}", $"Upgrade {u.displayName} r{ctx.Tech.GetUpgradeRank(e.Id)} ({slot.Title})");
            }

            private void OnQuest(QuestCompleted e) => Mark($"quest:{e.QuestId}", $"Contract done: {e.QuestId}");

            private void Mark(string key, string text)
            {
                if (!seen.Add(key)) return;
                Report.Timeline.Add((played, real, text));
                if (!Report.FirstAt.ContainsKey(key)) Report.FirstAt[key] = played;
                if (!Report.FirstOpen.ContainsKey(key)) Report.FirstOpen[key] = open;
            }

            // ---------------------------------------------------------------- Clock

            public void Play()
            {
                double day = 24d * 3600d;
                for (int d = 0; d < p.days; d++)
                {
                    double live = p.liveHoursPerDay * 3600d;
                    double t = 0d;
                    while (t < live - 1e-6)
                    {
                        bool firstHour = played < 3600d;
                        double gap = (firstHour ? p.firstHourCheckInMinutes : p.checkInMinutes) * 60d;
                        CheckIn();
                        double step = Math.Min(gap, live - t);
                        Advance(step, live: true);
                        t += step;
                    }
                    CheckIn();
                    // Closed: the same away rewards as the game.
                    DateTime closed = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                    OfflineProgress.Result away = ctx.Offline.Calculate(closed, closed.AddSeconds(day - live));
                    Advance(away.SimulatedSeconds, live: false);
                    ctx.Ticks.FastForwardClocks(away.CountedSeconds - away.SimulatedSeconds);
                    real += away.AwaySeconds - away.SimulatedSeconds;
                    Mark($"day:{d + 1}", $"— end of day {d + 1}: {Summary()}");
                }
                Report.PlayedSeconds = played;
                Report.RealSeconds = real;
                Report.OpenSeconds = open;
            }

            private void Advance(double seconds, bool live)
            {
                const double chunk = 60d;
                double left = seconds;
                while (left > 1e-6)
                {
                    double dt = Math.Min(chunk, left);
                    ctx.Ticks.FastForward(dt, (int)Math.Max(1d, dt / 5d));
                    if (live)
                    {
                        Report.ResearchSlotSecondsTotal += dt * ctx.Tech.ResearchSlotCount;
                        Report.ResearchSlotSecondsIdle += dt * ctx.Tech.FreeResearchSlots;
                    }
                    if (live) open += dt;
                    played += dt;
                    real += dt;
                    left -= dt;
                    if (played - lastSnapshot >= 3600d * (played < 6 * 3600d ? 1d : 4d)) Snapshot();
                    WatchProgress();
                }
            }

            private void WatchProgress()
            {
                foreach (TrainState t in ctx.Fleet.Trains)
                {
                    LocomotiveDef l = ctx.Fleet.GetLocomotive(t);
                    if (l != null && l.Set != null && l.Set.Tier > 0) Mark($"tier:{l.Set.Tier}", $"First Tier {l.Set.Tier} train: {l.DisplayName}");
                    if (l != null && t.locomotiveLevel >= ctx.Fleet.GetLocomotiveMaxLevel(t))
                        Mark($"cap:{l.Id}", $"{l.DisplayName} reached its cap Lv.{t.locomotiveLevel}");
                }
                int lv = ctx.Manager.Level;
                if (lv != lastManagerLevel)
                {
                    lastManagerLevel = lv;
                    Mark($"manager:{lv}", $"Manager Lv.{lv} (lines {ctx.Fleet.MaxTrains}, research slots {ctx.Tech.ResearchSlotCount})");
                }
                int w = HighestWelfare();
                if (w != lastWelfare)
                {
                    lastWelfare = w;
                    Mark($"welfare:{w}", $"Pine Valley Welfare {w}");
                }
                foreach (StationDef s in ctx.Network.Stations)
                    if (ctx.Access.IsStationUnlocked(s)) Mark($"station:{s.Id}", $"Station open: {s.DisplayName}");
            }

            private int HighestWelfare()
            {
                int best = 0;
                foreach (RegionDef r in ctx.Definitions.All<RegionDef>()) best = Math.Max(best, ctx.Development.GetRegionWelfareLevel(r));
                return best;
            }

            private string Summary()
            {
                double perMin = ctx.Fleet.Trains.Sum(t => ctx.Fleet.EstimateIncomePerMinute(t).ToDouble());
                string lines = string.Join(", ", ctx.Fleet.Trains.Select(t =>
                {
                    LocomotiveDef l = ctx.Fleet.GetLocomotive(t);
                    return $"{(l != null ? l.Id : "?")}L{t.locomotiveLevel}+{t.wagons.Count}w";
                }));
                return $"${ctx.Wallet.Money} (+${perMin:0}/min), lifetime ${ctx.Wallet.LifetimeEarned}, Manager Lv.{ctx.Manager.Level}, " +
                       $"Welfare {HighestWelfare()}, lines {ctx.Fleet.Trains.Count}/{ctx.Fleet.MaxTrains} on {DifferentRoutes(ctx)} routes [{lines}], " +
                       $"steel {Mat("scrap_steel")} gears {Mat("brass_gears")} lumber {Mat("resin_lumber")}";
            }

            /// <summary>Lines that visit the same towns in the same order (either way round) count once.</summary>
            private static int DifferentRoutes(GameContext c) => c.Fleet.Trains.Where(FleetManager.HasLine)
                .Select(t => { List<string> s = FleetManager.LineOf(t).stops; string a = string.Join(">", s), b = string.Join(">", Enumerable.Reverse(s)); return string.CompareOrdinal(a, b) < 0 ? a : b; })
                .Distinct().Count();

            private long Mat(string id) => ctx.Inventory.GetAmount(id);

            private void Snapshot()
            {
                lastSnapshot = played;
                string research = string.Join(", ", ctx.Tech.Active.Select(a => $"{a.id} {a.remaining / 60f:0}m"));
                Report.Snapshots.Add($"- **{played / 3600d:0}h** {Summary()}; researching [{research}]");
            }

            // ---------------------------------------------------------------- Check-in

            private void CheckIn()
            {
                Report.CheckIns++;
                int actions = 0;
                if (p.answersEvents)
                {
                    TrainState first = ctx.Fleet.Trains.FirstOrDefault();
                    if (first != null)
                    {
                        if (ctx.Encounters.CurrentEvent.IsActive && ctx.Encounters.TryResolveTravelEvent(first.id, true, out _)) actions++;
                    }
                }

                foreach (QuestDef q in ctx.Quests.GetActiveAndClaimableQuests().ToList())
                    if (ctx.Quests.CanClaim(q) && ctx.Quests.TryClaim(q, out _)) actions++;

                foreach (TrainState t in ctx.Fleet.Trains)
                {
                    if (!t.autoStoreMaterialsAtStop) ctx.Fleet.SetAutoStoreMaterials(t.id, true);
                    if (ctx.Fleet.AutoRepairUnlocked && !t.autoRepair) { ctx.Fleet.SetAutoRepair(t.id, true); actions++; }
                }

                actions += Track("research", DoResearch);
                actions += Track("stations", DoStations);
                actions += Track("lines", DoNewLines);
                foreach (TrainState t in ctx.Fleet.Trains.ToList())
                {
                    actions += DoRoute(t);
                    actions += Track("wagons", () => DoWagons(t));
                }
                actions += Track("upgrades", DoUpgrades);
                if (actions == 0) Report.IdleCheckIns++;
            }

            private int Track(string what, Func<int> act)
            {
                double before = ctx.Wallet.Money.ToDouble();
                int n = act();
                double spent = before - ctx.Wallet.Money.ToDouble();
                Report.Spent[what] = (Report.Spent.TryGetValue(what, out double s0) ? s0 : 0d) + spent;
                return n;
            }

            // ---------------------------------------------------------------- Research

            private int BestLocoTier() => ctx.Fleet.Trains.Select(t => ctx.Fleet.GetLocomotive(t)).Where(l => l != null && l.Set != null).Select(l => l.Set.Tier).DefaultIfEmpty(0).Max();

            /// <summary>Lower = sooner. Locomotive "standard" line and slot/line milestones first, then wagons we can use, then upgrades.</summary>
            private int Priority(TechSlot s)
            {
                if (s.kind == TechSlotKind.Milestone) return 0;
                if (s.item is LocomotiveDef l)
                {
                    // The standard line drives the tiers; a tier without a standard model (Electric) counts its first locomotives.
                    int tier = l.Set != null ? l.Set.Tier : 0;
                    bool tierHasStandard = ctx.Definitions.All<LocomotiveDef>().Any(x => x.Role == LocomotiveRole.Standard && x.Set != null && x.Set.Tier == tier);
                    return l.Role == LocomotiveRole.Standard || (!tierHasStandard && tier > BestLocoTier()) ? 0 : 3;
                }
                if (s.item is WagonDef w) return w.Set != null && w.Set.Tier <= BestLocoTier() + 1 ? 1 : 4;
                return 5;
            }

            private int DoResearch()
            {
                int n = 0;
                for (int guard = 0; guard < 8 && ctx.Tech.FreeResearchSlots > 0; guard++)
                {
                    var options = new List<(int prio, double cost, Func<bool> start, string label)>();
                    foreach (TechTreeDef tree in ctx.Tech.Trees)
                        foreach (TechSlot s in tree.Slots)
                        {
                            if (s == null) continue;
                            TechSlotState st = ctx.Tech.GetSlotState(tree, s);
                            if (st == TechSlotState.Available)
                            {
                                TechSlot slot = s;
                                options.Add((Priority(s), s.moneyCost, () => ctx.Tech.TryStartSlot(slot.id, out _), s.id));
                            }
                            else if (st == TechSlotState.Researched)
                            {
                                foreach (TechUpgrade u in s.upgrades)
                                {
                                    if (u == null || ctx.Tech.GetUpgradeLockReason(s, u) != null) continue;
                                    TechUpgrade up = u;
                                    options.Add((2, ctx.Tech.GetUpgradeMoneyCost(u).ToDouble(), () => ctx.Tech.TryStartUpgrade(up.id, out _), u.id));
                                }
                            }
                        }
                    if (options.Count == 0) return n;

                    bool started = false;
                    double money = ctx.Wallet.Money.ToDouble();
                    foreach (var o in options.OrderBy(o => o.prio).ThenBy(o => o.cost))
                    {
                        // Save up for a top-priority item that is within reach instead of starting a minor one.
                        if (o.prio > 0 && options.Any(x => x.prio == 0 && x.cost > money && x.cost <= money * 4d)) break;
                        if (o.start()) { started = true; n++; break; }
                    }
                    if (!started) return n;
                }
                return n;
            }

            // ---------------------------------------------------------------- Lines

            private int DoNewLines()
            {
                if (ctx.Fleet.Trains.Count >= ctx.Fleet.MaxTrains) return DoReplaceLocomotive();
                List<LocomotiveDef> candidates = ctx.Definitions.All<LocomotiveDef>()
                    .Where(l => ctx.Fleet.GetLocomotiveCraftBlockReason(l) == null)
                    .OrderByDescending(l => l.Set != null ? l.Set.Tier : 0)
                    .ThenBy(l => l.Role == LocomotiveRole.Standard ? 0 : 1).ToList();
                int bestTier = candidates.Select(l => l.Set != null ? l.Set.Tier : 0).DefaultIfEmpty(0).Max();
                foreach (LocomotiveDef l in candidates)
                {
                    // A sensible player saves for the newest tier instead of building an outdated line.
                    if ((l.Set != null ? l.Set.Tier : 0) < bestTier - 1) break;
                    if (!ctx.Fleet.CanAffordLocomotive(l, out string why))
                    {
                        Report.Warnings.Add($"{played / 3600d:0}h: can't afford {l.Id} for a new line: {why}");
                        continue;
                    }
                    // Don't build an old-tier line if a better one is affordable soon.
                    string station = FleetManager.HasLine(ctx.Fleet.Trains[0]) ? FleetManager.LineOf(ctx.Fleet.Trains[0]).stops[0] : null;
                    if (!ctx.Fleet.TryCraftLocomotive(l, station, out _, out TrainState created)) continue;
                    Mark($"line:{ctx.Fleet.Trains.Count}", $"New line #{ctx.Fleet.Trains.Count}: {l.DisplayName} (T{(l.Set != null ? l.Set.Tier : 0)})");
                    Mark($"loco:{l.Id}", $"First {l.DisplayName} built");
                    DoRoute(created, force: true);
                    DoWagons(created);
                    return 1;
                }
                return 0;
            }

            /// <summary>At the line limit: put the best affordable locomotive in front of the weakest line.</summary>
            private int DoReplaceLocomotive()
            {
                TrainState weakest = null;
                double weakestIncome = double.MaxValue;
                foreach (TrainState t in ctx.Fleet.Trains)
                {
                    double inc = ctx.Fleet.EstimateIncomePerMinute(t).ToDouble();
                    if (inc < weakestIncome) { weakestIncome = inc; weakest = t; }
                }
                if (weakest == null) return 0;
                // The oldest line gets the newest locomotive a player can build (tier first, standard role preferred).
                weakest = ctx.Fleet.Trains.OrderBy(t => { LocomotiveDef l0 = ctx.Fleet.GetLocomotive(t); return l0 != null && l0.Set != null ? l0.Set.Tier : 0; })
                    .ThenBy(t => ctx.Fleet.EstimateIncomePerMinute(t).ToDouble()).First();
                LocomotiveDef current = ctx.Fleet.GetLocomotive(weakest);
                int currentTier = current != null && current.Set != null ? current.Set.Tier : 0;
                LocomotiveDef best = ctx.Definitions.All<LocomotiveDef>()
                    .Where(l => (l.Set != null ? l.Set.Tier : 0) > currentTier && ctx.Fleet.GetReplaceLocomotiveBlockReason(weakest, l) == null)
                    .OrderByDescending(l => l.Set != null ? l.Set.Tier : 0).ThenBy(l => l.Role == LocomotiveRole.Standard ? 0 : 1)
                    .FirstOrDefault();
                if (best != null && !ctx.Fleet.CanAffordLocomotive(best, out _)) best = null;
                if (best == null) return 0;
                if (!ctx.Fleet.TryReplaceLocomotive(weakest.id, best, out _)) return 0;
                Mark($"swap:{weakest.id}:{best.Id}", $"Swapped {current?.DisplayName} → {best.DisplayName} on {weakest.name}");
                Mark($"loco:{best.Id}", $"First {best.DisplayName} built");
                DoWagons(weakest);
                return 1;
            }

            private TrainState Probe(TrainState t, RouteData route, IEnumerable<WagonState> wagons)
            {
                TrainState c = new TrainState
                {
                    id = 90000 + t.id, sketchOf = t.id, name = "probe", locomotiveId = t.locomotiveId, locomotiveLevel = t.locomotiveLevel,
                    autoRepair = t.autoRepair, autoStoreMaterialsAtStop = true, route = route.Clone(),
                };
                foreach (WagonState w in wagons) c.wagons.Add(new WagonState { defId = w.defId, level = w.level });
                return c;
            }

            /// <summary>Opens the cheapest neighbouring station once it costs less than a fifth of the money.</summary>
            private int DoStations()
            {
                StationDef next = ctx.Network.Stations.Where(ctx.Access.CanBeBought).OrderBy(s => s.OpenPrice).FirstOrDefault();
                if (next == null || next.OpenPrice > ctx.Wallet.Money.ToDouble() * 0.2d) return 0;
                return ctx.Access.TryOpenStation(next, ctx.Wallet, out _) ? 1 : 0;
            }

            private double Income(TrainState probe) => ctx.Fleet.EstimateIncomePerMinute(probe).ToDouble();

            private int DoRoute(TrainState t, bool force = false)
            {
                // A brand-new line has no wagons yet: judge routes as if it had the starter pair.
                IEnumerable<WagonState> probeWagons = t.wagons.Count > 0 ? (IEnumerable<WagonState>)t.wagons
                    : ctx.Balance.starterWagons.Where(w => w != null).Select(w => new WagonState { defId = w.Id }).ToList();
                double current = FleetManager.HasLine(t) ? Income(Probe(t, FleetManager.LineOf(t), probeWagons)) : 0d;
                RouteData best = null;
                double bestIncome = current;
                LocomotiveDef loco = ctx.Fleet.GetLocomotive(t);
                foreach (RouteData r in Lines())
                {
                    if (!ctx.Access.ValidateRouteAccess(r, loco, out _)) continue;
                    double inc = Income(Probe(t, r, probeWagons));
                    if (inc > bestIncome * (force ? 1d : 1.10d)) { bestIncome = inc; best = r; }
                }
                if (best == null) return 0;
                return ctx.Fleet.TrySetRoute(t.id, best, out _) ? 1 : 0;
            }

            private List<RouteData> lines;
            private int linesFor = -1;

            private int longest;

            /// <summary>
            /// Every line a player could plan: there and back along any way with up to six stations, and every loop.
            /// With many open towns that is thousands, so then only up to four stations.
            /// </summary>
            private List<RouteData> Lines()
            {
                int open = ctx.Network.Tracks.Count(ctx.Access.IsTrackUnlocked);
                if (lines != null && linesFor == open) return lines;
                linesFor = open;
                lines = new List<RouteData>();
                Dictionary<string, List<string>> next = new Dictionary<string, List<string>>();
                foreach (TrackDef t in ctx.Network.Tracks)
                {
                    if (!ctx.Access.IsTrackUnlocked(t)) continue;
                    foreach ((string a, string b) in new[] { (t.StationA.Id, t.StationB.Id), (t.StationB.Id, t.StationA.Id) })
                    {
                        if (!next.TryGetValue(a, out List<string> list)) next[a] = list = new List<string>();
                        list.Add(b);
                    }
                }
                longest = next.Count > 10 ? 4 : 6;
                foreach (string from in next.Keys) Walk(new List<string> { from }, next);
                return lines;
            }

            private void Walk(List<string> way, Dictionary<string, List<string>> next)
            {
                foreach (string to in next[way[way.Count - 1]])
                {
                    if (way.Count >= 3 && to == way[0] && way.All(s => string.CompareOrdinal(way[0], s) <= 0)) // each loop once, from its first station
                        lines.Add(new RouteData { mode = RouteMode.Loop, stops = new List<string>(way) });
                    if (way.Contains(to)) continue;
                    way.Add(to);
                    if (string.CompareOrdinal(way[0], to) < 0) lines.Add(new RouteData { mode = RouteMode.PingPong, stops = new List<string>(way) }); // not both directions
                    if (way.Count < longest) Walk(way, next);
                    way.RemoveAt(way.Count - 1);
                }
            }

            // ---------------------------------------------------------------- Wagons

            private int DoWagons(TrainState t)
            {
                int n = 0;
                if (!FleetManager.HasLine(t)) return 0;
                RouteData line = FleetManager.LineOf(t);
                List<WagonDef> all = ctx.Definitions.All<WagonDef>().ToList();
                for (int guard = 0; guard < 12; guard++)
                {
                    TrainStats stats = ctx.Fleet.GetStats(t);
                    double baseInc = Income(Probe(t, line, t.wagons));
                    WagonDef bestDef = null;
                    double bestGain = 0d;
                    int sellIndex = -1;

                    bool free = t.wagons.Count < stats.WagonSlots;
                    foreach (WagonDef w in all)
                    {
                        if (!ctx.Tech.IsItemUnlocked(w) || w.Category == WagonCategory.Special) continue;
                        if (!ctx.Wallet.CanAfford(new BigNumber(w.CraftMoney)) || !ctx.Inventory.CanAffordMaterials(w.CraftMaterials, out _)) continue;
                        if (free)
                        {
                            if (ctx.Fleet.GetWagonAttachBlockReason(t, w) != null) continue;
                            var ws = t.wagons.Concat(new[] { new WagonState { defId = w.Id } });
                            double gain = Income(Probe(t, line, ws)) - baseInc;
                            if (gain > bestGain) { bestGain = gain; bestDef = w; sellIndex = -1; }
                        }
                        else
                        {
                            // Replace the weakest wagon of the same category with a better model.
                            for (int i = 0; i < t.wagons.Count; i++)
                            {
                                WagonDef old = ctx.Fleet.GetWagonDefs(t)[i];
                                if (old == null || old.Category != w.Category || old.Id == w.Id) continue;
                                LocomotiveDef lc = ctx.Fleet.GetLocomotive(t);
                                if (lc == null || !lc.CanPullKind(w.Kind) || (w.Set != null && lc.Set != null && w.Set.Tier > lc.Set.Tier)) continue;
                                var ws = t.wagons.Where((_, k) => k != i).Concat(new[] { new WagonState { defId = w.Id } });
                                double gain = Income(Probe(t, line, ws)) - baseInc;
                                if (gain > bestGain && gain > baseInc * 0.08d && w.CraftMoney < ctx.Wallet.Money.ToDouble() * 0.6d)
                                {
                                    // Kind / tier checks: temporarily remove and test.
                                    bestGain = gain; bestDef = w; sellIndex = i;
                                }
                            }
                        }
                    }
                    if (bestDef == null) break;
                    if (sellIndex >= 0)
                    {
                        WagonDef oldDef = ctx.Fleet.GetWagonDefs(t)[sellIndex];
                        if (!ctx.Fleet.TrySellWagon(t.id, sellIndex, out _)) break;
                        if (!ctx.Fleet.TryBuyWagon(t.id, bestDef, out _))
                        {
                            ctx.Fleet.TryBuyWagon(t.id, oldDef, out _); // couldn't attach it after all: put the old one back
                            Report.Warnings.Add($"Swap to {bestDef.Id} failed on {t.locomotiveId}");
                            break;
                        }
                        Mark($"wagonswap:{bestDef.Id}", $"Swapped in {bestDef.DisplayName}");
                    }
                    else if (!ctx.Fleet.TryBuyWagon(t.id, bestDef, out _)) break;
                    Mark($"wagon:{bestDef.Id}", $"First {bestDef.DisplayName} bought");
                    n++;
                }
                return n;
            }

            // ---------------------------------------------------------------- Upgrades

            private int DoUpgrades()
            {
                int n = 0;
                double goal = SavingsGoal();
                for (int guard = 0; guard < 200; guard++)
                {
                    var options = new List<(double cost, Func<bool> act)>();
                    foreach (TrainState t in ctx.Fleet.Trains)
                    {
                        TrainState train = t;
                        if (t.locomotiveLevel < ctx.Fleet.GetLocomotiveMaxLevel(t))
                            options.Add((ctx.Fleet.GetLocomotiveUpgradeCost(t).ToDouble(), () => ctx.Fleet.TryUpgradeLocomotive(train.id, out _)));
                        List<WagonDef> defs = ctx.Fleet.GetWagonDefs(t);
                        for (int i = 0; i < t.wagons.Count; i++)
                        {
                            int idx = i;
                            if (defs[i] != null && t.wagons[i].level < ctx.Fleet.GetWagonMaxLevel(defs[i]))
                                options.Add((ctx.Fleet.GetWagonUpgradeCost(t, i).ToDouble(), () => ctx.Fleet.TryUpgradeWagon(train.id, idx, out _)));
                        }
                    }
                    bool done = false;
                    double money = ctx.Wallet.Money.ToDouble();
                    foreach (var o in options.OrderBy(o => o.cost))
                    {
                        if (goal > 0d && money - o.cost < goal * 0.5d) break; // keep saving for research / the next line
                        if (o.act()) { n++; done = true; break; }
                    }
                    if (!done) break;
                }
                return n;
            }

            /// <summary>Money a sensible player keeps for the next top-priority research or locomotive.</summary>
            private double SavingsGoal()
            {
                double money = ctx.Wallet.Money.ToDouble();
                List<double> goals = new List<double>();
                if (ctx.Tech.FreeResearchSlots > 0)
                    foreach (TechTreeDef tree in ctx.Tech.Trees)
                        foreach (TechSlot s in tree.Slots)
                            if (s != null && Priority(s) == 0 && ctx.Tech.GetSlotState(tree, s) == TechSlotState.Available)
                                goals.Add(s.moneyCost);
                // Next line, or (at the line limit) the newest standard locomotive for an older line.
                int lowestTier = ctx.Fleet.Trains.Select(t => ctx.Fleet.GetLocomotive(t)).Where(l => l != null).Select(l => l.Set != null ? l.Set.Tier : 0).DefaultIfEmpty(0).Min();
                bool atCap = ctx.Fleet.Trains.Count >= ctx.Fleet.MaxTrains;
                LocomotiveDef newest = ctx.Definitions.All<LocomotiveDef>()
                    .Where(l => ctx.Tech.IsItemUnlocked(l) && (l.CraftMinWelfare <= 0 || HighestWelfare() >= l.CraftMinWelfare))
                    .OrderByDescending(l => l.Set != null ? l.Set.Tier : 0).ThenBy(l => l.Role == LocomotiveRole.Standard ? 0 : 1).FirstOrDefault();
                if (newest != null && (!atCap || (newest.Set != null ? newest.Set.Tier : 0) > lowestTier)) goals.Add(newest.CraftMoney);
                double goal = goals.Where(g => g > 0d).DefaultIfEmpty(0d).Min();
                return goal > money * 6d ? 0d : goal;
            }
        }
    }
}
