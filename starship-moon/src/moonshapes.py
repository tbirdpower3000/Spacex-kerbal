"""Shapes and textures of the Moon lander, in real metres (ship z: 0 at the skirt's bottom edge). Side 0 (+x) is the lift side, 180 the refueling side.
Moving pieces are drawn stowed. MOVES says how each one moves; the game plugin and the pictures use the same numbers."""
import sys, os, zlib, numpy as np
from math import radians, degrees, cos, sin, pi, hypot
from figures import *
sys.path.insert(0, os.environ.get("REFUEL_SRC") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "starship-refuel", "src"))
import parts, textures; from meshkit import *; from parts import ogive, hull, raceways; from shapes import housings
from dragcube import spin
UPZ = np.array((0, 0, 1.))
def turned(m, piv, ax, deg): m.v = [p for p in spin(np.array(m.v), np.array(piv, float), np.array(ax, float), deg)]; return m
def rails(m, z0, z1):                               # guide rails for the lift
    for y in (-1.0, 1.0): hexa(m, [(4.3, y - .07, z0), (R + .16, y - .07, z0), (R + .16, y + .07, z0), (4.3, y + .07, z0), (4.3, y - .07, z1), (R + .16, y - .07, z1), (R + .16, y + .07, z1), (4.3, y + .07, z1)], "steel")
# ---------------------------------------------------------------- hull sections
R_CAP = ogive(CAP_Z); PORT_Z = CAP_Z + .42
def _ogive(z0, z1, n): return [(max(.001, ogive(z)), z) for z in SHIP_H - (SHIP_H - z0) * (1 - np.linspace(0, 1, n)) ** 1.25 if z <= z1 + 1e-9]
def lander_nose():
    m = Mesh(); pr = [p for p in _ogive(S_NOSE, SHIP_H, 26) if p[1] < CAP_Z - .15] + [(R_CAP, CAP_Z)]; rev(m, pr, 72, hull=(S_NOSE, SHIP_H), caps=("steel_lt", False))
    rev(m, [(R_CAP, CAP_Z), (R_CAP - .1, CAP_Z), (R_CAP - .12, CAP_Z - .12), (.001, CAP_Z - .12)], 48, "plate")
    rev(m, [(.66, CAP_Z - .12), (.66, CAP_Z + .3), (.6, PORT_Z), (.42, PORT_Z), (.4, PORT_Z - .1), (.001, PORT_Z - .1)], 36, ("steel_lt", "steel", "dark", "dark", "plate"))     # docking port
    for k in range(3): a = 120 * k + 60; rbox(m, a, .42, .58, .22, PORT_Z, PORT_Z + .14, "steel_lt", r1t=.5, w1=.12)                                                        # guide petals
    tube(m, [(-R_CAP + .02, -.3, CAP_Z), (-R_CAP + .02, .3, CAP_Z)], .09, 12, "steel"); return m
def nose_cap():
    m = Mesh(); zs = np.linspace(CAP_Z, SHIP_H, 14); zs = SHIP_H - (SHIP_H - CAP_Z) * (1 - np.linspace(0, 1, 14)) ** 1.6; pr = [(max(.001, ogive(z)), z) for z in zs]; rev(m, pr, 48, hull=(S_NOSE, SHIP_H))
    rev(m, [(max(.001, ogive(z) - .06), z - .05) for z in zs[::-1]][1:] + [(R_CAP, CAP_Z)], 48, "white"); return m
def lander_cabin():
    m = hull(Mesh(), S_TANK_TOP, S_NOSE, top="white", bot="white"); housings(m, (140, 220), 34.5)
    rbox(m, 0, R - .3, R + .1, 2.6, DOOR_Z - .25, DOOR_Z + 2.45, "steel_lt", w1=2.5); rbox(m, 0, R, R + .11, 2.2, DOOR_Z, DOOR_Z + 2.15, "dark")                          # lift bay
    for y in (-.55, .55):                                                                                                                                                  # two airlock doors
        hexa(m, [(R, y - .42, DOOR_Z + .1), (R + .14, y - .42, DOOR_Z + .1), (R + .14, y + .42, DOOR_Z + .1), (R, y + .42, DOOR_Z + .1), (R, y - .42, DOOR_Z + 1.95), (R + .14, y - .42, DOOR_Z + 1.95), (R + .14, y + .42, DOOR_Z + 1.95), (R, y + .42, DOOR_Z + 1.95)], "white")
        tube(m, [(R + .13, y, DOOR_Z + 1.4), (R + .155, y, DOOR_Z + 1.4)], .16, 16, "glass")
    for s in (-1, 1): hexa(m, [(4.2, s * 1.42 - .1, DOOR_Z - .1), (R + .45, s * 1.42 - .1, DOOR_Z - .1), (R + .45, s * 1.42 + .1, DOOR_Z - .1), (4.2, s * 1.42 + .1, DOOR_Z - .1), (4.2, s * 1.42 - .1, DOOR_Z + .2), (R + .45, s * 1.42 - .1, DOOR_Z + .2), (R + .45, s * 1.42 + .1, DOOR_Z + .2), (4.2, s * 1.42 + .1, DOOR_Z + .2)], "steel")      # cable drums
    return m
