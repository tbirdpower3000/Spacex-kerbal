"""Craft files store their own fuel amounts, so the normal craft would load Kerbin fuel. This writes real-Earth versions.
python earth_craft.py <in.craft> <out.craft>"""
import sys, pathlib, re
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[2]/"starship-mod/src")); import stats
def convert(txt):
    k, e = stats.table("kerbin"), stats.table("earth"); m = {}
    for p in k:
        if "prop" in k[p]:
            for a, b in zip(stats.units(k[p]["prop"]), stats.units(e[p]["prop"])): assert m.get(a, b) == b, (p, a); m[a] = b
    n = [0]
    def sub(g):
        a = int(float(g[2])); n[0] += 1; return g[1] + str(m[a]) if a in m else g[0]
    out = re.sub(r"(?m)^(\s*(?:amount|maxAmount) = )([\d.]+)\s*$", sub, txt); return out.replace("ship = Starship V3", "ship = Starship V3 Earth", 1), n[0]
if __name__ == "__main__":
    t, n = convert(open(sys.argv[1]).read()); open(sys.argv[2], "w", newline="\n").write(t); print(n, "fuel lines")
