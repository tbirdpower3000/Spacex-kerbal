"""How accurate and how precise our Starship is, against the real flights.   python measure.py   ->  ../out/results.json, ../out/results.txt
Accuracy: how far off we are on average (bias), and the typical miss (rms). Precision: how much repeats differ from each other (standard deviation, n-1).
Needs numpy, node (heat page) and Mono (autopilot simulator). Real flights: webcast readings by Flight Replay (MIT, Erik Hill), not SpaceX data."""

import csv
import json
import math
import pathlib
import subprocess
import sys
import numpy as np

H = pathlib.Path(__file__).resolve().parent.parent
S = H.parent
sys.path[:0] = [str(H / "src"), str(S / "starship-sim/src")]
import simtrace

REAL = (12, 13, 14, 15, 16)  # the V3 flights; Flight 11 was the older version
LATER = (13, 14, 15, 16)  # Flight 12, the first V3, climbed noticeably slower; the spread is given with and without it
T = np.arange(10, 126)
MARK = (30, 60, 90, 120)
rows = lambda p: list(csv.DictReader(open(p)))


def real(f, stage, strict=True):
    R = [
        (float(r["t_s"]), float(r["speed_kmh"]) / 3.6, float(r["alt_km"]) * 1e3)
        for r in rows(S / f"starship-sim/data/flight{f}.csv")
        if r["stage"] == stage and r["speed_kmh"] and r["alt_km"] and (not strict or r["provenance"] == "speed:read;alt:read")
    ]
    return np.array(R).T


def trace(p, *cols):
    R = rows(p)
    return [np.array([float(r[c]) for r in R]) for c in cols]


def local(t, y, at, n=6):
    """smoothed value, slope and scatter of readings within n seconds"""
    k = abs(t - at) <= n
    c = np.polyfit(t[k] - at, y[k], 2)
    r = y[k] - np.polyval(c, t[k] - at)
    return c[2], c[1], math.sqrt((r**2).sum() / max(1, k.sum() - 3))


def score(t, v, h, rt, rv, rh, grid, marks):
    dv = (np.interp(grid, t, v) - np.interp(grid, rt, rv)) * 3.6
    dh = (np.interp(grid, t, h) - np.interp(grid, rt, rh)) / 1e3
    q = lambda d: dict(
        bias=round(d.mean(), 2),
        rms=round(math.sqrt((d * d).mean()), 2),
        worst=round(float(d[abs(d).argmax()]), 2),
        worst_at=int(grid[abs(d).argmax()]),
        marks={int(m): round(float(np.interp(m, grid, d)), 2) for m in marks},
    )
    return dict(
        speed_kmh=q(dv),
        alt_km=q(dh),
        speed_rms_pct=round(100 * math.sqrt((dv**2).mean()) / np.interp(grid, rt, rv).mean() / 3.6, 1),
        alt_rms_pct=round(100 * math.sqrt((dh**2).mean()) * 1e3 / np.interp(grid, rt, rh).mean(), 1),
    )


out = dict(notes={}, launch={}, real={}, booster={}, entry={}, game={})
# ---- the real flights: how good are the readings, and how much do the flights differ from each other
R = {f: real(f, "booster") for f in REAL}
V = np.array([np.interp(T, R[f][0], R[f][1]) * 3.6 for f in REAL])
A = np.array([np.interp(T, R[f][0], R[f][2]) / 1e3 for f in REAL])
read = {}
for m in MARK:
    v, a, sv = local(R[16][0], R[16][1], m)
    h, vs, sh = local(R[16][0], R[16][2], m)
    read[m] = dict(speed_kmh=round(math.hypot(sv, a * 0.5) * 3.6, 1), alt_km=round(math.hypot(sh, vs * 0.5) / 1e3, 2))  # scatter, and half a second of clock
