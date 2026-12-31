"""Every part's shape, in real metres. Ship parts use ship z, booster parts use booster z."""
from meshkit import *; from spec import *
from math import sqrt
VAR = {}                                    # alternative poses for pictures only (unfolded legs)

TIP_R = .7                                  # E rounded tip; the real one isn't published
def _nose():
    """Ogive length whose sphere-rounded tip ends exactly at the published height."""
    lo, hi = SHIP_H - S_NOSE, 2 * (SHIP_H - S_NOSE)
    for _ in range(60):
        L = (lo + hi) / 2; q = (R * R + L * L) / (2 * R); xc = sqrt((q - TIP_R) ** 2 - (q - R) ** 2)
        lo, hi = (L, hi) if xc + TIP_R < SHIP_H - S_NOSE else (lo, L)
    return q, xc, xc * q / (q - TIP_R)
NOSE_Q, NOSE_C, NOSE_T = _nose()
def ogive(z):
    x = min(max(z - S_NOSE, 0), SHIP_H - S_NOSE)
    return sqrt(NOSE_Q ** 2 - x * x) + R - NOSE_Q if x < NOSE_T else sqrt(max(0, TIP_R ** 2 - (x - NOSE_C) ** 2))
def hull(m, z0, z1, n=72, prof=None, top="steel_lt", bot="steel_lt"):
    return rev(m, prof or [(R, z0), (R, z1)], n, hull=(z0, z1), caps=(bot, top))
def raceways(m, z0, z1):
    for az in (165, 195): rbox(m, az, R - .1, R + .22, .5, z0, z1, "steel_lt", w1=.36)

# ---------------------------------------------------------------- Starship
def ship_nose():
    m = Mesh(); zs = [S_NOSE + NOSE_T * (1 - (1 - i / 24) ** 1.2) for i in range(25)]; prof = [(ogive(z), z) for z in zs]
    t0 = np.arcsin((NOSE_T - NOSE_C) / TIP_R); prof += [(max(.001, TIP_R * cos(t)), S_NOSE + NOSE_C + TIP_R * sin(t)) for t in np.linspace(t0, pi / 2, 7)[1:]]
    rev(m, prof, 72, hull=(S_NOSE, SHIP_H), caps=("steel_lt", False))
    for az in (90, 270):                    # catch pins: tiled wedges
        rbox(m, az, R - .25, R + .44, 1.5, 39.0, 39.9, "tile", r1t=R - .05, w1=.55)
        rbox(m, az, R + .1, R + .40, .33, 38.9, 39.0, "steel")
    return m
def port(m, az, z):                         # docking drogue; points straight to leeward (-x)
    c = pol(R, az, z); x0 = c[0] + .5; x1 = c[0] - .4; n = 20
    ring = lambda x, r: [(x, c[1] - r * sin(2 * pi * i / n), z + r * cos(2 * pi * i / n)) for i in range(n)]
    V = ring(x0, .4) + ring(x1, .4) + ring(x1, .3) + ring(x1 + .32, .05)
    F = [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for k in range(3) for i in range(n)]
    F.append(tuple(3 * n + i for i in range(n)))
    m.add(V, F, [[sw("steel_lt" if k < n * 2 else "dark")] * len(f) for k, f in enumerate(F)])
def ship_payload():
    m = hull(Mesh(), S_TANK_TOP, S_NOSE); raceways(m, S_TANK_TOP, 35.0)
    for az in (140, 220): port(m, az, 34.5)
    return m
def ship_cabin():
    m = hull(Mesh(), S_TANK_TOP, S_NOSE); raceways(m, S_TANK_TOP, 34.2)
    rbox(m, 180, R - .2, R + .12, 1.25, 33.5, 35.6, "steel_lt", w1=1.15)      # hatch frame and door
    rbox(m, 180, R, R + .17, .95, 33.65, 35.45, "white"); rbox(m, 180, R, R + .19, .34, 34.8, 35.15, "glass")
    return m
def ship_tank():
    m = hull(Mesh(), S_ENG_TOP, S_TANK_TOP); raceways(m, S_ENG_TOP, S_TANK_TOP); return m
