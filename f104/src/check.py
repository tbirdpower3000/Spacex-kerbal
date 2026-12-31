"""Checks the F-104 outside the game.   python check.py [KSP's Physics.cfg]
Rebuilds the plane from the finished files, compares it with the GEO-VR model, then flies it on paper with KSP's own drag and lift rules
(our re-implementation in starship-sim/src/kspaero.py and below; not compared with the running game for this plane)."""
import os, sys, re, json, struct, numpy as np
from math import sin, cos, radians, degrees, sqrt, atan2
import makeparts as m; from makeparts import *
sys.path.insert(0, os.path.join(HERE, "..", "..", "starship-sim", "src")); import kspaero
_ev, KEEP = kspaero.ev, {}
def ev(c, x):                                # the same curves are read at the same points over and over
    k = (id(c), x)
    if k not in KEEP: KEEP[k] = _ev(c, x)
    return KEEP[k]
ROOT = os.path.join(OUT, "GameData", "F104"); fail = []; res = {}
def ok(what, good, val=""): print(("ok    " if good else "FAIL  ") + what, val); res[what] = str(val); None if good else fail.append(what)
def rot(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
def readmu(path, spin=0):
    """points, normals and triangles in the part's frame; spin turns every "ctrl" piece about its own x, as KSP does"""
    b = open(path, "rb").read(); p = 0; out = []
    def I(n=1): nonlocal p; v = struct.unpack_from("<%di" % n, b, p); p += 4 * n; return v if n > 1 else v[0]
    def F(n): nonlocal p; v = np.array(struct.unpack_from("<%df" % n, b, p)); p += 4 * n; return v
    def S(): nonlocal p; n = b[p]; p += n + 1; return b[p - n:p].decode()
    def mesh():
        nonlocal p; assert I() == 13; n, _ = I(2); r = {}
        while True:
            t = I()
            if t == 22: return r
            if t == 14: r["P"] = F(3 * n).reshape(-1, 3)
            if t == 15: F(2 * n)
            if t == 17: r["N"] = F(3 * n).reshape(-1, 3)
            if t == 19: k = I(); r["T"] = np.array(I(k)).reshape(-1, 3)
    def tree(R, o):
        nonlocal p; nm = S(); o = o + R @ F(3); R = R @ rot(F(4)); F(3)
        if nm == "ctrl": a = radians(spin); R = R @ np.array([[1, 0, 0], [0, cos(a), -sin(a)], [0, sin(a), cos(a)]])
        while True:
            t = I()
            if t == 0: tree(R, o)
            elif t == 1 or t == 10: return
            elif t == 24: S(); I()
            elif t == 7: r = mesh(); out.append(("skin", r["P"] @ R.T + o, r["N"] @ R.T, r["T"]))
            elif t == 8: p += 2; I(2)
            elif t == 25: p += 2; r = mesh(); out.append(("solid", r["P"] @ R.T + o, None, r["T"]))
            elif t == 28: p += 1; F(6)
    I(2); S(); tree(np.eye(3), np.zeros(3)); return out
def plane(spin={}):
    """every part put where the plane file says: (key, kind, points, normals, triangles) in hangar axes"""
    t = open(os.path.join(OUT, "crafts", "F-104 Starfighter.craft")).read(); out = []; pos = {}
    for blk in t.split("\nPART\n")[1:]:
        g = lambda k: re.search(r"\n\t%s = (.*)" % k, blk).group(1); nm, uid = g("part").split("_"); P, R = np.array(eval(g("pos"))), rot(eval(g("rot"))); side = "R" if P[0] > .01 else "L" if P[0] < -.01 else ""; pos.setdefault(nm, []).append(P)
        if nm.startswith("F104."):
            pid = nm[5:]
            for kind, V, N, T in readmu(os.path.join(ROOT, "Models", pid + ".mu"), spin.get(pid + side, spin.get(pid, 0))): out.append((pid + side, kind, V @ R.T + P, None if N is None else N @ R.T, T))
    return out, pos
def shape():
    A, pos = plane(); y0 = 6 - GROUND; c = pos["F104.cockpit"][0]; ok("the plane's root part is where it should be", abs(c - (0, y0, 1.8)).max() < 1e-5)
    V = np.concatenate([a[2] for a in A if a[1] == "skin"]) - (0, y0, 0); size = np.ptp(V, 0); ok("size: 16.6 m long, 6.7 m wide", abs(size[2] - 16.6) < .02 and abs(size[0] - 6.7) < .02, np.round(size, 2))
    from scipy.spatial import cKDTree
    for a in ("wing", "flap", "aileron", "tank"):
        L, R = [np.concatenate([q[2] for q in A if q[0] == a + s and q[1] == "skin"]) for s in "LR"]; d = cKDTree(L * (-1, 1, 1)).query(R)[0].max(); src = Z[a + "_P"][:, [0, 2, 1]] + (0, y0, 0); e = cKDTree(src).query(L)[0].max(); ok(f"{a}: left side as modelled, right side its mirror image", d < .002 and e < .001, f"{d * 1000:.2f} mm, {e * 1000:.2f} mm")
    bad = tot = 0
    for k, kind, P, N, T in A:
        n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); ref = N[T].mean(1) if N is not None else P[T].mean(1) - P.mean(0); bad += ((n * ref).sum(1) < 0).sum(); tot += len(T)
        if kind == "solid": assert len(T) < 256, k
    ok("all faces look outward", bad < .002 * tot, f"{bad} of {tot} doubtful"); ok("triangles", tot < 60000, sum(len(a[4]) for a in A if a[1] == "skin"))
    low = lambda s: min(p[1] for p in pos[s]) - y0; g = [low("GearSmall") - 1.72, low("SmallGearBay") - 1.15]; ok("all wheels reach the ground together", max(abs(x - GROUND) for x in g) < 1e-4)
    aft = V[V[:, 2] < 8.3 - MAIN_S - 1]; tail = degrees(min(np.arctan2(aft[:, 1] - GROUND, 8.3 - MAIN_S - aft[:, 2]))); ok("nose can come up at least 7 degrees before the tail touches", tail > 7, f"{tail:.1f} degrees"); return tail