def pod(m, a):
    q = Mesh(); z0, z1 = 30.75, 32.6; x0, x1, w = R - .35, R + .72, .95
    hexa(q, [(x0, -w, z0), (x1, -w * .92, z0), (x1, w * .92, z0), (x0, w, z0), (x0, -w, z1 - .5), (x1, -w * .92, z1 - .5), (x1, w * .92, z1 - .5), (x0, w, z1 - .5)], "white")
    hexa(q, [(x0, -w, z1 - .5), (x1, -w * .92, z1 - .5), (x1, w * .92, z1 - .5), (x0, w, z1 - .5), (x0, -w * .8, z1 + .15), (R + .02, -w * .8, z1 + .15), (R + .02, w * .8, z1 + .15), (x0, w * .8, z1 + .15)], "white")
    hexa(q, [(R, -.88, z0 - .03), (R + .68, -.84, z0 - .03), (R + .68, .84, z0 - .03), (R, .88, z0 - .03), (R, -.88, z0 + .02), (R + .68, -.84, z0 + .02), (R + .68, .84, z0 + .02), (R, .88, z0 + .02)], "dark")
    for y in NOZ_Y: rev(q, [(.21, NOZ_Z), (.195, NOZ_Z + .12), (.15, NOZ_Z + .28), (.09, z0)], 20, "nozzle", ctr=(NOZ_X, y)); rev(q, [(.001, NOZ_Z + .3), (.135, NOZ_Z + .28), (.18, NOZ_Z + .12), (.21, NOZ_Z)], 20, "nozzle_in", ctr=(NOZ_X, y))
    m.join(q, a)
NOZ_Z, NOZ_X, NOZ_Y = 30.42, R + .38, (-.56, 0, .56)
def nozzles(): return [tuple(np.array([[cos(radians(a)), -sin(radians(a)), 0], [sin(radians(a)), cos(radians(a)), 0], [0, 0, 1]]) @ (NOZ_X, y, NOZ_Z)) for a in PODS for y in NOZ_Y]
def lander_ring():
    m = hull(Mesh(), L_TOP, S_TANK_TOP, top="white", bot="white"); rails(m, L_TOP, S_TANK_TOP); raceways(m, L_TOP, 31.6)
    for a in PODS: pod(m, a)
    for a in ARRAYS: rbox(m, a, R - .1, R + .14, ARR_W + .3, ARR_Z - .1, ARR_Z + .35, "steel_lt", r1t=R + .05); tube(m, [np.array(pol(ARR_X, a, ARR_Z)) + s * (ARR_W / 2 + .06) * np.array((-sin(radians(a)), cos(radians(a)), 0)) for s in (-1, 1)], .075, 10, "steel")
    return m
ARR_X = R + .26
def solar_array(a):
    q = Mesh(); n, w = 12, ARR_W / 2; x0, x1 = ARR_X - .06, ARR_X + .05; h = ARR_L / n
    for i in range(n):
        z1 = ARR_Z - .06 - i * h; z0 = z1 - h + .05; b = lambda y0, y1, u0, u1, xa, xb, c: hexa(q, [(xa, y0, u0), (xb, y0, u0), (xb, y1, u0), (xa, y1, u0), (xa, y0, u1), (xb, y0, u1), (xb, y1, u1), (xa, y1, u1)], c)
        b(-w, w, z0, z1, x0, x1, "steel_lt")
        for c in range(2):
            for r_ in range(2): y = -w + .05 + c * w; u = z0 + .05 + r_ * (z1 - z0 - .05) / 2; b(y, y + w - .1, u, u + (z1 - z0 - .15) / 2, x0 - .008, x1 + .008, "glass")
    return turned(q, (0, 0, 0), (0, 0, 1), a)
