"""Number model of the long progression with breakpoints (Sarp, 2027-01-01, third calculation). Not the game, no Unity: python model.py

Time is real time in minutes, researches also run while the game is closed. The game closed earns by its own away rule.
A tier: the first train goes up alone, step by step (new tier, then subtiers and main upgrades). When it has everything, the tier is MASTERED:
all its trains earn more, and the other lines follow at a fraction of the price, straight to the last subtier (the domino). Then the long upgrades and the road to the next tier.
"""
from math import log
LAST = 5
LINES = [1, 2, 3, 4, 5, 5]                          # train lines per tier
START, T0 = 343., 1.25 ** 6                         # $ per minute of the starting train (measured in the game), its Tier 0 upgrades
BIG = (1.55, 1.30)                                  # new tier: locomotive, wagons (a train about twice as good)
SUB = (1.15, 1.12)                                  # each further subtier: locomotive, wagons
UP = [1.05, 1.06, 1.08, 1.10, 1.05, 1.08, 1.15]     # upgrades of a tier, seven for its locomotives and seven for its wagons
CORE = 4                                            # the first four of each seven belong to the mastery, the other three come after it
MASTER = 1.35                                       # a mastered tier: all its trains earn this much more
DOMINO = [.30, .25, .20, .15]                       # what the 2nd, 3rd ... train costs after that, compared with the first one and all its subtiers
NSUB = [0, 3, 3, 3, 3, 4]                           # subtiers per tier (average build)
UNIT = [0, 5, 50, 240, 540, 720]                    # minutes of a normal research per tier
WEIGHT = dict(sub=1., up=[.15, .4, .7, 1.1, .3, 1.2, 2.4], gate=[.8, 1.2, 1.7, 2.3])
SLOTS, QUEUE = [1, 1, 2, 2, 2, 2], [0, 0, 1, 2, 3, 3]   # projects at once, projects waiting in line
ROAD = len(WEIGHT['gate'])                          # projects on the road to the next tier
PRICE = dict(first=[0, 12, 60, 400, 900, 1400], sub=.4, wagon=.5, line=.3, up=.16, gate=[0, 8, 100, 650, 1700, 0])   # first and gate: minutes of the whole railway's income at the end of the tier before / of this tier
ROLL = 60 / 25                                      # steel and gears per train and minute (one every 25 s, as in the game)
PLAYERS = dict(widget=(9, 20), evening=(3, 10), always=(24, 5), busy=(1.5, 15))       # hours open per day, minutes between two looks
AVERAGE = dict(big=[1] * 6, nsub=NSUB, up=1., master=1., name='average')


# The four builds. OPEN: the builds that have models of their own in a tier. In the tier a build leaves out it drives the Standard locomotive with its own older wagons:
# fewer subtiers (quicker to master), less income, and a stronger return in the tier after. nsub: subtiers of its main column, big: pay of a train compared with the average build.
OPEN = {1: [], 2: ['city', 'freight'], 3: ['freight', 'valley', 'tour'], 4: ['city', 'valley', 'tour'], 5: ['city', 'freight', 'valley', 'tour']}
BUILDS = dict(
    city=dict(name='City Lines', big=[1, 1, 1, .85, 1.3, 1.08], nsub=[0, 3, 4, 2, 3, 3]),
    freight=dict(name='Freight Baron', big=[1, 1, 1.05, .96, .84, 1.18], nsub=[0, 3, 3, 4, 2, 4]),
    valley=dict(name='Special Carrier', big=[1, 1, 1.1, 1.2, 1.01, 1], nsub=[0, 3, 2, 3, 4, 3]),
    tour=dict(name='Grand Tour', big=[1, 1, 1.1, 1.2, 1.05, .97], nsub=[0, 3, 2, 3, 3, 5]))


def prod(x):
    r = 1.
    for v in x: r *= v
    return r


def away(h): return 1. if h < 2 else 1 - .5 * (h - 2) / 6 if h < 8 else .5 * (24 - h) / 16 if h < 24 else 0.


def values(b=AVERAGE):
    """base[t]: what a train earns that has just reached tier t, everything before it finished. full[t]: with everything of tier t."""
    b = {**AVERAGE, **b}; up = prod(UP) ** (2 * b['up']); base, full = [START], [START * T0]
    for t in range(1, LAST + 1):
        base.append(full[-1] * (BIG[0] * BIG[1]) * b['big'][t]); full.append(base[-1] * (SUB[0] * SUB[1]) ** (b['nsub'][t] - 1) * up * MASTER ** b['master'])
    return base, full
