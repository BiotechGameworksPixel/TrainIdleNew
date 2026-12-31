"""Puts the new Tiers 0 to 2 (docs/BUILDS.md, "Calculated values") into the game.

  python docs/plans/tiers_0_to_2/apply.py           checks everything and compiles a copy; the game is not touched
  python docs/plans/tiers_0_to_2/apply.py --apply   the same, then backs the files up and writes them

  --diff also prints what changes in the data files. --to <folder> writes the changed files into a copy of the project.

Every edit states what it expects to find. If somebody changed that place since, the script stops before writing anything.
Before --apply: Unity not in Play mode, nobody else saving scripts.
"""
import datetime, glob, os, re, shutil, subprocess, sys, tempfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
os.chdir(ROOT)
DATA, S, T = 'Assets/_Project/Data/', 'Assets/_Project/Scripts/', 'Assets/_Project/Tests/EditMode/'
files, crlf, problems = {}, {}, []


def text(p):
    if p not in files:
        raw = open(p, 'rb').read().decode('utf-8')
        crlf[p] = '\r\n' in raw
        files[p] = raw.replace('\r\n', '\n')
    return files[p]


def sub(p, old, new):
    t = text(p)
    if t.count(old) != 1:
        problems.append(f'{p}: found {t.count(old)}x instead of once: {old[:90]!r}')
        return
    files[p] = t.replace(old, new)


# ---------------------------------------------------------------- tree data
TREES = {n: DATA + f'TechTrees/Tech_{n}.asset' for n in ('Locomotives', 'PassengerWagons', 'CargoWagons')}


def slot(sid):
    for p in TREES.values():
        m = re.search(rf'\n  - id: {sid}\n.*?(?=\n  - id: |\Z)', text(p), re.S)
        if m:
            return p, m.group(0)
    problems.append(f'no slot {sid}')
    return None, ''


def put(p, old, new):
    files[p] = files[p].replace(old, new, 1)


def field(sid, name, old, new):
    p, b = slot(sid)
    line = f'\n    {name}: {old}\n'
    if b.count(line) != 1:
        problems.append(f'{sid}.{name} is not {old} any more')
        return
    put(p, b, b.replace(line, f'\n    {name}: {new}\n'))


def need(sid, kind, value, what='', only=False):
    """Adds a requirement (3 = slot researched, 6 = train lines, 10 = path rank)."""
    p, b = slot(sid)
    m = re.search(r'\n    requirements:(.*?)(?=\n    reveal:)', b, re.S)
    if not m:
        problems.append(f'{sid} has no requirements')
        return
    had = '' if only or m.group(1).strip() == '[]' else m.group(1)
    row = (f'\n    - type: {kind}\n      intValue: {value}\n      moneyValue: 0\n      text: {what}\n'
           '      model: {fileID: 0}\n      quest: {fileID: 0}\n      customLabel: ')
    put(p, b, b.replace(m.group(0), '\n    requirements:' + had + row, 1))


def upgrades_longer(sid, factor):
    p, b = slot(sid)
    new = re.sub(r'\n      researchSeconds: (\S+)', lambda m: f'\n      researchSeconds: {round(float(m[1]) * factor)}', b)
    if new == b:
        problems.append(f'{sid} has no upgrades')
    put(p, b, new)


def dearer(sid, cost, seconds, new_seconds):
    field(sid, 'moneyCost', cost, cost * 2)
    field(sid, 'researchSeconds', seconds, new_seconds)
    upgrades_longer(sid, new_seconds / seconds)


STEEL = '{fileID: 11400000, guid: c3baa480a51043c4c9704a2e507d9b2c, type: 2}'
GEARS = '{fileID: 11400000, guid: 3efb67e78fd10ae4ba222fdf667d19cd, type: 2}'

# Tier 0: Iron Mare is the quick goal and brings the second line.
field('iron_mare', 'moneyCost', 10500, 1200)
field('iron_mare', 'researchSeconds', 600, 120)
p, b = slot('iron_mare')
for old, new in ((f'    - resource: {STEEL}\n      amount: 6\n    - resource: {GEARS}\n      amount: 4\n', f'    - resource: {STEEL}\n      amount: 2\n'),
                 ('      intValue: 6\n', '      intValue: 3\n'), ('customLabel: Red Tank Engine at its Lv.6 cap', 'customLabel: Red Tank Engine at Lv.3')):
    if b.count(old) != 1:
        problems.append(f'iron_mare: {old[:60]!r}')
    put(p, b, b.replace(old, new, 1)); p, b = slot('iron_mare')
field('iron_mare', 'grantsBuildPoints', 1, 0)
field('iron_mare', 'grantsTrainLines', 0, 1)
LOCO = DATA + 'Locomotives/Loco_IronMare.asset'
sub(LOCO, 'craftMoney: 10500', 'craftMoney: 2500')
sub(LOCO, f'  - resource: {STEEL}\n    amount: 10\n  - resource: {GEARS}\n    amount: 6\n', f'  - resource: {STEEL}\n    amount: 3\n  - resource: {GEARS}\n    amount: 2\n')
sub(LOCO, 'craftMinWelfare: 1', 'craftMinWelfare: 0')
sub(DATA + 'Tracks/Track_Oakridge_Lakeside.asset', '  length: 5000\n', '  length: 1200\n')
p, b = slot('red_tank_engine')
m = re.search(r'- id: t0_firebox\n.*?researchSeconds: 180\n', b, re.S)
if m: put(p, b, b.replace(m[0], m[0].replace('researchSeconds: 180', 'researchSeconds: 60'), 1))
else: problems.append('t0_firebox is not 180 s any more')

# Tier 1: standard and sample wagons only; the rest waits for Steel Duke.
for w in ('iron_parlor', 'picnic_coach', 'tinker_wagon', 'padded_van', 'iron_combi'):
    need(w, 3, 1, 'steel_duke')
for l, path in (('iron_ox', 'freight'), ('iron_comet', 'city'), ('iron_terrier', 'valley')):
    need(l, 3, 1, 'steel_duke')
    need(l, 10, 1, path)
    field(l, 'researchSeconds', 750, 600)
need('iron_flatbed', 10, 1, 'freight')
field('iron_flatbed', 'researchSeconds', 600, 300)
field('steel_duke', 'moneyCost', 180000, 270000)
field('steel_duke', 'researchSeconds', 1440, 1200)
need('steel_duke', 6, 3)
field('steel_duke', 'grantsBuildPoints', 1, 2)
field('steel_duke', 'grantsTrainLines', 0, 1)
field('electrification', 'grantsTrainLines', 1, 0)

# Tier 2: builds.
need('rail_telegraph', 3, 1, 'steel_duke')
field('rail_telegraph', 'researchSeconds', 1200, 600)
for l, cost in (('steel_arrow', 240000), ('steel_titan', 240000), ('steel_terrier', 240000), ('steel_pacer', 225000), ('steel_sprinter', 225000), ('steel_grandee', 225000)):
    dearer(l, cost, 1680, 2700)