def lander_tank(): m = hull(Mesh(), S_ENG_TOP, L_TOP, top="white", bot="steel_lt"); raceways(m, S_ENG_TOP, L_TOP); rails(m, S_ENG_TOP, L_TOP); return m
def lander_engine():
    m = parts.ship_engine(); rails(m, .3, S_ENG_TOP); return m
# ---------------------------------------------------------------- lift: drawn open, then folded up against the door
L_X = R + .2; L_PIV = (L_X, 0, DOOR_Z - .06); L_AX = (0, 1, 0); L_FOLD = -90
def _lift():
    m = Mesh(); d, w, h = LIFT; w /= 2; z = DOOR_Z; box = lambda a, b, c: hexa(m, [(a[0], a[1], a[2]), (b[0], a[1], a[2]), (b[0], b[1], a[2]), (a[0], b[1], a[2]), (a[0], a[1], b[2]), (b[0], a[1], b[2]), (b[0], b[1], b[2]), (a[0], b[1], b[2])], c)
    box((L_X, -w, z - .12), (L_X + d, w, z), "white"); box((L_X + .1, -w + .1, z), (L_X + d - .05, w - .1, z + .012), "plate")
    for s in (-1, 1):
        y = s * (w - .04)
        for x in np.linspace(L_X + .1, L_X + d - .06, 4): tube(m, [(x, y, z), (x, y, z + h)], .035, 8, "steel_lt")
        for u in (.5, 1): tube(m, [(L_X + .06, y, z + h * u), (L_X + d - .04, y, z + h * u)], .035, 8, "steel_lt")
        box((L_X, s * 1.42 - .3 if s < 0 else 1.1, z - .1), (L_X + .16, -1.1 if s < 0 else 1.5, z - .02), "steel")                                                            # cable arms
    return m
def lift_mesh(): return turned(_lift(), L_PIV, L_AX, L_FOLD)
CABLE = [(L_X + .08, s * 1.42, DOOR_Z - .1) for s in (-1, 1)]
def cable(p): m = Mesh(); return tube(m, [(p[0], p[1], p[2]), (p[0], p[1], p[2] - 1)], .025, 8, "steel")                     # 1 m long; the game stretches it
def box_col(a, b, piv=None, ax=None, deg=0):
    V = np.array([(x, y, z) for z in (a[2], b[2]) for x, y in ((a[0], a[1]), (b[0], a[1]), (b[0], b[1]), (a[0], b[1]))], float); V = V if piv is None else spin(V, np.array(piv, float), np.array(ax, float), deg)
    return V, [(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7)] + [q for i in range(4) for q in ((i, (i + 1) % 4, 4 + (i + 1) % 4), (i, 4 + (i + 1) % 4, 4 + i))]
def lift_cols():
    d, w, h = LIFT; w /= 2; o = [box_col((L_X, -w, DOOR_Z - .12), (L_X + d, w, DOOR_Z), L_PIV, L_AX, L_FOLD)]
    return o + [box_col((L_X, min(s * w, s * (w - .08)), DOOR_Z), (L_X + d, max(s * w, s * (w - .08)), DOOR_Z + h), L_PIV, L_AX, L_FOLD) for s in (-1, 1)]
# ---------------------------------------------------------------- landing leg: origin on the hull, +x outward, drawn folded up
HX = .32; HINGE = (HX, 0, 0); ANKLE = (HX, 0, LEG_L); AX = (0, 1, 0); OPEN = 90 + LEG_DOWN; S_TOP, S_LOW = (.12, 0, 7.9), (HX - .05, 0, 4.0); STAGE = 3.95; SOLE = .36
def lander_leg():                                   # the fixed bracket
    m = Mesh(); hexa(m, [(-.1, -.75, -.4), (.22, -.7, -.4), (.22, .7, -.4), (-.1, .75, -.4), (-.1, -.75, .4), (.22, -.7, .4), (.22, .7, .4), (-.1, .75, .4)], "steel_lt"); tube(m, [(HX, -.78, 0), (HX, .78, 0)], .2, 16, "steel")
    hexa(m, [(-.1, -.3, 7.5), (.1, -.25, 7.5), (.1, .25, 7.5), (-.1, .3, 7.5), (-.1, -.3, 8.3), (.1, -.25, 8.3), (.1, .25, 8.3), (-.1, .3, 8.3)], "steel_lt"); return m
