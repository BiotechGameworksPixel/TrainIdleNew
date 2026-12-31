"""Timings for a 3-hour demo, on top of the plan, in a copy only: python demo.py <folder of the copy>

Sarp, 2026-12-31: "like 3 hrs worth of content ... the player figuring stuff out ... finishing at the peak". Goal: Steel Duke after
about 1 h 10, the build's own Tier 2 locomotive running after about 2 h 30, Diesel Engines as the teaser for the full game.
"""
import glob, re, sys
to = sys.argv[1].replace('\\', '/').rstrip('/')
if to.endswith('UnityGamefiles/TrainIdle') or to in ('', '.'): sys.exit('only for a copy, not for the game')
D = to + '/Assets/_Project/Data/'
CHANGE = {  # slot: (share of the money, share of the time)
    **{s: (.8, .65) for s in ('iron_comet', 'iron_ox', 'iron_terrier', 'iron_coach', 'iron_hopper', 'iron_parlor', 'iron_highcap', 'iron_fullback', 'padded_van', 'water_tanker', 'night_sleeper')},
    'steel_duke': (.4, .7), 'rail_telegraph': (1, .7),
    'steel_arrow': (.7, .85), 'steel_sprinter': (.7, .85), 'steel_flatbed': (.5, .5), 'steel_titan': (.45, .6),
    'steel_terrier': (.5, .55), 'steel_grandee': (.4, .45), 'steel_pacer': (.5, .55),
    'steel_commuter': (.5, .6), 'steel_boxcar': (.5, .6), 'dining_car': (.5, .6),
}
BUILD = {'SteelDuke': .55, 'SteelArrow': .8, 'SteelSprinter': .8, 'SteelTitan': .45, 'SteelTerrier': .5, 'SteelGrandee': .45, 'SteelPacer': .5}
SECTORS = .5


def edit(path, change):
    t = open(path, encoding='utf-8', newline='').read()
    new = change(t)
    open(path, 'w', encoding='utf-8', newline='').write(new)
    return new != t


done = set()
for f in glob.glob(D + 'TechTrees/Tech_*.asset'):
    def slots(t):
        for sid, (money, time) in CHANGE.items():
            m = re.search(rf'\n  - id: {sid}\r?\n.*?(?=\n  - id: |\Z)', t, re.S)
            if not m: continue
            b = re.sub(r'(\n    moneyCost: )(\S+)', lambda x: f'{x[1]}{round(float(x[2]) * money)}', m[0], count=1)
            b = re.sub(r'(\n    researchSeconds: )(\S+)', lambda x: f'{x[1]}{round(float(x[2]) * time)}', b, count=1)
            t = t.replace(m[0], b); done.add(sid)
        return t
    edit(f, slots)
assert done == set(CHANGE), set(CHANGE) - done
for n, k in BUILD.items():
    assert edit(D + f'Locomotives/Loco_{n}.asset', lambda t: re.sub(r'(\n  craftMoney: )(\S+)', lambda x: f'{x[1]}{round(float(x[2]) * k)}', t, count=1)), n
assert edit(D + 'GameBalance.asset', lambda t: re.sub(r'(\n  sectorPrices:\r?\n)((?:  - \S+\r?\n)+)', lambda x: x[1] + re.sub(r'- (\S+)', lambda y: f'- {round(float(y[1]) * SECTORS)}', x[2]), t)), 'sectors'
print('demo timings in', to)