for w, cost, sec in (('steel_flatbed', 135000, 1200), ('steel_fullback', 135000, 1200), ('oil_tanker', 150000, 1440), ('strongbox_car', 180000, 1440),
                     ('insulated_van', 132000, 1320), ('dining_car', 150000, 1440), ('steel_sleeper', 135000, 1200), ('steel_long_sleeper', 135000, 1200),
                     ('observation_car', 126000, 1200), ('steel_highcap', 120000, 1200)):
    dearer(w, cost, sec, 2400)
for w in ('steel_boxcar', 'steel_commuter'):
    dearer(w, 120000, 1200, 2100)
for g in ('diesel_engines', 'diesel_workhorse'):
    field(g, 'researchSeconds', 2880, 1500)  # one after the other; five times as long without know-how

# ---------------------------------------------------------------- manager levels, balance, sectors, contracts
p = DATA + 'ManagerLevels.asset'
rows = re.split(r'(?=\n  - totalXp: )', text(p))
if len(rows) != 16: problems.append('ManagerLevels has no 15 levels')
for level, name, old, new in ((2, 'trainLines', 1, 0), (2, 'moneyReward', 0, 500), (3, 'trainLines', 0, 1), (3, 'researchSlots', 1, 0), (4, 'trainLines', 1, 0),
                              (7, 'researchSlots', 1, 0), (7, 'researchSpeedBonus', 0, 0.1)):
    if f'\n    {name}: {old}\n' not in rows[level]: problems.append(f'Manager Lv.{level} {name} is not {old} any more')
    rows[level] = rows[level].replace(f'\n    {name}: {old}\n', f'\n    {name}: {new}\n', 1)
files[p] = ''.join(rows)

p = DATA + 'GameBalance.asset'
sub(p, '\n  researchSlots: 2\n', '\n  researchSlots: 1\n')
sub(p, '\n  aheadOfTimePenaltyPerTier: 0.5\n', '\n  aheadOfTimePenaltyPerTier: 0\n  nextTierResearchFactor: 5\n  knowHowNeeded:\n  - 0\n  - 5\n  - 10\n  - 10\n'
    '  sectorPrices:\n  - 250000\n  - 900000\n  - 4000000\n  sectorsNeedSlot: steel_duke\n')
sub(DATA + 'Sectors/Sector_Lakeshore.asset', '\n  leansTo: city', '\n  leansTo: city\n  openAtStart: 1')
sub(DATA + 'Quests/Quest_SurveyQuarryLine.asset', '    Lv.1. Opens Ironvale Quarry.\n', '    Lv.1. Ironvale Quarry then opens for free once Quarryside is yours.\n')
sub(DATA + 'Quests/Quest_QuarryOreRun.asset', 'Ironvale Quarry is open and its yard is full.', 'The quarry line is surveyed and the yards are full.')

# ---------------------------------------------------------------- code: data classes
p = S + 'Data/GameBalance.cs'
sub(p, '''        [Min(0f)] public float aheadOfTimePenaltyPerTier = 0.5f;
''', '''        [Min(0f)] public float aheadOfTimePenaltyPerTier = 0.5f;
        [Tooltip("Research of the next tier takes this many times as long without any know-how (5 = five times). It falls to 1 while the player researches models and upgrades of the current tier. 1 = off.")]
        [Min(1f)] public float nextTierResearchFactor = 1f;
        [Tooltip("Know-how for the normal time, per current tier (0 first): every researched model and every upgrade rank of that tier counts 1.")]
        public System.Collections.Generic.List<int> knowHowNeeded = new System.Collections.Generic.List<int>();
        [Header("Sectors")]
        [Tooltip("What the first, second, third … sector costs to open, in whatever order. Empty = every sector is open.")]
        public System.Collections.Generic.List<double> sectorPrices = new System.Collections.Generic.List<double>();
        [Tooltip("Sectors can be opened once this slot is researched (empty = from the start).")]
        public string sectorsNeedSlot;
        [Header("Research (Tech Tree), continued")]
''')
sub(S + 'Data/SectorDef.cs', '''        [SerializeField] private string leansTo;
''', '''        [SerializeField] private string leansTo;
        [Tooltip("Open in a new game. The others are opened for money (GameBalance ▸ Sector Prices).")]
        [SerializeField] private bool openAtStart;
''')
sub(S + 'Data/SectorDef.cs', '''        public string LeansTo => leansTo;
''', '''        public string LeansTo => leansTo;
        public bool OpenAtStart => openAtStart;
''')

# ---------------------------------------------------------------- code: research
p = S + 'Game/Progression/TechTreeManager.cs'
sub(p, '''seconds *= 1f + penalty * tiersAhead;
''', '''seconds *= 1f + penalty * tiersAhead;
            seconds *= NextTierFactor(slot);
''')
files[S + 'Game/Progression/TechTreeManager.KnowHow.cs'] = '''using System;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>
    /// Know-how: the next tier takes much longer to research until the player has researched enough models and upgrades of
    /// the tier they are in. So upgrades are the way forward while the next tier is still out of reach.
    /// The time is fixed when a project starts.
    /// </summary>
    public sealed partial class TechTreeManager
    {
        /// <summary>Researched models and milestones of this tier, plus every upgrade rank inside them.</summary>
        public int KnowHow(int tier)
        {
            int n = 0;
            foreach (TechTreeDef t in Trees)
                foreach (TechSlot s in t.Slots)
                {
                    if (s == null || s.tier != tier || s.kind == TechSlotKind.BuildRank || !IsSlotResearched(s.id)) continue;
                    n++;
                    foreach (TechUpgrade u in s.upgrades)
                        if (u != null) n += GetUpgradeRank(u.id);
                }
            return n;
        }

        /// <summary>Know-how of this tier that brings the next one down to its normal time (0 = no wait).</summary>
        public int KnowHowNeeded(int tier) =>
            balance != null && balance.knowHowNeeded != null && tier >= 0 && tier < balance.knowHowNeeded.Count ? Math.Max(0, balance.knowHowNeeded[tier]) : 0;

        /// <summary>1 = normal time. More for models above the best locomotive researched so far, less with every bit of know-how.</summary>
        public float NextTierFactor(TechSlot slot)
        {
            if (slot == null || balance == null || slot.kind == TechSlotKind.BuildRank || slot.tier <= HighestLocomotiveTier) return 1f;
            int needed = KnowHowNeeded(slot.tier - 1);
            if (needed <= 0) return 1f;
            float missing = 1f - Math.Min(1f, KnowHow(slot.tier - 1) / (float)needed);
            return 1f + Math.Max(0f, balance.nextTierResearchFactor - 1f) * missing;
        }

        /// <summary>The Builds page opens with the first build point (or with ranks from an older save).</summary>
        public bool BuildsOpen => BuildPoints > 0 || SpentBuildPoints > 0;
    }
}
'''
p = S + 'Game/UI/Widget/TechTreePanel.cs'
sub(p, '''            right.SetInfo(info.ToString());

            ActiveResearch a''', '''            float factor = tech.NextTierFactor(slot);
            if (!silhouette && state != TechSlotState.Researched && factor > 1.005f)
                info.Append($"\\nNew ground: takes {factor:0.0}x as long. Tier {slot.tier - 1} know-how {tech.KnowHow(slot.tier - 1)}/{tech.KnowHowNeeded(slot.tier - 1)}: every Tier {slot.tier - 1} model or upgrade you research makes it quicker.");
            right.SetInfo(info.ToString());

            ActiveResearch a''')
