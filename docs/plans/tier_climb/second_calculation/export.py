"""Runs every comparison of the number model and writes data.json for the graph page."""
import json, os
import model as M
here = os.path.dirname(os.path.abspath(__file__)); D = {}
g = M.tune(); TO = 1090
def thin(r, upto=TO):
    o = [[round(x[0]), round(x[1])] for x in r['log'] if x[0] % 1 == 0 and (x[0] < 80 or x[0] % 4 == 0) and x[0] <= upto]
    return o if o[-1][0] >= upto else o + [[upto, o[-1][1]]]
def pack(r, curve=True): return dict(tiers=[round(t) for t in r['tiers']], end=round(r['end']), buys=r['buys'], **(dict(curve=thin(r)) if curve else {}))
base = M.run(gates=g); names = {'l': 'loco', 'w': 'wagons', 'line': 'line', 'l0': 'l0', 'w0': 'w0'}
buys = lambda r: [[round(e[0]), names[e[2]], e[3], e[4], round(e[5]), round(e[6], 1), round(e[7], 3), round(e[9], 1)] for e in r['ev'] if e[1] == 'buy']
D['gates'] = [round(x) for x in g]; D['p1'] = [round(x) for x in M.P1]; D['m1'] = [round(x) for x in M.M1]
D['gatemin'] = [round(g[t + 1] / M.at(base, base['tiers'][t + 1] - 1)) for t in range(4)]
D['base'] = pack(base); D['rise'] = [[[round(x) for x in p], [round(x) for x in i]] for p, i in M.rise(base)]; D['buys'] = buys(base)
LN = {'1': [1] * 5, '2': [1, 2, 2, 2, 2], '3': [1, 2, 3, 3, 3], '4': [1, 2, 3, 4, 4], '5': M.PLAN, '9': [1, 3, 5, 7, 9], 'today': [1, 4, 6, 8, 10], '20': [1, 6, 11, 16, 20]}
D['lines'] = {n: pack(M.run(gates=g, lines=l, maxmin=6000)) for n, l in LN.items()}
D['fair'] = {}                                     # the same tier times for every number of lines: what is one more line worth then
for n in ('5', 'today', '20'):
    gg = M.tune(lines=LN[n]); r = M.run(gates=gg, lines=LN[n])
    D['fair'][n] = dict(buys=r['buys'], tiers=[round(t) for t in r['tiers']], gain=[round((e[7] - 1) * 100) for e in r['ev'] if e[1] == 'buy' and e[2] == 'line'])
