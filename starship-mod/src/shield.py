"""Heat shield settings for Starship's parts: which side is tiled (from the same shapes and limits as the pictures) and the backup layer."""
import numpy as np
from math import pi
from spec import *
import parts
RING_Z = dict(ship_tanker=(S_TANK_TOP, S_NOSE), ship_payload=(S_TANK_TOP, S_NOSE), ship_cabin=(S_TANK_TOP, S_NOSE), ship_tank=(S_ENG_TOP, S_TANK_TOP), ship_engine=(0, S_ENG_TOP))
BACKUP = dict(ship_tanker=150, ship_nose=300, ship_payload=150, ship_cabin=150, ship_tank=700, ship_engine=200, ship_flap_aft=120, ship_flap_fl=60, ship_flap_fr=60)   # E units of KSP's Ablator, 1 kg each, taken out of the part's own mass
SHAPE = dict(ship_flap_aft="flap", ship_flap_fl="flap", ship_flap_fr="flap", raptor_sl="engine", raptor_vac="engine", ship_leg="mounted", thruster="mounted")
STEEL = dict(raptor_sl=2400, raptor_vac=2400, thruster=2400)          # engines and thrusters take more than the hull
EARTH = dict(tileHeat=.02, tileGlow=.01)                             # the real Earth's return is far hotter in KSP's sums
def rings(pid):
    if pid in RING_Z: a, b = RING_Z[pid]; o = [(0, 2 * pi * R * (b - a), TILE_BARREL)]; return o + ([(-1, pi * R * R, 0)] if pid == "ship_engine" else [])
    if pid != "ship_nose": return []
    z = np.r_[S_NOSE, TILE_STEP, np.linspace(TILE_STEP, 50.6, 6)[1:], np.linspace(50.6, SHIP_H, 4)[1:]]; r = [parts.ogive(v) for v in z]; o = []
    for z0, z1, r0, r1 in zip(z, z[1:], r, r[1:]):
        s = np.hypot(z1 - z0, r1 - r0); o.append(((r0 - r1) / s, pi * (r0 + r1) * s, TILE_BARREL if z1 <= TILE_STEP + 1e-6 else TILE_NOSE if z1 <= 50.6 + 1e-6 else 180))
    return o
def modules(pid):
    if pid not in RING_Z and pid != "ship_nose" and pid not in SHAPE: return []
    b = [("name", "ModuleStarshipTiles"), ("shape", SHAPE.get(pid, "hull"))]
    if rings(pid): b.append(("rings", ", ".join(f"{x:.4g}" for r in rings(pid) for x in r)))
    if pid in STEEL: b.append(("steelLimit", STEEL[pid]))
    o = [("MODULE", b)]
    if pid in BACKUP: o.append(("RESOURCE", [("name", "Ablator"), ("amount", BACKUP[pid]), ("maxAmount", BACKUP[pid])]))
    return o
# ---- Real re-entry heat (HeatMath.cs): a few points on each part that stand for its whole surface. Everything that depends on the shape is worked out
# here, once, so the game only does one dot product, one power and two sums for a point.
LEE, TURN = .02, 1.2                                                 # as in HeatMath.cs
FLAP_CURVE, FLAP_RIM, FLAP_RIM_W = 3.5, 1.8, .3                      # guess: a flat flap heats like a 3.5 m curve, 1.8 times more on a .3 m rim
def surface(pid, fine=1):
    """The part's surface in small patches: which way each faces (along, belly, side), its share of a 1 m ball's heating, area, tile or steel"""
    if SHAPE.get(pid) == "flap": return np.array([(0, 1, 0, FLAP_RIM / FLAP_CURVE ** .5, .15, 1), (0, 1, 0, 1 / FLAP_CURVE ** .5, .35, 1), (0, -1, 0, 1 / FLAP_CURVE ** .5, .5, 0)])
    a, b = RING_Z.get(pid, (S_NOSE, SHIP_H)); o = []
    if pid == "ship_nose": t0 = np.arcsin((parts.NOSE_T - parts.NOSE_C) / parts.TIP_R); z = np.r_[np.linspace(a, a + parts.NOSE_T, int(120 * fine) + 1), a + parts.NOSE_C + parts.TIP_R * np.sin(np.linspace(t0, pi / 2, int(24 * fine) + 1)[1:])]      # the tip in spherical coordinates, the rest in cylindrical ones; they meet at NOSE_T
    else: z = np.linspace(a, b, 9)
    r = np.array([parts.ogive(v) for v in z]) if pid == "ship_nose" else np.full(len(z), R)
    for z0, z1, r0, r1 in zip(z, z[1:], r, r[1:]):
        s = np.hypot(z1 - z0, r1 - r0); n, f, m = (r0 - r1) / s, (z1 - z0) / s, (r0 + r1) / 2; tip = min(1, max(0, (parts.TIP_R * 1.6 - m) / parts.TIP_R))
        t = TILE_BARREL if z1 <= TILE_STEP + 1e-6 else TILE_NOSE if z1 <= 50.6 + 1e-6 else 180
        for az in np.arange(-180 + 3.75 / fine, 180, 7.5 / fine): u = np.radians(az); o.append((n, f * np.cos(u), f * np.sin(u), (.72 + .28 * tip) / max(m, parts.TIP_R) ** .5, 2 * pi * m * s / 48 / fine, abs(az) < t))      # .72: a cylinder against a ball, textbook
    return np.array(o)
