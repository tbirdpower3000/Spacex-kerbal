"""python uncertainty.py: propagation of uncertainty. How sure can we be of what our simulators say, given how well we know what goes in?
1. Each input is moved up and down by its uncertainty (one standard deviation) and the simulator runs again;
   half the change is that input's share. 2. The shares are added as the root of the sum of squares.
3. A check: every input is drawn at random at once, many times, and the spread of the answers must agree.
Writes ../out/uncertainty.json. Run measure.py first. Needs numpy, Mono, node.
The input uncertainties are our own judgement, except those marked "readings". SpaceX publishes none.
The climb is run without the check for when to let the booster go, which comes after the last moment compared."""

import json
import math
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile
import numpy as np
from concurrent.futures import ThreadPoolExecutor

H = pathlib.Path(__file__).resolve().parent.parent
S = H.parent
sys.path[:0] = [str(H / "src"), str(S / "starship-sim/src")]
import simtrace
import measure_data as M

MARK = (30, 60, 90, 120)
RUNS = 400
rng = np.random.default_rng(16)
res = json.load(open(H / "out/results.json"))
U = res["real"]["reading_error"]
# ---- 1. the climb: the autopilot's own simulator on the real Earth, loaded like Flight 16. name: (best value, uncertainty, why)
CLIMB = dict(
    thrust=("Engine push", 1, 0.03, "3 %"),
    isp=("Engine efficiency", 1, 0.01, "1 %"),
    drag=("Air drag", 1, 0.25, "25 %"),
    booster=("Booster empty mass", 275, 25, "25 t"),
    ship=("Ship empty mass", 100, 15, "15 t"),
    bfuel=("Booster fuel", 3650, 55, "55 t"),
    sfuel=("Ship fuel", 1600, 24, "24 t"),
    cargo=("Cargo", 44, 10, "10 t"),
)


def climbs(cases, orbit=False, marks=MARK):
    """each case: dict of the inputs above -> speed (km/h) and altitude (km) at marks.
    orbit: fly on to orbit and give the ship fuel left (t), or -1 if it never gets there"""
    T = pathlib.Path(tempfile.mkdtemp())
    one = simtrace.once
    keep = pathlib.Path.read_text

    def patched(self, *a, **k):  # the numbers inside Launch() become settings; only the temporary copy changes
        s = keep(self, *a, **k)
        if self.name != "Sim.cs":
            return s
        s = one(
            s,
            "new Booster { dry = 275, f1Sl = 2451.7, f1Vac = 2576.8, ispSl = 333, ispVac = 350 } : new Booster(); "
            "double la = Lat(earth), ship = (earth ? 100 : 180) + cargo, fuel = earth ? 1600 : 450, prop = earth ? 3650 : 1500,",
            "new Booster { dry = X[3], f1Sl = 2451.7 * X[0], f1Vac = 2576.8 * X[0], ispSl = 333 * X[1], ispVac = 350 * X[1] } : new Booster(); "
            "double la = Lat(earth), ship = (earth ? X[4] : 180) + cargo, fuel = earth ? X[6] : 450, prop = earth ? X[5] : 1500,",
        )
        if not orbit:
            s = one(s, "for (; t < 1500; t += dt)", "for (; t < 130; t += dt)")
        s = one(s, "g.Accel(r, v, m, on ? 45 : 40, out q) + nose", "g.Accel(r, v, m, (on ? 45 : 40) * X[2], out q) + nose")
        s = one(
            s,
            "static int calcBad;",
            "static double[] X = Array.ConvertAll(Environment.GetEnvironmentVariable(\"INPUTS\").Split(','), "
            "z => double.Parse(z, System.Globalization.CultureInfo.InvariantCulture));\n    static int calcBad;",
        )
        return (
            s if orbit else one(s, "if (on && t > check &&", "if (on && t > 1e9 &&")
        )  # separation comes after the last moment we look at, and looking for it is what takes the time

    pathlib.Path.read_text = patched
    try:
        exe = simtrace.build(T)
    finally:
        pathlib.Path.read_text = keep

    def fly(i):
        c = cases[i]
        f = T / f"{i}.csv"
        said = subprocess.run(
            ["mono", str(exe), "trace", str(f), "launch", "earth", str(c["cargo"])],
            env={**os.environ, "INPUTS": ",".join(repr(float(c[k])) for k in ("thrust", "isp", "drag", "booster", "ship", "bfuel", "sfuel"))},
            capture_output=True,
            check=True,
            text=True,
        ).stdout
        if orbit:
            f.unlink()
            return [float(said.split(" t of ship fuel left")[0].split()[-1]) if "; Orbit at" in said and "NOT IN ORBIT" not in said else -1.0]
        d = np.array([[float(x) for x in l.split(",")[:3]] for l in open(f).read().splitlines()[1:] if l.count(",") >= 5 and float(l.split(",")[0]) < 130])
        f.unlink()
        return [*(np.interp(marks, d[:, 0], d[:, 2]) * 3.6), *(np.interp(marks, d[:, 0], d[:, 1]) / 1e3)]

    with ThreadPoolExecutor(os.cpu_count()) as p:
        r = np.array(list(p.map(fly, range(len(cases)))))
    shutil.rmtree(T)
    return r


