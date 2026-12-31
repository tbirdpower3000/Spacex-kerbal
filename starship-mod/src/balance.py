"""Paper check of the belly flop: can the flaps hold Starship level and turn it both ways?  python balance.py
Drag = area x drag number of each part, side-on, from the drag figures KSP itself worked out (PartDatabase.cfg)."""
import stats
from math import cos, radians
# part -> (centre height in ship metres, side-on area m2, drag number); windward face
SIDE = dict(ship_nose=(44.6, 87.4, .757), ship_payload=(35.6, 49.5, .79), ship_tank=(20.1, 230, .78), ship_engine=(3.6, 65.8, .78))
FLAP = dict(fwd=(45.8, 15.6, .87, 2), aft=(7.8, 52.3, .977, 2))   # centre height, area, drag number, how many
CENTRE = dict(ship_nose=43.8, ship_payload=35.6, ship_tank=20.1, ship_engine=3.6, ship_flap_fl=45.9, ship_flap_fr=45.9, ship_flap_aft=7.8, ship_leg=4)
FOLD = 70
def com(world, tank_left, header, payload=0):
    T = stats.table(world); t = stats.TUNE[world]; m = [(n * T[p]["mass"], CENTRE[p]) for p, (n, _) in stats.SHIP.items()] + [(3 * t["sl"]["mass"] + 3 * t["vac"]["mass"], 2)]
    m += [(tank_left, 20.1), (header, 43.8), (payload, 35.6)]; M = sum(a for a, _ in m); return M, sum(a * z for a, z in m) / M
def torque(zc, fold_f, fold_a):
    a = [(z, s * c) for z, s, c in SIDE.values()] + [(z, n * s * c * cos(radians(f))) for (z, s, c, n), f in zip(FLAP.values(), (fold_f, fold_a))]
    return sum(k * (z - zc) for z, k in a), sum(k for _, k in a)       # + lifts the nose
if __name__ == "__main__":
    for w in ("kerbin", "earth"):
        h = stats.TUNE[w]["header"]; r = stats.TUNE[w]["ship_reserve"]
        for name, tank, head, pay in (("no fuel left", 0, 0, 0), ("header tank only", 0, h, 0), ("landing fuel", r - h, h, 0), ("landing fuel + 20 t cargo", r - h, h, 20), ("landing fuel + 100 t cargo", r - h, h, 100)):
            M, z = com(w, tank, head, pay); lo = torque(z, FOLD, 0); hi = torque(z, 0, FOLD); print(f"{w:7s} {name:26s} mass {M:5.0f} t  CoM {z:5.1f} m  nose down {lo[0]:7.0f}  nose up {hi[0]:7.0f} ", "OK" if lo[0] < 0 < hi[0] else "CAN'T HOLD")