def motions(tilts, rolls): return np.array([(np.cos(np.radians(t)), np.sin(np.radians(t)) * np.cos(np.radians(r)), np.sin(np.radians(t)) * np.sin(np.radians(r))) for t in tilts for r in rolls])
def heating(s, v): return s[:, 3] * (LEE + (1 - LEE) * np.clip(v @ s[:, :3].T, 0, None) ** TURN)      # one row for a direction of motion, one column for a patch
def points(pid, hot=5, mean=3, bare=2):
    """Picks the points: `hot` that find the hottest tile whichever way the belly is turned, `mean` more so that a weighted sum gives the average over
    all tiles (a surface integral done with a few points, as in Gauss's rule), and `bare` for the steel. The sum is fitted to heat^(1/4), because that
    is what the skin's temperature goes with."""
    from scipy.optimize import nnls
    s = surface(pid); s[:, 4] /= s[:, 4].sum(); g = heating(s, motions(range(40, 96, 5), range(-30, 31, 10))) ** .25; o = []
    def few(group, first, n):
        own = s[group, 4].sum(); want = np.r_[g[:, group] @ s[group, 4], own * 3]; fit = lambda p: nnls(np.r_[g[:, p], np.full((1, len(p)), 3.)], want); pick = list(first)
        for _ in range(n): pick.append(int(min(group[np.unique(np.linspace(0, len(group) - 1, 400).astype(int))], key=lambda j: fit(pick + [j])[1])))
        w, _ = fit(pick); return list(zip(pick, w * own / w.sum()))
    T, S = np.flatnonzero(s[:, 5] > .5), np.flatnonzero(s[:, 5] <= .5)
    if len(T) <= hot + mean: o = [(i, s[i, 4]) for i in T]
    else:
        top = g[:, T].max(1); now = np.zeros(len(g)); first = []
        for _ in range(hot):
            miss = top[:, None] - np.maximum(now[:, None], g[:, T]); first.append(T[int((miss.max(0) + .1 * miss.mean(0)).argmin())]); now = np.maximum(now, g[:, first[-1]])
        o = few(T, first, mean)
    if len(S): o += few(S, [S[np.argmax(s[S, 3] - s[S, 1])]], bare - 1) if len(S) > 1 else [(S[0], s[S[0], 4])]      # the first is the one that suffers when the ship falls the wrong way round
    return [(*s[i, :4], float(w), int(s[i, 5])) for i, w in o]
def area(pid): return dict(ship_flap_aft=2 * 45., ship_flap_fl=2 * 15., ship_flap_fr=2 * 15.).get(pid) or float(surface(pid)[:, 4].sum())      # m2, both sides
def real(pid):
    """Settings that switch the real heat on. Only hull parts and flaps have points"""
    return dict(tileLimit=1978, steelLimit=1670, points=", ".join(f"{x:.3g}" for p in points(pid) for x in p), area=f"{area(pid):.4g}") if pid in RING_Z or pid == "ship_nose" or SHAPE.get(pid) == "flap" else {}
def less(pid): return BACKUP.get(pid, 0) * .001
def earth(names):
    return "\n".join(f"@PART[{n}]:HAS[@MODULE[ModuleStarshipTiles]]:NEEDS[RealSolarSystem]\n{{\n\t@MODULE[ModuleStarshipTiles]\n\t{{\n" + "".join(f"\t\t%{k} = {v}\n" for k, v in EARTH.items()) + "".join(f"\t\t%{k} = {v}\n" for k, v in real(p).items()) + "\t}\n}" for p, n in names.items() if modules(p)) + "\n"
if __name__ == "__main__":
    for p in ("ship_nose", "ship_tank", "ship_engine"): print(p, [tuple(round(float(x), 2) for x in r) for r in rings(p)])
