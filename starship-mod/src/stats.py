"""Two sets of stats for the same models: 'kerbin' (plain KSP) and 'earth' (Real Solar System).  python stats.py -> table + checks.
Tonnes, kN, seconds. P = published/press figure, E = our estimate, D = our balance choice."""
from math import log
G = 9.80665; UNIT = .005; LF, OX = .45, .55          # stock fuel: 5 kg a unit
TUNE = dict(
    earth=dict(boost_prop=3650, boost_dry=275,       # P V3 fuel; empty mass is the P figure for older boosters
               ship_prop=1600, ship_dry=100, header=12,         # P V3 fuel; E empty mass (press gives 85 t for V2)
               sl=dict(sl=250 * G, isp=(350, 333), mass=1.72), vac=dict(vac=275 * G, isp=(380, 120), mass=2.5),   # P/E thrust and efficiency
               boost_reserve=350, ship_reserve=40, payload=100, need=9400),
    kerbin=dict(boost_prop=1500, boost_dry=300, ship_prop=450, ship_dry=180, header=12,                                        # D
               sl=dict(sl=1300, isp=(330, 300), mass=2.5), vac=dict(vac=1500, isp=(355, 100), mass=3.5),            # D
               boost_reserve=150, ship_reserve=50, payload=100, need=3400))
SHIP = dict(ship_nose=(1, 17), ship_payload=(1, 12), ship_tank=(1, 38), ship_engine=(1, 12), ship_flap_fl=(1, 3), ship_flap_fr=(1, 3), ship_flap_aft=(2, 5), ship_leg=(4, 1.25))   # number, share of the empty mass after engines
BOOST = dict(boost_top=(1, 18), boost_tank=(1, 56), boost_engine=(1, 14), grid_fin=(3, 2), boost_leg=(4, 1.5))
def table(world):
    """part -> dict(mass, prop)"""
    t = TUNE[world]; out = {"raptor_sl": dict(mass=t["sl"]["mass"]), "raptor_vac": dict(mass=t["vac"]["mass"]), "boost_cluster": dict(mass=33 * t["sl"]["mass"]), "thruster": dict(mass=.05)}
    for S, dry in ((SHIP, t["ship_dry"] - 3 * (t["sl"]["mass"] + t["vac"]["mass"])), (BOOST, t["boost_dry"] - 33 * t["sl"]["mass"])):
        total = sum(n * s for n, s in S.values())
        for p, (n, s) in S.items(): out[p] = dict(mass=round(dry * s / total, 3))
    out["ship_cabin"] = dict(out["ship_payload"]); out["ship_tank"]["prop"] = t["ship_prop"] - t["header"]; out["ship_nose"]["prop"] = t["header"];   # header tank: landing fuel in the nose keeps the belly flop level
    out["boost_tank"]["prop"] = t["boost_prop"]; return out
def units(prop): n = round(prop / UNIT / 100) * 100; return round(n * LF), round(n * OX)
def check(world):
    t = TUNE[world]; T = table(world); s, v = t["sl"], t["vac"]
    dry_s = sum(n * T[p]["mass"] for p, (n, _) in SHIP.items()) + 3 * (s["mass"] + v["mass"]); dry_b = sum(n * T[p]["mass"] for p, (n, _) in BOOST.items()) + 33 * s["mass"]
    slv = s["sl"] * s["isp"][0] / s["isp"][1]; ship = dry_s + t["ship_prop"] + t["payload"]; full = ship + dry_b + t["boost_prop"]
    ispb = s["isp"][1] * .3 + s["isp"][0] * .7; isps = 3 * (slv + v["vac"]) / (3 * slv / s["isp"][0] + 3 * v["vac"] / v["isp"][0])
    dv1 = G * ispb * log(full / (full - t["boost_prop"] + t["boost_reserve"])); dv2 = G * isps * log(ship / (ship - t["ship_prop"] + t["ship_reserve"]))
    land_b = dry_b + 20; land_s = dry_s + t["payload"] + 10
    return dict(liftoff_mass=round(full), liftoff_twr=round(33 * s["sl"] / full / G, 2), ship_twr=round(3 * (slv + v["vac"]) / ship / G, 2), dv_booster=round(dv1), dv_ship=round(dv2), dv_total=round(dv1 + dv2), dv_needed=t["need"], margin=round(dv1 + dv2 - t["need"]),
        booster_landing_twr_3eng=(round(.4 * 3 * s["sl"] / land_b / G, 2), round(3 * s["sl"] / land_b / G, 2)), ship_landing_twr_3eng=(round(.4 * 3 * s["sl"] / land_s / G, 2), round(3 * s["sl"] / land_s / G, 2)))
def rcfg(prop, tab="\t"):
    return "".join(f"{tab}RESOURCE\n{tab}{{\n{tab}\tname = {n}\n{tab}\tamount = {a}\n{tab}\tmaxAmount = {a}\n{tab}}}\n" for n, a in zip(("LiquidFuel", "Oxidizer"), units(prop)))
def earth_patch(names):
    """Module Manager patch. Without Module Manager, or without Real Solar System, KSP keeps the Kerbin stats."""
    import shield; T = table("earth"); o = ["// Written by stats.py. Real-Earth stats, used only when Real Solar System is installed."]
    for pid, n in names.items():
        o += [f"@PART[{n}]:NEEDS[RealSolarSystem]", "{", f"\t@mass = {round(T[pid]['mass'] - shield.less(pid), 3)}"]
        if "prop" in T[pid]:
            for r, a in zip(("LiquidFuel", "Oxidizer"), units(T[pid]["prop"])): o += [f"\t@RESOURCE[{r}]", "\t{", f"\t\t@amount = {a}", f"\t\t@maxAmount = {a}", "\t}"]
        o.append("}")
    return "\n".join(o) + "\n"
if __name__ == "__main__":
    for w in TUNE:
        c = check(w); print(w, c)
        assert c["margin"] > 500 and 1.2 < c["liftoff_twr"] < 1.9 and c["ship_twr"] > .8 and c["booster_landing_twr_3eng"][1] > 1.2 and c["ship_landing_twr_3eng"][1] > 1.2, w
    a, b = table("kerbin"), table("earth"); [print(f"{p:15s} {a[p]['mass']:8.2f} {b[p]['mass']:8.2f}") for p in a]
