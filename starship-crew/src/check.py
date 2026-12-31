"""Checks made outside the game.  python check.py   (after makecrew.py and the Moon lander's makelander.py)"""
import json, struct, subprocess, tempfile, shutil
from math import asin, degrees
import makecrew as b; from makecrew import *
import moonshapes as ms, mission; from makelander import quat, CAP_TURN
from dragcube import spin; from scipy.spatial import cKDTree
res = {}
def ok(c, t):
    assert c, t
    print("ok ", t)
def crafts():
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")):
        fn = CRAFT + " Earth" * (w == "earth"); C = parse(open(os.path.join(OUT, folder, fn + ".craft")).read()); allp = [v for a, v in C if a == "PART"]; ps = {get(v, "part"): v for v in allp}; T = b.table(w) if w == "kerbin" else stats.table(w); back = {v: p for p, v in k.NAME.items()}
        kids = [e[1] for v in allp for e in v if e[0] == "link"]; ok(len(ps) == len(allp) == len({get(v, "persistentId") for v in allp}) and sorted(kids) == sorted(set(ps) - {get(allp[0], "part")}), f"{fn}: {len(ps)} parts, each hangs from one other")
        for u, v in ps.items():
            for e in v:
                if e[0] == "link": c = ps[e[1]]; assert np.abs(vec(get(v, "pos")) + quat(vec(get(v, "rot"))) @ vec(get(c, "attPos0")) - vec(get(c, "pos"))).max() < 1e-3, (u, e[1])
        n = {p: sum(name_of(v) == q for v in allp) for p, q in (("cabin", k.NAME["ship_cabin"]), ("bay", k.NAME["ship_payload"]), ("socket", mp.NAME["port_drogue"]), ("port", NAME))}; ok(n == dict(cabin=1, bay=0, socket=1, port=1), "one cabin, one refueling socket, one crew port")
        skirt = vec(get(ps[next(u for u in ps if u.startswith(k.NAME["ship_engine"]))], "pos"))[1] - S_ENG_TOP; p = ps[NAME + "_4294400000"]; at = vec(get(p, "pos")) - (0, skirt, 0); face = quat(vec(get(p, "rot"))) @ (1, 0, 0); ok(np.abs(at - (-CREW_R, CREW_Z, 0)).max() < 2e-3 and np.allclose(face, (-1, 0, 0)), f"crew port {CREW_Z} m up on the bare steel side, facing out")
        up = [v for v in allp if vec(get(v, "pos"))[1] > skirt - .1]; m = lambda q: sum(T[back[name_of(v)]]["mass"] + T[back[name_of(v)]].get("prop", 0) for v in q); prop = stats.TUNE[w]["ship_prop"]; full = m(allp); empty = m(up) - prop
        fuel = sum(float(get(e[1], "amount")) for v in up for e in v if e[0] == "RESOURCE" and get(e[1], "name") in ("LiquidFuel", "Oxidizer")) * stats.UNIT; ok(abs(fuel - prop) < 1, f"{fuel:.0f} t of fuel aboard")
        twr = 33 * stats.TUNE[w]["sl"]["sl"] / full / stats.G; left = mission.to_orbit(w, empty + prop)[0] - empty; keep = stats.TUNE[w]["ship_reserve"]; res[w] = dict(empty_t=round(empty, 1), liftoff_t=round(full), liftoff_twr=round(twr, 2), left_in_orbit_t=round(left, 1)); ok(twr > 1.2 and left > keep, f"empty {empty:.1f} t, liftoff push/weight {twr:.2f}, {left:.0f} t left in orbit before any tanker (coming home needs {keep})")
        # the port's half tonne sits off the middle: how far does it pull the push line?
        x = PORT_MASS * (CREW_R + mp.R) / (empty + keep); ok(x < .06, f"both ports pull the centre of mass {x * 100:.1f} cm sideways when nearly empty")
def files():
    raw = open(os.path.join(GD, "Parts", PORT, PORT + ".mu"), "rb").read(); i = raw.index(b"\x0bdockingNode") + 12; v = struct.unpack_from("<7f", raw, i); ok(abs(v[0] - OUT_C) < 1e-6 and np.allclose(quat(v[3:]) @ (0, 0, 1), (1, 0, 0), atol=1e-6) and np.allclose(quat(v[3:]) @ (0, 1, 0), (0, 1, 0), atol=1e-6), "port faces out, up to the nose")
    t = open(os.path.join(GD, "Parts", PORT, PORT + ".cfg")).read(); q = open(os.path.join(HERE, "../../starship-moon/out/GameData/StarshipMoon/Parts/lander_nose/lander_nose.cfg")).read(); ok("nodeType = size1" in t and "nodeType = size1" in q and "gendered" not in t + q, "same port type as the Moon lander's nose"); parse("\n".join(l for l in t.splitlines() if not l.startswith("//")))