def leg_beam():
    m = Mesh(); a, b = .56, .2; L = LEG_L
    for s in (-1, 1):
        P = lambda y, w, x0, x1, z: [(x0, min(s * y, s * (y - w)), z), (x1, min(s * y, s * (y - w)), z), (x1, max(s * y, s * (y - w)), z), (x0, max(s * y, s * (y - w)), z)]
        hexa(m, P(a + .12, .26, .12, .56, -.12) + P(b + .1, .22, .16, .5, L - .1), "white")
    for z in (1.3, 2.6, 5.2, 6.3): y = a + (b - a) * z / L; hexa(m, [(.2, -y, z - .12), (.48, -y, z - .12), (.48, y, z - .12), (.2, y, z - .12), (.2, -y, z + .12), (.48, -y, z + .12), (.48, y, z + .12), (.2, y, z + .12)], "white")
    tube(m, [(HX - .05, -.4, S_LOW[2]), (HX - .05, .4, S_LOW[2])], .12, 12, "steel"); hexa(m, [(.52, -.5, .5), (.62, -.42, .5), (.62, .42, .5), (.52, .5, .5), (.5, -.26, L - 1), (.58, -.2, L - 1), (.58, .2, L - 1), (.5, .26, L - 1)], "white")      # outer cover
    tube(m, [(HX, -.34, L), (HX, .34, L)], .17, 14, "steel"); return m
def leg_foot():
    m = Mesh(); n = 28; x0, x1, r = HX + .16, HX + SOLE, 1.0; ring = lambda x, q: [(x, q * cos(2 * pi * i / n), LEG_L + q * sin(2 * pi * i / n)) for i in range(n)]
    V = ring(x0, .35) + ring(x0 + .07, r * .97) + ring(x1 - .05, r) + ring(x1, r * .9); F = [tuple(range(n))[::-1]] + [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for k in range(3) for i in range(n)] + [tuple(3 * n + i for i in range(n))]
    m.add(V, F, sw("steel_lt")); tube(m, [(HX, 0, LEG_L), (x0 + .02, 0, LEG_L)], [.2, .3], 14, "steel"); return m
def foot_col():
    n = 8; V = np.array([(x, .97 * cos(2 * pi * i / n), LEG_L + .97 * sin(2 * pi * i / n)) for x in (HX + .1, HX + SOLE) for i in range(n)]); F = [q for i in range(n) for q in ((i, (i + 1) % n, n + (i + 1) % n), (i, n + (i + 1) % n, n + i))] + [(0, i + 1, i) for i in range(1, n - 1)] + [(n, n + i, n + i + 1) for i in range(1, n - 1)]; return V, F
def strut(k):                                       # three telescoping stages, each drawn about its own pivot, pointing down the line from S_TOP to S_LOW
    a, b = np.array(S_TOP), np.array(S_LOW); d = (b - a) / np.linalg.norm(b - a); p = (a, (a + b) / 2, b)[k]; o = ((0, STAGE), (-STAGE / 2, STAGE / 2), (-STAGE, 0))[k]; m = Mesh()
    tube(m, [p + d * o[0], p + d * o[1]], (.17, .135, .1)[k], 14, ("white", "steel_lt", "steel")[k])
    if k < 2: tube(m, [p + d * (o[1] - .12), p + d * o[1]], (.2, .16)[k], 14, "steel")
    return m, tuple(p), tuple(d)
def leg_pose(t):
    """t = 0 folded, 1 open. Returns {piece: function that moves its points} in the leg's frame."""
    a = OPEN * t; H = np.array(HINGE); A = np.array(AX, float); beam = lambda P: spin(P, H, A, a); foot = lambda P: beam(spin(P, np.array(ANKLE), A, -LEG_DOWN * t)); top = np.array(S_TOP); low = beam(np.array([S_LOW]))[0]; d0 = np.array(S_LOW) - top; d1 = low - top; o = {"leg": beam, "foot": foot}
    c = np.cross(d0, d1); s = np.linalg.norm(c); deg = degrees(np.arctan2(s, d0 @ d1)); ax = c / s if s > 1e-9 else A
    for k, (p0, p1) in enumerate(((top, top), ((top + np.array(S_LOW)) / 2, (top + low) / 2), (np.array(S_LOW), low))): o["strut%d" % k] = lambda P, p0=p0, p1=p1: spin(P, p0, ax, deg) - p0 + p1
    return o
