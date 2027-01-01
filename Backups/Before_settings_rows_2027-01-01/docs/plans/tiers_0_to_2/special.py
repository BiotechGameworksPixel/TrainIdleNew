"""Third part of apply.py (run after varied.py): Valley Builder becomes the Special Carrier.

Sarp, 2026-12-31: "special carrier works, in the region, it'd be like a couple ones that'd want it but it'd pay good, long
ways without stopping etc." The path keeps its id `valley`, so saves and models stay.
"""
SERVICES, BUILDS = DATA + 'TownServices.asset', DATA + 'TechTrees/Tech_Builds.asset'

# ---------------------------------------------------------------- only a few towns want special freight: two at the start, six in all
# Millbrook (liquids) and Watchtower (fragile) from the start, Goldenfield, Highmoor, Willow Bend and Eastbrook behind the sectors.
NO_LONGER = {  # station: (file, old services, new ones, row in SectorContent.cs before and after)
    'Amberley': ('0400000008000000', '0400000002000000', 'FirstClass, TownService.Valuables), null),\n            ("copperton"', 'FirstClass, TownService.NightTrains), null),\n            ("copperton"'),
    'Fernhill': ('0100000008000000', '0100000006000000', 'CommuterRuns, TownService.Valuables)', 'CommuterRuns, TownService.MixedGoods)'),
    'IronvaleQuarry': ('0500000007000000', '0500000006000000', 'Is(TownTrait.MiningCamp), Asks(TownService.BulkFreight, TownService.Liquids), null),\n            ("maple', 'Is(TownTrait.MiningCamp), Asks(TownService.BulkFreight, TownService.MixedGoods), null),\n            ("maple'),
    'Copperton': ('0500000007000000', '0500000006000000', 'Is(TownTrait.MiningCamp), Asks(TownService.BulkFreight, TownService.Liquids), null),\n            ("sunny', 'Is(TownTrait.MiningCamp), Asks(TownService.BulkFreight, TownService.MixedGoods), null),\n            ("sunny'),
}
for f, (old, new, row, row2) in NO_LONGER.items():
    sub(DATA + f'Stations/Station_{f}.asset', f'\n  services: {old}\n', f'\n  services: {new}\n')
    sub(S + 'Editor/SectorContent.cs', row, row2)

# ---------------------------------------------------------------- special freight pays more the longer the trip without a stop
LONG_TRIP, LONG_FACTOR, ORDER = (5000, 12000), globals().get('LONG_OVERRIDE') or 4, 1.6
sub(S + 'Data/TownServicesDef.cs', '''        [Min(0f)] public float bonusFactor = 1f;
''', '''        [Min(0f)] public float bonusFactor = 1f;
        [Tooltip("The bonus grows with the trip from one stop to the next: x1 up to the first length, the full factor from the second.")]
        public Vector2 longTrip = new Vector2(5000f, 12000f);
        [Tooltip("What the bonus is multiplied by on a long trip (1 = the length doesn't matter).")]
        [Min(1f)] public float longTripFactor = 1f;

        /// <summary>1 on short trips, up to the long trip factor.</summary>
        public float TripFactor(float length) => Mathf.Lerp(1f, Mathf.Max(1f, longTripFactor), Mathf.InverseLerp(longTrip.x, longTrip.y, length));
''')
sub(S + 'Data/TownServicesDef.cs', '        [Min(0)] public int secondServiceLevel = 3;\n', '''        [Min(0)] public int secondServiceLevel = 3;
        [Tooltip("Services with a long trip factor: freight traffic a town gives the full bonus for (one line brings up to 1 to each end). More of it shares the bonus.")]
        [Min(0.1f)] public float specialOrders = 0.5f;
''')
sub(SERVICES, '\n  secondServiceLevel: 2\n', '\n  secondServiceLevel: 2\n  specialOrders: 0.5\n')
t = text(SERVICES)
parts = t.split('\n  - service: ')
for i, p in enumerate(parts[1:], 1):
    special = p.split('\n')[0] in ('7', '8', '9')
    if special: p = re.sub(r'\n    bonusFactor: \S+', f'\n    bonusFactor: {ORDER}', p)
    if special: p = re.sub(r'\n    description: .*', lambda m: m[0].rstrip('.') + '. Long trips without a stop pay most.', p)
    parts[i] = p.rstrip('\n') + f'\n    longTrip: {{x: {LONG_TRIP[0]}, y: {LONG_TRIP[1]}}}\n    longTripFactor: {LONG_FACTOR if special else 1}' + ('\n' if i == len(parts) - 1 else '')
