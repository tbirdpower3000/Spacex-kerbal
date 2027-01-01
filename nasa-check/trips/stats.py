"""Accuracy, precision and propagated error of the Moon trip autopilot's sums against NASA's GMAT, as starship-measure/MEASURES.md defines them.
    python3 stats.py <folder of the trips> <folder of the real sky> <folder for the page's files>
Writes one file for each part of the page, and results.json beside this script."""

import json
import math
import pathlib
import statistics
import sys

HERE = pathlib.Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent.parent / "starship-measure/src"))
from measures import error_of, mean, precision  # noqa: E402

KINDS = [  # file, name on the page, world, where the lowest point is
    ("Mun-out", "To the Mun", "Mun"),
    ("Mun-flyby", "Past the Mun and home", "Mun"),
    ("Mun-home", "Home from the Mun", "Mun"),
    ("Minmus-out", "To Minmus", "Minmus"),
    ("Minmus-home", "Home from Minmus", "Minmus"),
    ("Moon-out", "To the Moon", "Moon"),
    ("Moon-home", "Home from the Moon", "Moon"),
]
PULL = {"Mun": (3.5316e12, 6.5138398e10), "Minmus": (3.5316e12, 1.7658e9), "Moon": (3.986004418e14, 4.9028e12)}  # m3/s2: planet, moon
INPUTS = [("along", "Too fast by 0.02 m/s"), ("above", "Up or down by 0.02 m/s"), ("side", "Sideways by 0.02 m/s"), ("late", "0.1 s late")]
OWN = ("1e-11", "1e-13")  # GMAT's other step settings, to see how far it is from itself


def load(folder, name):
    flights = [json.loads(line) for line in open(folder / f"{name}.jsonl")]
    nasa = json.loads((folder / f"{name}.gmat.json").read_text())
    if len(flights) != len(nasa):
        raise ValueError(f"{name}: {len(flights)} flights, {len(nasa)} answers")
    return list(zip(flights, nasa))


def size(a):
    return math.hypot(*a)


def rms(x):
    return math.sqrt(mean([a * a for a in x]))


def judge(name, what, unit, errors, own, k):
    """all three measures for one thing. own: how far GMAT is from itself with other steps, which is how sure the reference is"""
    e, p, u = mean(errors) * k, precision(errors), rms(own) * k
    w = error_of(e, u_ref=u, s=p["s"] * k, n=p["n"])
    return dict(
        id=f"{name}: {what}", trip=name, what=what, unit=unit, n=p["n"], accuracy=e, precision=p["s"] * k, range95=p["mean_95"] * k, most=max(map(abs, errors)) * k,
        propagated=u, error_u=w["u"], times=w["times"], verdict="No difference we can tell from zero" if w["times"] <= 2 else "A real, tiny difference"
    )


def compare(folder, file, name):
    """the plans: lowest point, place where the worlds change, and the burn"""
    pairs = [(f, g) for f, g in load(folder, file) if f["kind"] == "plan"]
    other = [json.loads((folder / f"{file}.gmat-{a}.json").read_text()) for a in OWN]
    low = [f["low"] - g["low"] for f, g in pairs]
    burn = [size(f["burn"]) - size(g["found"]) for f, g in pairs]
    low_own = [max((o[i]["low"] - g["low"] for o in other), key=abs) for i, (_, g) in enumerate(pairs)]
    burn_own = [max((size(o[i]["found"]) - size(g["found"]) for o in other), key=abs) for i, (_, g) in enumerate(pairs)]
    rows = [judge(name, "Lowest point", "mm", low, low_own, 1e3), judge(name, "Size of the burn", "millionths of a m/s", burn, burn_own, 1e6)]
    dots = [dict(id=f"{name} {i}", trip=name, number=i, gap=abs(a) * 1e3, own=abs(b) * 1e3) for i, (a, b) in enumerate(zip(low, low_own))]
    return rows, dots


def spreads(folder, file, name):
    """a slightly wrong burn: what each input moves the lowest point by, the formula's total and the spread of random flights, in both programs"""
    by = {}
    for f, g in load(folder, file):
        by.setdefault(f["trip"], {}).setdefault(f["kind"], []).append((f["low"], g["low"]))
    shares = {k: [[(t[k + "+"][0][j] - t[k + "-"][0][j]) / 2 for t in by.values()] for j in (0, 1)] for k, _ in INPUTS}
    inputs = []
    for k, label in INPUTS:
        ours, nasa = shares[k]
        apart = max(abs(a - b) for a, b in zip(ours, nasa))
        inputs.append(dict(id=f"{name}: {label}", trip=name, input=label, ours=rms(ours) / 1e3, gmat=rms(nasa) / 1e3, apart=apart * 1e3))
    drawn = [i for i, t in by.items() if "random" in t]
    formula = [rms([math.sqrt(sum(shares[k][j][i] ** 2 for k, _ in INPUTS)) for i in drawn]) / 1e3 for j in (0, 1)]
    chance = [rms([statistics.stdev(x[j] for x in by[i]["random"]) for i in drawn]) / 1e3 for j in (0, 1)]
    most = max(abs(a - b) for i in drawn for a, b in by[i]["random"]) * 1e3
    off = 100 * (formula[0] / chance[0] - 1)
    total = dict(trip=name, formula_ours=formula[0], formula_gmat=formula[1], random_ours=chance[0], random_gmat=chance[1], flights=sum(len(by[i]["random"]) for i in drawn))
    total.update(off=off, apart=most, straight="Yes" if abs(off) <= 10 else "No, use the random flights")
    return inputs, total


