"""Flies the automatic Moon landing with V4's lander in our simulator, not in the game.   python landsim4.py [flights per case]   (needs Mono; 100 flights a case take about a minute)
It is starship-moon/src/LandSim.cs with V4's size, weights and engines put in; the guidance itself is the same. Writes ../landsim4.json."""
import json, os, re, subprocess, sys, tempfile
import moon4; from moon4 import *
from math import radians, sin
SRC = os.path.join(ROOT, "starship-moon", "src"); N = sys.argv[1] if len(sys.argv) > 1 else "100"; G0 = 9.80665; LONG = 70; FEET = 33; ARM = FEET + GROUND - 2      # m: length, soles to centre of mass (checkmoon4.py), engines to centre of mass
def one(t, a, b, n=1): assert t.count(a) == n, (a, t.count(a)); return t.replace(a, b)
def engines(w): t = stats.TUNE[w]; s, v = t["sl"], t["vac"]; a = 3 * s["sl"] * s["isp"][0] / s["isp"][1]; b = VAC_N * v["vac"]; return a, b, (a + b) / (a / s["isp"][0] + b / v["isp"][0])
CASES = (("Mun", "kerbin", 0, .2, .6), ("Minmus", "kerbin", 0, .2, .6), ("Moon", "earth", 0, .14, .3), ("Moon", "earth", 200, .14, .25))      # world, figures, t of cargo, share of the tank left in low orbit there (moontrip.js)
def source(world, w, cargo, lo, hi):
    a, b, isp = engines(w); dry, tank = moon4.dry(w) + cargo, stats.TUNE[w]["ship_prop"]; t = open(os.path.join(SRC, "LandSim.cs")).read(); i = t.index(f'name = "{world}"'); j = t.index("orbitLow", i); q = t[i:j]
    q, n = re.subn(r"dry = [^,]+, tank = [^,]+, raptors = [^,]+,", f"dry = {dry:.1f}, tank = {tank}, raptors = {a + b:.1f},", q); assert n == 1; q, n = re.subn(r"exhaust = \d+ \* G0", f"exhaust = {isp:.1f} * G0", q); assert n == 1; t = t[:i] + q + t[j:]
    t = one(t, "52 * 52", f"{LONG} * {LONG}", t.count("52 * 52")); t = one(t, "feet = 26", f"feet = {FEET}", t.count("feet = 26")); t = one(t, "c.push * .5 * .259 * 20", f"c.push * {a / (a + b):.3f} * {sin(radians(GIMBAL)):.4f} * {ARM:.1f}")
    return one(t, 'Between(r, w.name == "Moon" ? .25 : .23, w.name == "Moon" ? .4 : .7)', f"Between(r, {lo}, {hi})")
def main():
    d = tempfile.mkdtemp(); runs = []
    for i, c in enumerate(CASES):
        f = os.path.join(d, f"{i}.cs"); open(f, "w").write(source(*c)); subprocess.run(["mcs", "-out:" + f[:-2] + "exe", *[os.path.join(SRC, s) for s in ("Descent.cs", "Meter.cs", "Ascent.cs", "Planner.cs", "Redirect.cs") if os.path.exists(os.path.join(SRC, s))], f], check=True)
        runs.append((c, subprocess.Popen(["mono", f[:-2] + "exe", N, c[0]], stdout=subprocess.PIPE, text=True)))
    out, bad = [], 0
    for c, p in runs:
        say = p.communicate()[0]; bad += p.returncode; print(f"--- {c[0]}, {c[2]} t cargo"); print(say); g = lambda r, s: [int(x) for x in re.findall(r, s)[-1]]
        landed, flown, refused = g(r": (\d+) of (\d+) landed, (\d+) refused", say); back, dry, lost = g(r"aborts: (\d+) back in orbit, (\d+) ran dry, (\d+) lost", say); out.append(dict(world=c[0], cargo_t=c[2], landed=landed, flown=flown - refused, refused=refused, aborts_back=back, aborts_ran_dry=dry, aborts_lost=lost))
    json.dump(dict(note="Our simulator, not KSP. Guidance as in starship-moon/src.", cases=out), open(os.path.join(HERE, "..", "landsim4.json"), "w"), indent=1); print(json.dumps(out)); sys.exit(1 if bad else 0)
if __name__ == "__main__": main()
