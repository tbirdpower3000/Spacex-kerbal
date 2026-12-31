"""Checks made outside the game.  python check.py   (after makelander.py)"""
import os, json, re, struct, numpy as np
from math import log, pi, atan2
import makelander as b, mission; from makelander import *
res = {}; ok = lambda c, t: (_ for _ in ()).throw(AssertionError(t)) if not c else print("ok ", t)
def aa(deg, ax): a = np.radians(deg) / 2; ax = np.asarray(ax, float) / np.linalg.norm(ax); return np.r_[ax * np.sin(a), np.cos(a)]
def mul(a, c): return np.r_[a[3] * c[:3] + c[3] * a[:3] + np.cross(a[:3], c[:3]), a[3] * c[3] - a[:3] @ c[:3]]
inv = lambda q: q * (-1, -1, -1, 1); sw = lambda P: np.asarray(P, float)[..., [0, 2, 1]]
def rest(ax): x, y, z = sw(ax) / np.linalg.norm(ax); q = np.array([z, 0, -x, 1 + y]); return q / np.linalg.norm(q) if y > -.999 else np.array([1., 0, 0, 0])
def game(P, piv, ax, q, pos): return quat(mul(q, inv(rest(ax)))) @ (sw(P) - sw(piv)).T + np.asarray(pos)[:, None]      # what KSP shows: hinge turned to q and moved to pos
def moving():
    """the plugin's sums, redone here, must put every piece where the pictures have it"""
    P = np.random.default_rng(1).normal(size=(20, 3)) * 3; up = (0, 1, 0); worst = 0
    for t in (0, .3, .7, 1):
        pose = leg_pose(t); r = rest(AX); leg = mul(r, aa(-OPEN * t, up)); bq = mul(leg, inv(r)); H_, A_ = sw(HINGE), sw(ANKLE); foot = mul(mul(bq, r), aa(LEG_DOWN * t, up)); st = [strut(i) for i in range(3)]; top, low = sw(st[0][1]), sw(st[2][1]); l = H_ + quat(bq) @ (low - H_)
        d0, d1 = low - top, l - top; c = np.cross(d0, d1); q = np.r_[c, np.linalg.norm(d0) * np.linalg.norm(d1) + d0 @ d1]; q /= np.linalg.norm(q)
        for n, piv, ax, qq, pos in [("leg", HINGE, AX, leg, H_), ("foot", ANKLE, AX, foot, H_ + quat(bq) @ (A_ - H_))] + [(f"strut{i}", st[i][1], st[i][2], mul(q, rest(st[i][2])), (top, (top + l) / 2, l)[i]) for i in range(3)]: worst = max(worst, np.abs(game(P, piv, ax, qq, pos).T - sw(pose[n](P))).max())
    for n, piv, ax, deg, ours in [("cap", (-R_CAP, 0, CAP_Z), (0, 1, 0), CAP_TURN, -CAP_TURN), ("lift", L_PIV, L_AX, L_FOLD, -L_FOLD)] + [("array", pol(ARR_X, a, ARR_Z), (-sin(radians(a)), cos(radians(a)), 0), ARRAY_TURN, -90) for a in ARRAYS]: worst = max(worst, np.abs(game(P, piv, ax, mul(rest(ax), aa(deg, up)), sw(piv)).T - sw(spin(P, np.array(piv, float), np.array(ax, float), ours))).max())
    ok(worst < 1e-9, "moving pieces land where the pictures show them")
    low = leg_pose(1); L = np.linalg.norm(low["strut0"](np.array([S_TOP]))[0] - low["leg"](np.array([S_LOW]))[0]); ok(3 * STAGE > L + .3, f"strut reaches: {3 * STAGE:.1f} m of tube for {L:.1f} m"); f0 = np.linalg.norm(np.array(S_TOP) - S_LOW); ok(f0 >= STAGE - .08, f"strut folds into {f0:.2f} m")
    F = low["foot"](np.array(leg_foot().v)); ok(abs(F[:, 2].min() + LEG_Z - GROUND) < .01 and np.ptp(low["foot"](foot_col()[0])[8:, 2]) < 1e-6, f"soles level, {-GROUND:.2f} m below the skirt")
    res.update(skirt_above_ground_m=round(-GROUND, 2), door_above_ground_m=round(DOOR_Z - GROUND, 1), foot_circle_m=round(2 * float(F[:, 0].max() + R), 1), height_standing_m=round(SHIP_H - GROUND, 1))
    A = lift_mesh().arrays()[0]; ok(A[:, 0].max() < R + .45, "lift folds within %.2f m of the hull" % (A[:, 0].max() - R)); W = np.array([_ for _ in ms._lift().v]); s = R + LIFT[0]; ok(LIFT[1] / 2 < R * sin(radians(30)) - .95, "lift passes between the engine pods")
    for a in ARRAYS:
        Q = solar_array(a).arrays()[0]; ok(np.hypot(Q[:, 0], Q[:, 1]).min() > R + .1, f"array {a} folds clear of the hull")