sub(p, '''() => { tab = tTab; selected = null; RefreshNow(); }, true,''', '''() =>
                    {
                        if (tTab == TechTab.Builds && !tech.BuildsOpen) { Toast("The Builds page opens with the Tier 1 standard locomotive."); return; }
                        tab = tTab; selected = null; RefreshNow();
                    }, true,''')

# ---------------------------------------------------------------- code: sectors
p = S + 'Game/World/NetworkAccess.cs'
sub(p, '''    /// <summary>
    /// Decides which parts''', '''    /// <summary>Published when the player opens a sector.</summary>
    public readonly struct SectorOpened
    {
        public readonly string SectorId;
        public SectorOpened(string sectorId) { SectorId = sectorId; }
    }

    /// <summary>
    /// Decides which parts''')
sub(p, 'public sealed class NetworkAccess', 'public sealed partial class NetworkAccess')
sub(p, '''UnlockAll || opened.Contains(station.Id)) return true;
''', '''UnlockAll || opened.Contains(station.Id)) return true;
            if (IsBehindClosedSector(station)) return false;
''')
sub(p, '''            if (opened.Contains(station.Id)) return null;

''', '''            if (opened.Contains(station.Id)) return null;
            if (IsBehindClosedSector(station)) return GetSectorLockReason(station.Sector);

''')
sub(p, '''            if (station == null || IsStationUnlocked(station)) return null;
''', '''            if (station == null || IsStationUnlocked(station)) return null;
            if (IsBehindClosedSector(station)) return SectorsAvailable ? $"${NextSectorPrice}" : "Tier 2";
''')
sub(p, 'IsStationVisible(station) && GetRailReason(station) == null;', 'IsStationVisible(station) && !IsBehindClosedSector(station) && GetRailReason(station) == null;')
sub(p, '''            if (station.OpenPrice <= 0d) { reason = GetStationLockReason(station); return false; }
''', '''            if (station.OpenPrice <= 0d || IsBehindClosedSector(station)) { reason = GetStationLockReason(station); return false; }
''')
sub(p, 'private class Snapshot { public List<string> opened = new List<string>(); }', '''private class Snapshot
        {
            public List<string> opened = new List<string>();
            public List<string> sectors = new List<string>();
        }''')
sub(p, 'new Snapshot { opened = new List<string>(opened) }', 'new Snapshot { opened = new List<string>(opened), sectors = new List<string>(openedSectors) }')
sub(p, '''            opened.Clear();
            Snapshot snap = UnityEngine.JsonUtility.FromJson<Snapshot>(json);
''', '''            opened.Clear();
            openedSectors.Clear();
            Snapshot snap = UnityEngine.JsonUtility.FromJson<Snapshot>(json);
            if (snap?.sectors != null) openedSectors.UnionWith(snap.sectors);
''')
files[S + 'Game/World/NetworkAccess.Sectors.cs'] = '''using System;
using System.Collections.Generic;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>
    /// Sectors opened one by one (GameBalance ▸ Sector Prices): the price depends on how many are open, not on which. The
    /// free towns of a new game stay open in every sector. In an older save a sector counts as open once a town that costs
    /// money is open in it, so nobody loses a town.
    /// </summary>
    public sealed partial class NetworkAccess
    {
        private readonly HashSet<string> openedSectors = new HashSet<string>();
        private IReadOnlyList<double> sectorPrices;
        private string sectorsNeedSlot;
        private Func<string, bool> isResearched;
        private Func<string, string> titleOf;

        /// <summary>Without this call (or without prices) every sector is open.</summary>
        public void SetSectorRules(IReadOnlyList<double> prices, string needSlot, Func<string, bool> researched, Func<string, string> title)
        {
            sectorPrices = prices;
            sectorsNeedSlot = needSlot;
            isResearched = researched;
            titleOf = title;
            ResetBaseline();
        }

        /// <summary>The player is far enough to open sectors.</summary>
        public bool SectorsAvailable => string.IsNullOrEmpty(sectorsNeedSlot) || (isResearched != null && isResearched(sectorsNeedSlot));

        public bool IsSectorOpen(SectorDef sector)
        {
            if (sector == null || UnlockAll || sectorPrices == null || sectorPrices.Count == 0) return true;
            if (sector.OpenAtStart || openedSectors.Contains(sector.Id)) return true;
            foreach (StationDef s in network.Stations)
                if (s.Sector == sector && s.OpenPrice > 0d && opened.Contains(s.Id)) return true;
            return false;
        }

        /// <summary>What the next sector costs, whichever it is.</summary>
        public BigNumber NextSectorPrice
        {
            get
            {
                if (sectorPrices == null || sectorPrices.Count == 0) return BigNumber.Zero;
                HashSet<SectorDef> open = new HashSet<SectorDef>();
                foreach (StationDef s in network.Stations)
                    if (s.Sector != null && !s.Sector.OpenAtStart && IsSectorOpen(s.Sector)) open.Add(s.Sector);
                return new BigNumber(sectorPrices[Math.Min(open.Count, sectorPrices.Count - 1)]);
            }
        }

        /// <summary>Closed, and only the money is missing.</summary>
        public bool CanOpenSector(SectorDef sector) => sector != null && !IsSectorOpen(sector) && SectorsAvailable;

        public bool TryOpenSector(SectorDef sector, Wallet wallet, out string reason)
        {
            reason = null;
            if (sector == null) { reason = "Unknown sector."; return false; }
            if (IsSectorOpen(sector)) { reason = $"{sector.DisplayName} is already open."; return false; }
            if (!SectorsAvailable) { reason = GetSectorLockReason(sector); return false; }
            BigNumber price = NextSectorPrice;
            if (wallet == null || !wallet.TrySpend(price)) { reason = $"{sector.DisplayName} costs ${price} to open."; return false; }
            openedSectors.Add(sector.Id);
            EventBus.Publish(new SectorOpened(sector.Id));
            AnnounceNewUnlocks();
            return true;
        }

        private string GetSectorLockReason(SectorDef sector) => SectorsAvailable
            ? $"{sector.DisplayName} is closed. Opening the sector costs ${NextSectorPrice}: click a town in it on the map."
            : $"{sector.DisplayName} can be opened after {(titleOf != null ? titleOf(sectorsNeedSlot) : sectorsNeedSlot)} is researched.";

        private bool IsBehindClosedSector(StationDef station) =>
            (station.OpenPrice > 0d || station.RequiredWelfareLevel > 0 || (station.UnlockQuests != null && station.UnlockQuests.Count > 0))
            && !IsSectorOpen(station.Sector);
    }
}
'''
p = S + 'Game/GameContext.cs'
sub(p, '''            Access.SetQuestLookup(Quests.IsCompleted);
''', '''            Access.SetQuestLookup(Quests.IsCompleted);
            if (balance != null)
                Access.SetSectorRules(balance.sectorPrices, balance.sectorsNeedSlot, Tech.IsSlotResearched,
                    id => Tech.TryFindSlot(id, out _, out TechSlot s) ? s.Title : id);
''')
sub(p, '''            Watch<StationUnlocked>(on, OnStationUnlocked);
''', '''            Watch<StationUnlocked>(on, OnStationUnlocked);
            Watch<SectorOpened>(on, OnSectorOpened);
''')
sub(p, '''        private void OnStationUnlocked(StationUnlocked _) => Saves.RequestSave();
''', '''        private void OnStationUnlocked(StationUnlocked _) => Saves.RequestSave();
        private void OnSectorOpened(SectorOpened _) => Saves.RequestSave();
''')
p = S + 'Game/UI/Widget/MapPanel.cs'
sub(p, '''            string locked = ctx.Access?.GetStationLockReason(station);
            if (locked != null)
            {
''', '''            string locked = ctx.Access?.GetStationLockReason(station);
            if (locked != null && ctx.Access.CanOpenSector(station.Sector))
            {
                // A sector is dear: the first click asks, the second one opens it.
                SectorDef sector = station.Sector;
                TrainIdle.Core.BigNumber price = ctx.Access.NextSectorPrice;
                if (askedSector != sector && ctx.Wallet.CanAfford(price))
                {
                    askedSector = sector;
                    Toast($"Click again to open {sector.DisplayName} for ${price}.");
                    return;
                }
                askedSector = null;
                Toast(ctx.Access.TryOpenSector(sector, ctx.Wallet, out string no) ? $"{sector.DisplayName} is open. Its towns can be opened now." : no);
                RefreshPins(ctx);
                if (hovered != null) ShowCard(hovered);
                return;
            }
            askedSector = null;
            if (locked != null)
            {
''')
sub(p, '''        /// <summary>
        /// Adds a stop to the plan. If it isn't next''', '''        private SectorDef askedSector; // clicked once, waits for the second click

        /// <summary>
        /// Adds a stop to the plan. If it isn't next''')
