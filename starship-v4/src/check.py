"""Checks Starship V4 outside the game: rocket files, weights, nozzle room, tank room, the belly flop, and what it carries.   python check.py   (run make4.py first; about 10 seconds)
Then sets V4 beside what Musk and SpaceX have said, with the simulated flights that sim4.py left in ../flights.json."""
import json, os, sys, numpy as np
from math import cos, radians, pi, sin
import v4, stats; from v4 import *
import balance as bal
OUT = os.path.join(HERE, "..", "out"); FLIGHTS = os.path.join(HERE, "..", "flights.json")
quat = lambda q: (lambda x, y, z, w: np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]))(*q)
get, vec, name_of = m.get, m.vec, m.name_of
def crafts():
    """every part is known, joined once, and where its parent says; weights as in v4.py"""
    back = {n: p for p, n in k.NAME.items()}; rows = []
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")):
        T = m.table(w); t = stats.TUNE[w]
        for f in sorted(os.listdir(os.path.join(OUT, folder))):
            if "Moon Lander" in f or "Depot" in f: continue      # checkmoon4.py checks those
            C = m.parse(open(os.path.join(OUT, folder, f)).read()); ps = {get(v, "part"): v for a, v in C if a == "PART"}; kids = [e[1] for v in ps.values() for e in v if e[0] == "link"]
            assert len(kids) == len(set(kids)) == len(ps) - 1 and set(kids) <= set(ps), f; ids = [get(v, "persistentId") for v in ps.values()]; assert len(set(ids)) == len(ids)
            for u, v in ps.items():
                assert name_of(v) in back or "port" in name_of(v), name_of(v)
                for e in v:
                    if e[0] == "link": c = ps[e[1]]; assert np.abs(vec(get(v, "pos")) + quat(vec(get(v, "rot"))) @ vec(get(c, "attPos0")) - vec(get(c, "pos"))).max() < 1e-3, (f, u, e[1])
            n = {}
            for v in ps.values(): n[name_of(v)] = n.get(name_of(v), 0) + 1
            for p, c in (("raptor_vac", VAC_N), ("raptor_sl", 3), ("ship_tank", 1), ("boost_tank", 1), ("boost_cluster", 1)): assert n.get(k.NAME[p]) == c, (f, p, n)
            y = [vec(get(v, "pos"))[1] for v in ps.values()]; mass = sum(T[back[name_of(v)]]["mass"] if name_of(v) in back else .1 for v in ps.values()) + .005 * sum(float(get(e[1], "amount")) for v in ps.values() for e in v if e[0] == "RESOURCE" and get(e[1], "name") in ("LiquidFuel", "Oxidizer"))
            twr = 33 * t["sl"]["sl"] / mass / 9.80665; rows.append((f[:-6], len(ps), round(mass), round(twr, 2))); print("  %-28s %3d parts, %5.0f t at lift-off, pushes %.2f times its weight" % rows[-1]); assert twr > 1.2 and max(y) - min(y) < 151
    return rows
def files():
    for r, _, fs in os.walk(os.path.join(OUT, "GameData")):
        for f in fs:
            if f.endswith(".cfg"):
                t = open(os.path.join(r, f)).read(); assert t.count("{") == t.count("}"), f; m.parse("\n".join(l for l in t.splitlines() if not l.startswith("//")))
                if "Patches" not in r: assert "name = StarshipV4." in t and "StarshipV3.ship" not in t.split("MODULE")[0], f
def nozzles():
    """room between the nine bells with the three centre ones swung as far as they go, each the worst way, and to the skirt"""
    bell = {}
    for e in ("raptor_sl", "raptor_vac"): P = getattr(parts, e)().arrays()[0]; bell[e] = P[P[:, 2] < P[:, 2].min() + (P[:, 2].max() - P[:, 2].min()) * .75]
    top = k.SL_TOP; turn = lambda P, a, d: (P - (0, 0, top)) @ np.array([[1 - (1 - cos(a)) * d[0] ** 2, -(1 - cos(a)) * d[0] * d[1], -sin(a) * d[0]], [-(1 - cos(a)) * d[0] * d[1], 1 - (1 - cos(a)) * d[1] ** 2, -sin(a) * d[1]], [sin(a) * d[0], sin(a) * d[1], cos(a)]]).T + (0, 0, top)
    from scipy.spatial import cKDTree
    vac = [bell["raptor_vac"] + np.array(q) for _, e, _, q in k.SHIP_ENG if e == "raptor_vac"]; sl = [np.array(q) for _, e, _, q in k.SHIP_ENG if e == "raptor_sl"]; V = cKDTree(np.concatenate(vac)); near = 9
    for q in sl:
        for a in range(0, 360, 15): d = (cos(radians(a)), sin(radians(a))); near = min(near, V.query(turn(bell["raptor_sl"], radians(GIMBAL), d) + q)[0].min())
    side = min(cKDTree(vac[i]).query(vac[(i + 1) % 6])[0].min() for i in range(6)); wall = R - max(np.hypot(p[:, 0], p[:, 1]).max() for p in vac)
    print(f"  nozzles: {near:.2f} m from a swung centre bell to a vacuum bell, {side:.2f} m between vacuum bells, {wall:.2f} m to the skirt"); assert near > .02 and side > .1 and wall > .02
