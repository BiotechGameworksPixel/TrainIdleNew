"""Runs every comparison of the number model and writes data.json for the graph page (a few seconds)."""
import json, os
import model as M, tree as X
here = os.path.dirname(os.path.abspath(__file__)); H = 60; N = range(1, M.LAST + 1)
def curve(r, step=60):
    o, n = [], 0
    for x in r['log']:
        if x[0] >= n: o.append([round(x[0] / H, 2), float('%.4g' % x[1])]); n = x[0] + (10 if x[0] < 300 else step) - 1e-6
    return o + [[round(r['end'] / H, 2), float('%.4g' % r['log'][-1][1])]]
days = lambda r: [round(x / 1440, 1) for x in r['tiers'][1:] + [r['end']]]
mast = lambda r: [next((e[0] for e in r['ev'] if e[1] == 'master' and e[2] == t), None) for t in N]
def empty(r, p):
    E = {int(e[0] // 1440) for e in r['ev'] if e[1] in ('buy', 'done', 'master')}; n = int(r['end'] // 1440); return [sum(d not in E for d in range(n)), n]
M_ = M; r = M.run('widget'); D = dict(up=M.UP, sub=M.SUB, big=M.BIG, master=M.MASTER, unit=M.UNIT, core=M.CORE, domino=M.DOMINO, lines=M.LINES, queue=M.QUEUE, slots=M.SLOTS)
D['main'] = dict(curve=curve(r), tiers=[x / H for x in r['tiers']] + [r['end'] / H], mastered=[x / H for x in mast(r)])
D['players'] = {p: dict(days=days(q), empty=empty(q, p), curve=curve(q, 180), gap=[round(M.news(q, t, p)[0]) for t in N]) for p in M.PLAYERS for q in [M.run(p)]}
# ---- the domino: what each train costs in minutes of the railway's income, and what it adds
D['trains'] = []
for t in N:
    b = [e for e in r['ev'] if e[1] == 'buy' and e[2] == t]; lead = [e for e in b if e[3] in ('tier', 'wagon', 'sl', 'sw')]; rest = [e for e in b if e[3] in ('domino', 'line')]; L = r['log']
    at = lambda m: next((x[1] for x in L if x[0] >= m), L[-1][1]); T = r['tiers'] + [r['end']]; m = mast(r)[t - 1]
    D['trains'].append(dict(first=round(sum(e[5] for e in lead)), rest=[[round(e[5]), round(100 * (e[6] - 1)), e[3]] for e in rest], span=[round((m - T[t]) / H, 1), round((rest[-1][0] - m) / H, 1), round((T[t + 1] - rest[-1][0]) / H, 1)],
                            grow=[round(at(m) / at(T[t] - 20), 1), round(at(rest[-1][0] + 1) / at(m), 1), round(at(T[t + 1] - 1) / at(rest[-1][0] + 1), 1)]))
# ---- close-up of Tier 4
T = r['tiers'] + [r['end']]; D['zoom'] = dict(curve=[[round(x[0] / H, 2), float('%.4g' % x[1])] for x in r['log'] if T[4] - 300 <= x[0] <= T[5] + 60],
    marks=[[round(e[0] / H, 2), e[1], e[3] if e[1] == 'buy' else ''] for e in r['ev'] if T[4] <= e[0] <= T[5] + 1 and e[1] in ('buy', 'master')])
# ---- researches: how long, and when they ran in Tier 4
D['times'] = [[min(a := [M.UNIT[t] * w for w in M.WEIGHT['up'] + [M.WEIGHT['sub']] + (M.WEIGHT['gate'] if t < M.LAST else [])]), M.UNIT[t], max(a), sorted(a)] for t in N]
D['jobs'] = [[round(a / H, 2), round(b / H, 2), k[0]] for a, b, k, t in r['jobs'] if t == 4]
D['count'] = [sum(1 for e in r['ev'] if e[1] == 'done' and e[2] == t) for t in N]
D['back'] = [[round(sum(b[3] for b in B) / len(B), 1), round(sum(b[2] for b in B) / len(B) / 60, 1), max(b[3] for b in B)] if (B := [b for b in r['back'] if b[1] == t]) else None for t in N]
D['back'] = D['back'] + [[sum(b[3] > 0 for b in r['back']), len(r['back'])]]
nq = {p: days(M.run(p, queue=[0] * 6)) for p in M.PLAYERS}; D['noqueue'] = nq
# ---- rushing
D['habits'] = {p: {h: days(M.run(p, habit=h, days=300)) for h in ('focus', 'spread', 'short', 'lead', 'rush')} for p in ('widget', 'always')}
D['eager'] = days(M.run((24, 1)))
F, G = M.FIRST[:], M.GATE[:]; M.FIRST[:] = [x / 1e6 for x in F]; M.GATE[:] = [x / 1e6 for x in G]; D['rich'] = days(M.run('always')); M.FIRST[:] = F; M.GATE[:] = G
# ---- builds
D['builds'] = {k: dict(name=b['name'], nsub=b['nsub'], full=[round(4 * M.values(b)[1][t] / sum(M.values(x)[1][t] for x in M.BUILDS.values()), 2) for t in N], widget=days(M.run('widget', b)), evening=days(M.run('evening', b)), always=days(M.run('always', b))) for k, b in M.BUILDS.items()}
D['open'] = M.OPEN; X.check(M.OPEN, M.BUILDS); D['loco'] = X.LOCO; D['wagon'] = X.WAGON; D['links'] = X.LINKS; D['cross'] = X.CROSS
# ---- steel and gears: a tier takes half of what comes in; the first locomotive's share
D['mats'] = []
for t in N:
    spent = sum(e[4] for e in r['ev'] if e[1] == 'buy' and e[2] == t) / M.FIRST[t]; D['mats'].append([round(r['supply'][t]), round(.5 * r['supply'][t] / (spent * 1.3))])
D['price'] = [float('%.3g' % M.FIRST[t]) for t in N]; D['inc'] = [[float('%.3g' % M.BASE[t]), float('%.3g' % M.FULL[t])] for t in range(0, 6)]
json.dump(D, open(f'{here}/data.json', 'w'), separators=(',', ':'))
if __name__ == '__main__':
    for k, v in D.items():
        if k not in ('main', 'zoom', 'loco', 'wagon', 'links', 'cross', 'jobs'): print(k, v if k != 'players' else {p: {a: b for a, b in x.items() if a != 'curve'} for p, x in v.items()})
