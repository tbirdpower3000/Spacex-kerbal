"""Every lamp and lit window on Starship and its versions: one list for the game (config text) and the pictures.
python lights.py add <folder>...   puts the module into ready-made part configs, exactly where kspparts.config() writes it.
Real metres, ship z. Side 90 (+y) is the pilot's left with the heat shield down, so red goes there and green opposite.
What is real: red, green and flashing white follow SpaceX's Dragon (https://www.wikiwand.com/en/Navigation_light). Nothing published was found
about lamps on Starship itself, so their places, the landing lights and the lit windows are our own idea (D)."""
import sys, os, glob, numpy as np
from math import cos, sin, radians, atan2
from spec import *; import parts
RED, GREEN, WHITE, WARM = (1, .06, .04), (.05, 1, .18), (1, 1, 1), (1, .8, .52)
BAY = ("ship_payload", "ship_cabin", "ship_tanker", "depot_bay", "lander_cabin"); AFT = ("ship_engine", "depot_engine", "lander_engine"); NOSE = ("ship_nose", "depot_nose", "lander_nose")
TWIN = {**{p: "ship_payload" for p in BAY}, **{p: "ship_engine" for p in AFT}, **{p: "ship_nose" for p in NOSE}}
LANDER_WIN = [(a, 41.6, .62, .95) for a in (-54, -36, -18, 0, 18, 36, 54)] + [(a, 44.6, .5, .7) for a in (-30, 0, 30)] + [(a, 36.95, .7, .7) for a in (-62, -46, -30, 30, 46, 62, 180)]      # same as starship-moon/src/moonshapes.py WIN
def wall(az, z):
    """point on the hull and the way it faces"""
    r = lambda h: parts.ogive(h) if h > S_NOSE else R
    k = (r(z + .05) - r(z - .05)) / .1 if z > S_NOSE + .1 else 0; n = np.array(parts.pol(1, az, -k), float); return np.array(parts.pol(r(z), az, z), float), n / np.linalg.norm(n)
def spot(az, z, down, reach, angle, power):
    """down: degrees below straight out"""
    p, n = wall(az, z); d = np.array(parts.pol(cos(radians(down)), az, -sin(radians(down)))); return dict(kind="spot", pos=p + n * .24, n=n, dir=d, col=(1, .96, .88), reach=reach, angle=angle, power=power, size=.16)
def mark(az, z, col, kind="mark"): p, n = wall(az, z); return dict(kind=kind, pos=p + n * .02, n=n, dir=n, col=col, reach=0, angle=0, power=1, size=.1)
def lamps(pid):
    if pid in NOSE: return [mark(180, 46.5, WHITE, "flash")]
    if pid in AFT:
        o = [mark(112, 7.0, RED), mark(248, 7.0, GREEN), mark(180, 7.0, WHITE)]
        if pid == "depot_engine": return o + [spot(a, 6.8, 20, 60, 80, 1.6) for a in (32, 148, 212, 328)]                # stays in orbit: these light the ship being filled
        return o + [spot(a, 6.8, 78, 250, 70, 2.6) for a in ((148, 212, 27, 333) if pid == "lander_engine" else (148, 212))]
    if pid in BAY:
        o = [mark(112, 38.0, RED), mark(248, 38.0, GREEN)] + [spot(a, 37.9, 25, 120, 80, 1.6) for a in (150, 210)]        # tower, or the ship you dock with
        if pid == "depot_bay": o += [spot(a, 37.9, 25, 120, 80, 1.6) for a in (30, 330)]
        if pid == "lander_cabin": o += [spot(a, 37.9, 65, 120, 70, 2.0) for a in (16, 344)]                              # over the lift
        return o
    return []
def panes(pid):
    """lit windows: (point, facing, width, height, corner radius)"""
    if pid == "ship_cabin": w = [(115 + 13 * k, 36.9, .7, .7, .35) for k in range(11)] + [(a, 34.6, .7, .7, .35) for a in (128, 143, 217, 232)]      # as painted in textures.py
    elif pid in ("lander_nose", "lander_cabin"): w = [(a, z, x - .04, y - .04, .16) for a, z, x, y in LANDER_WIN if (z > S_NOSE) == (pid == "lander_nose")]
    else: return []
    P = [(*wall(a, z), x, y, c, parts.ogive(z) if z > S_NOSE else R) for a, z, x, y, c in w]
    if pid == "ship_cabin": p, n = wall(180, 34.975); P.append((p + n * .19, n, .32, .33, .02, R))      # the hatch's own small window
    return P
def module(pid):
    L, P = lamps(pid), panes(pid)
    if not L and not P: return []
    o = np.array(parts.ORIGIN[TWIN[pid]], float); v = lambda a: ",".join("%.3f" % x for x in np.asarray(a, float)[[0, 2, 1]]); c = lambda a: ",".join("%g" % x for x in a); body = [("name", "ModuleStarshipLights")]
    if L: body.append(("lamps", " ; ".join("|".join((l["kind"], v((l["pos"] - o) * SCALE), v(l["n"]), v(l["dir"]), c(l["col"]), "%g,%g,%g,%g" % (l["reach"], l["angle"], l["power"], l["size"]))) for l in L)))
    if P: body.append(("windows", " ; ".join("|".join((v((p - o) * SCALE), v(n), "%g,%g,%g,%.3f" % (w, h, k, r))) for p, n, w, h, k, r in P))); body.append(("windowColour", c(WARM)))
    body.append(("power", round(.02 + .1 * sum(l["kind"] == "spot" for l in L) + .01 * len(P), 2))); return [("MODULE", body)]
if __name__ == "__main__" and sys.argv[1] == "add":
    import kspparts as k
    for f in sorted(q for d in sys.argv[2:] for q in glob.glob(os.path.join(d, "**", "*.cfg"), recursive=True)):
        pid = os.path.basename(f)[:-4]; t = open(f, newline="").read()
        if pid not in TWIN or "ModuleStarshipLights" in t: continue
        assert t.endswith("\n}\n"), f; open(f, "w", newline="").write(t[:-2] + "\n".join(k.block(a, b) for a, b in module(pid)) + "\n}\n"); print("lights added:", pid)
