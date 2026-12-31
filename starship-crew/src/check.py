"""Checks made outside the game.  python check.py   (after makecrew.py and the Moon lander's makelander.py)"""
import json, struct, subprocess, tempfile, shutil
from math import asin, degrees
import makecrew as b; from makecrew import *; import shapes as sh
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
        skirt = vec(get(ps[next(u for u in ps if u.startswith(k.NAME["ship_engine"]))], "pos"))[1] - S_ENG_TOP; p = ps[NAME + "_4294400000"]; at = vec(get(p, "pos")) - (0, skirt, 0); face = quat(vec(get(p, "rot"))) @ (1, 0, 0); c = np.array((cos(radians(CREW_AZ)), 0, sin(radians(CREW_AZ)))); ok(np.abs(at - (CREW_R * c + (0, CREW_Z, 0))).max() < 2e-3 and np.allclose(face, c, atol=1e-5), f"crew port {CREW_Z} m up on the bare steel side, facing out")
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
_c, _s = cos(radians(CREW_AZ - 180)), sin(radians(CREW_AZ - 180)); ROUND = np.array([[_c, -_s, 0], [_s, _c, 0], [0, 0, 1]])
TO_CREW = ROUND @ np.array([[0, 0, 1], [-1, 0, 0], [0, -1, 0]]); OUTWARD = np.array((cos(radians(CREW_AZ)), sin(radians(CREW_AZ)), 0)); FACE = OUTWARD * (CREW_R + OUT_C) + (0, 0, CREW_Z)
def docked(P): return (P - (0, 0, ms.PORT_Z)) @ TO_CREW.T + FACE
def petals():
    """the lander's three guide petals reach past the ports' meeting plane and must go into the step in this port"""
    P = pts(ms.lander_nose().arrays(), 200000); P = P[P[:, 2] > ms.PORT_Z + .005]; r = np.hypot(P[:, 0], P[:, 1]); deep = P[:, 2].max() - ms.PORT_Z; ok(len(P) and r.max() < .585 and deep < .16, f"guide petals go {deep:.2f} m in, inside the 0.16 m step")
def ship(swap, n=20000):
    """a whole Starship as points, with some sections swapped"""
    o = []
    for p, a, t in parts.assembly():
        q = swap.get(p, p)
        if t[2] > BOOSTER_H - 1 and q: o.append(turned(pts(getattr(sh if q in mp.PARTS else parts, q)().arrays(), n), a) + np.array(t) - (0, 0, BOOSTER_H))
    return np.concatenate(o)
def lander():
    """hull with legs folded, open nose cap, open solar arrays"""
    cap = spin(pts(ms.nose_cap().arrays()), np.array((-ms.R_CAP, 0, ms.CAP_Z)), np.array((0, 1., 0)), -CAP_TURN); body = np.concatenate([pts(getattr(ms, p)().arrays()) for p in ("lander_nose", "lander_cabin", "lander_ring", "lander_tank", "lander_engine")])
    return body, cap, np.concatenate([pts(ms.solar_array(a).arrays()) for a in ms.ARRAYS])
NEAR = 3                                          # m; anything further off isn't measured
def gap(tree, P): return min(NEAR, float(tree.query(P, distance_upper_bound=NEAR)[0].min()))
def note(name, g): res.setdefault("gap_m", {})[name] = round(g, 2); ok(g > .8, f"{name}: {'more than ' * (g >= NEAR)}{g:.2f} m clear")
def clearance():
    """from the meshes: how near the docked ships come anywhere but at the ports, with one ship docked and with two"""
    crew = ship(dict(ship_payload="ship_cabin")); own = cKDTree(crew); body, cap, arr = lander(); L = docked(np.concatenate([body, arr])); C = docked(cap); all_ = cKDTree(np.concatenate([L, C]))
    tanker = ship(dict(ship_payload="ship_tanker")); depot = ship({**{v: q for q, v in mp.TWIN.items() if q.startswith("depot")}, "ship_flap_fl": None, "ship_flap_fr": None, "ship_flap_aft": None, "ship_leg": None}); side = lambda P: turned(P, 180) + (-sh.AXES, 0, 0)
    note("lander to the crewed ship", gap(own, L)); note("lander's open cap to the crewed ship", gap(own, C)); note("tanker beside the crewed ship to the docked lander", gap(all_, side(tanker))); note("depot beside the crewed ship to the docked lander", gap(all_, side(depot)))
    note("tanker beside the lander to the crewed ship", gap(own, docked(side(tanker))))
    for d in range(2, 32, 4): assert gap(all_, side(tanker) - (d, 0, 0)) > .8 and gap(cKDTree(side(tanker)), L + OUTWARD * d) > .8, d
    ok(True, "either one can come in or leave while the other is docked")