files[SERVICES] = '\n  - service: '.join(parts)

f = S + 'Game/Trains/FleetManager.Services.cs'
sub(f, 'extra += def.BonusAt(info, level) * stats.ServiceShare(info);', '''double part = def.BonusAt(info, level) * info.TripFactor(legLength) * stats.ServiceShare(info);
                // Special freight: a town has orders for about one such train; more of them share the bonus.
                extra += info.longTripFactor > 1f ? part / Math.Max(1d, townFreight / Math.Max(0.1d, def.specialOrders)) : part;''')
sub(f, 'StationDef town, float legLength, bool passengers)\n', 'StationDef town, float legLength, bool passengers, double townFreight = 0d)\n')
f = S + 'Game/Trains/FleetManager.cs'
sub(f, 'CargoEffectMultiplier(TrainStats stats, StationDef destination)\n', 'CargoEffectMultiplier(TrainStats stats, StationDef destination, float tripLength, double townFreight)\n')
sub(f, 'double pay = PayFactor(stats.CargoPay) * ServiceFactor(stats, destination, 0f, passengers: false);', 'double pay = PayFactor(stats.CargoPay) * ServiceFactor(stats, destination, tripLength, passengers: false, townFreight);')
sub(f, 'cargoMoney *= CargoEffectMultiplier(stats, destination) *', 'cargoMoney *= CargoEffectMultiplier(stats, destination, trackLength, GetTownTraffic(stationId).Freight) *')
sub(f, 'deliveryValue * CargoEffectMultiplier(stats, destination)\n', 'deliveryValue * CargoEffectMultiplier(stats, destination, trackLength, busy.Freight)\n')
sub(f, '                * CargoEffectMultiplier(stats, destination) * CargoSuitability', '                * CargoEffectMultiplier(stats, destination, trackLength, busy.Freight) * CargoSuitability')
f = S + 'Game/UI/Widget/UiFormat.cs'
sub(f, '{o.Info.displayName} +{o.Bonus * 100f:0}%");', '{o.Info.displayName} +{o.Bonus * 100f:0}%{(o.Info.longTripFactor > 1.01f ? $", long trips +{o.Bonus * o.Info.longTripFactor * 100f:0}%" : "")}");')

# ---------------------------------------------------------------- order pay of a rank can count for some kinds of wagon only
f = S + 'Game/Trains/TrainStats.Builds.cs'
sub(f, 'if (e.AppliesTo(role) && e.stat != StatType.PassengerPay && e.stat != StatType.CargoPay) mods.Add', 'if (e.AppliesTo(role) && !ForSomeWagons(e)) mods.Add')
sub(f, '''        private void SetBuildPay(''', '''        private static bool ForSomeWagons(BuildEffect e) => e.stat == StatType.PassengerPay || e.stat == StatType.CargoPay ||
            (e.stat == StatType.ServicePay && e.kinds != null && e.kinds.Count > 0);

        private void SetBuildPay(''')
sub(f, '''                bool fares = e.stat == StatType.PassengerPay;
''', '''                if (e.stat == StatType.ServicePay && ForSomeWagons(e) && e.AppliesTo(role))
                {
                    ServicePay *= 1f + (e.value - 1f) * Mathf.Clamp01(Share(seats, e.kinds) + Share(cargo, e.kinds));
                    continue;
                }
                bool fares = e.stat == StatType.PassengerPay;
''')

# ---------------------------------------------------------------- the five ranks
CARRIER = globals().get('CARRIER_OVERRIDE') or {'order1': 1.9, 'order2': 1.2, 'order4': 1.25, 'speed2': 1.08, 'rest2': 0.7}
KINDS, THRIFTY = '07000000080000000b000000', '0500000006000000'
effect = lambda stat, value, roles='', kinds='': f'    - stat: {stat}\n      op: 1\n      value: {value}\n      roles: {roles}\n      kinds: {kinds}\n'


def rank(n, name, desc, change):
    b = re.search(rf'\n  - id: build_valley_{n}\n.*?(?=\n  - id: |\Z)', text(BUILDS), re.S)[0]
    new = re.sub(r'\n    displayName: .*', f'\n    displayName: {name}', b, count=1)
    new = re.sub(r'\n    description: .*(?:\n      .*)*', f'\n    description: {desc}', new, count=1)
    new = change(new)
    if new == b: problems.append(f'rank {n} did not change')
    sub(BUILDS, b, new)