def crafts():
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")):
        fn = os.listdir(os.path.join(OUT, folder))[0]; C = parse(open(os.path.join(OUT, folder, fn)).read()); allp = [v for a, v in C if a == "PART"]; ps = {get(v, "part"): v for v in allp}; T = table(w); back = {v: p for p, v in k.NAME.items()}
        ok(len(ps) == len(allp) and len({get(v, "persistentId") for v in allp}) == len(allp), f"{fn}: {len(ps)} parts, all ids different"); kids = [e[1] for v in allp for e in v if e[0] == "link"]; ok(sorted(kids) == sorted(set(ps) - {get(allp[0], "part")}), "every part hangs from one other")
        for u, v in ps.items():
            for e in v:
                if e[0] == "link": assert np.abs(vec(get(v, "pos")) + quat(vec(get(v, "rot"))) @ vec(get(ps[e[1]], "attPos0")) - vec(get(ps[e[1]], "pos"))).max() < 1e-3, (u, e[1])
                if e[0] == "attN":
                    n, to, x = e[1].split("_")[0].split(",")[0], e[1].split(",")[1].split("_"), e[1].split("_"); to = "_".join(to[:2])
                    if to.startswith("Null"): continue
                    here = vec(get(v, "pos")) + quat(vec(get(v, "rot"))) @ [float(q) for q in x[2].split("|")]; other = [g for g in ps[to] if g[0] == "attN" and g[1].split(",")[1].startswith(u)]; assert len(other) == 1, (u, to); there = vec(get(ps[to], "pos")) + quat(vec(get(ps[to], "rot"))) @ [float(q) for q in other[0][1].split("_")[2].split("|")]; assert np.abs(here - there).max() < 1e-3, (u, to, here, there)
        print("ok  joints meet"); skirt = vec(get(ps[next(u for u in ps if "landerEngine" in u)], "pos"))[1] - S_ENG_TOP; up = [v for v in allp if vec(get(v, "pos"))[1] > skirt - .1]; m = sum(T[back[name_of(v)]]["mass"] + T[back[name_of(v)]].get("prop", 0) for v in up); want = mission.dry(w) + stats.TUNE[w]["ship_prop"]; full = sum(T[back[name_of(v)]]["mass"] + T[back[name_of(v)]].get("prop", 0) for v in allp)
        ok(abs(m - want) < .3, f"lander weighs {m:.1f} t, same as the mission sums"); res[w] = dict(parts=len(ps), lander_t=round(m, 1), liftoff_t=round(full), liftoff_twr=round(33 * stats.TUNE[w]["sl"]["sl"] / full / 9.80665, 2)); ok(res[w]["liftoff_twr"] > 1.2, f"liftoff push/weight {res[w]['liftoff_twr']}")
        # does it stand up? height of the centre of mass with full and nearly empty tanks, and the lean it can take
        for name, frac in (("full tanks", 1.), ("40 t left", 40 / stats.TUNE[w]["ship_prop"])):
            M = Z_ = 0
            for v in up:
                p = back[name_of(v)]; z = vec(get(v, "pos"))[1] - skirt if p not in k.CENTRE else k.CENTRE[p] + (0 if "raptor" in p else 0); q = T[p]["mass"] + T[p].get("prop", 0) * frac; M += q; Z_ += q * z
            h = Z_ / M - GROUND; a = (res["foot_circle_m"] / 2 - 1) * cos(pi / 4); lean = np.degrees(atan2(a, h)); res[w][name] = dict(centre_of_mass_m=round(h, 1), tips_at_deg=round(float(lean), 1)); ok(lean > 12, f"{name}: centre of mass {h:.1f} m up, tips past {lean:.0f} degrees")
def files():
    from fnmatch import fnmatch
    for r_, _, fs in os.walk(GD):
        for f in fs:
            if f.endswith(".cfg"): t = open(os.path.join(r_, f)).read(); parse("\n".join(l for l in t.splitlines() if not l.startswith("//")))
            if f == "lander_nose.mu": raw = open(os.path.join(r_, f), "rb").read(); i = raw.index(b"\x0bdockingNode") + 12; v = struct.unpack_from("<7f", raw, i); ok(np.allclose(quat(v[3:]) @ (0, 0, 1), (0, 1, 0), atol=1e-6) and abs(v[1] - (PORT_Z - S_NOSE)) < 1e-4, "docking port faces out of the nose")
            if f == "lander_ring.mu": raw = open(os.path.join(r_, f), "rb").read(); ok(raw.count(b"\x0fthrustTransform") == 18, "18 landing engines")
    src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "StarshipMoon.cs")).read()
    for p in PARTS:                                 # every setting in the part files is one the plugin knows
        t = open(os.path.join(GD, "Parts", p, p + ".cfg")).read()
        for m_ in re.findall(r"name = (ModuleMoon\w+)\n(.*?)\n\t}", t, re.S):
            body = src.split("class " + m_[0])[1].split("public class")[0]
            for key in re.findall(r"(\w+) = ", m_[1]): assert re.search(r"\[KSPField\][^;]*\b" + key + r"\b", body), (m_[0], key)
    print("ok  part settings match the plugin")
    n = np.array(nozzles()); ok(np.abs(n[:, :2].mean(0)).max() < 1e-9, "landing engines push through the middle")
if __name__ == "__main__":
    moving(); crafts(); files()
    for w in ("kerbin", "earth"): d = mission.dry(w) + stats.TUNE[w]["ship_prop"]; g = mission.W[w]["mm"] / mission.W[w]["mr"] ** 2; res[w]["landing_engines_hover_up_to_t"] = round(THRUST * 18 / g)
    json.dump(res, open(os.path.join(OUT, "check.json"), "w"), indent=1); print(json.dumps(res, indent=1)); print("all checks passed")
