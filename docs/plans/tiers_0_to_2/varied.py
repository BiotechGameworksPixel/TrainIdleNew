"""Second part of apply.py (it runs this file with its own helpers): every build gets its own rhythm.

Sarp, 2026-12-30: a first build choice in Tier 1, builds that miss parts in some tiers and have to improvise, steel and gears
for researches and upgrades from Tier 1 on, and growth that differs from build to build.
"""
PATHS = {  # path: locomotives and wagons by tier (1 to 4)
    'city': (('iron_comet', 'iron_highcap'), ('steel_arrow', 'steel_sprinter', 'steel_highcap'), ('diesel_bullet', 'diesel_highcap'), ('electric_express', 'metro_sprinter', 'electric_highcap')),
    'freight': (('iron_ox', 'iron_flatbed', 'iron_fullback', 'iron_combi'), ('steel_titan', 'steel_flatbed', 'steel_fullback'), ('diesel_mule', 'diesel_fullback', 'diesel_combi'), ('electric_freighter', 'mega_flatbed', 'electric_fullback')),
    'tour': (('iron_parlor', 'night_sleeper', 'picnic_coach'), ('steel_grandee', 'steel_pacer', 'dining_car', 'steel_sleeper', 'observation_car', 'steel_long_sleeper'),
             ('diesel_grandee', 'diesel_ranger', 'grand_parlor', 'diesel_sleeper', 'panorama_dome', 'diesel_long_parlor'), ('electric_grandee', 'electric_voyager', 'royal_dining', 'skyline_tourist', 'electric_long_sleeper')),
    'valley': (('iron_terrier', 'water_tanker', 'padded_van'), ('steel_terrier', 'oil_tanker', 'strongbox_car', 'insulated_van'), ('eco_shunter', 'chem_tanker', 'armored_vault', 'climate_van'), ('electric_terrier', 'solar_runner', 'bullion_vault', 'air_ride_van')),
}
PATH_OF = {m: p for p, tiers in PATHS.items() for t in tiers for m in t}
TIER_OF = {m: i + 1 for tiers in PATHS.values() for i, t in enumerate(tiers) for m in t}


def free_of(sid, what):
    """Takes the "slot researched" requirement on this slot away again."""
    p, b = slot(sid)
    new = re.sub(r'\n    - type: 3\n      intValue: 1\n      moneyValue: 0\n      text: ' + what + r'\n      model: .*\n      quest: .*\n      customLabel: ', '', b)
    if new == b: problems.append(f'{sid} did not need {what}')
    put(p, b, new)


# ---------------------------------------------------------------- the first build point comes with the Iron Mare
field('iron_mare', 'grantsBuildPoints', 0, 1)
field('steel_duke', 'grantsBuildPoints', 2, 1)
for m in ('iron_ox', 'iron_comet', 'iron_parlor', 'padded_van'):  # what each build has in Tier 1
    free_of(m, 'steel_duke')
need('iron_flatbed', 3, 1, 'steel_duke')

# ---------------------------------------------------------------- no build gets a full set at once: old wagons behind new locomotives and the other way round
# City gets its locomotives first and its wagons a tier later; Freight its wagons first; Valley and Tour take turns.
LATE = {
    'steel_highcap': 'diesel_engines', 'diesel_highcap': 'electrification', 'electric_express': 'electric_highcap',
    'steel_titan': 'steel_flatbed', 'steel_fullback': 'diesel_engines', 'diesel_mule': 'diesel_fullback', 'electric_freighter': 'mega_flatbed',
    'oil_tanker': 'diesel_engines', 'strongbox_car': 'diesel_engines', 'insulated_van': 'diesel_engines', 'eco_shunter': 'strongbox_car', 'climate_van': 'electrification', 'solar_runner': 'bullion_vault',
    'steel_sleeper': 'diesel_engines', 'steel_long_sleeper': 'diesel_engines', 'observation_car': 'diesel_engines', 'diesel_grandee': 'electrification', 'diesel_ranger': 'diesel_sleeper', 'electric_voyager': 'electric_long_sleeper',
}
for m, when in LATE.items():
    need(m, 3, 1, when)