p = S + 'Editor/PlaytestBot.cs'
sub(p, '''                StationDef next = ctx.Network.Stations.Where(ctx.Access.CanBeBought)''', '''                // Sectors first: the one its first path leans to, else any, once it costs less than half of the money.
                List<SectorDef> closed = ctx.Network.Stations.Select(s => s.Sector).Where(ctx.Access.CanOpenSector).Distinct().ToList();
                if (closed.Count > 0 && ctx.Access.NextSectorPrice.ToDouble() <= ctx.Wallet.Money.ToDouble() * 0.5d)
                {
                    string path = p.build.Length > 0 ? p.build[0] : null;
                    return ctx.Access.TryOpenSector(closed.FirstOrDefault(s => s.LeansTo == path) ?? closed[0], ctx.Wallet, out _) ? 1 : 0;
                }
                StationDef next = ctx.Network.Stations.Where(ctx.Access.CanBeBought)''')

# ---------------------------------------------------------------- tests
p = T + 'PacingRegressionTests.cs'
sub(p, '''                double minutes = new TravelProfile(track''', '''                if (track.Id == "track_oakridge_lakeside") continue; // the tutorial track: about a minute and a half
                double minutes = new TravelProfile(track''')
files[T + 'TierPlanTests.cs'] = '''using System.IO;
using System.Linq;
using NUnit.Framework;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;

namespace TrainIdle.Tests
{
    /// <summary>Tiers 0 to 2 as planned in docs/BUILDS.md: know-how, sectors opened one by one, a rhythm of its own for every build.</summary>
    public sealed class TierPlanTests
    {
        private DefinitionDatabase db;
        private GameBalance balance;
        private string savePath;
        private GameContext ctx;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>("Assets/_Project/Data/DefinitionDatabase.asset");
            balance = AssetDatabase.LoadAssetAtPath<GameBalance>("Assets/_Project/Data/GameBalance.asset");
            savePath = Path.Combine(Path.GetTempPath(), $"trainidle_tiers_{System.Guid.NewGuid():N}.json");
            ctx = new GameContext(db, balance, new SystemTimeProvider(), new SaveSystem(savePath));
            ctx.Fleet.EnsureStarterFleet(grantStartingMoney: true);
        }

        [TearDown]
        public void TearDown()
        {
            ctx?.Dispose();
            new SaveSystem(savePath).Delete();
            EventBus.Clear();
        }

        private void Know(params string[] slots)
        {
            string json = ctx.Tech.Capture();
            string had = System.Text.RegularExpressions.Regex.Match(json, "\\"researchedSlots\\":\\\\s*\\\\[([^\\\\]]*)\\\\]").Groups[1].Value;
            string all = string.Join(",", had.Split(',').Where(s => s.Length > 0).Concat(slots.Select(s => $"\\"{s}\\"")).Distinct());
            ctx.Tech.Restore(System.Text.RegularExpressions.Regex.Replace(json, "\\"researchedSlots\\":\\\\s*\\\\[[^\\\\]]*\\\\]", $"\\"researchedSlots\\":[{all}]"));
        }

        private TechSlot Slot(string id) { Assert.IsTrue(ctx.Tech.TryFindSlot(id, out _, out TechSlot s), id); return s; }

        [Test]
        public void TheNextTierGetsQuicker_WithEveryModelOfThisOne()
        {
            Assert.AreEqual(1f, ctx.Tech.NextTierFactor(Slot("iron_mare")), 1e-4f, "the tutorial doesn't wait");
            Know("iron_mare", "steel_duke");
            Assert.AreEqual(4.5f, ctx.Tech.NextTierFactor(Slot("diesel_engines")), 1e-3f);
            Assert.AreEqual(1f, ctx.Tech.NextTierFactor(Slot("steel_titan")), 1e-4f, "this tier is normal");
            Know("steel_titan", "steel_flatbed", "steel_fullback", "steel_boxcar");
            Assert.AreEqual(2.5f, ctx.Tech.NextTierFactor(Slot("diesel_engines")), 1e-3f);
            Know("steel_commuter", "steel_arrow", "steel_pacer", "steel_sprinter", "steel_terrier", "steel_grandee");
            Assert.AreEqual(1f, ctx.Tech.NextTierFactor(Slot("diesel_engines")), 1e-4f);
        }

        [Test]
        public void SectorsOpenOneByOne_InAnyOrder_AndAreSaved()
        {
            StationDef quarry = ctx.Network.GetStation("goldenfield");
            Assert.IsTrue(ctx.Access.IsStationUnlocked("millbrook"), "the starting towns are open everywhere");
            Assert.IsFalse(ctx.Access.CanBeBought(quarry));
            Assert.IsFalse(ctx.Access.TryOpenSector(quarry.Sector, ctx.Wallet, out _), "needs Steel Duke");
            Know("iron_mare", "steel_duke");
            Assert.AreEqual(250000d, ctx.Access.NextSectorPrice.ToDouble(), 1d);
            ctx.Wallet.Add(new BigNumber(1e9));
            Assert.IsTrue(ctx.Access.TryOpenSector(quarry.Sector, ctx.Wallet, out string why), why);
            Assert.IsTrue(ctx.Access.CanBeBought(quarry));
            Assert.AreEqual(900000d, ctx.Access.NextSectorPrice.ToDouble(), 1d);
            string json = ctx.Access.Capture();
            ctx.Access.Restore("{\\"opened\\":[]}");
            Assert.IsFalse(ctx.Access.IsSectorOpen(quarry.Sector));
            ctx.Access.Restore(json);
            Assert.IsTrue(ctx.Access.IsSectorOpen(quarry.Sector));
        }

        [Test]
        public void AnOlderSaveKeepsTheSectorsItUses()
        {
            StationDef quarry = ctx.Network.GetStation("goldenfield");
            ctx.Access.Restore("{\\"opened\\":[\\"goldenfield\\"]}");
            Assert.IsTrue(ctx.Access.IsStationUnlocked(quarry));
            Assert.IsTrue(ctx.Access.IsSectorOpen(quarry.Sector));
        }

        [Test]
        public void LinesAndResearchSlotsAddUp()
        {
            int lines = db.All<TechTreeDef>().SelectMany(t => t.Slots).Sum(s => s.grantsTrainLines);
            int slots = db.All<TechTreeDef>().SelectMany(t => t.Slots).Sum(s => s.grantsResearchSlots);
            Assert.AreEqual(10, balance.managerLevels.TrainLinesAt(15) + lines);
            Assert.AreEqual(1, balance.researchSlots);
            Assert.AreEqual(2, slots);
        }
    }
}
'''


