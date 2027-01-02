"""Checks V4's Moon lander and depot outside the game: rocket files, weights, tank room, does it stand, do docked hulls clear each other.   python checkmoon4.py   (run make4.py and makemoon4.py first; about 20 seconds)"""
import json, re
import makemoon4 as b; from makemoon4 import *
from math import atan2, cos, pi, sin, radians
quat = L.quat; get, vec, name_of = m.get, m.vec, m.name_of; ok = lambda c, t: (_ for _ in ()).throw(AssertionError(t)) if not c else print("  ok  " + t); res = {}
def crafts():
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")):
        T = stats.table(w); t = stats.TUNE[w]; back = {n: p for p, n in k.NAME.items()}
        for n, kind in b.CRAFTS:
            f = n + " Earth" * (w == "earth"); C = m.parse(open(os.path.join(OUT, folder, f + ".craft")).read()); allp = [v for a, v in C if a == "PART"]; ps = {get(v, "part"): v for v in allp}; kids = [e[1] for v in allp for e in v if e[0] == "link"]
            assert len(ps) == len(allp) == len({get(v, "persistentId") for v in allp}) and sorted(kids) == sorted(set(ps) - {get(allp[0], "part")}), f
            count = {}
            for u, v in ps.items():
                p = back[name_of(v)]; count[p] = count.get(p, 0) + 1; cfg = [os.path.join(ROOT, d, name_of(v).split(".")[0], "Parts", p, p + ".cfg") for d in ("starship-v4/out/GameData", "starship-mod/out/KSP/GameData", "starship-refuel/out/GameData", "starship-moon/out/GameData")]
                txt = open(next(c for c in cfg if os.path.exists(c))).read(); assert f"name = {name_of(v)}\n" in txt, name_of(v)          # the part exists in the game files
                for e in v:
                    if e[0] == "link": assert np.abs(vec(get(v, "pos")) + quat(vec(get(v, "rot"))) @ vec(get(ps[e[1]], "attPos0")) - vec(get(ps[e[1]], "pos"))).max() < 1e-3, (f, u, e[1])
                    if e[0] == "attN":
                        q = e[1].split("_"); node = q[0].split(",")[0]; to = "_".join(e[1].split(",")[1].split("_")[:2]); assert f"node_stack_{node} = " in txt, (f, u, node)
                        if to.startswith("Null"): continue
                        o = [g[1].split("_") for g in ps[to] if g[0] == "attN" and g[1].split(",")[1].startswith(u)]; assert len(o) == 1, (u, to); at = lambda v_, s: vec(get(v_, "pos")) + quat(vec(get(v_, "rot"))) @ [float(x) for x in s.split("|")]; assert np.abs(at(v, q[2]) - at(ps[to], o[0][2])).max() < 1e-3, (f, u, to)
            want = dict(lander=dict(lander_nose=1, lander_cabin=1, lander_ring=1, lander_tank=1, lander_engine=1, lander_leg=4, port_drogue=1), depot=dict(depot_nose=1, depot_bay=1, depot_tank=1, depot_engine=1, port_drogue=1, port_probe_big=1))[kind]
            for p, c in {**want, "raptor_sl": 3, "raptor_vac": VAC_N, "boost_tank": 1, "boost_cluster": 1, "ship_tank": None, "ship_engine": None, "ship_leg": None, "ship_flap_aft": None}.items(): assert count.get(p) == c, (f, p, count.get(p))
            aft = next(v for v in allp if back[name_of(v)] == kind + "_engine"); skirt = vec(get(aft, "pos"))[1] - S_ENG_TOP; full = lambda v: T[back[name_of(v)]]["mass"] + .005 * sum(float(get(e[1], "amount")) for e in v if e[0] == "RESOURCE" and get(e[1], "name") in ("LiquidFuel", "Oxidizer")); top = [v for v in allp if vec(get(v, "pos"))[1] > skirt - .1]
            ship, all_ = sum(map(full, top)), sum(map(full, allp)); mine = moon4.dry(w) + t["ship_prop"] if kind == "lander" else moon4.depot_dry(w) + t["ship_prop"] + CARGO; ok(abs(ship - mine) < .5, f"{f}: {len(ps)} parts, joints meet, ship {ship:.0f} t as in the sums")
            twr = 33 * t["sl"]["sl"] / all_ / 9.80665; F = (3 * t["sl"]["sl"] * t["sl"]["isp"][0] / t["sl"]["isp"][1] + VAC_N * t["vac"]["vac"]) / ship / 9.80665; ok(twr > 1.2 and F > .7, f"{all_:.0f} t at lift-off, pushes {twr:.2f} times its weight; the ship alone {F:.2f} times"); res[f] = dict(parts=len(ps), liftoff_t=round(all_), liftoff_twr=round(twr, 2), ship_t=round(ship), ship_twr=round(F, 2))
            if kind != "lander": continue
            foot = LEG * (ms.HX + fig.LEG_L * cos(radians(fig.LEG_DOWN))) + R + .02; hold = LEG * .8                          # middle of the foot; its edge is a metre further out
            for name, share in (("full tanks", 1), ("a third full", 1 / 3), ("40 t left", 40 / t["ship_prop"])):
                M = Z = 0
                for v in top:
                    p = back[name_of(v)]; z = k.CENTRE[p] if p in k.CENTRE and "raptor" not in p else vec(get(v, "pos"))[1] - skirt; q = T[p]["mass"] + T[p].get("prop", 0) * share; M += q; Z += q * z
                h = Z / M - GROUND; lean = np.degrees(atan2(foot * cos(pi / 4), h)); res[f][name] = dict(centre_of_mass_m=round(h, 1), tips_at_deg=round(float(lean), 1)); ok(lean > 12, f"{name}: centre of mass {h:.1f} m up, tips past {lean:.0f} degrees")
            g = 1.62 if w == "earth" else 1.63; most = moon4.dry(w) + t["ship_prop"] * .6 if w == "kerbin" else moon4.dry(w) + 200 + t["ship_prop"] * .15; ok(fig.THRUST * 18 / g > most * 1.3, f"landing engines hover up to {fig.THRUST * 18 / g:.0f} t; it lands with {most:.0f} t at most")      # shares left on touchdown, rounded up from moontrip.js