# A build's locomotives earn much more with the build's own wagons, also with old ones: that is why an old High-Capacity
# Coach beats a new ordinary coach until the next High-Capacity Coach comes. (pay kind 16 = passengers, 17 = cargo; roles; wagon kinds)
FIT = globals().get('FIT_OVERRIDE') or {'city': 1.65, 'freight': 1.8, 'tour': 1.6, 'valley': 1.3}
FIT_FOR = {'city': (16, (2, 4), (14,)), 'freight': (17, (1,), (6, 13, 12)), 'tour': (16, (3, 7), (3, 4, 5, 2)), 'valley': (17, (5, 6), (7, 8, 11))}
for path, x in FIT.items():
    stat, roles, kinds = FIT_FOR[path]
    hexed = lambda v: ''.join(f'{n:02x}000000' for n in v)
    p, head = DATA + 'TechTrees/Tech_Builds.asset', re.search(rf'\n  - id: build_{path}_1\n.*?\n    fleetEffects:\n', text(DATA + 'TechTrees/Tech_Builds.asset'), re.S)[0]
    sub(p, head, head + f'    - stat: {stat}\n      op: 1\n      value: {x}\n      roles: {hexed(roles)}\n      kinds: {hexed(kinds)}\n')

# ---------------------------------------------------------------- strong and weak times: what a build's locomotives earn on top
PAY = globals().get('PAY_OVERRIDE') or {
    'iron_comet': 1.55, 'iron_ox': 1.0, 'iron_terrier': 1.0,
    'steel_titan': 4.1, 'steel_grandee': 1.3, 'steel_pacer': 1.3, 'steel_arrow': 1.0, 'steel_sprinter': 1.0, 'steel_terrier': 1.0,
    'eco_shunter': 1.65, 'diesel_bullet': 1.0, 'diesel_grandee': 1.2, 'diesel_ranger': 1.6, 'diesel_mule': 1.55,
    'electric_grandee': 2.1, 'electric_voyager': 2.0, 'electric_express': 1.9, 'metro_sprinter': 1.3, 'electric_freighter': 1.6, 'electric_terrier': 1.0, 'solar_runner': 1.0,
}
LOCO_FILE = {re.search(r'\n  id: (\w+)', text(f.replace('\\', '/')))[1]: f.replace('\\', '/') for f in glob.glob(DATA + 'Locomotives/Loco_*.asset')}
for m, x in PAY.items():
    row = f'\n  modifiers:\n  - stat: 6\n    op: 1\n    value: {x}\n    roles: \n    kinds: \n'
    if x != 1: sub(LOCO_FILE[m], *(('\n  modifiers: []\n', row) if '\n  modifiers: []\n' in text(LOCO_FILE[m]) else ('\n  modifiers:\n', row)))

# ---------------------------------------------------------------- steel and gears for everything from Tier 1 on
MORE = globals().get('MORE_OVERRIDE') or {1: 1.3, 2: 1.3, 3: 1.8, 4: 2.2}          # a model's research, compared with before
STEEL_SHARE = {'freight': .75, 'valley': .65, 'city': .3, 'tour': .35}
UPGRADE_SHARE = (('_frame', .6), ('_comfort_rider', .25), ('_eco_loco', .25), ('_tune', .25), ('_seats', .25), ('_racks', .25))  # of the model's research; everything else 40%


def mats(ind, steel, gears):
    row = ''.join(f'\n{ind}- resource: {r}\n{ind}  amount: {n}' for r, n in ((STEEL, steel), (GEARS, gears)) if n)
    return f'\n{ind}materials:{row}' if row else f'\n{ind}materials: []'