# ================================================================ gaps found when walking through the plan (Sarp, 2026-12-30)
import hashlib

# Materials: ten minutes bring about 6 steel; the train itself needs 3 of them.
p, b = slot('iron_mare')
old = f'    materials:\n    - resource: {STEEL}\n      amount: 2\n    researchSeconds: 120\n'
if b.count(old) != 1: problems.append('iron_mare materials')
put(p, b, b.replace(old, old.replace('amount: 2', 'amount: 1'), 1))
sub(LOCO, f'  - resource: {STEEL}\n    amount: 3\n  - resource: {GEARS}', f'  - resource: {STEEL}\n    amount: 2\n  - resource: {GEARS}')
# Steel Duke must be buildable at the end of Tier 1: with 8 towns Welfare 2 comes later than that.
sub(DATA + 'Locomotives/Loco_SteelDuke.asset', 'craftMinWelfare: 2', 'craftMinWelfare: 1')

# Texts that would be wrong or say too little.
TL = TREES['Locomotives']
p, b = slot('steel_duke')
put(p, b, b.replace('\n    description: \n', '\n    description: The start of Tier 2. It brings a build point, another train line and more\n      sectors on the map.\n', 1))
sub(TL, "    description: 'Dispatchers wire ahead: +1 research slot (two things researched\n      at once becomes three).'\n", "    description: 'Dispatchers wire ahead: +1 research slot.'\n")
sub(TL, 'Opens the Electric era. +1 train\n      line.\n', 'Opens the Electric era.\n')
QD = DATA + 'Quests/'
sub(QD + 'Quest_SecondLine.asset', 'description: Build a second locomotive in the Shop. Each locomotive runs its own\n    line.\n',
    'description: Research the Iron Mare. It brings a second train line. Then build a second\n    locomotive in the Shop.\n')
sub(QD + 'Quest_SummitGrandOpening.asset', 'raise Pine Valley to Welfare Lv.2 so Summit\n    Lodge can open its doors.\n', 'raise Pine Valley to Welfare Lv.2. Summit\n    Lodge then opens for free once High Moors is yours.\n')
sub(DATA + 'Tours/Tour_Map.asset', 'so a good line often crosses more than one.\n', 'so a good line often crosses more than one.\n      From Tier 2 on you open more of them for money, in the order you like.\n')
sub(DATA + 'Tours/Tour_Research.asset', "Higher ranks open that path's later models and make its trains\n      better.\n", "Higher ranks open that path's later models and make its trains\n      better. The first point comes with the Tier 1 standard locomotive.\n")
sub(DATA + 'Tours/Tour_Research.asset', 'They take a research\n      slot too.\n', 'They take a research\n      slot too, and they make the next tier quicker to research.\n')

# Contracts that lead through the new steps. New objective types go to the end of the list (saved by number).
sub(S + 'Data/DataEnums.cs', '''        CraftLocomotive,
        GatherResource
''', '''        CraftLocomotive,
        GatherResource,
        /// <summary>amount = tier of the best locomotive researched.</summary>
        ResearchLocomotiveTier,
        /// <summary>amount = build ranks taken.</summary>
        TakeBuildRanks,
        /// <summary>amount = sectors opened besides the first.</summary>
        OpenSectors
''')
p = S + 'Game/Quests/QuestManager.cs'
sub(p, '''        public string SaveKey => "quests";
''', '''        private Func<int> locomotiveTier, buildRanks, openSectors;

        /// <summary>Backs ResearchLocomotiveTier, TakeBuildRanks and OpenSectors objectives (set by GameContext).</summary>
        public void SetPlanLookups(Func<int> bestLocomotiveTier, Func<int> ranksTaken, Func<int> sectorsOpened)
        {
            locomotiveTier = bestLocomotiveTier;
            buildRanks = ranksTaken;
            openSectors = sectorsOpened;
        }

        public string SaveKey => "quests";
''')
sub(p, '''            EventBus.Subscribe<InventoryChanged>(OnInventoryChanged);
''', '''            EventBus.Subscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Subscribe<ResearchChanged>(OnResearchChanged);
            EventBus.Subscribe<SectorOpened>(OnSectorOpened);
''')
sub(p, '''            EventBus.Unsubscribe<InventoryChanged>(OnInventoryChanged);
''', '''            EventBus.Unsubscribe<InventoryChanged>(OnInventoryChanged);
            EventBus.Unsubscribe<ResearchChanged>(OnResearchChanged);
            EventBus.Unsubscribe<SectorOpened>(OnSectorOpened);
''')
sub(p, '''        private void OnInventoryChanged(InventoryChanged _) =>''', '''        private void OnResearchChanged(ResearchChanged e) { if (e.Completed) EventBus.Publish(new QuestsChanged()); }
        private void OnSectorOpened(SectorOpened _) => EventBus.Publish(new QuestsChanged());
        private void OnInventoryChanged(InventoryChanged _) =>''')
sub(p, '''                default:
                    return Math.Min(target, recorded);
''', '''                case ObjectiveType.ResearchLocomotiveTier:
                    return Math.Min(target, Math.Max(recorded, locomotiveTier != null ? locomotiveTier() : 0));

                case ObjectiveType.TakeBuildRanks:
                    return Math.Min(target, Math.Max(recorded, buildRanks != null ? buildRanks() : 0));

                case ObjectiveType.OpenSectors:
                    return Math.Min(target, Math.Max(recorded, openSectors != null ? openSectors() : 0));

                default:
                    return Math.Min(target, recorded);
''')
sub(p, '''                default: return progress;
''', '''                case ObjectiveType.ResearchLocomotiveTier: return $"Research a Tier {target} locomotive (now Tier {cur})";
                case ObjectiveType.TakeBuildRanks: return $"Choose ranks on the Builds page: {progress}";
                case ObjectiveType.OpenSectors: return $"Open sectors on the map: {progress}";
                default: return progress;
''')
sub(S + 'Game/GameContext.cs', '''            if (balance != null)
                Access.SetSectorRules''', '''            Quests.SetPlanLookups(() => Tech.BestLocomotiveTier, () => Tech.SpentBuildPoints, () => Access.OpenedSectorCount);
            if (balance != null)
                Access.SetSectorRules''')