BASE, FULL = values()
FIRST = [0.] + [PRICE['first'][t] * FULL[t - 1] * LINES[t - 1] for t in range(1, LAST + 1)]
GATE = [0.] + [PRICE['gate'][t] * FULL[t] * LINES[t] for t in range(1, LAST)] + [0.]
GATE0 = 4.5 * START * T0


def run(player='widget', build=None, habit='focus', days=120, queue=None, unit=None, domino=None, master=None, stop=None):
    b = {**AVERAGE, **(build or {})}; U = unit or UNIT; Q = queue if queue is not None else QUEUE; DO = domino or DOMINO
    base, full = values(b); ns = b['nsub']; hours, glance = PLAYERS[player] if isinstance(player, str) else player
    # a train: t tier, l and w subtier of its locomotive and wagons (1 = just arrived)
    tr = [dict(t=0, l=0, w=0)]; z0 = 0; top = 0; now = 0.; m = 25.; ups = [0, 0]; subs = [1, 1]; gate = 0; got = False; mast = [False] * (LAST + 2)
    slots, line, ev, log_, tiers, jobs, back, supply = [], [], [], [], [0.], [], [], [0.] * 6; isopen = True
    def one(x, lv=None):
        t = x['t']
        if t == 0: return START * 1.25 ** z0
        v = base[t] * SUB[0] ** (x['l'] - 1) * SUB[1] ** (x['w'] - 1)
        if t == top and not mast[t]: v *= prod(UP[:ups[0]]) ** b['up'] * prod(UP[:ups[1]]) ** b['up']
        elif t == top: v *= (prod(UP[:ups[0]]) * prod(UP[:ups[1]])) ** b['up'] * MASTER ** b['master']
        else: v *= prod(UP) ** (2 * b['up']) * MASTER ** b['master']
        if x.get('nowagon'): v /= BIG[1]
        return v
    def inc(): return sum(one(x) for x in tr)
    def lead(): return tr[0]
    def check():
        x = lead()
        if top and not mast[top] and x['t'] == top and x['l'] == ns[top] and x['w'] == ns[top] and min(ups) >= CORE:
            mast[top] = True; ev.append([now, 'master', top, inc()])
    def projects():
        """What can be researched now: (name, minutes, price, gain)."""
        if top == 0: return [('gate', 2., GATE0, 9)] if z0 >= 4 and not got else []
        busy = [s[1] for s in slots] + [s[0] for s in line]; o = []
        for k in (0, 1):
            n = subs[k] + busy.count(('sub', k))
            if n < ns[top]: o.append((('sub', k), U[top] * WEIGHT['sub'], FIRST[top] * .08, 3))
            j = ups[k] + busy.count(('up', k))
            if j < len(UP) and (j < CORE or mast[top] and habit != 'short'): o.append((('up', k), U[top] * WEIGHT['up'][j], FIRST[top] * PRICE['up'] * (1 + j) / 3, UP[j]))
        j = gate + busy.count(('gate',))
        if top < LAST and j < ROAD and (mast[top] or habit == 'rush'): o.append((('gate',), U[top] * WEIGHT['gate'][j], GATE[top] / ROAD, 2))
        return o
    def finish(k):
        nonlocal gate, top, got, ups, subs
        if k == 'gate': got = True
        elif k[0] == 'sub': subs[k[1]] += 1
        elif k[0] == 'up': ups[k[1]] += 1
        elif k[0] == 'gate':
            gate += 1
            if gate == ROAD: got = True
        ev.append([now, 'done', top, k if isinstance(k, str) else k[0], inc()]); check()
    def research(leaving):
        nonlocal m
        n = 0
        while True:
            free = SLOTS[top] - len(slots); room = Q[top] - len(line)
            if free <= 0 and room <= 0: return
            o = [p for p in projects() if p[2] <= m]
            if not o: return
            if habit == 'rush': p = min(o, key=lambda p: (p[0][0] != 'gate' if p[0] != 'gate' else 0, p[1]))
            elif leaving: p = max(o, key=lambda p: p[1])                      # the long one for the night
            else: p = min(o, key=lambda p: p[1])
            m -= p[2]; ev.append([now, 'start', top, p[0] if isinstance(p[0], str) else p[0][0], p[1]])
            if free > 0: slots.append([now + p[1], p[0]]); jobs.append([now, now + p[1], p[0], top])
            else: line.append([p[0], p[1]])
    def shop():
        nonlocal m, z0, top, got, gate, ups, subs
        for _ in range(60):
            o = []; old = inc()                                               # price, gain, do
            if top == 0 and z0 < 6: o.append((140 * 1.75 ** z0, one(tr[0]) * .25, 'z'))
            if got and top < LAST:
                t = top + 1; o.append((FIRST[t], base[t] / BIG[1] - one(tr[0]), 'tier'))
            if top:
                x = lead()
                if x.get('nowagon'): o.append((FIRST[top] * PRICE['wagon'], one(x) * (BIG[1] - 1), 'wagon'))
                elif x['t'] == top:
                    for k, n in ((0, 'l'), (1, 'w')):
                        if x[n] < subs[k]: o.append((FIRST[top] * PRICE['sub'] * (1 if k == 0 else PRICE['wagon']), one(x) * (SUB[k] - 1), 's' + n))
                whole = FIRST[top] * (1 + PRICE['wagon']) * (1 + PRICE['sub'] * (ns[top] - 1)); dom = sum(1 for y in tr if y['t'] == top and (y['l'], y['w']) == (ns[top],) * 2) - 1
                target = dict(t=top, l=ns[top], w=ns[top]) if mast[top] else dict(t=top, l=1, w=1)
                cost = whole * DO[min(dom, len(DO) - 1)] if mast[top] else FIRST[top] * (1 + PRICE['wagon'])
                for i, y in enumerate(tr if habit != 'lead' else []):                                       # before the mastery only the habit 'spread' buys a second train, at the full price
                    if not i or habit == 'focus' and not mast[top]: continue
                    if y['t'] < top or mast[top] and (y['l'], y['w']) != (ns[top],) * 2: o.append((cost, one(target) - one(y), 'domino', i, target)); break
                if len(tr) < LINES[top] and mast[top] and habit != 'lead': o.append((cost * (1 + PRICE['line']), one(target), 'line', len(tr), target))
            if habit == 'rush': o = [p for p in o if p[2] in ('z', 'tier', 'wagon')] or [p for p in o if got is False and p[2] in ('sl', 'sw', 'domino', 'line') and False]
            if not o: return
            p = next((q for q in o if q[2] == 'tier'), None) or min(o, key=lambda q: q[0] / max(q[1], 1e-9))
            if p[0] > m: return
            m -= p[0]
            if p[2] == 'z': z0 += 1
            elif p[2] == 'wagon': tr[0].pop('nowagon')
            elif p[2] in ('sl', 'sw'): tr[0][p[2][1]] += 1
            elif p[2] == 'domino': tr[p[3]].update(p[4])
            elif p[2] == 'line': tr.append(dict(p[4]))
            else:
                top += 1; got = False; gate = 0; ups = [0, 0]; subs = [1, 1]; tr[0] = dict(t=top, l=1, w=1, nowagon=1); tiers.append(now); slots.clear(); line.clear()
            ev.append([now, 'buy', top, p[2], p[0], p[0] / old, inc() / old]); check()
    day = 1440.; idle = 0.
    while now < days * day:
        was, isopen = isopen, now % day < hours * 60; tod = now % day; step = (min(glance, 1) if top == 0 else min(glance, 2) if top == 1 else glance) if isopen else 10.
        if isopen: step = min(step, hours * 60 - tod) or 1.
        for s in sorted([s for s in slots if s[0] <= now + 1e-9], key=lambda s: s[0]):
            slots.remove(s); finish(s[1])
            if line: k = line.pop(0); z = max(s[0], now - 10); slots.append([z + k[1], k[0]]); jobs.append([z, z + k[1], k[0], top])
        if isopen:
            if not was: back.append([now, top, m / inc(), sum(1 for e in ev if e[1] == 'done' and e[0] > now - day + hours * 60 - 1)])   # coming back: money in minutes of income, researches finished
            leaving = hours < 24 and tod + step >= hours * 60 - 1e-6
            shop(); research(leaving); shop()
        if top and SLOTS[top] > len(slots): idle += step * (SLOTS[top] - len(slots)) / SLOTS[top]
        v = inc(); log_.append([now, v, m, top])
        if top == LAST and mast[top] and min(ups) == (CORE if habit == 'short' else len(UP)) and len(tr) == LINES[top] and all(x['t'] == top for x in tr): ev.append([now, 'end']); break
        if stop and top >= stop: break
        supply[top] += len(tr) * step * (1. if isopen else away((tod - hours * 60) / 60)) * ROLL
        m += v * (1. if isopen else away((tod - hours * 60) / 60)) * step; now += step
    return dict(ev=ev, log=log_, tiers=tiers, end=now, trains=tr, idle=idle, jobs=jobs, back=back, supply=supply)