def ship_engine():
    m = Mesh(); ri = R - .06
    rev(m, [(R, 0), (R, S_ENG_TOP)], 72, hull=(0, S_ENG_TOP), caps=(False, "steel_lt"))
    rev(m, [(ri, 0), (R, 0)], 72, "steel_lt"); rev(m, [(0.001, 3.2), (1.7, 3.3), (2.0, 4.2), (ri, 4.3), (ri, 0)], 72, ("plate", "plate", "plate", "dark"))
    for k in range(12): rbox(m, 15 + 30 * k, ri - .22, ri + .02, .1, .15, 4.2, "steel")
    raceways(m, 2.4, S_ENG_TOP)
    for az in (156, 204): port(m, az, 2.55)
    for s in (-1, 1): rbox(m, 180 + s * 2.3, R - .1, R + .14, .27, 2.6, 3.47, "steel_lt"); tube(m, [pol(R, 180 + s * 2.3, 3.0), pol(R + .26, 180 + s * 2.3, 3.0)], .11, 12, "dark")
    for s in (-1, 1): rbox(m, 180 + s * 4.9, R - .1, R + .1, .07, 2.4, 3.7, "steel")
    return m

FB, FT = pol(4.0, 98, 43.3), pol(2.17, 98, 48.6)       # forward flap hinge ends
def flap_fwd(side, what="all"):
    """what: all, moving (the panel) or fixed (the hinge fairing)"""
    d = pol(1, 112, 0); up = (FT - FB) / (FT - FB)[2]; nn = np.cross(up, d); nn /= np.linalg.norm(nn)
    if nn[0] < 0: nn = -nn                              # t > 0 faces windward (+x)
    place = lambda o, z, t: FB + up * (z - 43.3) + d * o + nn * t
    poly = [(.12, 43.4), (3.25, 42.4), (4.0, 44.4), (.12, 48.5)]
    m = Mesh()
    if what != "fixed": slab(m, poly, lambda o: .34, place, (0, 4.1, 42.3, 48.7), ("b", "a"))
    if what != "moving": tube(m, [FB + up * -.1 - d * .1, FT + up * .1 - d * .1], .3, 14, "tile")
    for z in (44.0, 45.9, 47.8) if what != "moving" else (): tube(m, [place(-.15, z - .3, 0), place(-.15, z + .3, 0)], .36, 14, "steel")
    return m if side == "l" else m.mirror_y()
def ship_flap_aft(what="all"):                                    # at azimuth 90
    y0 = R + .25; tip = AFT_SPAN / 2; th = lambda o: .7 - .35 * (o - y0) / (tip - y0)
    m = Mesh()
    if what != "fixed": slab(m, [(y0, .5), (tip, 1.0), (tip, 8.6), (y0, 15.0)], th, lambda o, z, t: np.array([t, o, z]), (y0 - .1, tip + .1, .3, 15.2))
    c = R + .1
    if what == "moving": return m
    hexa(m, [(.36, c - .5, .35), (.36, c + .28, .35), (-.36, c + .28, .35), (-.36, c - .5, .35), (.36, c - .5, 14.9), (.36, c + .28, 14.9), (-.36, c + .28, 14.9), (-.36, c - .5, 14.9)], "tile")
    hexa(m, [(.4, c - .4, 14.6), (.4, c + .45, 14.6), (-.4, c + .45, 14.6), (-.4, c - .4, 14.6), (.12, c - .4, 16.6), (.12, c - .08, 16.6), (-.12, c - .08, 16.6), (-.12, c - .4, 16.6)], "tile")
    for z in (2.2, 5.4, 8.6, 11.8): tube(m, [(0, c + .2, z - .45), (0, c + .2, z + .45)], .42 if z != 8.6 else .5, 14, "dark")
    return m

SL = [(.65, 0), (.64, .1), (.62, .2), (.58, .4), (.52, .6), (.45, .8), (.37, 1.0), (.35, 1.08), (.27, 1.3), (.16, 1.5), (.21, 1.6), (.21, 1.75), (.27, 1.8), (.29, 1.86), (.29, 1.98), (.22, 2.03), (.2, 2.1), (.23, 2.42), (.25, 2.56), (.25, 2.6)]
def head_gear(m, z, k, n=10):
    """Plumbing above the bell; z shifts it up for the vacuum engine. Front is +x."""
    tube(m, [(0, .29, z + 2.0), (0, .5, z + 2.03), (0, .6, z + 1.9), (0, .6, z + 1.6), (0, .48, z + 1.49), (0, .22, z + 1.47)], .045, k)
    tube(m, [(0, -.2, z + 1.85), (0, -.38, z + 1.8), (0, -.44, z + 1.6), (0, -.42, z + 1.3)], .045, k)
    for y, a, b, r in ((.36, 2.08, 2.36, .14), (-.34, 2.02, 2.26, .12)): tube(m, [(0, y, z + a), (0, y, z + b)], r, n, "steel_lt")