f = S + 'Game/Progression/TechTreeManager.KnowHow.cs'
files[f] = files[f].replace('''        /// <summary>The Builds page opens''', '''        public int BestLocomotiveTier => HighestLocomotiveTier;

        /// <summary>The Builds page opens''')
f = S + 'Game/World/NetworkAccess.Sectors.cs'
sub(f, '''        /// <summary>What the next sector costs, whichever it is.</summary>
        public BigNumber NextSectorPrice
        {
            get
            {
                if (sectorPrices == null || sectorPrices.Count == 0) return BigNumber.Zero;
                HashSet''', '''        /// <summary>What the next sector costs, whichever it is.</summary>
        public BigNumber NextSectorPrice => sectorPrices == null || sectorPrices.Count == 0 ? BigNumber.Zero
            : new BigNumber(sectorPrices[Math.Min(OpenedSectorCount, sectorPrices.Count - 1)]);

        /// <summary>Open sectors besides those of a new game (0 without sector rules).</summary>
        public int OpenedSectorCount
        {
            get
            {
                if (sectorPrices == null || sectorPrices.Count == 0) return 0;
                HashSet''')
sub(f, 'return new BigNumber(sectorPrices[Math.Min(open.Count, sectorPrices.Count - 1)]);', 'return open.Count;')

QUESTS = (  # file, id, name, text, before, objective, amount, money, xp, steel, gears
    ('Quest_SteelDuke', 'age_of_steel', 'The Age of Steel', 'Research the Steel Duke. It brings a build point and lets you open more sectors.', 'Quest_ThreeLines', 7, 2, 0, 40, 12, 8),
    ('Quest_ChooseDirection', 'choose_direction', 'Choose Your Direction', 'Spend your first build point on the Builds page. Look at the map first and see what the towns want.', 'Quest_SecondLine', 8, 1, 5000, 40, 0, 0),
    ('Quest_NewSector', 'new_sector', 'Beyond the Lakeshore', 'Open another sector on the map. Pick one with towns that suit your build.', 'Quest_SteelDuke', 9, 1, 100000, 60, 0, 0),
    ('Quest_WholeValley', 'whole_valley', 'The Whole Valley', 'Open all three other sectors.', 'Quest_NewSector', 9, 3, 1000000, 150, 40, 40),
)
guid = lambda name: hashlib.md5(('trainidle ' + name).encode()).hexdigest()
def guid_of(name):
    m = QD + name + '.asset.meta'
    return re.search(r'guid: (\w+)', open(m).read())[1] if os.path.exists(m) else guid(name)
template, meta = text(QD + 'Quest_ThreeLines.asset'), open(QD + 'Quest_ThreeLines.asset.meta', encoding='utf-8').read().replace('\r\n', '\n')
db = DATA + 'DefinitionDatabase.asset'
row = f'  - {{fileID: 11400000, guid: {guid_of("Quest_ThreeLines")}, type: 2}}\n'
add = ''
for name, qid, title, words, before, kind, amount, money, xp, steel, gears in QUESTS:
    if os.path.exists(QD + name + '.asset'): problems.append(f'{name} exists already')
    head, rest = template.split('  m_Name: Quest_ThreeLines\n')
    editor = rest.split('\n', 1)[0]
    icon = re.search(r'\n  icon: .*', template)[0].strip('\n')
    mats = ''.join(f'\n  - resource: {r}\n    amount: {n}' for r, n in ((STEEL, steel), (GEARS, gears)) if n)
    files[QD + name + '.asset'] = (f'{head}  m_Name: {name}\n{editor}\n  id: {qid}\n  displayName: {title}\n  description: {words}\n{icon}\n'
        f'  prerequisites:\n  - {{fileID: 11400000, guid: {guid_of(before)}, type: 2}}\n  objectives:\n  - type: {kind}\n    resource: {{fileID: 0}}\n    amount: {amount}\n'
        f'  consumeGatheredResourcesOnClaim: 0\n  rewardMoney: {money}\n  rewardXp: {xp}\n  rewardResources:{mats or " []"}\n')
    files[QD + name + '.asset.meta'] = meta.replace(guid_of('Quest_ThreeLines'), guid(name))
    add += f'  - {{fileID: 11400000, guid: {guid(name)}, type: 2}}\n'
sub(db, row, row + add)

# The first track is so short that trips on it must not bring full XP and Welfare, or it would beat every real line.
sub(S + 'Data/GameBalance.cs', '''        [Header("Sectors")]
''', '''        [Tooltip("Projects that may wait in line while all research slots are busy. They are paid at once and start by themselves, offline too.")]
        [Min(0)] public int researchQueue;
        [Header("Short trips")]
        [Tooltip("Trips shorter than this bring less XP, Welfare and town growth, in proportion (the short first track). 0 = off. Money follows the distance anyway.")]
        [Min(0f)] public float fullTripLength;
        [Header("Sectors")]
''')
sub(DATA + 'GameBalance.asset', '  sectorPrices:\n', '  researchQueue: 1\n  fullTripLength: 4400\n  sectorPrices:\n')
p = S + 'Game/Trains/TrainState.cs'
sub(p, '''        public TrainArrived(int trainId, string stationId, BigNumber income)
        {
''', '''        /// <summary>1 = a full trip, less for very short ones (GameBalance ▸ Full Trip Length).</summary>
        public readonly float Share;

        public TrainArrived(int trainId, string stationId, BigNumber income, float share = 1f)
        {
            Share = share;
''')
sub(p, '''        public ResourceDelivered(int trainId, string stationId, string resourceId, long amount, double weight)
        {
''', '''        /// <summary>1 = a full trip, less for very short ones.</summary>
        public readonly float Share;

        public ResourceDelivered(int trainId, string stationId, string resourceId, long amount, double weight, float share = 1f)
        {
            Share = share;
''')
p = S + 'Game/Trains/FleetManager.cs'
sub(p, 'new TrainArrived(train.id, stationId, payout)', 'new TrainArrived(train.id, stationId, payout, TripShare(leg.Length))')
sub(p, 's.amount, stackWeight)', 's.amount, stackWeight, TripShare(trackLength))')
sub(p, 'RecordCargoDelivery(destStation, deliveredCargoWeight *', 'RecordCargoDelivery(destStation, TripShare(leg.Length) * deliveredCargoWeight *')
sub(p, '''        private void Arrive(TrainState train, RailLeg leg, TrainStats stats)
''', '''        /// <summary>How much of a full trip this leg counts for XP and Welfare.</summary>
        private float TripShare(float length) =>
            balance != null && balance.fullTripLength > 0f ? Mathf.Clamp01(length / balance.fullTripLength) : 1f;

        private void Arrive(TrainState train, RailLeg leg, TrainStats stats)
''')
p = S + 'Game/Progression/ManagerProgression.cs'
sub(p, 'AddXp(table.xpPerTrip, "Trips")', 'AddXp(table.xpPerTrip * e.Share, "Trips")')
sub(p, 'AddXp(table.xpPerTrip * bonus, "Caboose crews")', 'AddXp(table.xpPerTrip * bonus * e.Share, "Caboose crews")')
sub(p, 'AddXp(table.xpPerDelivery, "Deliveries")', 'AddXp(table.xpPerDelivery * e.Share, "Deliveries")')