out["real"] = dict(
    flights=REAL,
    reading_error=read,
    spread={
        int(m): dict(speed_kmh=round(float(np.interp(m, T, V[1:].std(0, ddof=1))), 1), alt_km=round(float(np.interp(m, T, A[1:].std(0, ddof=1))), 2))
        for m in MARK
    },
    spread_with_12={
        int(m): dict(speed_kmh=round(float(np.interp(m, T, V.std(0, ddof=1))), 1), alt_km=round(float(np.interp(m, T, A.std(0, ddof=1))), 2)) for m in MARK
    },
    speed_spread_mean=round(float(V[1:].std(0, ddof=1).mean()), 1),
    alt_spread_mean=round(float(A[1:].std(0, ddof=1).mean()), 2),
    flights_vs_16={f: score(*R[f], *R[16], T, MARK) for f in REAL if f != 16},
)
# ---- the launch: autopilot simulator, KSP and the path-following check, all against Flight 16
sep = {f: local(R[f][0], R[f][1], 137, 4)[:2] + local(R[f][0], R[f][2], 137, 4)[:2] for f in REAL}  # speed, -, altitude, climb just before separation


def back(f):  # the booster as the real flight let it go, for the simulator to fly home
    t, v, h = R[f]
    k = t <= 137
    g = np.arange(0, 138)
    hs = np.interp(g, t[k], h[k])
    vs = np.gradient(hs)
    vv = np.interp(g, t[k], v[k])
    x = np.sqrt(np.maximum(vv**2 - vs**2, 0)).sum()
    s = sep[f]
    return round(s[2]), round(math.sqrt(s[0] ** 2 - s[3] ** 2)), round(s[3]), round(x)


K = [np.array(c) for c in trace(H / "data/ksp-kerbin-booster.csv", "ut", "altitude_m", "speed_ms", "vertical_ms", "fuel_t")]
kr = rows(H / "data/ksp-kerbin-booster.csv")
k0 = kr[0]
kin = (
    k0["altitude_m"],
    round(math.sqrt(float(k0["speed_ms"]) ** 2 - float(k0["vertical_ms"]) ** 2), 1),
    k0["vertical_ms"],
    round(float(k0["off_centre_m"])),
    k0["fuel_t"],
    48,
)
jobs = {"launch-earth": ("launch", "earth", 0), "launch-earth-hand": ("launch", "earth", 0, 30.5), "launch-kerbin": ("launch", "kerbin", 0)}
for f in REAL:
    jobs[f"return-earth-{f}"] = ("fly", "earth", *back(f), 0, 48)
said = simtrace.runs(jobs)
old = S / "starship-mod/release/hud-3/src/autopilot"  # the build that flew that booster home in KSP; kept only in the shared folder
if old.exists():
    said.update(simtrace.runs({"return-kerbin-game": ("fly", "kerbin", *kin)}, old))
else:
    said["return-kerbin-game"] = json.load(open(H / "out/results.json"))["said"]["return-kerbin-game"]
sim = lambda n: trace(H / f"out/sim/{n}.csv", "t_s", "speed_ms", "altitude_m")
ref = R[16]
ksp = trace(H / "data/ksp-earth-1.csv", "t_s", "speed_ms", "altitude_m")
L = sim("launch-earth")
g = np.arange(10, 125)
out["launch"] = dict(ksp_vs_real=score(*ksp, *ref, g, MARK), sim_vs_real=score(*L, *ref, g, MARK), sim_vs_ksp=score(*sim("launch-earth-hand"), *ksp, g, MARK))
kk = trace(H / "data/ksp-kerbin-1.csv", "t_s", "speed_ms", "altitude_m")
out["launch"]["sim_vs_ksp_kerbin"] = score(*sim("launch-kerbin"), *kk, np.arange(5, 75), (20, 40, 60, 70))
# The same path as the real flight, full power up to its g limit: only push, weight and drag are tested.
# Drag is the usual figure for a slender rocket.
import check

