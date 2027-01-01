"""Number model of the "one train at a time" progression (Sarp, 2027-01-01). Not the game, no Unity: python model.py

A line earns: start income x locomotive steps x wagon steps x upgrades of the locomotive's and the wagons' tier x pay of the build x how good its route is.
Steps: 0 = Tier 0, then three per tier (1-3 = Tier 1 step I-III, 4-6 = Tier 2, 7-9 = Tier 3, 10-12 = Tier 4). A train's wagons count as one.
A player looks at the game every `glance` minutes. Time is counted with the game open; `day` adds the time away with the game's own away rule.
"""
from math import log, exp
DUR = [10, 60, 180, 360, 480]                      # target minutes per tier, game open (Sarp's)
LOCO = [1.5, 1.15, 1.15]                           # what step I, II, III multiply a line by
WAG = [1.28, 1.20, 1.20]
TECH = [1.03, 1.05, 1.08, 1.14]                    # locomotive upgrades: whole tier, two shared ones, the column's own. Wagons: the same again
ORDER = [0, 0, 1, 1, 2, 2, 3, 3]                   # the eight upgrades of a tier in the order they are researched (locomotive, wagons, ...)
T0 = 1.25; T0N = 3                                 # Tier 0: three locomotive and three wagon upgrades of 25% each
START = 343.                                       # $ per minute of the starting train (measured in the game)
SERIES = [1, .6, .4, .3, .25, .2]                  # price of the 1st, 2nd, 3rd ... train of the same step
PLAN = [1, 2, 3, 4, 5]                             # train lines per tier
ROLL = 60 / 25                                     # steel and gears a train brings per minute (half and half)
MIX = dict(p1=[0, .09, .085, .07, .08], mk=[1, .75, .95], wagon=.5, tech=.15, line=.8, techsec=.065, mksec=.02, gatesec=.1, mats=.5)
SHOP = dict(l=.025, w=.0)                          # the workshop: a locomotive of step I takes this share of the tier's length, one train at a time
FUN = dict(set1=1., set3=1., stages=1, stage=1.)   # ideas of the fun research, off in the plan. set1, set3: all lines on step I / III of a tier pay this much more. stages: the next-tier research in parts, each part but the last pays `stage`
AVERAGE = dict(l=1, w=1, t=1, pay=[1] * 5, lines=[1] * 20, steel=.5)
BUILDS = {                                         # l, w, t: how much of the growth comes from locomotives, wagons, upgrades. lines: first line, second line ...
    'city':    dict(l=1.25, w=.85, t=.84, pay=[1, 1.25, .92, .92, .92], lines=[1] * 20, steel=.3),
    'freight': dict(l=.85, w=1.30, t=.84, pay=[1, .92, 1.25, .92, .92], lines=[1] * 20, steel=.7),
    'valley':  dict(l=1, w=1, t=1, pay=[1, .92 / 1.2, .92 / 1.12, 1.25 / 1.05, .92], lines=[1.3, 1.1, .95, .85, .8] + [.8] * 15, steel=.65),
    'tour':    dict(l=.88, w=.88, t=1.32, pay=[1, .92, .92, .92, 1.25], lines=[1] * 20, steel=.35)}


def prod(x):
    r = 1.
    for v in x: r *= v
    return r


tier = lambda s: (s + 2) // 3
def table(b):
    """Line income by locomotive step and by wagon step, and the upgrades' factors, for one build."""
    lt = [v ** b['t'] for v in TECH]; full = prod(lt); L, W = [1.], [1.]
    for t in range(1, 5):
        for m in range(3):
            L.append(L[-1] * LOCO[m] ** b['l'] * (1 if m else (full if t > 1 else 1)))
            W.append(W[-1] * WAG[m] ** b['w'] * (1 if m else (full if t > 1 else 1)))
    return L, W, lt, full
