"""Tests the ideas of the fun research (2027-01-01) against the plan: how long nothing new happens, and how many income jumps are big enough to feel. python fun.py"""
import model as M
from model import BUILDS
KEEP = dict(TECH=M.TECH, ORDER=M.ORDER, FUN=dict(M.FUN), MIX=dict(M.MIX))
SIX = dict(TECH=[1.06, 1.10, 1.142], ORDER=[0, 0, 1, 1, 2, 2], techs=6)          # three upgrades each for locomotives and wagons, same total
FOUR = dict(TECH=[1.12, 1.19], ORDER=[0, 0, 1, 1], techs=4)                       # two each, same total
IDEAS = {
    'plan': {},
    'six bigger upgrades': SIX,
    'four bigger upgrades': FOUR,
    'road in 3 parts': dict(FUN=dict(stages=3, stage=1.0)),
    'road in 3 parts, +8% each': dict(FUN=dict(stages=3, stage=1.08)),
    'fleet goals +15% +15%': dict(FUN=dict(set1=1.15, set3=1.15)),
    'fleet goals +20% +20%': dict(FUN=dict(set1=1.20, set3=1.20)),
    'all three': dict(SIX, FUN=dict(set1=1.15, set3=1.10, stages=3, stage=1.10)),
    'all three, fleet goals +20%': dict(SIX, FUN=dict(set1=1.20, set3=1.20, stages=3, stage=1.10)),
    'all three, eight upgrades': dict(FUN=dict(set1=1.15, set3=1.10, stages=3, stage=1.10)),
}


def setup(idea):
    """Put an idea into the model and work out the prices that belong to it."""
    M.TECH, M.ORDER = idea.get('TECH', KEEP['TECH']), idea.get('ORDER', KEEP['ORDER'])
    M.FUN.clear(); M.FUN.update(KEEP['FUN']); M.FUN.update(idea.get('FUN', {}))
    n = idea.get('techs', 8); M.MIX.update(KEEP['MIX']); M.MIX['techsec'] = KEEP['MIX']['techsec'] * 8 / n; M.MIX['tech'] = KEEP['MIX']['tech']
    M.L_, M.W_, M.lt_, M.full_ = M.table(M.AVERAGE); F = M.FUN
    M.FLEET[:] = [M.L0] + [M.L0 * M.L_[3 * t] * M.W_[3 * t] * M.full_ ** 2 * M.PLAN[t] * (F['set1'] * F['set3']) ** t * F['stage'] ** ((F['stages'] - 1) * t) for t in range(1, 5)]
    M.P1[:] = [0] + [M.MIX['p1'][t] * M.DUR[t] * M.FLEET[t - 1] for t in range(1, 5)]
    return n


def news(r):
    """Per tier: length, longest wait without anything new, share of it, longest wait without income rising 10% at once, jumps of 20% or more, jumps under 5%."""
    T = r['tiers'] + [r['end']]; out = []
    for t in range(1, 5):
        a, b = T[t], T[t + 1]
        ts = sorted({a, b} | {e[0] for e in r['ev'] if a <= e[0] <= b and (e[1] in ('ready', 'tech', 'mk', 'part', 'gate') or (e[1] == 'buy' and e[2] == 'w'))})
        L = [x for x in r['log'] if a <= x[0] <= b]; J = [(q[0], q[1] / p[1] - 1) for p, q in zip(L, L[1:]) if q[1] > p[1] * 1.0001]
        big = [a] + [x for x, j in J if j >= .1] + [b]; gap = lambda x: max(q - p for p, q in zip(x, x[1:]))
        out.append([b - a, gap(ts), gap(ts) / (b - a), gap(big), sum(j >= .2 for _, j in J), sum(j < .05 for _, j in J), len(J)])
    return out


if __name__ == '__main__':
    for name, idea in IDEAS.items():
        n = setup(idea); g = M.tune(techs=n); r = M.run(gates=g, techs=n); N = news(r)
        print(f"{name:28s} tiers {[round(x / 60, 1) for x in r['tiers'][1:]]} end {r['end'] / 60:.1f} | nothing new {[round(x[1]) for x in N]} | no +10% {[round(x[3]) for x in N]} | >=20% {[x[4] for x in N]} | <5% {[f'{x[5]}/{x[6]}' for x in N]}", end='')
        R = M.rise(r); print(' | climb %', [round(100 * (p[2] - p[1]) / (p[3] - p[0])) for p, _ in R])
        v = {b: M.run(gates=g, techs=n, build=d) for b, d in BUILDS.items()}; w = M.run(gates=g, techs=n, habit='ahead')
        print('      builds T4 at', {b: round(x['tiers'][4] / 60, 1) if len(x['tiers']) > 4 else None for b, x in v.items()}, 'saves for the next tier first', [round(x / 60, 1) for x in w['tiers'][1:]], 'worst wait over builds', [round(max(news(x)[t][1] for x in v.values())) for t in range(4)])
    print('\nDoes the order of buying matter? Hours until Tier 4, best line first or weakest line first')
    setup({}); g = M.tune()
    for name, sp in {'equal lines': [1] * 5, 'best line earns 1.5x the weakest': [1.2, 1.1, 1, .9, .8], '3x': [1.5, 1.25, 1, .75, .5], '5.7x': [1.7, 1.35, 1, .65, .3]}.items():
        a, b = (M.run(gates=g, habit=h, route=lambda i, n, sp=sp: sp[i])['tiers'] for h in ('train', 'weakest'))
        print(f'  {name:34s} {a[4] / 60:.1f} / {b[4] / 60:.1f}   Tier 3: {a[3] / 60:.1f} / {b[3] / 60:.1f}')