P = []
for f in LATER:
    o, d, _, _ = check.booster(f, None, "real")
    P.append([(np.interp(m, o[:, 0], o[:, 1]) - np.interp(m, d[:, 0], d[:, 1])) * 3.6 for m in MARK])
P = np.array(P)
out["push"] = dict(
    marks=MARK,
    mean=P.mean(0).round().tolist(),
    sd=P.std(0, ddof=1).round().tolist(),
    each={f: p.round().tolist() for f, p in zip(LATER, P)},
    percent=[round(float(100 * p / np.interp(m, ref[0], ref[1]) / 3.6), 1) for p, m in zip(P.mean(0), MARK)],
)
# ---- the booster's way home
ph = lambda n: rows(H / f"out/sim/{n}.csv")


def home(n, t0):
    q = ph(n)
    a = [float(r["altitude_m"]) for r in q]
    burn = next((float(r["t_s"]) for r in q if r["phase"] == "Landing13"), None)
    return dict(top_km=round(max(a) / 1e3, 1), burn_t=burn and round(t0 + burn), end_t=round(t0 + float(q[-1]["t_s"])), caught="CAUGHT" in said[n])


ev = json.load(open(S / "starship-sim/data/flight16-events.json"))
eng = next(c for c in ev["engine_cues"] if c["vehicle"] == "booster")
rb = next(t for t, e in zip(eng["t"], eng["engines"]) if t > 300 and e == 13)
rc = 392
for f in REAL:
    t, v, h = R[f]
    e = home(f"return-earth-{f}", 137)
    e["real_top_km"] = round(h[t > 180].max() / 1e3, 1)
    e["real_top_seen"] = bool(t[t > 180][h[t > 180].argmax()] > t[t > 180][0] + 3)
    st, sv, sh = sim(f"return-earth-{f}")
    st = st + 137
    dn = []
    for a in (60e3, 40e3, 25e3):
        i = [j for j in range(1, len(h)) if t[j] > 230 and h[j] <= a < h[j - 1]]
        j = [j for j in range(1, len(sh)) if sh[j] <= a < sh[j - 1]]
        if i and j:
            i, j = i[0], j[0]
            w = (h[i - 1] - a) / (h[i - 1] - h[i])
            u = (sh[j - 1] - a) / (sh[j - 1] - sh[j])
            dn.append(
                (
                    round(a / 1e3),
                    round((v[i - 1] + w * (v[i] - v[i - 1])) * 3.6),
                    round((sv[j - 1] + u * (sv[j] - sv[j - 1])) * 3.6),
                    round(t[i - 1] + w * (t[i] - t[i - 1]), 1),
                    round(st[j - 1] + u * (st[j] - st[j - 1]), 1),
                )
            )
    e["falling"] = dn
    out["booster"][f] = e
out["booster"][16].update(real_burn_t=rb, real_end_t=rc)
q = ph("return-kerbin-game")
kt = K[0] - K[0][0]
kph = [r["phase"] for r in kr]
f0 = lambda P, t, p: float(t[P.index(p)])
sp = [r["phase"] for r in q]
stt = np.array([float(r["t_s"]) for r in q])
Q = sim("return-kerbin-game")
grid = np.arange(5, int(min(kt[-1], stt[-1])))
grid = np.array([x for x in grid if abs(kt - x).min() < 1.5])  # time warp left gaps in the game's log
ks = [kt, K[2], K[1]]
out["game"]["booster_kerbin"] = dict(
    score=score(*Q, *ks, grid, (20, 50, 300, 340)),
    compared_s=len(grid),
    burn_s=(round(f0(sp, stt, "Landing13")), round(f0(kph, kt, "Landing13"))),
    end_s=(round(stt[-1]), round(kt[-1])),
    fuel_left_t=(float(said["return-kerbin-game"].split("left")[-1].split("t")[0]), 40),
    off_centre_m=float(kr[-1]["off_centre_m"]),
    arms_m=0.6,
    touch_ms=0.6,
)


