"""How fast each rocket turns by hand: degrees per second gained each second, and time for a quarter turn from rest to rest.   python turncheck.py"""
import numpy as np, kspparts as k, stats, rcscheck as c
from math import sin, radians, sqrt, degrees
kn = lambda n: n * k.thrust("kerbin", "sl")[1]
def inertia(ship, tank, head=0):
    """solid-drum tanks, shell-like dry parts, flaps and fins at their own distance"""
    _, rows = k.craft((1, 1, 1)); T = stats.table("kerbin"); m = []
    for r in rows:
        if r["ship"] != ship: continue
        cc = np.array((0, 0, k.CENTRE.get(r["pid"], 0))) + (0, 0, k.BOOSTER_H if ship else 0) if r["pid"] in k.CENTRE and not r["pid"].startswith("raptor") else r["pos"]
        e = tank if r["pid"].endswith("_tank") else head if r["pid"] == "ship_nose" else 0; big = cc[0] == 0 and cc[1] == 0; L = dict(ship_tank=25.6, boost_tank=57).get(r["pid"], 6)
        m += [(T[r["pid"]]["mass"], cc, 18 if big else 1, L), (e, cc, 10, L)]
    return m
def turn(m):
    M = sum(a for a, *_ in m); C = sum(a * p for a, p, *_ in m) / M
    return M, C, sum(a * (((p - C)[:2] ** 2).sum() + r) for a, p, r, _ in m), sum(a * ((p - C)[2] ** 2 + r / 2 + L * L / 12) for a, p, r, L in m)
S, B = lambda t: inertia(True, t, 12), lambda t: inertia(False, t)
if __name__ == "__main__":
    q = lambda T, I: f"{degrees(T / I):5.1f} deg/s2 ({2 * sqrt(radians(90) * I / T):4.0f} s)"; roll = lambda n, r, a: kn(n) * r * sin(radians(a))
    for name, m, eng, wold, wnew, rcs in (("Full stack, liftoff", S(438) + B(1500), "b", (1600, 2100, 1300), (1600 + 1900, 3500, 1900), 0), ("Starship after separation, engines on", S(400), "s", (600, 600, 300), (2000, 2000, 900), 1),
            ("Starship coasting, 400 t fuel", S(400), "", (600, 600, 300), (2000, 2000, 900), 1), ("Starship coming home, 50 t fuel", S(38), "", (600, 600, 300), (2000, 2000, 900), 1)):
        M, C, Ir, Ip = turn(m); arm = C[2] - (0 if eng == "b" else k.BOOSTER_H); gr = roll(10, 2.5, 8) + roll(3, 1.1, 8) if eng == "b" else roll(3, 1.05, 15) if eng else 0; gp = kn(13) * arm * sin(radians(8)) if eng == "b" else kn(3) * arm * sin(radians(15)) if eng else 0
        old = 1 if eng == "b" else 0; print(f"{name} ({M:.0f} t)\n   roll   was {q(wold[2] + gr * old, Ir)}  now {q(wnew[2] + gr, Ir)}  with RCS on {q(wnew[2] + gr + 238 * rcs, Ir)}\n   tip    was {q(wold[0] + gp * old, Ip)}  now {q(wnew[0] + gp, Ip)}  with RCS on {q(wnew[0] + gp + 534 * rcs, Ip)}")
