"""The planned research tree: which column has how many subtiers in which tier, and what they are connected to. Names of models that exist stay; 'new' needs a picture."""
TIERS = range(1, 6)
# column: build, {tier: (subtiers, model of step I)}
LOCO = {
    'Standard': ('', {1: (3, 'Iron Mare'), 2: (2, 'Steel Duke'), 3: (2, 'Diesel Workhorse'), 4: (2, 'new'), 5: (2, 'new')}),
    'Express': ('city', {1: (1, 'Iron Comet'), 2: (4, 'Steel Arrow'), 4: (2, 'Electric Express'), 5: (3, 'new')}),
    'Rapid Transit': ('city', {2: (2, 'Steel Sprinter'), 4: (3, 'Metro Sprinter'), 5: (3, 'new')}),
    'Heavy Hauler': ('freight', {1: (1, 'Iron Ox'), 2: (3, 'Steel Titan'), 3: (4, 'Diesel Mule'), 5: (4, 'Electric Freighter')}),
    'Self Sustaining': ('valley', {3: (3, 'Eco Shunter'), 4: (2, 'Solar Runner'), 5: (3, 'new')}),
    'Shortstack': ('valley', {1: (1, 'Iron Terrier'), 3: (2, 'Steel Terrier'), 4: (4, 'Electric Terrier'), 5: (2, 'new')}),
    'Long Runner': ('tour', {3: (3, 'Diesel Ranger'), 4: (3, 'Electric Voyager'), 5: (3, 'new')}),
    'Fullride': ('tour', {3: (2, 'Diesel Grandee'), 4: (2, 'Electric Grandee'), 5: (5, 'new')})}
WAGON = {
    'Coach': ('', {1: 3, 2: 2, 3: 2, 4: 2, 5: 2}), 'Boxcar': ('', {1: 3, 2: 2, 3: 2, 4: 2, 5: 2}),
    'Max Capacity': ('city', {1: 1, 2: 4, 4: 3, 5: 3}),
    'Flatbed': ('freight', {1: 1, 2: 3, 3: 2, 5: 4}), 'Fullback': ('freight', {1: 1, 2: 2, 3: 4, 5: 2}), 'Versatile': ('freight', {1: 1, 3: 2, 5: 3}),
    'Tanker': ('valley', {1: 1, 3: 2, 4: 2, 5: 2}), 'Vault': ('valley', {3: 3, 4: 1, 5: 3}), 'Careful Van': ('valley', {1: 1, 3: 2, 4: 4, 5: 2}),
    'Sleeper': ('tour', {1: 1, 3: 3, 4: 2, 5: 2}), 'Dining': ('tour', {3: 1, 4: 3, 5: 2}), 'Tourist': ('tour', {1: 1, 3: 2, 4: 2, 5: 3}), 'Luxury': ('tour', {1: 1, 3: 2, 4: 1, 5: 5})}
# connections across columns: (tier, column, step) needs (tier, column, step). A column's own steps follow each other.
LINKS = [((2, 'Rapid Transit', 1), (2, 'Express', 2)), ((3, 'Shortstack', 1), (3, 'Self Sustaining', 1)), ((3, 'Fullride', 1), (3, 'Long Runner', 2)), ((4, 'Rapid Transit', 1), (4, 'Express', 1)),
         ((4, 'Self Sustaining', 1), (4, 'Shortstack', 2)), ((4, 'Fullride', 1), (4, 'Long Runner', 1)), ((5, 'Express', 2), (5, 'Rapid Transit', 1)), ((5, 'Shortstack', 1), (5, 'Self Sustaining', 2)), ((5, 'Long Runner', 2), (5, 'Fullride', 2)),
         ((1, 'Express', 1), (1, 'Standard', 1)), ((1, 'Heavy Hauler', 1), (1, 'Standard', 2)), ((1, 'Shortstack', 1), (1, 'Standard', 3))]
# a locomotive step that waits for a wagon step of its build
CROSS = [((2, 'Heavy Hauler', 3), 'Flatbed II'), ((2, 'Express', 4), 'Max Capacity III'), ((3, 'Heavy Hauler', 2), 'Fullback I'), ((3, 'Self Sustaining', 3), 'Vault II'), ((4, 'Shortstack', 3), 'Careful Van II'), ((4, 'Long Runner', 2), 'Dining I'), ((5, 'Fullride', 3), 'Luxury II'), ((5, 'Heavy Hauler', 4), 'Flatbed III')]


def check(OPEN, BUILDS):
    for cols in (LOCO, WAGON):
        for c, (b, T) in cols.items():
            assert all(not b or t == 1 or b in OPEN[t] for t in T), c
        for b, v in BUILDS.items():                                # the longest column of a build is the one the number model counts
            for t in range(2, 6):
                n = [T[t][0] if cols is LOCO else T[t] for c, (k, T) in cols.items() if k == (b if b in OPEN[t] else '') and t in T]
                assert max(n) == v['nsub'][t], (b, t, n, v['nsub'][t])
    has = lambda p: p[0] in LOCO[p[1]][1] and p[2] <= LOCO[p[1]][1][p[0]][0]
    assert all(has(a) and has(b) for a, b in LINKS) and all(has(a) and WAGON[w.rsplit(' ', 1)[0]][1].get(a[0], 0) >= len(w.rsplit(' ', 1)[1].replace('IV', 'IIII')) for a, w in CROSS)


if __name__ == '__main__':
    import model as M
    check(M.OPEN, M.BUILDS); print('ok. steps', [sum(T[t][0] for b, T in LOCO.values() if t in T) for t in TIERS], [sum(T.get(t, 0) for b, T in WAGON.values()) for t in TIERS], 'new pictures', sum(v[1] == 'new' for b, T in LOCO.values() for v in T.values()))