# ---- coming home from orbit: the heat page's fall, fitted to Flight 16 and then tried on Flight 12, which it has never seen
def fall(f, t0, t1, bend=0.0):
    t, v, h = real(f, "ship", False)
    k = (t >= t0) & (t <= t1)
    t, v, h = t[k] - t0, v[k], h[k]
    N = 40
    hh, vs, _ = local(t, h, N, N)
    vv = local(t, v, N, N)[0]
    o = dict(speed=vv, h0=hh, angle=math.degrees(math.asin(vs / vv)) + bend)
    js = f"require({json.dumps(str(S/'starship-heat/heat.js'))});const f=Heat.fly({{...Heat.BASE,...{json.dumps(o)}}});"
    js += "console.log(JSON.stringify([f.t,f.V,f.h]))"
    F = np.array(json.loads(subprocess.run(["node", "-e", js], capture_output=True, text=True, check=True).stdout))
    F[0] += N
    g = np.arange(N + 10, int(min(t[-1], F[0][-1])))
    return dict(
        score=score(*F, t, v, h, g, (300, 600, 900)),
        start=dict(speed=round(vv), alt_km=round(hh / 1e3, 1), angle=round(o["angle"], 2)),
        series=dict(
            t=g[::15].tolist(),
            real_v=np.round(np.interp(g[::15], t, v) * 3.6).tolist(),
            sim_v=np.round(np.interp(g[::15], F[0], F[1]) * 3.6).tolist(),
            real_h=np.round(np.interp(g[::15], t, h) / 1e3, 1).tolist(),
            sim_h=np.round(np.interp(g[::15], F[0], F[2]) / 1e3, 1).tolist(),
        ),
    )


t, v, h = real(12, "ship")
t12 = float(t[(t > 2400) & (h < 100e3)][0])
t, v, h = real(16, "ship")
t16 = float(t[(t > 79000) & (h < 100e3)][0])
out["entry"] = {"16": dict(fitted=True, **fall(16, t16, 81000)), "12": dict(fitted=False, **fall(12, t12, 3890))}
out["entry"]["12"]["if_start_angle_off"] = {str(b): fall(12, t12, 3890, b)["score"]["speed_kmh"]["rms"] for b in (-0.1, -0.05, 0.05, 0.1)}
out["series"] = dict(
    t=g.tolist(),
    real16_v=np.round(np.interp(g, ref[0], ref[1]) * 3.6).tolist(),
    real16_h=np.round(np.interp(g, ref[0], ref[2]) / 1e3, 2).tolist(),
    vmin=np.round([np.interp(g, T, x) for x in V], 1).min(0).tolist(),
    vmax=np.round([np.interp(g, T, x) for x in V], 1).max(0).tolist(),
    hmin=np.round([np.interp(g, T, x) for x in A], 2).min(0).tolist(),
    hmax=np.round([np.interp(g, T, x) for x in A], 2).max(0).tolist(),
    ksp_v=np.round(np.interp(g, ksp[0], ksp[1]) * 3.6).tolist(),
    ksp_h=np.round(np.interp(g, ksp[0], ksp[2]) / 1e3, 2).tolist(),
    sim_v=np.round(np.interp(g, L[0], L[1]) * 3.6).tolist(),
    sim_h=np.round(np.interp(g, L[0], L[2]) / 1e3, 2).tolist(),
)
out["said"] = said
json.dump(out, open(H / "out/results.json", "w"), indent=1)
txt = json.dumps({k: v for k, v in out.items() if k not in ("series",)}, indent=1)
(H / "out/results.txt").write_text(txt)
print(
    json.dumps(
        {k: ({a: {x: y for x, y in b.items() if x != "series"} for a, b in v.items()} if k == "entry" else v) for k, v in out.items() if k != "series"},
        separators=(",", ":"),
    )
)