def files():
    src = open(os.path.join(ROOT, "starship-moon", "src", "StarshipMoon.cs")).read()
    for p in MINE:
        t = open(os.path.join(GD, "Parts", p, p + ".cfg")).read(); m.parse("\n".join(l for l in t.splitlines() if not l.startswith("//"))); mdl = re.search(r"model = (\S+)", t).group(1); assert any(os.path.exists(os.path.join(ROOT, d, mdl + ".mu")) for d in ("starship-v4/out/GameData", "starship-moon/out/GameData", "starship-refuel/out/GameData")), mdl
        assert "title = Starship V4" in t and " V3 " not in t.split("MODULE")[0].split("description")[0], p
        for n, body in re.findall(r"name = (ModuleMoon\w+)\n(.*?)\n\t}", t, re.S):
            for key in re.findall(r"(\w+) = ", body): assert re.search(r"\[KSPField\][^;]*\b" + key + r"\b", src.split("class " + n)[1].split("public class")[0]), (n, key)
    print("  ok  part files, models and plugin settings")
def room():
    a = pi * (R - .02) ** 2 * .88; T = stats.table("earth")
    for n, d, t in (("lander's main tank", TANK4 - S_ENG_TOP, T["lander_tank"]["prop"]), ("lander's ring", RING_TOP - TANK4, T["lander_ring"]["prop"]), ("depot's main tank", TANK_TOP - S_ENG_TOP, T["depot_tank"]["prop"]), ("depot's upper tank", S_NOSE - S_TANK_TOP, T["depot_bay"]["prop"])):
        ok(a * d > t or n.startswith("lander's main") or n.startswith("depot's main"), f"{n}: {t:.0f} t of fuel in room for {a * d:.0f} t")
    a3 = 1600 / ((S_TANK_TOP - S_ENG_TOP) * a); a4 = T["depot_tank"]["prop"] / ((TANK_TOP - S_ENG_TOP) * a); ok(a4 < a3, f"main tank {a4 * 100:.0f} % full by this sum, V3's {a3 * 100:.0f} % (its tanks reach down into the engine section)")
