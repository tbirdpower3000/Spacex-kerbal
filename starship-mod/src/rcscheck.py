"""Paper check of the steering thrusters, using KSP's own rule for which nozzles fire (ModuleRCS): each nozzle opens by
how well its push matches the move plus the turn asked for, 0 to 1.   python rcscheck.py"""
import numpy as np, kspparts as k, stats, parts
from spec import *
def rockets(ship, tank, head=0, world="kerbin"):
    """nozzles (place, push direction), mass, centre of mass, rough turning inertia of one half; z along the hull"""
    _, rows = k.craft((1, 1, 1)); T = stats.table(world); h = BOOSTER_H if ship else 0; noz, m = [], []
    for r in rows:
        if r["ship"] != ship: continue
        p = r["pos"] - (0, 0, h)
        if r["pid"] == "thruster":
            a = np.radians(r["rot"]); Q = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]]) @ (np.diag((1, -1, -1)) if r["flip"] else np.eye(3))
            noz += [(p + Q @ (np.array((.17, 0, 0)) + np.array(d) * .57), -Q @ np.array(d, float)) for d in parts.JETS]
        c = np.array((0, 0, k.CENTRE[r["pid"]])) if r["pid"] in k.CENTRE and not r["pid"].startswith("raptor") else p; extra = tank if r["pid"].endswith("_tank") else head if r["pid"] == "ship_nose" else 0
        m.append((T[r["pid"]]["mass"], c)); m.append((extra, c))
    M = sum(a for a, _ in m); C = sum(a * c for a, c in m) / M; L = 52 if ship else 72
    I = sum(a * ((c - C) ** 2).sum() for a, c in m) + M * .5 * 20; return noz, M, C, (I, I, M * 18)
def fire(noz, C, move, turn):
    F = np.zeros(3); T = np.zeros(3); n = 0
    for p, d in noz:
        r = p - C; t = np.zeros(3)
        if any(turn): u = np.array(turn, float); q = r - u * (r @ u); t = np.cross(u, q / max(np.linalg.norm(q), 1e-9))
        g = min(1, max(0, d @ t) + max(0, d @ np.array(move, float)))
        if g > .05: F += g * k.RCS_KN * d; T += np.cross(r, g * k.RCS_KN * d); n += g
    return F, T, n
if __name__ == "__main__":
    for name, a in (("Starship, landing fuel", (True, 38, 12)), ("Starship, full", (True, 438, 12)), ("Super Heavy, coming home", (False, 150))):
        noz, M, C, I = rockets(*a); W = np.array((2000, 2000, 900) if a[0] else (1500, 1500, 1000)); print(f"\n{name}: {M:.0f} t, centre {C[2]:.1f} m, {len(noz)} nozzles")
        for s, v in (("forward", (0, 0, 1)), ("back", (0, 0, -1)), ("to heat shield", (1, 0, 0)), ("away from it", (-1, 0, 0)), ("left", (0, 1, 0)), ("right", (0, -1, 0))):
            F, T, n = fire(noz, C, v, (0, 0, 0)); g = F @ np.array(v); side = np.linalg.norm(F - g * np.array(v)); held = (abs(T) <= W).all()
            print(f"  {s:15s} {g:5.0f} kN {g / M:6.3f} m/s2  sideways slip {side / g:4.0%}  unwanted turn {np.abs(T).round()} kNm  wheels hold it: {held}  fuel {n * k.RCS_KN / k.RCS_ISP / 9.81 * 1000:4.0f} kg/s"); assert g > 0 and side / g < .02 and (held or not a[0]), (name, s)
        for s, i in (("pitch", 1), ("yaw", 0), ("roll", 2)):
            for sg in (1, -1):
                v = [0, 0, 0]; v[i] = sg; F, T, n = fire(noz, C, (0, 0, 0), v); assert T[i] * sg > 0
                print(f"  {s}{'+' if sg > 0 else '-'}  {T[i] * sg:6.0f} kNm {np.degrees(T[i] * sg / I[i]):5.2f} deg/s2, drift {np.linalg.norm(F) / M:.3f} m/s2")