def files():
    for pid in FRAME:
        t = open(os.path.join(ROOT, "Parts", pid + ".cfg")).read(); assert t.count("{") == t.count("}"), pid
        assert f"model = F104/Models/{pid}" in t and os.path.exists(os.path.join(ROOT, "Models", pid + ".mu"))
        if pid in FUEL: assert f"maxAmount = {FUEL[pid]}" in t
    t = open(os.path.join(OUT, "crafts", "F-104 Starfighter.craft")).read(); u = re.findall(r"\n\tpart = (\S+)", t); links = re.findall(r"\n\tlink = (\S+)", t); assert t.count("{") == t.count("}"); ok("every part is linked to its parent once", sorted(links) == sorted(u[1:]) and len(set(u)) == len(u), f"{len(u)} parts"); ok("partners point at each other", all(re.search(r"\n\tpart = %s\n(?:(?!\nPART).)*?\n\tsym = %s" % (re.escape(b), re.escape(a)), t, re.S) for a, b in re.findall(r"\n\tpart = (\S+)\n(?:(?!\nPART).)*?\n\tsym = (\S+)", t, re.S)))
# ---------------------------------------------------------------- flight on paper
AIR = [(0, 101.325, 288), (2500, 69.015, 272), (5000, 45.625, 256), (7500, 29.126, 239), (10000, 17.934, 223), (12500, 10.75, 217), (15000, 6.726, 217), (17500, 4.13, 217), (20000, 2.549, 217)]      # Kerbin, pressure kPa and temperature K, from the KSP wiki's table and memory: about right
def air(h):
    a = np.array(AIR, float); p = np.exp(np.interp(h, a[:, 0], np.log(a[:, 1]))); T = np.interp(h, a[:, 0], a[:, 2]); return p * 1000 / 287.05 / T, sqrt(1.4 * 287.05 * T)
def liftcurves(path):
    t = open(path).read(); o = {}
    for nm, body in re.findall(r"LIFTING_SURFACE\s*\{\s*name = (\w+)(.*?)\n\t\}", t, re.S): o[nm] = {k: [[float(x) for x in l.split("=")[1].split()] for l in b.splitlines() if "key" in l] for k, b in re.findall(r"\n\t\t(\w+)[^\n]*\n\t\t\{(.*?)\n\t\t\}", body, re.S)}
    return o