def coast(s, mu, t):
    """a state carried t seconds on, in 8 steps of Runge and Kutta"""
    h = t / 8

    def fall(x):
        k = -mu / size(x[:3]) ** 3
        return [*x[3:], *(k * a for a in x[:3])]

    def plus(x, d, c):
        return [a + c * b for a, b in zip(x, d)]

    for _ in range(8):
        a = fall(s)
        b = fall(plus(s, a, h / 2))
        c = fall(plus(s, b, h / 2))
        d = fall(plus(s, c, h))
        s = [x + h / 6 * (p + 2 * q + 2 * r + w) for x, p, q, r, w in zip(s, a, b, c, d)]
    return s


def times(f):
    """s after the planned burn, and which world pulls, for every place written down"""
    t, out = f["coast"] - 100, []
    for leg in f["legs"]:
        for c in leg["cuts"]:
            t += c["dt"]
            out.append((t, leg["atMoon"]))
    return out


def growth(folder, file, name, world):
    """along one trip: how far 100 slightly wrong flights are from the plan at the same moment, in both programs, and the gap between the programs"""
    pairs = [(f, g) for f, g in load(folder, file) if f["trip"] == 0]
    plan = next(p for p in pairs if p[0]["kind"] == "plan")
    wrong = [p for p in pairs if p[0]["kind"] == "random"]
    clock, rows = times(plan[0]), []
    states = lambda p: ([c["s"] for leg in p[0]["legs"] for c in leg["cuts"]], [r[:6] for r in p[1]["rows"]])  # noqa: E731
    base, moved = states(plan), [(times(p[0]), *states(p)) for p in wrong]
    for i, (t, at_moon) in enumerate(clock):
        mu = PULL[world][at_moon]
        off = [rms([math.dist(coast(m[j + 1][i], mu, t - m[0][i][0])[:3], base[j][i][:3]) for m in moved]) for j in (0, 1)]
        # GMAT stops at its own lowest point, a hair before or after ours: carry it to the same moment
        rows.append(dict(id=f"{name} {i}", trip=name, hours=t / 3600, near="moon" if at_moon else "planet", ours=off[0], gmat=off[1], gap=math.dist(base[0][i][:3], base[1][i][:3])))
    return rows[:-1]  # at the very lowest point the two stop at slightly different times, which isn't a gap in the path


def sky(folder):
    """the real sky: what the autopilot leaves out"""
    flights, names, rows = json.loads((folder / "sky.json").read_text()), [], []
    names = list(dict.fromkeys(f["sky"] for f in flights))
    labels = dict(zip(names, ("Earth and Moon pull at once", "The Sun pulls too", "The Earth's bulge too")))
    for s in names:
        g = [f for f in flights if f["sky"] == s]
        off, change, extra = ([f["aside"] for f in g], [f["change"] for f in g], [f["gmat"] - f["plan"] for f in g])
        rows.append(dict(
            sky=labels[s], n=len(g), aside=mean(off), aside_s=precision(off)["s"], hits=sum(f["low"] < 0 for f in g), change=mean(change), change_s=precision(change)["s"],
            change_most=max(change), extra=mean(extra), extra_s=precision(extra)["s"], extra95=precision(extra)["mean_95"], plan=mean([f["plan"] for f in g]), found=sum(f["found"] for f in g)))
    dots = [dict(id=f"{labels[f['sky']]} {f['trip']}", sky=labels[f["sky"]], number=f["trip"], aside=f["aside"], change=f["change"], low=f["low"]) for f in flights]
    return rows, dots


def main(trips, real, out):
    trips, real, out = (pathlib.Path(p) for p in (trips, real, out))
    out.mkdir(exist_ok=True)
    o = dict(measures=[], dots=[], inputs=[], spread=[], growth=[])
    for file, name, world in KINDS:
        rows, dots = compare(trips, file, name)
        inputs, total = spreads(trips, file, name)
        for key, new in (("measures", rows), ("dots", dots), ("inputs", inputs), ("spread", [total]), ("growth", growth(trips, file, name, world))):
            o[key] += new
        print(name, {k: v if isinstance(v, str) else float(f"{v:.3g}") for k, v in total.items() if k != "trip"}, flush=True)
    o["sky"], o["skydots"] = sky(real)
    code = [dict(label=n, value=(HERE / n).read_text(), type="code", lang=lang) for n, lang in (("stats.py", "python"), ("fly.py", "python"), ("Cases.cs", "csharp"))]
    for name, rows in o.items():
        (out / f"{name}.json").write_text(json.dumps(dict(rows=rows, meta=code if name == "measures" else code[:1]), ensure_ascii=False, allow_nan=False))
    (HERE / "results.json").write_text(json.dumps({k: o[k] for k in ("measures", "spread", "inputs", "sky")}, indent=1, ensure_ascii=False, allow_nan=False) + "\n")


if __name__ == "__main__":
    main(*sys.argv[1:])