more = lambda *e: lambda b: b.replace('\n    fleetEffects:\n', '\n    fleetEffects:\n' + ''.join(e), 1)
rank(1, 'Courier Office', 'A few towns pay well for special freight. Most on long trips.', more(effect(18, CARRIER['order1'], '', KINDS)))
rank(2, 'Direct Trains', 'Self Sustaining and Shortstack trains are faster and rest less.',
     lambda b: re.sub(r'\n    fleetEffects:\n.*?(?=\n    unlocksAutoRepair)', lambda m: '\n    fleetEffects:\n' + (effect(18, CARRIER['order2'], '', KINDS) + effect(0, CARRIER['speed2'], THRIFTY) + effect(15, CARRIER['rest2'], THRIFTY)).rstrip('\n'), b, flags=re.S))
rank(3, 'Armored Escort', 'Special freight pays more.', lambda b: b)
rank(4, 'Priority Cargo', 'Towns pay more for what they ask for. Your special trains wear less.', lambda b: b)
rank(5, 'Special Carrier', 'Nobody else is trusted with it.', lambda b: b)
sub(BUILDS, 'title: Valley Builder', 'title: Special Carrier')
sub(BUILDS, 'description: Makes towns grow and earns from rich towns. Trains are slower.', 'description: Liquids, valuables and fragile goods. Few towns want them, but they pay well. Other trains are slower.')
f = S + 'Editor/BuildContent.cs'
sub(f, '"Valley Builder", 3, new Color(0.6f, 0.85f, 0.55f), "Makes towns grow, then earns from rich towns. Trains are slower."', '"Special Carrier", 3, new Color(0.6f, 0.85f, 0.55f), "Liquids, valuables and fragile goods. Few towns want them, but they pay well. Other trains are slower."')

# ---------------------------------------------------------------- the playtest player knows direct trips between towns that want special freight
f = S + 'Editor/PlaytestBot.cs'
sub(f, '("Valley Builder", new[]', '("Special Carrier", new[]')
sub(f, '''                if (best == null) return 0;
                return ctx.Fleet.TrySetRoute(t.id, best, out _) ? 1 : 0;''', '''                // Direct trips with special freight are judged with the wagons a player would buy for them.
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
                return ctx.Fleet.TrySetRoute(t.id, best, out _) ? 1 : 0;''')
sub(f, '''            private List<RouteData> lines;
''', '''            private static bool IsSpecial(WagonDef w) => w.Kind == WagonKind.LiquidTanker || w.Kind == WagonKind.Vault || w.Kind == WagonKind.CarefulVan;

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
''')
sub(f, '''.Select(g => $"{g.Count()}{g.Key}"))}";''', '''.Select(g => $"{g.Count()}{g.Key}"))}{(FleetManager.HasLine(t) && FleetManager.LineOf(t).StopCount < FleetManager.LineOf(t).stops.Count ? "=direct:" + FleetManager.LineOf(t).stops.First() + "-" + FleetManager.LineOf(t).stops.Last() : "")}";''')

# ---------------------------------------------------------------- tests
f = T + 'BuildPathTests.cs'
sub(f, '// bulk freight, then liquids', '// bulk freight, then mixed goods')
sub(f, '"liquids only from a higher level"', '"it doesn\'t want liquids"')
sub(f, '''        [Test]
        public void NightTrainsHaveToComeALongWay''', '''        [Test]
        public void SpecialFreight_IsWantedByAFewTowns_AndPaysMostOnLongTrips()
        {
            System.Func<StationDef, bool> wants = s => s.Services.Any(x => x == TownService.Liquids || x == TownService.Valuables || x == TownService.FragileGoods);
            List<StationDef> towns = db.All<StationDef>().Where(wants).ToList();
            Assert.That(towns.Count, Is.InRange(4, 7));
            Assert.IsTrue(db.TryGet("millbrook", out StationDef town));
            TrainStats tank = Stats("iron_mare", "water_tanker"), box = Stats("iron_mare", "iron_hopper");
            double near = ctx.Fleet.ServiceFactor(tank, town, 4000f, false), far = ctx.Fleet.ServiceFactor(tank, town, 12000f, false);
            Assert.Greater(near, 1.1d);
            Assert.AreEqual((near - 1d) * balance.townServices.Find(TownService.Liquids).longTripFactor, far - 1d, 1e-3);
            Assert.Less(ctx.Fleet.ServiceFactor(tank, town, 12000f, false, 3d), far, "too many trains share the orders");
            Assert.AreEqual(1d, ctx.Fleet.ServiceFactor(box, town, 12000f, false), 1e-6, "ordinary freight gets nothing");
        }

        [Test]
        public void NightTrainsHaveToComeALongWay''')