class Flight:
    def __init__(s, physics):
        s.c, s.l = kspaero.curves(physics), liftcurves(physics); s.R = rows(); s.parts = []
        for k, pid, par, tw, O, R in s.R:
            f = lambda q: O + R @ np.asarray(q, float)
            if pid in STOCK: s.parts.append(dict(k=k, m=GEAR["main" if pid == "GearSmall" else "nose"][1], com=O, fuel=0)); continue
            com, cop, col = offs(pid); d = dict(k=k, pid=pid, m=MASS[pid] + (.09 if pid == "cockpit" else 0), com=f(com), cop=f(cop), col=f(col), fuel=FUEL.get(pid, 0) * .005, R=R)
            if pid in LIFT and not pid.startswith("brake"): d["lift"] = LIFT[pid]
            if pid in CUBES: d["cube"] = CUBES[pid][1]
            s.parts.append(d)
        for d in s.parts:                                      # stacked faces cover each other
            if "cube" in d and d["pid"] in STACK:
                c = [list(d["cube"][i:i + 3]) for i in range(0, 18, 3)]; col = ["cockpit", "body", "tail", "engine"]; i = col.index(d["pid"])
                if i: c[2][0] = max(0, c[2][0] - CUBES[col[i - 1]][1][9])
                if i < 3: c[3][0] = max(0, c[3][0] - CUBES[col[i + 1]][1][6])
                d["cube"] = sum(c, [])
    def mass(s, fuel=1., tips=True):
        P = [p for p in s.parts if tips or not p["k"].startswith("tank")]; M = sum(p["m"] + p["fuel"] * fuel for p in P); return M, sum((p["m"] + p["fuel"] * fuel) * p["com"] for p in P) / M
    def force(s, alpha, h, v, stab=0., flap=0., tips=True, beta=0., com=None, bodylinear=True, rudder=0.):
        """total force in hangar axes (kN) and nose-up / nose-right turning moment about com (kN m)"""
        rho, a = air(h); M = v / a; q = .5 * rho * v * v / 1000; al, be = radians(alpha), radians(beta); V = np.array((sin(be), -sin(al) * cos(be), cos(al) * cos(be))); F = np.zeros(3); T = np.zeros(3); L, BL = s.l["Default"], s.l["BodyLift"]
        pw = ev(s.c["DRAG_CD_POWER"], M); dm = ev(s.c["DRAG_MULTIPLIER"], M) * .8 * ev(s.c["DRAG_PSEUDOREYNOLDS"], rho * v)
        def put(f, at): nonlocal F, T; F = F + f; T = T + np.cross(at - com, f)
        for p in s.parts:
            if not tips and p["k"].startswith("tank"): continue
            if "lift" in p:
                n = p["R"][:, 2]; ang = dict(stabilator=stab, flap=flap, rudder=rudder).get(p["pid"], 0)      # flaps go trailing edge down on both sides
                if ang:
                    x = p["R"][:, 0]; sg = 1 if p["pid"] in ("stabilator", "rudder") else (-1 if p["k"].endswith("L") else 1); a_ = radians(ang * sg); n = n * cos(a_) + np.cross(x, n) * sin(a_)
                d = float(V @ n); lf = -n * np.sign(d); put(lf * 36 * q * p["lift"] * ev(L["lift"], abs(d)) * ev(L["liftMach"], M), p["col"]); put(-V * 15 * q * p["lift"] * ev(L["drag"], abs(d)) * ev(L["dragMach"], M), p["cop"])
            if "cube" in p:
                c = p["cube"]; A = 0; lf = np.zeros(3)
                for i, ax in enumerate(((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))):
                    n = p["R"] @ np.array(ax, float); d = float(V @ n); Ar, cd = c[3 * i], c[3 * i + 1]; Cd = ev(s.c["DRAG_CD"], cd) ** pw; side = ev(s.c["DRAG_SURFACE"], M); end = ev(s.c["DRAG_TIP" if d > 0 else "DRAG_TAIL"], M); A += Ar * Cd * (side + abs(d) * (end - side))
                    if d > 0: lf = lf - n * Ar * cd * ev(BL["lift"], d) * (1 if bodylinear else d)
                put(-V * q * dm * A, p["cop"]); lf = lf - V * (lf @ V); put(lf * 18 * q * ev(BL["liftMach"], M) * BODYLIFT[p["pid"]], p["col"])
        return F, T, M, q, V
    # nose-up is a turn from +z toward +y: that is -T[0] in these left-handed axes written with the usual cross product
    def pitch(s, *a, **k): F, T, *_ = s.force(*a, **k); return -T[0]
    def trim(s, h, v, load=1., fuel=.5, tips=True, flap=0., bodylinear=True, thrust=None):
        """angle of attack and stabilator angle for steady flight; returns them with the drag"""
        M, com = s.mass(fuel, tips); W_ = M * 9.81 * load; al, st = 3., 0.
        def f(al, st): F, T, *_ = s.force(al, h, v, st, flap, tips, com=com, bodylinear=bodylinear); V = np.array((0, -sin(radians(al)), cos(radians(al)))); D = -F @ V; up = np.array((0, cos(radians(al)), sin(radians(al)))); return F @ up + max(D, 0) * sin(radians(al)) - W_, -T[0], D
        for _ in range(40):
            a = f(al, st); b = f(al + .05, st); c = f(al, st + .05); J = np.array([[(b[0] - a[0]) / .05, (c[0] - a[0]) / .05], [(b[1] - a[1]) / .05, (c[1] - a[1]) / .05]])
            d = np.linalg.lstsq(J, -np.array(a[:2]), rcond=None)[0]; al, st = al + np.clip(d[0], -3, 3), st + np.clip(d[1], -4, 4)
            if abs(d).max() < 1e-3: break
        a = f(al, st); return dict(alpha=al, stab=st, drag=a[2], ok=abs(a[0]) < .5 and abs(a[1]) < 1 and abs(al) < 30 and abs(st) < 12)
    def thrust(s, k, h, v): rho, a = air(h); return KN[k] * ev(VEL[k], v / a) * ev(ATM[k], rho / 1.225)
    def fastest(s, k, h, fuel=.5, tips=True):
        a = air(h)[1]; best = 0
        for M in np.arange(.4, 2.7, .05):              # what it can reach by speeding up in level flight, through the sound barrier
            t = s.trim(h, M * a, fuel=fuel, tips=tips)
            if t["ok"] and t["alpha"] < 15 and s.thrust(k, h, M * a) > t["drag"]: best = M
            elif best: break
        return best