def raptor_sl(n=40, k=8):
    m = Mesh(); low = n < 30
    rev(m, SL if not low else SL[::2] + [SL[-1]], n, [("nozzle" if z < 1.5 else "steel") for r, z in (SL if not low else SL[::2] + [SL[-1]])], caps=(False, "steel_lt"))
    ins = [(r - .02, z) for r, z in SL[:10]]; ins = ins[::-1] if not low else ins[::-2] + [ins[0]]
    rev(m, [(.001, 1.51)] + ins + [(.65, 0)], n, "nozzle_in")
    torus(m, .4, 1.215, .06, n, 6 if low else 10, "steel")
    if not low: torus(m, .22, 1.47, .055, 28, 8, "copper"); [torus(m, .215, z, .022, 28, 6, "dark") for z in (1.63, 1.72)]
    head_gear(m, 0, 5 if low else k, 8 if low else 14)
    if not low:
        for i in range(12): tube(m, [pol(.22, 30 * i, 2.47), pol(.27, 30 * i, 2.47)], .035, 8, "dark")
        for i in range(16): tube(m, [pol(.195, 22.5 * i, 2.59), pol(.195, 22.5 * i, 2.67)], .012, 6)
    tube(m, [(0, 0, 2.6), (0, 0, 2.91)], .12, 12, "steel_lt"); return m
def raptor_vac():
    m = Mesh(); e = 1.2 / 1.15
    pro = [(1.15, 0), (1.14, .3), (1.025, .85), (.88, 1.35), (.735, 1.8), (.675, 1.9), (.595, 2.1), (.52, 2.3), (.44, 2.5), (.33, 2.7), (.22, 2.88), (.16, 3.0), (.21, 3.1), (.21, 3.25), (.29, 3.36), (.29, 3.48), (.22, 3.53), (.2, 3.6), (.23, 3.92), (.25, 4.06), (.25, 4.1)]
    pro = [(r * e if z < 2.8 else r, z) for r, z in pro]
    rev(m, pro, 56, ["vac_low"] * 4 + ["nozzle"] * 7 + ["steel"] * 9, caps=(False, "steel_lt"))
    rev(m, [(.001, 3.01)] + [(r - .02, z) for r, z in pro[:12]][::-1] + [pro[0]], 56, "nozzle_in")
    for r, z, t in ((1.16, .3, .05), (1.02, .85, .04), (.74, 1.8, .055), (.34, 2.7, .06)): torus(m, r * e, z, t, 56, 8, "steel")
    for i in range(48): a = 7.5 * i; tube(m, [pol(e * 1.147, a, .33), pol(e * 1.03, a, .85), pol(e * .885, a, 1.35), pol(e * .745, a, 1.77)], .014, 4, "vac_low")
    head_gear(m, 1.5, 8, 14); tube(m, [(0, 0, 4.1), (0, 0, 4.4)], .12, 12, "steel_lt"); return m

def leg(L, w0, w1, ang=None, uv="dark"):
    """Our own design. Hinge at the origin, +x outward. ang = degrees below horizontal when unfolded."""
    p = Mesh(); t = .32
    hexa(p, [(0, -w0/2, 0), (t, -w0/2*.8, 0), (t, w0/2*.8, 0), (0, w0/2, 0), (0, -w1/2, L), (t*.7, -w1/2*.7, L), (t*.7, w1/2*.7, L), (0, w1/2, L)], uv)
    hexa(p, [(.02, -w1*.7, L-.02), (.3, -w1*.7, L-.02), (.3, w1*.7, L-.02), (.02, w1*.7, L-.02), (.02, -w1*.5, L+.28), (.3, -w1*.5, L+.28), (.3, w1*.5, L+.28), (.02, w1*.5, L+.28)], "steel")
    tube(p, [(.05, -w0/2 - .12, 0), (.05, w0/2 + .12, 0)], .2, 14, "steel")
    m = Mesh(); q = np.array([.02, 0, L * .62]); top = np.array([-.05, 0, L * .5])
    if ang is None: m.join(p); return m
    a = radians(90 + ang); M = np.array([[cos(a), 0, sin(a)], [0, 1, 0], [-sin(a), 0, cos(a)]])
    p.v = [M @ v for v in p.v]; m.join(p); q = M @ q; mid = top + (q - top) * .5
    tube(m, [top, mid], .17, 14, "white"); tube(m, [mid, q], .11, 12, "steel"); return m