def port_place():
    w = np.concatenate([pts(port_crew().arrays()), pts(tunnel().arrays())]); half = np.degrees(np.arcsin(.86 / R)); ok(w[:, 0].max() < IN_C + .001, f"pulled in, it stands out {IN_C} m, as much as the refueling socket"); ok(CREW_AZ - half > TILE_BARREL and CREW_Z - .86 > S_TANK_TOP and CREW_Z + .86 < S_NOSE, f"the port is wholly on the cabin's bare steel, {CREW_AZ - half - TILE_BARREL:.0f} degrees from the tiles")
    ok(-.3 < np.sqrt(R * R - .86 ** 2) - R - .1 and IN_C - .22 > 0, "its collar is sunk in the hull all the way round, and nothing of the hull shows in the ring"); back = tunnel().arrays()[0][:, 0].min() + TRAVEL; ok(back < .1, "slid out, the tube still reaches back into its collar")
    dll = os.path.join(GD, "Plugins", "StarshipCrew.dll"); t = open(os.path.join(GD, "Parts", PORT, PORT + ".cfg")).read(); raw = open(dll, "rb").read(); ok(b"ModuleCrewTunnel" in raw and "ModuleCrewTunnel" in t and f"travel = {TRAVEL}" in t, "the plugin has the sliding part's module")
SHARE = r"""using System; using StarshipRefuel; class T { static void Main(string[] a) { var I = System.Globalization.CultureInfo.InvariantCulture; int n = (a.Length - 1) / 2; var x = new double[n]; var y = new double[n];
 for (int i = 0; i < n; i++) { x[i] = double.Parse(a[1 + 2 * i], I); y[i] = double.Parse(a[2 + 2 * i], I); } foreach (double f in Physics.Share(x, y, double.Parse(a[0], I))) Console.Write(f.ToString("R", I) + " "); }}"""
def settling():
    """can the thrusters still push all three ships straight along the tanks, so that the fuel settles and the ships don't turn?"""
    if not (shutil.which("mcs") and shutil.which("mono")): return print("skipped: the settling push (needs Mono)")
    d = tempfile.mkdtemp(); open(d + "/t.cs", "w").write(SHARE); subprocess.run(["mcs", "-out:" + d + "/t.exe", d + "/t.cs", os.path.join(HERE, "../../starship-refuel/src/Physics.cs")], check=True); jet = [np.array(pol(R, a, z)) for a in parts.SHIP_RCS[0] for z in parts.SHIP_RCS[1]]; worst = 0
    for mc, mt, ml in ((200, 250, 150), (900, 160, 150), (400, 900, 400), (1700, 160, 1700)):                          # t: crewed ship, tanker or depot, lander
        J = np.array(jet + [np.array((-sh.AXES - p[0], -p[1], p[2])) for p in jet] + [docked(p) for p in jet]); com = (mt * np.array((-sh.AXES, 0, 20)) + ml * docked(np.array((0, 0, 20.))) + mc * np.array((0, 0, 20))) / (mc + mt + ml); r = (J - com)[:, :2]; want = (mc + mt + ml) * 1e-4 * stats.G
        f = np.array([float(x) for x in subprocess.run(["mono", d + "/t.exe", repr(want)] + [repr(float(x)) for x in r.ravel()], check=True, capture_output=True, text=True).stdout.split()]); off = float(np.hypot(*(f @ r)) / want); worst = max(worst, off); assert f.min() >= 0 and f.max() < 12, f
    shutil.rmtree(d); res["push_off_centre_m"] = round(worst, 2); ok(worst < .5, f"with all three docked the settling push goes {worst:.2f} m from the centre of mass at worst, no thruster over {f.max():.1f} of 12 kN")
def docking():
    """flights of the game's own docking code, with the lander's and this ship's port places"""
    if not (shutil.which("mcs") and shutil.which("mono")): return print("skipped: simulated dockings (need Mono)")
    d = tempfile.mkdtemp(); s = os.path.join(HERE, "../../starship-refuel/src"); subprocess.run(["mcs", "-nowarn:219,414", "-out:" + d + "/d.exe", s + "/DockSim.cs", s + "/Dock.cs"], check=True); jobs = {m: subprocess.Popen(["mono", d + "/d.exe", "300", "1", m], stdout=subprocess.PIPE, text=True) for m in ("crew", "both")}
    for m, t in (("crew", "lander and crewed ship"), ("both", "a third ship joining two docked ones")): o = jobs[m].communicate()[0]; last = o.strip().splitlines()[-1]; res["dockings_" + m] = last; print(last); ok(jobs[m].returncode == 0 and last.startswith("300 of 300"), "every simulated docking worked: " + t)
    shutil.rmtree(d)
if __name__ == "__main__": crafts(); files(); petals(); port_place(); settling(); clearance(); docking(); json.dump(res, open(os.path.join(OUT, "check.json"), "w"), indent=1); print("all checks passed")