MATS = r'\n{0}materials:(?: \[\]|(?:\n{0}- resource: .*\n{0}  amount: \d+)+)'
for tree in TREES.values():
    for sid in re.findall(r'\n  - id: (\w+)\n    kind: [01]\n', text(tree)):
        p, b = slot(sid)
        tier = int(re.search(r'\n    tier: (\d)', b)[1])
        if tier == 0: continue
        head, ups = (b.split('\n    upgrades:', 1) + [''])[:2]
        m = re.search(MATS.format('    '), head)
        if not m: continue
        n = {r: int(x) for r, x in re.findall(r'guid: (\w+), type: 2\}\n\s+amount: (\d+)', m[0])}
        total = sum(n.values()) * MORE[tier]
        share = STEEL_SHARE.get(PATH_OF.get(sid), .55)
        if sid not in ('iron_mare', 'steel_duke'):
            head = head.replace(m[0], mats('    ', round(total * share), round(total * (1 - share))), 1)
        if sid == 'iron_mare': total = 10

        def upgrade(u):
            k = next((s for end, s in UPGRADE_SHARE if u[1].endswith(end)), .4)
            k = max(sum(map(int, re.findall(r'\n        amount: (\d+)', u[0]))), total * k)
            return re.sub(MATS.format('      '), lambda _: mats('      ', max(1, round(k * share)), max(1, round(k * (1 - share)))), u[0], count=1)
        ups = re.sub(r'\n    - id: (\w+)\n.*?(?=\n    - id: |\n    [a-zA-Z]|\Z)', upgrade, ups, flags=re.S)
        put(p, b, head + ('\n    upgrades:' + ups if '\n    upgrades:' in b else ''))
# Building and levelling too: City and Grand Tour live on gears, Freight and Valley on steel. The total stays.
ITEM_FILE = dict(LOCO_FILE)
ITEM_FILE.update({re.search(r'\n  id: (\w+)', text(f.replace('\\', '/')))[1]: f.replace('\\', '/') for f in glob.glob(DATA + 'Wagons/Wagon_*.asset')})
for m, path in list(PATH_OF.items()) + [('iron_mare', None), ('steel_duke', None), ('diesel_workhorse', None)]:
    f, share = ITEM_FILE[m], STEEL_SHARE.get(path, .5)
    t = text(f)
    c = re.search(r'\n  craftMaterials:\n((?:  - resource: .*\n    amount: \d+\n)+)', t)
    if not c: problems.append(f'{m} has no craft materials'); continue
    if m != 'iron_mare':
        total = sum(int(x) for x in re.findall(r'amount: (\d+)', c[1]))
        steel = round(total * share)
        t = t.replace(c[1], f'  - resource: {STEEL}\n    amount: {steel}\n  - resource: {GEARS}\n    amount: {total - steel}\n', 1)
    t = re.sub(r'(\n    materials:\n    - resource: )\{.*?\}(\n      amount: \d+\n    materialGrowth)', lambda x: x[1] + (STEEL if share > .5 or path is None else GEARS) + x[2], t)
    files[f] = t
sub(DATA + 'GameBalance.asset', '\n  salvageTravelSecondsPerRoll: 60\n', '\n  salvageTravelSecondsPerRoll: 25\n')
sub(DATA + 'GameBalance.asset', '\n  buildResetMinutes: 30\n', '\n  buildResetMinutes: 15\n')

# ---------------------------------------------------------------- the test player builds like a player: its own path first, upgrades for what it drives
p = S + 'Editor/PlaytestBot.cs'
sub(p, '''                if (s.item is WagonDef w) return w.Set''', '''                if (s.item is WagonDef x && !OfPath(s) && !(x.Kind == WagonKind.Coach || x.Kind == WagonKind.Standard) && !MyKind(x)) return 5;
                if (s.item is WagonDef w) return w.Set''')
sub(p, '''            /// <summary>Lower = sooner. Locomotive "standard" line''', '''            /// <summary>Upgrades of what runs in the fleet come before the rest.</summary>
            private int UpgradePriority(TechSlot s) => s.item != null && ctx.Fleet.Trains.Any(t => t.locomotiveId == s.item.Id || t.wagons.Any(w => w.defId == s.item.Id)) ? s.tier >= BestLocoTier() ? 2 : 4 : 5;

            /// <summary>Lower = sooner. Locomotive "standard" line''')