# One project may wait in line, or a night with one or two slots would be mostly wasted.
p = S + 'Game/Progression/TechTreeManager.cs'
sub(p, '''        public double paidMoney;

        public float Progress01''', '''        public double paidMoney;
        /// <summary>Paid for and in line: starts once a research slot is free.</summary>
        public bool waiting;

        public float Progress01''')
t = text(p)
busy = 'if (seconds > 0f && FreeResearchSlots <= 0) {'
if t.count(busy) != 2 or t.count('paidMoney = (double)cost });') != 2: problems.append('TechTreeManager: starting research changed')
t = t.replace(busy, 'if (seconds > 0f && FreeResearchSlots <= 0 && !CanQueueResearch) {').replace('paidMoney = (double)cost });', 'paidMoney = (double)cost, waiting = queued });')
t = t.replace('            active.Add(new ActiveResearch {', '            bool queued = FreeResearchSlots <= 0;\n            active.Add(new ActiveResearch {')
files[p] = t
sub(p, 'message = $"Researching {slot.Title} ({FormatSeconds(seconds)}).";', 'message = queued ? $"{slot.Title} is next in line." : $"Researching {slot.Title} ({FormatSeconds(seconds)}).";')
sub(p, 'message = $"Researching {up.displayName} ({FormatSeconds(seconds)}).";', 'message = queued ? $"{up.displayName} is next in line." : $"Researching {up.displayName} ({FormatSeconds(seconds)}).";')
sub(p, '''            active.Remove(a);
            double refundRate''', '''            active.Remove(a);
            StartWaiting();
            double refundRate''')
sub(p, '''            for (int i = active.Count - 1; i >= 0; i--)
            {
                ActiveResearch a = active[i];
                a.remaining -= (float)deltaSeconds;
                if (a.remaining > 0f) continue;
''', '''            // From one finished project to the next, so that what waits in line starts at the right moment, offline too.
            StartWaiting();
            while (deltaSeconds > 0d && RunningResearch > 0)
            {
                double step = deltaSeconds;
                foreach (ActiveResearch a in active)
                    if (!a.waiting) step = Math.Min(step, Math.Max(0f, a.remaining));
                RunResearch(step);
                deltaSeconds -= step;
                StartWaiting();
            }
        }

        private void RunResearch(double seconds)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                ActiveResearch a = active[i];
                if (a.waiting) continue;
                a.remaining -= (float)seconds;
                if (a.remaining > 0f) continue;
''')
files[S + 'Game/Progression/TechTreeManager.Queue.cs'] = '''using System;
using TrainIdle.Core;
using TrainIdle.Data;

namespace TrainIdle.Game
{
    /// <summary>
    /// Projects waiting in line (GameBalance ▸ Research Queue). They are paid when they are put there and start by
    /// themselves when a slot is free; how long they take is decided then, with the know-how the player has by that time.
    /// </summary>
    public sealed partial class TechTreeManager
    {
        public int RunningResearch
        {
            get
            {
                int n = 0;
                foreach (ActiveResearch a in active) if (!a.waiting) n++;
                return n;
            }
        }

        /// <summary>All slots are busy, but there is room in the line.</summary>
        public bool CanQueueResearch =>
            FreeResearchSlots <= 0 && balance != null && active.Count - RunningResearch < Math.Max(0, balance.researchQueue);

        private void StartWaiting()
        {
            int free = ResearchSlotCount - RunningResearch;
            for (int i = 0; i < active.Count && free > 0; i++)
            {
                ActiveResearch a = active[i];
                if (!a.waiting) continue;
                float seconds;
                string title;
                if (a.isUpgrade && TryFindUpgrade(a.id, out _, out _, out TechUpgrade up)) { seconds = GetUpgradeResearchSeconds(up); title = up.displayName; }
                else if (!a.isUpgrade && TryFindSlot(a.id, out _, out TechSlot slot)) { seconds = GetSlotResearchSeconds(slot); title = slot.Title; }
                else continue;
                a.waiting = false;
                a.total = a.remaining = seconds;
                free--;
                EventBus.Publish(new ResearchChanged(a.id, false, title));
            }
        }
    }
}
'''
p = S + 'Game/UI/Widget/TechTreePanel.cs'
sub(p, '''                    .SetText(title, $"{a.Progress01 * 100f:0}% · {TechTreeManager.FormatSeconds(a.remaining)} left")
''', '''                    .SetText(title, a.waiting ? "Next in line" : $"{a.Progress01 * 100f:0}% · {TechTreeManager.FormatSeconds(a.remaining)} left")
''')
sub(p, 'right.Bar.SetText($"{a.Progress01', 'right.Bar.SetText(a.waiting ? "Next in line" : $"{a.Progress01')
sub(p, 'bool slotFree = tech.FreeResearchSlots > 0 ||', 'bool slotFree = tech.FreeResearchSlots > 0 || tech.CanQueueResearch ||')
sub(p, '"All research slots busy" : $"Research  $', '"All research slots busy" : $"{(tech.CanQueueResearch ? "Next in line" : "Research")}  $')
sub(p, '(tech.FreeResearchSlots > 0 || tech.GetUpgradeResearchSeconds(u) <= 0f)', '(tech.FreeResearchSlots > 0 || tech.CanQueueResearch || tech.GetUpgradeResearchSeconds(u) <= 0f)')
sub(p, 'if (active != null) sub.Append($" — {TechTreeManager', 'if (active != null && active.waiting) sub.Append(" — next in line");\n                else if (active != null) sub.Append($" — {TechTreeManager')
sub(p, '$"Research {tech.Active.Count}/{tech.ResearchSlotCount}"', '$"Research {tech.RunningResearch}/{tech.ResearchSlotCount}"')
sub(p, 'sb.Append($"  ·  {title} {a.Progress01', 'sb.Append(a.waiting ? $"  ·  next: {title}" : $"  ·  {title} {a.Progress01')
sub(S + 'Editor/PlaytestBot.cs', 'a => $"{a.id} {a.remaining / 60f:0}m"', 'a => a.waiting ? $"{a.id} next" : $"{a.id} {a.remaining / 60f:0}m"')