SHIP_LEG_Z, BOOST_LEG_Z = 1.3, 5.3
SHIP_RCS, BOOST_RCS = ((114, 246), (5.6, 37.0)), ((40, 140, 220, 320), (8.0, 67.5))      # azimuths, heights. D: ship ones stay off the heat shield
RCS_FLIP = (140, 246, 320)                       # azimuths where the same part is mounted upside down, to mirror the leaning nozzle
def ship_leg(): return leg(5.4, 1.5, .8)
def boost_leg(): return leg(9.5, 1.7, .9)
VAR["ship_leg"] = lambda: leg(5.4, 1.5, .8, 38)
VAR["boost_leg"] = lambda: leg(9.5, 1.7, .9, 48)

# ---------------------------------------------------------------- Super Heavy
def boost_top():
    m = Mesh(); rev(m, [(R, B_TANK_TOP), (R, B_WALL_TOP)], 72, hull=(B_TANK_TOP, B_WALL_TOP), caps=("steel_lt", False))
    h = B_DOME_TOP - B_WALL_TOP; rev(m, [(R * cos(t), B_WALL_TOP + h * sin(t)) for t in [pi / 2 * i / 8 for i in range(8)]] + [(.001, B_DOME_TOP)], 72, "steel")
    rev(m, [(R - .3, 72.0), (R, 72.0), (R, B_BOOST), (R - .3, B_BOOST), (R - .3, 72.0)], 72, "steel_lt")
    for k in range(20):
        a = 18 * k; rbox(m, a, R - .12, R + .1, .25, 68.95, 69.55, "dark"); foot = pol(R - .08, a, 69.45)
        for s in (-1, 1):
            t = pol(R - .15, a + s * 6.5, 72.05); tube(m, [foot, foot + (t - foot) * .12, foot + (t - foot) * .88, t], [.05, .11, .11, .05], 8, "steel_lt")
    for a in FIN_AZ:
        tube(m, [pol(R - .2, a, FIN_Z), pol(R + .12, a, FIN_Z)], .68, 24, "steel"); tube(m, [pol(R - .2, a, FIN_Z + 2), pol(R + .04, a, FIN_Z + 2)], .2, 14, "dark")
    rbox(m, 178, R - .1, R + .25, .8, B_TANK_TOP, 68.0, "steel_lt", w1=.6); return m
B_BOOST = BOOSTER_H
def boost_tank():
    m = hull(Mesh(), B_BAND_TOP, B_TANK_TOP); rbox(m, 178, R - .1, R + .25, .8, 34.5, B_TANK_TOP, "steel_lt", w1=.6)
    tube(m, [pol(R + .08, 180, B_BAND_TOP), pol(R + .08, 180, 34.6)], .1, 8, "steel_lt")
    for az, top in CHINES:
        rbox(m, az, R - .3, CHINE_R, 1.3, B_BAND_TOP + 1.2, top - 2.2, "steel_lt", w1=.7); rbox(m, az, R - .3, CHINE_R, 1.3, top - 2.2, top, "steel_lt", r1t=R + .1, w1=.7)
        c, s = cos(radians(az)), sin(radians(az)); g = lambda r, y, z: (r * c - y * s, r * s + y * c, z)   # sloped foot
        hexa(m, [g(R - .3, -.65, B_BAND_TOP), g(R + .05, -.64, B_BAND_TOP), g(R + .05, .64, B_BAND_TOP), g(R - .3, .65, B_BAND_TOP), g(R - .3, -.65, B_BAND_TOP + 1.2), g(CHINE_R, -.35, B_BAND_TOP + 1.2), g(CHINE_R, .35, B_BAND_TOP + 1.2), g(R - .3, .65, B_BAND_TOP + 1.2)], "steel_lt")
    return m
