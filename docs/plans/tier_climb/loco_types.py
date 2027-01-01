"""How different are the locomotive types? Pay per minute of every locomotive on four jobs, today (read from the game's files) and planned. Not the game: python loco_types.py
Ordinary coaches and boxcars of the tier, no build, no levels, towns without likes. Formulas as in TrainStats and FleetManager: room x length x rate x comfort / trip time, with stops, loading and rests."""
import glob, os, re
here = os.path.dirname(os.path.abspath(__file__)); LOCOS = f'{here}/../../../Assets/_Project/Data/Locomotives'
ROLE = ['Standard', 'Heavy Hauler', 'Express', 'Long Runner', 'Rapid Transit', 'Self Sustaining', 'Shortstack', 'Fullride']
COACH = {1: (22, 1.1), 2: (38, 1.), 3: (72, 1.), 4: (288, 1.)}; BOX = {1: 29, 2: 49, 3: 100, 4: 168}   # room (and comfort) of the tier's ordinary wagons
TIER = dict(StarterSteam=0, IronWorks=1, SteelAge=2, Diesel=3, Electric=4)
# a line: people pay, freight pay, metres between two stops, wagons. A full train earns with both halves; the towns of a line want one of them more.
PV, CV = 1.3, .6
JOBS = [('people short', PV, CV, 5000, 'coach'), ('people long', PV, CV, 12000, 'coach'), ('comfort long', PV, CV, 12000, 'sleeper'), ('freight short', CV, PV, 5000, 'coach'), ('freight long', CV, PV, 12000, 'coach'), ('special long', CV, PV, 12000, 'short')]


def read():
    sets = {re.search(r'guid: (\w+)', open(f).read()).group(1): os.path.basename(f)[4:-11] for f in glob.glob(f'{LOCOS}/../Sets/*.meta')}; o = []
    for f in glob.glob(f'{LOCOS}/*.asset'):
        s = open(f, encoding='utf8').read(); g = lambda k: re.search(rf'^  {k}: (.*)$', s, re.M).group(1); m = {int(a): float(b) for a, b in re.findall(r'- stat: (\d+)\n    op: 1\n    value: (\S+)', s)}
        t = TIER[sets[re.search(r'set: .*guid: (\w+)', s).group(1)]]
        if t: o.append(dict(t=t, role=ROLE[int(g('role'))], name=g('displayName'), P=int(g('passengerSlots')), C=int(g('cargoSlots')), v=float(g('baseSpeed')), a=float(g('acceleration')), short=float(g('shortLegSpeed')), long=float(g('longLegSpeed')),
                            stop=float(g('stopTime')) or 1., small=float(g('shortWagonCapacity')), wear=float(g('maintenanceRate')), rest=float(g('restMinutes')), money=m.get(6, 1.), room=m.get(5, 1.), comfort=m.get(4, 1.), fares=m.get(16, 1.), freight=m.get(17, 1.)))
    return sorted(o, key=lambda x: (x['t'], ROLE.index(x['role'])))


def pay(x, job):
    """$ per minute of a full train on a line of this kind."""
    _, pv, cv, L, kind = job; k = min(1, max(0, (L - 5000) / 3000)); v = x['v'] * (x['short'] + (x['long'] - x['short']) * k); seats, comfort = COACH[x['t']]; comfort = 1.
    if kind == 'sleeper': seats *= .5 * (1.65 if x['role'] == 'Fullride' else 1); comfort = 2.1
    c = comfort * x['comfort']; suit = min(1, max(.25, c)) * pv + max(0, c - 1) * pv
    people = x['P'] * seats * .013 * suit * x['fares'] * (1.5 if kind == 'sleeper' else 1)
    freight = x['C'] * BOX[x['t']] * .00936 * x['room'] * x['freight'] * cv * (x['small'] * .82 if kind == 'short' else 1)
    n = x['P'] + x['C']; time = L / v + v / x['a'] + 8 + (10 + 2 * x['P'] + 3 * x['C']) * 14 / x['v'] * x['stop']; rest = x['rest'] * 60 * L * 1.1e-5 * x['wear'] * (1 + .06 * n) / .6
    return (people + freight) * L * x['money'] / (time + rest) * 60


# ---- planned: what a type does to its tier's Standard locomotive. P, C: wagons added. Everything else multiplies.
PLAN = {
    'Standard': dict(),
    'Heavy Hauler': dict(P=-9, C=5, v=.75, a=.7, comfort=.4, rest=1.2, freight=1.15),                             # one passenger wagon at most
    'Express': dict(P=-1, C=-1, v=2.2, a=1.8, wear=1.3, room=.6, fares=1.15),
    'Long Runner': dict(P=1, C=-1, short=.7, long=1.7, rest=.4, comfort=1.1),
    'Rapid Transit': dict(P=2, C=-9, a=3., short=1.5, long=.8, stop=.2, comfort=.8, fares=1.6),                   # no freight at all
    'Self Sustaining': dict(P=1, C=0, wear=.3, rest=.5, room=.6),
    'Shortstack': dict(P=-2, C=2, small=2.6, room=.75, comfort=.6),
    'Fullride': dict(P=1, C=-9, comfort=1.35, v=.9)}                                                              # one freight wagon at most; the only one for long wagons


def planned(t, base, tune):
    o = []
    for r, c in PLAN.items():
        b = base[t]; x = dict(t=t, role=r, name='', P=max(1, b['P'] + c.get('P', 0)), C=max(0 if r == 'Rapid Transit' else 1, b['C'] + c.get('C', 0)), stop=c.get('stop', 1.), small=c.get('small', 1.), money=1., short=c.get('short', 1.), long=c.get('long', 1.), room=c.get('room', 1.), comfort=c.get('comfort', 1.), fares=1., freight=1.)
        for k in ('v', 'a', 'wear', 'rest'): x[k] = b[k] * c.get(k, 1.)
        x.update(tune.get(r, {})); o.append(x)
    return o


if __name__ == '__main__':
    L = read(); base = {x['t']: x for x in L if x['role'] == 'Standard'}; base[4] = dict(t=4, P=6, C=4, v=31, a=18, wear=.9, rest=7)
    def table(X):
        s = next(x for x in X if x['role'] == 'Standard'); ref = [pay(s, j) for j in JOBS]
        for x in X: print(f"  {x['role']:16s}{x['name']:18s} {x['P']}+{x['C']}", *(f'{100 * pay(x, j) / r:8.0f}' for j, r in zip(JOBS, ref)), '  all x%s' % x['money'] if x['money'] != 1 else '')
    for t in (1, 2, 3, 4):
        X = [x for x in L if x['t'] == t] + ([{**base[4], 'role': 'Standard', 'name': '(none)', 'stop': 1, 'small': 1, 'money': 1, 'room': 1, 'comfort': 1, 'fares': 1, 'freight': 1, 'short': 1, 'long': 1}] if t == 4 else [])
        print('TODAY Tier', t, [j[0] for j in JOBS]); table(X)
    print('PLAN Tier 2'); table(planned(2, base, {})); print('PLAN Tier 3'); table(planned(3, base, {})); print('PLAN Tier 4'); table(planned(4, base, {}))