# The choice needs to be an informed one: the page says where a path pays, the map says what a sector is like.
sub(p, '.SetText($"{lane.title}  {rank}/{ranks}", lane.description)', '.SetText($"{lane.title}  {rank}/{ranks}", lane.description + WantedIn(lane.id))')
sub(p, '''        /// <summary>The models that ask for exactly this rank.</summary>
''', '''        /// <summary>" Most towns for it: Quarryside (closed)." The sector that leans towards this path.</summary>
        private static string WantedIn(string pathId)
        {
            GameContext ctx = GameContext.Current;
            if (ctx?.Network == null) return "";
            foreach (StationDef s in ctx.Network.Stations)
                if (s.Sector != null && s.Sector.LeansTo == pathId)
                    return $" Most towns for it: {s.Sector.DisplayName}{(ctx.Access != null && !ctx.Access.IsSectorOpen(s.Sector) ? " (closed)" : "")}.";
            return "";
        }

        /// <summary>The models that ask for exactly this rank.</summary>
''')
sub(S + 'Game/UI/Widget/MapPanel.cs', '$"Click again to open {sector.DisplayName} for ${price}."', '$"Click again to open {sector.DisplayName} for ${price}. {sector.Description}"')

# Tests for all of this.
f = T + 'TierPlanTests.cs'
files[f] = files[f].replace('''        [Test]
        public void LinesAndResearchSlotsAddUp()''', '''        [Test]
        public void AProjectInLineStartsByItself_AlsoOffline()
        {
            Know("iron_mare");
            ctx.Wallet.Add(new BigNumber(1e9));
            foreach (ResourceDef r in db.All<ResourceDef>()) ctx.Inventory.Add(r, 1000L);
            Assert.IsTrue(ctx.Tech.TryStartSlot("iron_coach", out string why), why);
            Assert.IsTrue(ctx.Tech.TryStartSlot("iron_hopper", out why), why);
            Assert.IsFalse(ctx.Tech.TryStartSlot("water_tanker", out _), "one may wait, not two");
            Assert.AreEqual(1, ctx.Tech.RunningResearch);
            ctx.Tech.Simulate(600d);
            Assert.IsTrue(ctx.Tech.IsSlotResearched("iron_coach"));
            Assert.AreEqual(450f - 150f, ctx.Tech.GetActive("iron_hopper").remaining, 1f, "it started when the first was done");
        }

        [Test]
        public void TheContractsLeadIntoTier2()
        {
            QuestDef Quest(string id) { Assert.IsTrue(db.TryGet(id, out QuestDef q), id); return q; }
            Assert.AreEqual(0L, ctx.Quests.GetObjectiveProgress(Quest("age_of_steel"), 0));
            Know("iron_mare", "steel_duke");
            Assert.AreEqual(2L, ctx.Quests.GetObjectiveProgress(Quest("age_of_steel"), 0));
            Assert.IsTrue(ctx.Tech.TryStartSlot("build_freight_1", out string why), why);
            Assert.AreEqual(1L, ctx.Quests.GetObjectiveProgress(Quest("choose_direction"), 0));
            ctx.Wallet.Add(new BigNumber(1e9));
            Assert.IsTrue(ctx.Access.TryOpenSector(ctx.Network.GetStation("goldenfield").Sector, ctx.Wallet, out why), why);
            Assert.AreEqual(1L, ctx.Quests.GetObjectiveProgress(Quest("new_sector"), 0));
        }

        [Test]
        public void LinesAndResearchSlotsAddUp()''')


exec(compile(open('docs/plans/tiers_0_to_2/varied.py', encoding='utf-8').read(), 'varied.py', 'exec'))

# ---------------------------------------------------------------- check, compile, write
def compile_copy(work):
    """Compiles the changed scripts outside Unity with Unity's own compiler and its last settings."""
    unity = 'C:/Program Files/Unity/Hub/Editor/' + re.search(r'm_EditorVersion: (\S+)', open('ProjectSettings/ProjectVersion.txt').read())[1] + '/Editor/Data/'
    dag = max(glob.glob('Library/Bee/artifacts/*E.dag/TrainIdle.Game.rsp'), key=os.path.getmtime).replace('\\', '/').rsplit('/', 1)[0]
    ok = True
    for name, folder in (('Core', S + 'Core'), ('Data', S + 'Data'), ('Game', S + 'Game'), ('Editor', S + 'Editor'), ('Tests.EditMode', T[:-1])):
        out = f'{work}/TrainIdle.{name}'
        lines = []
        for l in open(f'{dag}/TrainIdle.{name}.rsp', encoding='utf-8').read().splitlines():
            if l.startswith(('"', '-out', '-refout', '-analyzer', '/additionalfile')): continue
            m = re.search(r'/(TrainIdle\.[\w.]+?)\.ref\.dll"', l)
            lines.append(f'-r:"{work}/{m[1]}.dll"' if m else l)
        src = {f.replace('\\', '/') for f in glob.glob(folder + '/**/*.cs', recursive=True)} | {f for f in files if f.startswith(folder + '/') and f.endswith('.cs')}
        for f in sorted(src):
            if f in files:
                c = f'{work}/src/{f}'
                os.makedirs(os.path.dirname(c), exist_ok=True)
                open(c, 'w', encoding='utf-8', newline='\n').write(files[f])
                f = c
            lines.append(f'"{f}"')
        open(out + '.rsp', 'w', encoding='utf-8').write('\n'.join([f'-out:"{out}.dll"'] + lines))
        r = subprocess.run([unity + 'NetCoreRuntime/dotnet.exe', unity + 'DotNetSdkRoslyn/csc.dll', '/noconfig', '@' + out + '.rsp'], capture_output=True, text=True, encoding='utf-8')
        errors = [l for l in (r.stdout + r.stderr).splitlines() if 'error' in l]
        print(f'compile {name}: {"ok" if r.returncode == 0 else "FAILED"}')
        for e in errors[:15]: print('  ', e)
        ok &= r.returncode == 0
        if not ok: break
    return ok


if problems:
    print('Not ready, nothing written:'); [print(' -', x) for x in problems]; sys.exit(1)
print(f'{len(files)} files, every edit fits')
work = tempfile.mkdtemp(prefix='trainidle_tiers_').replace('\\', '/')
try:
    if '--quick' not in sys.argv and not compile_copy(work): sys.exit(1)
finally:
    shutil.rmtree(work, ignore_errors=True)
if '--diff' in sys.argv:
    import difflib
    for f, t in files.items():
        if f.endswith('.asset'): print('\n'.join(difflib.unified_diff((open(f, encoding='utf-8').read() if os.path.exists(f) else '').splitlines(), t.splitlines(), f, 'new', lineterm='', n=1)))
if '--to' in sys.argv:  # a copy of the project, for playtests outside the editor that is open
    to = sys.argv[sys.argv.index('--to') + 1]
    for f, t in files.items():
        os.makedirs(os.path.dirname(f'{to}/{f}'), exist_ok=True)
        open(f'{to}/{f}', 'w', encoding='utf-8', newline='\n').write(t)
    print('written to', to)
if '--apply' in sys.argv:
    backup = 'Backups/Before_Tiers0to2_' + datetime.datetime.now().strftime('%Y-%m-%d_%H%M')
    for f, t in files.items():
        if os.path.exists(f):
            os.makedirs(os.path.dirname(f'{backup}/{f}'), exist_ok=True)
            shutil.copy2(f, f'{backup}/{f}')
        open(f, 'wb').write((t.replace('\n', '\r\n') if crlf.get(f) else t).encode('utf-8'))
    print('written; backup in', backup)
else:
    print('check only: the game was not changed')