L_, W_, lt_, full_ = table(AVERAGE)
L0 = START * T0 ** (2 * T0N)
FLEET = [L0] + [L0 * L_[3 * t] * W_[3 * t] * full_ ** 2 * PLAN[t] * (FUN['set1'] * FUN['set3']) ** t * FUN['stage'] ** ((FUN['stages'] - 1) * t) for t in range(1, 5)]   # the planned railway at the end of each tier
P1 = [0] + [MIX['p1'][t] * DUR[t] * FLEET[t - 1] for t in range(1, 5)]                                 # price of a tier's first locomotive
def matprice(t):
    """Materials of a tier's first locomotive: everything in the tier takes MIX['mats'] of what the planned trains bring in."""
    n = PLAN[t]; ser = sum(SERIES[:n]); weight = sum(MIX['mk']) * ser * (1 + MIX['wagon']) + 12 * MIX['tech'] + MIX['line'] * .6
    return MIX['mats'] * ROLL * DUR[t] * (PLAN[t] - .4) / weight
M1 = [0] + [matprice(t) for t in range(1, 5)]


def away(h):
    """The game's rule: full pace for 2 hours, down to half at 8 hours, nothing from 24 hours on."""
    return 1. if h < 2 else 1 - .5 * (h - 2) / 6 if h < 8 else .5 * (24 - h) / 16 if h < 24 else 0.