sub(p, 'options.Add((2, ctx.Tech.GetUpgradeMoneyCost(u).ToDouble()', 'options.Add((UpgradePriority(s), ctx.Tech.GetUpgradeMoneyCost(u).ToDouble()')
sub(p, 'options.Add((Priority(s), s.moneyCost,', 'options.Add((Priority(s) == 0 && ctx.Tech.NextTierFactor(s) > 1.7f ? 3 : Priority(s), s.moneyCost,')
sub(p, '''.ThenBy(l => l.Role == LocomotiveRole.Standard ? 0 : 1).ToList();
                int bestTier''', '''.ThenBy(l => MyRole(l) ? 0 : l.Role == LocomotiveRole.Standard ? 1 : 2).ToList();
                int bestTier''')
sub(p, '''            private static int TierOf(LocomotiveDef l) =>''', '''            /// <summary>A locomotive of the paths this build has points on.</summary>
            private bool MyRole(LocomotiveDef l) => l.Role != LocomotiveRole.Standard && ctx.Tech.Trees.SelectMany(t => t.Slots).Any(s => s != null && s.item == l && OfPath(s));

            private static int TierOf(LocomotiveDef l) =>''')
sub(p, 'guard < 8 && ctx.Tech.FreeResearchSlots > 0;', 'guard < 8 && (ctx.Tech.FreeResearchSlots > 0 || ctx.Tech.CanQueueResearch);')
sub(p, '''                            if (s != null && Priority(s) == 0 && ctx.Tech.GetSlotState(tree, s) == TechSlotState.Available)
''', '''                            if (s != null && Priority(s) == 0 && ctx.Tech.NextTierFactor(s) <= 1.7f && ctx.Tech.GetSlotState(tree, s) == TechSlotState.Available)
''')
sub(p, '''            /// <summary>Upgrades of what runs''', '''            /// <summary>Wagons of the paths this build has points on, also those that need no rank.</summary>
            private bool MyKind(WagonDef w) => ctx.Tech.Trees.SelectMany(t => t.Slots).Any(s => s != null && s.item is WagonDef x && x.Kind == w.Kind &&
                s.requirements.Any(r => r != null && r.type == TechRequirementType.PathRank && p.build.Contains(r.text)));

            /// <summary>Upgrades of what runs''')
sub(p, '(!tierHasStandard && tier > BestLocoTier()) ? 0 :', '(!tierHasStandard && tier > BestLocoTier()) || (OfPath(s) && tier <= BestLocoTier()) ? 0 :')
field('steel_duke', 'researchSeconds', 1200, 900)
sub(DATA + 'GameBalance.asset', '\n  knowHowNeeded:\n  - 0\n  - 5\n  - 10\n  - 10\n', '\n  knowHowNeeded:\n  - 0\n  - 4\n  - 8\n  - 10\n')

# A test player who changes the build with the times.
sub(p, '''        /// <summary>The builds that must all work''', '''        /// <summary>A build for every tier (0 first) instead of one for the whole game: the player takes the points back when the times change.</summary>
        public string[][] buildByTier;
        public static readonly string[][] WithTheTimes =
        {
            new[] { "city" }, new[] { "city" }, new[] { "city", "freight" }, new[] { "freight", "tour", "tour" }, new[] { "freight", "tour", "tour", "tour", "tour" },
        };

        /// <summary>The builds that must all work''')
sub(p, '''                int n = 0;
                while (ctx.Tech.FreeBuildPoints''', '''                int n = 0;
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
                while (ctx.Tech.FreeBuildPoints''')

# ---------------------------------------------------------------- tests
# The wagon test compares wagons: what the locomotive itself earns on top (its path's strong time) is taken out.
sub(T + 'Phase7WagonTests.cs', '''                        double money = ctx.Fleet.EstimateIncomePerMinute(t).ToDouble();
                        double growth''', '''                        double money = ctx.Fleet.EstimateIncomePerMinute(t).ToDouble();
                        foreach (StatModifier own in Get<LocomotiveDef>(b.Value.loco).Modifiers)
                            if (own.stat == StatType.MoneyMultiplier && own.op == ModifierOp.Multiply) money /= own.value; // wagons are compared, not locomotives
                        double growth''')