def stand():
    low = ms.leg_pose(1); F = low["foot"](np.array(ms.leg_foot().v)) * LEG; ok(abs(F[:, 2].min() + fig.LEG_Z - GROUND) < .01, f"soles level, {-GROUND:.1f} m below the skirt"); door = fig.DOOR_Z + UP - GROUND; ok(DROP > door - .2, f"door {door:.1f} m up, lift cable {DROP} m")
    res["lander"] = dict(height_m=round(SHIP_4 - GROUND, 1), door_m=round(door, 1), feet_apart_m=round(2 * float(F[:, 0].max() + R), 1), leg_reaches_when_folded_m=round(fig.LEG_Z + 8.3 * LEG, 1), dry_t={w: round(moon4.dry(w), 1) for w in ("kerbin", "earth")}); res["depot"] = dict(dry_t={w: round(moon4.depot_dry(w), 1) for w in ("kerbin", "earth")}, boil_t_a_day=m.BOIL["depot_tank"][0])
def clear():
    """smallest gap between docked hulls away from the ports, legs folded, arrays folded"""
    from scipy.spatial import cKDTree
    import shapes as sh; rot = lambda P, a: P @ np.array([[cos(radians(a)), sin(radians(a)), 0], [-sin(radians(a)), cos(radians(a)), 0], [0, 0, 1]])
    def pts(A):
        P, I = A[0], A[3]; q = np.random.default_rng(1); t = P[I]; ar = np.linalg.norm(np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]), axis=1); c = q.choice(len(t), 30000, p=ar / ar.sum()); r = q.random((30000, 2)); r = np.where(r.sum(1, keepdims=True) > 1, 1 - r, r); return t[c, 0] + r[:, :1] * (t[c, 1] - t[c, 0]) + r[:, 1:] * (t[c, 2] - t[c, 0])
    up = np.array((0, 0, UP)); low = lambda f: pts(f().arrays()); leg = np.concatenate([pts(a) * LEG for a in [ms.lander_leg().arrays(), ms.leg_beam().arrays(), ms.leg_foot().arrays()] + [ms.strut(i)[0].arrays() for i in range(3)]])
    lander = [low(ms.lander_nose) + up, low(ms.nose_cap) + up, low(ms.lander_cabin) + up, low(ms.lander_ring) + up, pts(moon4.tank_mesh()), low(ms.lander_engine)] + [pts(ms.solar_array(a).arrays()) + up for a in fig.ARRAYS] + [rot(leg, a) + np.array(parts.pol(R + .02, a, fig.LEG_Z)) for a in fig.LEGS]
    flaps = [pts(getattr(parts, p)().arrays()) + up for p in ("ship_flap_fl", "ship_flap_fr")] + [rot(pts(parts.ship_flap_aft().arrays()), a) for a in (0, 180)]
    tanker = [low(parts.ship_nose) + up, low(sh.ship_tanker) + up, pts(v4.mesh("ship_tank")), low(parts.ship_engine)] + flaps; depot = [low(sh.depot_nose) + up, low(sh.depot_bay) + up, pts(v4.mesh("ship_tank")), low(sh.depot_engine)]
    for a, A, c, B, side in (("depot", depot, "tanker", tanker, 180), ("depot", depot, "lander", lander, 0), ("lander", lander, "tanker", tanker, 180)):
        A, B = np.concatenate(A), np.concatenate(B); B = (rot(B, 180 if side == 180 and c == "tanker" else 180) + np.array((-sh.AXES, 0, 0))) if side == 180 else rot(B, 0) + np.array((sh.AXES, 0, 0)); d = float(cKDTree(A).query(B)[0].min()); res.setdefault("gap_m", {})[f"{a}-{c}"] = round(d, 2); ok(d > .3, f"{a} and {c} docked: {d:.2f} m between the hulls")
if __name__ == "__main__":
    moon4.setup(); print("rockets"); crafts(); files(); print("tanks"); room(); print("standing"); stand(); print("docked"); clear(); json.dump(res, open(os.path.join(OUT, "checkmoon4.json"), "w"), indent=1); print(json.dumps({q: res[q] for q in ("lander", "depot", "gap_m")})); print("all checks passed")