def run(lines=PLAN, gates=None, habit='best', series=SERIES, glance=5, route=None, stop=None, techs=8, dt=.5, maxmin=4000, build=None, shop=SHOP, mats=True, day=None, first=None, pace=away, bank=None):
    """day: hours open per day (None = always open). first: open hours before the first break. bank: most minutes of income a break can bring."""
    b = {**AVERAGE, **(build or {})}; L, W, lt, full = table(b); route = route or (lambda i, n: 1.)
    fleet = [dict(l=0, w=0, l0=0, w0=0)]; plan = [dict(fleet[0])]
    m, now, real, top, mk, tk = 25., 0., 0., 0, 0, 0; have = [6., 6.]
    busy, jobs, logs, ev, tiers, buys, back = [], [], [], [], [0.], 0, []
    parts = [0]; done = [0] * 5; split = (b['steel'], 1 - b['steel'])
    def inc(f_):
        s = 0.; n = len(f_)
        for i, f in enumerate(f_):
            if f.get('new'): continue
            t, u = tier(f['l']), tier(f['w'])
            x = START * T0 ** (f['l0'] + f['w0']) * L[f['l']] * W[f['w']] * route(i, n) * b['pay'][t] * (b['lines'][i] if t else 1)
            for j in range(done[t] if t else 0):
                if j % 2 == 0: x *= lt[ORDER[j]]
            for j in range(done[u] if u else 0):
                if j % 2: x *= lt[ORDER[j]]
            s += x
        if FUN['set1'] > 1 or FUN['set3'] > 1:
            f = [x for x in f_ if not x.get('new')]
            for t in range(1, 5):
                for st, k in ((3 * t - 2, 'set1'), (3 * t, 'set3')):
                    if all(x['l'] >= st and x['w'] >= st for x in f): s *= FUN[k]
        return s * FUN['stage'] ** parts[0]
    def price(kind, step):
        t = tier(step); n = sum(1 for f in plan if f[kind] >= step)
        r = MIX['mk'][(step - 1) % 3] * (1 if kind == 'l' else MIX['wagon']) * series[min(n, len(series) - 1)]
        return P1[t] * r, M1[t] * r
    def worktime(kind, step):
        n = sum(1 for f in plan if f[kind] >= step)
        return shop[kind] * DUR[tier(step)] * MIX['mk'][(step - 1) % 3] * series[min(n, len(series) - 1)] if shop else 0
    def maxlines(): return lines[top] if top == 0 or mk >= 2 else max(lines[top - 1], 1)
    def options():
        o = []; base = inc(plan); best = 3 * (top - 1) + mk if top else 0
        for i, f in enumerate(plan):
            if f['l'] == 0 and f['l0'] < T0N: o.append((140 * 1.9 ** f['l0'], 0, 'l0', i, 1))
            if f['w'] == 0 and f['w0'] < T0N: o.append((170 * 1.9 ** f['w0'], 0, 'w0', i, 1))
            if top:
                for kind in 'lw':
                    lo = 3 * (top - 1) + 1
                    for s in {f[kind] + 1} | ({lo} if f[kind] < lo else set()):
                        if s > best or (kind == 'w' and tier(s) > tier(f['l'])): continue
                        o.append((*price(kind, s), kind, i, s))
        if top and len(plan) < maxlines():
            s = 3 * (top - 1) + 1; a, c = price('l', s), price('w', s)
            o.append((a[0] * (1 + MIX['line']) + c[0], a[1] * 1.4 + c[1], 'line', len(plan), s))
        r = []
        for c, mc, k, i, s in o:
            if k == 'line': plan.append(dict(l=s, w=s, l0=T0N, w0=T0N)); d = inc(plan) - base; plan.pop()
            else:
                old = dict(plan[i])
                if k in ('l0', 'w0'): plan[i][k] += 1
                else: plan[i][k] = s; plan[i][k + '0'] = T0N
                d = inc(plan) - base; plan[i].clear(); plan[i].update(old)
            r.append((c, k, i, s, d, mc))
        return r
    def science():
        if top == 0 or any(x[1] not in ('gate', 'part') for x in busy): return None
        ready = any(f['l'] >= 3 * (top - 1) + mk for f in fleet)
        if mk < 3 and ready and (tk >= min(mk, techs) or habit == 'rush'): k = 'mk'
        elif tk < techs and any(f['l'] > 3 * (top - 1) for f in fleet): k = 'tech'
        else: return None
        w = MIX['tech'] * (2 if k == 'mk' else 1)
        return P1[top] * w, M1[top] * w, MIX[k + 'sec'] * DUR[top], k
    def pays(c, mc): return m >= c and (not mats or (have[0] >= mc * split[0] and have[1] >= mc * split[1]))
    def take(c, mc):
        nonlocal m
        m -= c
        if mats: have[0] -= mc * split[0]; have[1] -= mc * split[1]
    look = 0.; paid = False; shut = (first or day) * 60 if day else 1e18; gone = None; left = 0.
    while now < maxmin and real < 6e5:
        for x in [x for x in busy if x[0] <= real]:
            busy.remove(x)
            if x[1] == 'mk': mk += 1; ev.append([now, 'mk', top, mk])
            elif x[1] == 'tech': tk += 1; done[top] = tk; ev.append([now, 'tech', top, tk])
            elif x[1] == 'part': parts[0] += 1; ev.append([now, 'part', top, parts[0]])
            else: top += 1; mk, tk, paid = 1, 0, False; tiers.append(now); ev.append([now, 'tier', top, 1])
        while jobs and jobs[0][0] <= real:
            x = jobs.pop(0); _, k, i, s = x
            if k == 'line': fleet[i].pop('new')
            else: fleet[i][k] = s; fleet[i][k + '0'] = T0N
            ev.append([now, 'ready', k, i, s, inc(fleet)])
        if gone is not None:                                       # away
            h = (real - gone) / 60
            if h >= 24 - day:
                back.append([now, left, m, inc(fleet), (m - left) / inc(fleet)]); gone = None; shut = now + day * 60; look = now
            else:
                step = 5.; add = inc(fleet) * pace(h) * step
                if bank is not None: add = min(add, max(0., left + bank * inc(fleet) - m))
                m += add
                for j in (0, 1): have[j] += ROLL / 2 * len(fleet) * pace(h) * step
                real += step; continue
        if now >= shut: gone = real; left = m; continue
        if now >= look:
            look = now + (1 if top == 0 else min(glance, 2) if top == 1 else glance)
            for _ in range(80):
                n = FUN['stages']
                if top and top < 4 and gates and mk == 3 and parts[0] < (n - 1) * top and not any(x[1] == 'part' for x in busy) and m >= gates[top + 1] / n:      # building the way to the next tier, beside the research
                    m -= gates[top + 1] / n; busy.append([real + MIX['gatesec'] * DUR[top] / n, 'part']); ev.append([now, 'pay', top, parts[0] + 1]); continue
                sc = science(); G = gates[top + 1] if top < 4 and gates else None
                goal = G / (FUN['stages'] if top else 1) if G is not None and not paid else None
                income = inc(fleet); op = options(); pick = None; ended = mk == 3 or top == 0
                if sc and pays(sc[0], sc[1]) and (habit != 'rush' or sc[3] == 'mk'): take(sc[0], sc[1]); busy.append([real + sc[2], sc[3]]); continue
                if op:
                    if habit in ('best', 'ahead'): pick = min(op, key=lambda o: o[0] / max(o[4], 1e-9))
                    elif habit == 'train': pick = min(op, key=lambda o: (o[2], o[1] != 'l', o[3]))
                    elif habit == 'weakest': pick = min(op, key=lambda o: (-o[2], o[1] != 'l', o[3]))          # the weakest line always first
                    elif habit == 'locos': pick = min(op, key=lambda o: (o[1] in ('w', 'w0'), o[3], o[2]))
                    elif habit == 'wagons': pick = min(op, key=lambda o: (o[1] not in ('w', 'w0'), o[3], o[2]))
                    else:
                        op = [o for o in op if top == 0 or (o[2] == 0 and o[1] == 'l')]; pick = min(op, key=lambda o: o[0]) if op else None
                if pick and goal is not None and habit == 'best' and ended and (goal + pick[0] - m) / (income + pick[4]) >= (goal - m) / income: pick = None
                if pick and habit == 'ahead' and goal is not None and top and mk == 3: pick = None          # saves for the next tier, the last trains wait
                if pick:
                    if not pays(pick[0], pick[5]): break
                    c, k, i, s, d, mc = pick
                    wait = 0 if k in ('l0', 'w0') else worktime('l' if k == 'line' else k, s)
                    if wait and sum(1 for j in jobs if j[1] != 'w') >= 1: break       # the workshop is busy
                    take(c, mc); buys += 1; old = inc(plan)
                    if k == 'line': plan.append(dict(l=s, w=s, l0=T0N, w0=T0N)); fleet.append(dict(plan[-1], new=1)); buys += 1
                    elif k in ('l0', 'w0'): plan[i][k] += 1; fleet[i][k] += 1
                    else: plan[i][k] = s; plan[i][k + '0'] = T0N
                    if k not in ('l0', 'w0'):
                        if wait: jobs.append([real + wait, k, i, s]); jobs.sort(key=lambda j: j[0])
                        elif k == 'line': fleet[i].pop('new')
                        else: fleet[i][k] = s; fleet[i][k + '0'] = T0N
                    ev.append([now, 'buy', k, i, s, c, c / income, inc(plan) / old, mc, wait])
                    if k == 'l' and s % 3 == 1: x = inc(plan); ev.append([now, 'pick', s, [[o[1], o[2], o[3], o[0] / x, o[0] / max(o[4], 1e-9), o[4] / x] for o in options()]])
                    continue
                if goal is not None and m >= goal and (not sc or habit == 'rush') and not busy and parts[0] >= (n - 1) * top and (top == 0 or habit == 'rush' or mk == 3):
                    m -= goal; busy.append([real + MIX['gatesec'] * DUR[top] / (n if top else 1), 'gate']); paid = True; ev.append([now, 'gate', top + 1, goal]); continue
                break
        x = inc(fleet); logs.append([now, x, len(fleet), m, have[0], have[1]])
        if stop is not None and len(tiers) > stop: break
        if top == 4 and not busy and not jobs and not science() and not options(): ev.append([now, 'done']); break
        m += x * dt; now += dt; real += dt
        for j in (0, 1): have[j] += ROLL / 2 * len(fleet) * dt
    return dict(log=logs, ev=ev, tiers=tiers, buys=buys, end=now, fleet=fleet, back=back)