sub(T + 'TierPlanTests.cs', '''        [Test]
        public void LinesAndResearchSlotsAddUp()
''', '''        [Test]
        public void EveryResearchFromTier1On_CostsSteelAndGears()
        {
            string[] both = { "scrap_steel", "brass_gears" };
            foreach (TechSlot s in ctx.Tech.Trees.SelectMany(t => t.Slots).Where(s => s != null && s.tier > 0 && s.item != null))
            {
                if (s.id != "iron_mare") // the tutorial's last step needs only steel
                    Assert.IsTrue(both.All(m => s.materials.Any(x => x.resource.Id == m && x.amount > 0)), s.id);
                foreach (TechUpgrade u in s.upgrades)
                    Assert.IsTrue(both.All(m => u.materials.Any(x => x.resource.Id == m && x.amount > 0)), u.id);
            }
        }

        [TestCase("freight", "iron_ox", "steel_fullback", "diesel_engines")]
        [TestCase("city", "iron_comet", "steel_highcap", "diesel_engines")]
        [TestCase("tour", "iron_parlor", "observation_car", "diesel_engines")]
        [TestCase("valley", "padded_van", "oil_tanker", "diesel_engines")]
        public void ABuildStartsInTier1_AndHasToImproviseLater(string path, string first, string late, string comesWith)
        {
            Know("iron_mare");
            Assert.AreEqual(1, ctx.Tech.FreeBuildPoints);
            Assert.IsTrue(ctx.Tech.TryStartSlot($"build_{path}_1", out string why), why);
            Assert.IsTrue(ctx.Tech.TryFindSlot(first, out TechTreeDef tree, out TechSlot s));
            Assert.IsNull(ctx.Tech.GetSlotLockReason(tree, s), first);
            Assert.IsTrue(Slot(late).requirements.Any(r => r.type == TechRequirementType.SlotResearched && r.text == comesWith), late);
        }

        [Test]
        public void LinesAndResearchSlotsAddUp()
''')
# Who changes the build goes for this tier's models of the new path, not for the older ones they skipped.
sub(p, '''                if (s.kind == TechSlotKind.Milestone) return 0;
''', '''                if (s.kind == TechSlotKind.Milestone) return 0;
                if (p.buildByTier != null && s.tier < BestLocoTier() && s.requirements.Any(r => r != null && r.type == TechRequirementType.PathRank) && !LeadsToThisTier(s)) return 5; // Tier 3: straight for the Eco Shunter and what it needs
''')
# Tier 0 now really takes about the ten minutes it should.
sub(T + 'ProgressionTests.cs', 'Assert.That(Tier(0), Is.InRange(0.3d, 1.1d)', 'Assert.That(Tier(0), Is.InRange(0.1d, 0.6d)')
sub(p, '''            /// <summary>Wagons of the paths this build has points on''', '''            /// <summary>A model of this tier on the build's path needs this one first.</summary>
            private bool LeadsToThisTier(TechSlot s) => ctx.Tech.Trees.SelectMany(t => t.Slots).Any(x => x != null && (x.prerequisites.Contains(s.id) || x.requirements.Any(r => r != null && r.type == TechRequirementType.SlotResearched && r.text == s.id)) && OfPath(x) &&
                (x.tier >= BestLocoTier() || LeadsToThisTier(x)));

            /// <summary>Wagons of the paths this build has points on''')
# Freight Baron after Tier 2: its Tier 3 locomotive comes sooner, while the build still waits for its Fullback.
field('diesel_mule', 'researchSeconds', 3600, 1800)
field('steel_flatbed', 'researchSeconds', 2400, 1500)  # Freight's second half of Tier 2: flatbeds first, then the Titan that pulls them
field('steel_titan', 'researchSeconds', 2700, 1500)
# The playtest report names the wagons too, so mixed trains can be seen.
sub(p, 'return $"{(l != null ? l.Id : "?")}L{t.locomotiveLevel}+{t.wagons.Count}w";',
    'return $"{(l != null ? l.Id : "?")}L{t.locomotiveLevel}+{string.Join("/", t.wagons.GroupBy(w => w.defId).Select(g => $"{g.Count()}{g.Key}"))}";')
