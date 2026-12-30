"""Turns the playtest bot's logs in this folder into the CSV files behind the charts. Run: python parse.py"""
import csv, glob, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
UNIT = {'': 1, 'K': 1e3, 'M': 1e6, 'B': 1e9, 'T': 1e12}
NAMES = ['Freight Baron', 'City Lines', 'Grand Tour', 'Valley Builder', 'Freight + Valley', 'City + Tour', 'Tour + Valley']
BY_FILE = {n.replace(' ', ''): n for n in NAMES}
PLAYERS = {'Widget': 'Widget worker', 'Casual': 'Casual', 'Engaged': 'Engaged'}

def num(t): return float(t.replace(',', '.'))
def money(t):
    m = re.match(r'\$?([\d.,]+)([KMBT]?)$', t)
    return float(m[1].replace(',', '')) * UNIT[m[2]]

def nice(i): return i.replace('_', ' ').title()

def read(path, player, build, runs, snaps, marks, spend):
    text = open(path, encoding='utf-8-sig').read()
    key = {'player': player, 'build': build}
    row = dict(key)
    head = re.search(r'Open ([\d.,]+)h/day, check-in every ([\d.,]+) min, (\d+) days.*?Check-ins (\d+) .*?idle (\d+)%', text)
    row.update(open_per_day=num(head[1]), minutes_between=num(head[2]), days=int(head[3]), check_ins=int(head[4]), research_idle_pct=int(head[5]))
    tier = {int(a): num(b) for a, b in re.findall(r'^- Tier (\d): (-?[\d.,]+)h', text, re.M)}
    for i in range(5): row[f'tier{i}_hours'] = tier.get(i, '')
    events = [(num(a), num(b), w.strip()) for a, b, w in re.findall(r'^-\s+([\d.,]+)h /\s+([\d.,]+)h  (.*)$', text, re.M)]
    want = [('Tier 1 train', 'First Tier 1 train'), ('Tier 2 train', 'First Tier 2 train'), ('Tier 3 train', 'First Tier 3 train'), ('Town level 4', 'Pine Valley Welfare 4'),
            ('Electrification', 'Researched Electrification'), ('Tier 4 train', 'First Tier 4 train'), ('Last contract', 'Contract done: golden_spike')]
    for label, start in want:
        hit = next((e for e in events if e[2].startswith(start)), None)
        if hit: marks.append(dict(key, milestone=label, clock_hours=hit[1], game_hours=hit[0], detail=hit[2].split(': ')[-1] if 'train' in label else ''))
        row[label.lower().replace(' ', '_') + '_clock'] = hit[1] if hit else ''
    last = None
    for h, rest in re.findall(r'^- \*\*(\d+)h\*\* (.*)$', text, re.M):
        m = re.search(r': (\$[\d.,]+[KMBT]?) \(\+(\$[\d.,]+[KMBT]?)/min\), lifetime (\$[\d.,]+[KMBT]?), Manager Lv\.(\d+), Welfare (\d+), lines (\d+)/(\d+) on (\d+) routes \[(.*?)\], steel (\d+) gears (\d+)', rest)
        if not m: raise SystemExit(f'cannot read {path} {h}h')
        last = dict(key, game_hours=int(h), money=money(m[1]), income_per_min=money(m[2]), lifetime=money(m[3]), manager_level=int(m[4]), town_level=int(m[5]),
                    lines=int(m[6]), steel=int(m[10]), gears=int(m[11]), waiting_for=(re.search(r'next: (.*)$', rest) or ['', ''])[1])
        fleet = m[9]; snaps.append(last)
    count = {}
    for loco in re.findall(r'(\w+?)L\d+\+\d+w', fleet): count[loco] = count.get(loco, 0) + 1
    row.update(final_income_per_min=last['income_per_min'], final_game_hours=last['game_hours'], manager_level=last['manager_level'], steel_left=last['steel'], gears_left=last['gears'],
               trains=', '.join(f'{n} {nice(k)}' for k, n in sorted(count.items(), key=lambda x: -x[1])))
    runs.append(row)
    for what, amount in re.findall(r'^- (\w+): \$([\d.]+)$', text.split('## Spending')[1], re.M): spend.append(dict(key, category=what, amount=float(amount.replace('.', ''))))

def write(name, rows):
    with open(os.path.join(HERE, name), 'w', newline='', encoding='utf-8') as f:
        w = csv.DictWriter(f, list(rows[0])); w.writeheader(); w.writerows(rows)
    print(name, len(rows))

runs, snaps, marks, spend = [], [], [], []
for p in PLAYERS:
    for f, b in BY_FILE.items():
        path = os.path.join(HERE, f'{p}_{f}.md')
        if os.path.exists(path): read(path, PLAYERS[p], b, runs, snaps, marks, spend)
write('runs.csv', runs); write('income.csv', snaps); write('milestones.csv', marks); write('spending.csv', spend)

# The same bot (Widget worker) before the tuning and after it, compared at the same game hour.
now = {r['build']: r for r in runs if r['player'] == PLAYERS['Widget']}
old_runs, old_snaps = [], []
for f, b in BY_FILE.items():
    path = os.path.join(HERE, 'before', f'{f}.md')
    if os.path.exists(path): read(path, PLAYERS['Widget'], b, old_runs, old_snaps, [], [])
rows = []
for r in old_runs:
    at = lambda s, x: next((y['income_per_min'] for y in s if y['build'] == r['build'] and y['player'] == PLAYERS['Widget'] and y['game_hours'] == x), '')
    if r['build'] in now: rows.append({'build': r['build'], 'tier3_before': r['tier3_hours'], 'tier3_after': now[r['build']]['tier3_hours'], 'income53h_before': at(old_snaps, 53), 'income53h_after': at(snaps, 53)})
write('before_after.csv', rows)