def fly(physics, tail):
    f = Flight(physics); M, com = f.mass(); E, ecom = f.mass(0, False); st = lambda c: 8.3 - c[2]
    ok("empty weight 6.07 t", abs(E - .09 - 6.071) < .08, f"{E - .09:.2f} t"); ok("ready to fly about 10.0 t (published 10.26)", 9.5 < M < 10.6, f"{M:.2f} t"); print(f"      balance point: full {st(com):.2f} m, no fuel and no tanks {st(ecom):.2f} m from the pitot's tip"); ld = (st(com) - NOSE_S) / (MAIN_S - NOSE_S); ok("nose wheel carries 6 to 25 % of the weight", all(.75 < (st(c) - NOSE_S) / (MAIN_S - NOSE_S) < .94 for c in (com, ecom)), f"{100 * (1 - ld):.0f} %")
    for lin in (True, False):
        worst = [9, 9]
        for h, Ma in ((0, .3), (0, .9), (5000, .8), (8000, 1.2), (9000, 1.6), (9000, 2.0)):
            for fu, tp in ((1, True), (0, False)):
                m_, c = f.mass(fu, tp); v = Ma * air(h)[1]; g = lambda k: [f.force(*( (a, h, v) if k == "a" else (2, h, v)), tips=tp, beta=0 if k == "a" else a, com=c, bodylinear=lin) for a in (1.5, 2.5)]
                A = g("a"); Lq = (A[1][0][1] - A[0][0][1]); Pm = -(A[1][1][0] - A[0][1][0]); sm = -Pm / Lq; Y = g("b"); Yq = -(Y[1][0][0] - Y[0][0][0]); Ym = Y[1][1][1] - Y[0][1][1]; ysm = Ym / Yq; worst = [min(worst[0], sm), min(worst[1], ysm)]; print(f"      M{Ma:.1f} at {h / 1000:.0f} km, {'full ' if fu else 'empty'}: lift acts {sm:5.2f} m behind the balance point, side force {ysm:5.2f} m")
        ok(f"steady in pitch and yaw ({'strong' if lin else 'weak'} body lift)", worst[0] > .15 and worst[1] > .15, [round(float(x), 2) for x in worst])
    for nm, h, v, kw in (("landing, flaps down, 100 m/s", 0, 100, dict(fuel=.2, tips=False, flap=FLAPDEG)), ("landing, flaps up, 100 m/s", 0, 100, dict(fuel=.2, tips=False)), ("lift-off, full, flaps down, 105 m/s", 0, 105, dict(fuel=1, flap=FLAPDEG)), ("lift-off, full, 115 m/s", 0, 115, dict(fuel=1)), ("cruise 9 km M0.85", 9000, .85 * air(9000)[1], {}), ("5 g turn, 2 km M0.9", 2000, .9 * air(2000)[1], dict(load=5)), ("9 km M2", 9000, 2 * air(9000)[1], {})):
        t = f.trim(h, v, **kw); ok(nm, t["ok"] and (t["alpha"] < tail or h > 0), f"nose {t['alpha']:.1f} degrees up, stabilator {t['stab']:.1f}, drag {t['drag']:.1f} kN")
    lo = next(v for v in range(40, 140) if f.trim(0, v, fuel=.2, tips=False)["alpha"] < 12); print("      slowest level flight at 12 degrees nose up, light, flaps up:", lo, "m/s (published stall 88.5)")
    top = {(k, h): f.fastest(k, h) for k in ("dry", "wet") for h in (0, 5000, 7500, 9000, 11000)}; [print(f"      top speed {'with   ' if k == 'wet' else 'without'} afterburner at {h / 1000:4.1f} km: Mach {v:.2f}") for (k, h), v in top.items()]
    b = max(v for (k, h), v in top.items() if k == "wet"); ok("top speed Mach 2.0 to 2.2 (published)", 1.95 <= b <= 2.25, f"{b:.2f}")
    v, x, t = 0., 0., 0.; m_ = M
    while v < 110 and t < 90: th = f.thrust("wet", 0, v); D = f.force(1., 0, max(v, 1), com=com)[0]; v += (th + D[2] - .02 * m_ * 9.81) / m_ * .1; x += v * .1; t += .1
    ok("off the ground within KSP's 2,500 m runway", x < 1800, f"{x:.0f} m, {t:.0f} s"); cl = max((f.thrust("wet", 500, v) - f.trim(500, v, fuel=1)["drag"]) * v / (M * 9.81) for v in range(150, 330, 20)); print(f"      best climb rate, low and full: {cl:.0f} m/s (published 244)"); cr = f.trim(9000, .85 * air(9000)[1]); flow = cr["drag"] / (ISP["dry"] * 9.81) * 1000 ; print(f"      cruise at 9 km burns {flow:.2f} kg/s: about {3641 * .85 / flow * .85 * air(9000)[1] / 1000:.0f} km on full tanks")
    out = [(h, max(f.thrust("wet", h, Ma * air(h)[1]) - f.trim(h, Ma * air(h)[1])["drag"] for Ma in np.arange(.8, 2.2, .1) if f.trim(h, Ma * air(h)[1])["ok"])) for h in range(10000, 20000, 1000)]; print("      highest level flight about", max([h for h, d in out if d > 0], default=0), "m (published 17,680)")
if __name__ == "__main__":
    tail = shape(); files(); phys = sys.argv[1] if len(sys.argv) > 1 else None
    if phys: fly(phys, tail)
    else: print("flight on paper skipped: give the path of KSP's Physics.cfg")
    if phys: json.dump(res, open(os.path.join(OUT, "check.json"), "w"), indent=1)
    sys.exit("FAILED: " + "; ".join(fail) if fail else 0)
