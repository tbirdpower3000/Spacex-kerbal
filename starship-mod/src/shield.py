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
def less(pid): return BACKUP.get(pid, 0) * .001
def earth(names):
    return "\n".join(f"@PART[{n}]:HAS[@MODULE[ModuleStarshipTiles]]:NEEDS[RealSolarSystem]\n{{\n\t@MODULE[ModuleStarshipTiles]\n\t{{\n" + "".join(f"\t\t%{k} = {v}\n" for k, v in EARTH.items()) + "\t}\n}" for p, n in names.items() if modules(p)) + "\n"
if __name__ == "__main__":
    for p in ("ship_nose", "ship_tank", "ship_engine"): print(p, [tuple(round(float(x), 2) for x in r) for r in rings(p)])