# ---- 2. coming home: the heat page's fall, on Flight 12, which it was not fitted to
def falls(cases):
    js = f"require({json.dumps(str(S/'starship-heat/heat.js'))});"
    js += "const C=JSON.parse(require('fs').readFileSync(0));const M=[300,600,900];"
    js += "const at=(f,m,y)=>{const i=f.t.findIndex(t=>t>=m-40);return i<0?0:y[i]};"
    js += "console.log(JSON.stringify(C.map(c=>{const f=Heat.fly({...Heat.BASE,...c});"
    js += "return M.map(m=>at(f,m,f.V)*3.6).concat(M.map(m=>at(f,m,f.h)/1e3))})))"
    return np.array(json.loads(subprocess.run(["node", "-e", js], input=json.dumps(cases), capture_output=True, text=True, check=True).stdout))


def study(inputs, run, n):
    best = {k: v[1] for k, v in inputs.items()}
    C = [best]
    for k, v in inputs.items():
        C += [{**best, k: v[1] + v[2]}, {**best, k: v[1] - v[2]}]
    C += [{k: v[1] + v[2] * rng.standard_normal() for k, v in inputs.items()} for _ in range(n)]
    R = run(C)
    m = 1 + 2 * len(inputs)
    share = (R[1:m:2] - R[2:m:2]) / 2
    return R[0], share, np.sqrt((share**2).sum(0)), R[m:].std(0, ddof=1) if n > 1 else None


if __name__ == "__main__":
    out = {}
    b, share, rss, mc = study(CLIMB, climbs, RUNS)
    P = []
    real = {t: (float(np.interp(t, *M.speed(16))), float(np.interp(t, *M.height(16)))) for t in MARK}
    for j, (what, unit, q) in enumerate((("Speed", "km/h", "speed_kmh"), ("Altitude", "km", "alt_km"))):
        for i, t in enumerate(MARK):
            c = 4 * j + i
            r, u = real[t][j], U[str(t)][q]
            e = b[c] - r
            s = math.hypot(rss[c], u)
            P.append(
                dict(
                    id=f"{'vh'[j]}-{t}",
                    what=what,
                    unit=unit,
                    t=t,
                    real=round(r, 2),
                    real_pm=u,
                    ours=round(b[c], 2),
                    ours_pm=round(rss[c], 2),
                    random_pm=round(mc[c], 2),
                    error=round(e, 2),
                    error_pm=round(s, 2),
                    error_pct=round(100 * e / r, 1),
                    error_pct_pm=round(100 * math.hypot(rss[c] / r, b[c] * u / r**2), 1),
                    times=round(abs(e) / s, 1),
                )
            )
    out["climb"] = P
    out["climb_shares"] = [
        dict(
            id=k,
            what=v[0],
            best=v[1],
            pm=v[3],
            speed=round(share[i][3], 1),
            alt=round(share[i][7], 2),
            part_pct=round(100 * (share[i][3] / rss[3]) ** 2),
            part_alt_pct=round(100 * (share[i][7] / rss[7]) ** 2),
        )
        for i, (k, v) in enumerate(CLIMB.items())
    ]
    a = M.start_angles(12)
    s0 = res["entry"]["12"]["start"]
    vv, hh, ang, sd = M.start(12)
    print("start angle by window", np.round(a, 3), "sd", round(sd, 3))
    ENTRY = dict(
        angle=("Start angle", ang, max(sd, 0.02), f"{max(sd, .02):.2f} degrees"),
        speed=("Start speed", vv, 3, "11 km/h, readings"),
        h0=("Start altitude", hh, 100, "0.1 km, readings"),
        mass=("Ship mass and air density", 140, 14, "10 %"),
        tilt=("Belly tilt (lift)", 60, 1, "1 degree"),
    )
    b, share, rss, mc = study(ENTRY, falls, 2000)
    Q = []
    rv, rh = M.fall(12)
    for j, (what, unit) in enumerate((("Speed", "km/h"), ("Altitude", "km"))):
        for i, t in enumerate((300, 600, 900)):
            c = 3 * j + i
            r = float(np.interp(t, *(rv, rh)[j]))
            e = b[c] - r
            Q.append(
                dict(
                    id=f"{'vh'[j]}-{t}",
                    what=what,
                    unit=unit,
                    t=t,
                    real=round(r, 2),
                    ours=round(b[c], 2),
                    ours_pm=round(rss[c], 2),
                    random_pm=round(mc[c], 2),
                    error=round(e, 2),
                    times=round(abs(e) / rss[c], 1),
                )
            )
    out["entry"] = Q
    out["entry_shares"] = [
        dict(id=k, what=v[0], pm=v[3], speed=round(share[i][2], 1), alt=round(share[i][5], 2), part_pct=round(100 * (share[i][2] / rss[2]) ** 2))
        for i, (k, v) in enumerate(ENTRY.items())
    ]
    out["runs"] = dict(climb=RUNS, entry=2000)
    json.dump(out, open(H / "out/uncertainty.json", "w"), indent=1)
    for k, v in out.items():
        print(k)
        [print("  ", x) for x in (v if isinstance(v, list) else [v])]