D['routes'] = {'own': pack(base, False), 'pairs': pack(M.run(gates=g, route=lambda i, n: 1 / 1.5 if i < n // 2 * 2 else 1.), False), 'same': pack(M.run(gates=g, route=lambda i, n: 1 / (1 + .5 * (n - 1))), False)}
D['habits'] = {h: pack(M.run(gates=g, habit=h), False) for h in ('best', 'locos', 'wagons', 'train', 'rush')}
D['glance'] = {str(s): pack(M.run(gates=g, glance=s), False) for s in (2, 5, 10, 20)}
D['noseries'] = pack(M.run(gates=g, series=[1]), False)
D['pick'] = [[round(e[0]), e[2], [[names[o[0]], o[1], o[2], round(o[3], 1), round(o[4]), round(o[5] * 100)] for o in e[3]]] for e in base['ev'] if e[1] == 'pick']
# ---- the four builds, each with its own way to grow
P = json.load(open(f'{here}/../../tiers_0_to_2/page/playtests.json')); four = list(M.BUILDS); hrs = [[1, 2], [3, 4, 5], [6, 7, 8, 9], [21, 25, 29]]
D['today'] = [[h * 60, round(sum(P[k]['inc'][str(h)] for k in four) / 4)] for h in range(1, 10)]
D['builds'] = {}; runs = {k: M.run(gates=g, build=b) for k, b in M.BUILDS.items()}
for k, r in runs.items():
    full = []
    for t in range(1, 5):                          # the full railway of a tier, compared with the average of the four
        v = {o: M.at(x, (x['tiers'] + [x['end']])[t + 1] - 1) for o, x in runs.items()}; full.append(round(4 * v[k] / sum(v.values()), 2))
    old = [round(sum(P[k]['inc'][str(h)] * 4 / sum(P[o]['inc'][str(h)] for o in four) for h in hh) / len(hh), 2) for hh in hrs]
    first = []                                     # what it buys in Tier 3, in order, until every train has the new locomotive
    for b in buys(r):
        if r['tiers'][3] <= b[0] < r['tiers'][4] and len(first) < 9: first.append([b[1], b[2], (b[3] - 1) % 3 + 1])
    D['builds'][k] = dict(full=full, old=old, first=first, steel=M.BUILDS[k]['steel'], **pack(r))
# ---- time away: 15 hours closed, starting after f open hours
D['away'] = {}
for n, k in {'now': dict(shop=None), 'workshop': {}}.items():
    v = []
    for f in [x / 2 for x in range(1, 27)]:
        r = M.run(gates=g, day=9, first=f, maxmin=f * 60 + 60, **k); a = r['back'][0][0]
        v.append([f, sum(1 for e in r['ev'] if e[1] == 'buy' and a <= e[0] < a + 15 and e[2] in ('l', 'line')), round(M.at(r, a + 15) / r['back'][0][3], 1)])
    D['away'][n] = v
D['days'] = {str(d): dict(days=len(r['back']) + 1, **pack(r, False)) for d in (9, 4, 2) for r in [M.run(gates=g, day=d)]}
D['shop'] = [[round(M.SHOP['l'] * M.DUR[t] * s, 1) for s in M.SERIES[:M.PLAN[t]]] for t in range(1, 5)]
# ---- steel and gears: what comes in, what goes out, and how much the prices may rise before the player has to wait
D['mats'] = {}
for x in (.5, .7, .9, 1.1):
    M.M1[:] = [0] + [M.matprice(t) * x / .5 for t in range(1, 5)]
    D['mats'][str(x)] = {k: [round(t) for t in M.run(gates=g, build=b)['tiers']] for k, b in {'avg': {}, **M.BUILDS}.items()}
# ---- shared upgrades
D['cols'] = {'Standard': ['Strong Couplings', 'Light Rods'], 'Heavy Hauler': ['Strong Couplings', 'Big Tender'], 'Express': ['Light Rods', 'Smooth Springs'], 'Rapid Transit': ['Light Rods', 'Quick Doors'],
             'Long Runner': ['Big Tender', 'Smooth Springs'], 'Fullride': ['Strong Couplings', 'Smooth Springs'], 'Shortstack': ['Strong Couplings', 'Quick Doors'], 'Self Sustaining': ['Big Tender', 'Quick Doors']}
D['wcols'] = {'Coach': ['Wide Doors', 'Soft Seats'], 'Max Capacity': ['Wide Doors', 'Light Bodies'], 'Luxury': ['Soft Seats', 'Fine Fittings'], 'Sleeper': ['Soft Seats', 'Quiet Ride'], 'Dining': ['Fine Fittings', 'Quiet Ride'], 'Tourist': ['Soft Seats', 'Fine Fittings'],
              'Boxcar': ['Wide Doors', 'Heavy Axles'], 'Flatbed': ['Heavy Axles', 'Strong Straps'], 'Fullback': ['Light Bodies', 'Heavy Axles'], 'Versatile': ['Light Bodies', 'Strong Straps'], 'Careful Van': ['Quiet Ride', 'Strong Straps'], 'Tanker': ['Heavy Axles', 'Strong Straps'], 'Vault': ['Wide Doors', 'Strong Straps']}
SET = {'city': (['Express', 'Rapid Transit'], ['Max Capacity', 'Coach']), 'freight': (['Standard', 'Heavy Hauler'], ['Flatbed', 'Fullback', 'Versatile']), 'valley': (['Shortstack', 'Self Sustaining'], ['Tanker', 'Vault', 'Careful Van']), 'tour': (['Long Runner', 'Fullride'], ['Sleeper', 'Dining', 'Tourist', 'Luxury'])}
need = lambda cols, c: 1 + len(c) + len({u for x in c for u in cols[x]})
D['need'] = {k: [need(D['cols'], a), 4 * len(a), need(D['wcols'], b), 4 * len(b)] for k, (a, b) in SET.items()}
for cols, i in ((D['cols'], 0), (D['wcols'], 1)):
    for k, s in SET.items():
        for a in s[i]: assert any(set(cols[a]) & set(cols[b]) for b in s[i] if b != a), (k, a)
json.dump(D, open(f'{here}/data.json', 'w'), separators=(',', ':'))
if __name__ == '__main__':
    for k, v in D.items():
        if k in ('cols', 'wcols'): continue
        if k in ('base', 'lines', 'builds'): v = {n: {a: b for a, b in x.items() if a != 'curve'} for n, x in (v.items() if k != 'base' else [('base', v)])}
        print(k, v if k != 'buys' else [b for b in v if b[1] in ('loco', 'line') and b[3] % 3 == 1])