def room():
    """the extra length has to hold the extra fuel: liquid methane and oxygen at 3.6 to 1, chilled, about 0.88 t a cubic metre"""
    area = pi * (R - .02) ** 2; e, o = stats.TUNE["earth"], V3["earth"]
    for n, d, more in (("ship", UP, e["ship_prop"] - o["ship_prop"]), ("booster", BUP, e["boost_prop"] - o["boost_prop"])): print(f"  {n}: {d:.1f} m longer holds {area * d * .88:.0f} t, needs {more} t"); assert area * d * .88 > more
def arms():
    """hanging in the tower's arms, the longer ships still have to clear the launch mount below"""
    sys.path.insert(0, os.path.join(ROOT, "starbase-jsc", "src")); import figures as fig; rail = 96.9      # Tower.Rail in Autopilot.cs: the arms' height
    for n, foot in (("booster", rail - k.PIN_Z - BUP), ("ship", rail - k.HOLD_Z - UP)): print(f"  caught {n} hangs {foot - fig.DECK_Z:.1f} m above the launch mount"); assert foot - fig.DECK_Z > 1.5
def flop():
    """can the flaps still hold the longer ship level on the way down? V3's sum (balance.py) with everything above the tank moved up"""
    top = ("ship_nose", "ship_payload", "ship_flap_fl", "ship_flap_fr"); mid = (S_ENG_TOP + TANK_TOP) / 2; Z = {p: z + UP * (p in top) for p, z in bal.CENTRE.items()}; Z["ship_tank"] = mid
    S = {p: (z + UP * (p in top), a, c) for p, (z, a, c) in bal.SIDE.items()}; S["ship_tank"] = (mid, bal.SIDE["ship_tank"][1] * (TANK_TOP - S_ENG_TOP) / (S_TANK_TOP - S_ENG_TOP), bal.SIDE["ship_tank"][2]); f, a = bal.FLAP["fwd"], bal.FLAP["aft"]
    for w in ("kerbin", "earth"):
        T = table(w); t = stats.TUNE[w]; said = []
        for name, tank, head, pay in (("empty", 0, 0, 0), ("landing fuel", t["ship_reserve"] - t["header"], t["header"], 0), ("and 20 t cargo", t["ship_reserve"] - t["header"], t["header"], 20), ("and 40 t cargo", t["ship_reserve"] - t["header"], t["header"], 40)):
            M = [(n * T[p]["mass"], Z[p]) for p, (n, _) in stats.SHIP.items()] + [(3 * t["sl"]["mass"] + VAC_N * t["vac"]["mass"], 2), (tank, mid), (head, 43.8 + UP), (pay, 35.6 + UP)]; z = sum(x * y for x, y in M) / sum(x for x, _ in M)
            q = lambda ff, fa: sum(s * c * (h - z) for h, s, c in S.values()) + f[3] * f[1] * f[2] * cos(radians(ff)) * (f[0] + UP - z) + a[3] * a[1] * a[2] * cos(radians(fa)) * (a[0] - z); ok = q(bal.FOLD, 0) < 0 < q(0, bal.FOLD); said.append(f"{name}: {'holds' if ok else 'CANNOT HOLD'}"); assert ok or name in ("empty", "and 40 t cargo"), (w, name)
        print(f"  belly flop, {w}: " + ", ".join(said))
def compare():
    F = json.load(open(FLIGHTS)); L = {(x["world"], x["cargo_t"]): x for x in F["launches"]}; x = L["earth", 200]; keep = stats.TUNE["earth"]["ship_reserve"] - 12; give = 200 + x["ship_fuel_left_t"] - keep; g = 9.80665; e = stats.TUNE["earth"]
    rows = [("height, m", 150, SHIP_4 + BOOST_4), ("booster's push, tf", 10000, round(33 * e["sl"]["sl"] / g)), ("ship's push, tf", 2700, round((3 * e["sl"]["sl"] + 6 * e["vac"]["vac"]) / g)), ("payload to orbit, t", "200 or more", round(give)), ("fuel a tanker delivers, t", "more than 200", round(give)), ("booster comes back", "caught", x["booster"]), ("ship comes back", "caught", F["ship_home"])]
    print("  %-28s %-16s %s" % ("real Earth", "SpaceX or Musk", "ours, simulated")); [print("  %-28s %-16s %s" % r) for r in rows]
    k3 = L["kerbin", 200]; print(f"  Kerbin: a tanker delivers {200 + k3['ship_fuel_left_t'] - (stats.TUNE['kerbin']['ship_reserve'] - 12):.0f} t, booster {k3['booster']}"); assert give > 0
if __name__ == "__main__":
    v4.setup(); print("rockets"); crafts(); files(); print("shape"); nozzles(); room(); arms(); flop(); print("against what has been said"); compare(); print("all checks passed")
