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
        [Tooltip("Build paths in the order the points are spent (\"tour\", \"tour\", \"city\"...). Empty = never spends a point, and then Tier 4 stays closed.")]
        public string[] build = { "freight", "freight", "freight", "freight", "freight" };

        /// <summary>A build for every tier (0 first) instead of one for the whole game: the player takes the points back when the times change.</summary>
        public string[][] buildByTier;
        public static readonly string[][] WithTheTimes =
        {
            new[] { "city" }, new[] { "city" }, new[] { "city", "freight" }, new[] { "freight", "tour", "tour" }, new[] { "freight", "tour", "tour", "tour", "tour" },
        };

        /// <summary>The builds that must all work: each path to the end, and pairs of three and two ranks.</summary>
        public static readonly (string name, string[] build)[] Builds =
        {
            ("No build", new string[0]),
            ("Freight Baron", new[] { "freight", "freight", "freight", "freight", "freight" }),
            ("City Lines", new[] { "city", "city", "city", "city", "city" }),
            ("Grand Tour", new[] { "tour", "tour", "tour", "tour", "tour" }),
            ("Special Carrier", new[] { "valley", "valley", "valley", "valley", "valley" }),
            ("Freight + Valley", new[] { "freight", "freight", "freight", "valley", "valley" }),
            ("City + Tour", new[] { "city", "city", "city", "tour", "tour" }),
            ("Tour + Valley", new[] { "tour", "tour", "tour", "valley", "valley" }),
        };

        public PlaytestProfile With(string title, string[] path) { name = $"{name}, {title}"; build = path; return this; }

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

            /// <summary>The last tier has no next locomotive: it ends with the last contract, The Golden Spike.</summary>
            public const string LastTierEnd = "quest:golden_spike";

            /// <summary>Open seconds from the first locomotive of this tier to the first of the next; -1 when it wasn't finished.</summary>
            public double TierOpenSeconds(int tier) =>
                FirstOpen.TryGetValue(tier >= TierTargetHours.Length - 1 ? LastTierEnd : $"tier:{tier + 1}", out double to) && (tier == 0 || FirstOpen.ContainsKey($"tier:{tier}"))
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
                    if (played - lastSnapshot >= 3600d * (played < 14 * 3600d ? 1d : 4d)) Snapshot();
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
                string build = ctx.Tech.DescribeBuild();
                double perMin = ctx.Fleet.Trains.Sum(t => ctx.Fleet.EstimateIncomePerMinute(t).ToDouble());
                string lines = string.Join(", ", ctx.Fleet.Trains.Select(t =>
                {
                    LocomotiveDef l = ctx.Fleet.GetLocomotive(t);
                    return $"{(l != null ? l.Id : "?")}L{t.locomotiveLevel}+{string.Join("/", t.wagons.GroupBy(w => w.defId).Select(g => $"{g.Count()}{g.Key}"))}{(FleetManager.HasLine(t) && FleetManager.LineOf(t).StopCount < FleetManager.LineOf(t).stops.Count ? "=direct:" + FleetManager.LineOf(t).stops.First() + "-" + FleetManager.LineOf(t).stops.Last() : "")}";
                }));
                return $"{(build.Length > 0 ? build + ": " : "")}${ctx.Wallet.Money} (+${perMin:0}/min), lifetime ${ctx.Wallet.LifetimeEarned}, Manager Lv.{ctx.Manager.Level}, " +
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
                string research = string.Join(", ", ctx.Tech.Active.Select(a => a.waiting ? $"{a.id} next" : $"{a.id} {a.remaining / 60f:0}m"));
                Report.Snapshots.Add($"- **{played / 3600d:0}h** {Summary()}; researching [{research}]; next: {NextUp()}");
            }

            /// <summary>What the next top-priority research is waiting for (balance debugging).</summary>
            private string NextUp()
            {
                List<string> found = new List<string>();
                foreach (TechTreeDef tree in ctx.Tech.Trees)
                    foreach (TechSlot s in tree.Slots)
                    {
                        if (s == null || Priority(s) != 0) continue;
                        TechSlotState st = ctx.Tech.GetSlotState(tree, s);
                        if (st == TechSlotState.Available)
                            found.Add($"{s.id} costs ${new BigNumber(s.moneyCost)} + {string.Join(" ", s.materials.Where(m => m.resource != null).Select(m => $"{m.amount} {m.resource.Id}"))}");
                        else if (st == TechSlotState.Locked && s.prerequisites.All(id => ctx.Tech.IsSlotResearched(id)))
                            found.Add($"{s.id} needs {string.Join(" + ", s.requirements.Where(q => q != null && !ctx.Tech.IsRequirementMet(q)).Select(ctx.Tech.DescribeRequirement))}");
                    }
                return found.Count == 0 ? "nothing" : string.Join("; ", found);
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

                actions += DoBuild();
                actions += Track("research", DoResearch);
                actions += Track("upgrades", DoWantedLevels);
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

            /// <summary>Spends free build points on the next rank of the planned paths.</summary>
            private int DoBuild()
            {
                int n = 0;
                if (p.buildByTier != null)
                {
                    // Points beyond the plan's list stay on its last path.
                    string[] want = p.buildByTier[ctx.Tech.IsSlotResearched("electrification") ? 4 : Math.Min(BestLocoTier(), p.buildByTier.Length - 1)];
                    if (ctx.Tech.SpentBuildPoints > 0 && !ReferenceEquals(want, p.build) && want.Distinct().Sum(x => Math.Min(ctx.Tech.GetPathRank(x), want.Count(y => y == x))) < ctx.Tech.SpentBuildPoints)
                    {
                        if (ctx.Tech.BuildResetPrice.ToDouble() > ctx.Wallet.Money.ToDouble() * 0.5d || !ctx.Tech.TryResetBuild(out _)) return 0;
                        Mark($"reset:{BestLocoTier()}", $"Took the build points back for {want[0]}");
                    }
                    if (!ReferenceEquals(want, p.build)) { p.build = want; buildChain = null; }
                }
                while (ctx.Tech.FreeBuildPoints > 0 && ctx.Tech.SpentBuildPoints < p.build.Length)
                {
                    string path = p.build[ctx.Tech.SpentBuildPoints];
                    if (!ctx.Tech.TryStartSlot($"build_{path}_{ctx.Tech.GetPathRank(path) + 1}", out string why)) { Report.Warnings.Add($"Build rank on {path}: {why}"); break; }
                    n++;
                }
                return n;
            }

            private HashSet<string> buildChain;

            /// <summary>The models this build's path ranks unlock, and every model that has to be researched before them.</summary>
            private bool OfPath(TechSlot s)
            {
                if (buildChain == null)
                {
                    buildChain = new HashSet<string>();
                    List<TechSlot> all = ctx.Tech.Trees.SelectMany(t => t.Slots).Where(x => x != null && x.kind != TechSlotKind.BuildRank).ToList();
                    var open = new Queue<TechSlot>(all.Where(x => x.requirements.Any(r =>
                        r != null && r.type == TechRequirementType.PathRank && p.build.Count(b => b == r.text) >= r.intValue)));
                    while (open.Count > 0)
                    {
                        TechSlot next = open.Dequeue();
                        if (!buildChain.Add(next.id)) continue;
                        foreach (TechSlot before in all.Where(x => next.prerequisites.Contains(x.id))) open.Enqueue(before);
                    }
                }
                return buildChain.Contains(s.id);
            }

            /// <summary>A model of this tier on the build's path needs this one first.</summary>
            private bool LeadsToThisTier(TechSlot s) => ctx.Tech.Trees.SelectMany(t => t.Slots).Any(x => x != null && (x.prerequisites.Contains(s.id) || x.requirements.Any(r => r != null && r.type == TechRequirementType.SlotResearched && r.text == s.id)) && OfPath(x) &&
                (x.tier >= BestLocoTier() || LeadsToThisTier(x)));

            /// <summary>Wagons of the paths this build has points on, also those that need no rank.</summary>
            private bool MyKind(WagonDef w) => ctx.Tech.Trees.SelectMany(t => t.Slots).Any(s => s != null && s.item is WagonDef x && x.Kind == w.Kind &&
                s.requirements.Any(r => r != null && r.type == TechRequirementType.PathRank && p.build.Contains(r.text)));

            /// <summary>Upgrades of what runs in the fleet come before the rest.</summary>
            private int UpgradePriority(TechSlot s) => s.item != null && ctx.Fleet.Trains.Any(t => t.locomotiveId == s.item.Id || t.wagons.Any(w => w.defId == s.item.Id)) ? s.tier >= BestLocoTier() ? 2 : 4 : 5;

            /// <summary>Lower = sooner. Locomotive "standard" line and slot/line milestones first, then wagons we can use, then upgrades.</summary>
            private int Priority(TechSlot s)
            {
                if (s.kind == TechSlotKind.Milestone) return 0;
                if (p.buildByTier != null && s.tier < BestLocoTier() && s.requirements.Any(r => r != null && r.type == TechRequirementType.PathRank) && !LeadsToThisTier(s)) return 5; // Tier 3: straight for the Eco Shunter and what it needs
                if (s.item is LocomotiveDef l)
                {
                    // The standard line drives the tiers; a tier without a standard model (Electric) counts its first locomotives.
                    int tier = l.Set != null ? l.Set.Tier : 0;
                    bool tierHasStandard = ctx.Definitions.All<LocomotiveDef>().Any(x => x.Role == LocomotiveRole.Standard && x.Set != null && x.Set.Tier == tier);
                    return l.Role == LocomotiveRole.Standard || (!tierHasStandard && tier > BestLocoTier()) || (OfPath(s) && tier <= BestLocoTier()) ? 0 : OfPath(s) ? 1 : 3;
                }
                if (s.item is WagonDef x && !OfPath(s) && !(x.Kind == WagonKind.Coach || x.Kind == WagonKind.Standard) && !MyKind(x)) return 5;
                if (s.item is WagonDef w) return w.Set != null && w.Set.Tier <= BestLocoTier() + 1 ? 1 : 4;
                return 5;
            }

            private int DoResearch()
            {
                int n = 0;
                for (int guard = 0; guard < 8 && (ctx.Tech.FreeResearchSlots > 0 || ctx.Tech.CanQueueResearch); guard++)
                {
                    var options = new List<(int prio, double cost, Func<bool> start, IReadOnlyList<ResourceAmount> mats)>();
                    foreach (TechTreeDef tree in ctx.Tech.Trees)
                        foreach (TechSlot s in tree.Slots)
                        {
                            if (s == null || s.kind == TechSlotKind.BuildRank) continue; // DoBuild spends the points
                            TechSlotState st = ctx.Tech.GetSlotState(tree, s);
                            if (st == TechSlotState.Available)
                            {
                                TechSlot slot = s;
                                options.Add((Priority(s) == 0 && ctx.Tech.NextTierFactor(s) > 1.7f ? 3 : Priority(s), s.moneyCost, () => ctx.Tech.TryStartSlot(slot.id, out _), s.materials));
                            }
                            else if (st == TechSlotState.Researched)
                            {
                                foreach (TechUpgrade u in s.upgrades)
                                {
                                    if (u == null || ctx.Tech.GetUpgradeLockReason(s, u) != null) continue;
                                    TechUpgrade up = u;
                                    options.Add((UpgradePriority(s), ctx.Tech.GetUpgradeMoneyCost(u).ToDouble(), () => ctx.Tech.TryStartUpgrade(up.id, out _), u.materials));
                                }
                            }
                        }
                    if (options.Count == 0) return n;

                    bool started = false;
                    double money = ctx.Wallet.Money.ToDouble();
                    double goal = SavingsGoal();
                    foreach (var o in options.OrderBy(o => o.prio).ThenBy(o => o.cost))
                    {
                        // While saving up for something big, only small projects run on the side.
                        if (o.prio > 0 && ((goal > 0d && o.cost > goal * 0.1d && money - o.cost < goal) || !CanSpare(o.mats))) continue;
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
                    .ThenBy(l => MyRole(l) ? 0 : l.Role == LocomotiveRole.Standard ? 1 : 2).ToList();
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

            /// <summary>
            /// At the line limit: the swap that adds the most income, with the wagons that would be bought for it. Nobody
            /// swaps for a locomotive that earns less than the old one.
            /// </summary>
            private int DoReplaceLocomotive()
            {
                TrainState line = null;
                LocomotiveDef best = null;
                double bestGain = 0d;
                int level = 0;
                SavingsGoal();
                int newestTier = ctx.Definitions.All<LocomotiveDef>().Where(l => ctx.Tech.IsItemUnlocked(l)).Select(TierOf).DefaultIfEmpty(0).Max();
                foreach (TrainState t in ctx.Fleet.Trains)
                {
                    if (!FleetManager.HasLine(t)) continue;
                    double now = ctx.Fleet.EstimateIncomePerMinute(t).ToDouble();
                    int tier = TierOf(ctx.Fleet.GetLocomotive(t));
                    foreach (LocomotiveDef l in ctx.Definitions.All<LocomotiveDef>())
                    {
                        bool sidestep = p.build.Length > 0 && TierOf(l) == tier && l.Id != t.locomotiveId; // a build swaps to its own type
                        if ((TierOf(l) <= tier && !sidestep) || ctx.Fleet.GetReplaceLocomotiveBlockReason(t, l) != null || !ctx.Fleet.CanAffordLocomotive(l, out _)) continue;
                        if (TierOf(l) < newestTier && !CanSpare(l.CraftMaterials)) continue; // an older model isn't worth the materials the next tier needs
                        TrainState plan = WithNewWagons(ctx.Fleet.SketchWithLocomotive(t, l), l);
                        double gain = Income(plan) - now;
                        if (sidestep && gain < now * 0.15d) continue;
                        if (gain > bestGain) { bestGain = gain; best = l; line = t; level = plan.locomotiveLevel; }
                    }
                }
                if (best == null) return 0;
                LocomotiveDef old = ctx.Fleet.GetLocomotive(line);
                if (!ctx.Fleet.TryReplaceLocomotive(line.id, best, out _)) return 0;
                Mark($"swap:{line.id}:{best.Id}", $"Swapped {old?.DisplayName} → {best.DisplayName} on {line.name}");
                Mark($"loco:{best.Id}", $"First {best.DisplayName} built");
                DoWagons(line);
                while (line.locomotiveLevel < level && ctx.Fleet.TryUpgradeLocomotive(line.id, out _)) { } // the levels the swap was judged with
                return 1;
            }

            /// <summary>The train with every free slot filled, every wagon replaced that a new Lv.0 one beats, and the locomotive levels the rest of the money and materials buy.</summary>
            private TrainState WithNewWagons(TrainState sketch, LocomotiveDef loco)
            {
                RouteData line = FleetManager.LineOf(sketch);
                TrainState p1 = Probe(sketch, line, sketch.wagons);
                double left = ctx.Wallet.Money.ToDouble() - loco.CraftMoney;
                List<WagonDef> models = ctx.Definitions.All<WagonDef>().Where(w => w.Category != WagonCategory.Special && ctx.Tech.IsItemUnlocked(w) &&
                    loco.CanPull(w) && (w.Set != null ? w.Set.Tier : 0) <= TierOf(loco) && (w.Set != null ? w.Set.Tier : 0) >= TierOf(loco) - 1).ToList();
                double best = Income(p1);
                for (int i = 0; i < 12; i++)
                {
                    TrainStats stats = ctx.Fleet.GetStats(p1);
                    List<WagonDef> defs = ctx.Fleet.GetWagonDefs(p1);
                    bool free = i >= p1.wagons.Count;
                    if (free && p1.wagons.Count >= stats.WagonSlots) break;
                    WagonState pick = null;
                    foreach (WagonDef w in models)
                    {
                        if (w.CraftMoney > left) continue;
                        if (free && defs.Count(d => d != null && d.Category == w.Category) >= (w.Category == WagonCategory.Passenger ? stats.PassengerSlots : stats.CargoSlots)) continue;
                        if (!free && (defs[i] == null || defs[i].Category != w.Category)) continue;
                        WagonState fresh = new WagonState { defId = w.Id };
                        List<WagonState> trial = new List<WagonState>(p1.wagons);
                        if (free) trial.Add(fresh); else trial[i] = fresh;
                        double income = Income(Probe(p1, line, trial));
                        if (income > best) { best = income; pick = fresh; }
                    }
                    if (pick == null) { if (free) break; continue; }
                    if (free) p1.wagons.Add(pick); else p1.wagons[i] = pick;
                    left -= models.First(w => w.Id == pick.defId).CraftMoney;
                }
                UpgradeCostCurve curve = loco.UpgradeCost;
                Dictionary<string, long> used = loco.CraftMaterials.Where(m => m.resource != null).GroupBy(m => m.resource.Id).ToDictionary(g => g.Key, g => g.Sum(m => m.amount));
                while (p1.locomotiveLevel < ctx.Fleet.GetLocomotiveMaxLevel(p1))
                {
                    int lv = p1.locomotiveLevel;
                    left -= curve.MoneyCostAt(lv).ToDouble();
                    foreach (ResourceAmount m in curve.materials)
                        if (m.resource != null) used[m.resource.Id] = (used.TryGetValue(m.resource.Id, out long u) ? u : 0L) + curve.MaterialCostAt(m, lv);
                    if (left < 0d || used.Any(u => ctx.Inventory.GetAmount(u.Key) < u.Value)) break;
                    p1.locomotiveLevel++;
                }
                return p1;
            }

            /// <summary>A locomotive of the paths this build has points on.</summary>
            private bool MyRole(LocomotiveDef l) => l.Role != LocomotiveRole.Standard && ctx.Tech.Trees.SelectMany(t => t.Slots).Any(s => s != null && s.item == l && OfPath(s));

            private static int TierOf(LocomotiveDef l) => l != null && l.Set != null ? l.Set.Tier : 0;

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
                // Sectors first: the one its first path leans to, else any, once it costs less than half of the money.
                List<SectorDef> closed = ctx.Network.Stations.Select(s => s.Sector).Where(ctx.Access.CanOpenSector).Distinct().ToList();
                if (closed.Count > 0 && ctx.Access.NextSectorPrice.ToDouble() <= ctx.Wallet.Money.ToDouble() * 0.5d)
                {
                    string path = p.build.Length > 0 ? p.build[0] : null;
                    return ctx.Access.TryOpenSector(closed.FirstOrDefault(s => s.LeansTo == path) ?? closed[0], ctx.Wallet, out _) ? 1 : 0;
                }
                StationDef next = ctx.Network.Stations.Where(ctx.Access.CanBeBought).OrderBy(s => s.OpenPrice).FirstOrDefault();
                if (next == null || next.OpenPrice > ctx.Wallet.Money.ToDouble() * 0.2d) return 0;
                return ctx.Access.TryOpenStation(next, ctx.Wallet, out _) ? 1 : 0;
            }

            private double Income(TrainState probe) => ctx.Fleet.EstimateIncomePerMinute(probe).ToDouble();

            /// <summary>When each line was last planned, and with what train: nobody replans every line at every glance.</summary>
            private readonly Dictionary<int, (string train, double at)> planned = new Dictionary<int, (string, double)>();

            private int DoRoute(TrainState t, bool force = false)
            {
                string key = $"{t.locomotiveId} {t.wagons.Count} {ctx.Network.Tracks.Count(ctx.Access.IsTrackUnlocked)}";
                if (!force && planned.TryGetValue(t.id, out var plan) && plan.train == key && played - plan.at < 3600d) return 0;
                planned[t.id] = (key, played);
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
                // Direct trips with special freight are judged with the wagons a player would buy for them.
                if (ctx.Tech.GetPathRank("valley") > 0)
                {
                    WagonDef van = ctx.Definitions.All<WagonDef>().Where(w => IsSpecial(w) && ctx.Tech.IsItemUnlocked(w) && loco != null && loco.CanPull(w) && (w.Set == null || loco.Set == null || w.Set.Tier <= loco.Set.Tier))
                        .OrderByDescending(w => w.Set != null ? w.Set.Tier : 0).ThenByDescending(w => w.CraftMoney).FirstOrDefault();
                    foreach (WagonDef special in ctx.Definitions.All<WagonDef>().Where(w => van != null && IsSpecial(w) && w.Set == van.Set && ctx.Tech.IsItemUnlocked(w)))
                    {
                        List<WagonState> with = probeWagons.Select(w => ctx.Definitions.TryGet(w.defId, out WagonDef d) && d.Category == WagonCategory.Cargo ? new WagonState { defId = special.Id, level = w.level } : w).ToList();
                        foreach (RouteData r in DirectLines())
                        {
                            if (!ctx.Access.ValidateRouteAccess(r, loco, out _)) continue;
                            double inc = Income(Probe(t, r, with));
                            if (inc > bestIncome * 1.02d) { bestIncome = inc; best = r; }
                        }
                    }
                }
                if (best == null) return 0;
                return ctx.Fleet.TrySetRoute(t.id, best, out _) ? 1 : 0;
            }

            private static bool IsSpecial(WagonDef w) => w.Kind == WagonKind.LiquidTanker || w.Kind == WagonKind.Vault || w.Kind == WagonKind.CarefulVan;

            /// <summary>There and back between two towns that want special freight, without a stop on the way.</summary>
            private IEnumerable<RouteData> DirectLines()
            {
                Func<StationDef, bool> wants = s => s.Services.Any(x => x == TownService.Liquids || x == TownService.Valuables || x == TownService.FragileGoods);
                List<TrackDef> tracks = ctx.Network.Tracks.Where(ctx.Access.IsTrackUnlocked).ToList();
                List<StationDef> towns = tracks.SelectMany(t => new[] { t.StationA, t.StationB }).Distinct().Where(wants).ToList();
                foreach (StationDef from in towns)
                {
                    Dictionary<StationDef, float> far = new Dictionary<StationDef, float> { [from] = 0f };
                    Dictionary<StationDef, StationDef> back = new Dictionary<StationDef, StationDef>();
                    for (bool changed = true; changed;)
                    {
                        changed = false;
                        foreach (TrackDef t in tracks)
                            foreach ((StationDef a, StationDef b) in new[] { (t.StationA, t.StationB), (t.StationB, t.StationA) })
                                if (far.TryGetValue(a, out float d) && (!far.TryGetValue(b, out float old) || d + t.Length < old - 0.5f)) { far[b] = d + t.Length; back[b] = a; changed = true; }
                    }
                    foreach (StationDef to in towns)
                    {
                        if (string.CompareOrdinal(from.Id, to.Id) >= 0 || !back.ContainsKey(to)) continue;
                        List<string> way = new List<string>();
                        for (StationDef s = to; s != null; s = back.TryGetValue(s, out StationDef p) ? p : null) way.Insert(0, s.Id);
                        RouteData r = new RouteData { mode = RouteMode.PingPong };
                        for (int i = 0; i < way.Count; i++) r.Add(way[i], i > 0 && i < way.Count - 1);
                        yield return r;
                    }
                }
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
                double goal = SavingsGoal();
                for (int guard = 0; guard < 12; guard++)
                {
                    TrainStats stats = ctx.Fleet.GetStats(t);
                    double baseInc = Income(Probe(t, line, t.wagons));
                    WagonDef bestDef = null;
                    double bestGain = 0d;
                    int sellIndex = -1, swapLevel = 0;

                    bool free = t.wagons.Count < stats.WagonSlots;
                    foreach (WagonDef w in all)
                    {
                        if (!ctx.Tech.IsItemUnlocked(w) || w.Category == WagonCategory.Special) continue;
                        if (!ctx.Wallet.CanAfford(new BigNumber(w.CraftMoney)) || !ctx.Inventory.CanAffordMaterials(w.CraftMaterials, out _) || (t.wagons.Count >= 2 && !CanSpare(w.CraftMaterials))) continue;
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
                                if (lc == null || !lc.CanPull(w) || (w.Set != null && lc.Set != null && w.Set.Tier > lc.Set.Tier)) continue;
                                // A new model starts at Lv.0 and the old one is levelled, so it is judged with the levels bought right after it.
                                double price = w.CraftMoney - ctx.Fleet.GetWagonSellRefund(old).ToDouble();
                                double most = ctx.Wallet.Money.ToDouble() * 0.6d;
                                for (int lv = 0; lv <= ctx.Fleet.GetWagonMaxLevel(w) && price <= most; price += w.UpgradeCost.MoneyCostAt(lv).ToDouble(), lv++)
                                {
                                    var ws = t.wagons.Where((_, k) => k != i).Concat(new[] { new WagonState { defId = w.Id, level = lv } });
                                    double gain = Income(Probe(t, line, ws)) - baseInc;
                                    // Worth it: earned back within an hour and a half, or before the next big purchase.
                                    if (gain <= baseInc * 0.03d || (price > gain * 90d && !Sooner(goal, price, gain))) continue;
                                    if (gain > bestGain) { bestGain = gain; bestDef = w; sellIndex = i; swapLevel = lv; }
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
                    for (int i = 0; i < swapLevel && sellIndex >= 0; i++)
                        if (!ctx.Fleet.TryUpgradeWagon(t.id, t.wagons.Count - 1, out _)) break;
                    Mark($"wagon:{bestDef.Id}", $"First {bestDef.DisplayName} bought");
                    n++;
                }
                return n;
            }

            // ---------------------------------------------------------------- Upgrades

            /// <summary>
            /// Buys the upgrade that pays for itself soonest, but only while that also brings the next big purchase closer:
            /// saving up plus the higher income must not take longer than just saving up. Levels that the next research
            /// asks for ("Red Tank Engine at its cap") come first.
            /// </summary>
            private int DoUpgrades()
            {
                int n = DoWantedLevels();
                TrainState wanted = LineToLevel();
                double goal = SavingsGoal();
                if (wanted != null) goal = ctx.Fleet.GetLocomotiveUpgradeCost(wanted).ToDouble();
                List<(int train, int part, double cost, double gain)> options = new List<(int, int, double, double)>();
                foreach (TrainState t in ctx.Fleet.Trains) AddUpgradeOptions(options, t);
                HashSet<(int, int)> cannot = new HashSet<(int, int)>();
                for (int guard = 0; guard < 200; guard++)
                {
                    double money = ctx.Wallet.Money.ToDouble();
                    var next = options.Where(o => o.gain > 0d && o.cost <= money && !cannot.Contains((o.train, o.part))).OrderBy(o => o.cost / o.gain).FirstOrDefault();
                    if (next.gain <= 0d) break;
                    if (!Sooner(goal, next.cost, next.gain)) break;
                    TrainState on = ctx.Fleet.GetTrain(next.train);
                    UpgradeCostCurve curve = next.part < 0 ? ctx.Fleet.GetLocomotive(on).UpgradeCost : ctx.Fleet.GetWagonDefs(on)[next.part].UpgradeCost;
                    int level = next.part < 0 ? on.locomotiveLevel : on.wagons[next.part].level;
                    bool ok = !CanSpare(curve.materials, level, curve) ? false : next.part < 0 ? ctx.Fleet.TryUpgradeLocomotive(next.train, out _) : ctx.Fleet.TryUpgradeWagon(next.train, next.part, out _);
                    if (!ok) { cannot.Add((next.train, next.part)); continue; } // no materials
                    n++;
                    options.RemoveAll(o => o.train == next.train);
                    AddUpgradeOptions(options, ctx.Fleet.GetTrain(next.train));
                }
                return n;
            }

            /// <summary>Is the savings goal reached no later when this is bought first?</summary>
            private bool Sooner(double goal, double cost, double gainPerMinute)
            {
                if (goal <= 0d) return true;
                double money = ctx.Wallet.Money.ToDouble(), income = Math.Max(1e-6, ctx.Fleet.Trains.Sum(t => Income(t)));
                return Math.Max(0d, goal - money + cost) / (income + gainPerMinute) <= Math.Max(0d, goal - money) / income + 1e-9;
            }

            private void AddUpgradeOptions(List<(int train, int part, double cost, double gain)> options, TrainState t)
            {
                if (!FleetManager.HasLine(t)) return;
                RouteData line = FleetManager.LineOf(t);
                double now = Income(Probe(t, line, t.wagons));
                if (t.locomotiveLevel < ctx.Fleet.GetLocomotiveMaxLevel(t))
                {
                    TrainState p1 = Probe(t, line, t.wagons);
                    p1.locomotiveLevel++;
                    options.Add((t.id, -1, ctx.Fleet.GetLocomotiveUpgradeCost(t).ToDouble(), Income(p1) - now));
                }
                List<WagonDef> defs = ctx.Fleet.GetWagonDefs(t);
                for (int i = 0; i < t.wagons.Count; i++)
                {
                    if (defs[i] == null || t.wagons[i].level >= ctx.Fleet.GetWagonMaxLevel(defs[i])) continue;
                    TrainState p1 = Probe(t, line, t.wagons);
                    p1.wagons[i].level++;
                    options.Add((t.id, i, ctx.Fleet.GetWagonUpgradeCost(t, i).ToDouble(), Income(p1) - now));
                }
            }

            private int DoWantedLevels()
            {
                int n = 0;
                TrainState wanted = LineToLevel();
                while (wanted != null && ctx.Fleet.TryUpgradeLocomotive(wanted.id, out _)) { n++; wanted = LineToLevel(); }
                return n;
            }

            /// <summary>The line whose locomotive the next top-priority research wants at a higher level, or null.</summary>
            private TrainState LineToLevel()
            {
                foreach (TechTreeDef tree in ctx.Tech.Trees)
                    foreach (TechSlot s in tree.Slots)
                    {
                        if (s == null || Priority(s) != 0 || ctx.Tech.GetSlotState(tree, s) != TechSlotState.Locked) continue;
                        if (s.prerequisites.Any(id => !ctx.Tech.IsSlotResearched(id))) continue;
                        TechRequirement r = s.requirements.FirstOrDefault(x => x != null && !ctx.Tech.IsRequirementMet(x));
                        if (r == null || r.type != TechRequirementType.ModelAtLevel) continue;
                        return ctx.Fleet.Trains.Where(t => r.model != null && t.locomotiveId == r.model.Id).OrderByDescending(t => t.locomotiveLevel).FirstOrDefault();
                    }
                return null;
            }

            /// <summary>Materials for the next top-priority research and the next big purchase (see SavingsGoal): nobody spends the last gears they are waiting for.</summary>
            private List<ResourceAmount> reserved = new List<ResourceAmount>();

            /// <summary>Raises what is kept of each material to at least this much.</summary>
            private void Reserve(IReadOnlyList<ResourceAmount> mats)
            {
                foreach (ResourceAmount m in mats)
                {
                    if (m.resource == null || reserved.Any(x => x.resource == m.resource && x.amount >= m.amount)) continue;
                    reserved.RemoveAll(x => x.resource == m.resource);
                    reserved.Add(m);
                }
            }

            private bool CanSpare(IReadOnlyList<ResourceAmount> cost, int level = -1, UpgradeCostCurve curve = null)
            {
                foreach (ResourceAmount c in cost)
                {
                    if (c.resource == null) continue;
                    long amount = curve != null ? curve.MaterialCostAt(c, level) : c.amount;
                    if (amount <= 0) continue;
                    long keep = reserved.Where(x => x.resource == c.resource).Sum(x => x.amount);
                    if (keep > 0 && ctx.Inventory.GetAmount(c.resource.Id) - amount < keep) return false;
                }
                return true;
            }

            /// <summary>Money a sensible player keeps for the next top-priority research or locomotive.</summary>
            private double SavingsGoal()
            {
                double goal = 0d;
                reserved = new List<ResourceAmount>();
                void Consider(double money, IReadOnlyList<ResourceAmount> mats)
                {
                    if (money <= 0d || (goal > 0d && money >= goal)) return;
                    goal = money;
                    Reserve(mats);
                }
                if (ctx.Tech.FreeResearchSlots > 0)
                    foreach (TechTreeDef tree in ctx.Tech.Trees)
                        foreach (TechSlot s in tree.Slots)
                            if (s != null && Priority(s) == 0 && ctx.Tech.NextTierFactor(s) <= 1.7f && ctx.Tech.GetSlotState(tree, s) == TechSlotState.Available)
                            {
                                Consider(s.moneyCost, s.materials);
                                Reserve(s.materials);
                            }
                // Next line, or (at the line limit) the newest standard locomotive for an older line.
                int lowestTier = ctx.Fleet.Trains.Select(t => TierOf(ctx.Fleet.GetLocomotive(t))).DefaultIfEmpty(0).Min();
                bool atCap = ctx.Fleet.Trains.Count >= ctx.Fleet.MaxTrains;
                LocomotiveDef newest = ctx.Definitions.All<LocomotiveDef>()
                    .Where(l => ctx.Tech.IsItemUnlocked(l) && (l.CraftMinWelfare <= 0 || HighestWelfare() >= l.CraftMinWelfare))
                    .OrderByDescending(TierOf).ThenBy(l => l.Role == LocomotiveRole.Standard ? 0 : 1).FirstOrDefault();
                if (newest != null && (!atCap || TierOf(newest) > lowestTier)) Consider(newest.CraftMoney, newest.CraftMaterials);
                return goal;
            }
        }
    }
}