def boost_engine():
    m = Mesh(); rev(m, [(R, B_SKIRT), (R, B_BAND_TOP)], 72, hull=(B_SKIRT, B_BAND_TOP), caps=(False, "steel_lt"))
    rev(m, [(.001, 2.45), (1.5, 2.5), (2.9, 2.75), (R, B_SKIRT)], 72, "plate")
    for z, r in ((3.53, .07), (4.43, .05), (4.68, .05), (4.91, .05), (4.0, .025), (4.1, .025), (4.2, .025)): torus(m, R + r, z, r, 72, 6, "dark")
    for k in range(40): rbox(m, 9 * k, R - .02, R + .15, .22, 3.88, 4.33, "dark")
    return m
def boost_cluster():
    m = Mesh(); e = raptor_sl(16)
    for _, r, z, azs in ENG_RINGS:
        for a in azs: m.join(e, a, pol(r, a, z))
    for a in ENG_RINGS[2][3]: tube(m, [pol(4.4, a, 2.55), pol(4.4, a, 2.8)], .33, 12, "dark")
    for a in ENG_RINGS[1][3]: tube(m, [pol(2.5, a, 2.35), pol(2.5, a, 2.8)], .22, 10, "dark")
    for a in ENG_RINGS[0][3]: tube(m, [pol(1.1, a, 2.05), pol(1.1, a, 2.55)], .22, 10, "dark")
    return m
def grid_fin():
    """At azimuth 0, reaching out along +x. Lattice of diagonal plates, toothed underneath."""
    m = Mesh(); x0, x1, w = R + .35, R + .35 + FIN_L, FIN_W / 2; c = .95; zt, zb = FIN_Z + FIN_DEPTH / 2, FIN_Z - FIN_DEPTH / 2
    P = [(x0, -.75), (x0 + w - .75, -w), (x1 - c, -w), (x1, -w + c), (x1, w - c), (x1 - c, w), (x0 + w - .75, w), (x0, .75)]
    pitch = .31 * sqrt(2); th = .035
    def plate(a, b, teeth, th=th):
        a, b = np.array(a, float), np.array(b, float); L = np.linalg.norm(b - a); e = (b - a) / L; nn = np.array([-e[1], e[0]]) * th / 2
        n = max(1, round(L / .31)) * (4 if teeth else 1); prev = None
        for i in range(n + 1):
            p = a + e * L * i / n; lo = zb + (.21 * sin(pi * (i % 4) / 4) if teeth else 0)
            q = [(*(p + nn), lo), (*(p - nn), lo), (*(p - nn), zt), (*(p + nn), zt)]
            if prev is not None: hexa(m, [prev[1], q[1], q[0], prev[0], prev[2], q[2], q[3], prev[3]], "steel")
            prev = q
    def clip(o, d):
        t0, t1 = -99, 99
        for i in range(8):
            a, b = np.array(P[i]), np.array(P[(i + 1) % 8]); e = b - a; nn = np.array([-e[1], e[0]]); den = nn @ d; num = nn @ (a - o)
            if abs(den) < 1e-9:
                if num > 0: return
            elif den > 0: t0 = max(t0, num / den)
            else: t1 = min(t1, num / den)
        if t1 - t0 > .15: return o + d * t0, o + d * t1
    for s in (1, -1):
        d = np.array([1, s]) / sqrt(2)
        for k in range(-20, 21):
            r = clip(np.array([(x0 + x1) / 2 + k * pitch, 0]), d)
            if r: plate(*r, True)
    for i in range(8): plate(P[i], P[(i + 1) % 8], i not in (7,), .07)
    xc = x0 + w - .75; plate((xc, -w), (xc, w), True, .07)
    for s in (1, -1): plate((x0, s * .7), (xc, 0), False, .07)
    hexa(m, [(x0, -.6, zb + .05), (xc - .05, -.05, zb + .05), (xc - .05, .05, zb + .05), (x0, .6, zb + .05), (x0, -.6, zt - .02), (xc - .05, -.05, zt - .02), (xc - .05, .05, zt - .02), (x0, .6, zt - .02)], "steel")
    tube(m, [(R + .1, 0, FIN_Z), (x0 + .35, 0, FIN_Z)], [.5, .3], 20, "dark"); return m