def news(r, t, player='widget'):
    """Tier t of a run, for a player who sees the game only while it is open: longest open time without anything new, days that start with something finished, share of steps per size."""
    hours = PLAYERS[player][0]; T = r['tiers'] + [r['end']]; E = [e for e in r['ev'] if T[t] <= e[0] <= T[t + 1] and e[1] in ('buy', 'done', 'master')]
    def o(x): d, h = divmod(x, 1440); return d * hours * 60 + min(h, hours * 60)
    P = sorted({o(T[t]), o(T[t + 1])} | {o(e[0]) for e in E}); gap = max(b - a for a, b in zip(P, P[1:])) if len(P) > 1 else 0
    days = [d for d in range(int(T[t] // 1440) + 1, int(T[t + 1] // 1440) + 1)]; night = sum(any(e[1] == 'done' and (d - 1) * 1440 + hours * 60 <= e[0] <= d * 1440 + 1 for e in E) for d in days)
    return gap, night, len(days)


def show(r, n=''):
    T = r['tiers'] + [r['end']]; d = lambda x: f'{x / 60:.1f}h' if x < 1440 else f'{x / 1440:.1f}d'
    print(f'{n:10s}', 'tiers start', [d(x) for x in T[1:]], 'end income $%.3gM/min' % (r['log'][-1][1] / 1e6))
    for t in range(1, len(T) - 1):
        E = [e for e in r['ev'] if T[t] <= e[0] < T[t + 1] or (t == len(T) - 2 and e[0] == T[t + 1])]; ma = next((e[0] for e in E if e[1] == 'master'), None)
        L = [x for x in r['log'] if T[t] <= x[0] < T[t + 1]]; do = [e[0] for e in E if e[1] == 'buy' and e[3] in ('domino', 'line')]
        at = lambda q: next((x[1] for x in r['log'] if x[0] >= q), r['log'][-1][1])
        if ma is None: print('   T', t, 'never mastered', d(T[t + 1] - T[t])); continue
        print('   T', t, d(T[t + 1] - T[t]), 'mastered after', d(ma - T[t]), 'domino until', d(max(do, default=ma) - T[t]), 'income x%.1f to the mastery, x%.1f by the domino, x%.1f after' % (at(ma) / L[0][1], at(max(do, default=ma) + 1) / at(ma), L[-1][1] / at(max(do, default=ma) + 1)), 'domino prices (min of income)', [round(e[5]) for e in E if e[1] == 'buy' and e[3] in ('domino', 'line')])


if __name__ == '__main__':
    import time; c = time.time()
    for k, b in BUILDS.items():
        R = run('widget', b); R2 = run('always', b); L = R['log']; W = [next((x[1] for x in L if x[0] >= d * 1440), L[-1][1]) for d in (1, 3, 6, 10, 14, 17)]
        print(k, ['%.1f' % (x / 1440) for x in R['tiers'][2:] + [R['end']]], ['%.1f' % (x / 1440) for x in R2['tiers'][2:] + [R2['end']]], ['%.3g' % (w / 1e6) for w in W], 'finished tiers vs average', ['%.2f' % (values(b)[1][t] / FULL[t]) for t in range(1, 6)])
    for p in PLAYERS: show(run(p), p)
    print('longest open time without anything new (min), nights with a finished research:')
    for p in PLAYERS: R = run(p); print('  ', p, [(round(news(R, t, p)[0]), '%d of %d' % news(R, t, p)[1:]) for t in range(1, LAST + 1)])
    for p in ('widget', 'always'):
        for h in ('focus', 'spread', 'short', 'lead', 'rush'): R = run(p, habit=h, days=200); print('  ', p, h, ['%.1f' % (x / 1440) for x in R['tiers'][1:] + [R['end']]])
        for q in ([0] * 6,): R = run(p, queue=q); print('   no queue', ['%.1f' % (x / 1440) for x in R['tiers'][1:] + [R['end']]], [round(news(R, t, p)[0]) for t in range(1, 6)])
        print('%.1fs' % (time.time() - c))