GROUND = LEG_Z - LEG_L * sin(radians(LEG_DOWN)) - SOLE             # height of the soles with the legs open, below the skirt
# ---------------------------------------------------------------- textures
H = textures.HULLS; Z = textures.SIZE; H.update(lander_nose=(S_NOSE, SHIP_H), lander_cabin=(S_TANK_TOP, S_NOSE), lander_ring=(L_TOP, S_TANK_TOP), lander_tank=(S_ENG_TOP, L_TOP), lander_engine=(0, S_ENG_TOP)); Z.update(lander_nose=(2048, 2048), lander_cabin=(2048, 1024), lander_ring=(2048, 256), lander_tank=(2048, 2048), lander_engine=(2048, 512))
WIN = [(a, 41.6, .62, .95) for a in (-54, -36, -18, 0, 18, 36, 54)] + [(a, 44.6, .5, .7) for a in (-30, 0, 30)] + [(a, 36.95, .7, .7) for a in (-62, -46, -30, 30, 46, 62, 180)]      # D windows: azimuth, height, width, height
def paint(pid):
    """White thermal coating with faint weld lines; black engine section. Row 0 at the top, gloss in alpha."""
    if pid not in H: return textures.make(pid)
    rng = np.random.default_rng(zlib.crc32(pid.encode())); W, Hh = Z[pid]; z0, z1 = H[pid]; v = (np.arange(Hh) + .5)[:, None] / Hh; q = np.clip((v - STRIP) / (1 - STRIP), 0, 1); z = np.broadcast_to(z0 + (z1 - z0) * q, (Hh, W)); a = np.broadcast_to(((np.arange(W) + .5)[None] / W - .5) * 360, (Hh, W)); px = max(2 * pi * R / W, (z1 - z0) / Hh)
    img, hgt = textures.steel(rng, Hh, W, z, px); ring = img[..., 0] / 158 - 1; big = textures.noise(rng, Hh, W, max(3, int((z1 - z0) / 3)), 12) - .5
    dark = pid == "lander_engine"; base, k_ = (40, 10) if dark else (216, 26); t = base + k_ * ring + (5 if dark else 9) * big + 2 * (rng.random((Hh, W)) - .5)
    for c, f in enumerate((1, 1, 1.05) if dark else (1, .995, .975)): img[..., c] = t * f
    img[..., 3] = (55 if dark else 88) + 16 * big; r = np.vectorize(ogive)(z[:, 0])[:, None] if pid == "lander_nose" else R
    # panel lines: quilted insulating tiles, 1.2 m wide, one weld ring high
    if not dark:
        s = np.radians(a) * R; row = np.floor(z / RING); e = np.abs((s / 1.178 + .5 * (row % 2) + .5) % 1 - .5) * 1.178 * (r / R); ln = np.exp(-(e / max(.012, .6 * px)) ** 2); img[..., :3] *= (1 - .10 * ln)[..., None]; hgt = hgt - .18 * ln
    def put(mask, c, g, h=None):
        for k in range(3): img[..., k] = np.where(mask, c[k], img[..., k])
        img[..., 3] = np.where(mask, g, img[..., 3])
        if h is not None: hgt[mask] = h
    if pid in ("lander_nose", "lander_cabin"):
        for az, zz, w, h in WIN:
            if not z0 < zz < z1: continue
            dx = np.abs((a - az + 180) % 360 - 180) * pi / 180 * r; dz = np.abs(z - zz); f = lambda g: ((np.maximum(dx - (w / 2 - .18), 0) ** 2 + np.maximum(dz - (h / 2 - .18), 0) ** 2) < (.18 + g) ** 2)
            put(f(.11), (112, 114, 118), 150, .75); put(f(.02), (12, 17, 27), 255, .3)
    body = np.broadcast_to(v > STRIP, (Hh, W)); gx = np.roll(hgt, -1, 1) - np.roll(hgt, 1, 1); gy = np.gradient(hgt, axis=0) * 2; gx = np.where(body, gx, 0); gy = np.where(body, gy, 0); l = np.sqrt(gx ** 2 + gy ** 2 + 1); n = np.dstack([-gx / l, -gy / l, 1 / l]) * 127.5 + 127.5; y = np.arange(Hh) < Hh * STRIP
    for name, i in S.items(): img[y, i * W // SW:(i + 1) * W // SW] = textures.COL[name]
    f = lambda t: np.clip(np.round(t), 0, 255).astype(np.uint8)[::-1]; return f(img), f(n)