# The Titan waits for its flatbeds now, and a build's own wagons count much more behind its own locomotives.
sub(T + 'BuildPathTests.cs', 'Know("iron_mare", "iron_ox", "steel_duke");\n            StringAssert.Contains("Freight Baron"', 'Know("iron_mare", "iron_ox", "steel_duke", "steel_flatbed");\n            StringAssert.Contains("Freight Baron"')
sub(T + 'BuildPathTests.cs', 'Assert.AreEqual(1.1f, all, 1e-3f);\n            Assert.That(mixed, Is.InRange(1.02f, 1.09f));', 'Assert.AreEqual(1.1f * 1.8f, all, 1e-3f);\n            Assert.That(mixed, Is.InRange(1.3f, 1.8f));')

# ---------------------------------------------------------------- catching up: models of older tiers are quick, so changing the build pays
OLDER = globals().get('OLDER_OVERRIDE') or 0.4
sub(DATA + 'GameBalance.asset', '\n  nextTierResearchFactor: 5\n', f'\n  nextTierResearchFactor: 5\n  olderTierResearchFactor: {OLDER}\n')
sub(S + 'Data/GameBalance.cs', '        [Min(1f)] public float nextTierResearchFactor = 1f;\n', '''        [Min(1f)] public float nextTierResearchFactor = 1f;
        [Tooltip("Models of a tier below the best researched locomotive take this share of their time (0.4 = 40%), so a player who changes the build catches up quickly. 1 = off.")]
        [Range(0.05f, 1f)] public float olderTierResearchFactor = 1f;
''')
k = S + 'Game/Progression/TechTreeManager.KnowHow.cs'
sub(k, '        /// <summary>1 = normal time. More for', '        /// <summary>1 = normal time. Less for models of older tiers. More for')
sub(k, 'slot.kind == TechSlotKind.BuildRank || slot.tier <= HighestLocomotiveTier) return 1f;', '''slot.kind == TechSlotKind.BuildRank) return 1f;
            if (slot.tier <= HighestLocomotiveTier) return slot.tier > 0 && slot.tier < HighestLocomotiveTier ? Math.Max(0.05f, Math.Min(1f, balance.olderTierResearchFactor)) : 1f;''')
sub(S + 'Game/UI/Widget/TechTreePanel.cs', '            right.SetInfo(info.ToString().TrimStart(\'\\n\'));\n\n            ActiveResearch a = tech.GetActive(slot.id);', '''            if (!silhouette && state != TechSlotState.Researched && factor < 0.995f)
                info.Append($"\\nOlder tier: takes {factor * 100f:0}% of the time.");
            right.SetInfo(info.ToString().TrimStart('\\n'));

            ActiveResearch a = tech.GetActive(slot.id);''')
sub(T + 'TierPlanTests.cs', '''        [Test]
        public void SectorsOpenOneByOne''', '''        [Test]
        public void ModelsOfOlderTiers_AreQuick_ToCatchUpAfterChangingTheBuild()
        {
            Know("iron_mare", "steel_duke");
            float before = ctx.Tech.GetSlotResearchSeconds(Slot("steel_terrier"));
            Know("diesel_engines", "diesel_workhorse");
            Assert.AreEqual(before * ctx.Balance.olderTierResearchFactor, ctx.Tech.GetSlotResearchSeconds(Slot("steel_terrier")), 1f);
            Assert.AreEqual(1f, ctx.Tech.NextTierFactor(Slot("eco_shunter")), 1e-4f, "this tier is normal");
        }

        [Test]
        public void SectorsOpenOneByOne''')

# ---------------------------------------------------------------- Special Carrier's own peak, late in Tier 3
# On the third rank (the point from Diesel Engines), not on the locomotive: without the build the Eco Shunter would beat every other one.
VALLEY_PEAK = globals().get('VALLEY_PEAK_OVERRIDE') or 1.3
b = re.search(r'\n  - id: build_valley_3\n.*?\n    fleetEffects:\n', text(DATA + 'TechTrees/Tech_Builds.asset'), re.S)[0]
sub(DATA + 'TechTrees/Tech_Builds.asset', b, b + f'    - stat: 6\n      op: 1\n      value: {VALLEY_PEAK}\n      roles: 05000000\n      kinds: \n')