def pts(A, n=30000):
    P, I = A[0], A[3]; r = np.random.default_rng(1); T = P[I]; a = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1); j = r.choice(len(T), n, p=a / a.sum()); u = r.random((n, 2)); u = np.where(u.sum(1, keepdims=True) > 1, 1 - u, u); return T[j, 0] + u[:, :1] * (T[j, 1] - T[j, 0]) + u[:, 1:] * (T[j, 2] - T[j, 0])
def turned(P, a): c, s = cos(radians(a)), sin(radians(a)); return P @ np.array([[c, s, 0], [-s, c, 0], [0, 0, 1]])
# the lander as it sits when docked, in the crewed ship's axes: its nose looks at the port and the ports' "up" sides agree
TO_CREW = np.array([[0, 0, 1], [-1, 0, 0], [0, -1, 0]]); FACE = np.array((-CREW_R - OUT_C, 0, CREW_Z))
def docked(P): return (P - (0, 0, ms.PORT_Z)) @ TO_CREW.T + FACE
def petals():
    """the lander's three guide petals reach past the ports' meeting plane and must go into the step in this port"""
    P = docked(pts(ms.lander_nose().arrays(), 200000)); past = P[P[:, 0] > FACE[0] + .005]; r = np.hypot(past[:, 1], past[:, 2] - CREW_Z); deep = past[:, 0].max() - FACE[0]; ok(len(past) and r.max() < .585 and deep < .16, f"guide petals go {deep:.2f} m in, inside the 0.16 m step")
def clearance():
    """from the meshes: how near the two docked ships come anywhere but at the ports"""
    ship = [turned(pts(getattr(parts, "ship_cabin" if p == "ship_payload" else p)().arrays()), a) + np.array(t) - (0, 0, BOOSTER_H) for p, a, t in parts.assembly() if t[2] > BOOSTER_H - 1]; port = turned(pts(port_crew().arrays()), 180) + (-CREW_R, 0, CREW_Z); own = cKDTree(np.concatenate(ship))
    cap = spin(pts(ms.nose_cap().arrays()), np.array((-ms.R_CAP, 0, ms.CAP_Z)), np.array((0, 1., 0)), -CAP_TURN); body = np.concatenate([pts(getattr(ms, p)().arrays()) for p in ("lander_nose", "lander_cabin", "lander_ring", "lander_tank", "lander_engine")] + [pts(ms.solar_array(a).arrays()) for a in ms.ARRAYS])
    gaps = {n: float(own.query(docked(P))[0].min()) for n, P in (("lander's hull", body), ("lander's open nose cap", cap))}; gaps["open cap to the port"] = float(cKDTree(port).query(docked(cap))[0].min()); res["docked_gap_m"] = {n: round(g, 2) for n, g in gaps.items()}
    for n, g in gaps.items(): ok(g > .15, f"docked, {n}: {g:.2f} m clear")
    door = turned(np.array([(R + .2, y, z) for y in (-.7, .7) for z in (33.4, 35.7)]), 180); ok(cKDTree(docked(body)).query(door)[0].min() > 1.2, "the hatch stays clear of a docked lander"); w = pts(port_crew().arrays()); ok(np.abs(w[:, 1:]).max() < 1.2 and CREW_Z + 1.2 < min(parts.FB[2], parts.FT[2]) - .5 and CREW_Z - 1.2 > S_NOSE, "the port sits between the cabin and the forward flaps")
    a = np.linspace(0, 2 * pi, 40); rim = [CREW_R + -.35 - np.sqrt(max(0, 0 + ogive(CREW_Z + 1.12 * cos(q)) ** 2 - (1.12 * sin(q)) ** 2)) for q in a]; ok(max(rim) < 0, "the port's foot is sunk in the hull all the way round")
def docking():
    """flights of the game's own docking code, with the lander's and this ship's port places"""
    if not (shutil.which("mcs") and shutil.which("mono")): return print("skipped: simulated dockings (need Mono)")
    d = tempfile.mkdtemp(); s = os.path.join(HERE, "../../starship-refuel/src"); subprocess.run(["mcs", "-nowarn:219,414", "-out:" + d + "/d.exe", s + "/DockSim.cs", s + "/Dock.cs"], check=True); r = subprocess.run(["mono", d + "/d.exe", "300", "1", "crew"], capture_output=True, text=True); shutil.rmtree(d); res["dockings"] = r.stdout.strip().splitlines()[-1]; print(r.stdout); ok(r.returncode == 0, "every simulated docking worked")
if __name__ == "__main__": crafts(); files(); petals(); clearance(); docking(); json.dump(res, open(os.path.join(OUT, "check.json"), "w"), indent=1); print("all checks passed")