JETS = ((0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1), (cos(radians(24)), -sin(radians(24)), 0))      # which way each nozzle blows; +x is out from the hull. The last leans 24 degrees so it blows straight sideways at azimuth 114
def thruster():
    m = Mesh(); hexa(m, [(0, -.35, -.35), (.3, -.28, -.28), (.3, .28, -.28), (0, .35, -.35), (0, -.35, .35), (.3, -.28, .28), (.3, .28, .28), (0, .35, .35)], "steel_lt")
    for d in JETS:
        d = np.array(d, float); o = np.array([.17, 0, 0]); tube(m, [o + d * .2, o + d * .36, o + d * .56], [.05, .06, .13], 16, "nozzle"); tube(m, [o + d * .555, o + d * .565], .11, 16, "black")
    return m

ship_flap_fl = lambda: flap_fwd("l")
ship_flap_fr = lambda: flap_fwd("r")
_d = pol(1, 112, 0); _u = (FT - FB) / np.linalg.norm(FT - FB)
HINGE = dict(ship_flap_aft=((0, R + .3, 7.8), (0, 0, 1)), ship_flap_fl=(tuple((FB + FT) / 2 - _d * .1), tuple(_u)), ship_flap_fr=(tuple(((FB + FT) / 2 - _d * .1) * (1, -1, 1)), tuple(_u * (1, -1, 1))))   # pivot point, hinge line
SPLIT = dict(ship_flap_aft=ship_flap_aft, ship_flap_fl=lambda what: flap_fwd("l", what), ship_flap_fr=lambda what: flap_fwd("r", what))
FINE = "raptor_sl raptor_vac boost_cluster grid_fin ship_leg boost_leg thruster".split()      # drawn with real texture on every face, not one flat color
for _p in FINE: globals()[_p] = fine(globals()[_p])
for _p in VAR: VAR[_p] = fine(VAR[_p])
ORIGIN = dict(ship_nose=(0, 0, S_NOSE), ship_payload=(0, 0, S_TANK_TOP), ship_cabin=(0, 0, S_TANK_TOP), ship_tank=(0, 0, (S_ENG_TOP + S_TANK_TOP) / 2),
    ship_engine=(0, 0, S_ENG_TOP), ship_flap_fl=tuple((FB + FT) / 2), ship_flap_fr=tuple((FB + FT) / 2 * (1, -1, 1)), ship_flap_aft=(0, R, 7.3),
    raptor_sl=(0, 0, 2.6), raptor_vac=(0, 0, 4.1), ship_leg=(0, 0, 0), boost_leg=(0, 0, 0), boost_top=(0, 0, B_TANK_TOP), boost_tank=(0, 0, (B_BAND_TOP + B_TANK_TOP) / 2),
    boost_engine=(0, 0, B_BAND_TOP), boost_cluster=(0, 0, B_SKIRT), grid_fin=(R, 0, FIN_Z), thruster=(0, 0, 0))
def assembly():
    """(part, rotation about z, translation) for the full stack, booster z = 0."""
    H = BOOSTER_H; A = [(p, 0, (0, 0, H)) for p in ("ship_nose", "ship_payload", "ship_tank", "ship_engine", "ship_flap_fl", "ship_flap_fr", "ship_flap_aft")]
    A += [("ship_flap_aft", 180, (0, 0, H))] + [("raptor_sl", a, pol(SSL_R, a, H + SSL_Z)) for a in (0, 120, 240)] + [("raptor_vac", a, pol(RVAC_R, a, H + RVAC_Z)) for a in (60, 180, 300)]
    A += [("ship_leg", a, pol(R + .03, a, H + SHIP_LEG_Z)) for a in (45, 135, 225, 315)] + [("boost_leg", a, pol(R + .16, a, BOOST_LEG_Z)) for a in (0, 90, 180, 270)]
    A += [("thruster", a, pol(R, a, z + h)) for (azs, zs), h in ((SHIP_RCS, H), (BOOST_RCS, 0)) for z in zs for a in azs]
    return A + [(p, 0, (0, 0, 0)) for p in ("boost_top", "boost_tank", "boost_engine", "boost_cluster")] + [("grid_fin", a, (0, 0, 0)) for a in FIN_AZ]
