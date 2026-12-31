"""Steel and gears a build's own models cost to research, by path (from the prepared change set, not from the game)."""
import re, os, sys
sys.dont_write_bytecode = True
os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../../..'))
A = 'docs/plans/tiers_0_to_2/apply.py'
src = open(A, encoding='utf-8').read().split('\n# ---------------------------------------------------------------- check, compile, write')[0]
g = {'__file__': os.path.abspath(A), '__name__': 'x'}
exec(compile(src, A, 'exec'), g)


def totals():
    out = {}
    for path, tiers in g['PATHS'].items():
        out[path] = []
        for t in tiers:
            n = [0, 0]
            for m in t:
                b = g['slot'](m)[1].split('\n    upgrades:')[0]
                for k, r in enumerate((g['STEEL'], g['GEARS'])):
                    x = re.search(re.escape(r) + r'\n\s+amount: (\d+)', b)
                    n[k] += int(x[1]) if x else 0
            out[path].append(n)
    return out


if __name__ == '__main__': print(totals())