def tune(steps=18, **k):
    """Prices of the next-tier research so that every tier takes its target time."""
    gates = [0, 1e3, 1e5, 1e6, 1e7]
    for t in range(4):
        want = sum(DUR[:t + 1]); lo, hi = FLEET[t] * .01, FLEET[t] * DUR[t] * 4
        for _ in range(steps):
            gates[t + 1] = (lo * hi) ** .5
            r = run(gates=gates, stop=t + 1, maxmin=want * 1.3, **k)
            if len(r['tiers']) > t + 1 and r['tiers'][t + 1] < want: lo = gates[t + 1]
            else: hi = gates[t + 1]
    return gates


def at(r, m): return r['log'][min(len(r['log']) - 1, max(0, int(m * 2)))][1]
def rise(r):
    """Per tier: [start, first locomotive, last purchase, end] in minutes, and income at each."""
    out = []; T = r['tiers'] + [r['end']]
    for t in range(1, len(T) - 1):
        b = [e[0] for e in r['ev'] if e[1] == 'buy' and T[t] <= e[0] <= T[t + 1]]
        p = [T[t], min(b), max(b), T[t + 1]]; out.append([p, [at(r, x) for x in p]])
    return out


if __name__ == '__main__':
    import time; c = time.time(); g = tune(); print('tune %.1fs' % (time.time() - c), 'gates', [round(x) for x in g], 'min', [round(g[t + 1] / FLEET[t], 1) for t in range(4)], 'P1', [round(x) for x in P1], 'M1', [round(x, 1) for x in M1])
    h = lambda r: f"{[round(x / 60, 2) for x in r['tiers'][1:]]} end {r['end'] / 60:.1f} buys {r['buys']}"
    r = run(gates=g); print('best', h(r)); print('no mats', h(run(gates=g, mats=False))); print('no shop', h(run(gates=g, shop=None)))
    for p, i in rise(r): print('rise', [round(x) for x in p], [round(x) for x in i], 'x%.1f' % (i[2] / i[1]), 'rise share %.0f%%' % (100 * (p[2] - p[1]) / (p[3] - p[0])), 'flat part of the growth %.0f%%' % (100 * log(i[3] / i[2]) / log(i[3] / i[0])))
    for a in ('train', 'locos', 'wagons', 'rush'): print(a, h(run(gates=g, habit=a)))
    for k, b in BUILDS.items():
        x = run(gates=g, build=b); print(k, h(x), [round(at(x, t - 1) / at(r, t2 - 1), 2) for t, t2 in zip(x['tiers'][2:] + [x['end']], r['tiers'][2:] + [r['end']])])
    import statistics as st
    for n, k in {'no workshop': dict(shop=None), 'workshop': {}, 'bank 120': dict(bank=120), 'bank 120 no workshop': dict(bank=120, shop=None)}.items():
        v = []; trains = []
        for f in [x / 2 for x in range(1, 27)]:
            x = run(gates=g, day=9, first=f, maxmin=f * 60 + 60, **k)
            if x['back']:
                a = x['back'][0][0]; e = [e for e in x['ev'] if e[1] == 'buy' and a <= e[0] < a + 15 and e[2] in ('l', 'line')]; trains.append(len(e)); v.append(at(x, a + 15) / x['back'][0][3])
        print(n, 'trains in the first 15 min', trains, 'income x', [round(y, 1) for y in v])
        for d in (9, 2): x = run(gates=g, day=d, **k); print('   day', d, h(x), len(x['back']), 'days')
