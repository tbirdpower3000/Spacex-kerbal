"""The inside of the crewed Starship: crew deck below, flight deck above, in the cabin section of our 9 m ship (../../../starship-mod/src/spec.py).
Our own design in the manner of Crew Dragon. Needs bpy 5.1.2. Metres; x and y as on the ship (+x = heat shield, azimuth 180 = window side), z = 0 on the crew deck's floor, 33.60 m above the ship's skirt.
Everybody faces the window side with their back to the heat shield, and the seats lean back a quarter turn for launch: the engines push along the ship, the air pushes on the belly."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, "..", "..", "..")
for p in ("station-interior/src",): sys.path.insert(0, os.path.join(ROOT, p))
from rooms import *
import kit, displays
HERE = os.path.dirname(os.path.abspath(__file__))                                       # rooms brings its own HERE
Z0 = 33.60; R, RI = 4.5, 4.25; BOT, TOP = 32.9 - Z0, 38.4 - Z0                       # the cabin part's own ends
D2 = 2.35; C1, C2 = 2.20, 4.50                                                        # upper floor; ceilings: 2.20 and up to 2.15 m of headroom
W1 = [(143, 1.0), (217, 1.0), (232, 1.0)]; W2 = [(115 + 13 * k, 36.9 - Z0) for k in range(11)]; WR = .35     # the hull's own windows
HATCH, PORT = 180, (126, 34.6 - Z0); HOLE = (2.75, 0, .58)                             # opening for the ladder: middle, half width
FEW = bool(os.environ.get("FEW")); few = lambda n, k: k if FEW else n              # fewer, larger faces for the game
SEATS2 = [(.25, y) for y in (-1.26, -.42, .42, 1.26)]; SEATS1 = [(x, y) for x in (-1.70, -.15, 1.40) for y in (-1.62, -.90, .90, 1.62)]
BUNKS = [(44, 74), (74, 104), (256, 286), (286, 316)]
W = lambda az, z, d=0.: ((RI - d) * cos(radians(az)), (RI - d) * sin(radians(az)), z)
G = lambda x, y, z: (x, y, z)
def face(az, z=0, d=0):
    """a flat frame on the wall: u to the right for someone looking at it, v up, h into the room"""
    a = radians(az); c, s = cos(a), sin(a); r = RI - d; return lambda u, v, h=0: ((r - h) * c + u * s, (r - h) * s - u * c, z + v)
def cloak(f, tilt=0., px=-.05, pz=.44): c, s = cos(tilt), sin(tilt); return lambda x, y, z: f(px + (x - px) * c - (z - pz) * s, y, pz + (x - px) * s + (z - pz) * c)
# ---------------- walls ----------------
def pad(m, a0, a1, z0, z1, hole=None, mat="white_pad", puff=.075):
    """a padded wall panel; hole = (azimuth, height, radius)"""
    a0, a1, z0, z1 = a0 + .16, a1 - .16, z0 + .012, z1 - .012; ed = lambda q: max(0., 1 - abs(2 * q - 1) ** 6) ** .5
    def P(a, z): return W(a, z, puff * ed((a - a0) / (a1 - a0)) * ed((z - z0) / (z1 - z0)))
    if not hole: m.grid(mat, P, *[[p + (q - p) * (.5 - .5 * cos(pi * t)) for t in lin(0, 1, few(12, 7))] for p, q in ((a0, a1), (z0, z1))]); return
    ha, hz, hr = hole; k = 180 / pi / RI; cs = sorted({atan2((z - hz), (a - ha) / k) % (2 * pi) for a in (a0, a1) for z in (z0, z1)} | {2 * pi * i / few(56, 32) for i in range(few(56, 32))}); cs.append(cs[0] + 2 * pi)
    def Q(t, s):
        c, n = cos(t), sin(t); e = min((((a1 if c > 0 else a0) - ha) / k / c) if abs(c) > 1e-9 else 9, (((z1 if n > 0 else z0) - hz) / n) if abs(n) > 1e-9 else 9); q = hr + (e - hr) * s; return P(ha + q * c * k, hz + q * n)
    m.grid(mat, Q, cs, [1 - (1 - t) ** 2 for t in lin(0, 1, few(9, 5))])
def window(m, az, z):
    f = face(az, z); L = lambda r, a, h: f(r * cos(a), r * sin(a), h)
    m.rev("white", [(WR + .105, .0), (WR + .10, .065), (WR + .02, .07), (WR, .05), (WR, -.25)], L, few(56, 32)); m.rev("black", [(WR + .001, -.02), (WR - .018, -.03), (WR - .018, -.06), (WR + .001, -.07)], L, few(56, 32)); m.rev("clear", [(WR, -.10), (.001, -.10)], L, few(56, 32))
    for k in range(8): a = 2 * pi * (k + .5) / 8; m.lathe("inox", lambda x, y, h: f((WR + .062) * cos(a) + x, (WR + .062) * sin(a) + y, .066 + h), (0, 0, 0), [(.009, 0), (.008, .004), (.001, .004)], 10)
def walls(m):
    rim = lambda d: [(d, BOT), (d, TOP)]; ring = lin(0, 360, 180)
    holes = [(a, z, WR) for a, z in W1 + W2]; near = lambda a, z: any(hypot((a - h[0]) * pi / 180 * RI, z - h[1]) < h[2] + .07 for h in holes) or abs(a - 180) < 6.6 and z < 1.95 or hypot((a - PORT[0]) * pi / 180 * RI, z - PORT[1]) < .64
    m.grid("seam", lambda a, z: W(a, z, -.03), lin(0, 360, few(360, 180)), lin(0, C2, few(60, 46)), skip=near)
    FEW or m.grid("steel", lambda a, z: W(a, z, -.25), lin(0, 360, 360), lin(BOT, TOP, 70), uv=lambda a, z: (a * pi / 180 * R, z), skip=near)
    # crew deck
    E = [104, 116.5, 135.5, 150.5, 161, 171, 189, 199, 209.5, 224.5, 239.5, 256]
    for a, b in zip(E, E[1:]):
        h = next((w for w in W1 if a < w[0] < b), None)
        if (a, b) == (171, 189): pad(m, a, b, 1.99, C1); continue
        if (a, b) == (116.5, 135.5): pad(m, a, b, .10, 1.80, (*PORT, .66)); pad(m, a, b, 1.80, C1); continue
        pad(m, a, b, .10, .48 if h else 1.15); pad(m, a, b, .48 if h else 1.15, 1.52 if h else C1, h and (*h, WR + .08)); h and pad(m, a, b, 1.52, C1)
    for a, z in W1 + W2: window(m, a, z)
    # flight deck
    E = [108.5 + 13 * k for k in range(12)]; E += [251.5 + 217 / 16 * k for k in range(1, 17)]
    for a, b in zip(E, E[1:]):
        h = next((w for w in W2 if a < w[0] < b), None); pad(m, a, b, D2 + .10, D2 + .44); pad(m, a, b, D2 + .44, D2 + 1.46, h and (*h, WR + .08)); pad(m, a, b, D2 + 1.46, C2 - .17)
    for z in (0, D2): m.grid("kick", lambda a, h: W(a, z + h, .012), ring, [0, .10])
    for a0, a1, z in ((104, 117, 1.30), (236, 255, 1.66), (190, 199, 1.30)):  rail(m, a0, a1, z)
    rail(m, 110, 250, D2 + 1.52); rail(m, 118, 242, D2 + .13, .30)                      # by hand, and a bar for the feet when nothing weighs anything
def rail(m, a0, a1, z, d=.13, mat="blue_rail"):
    n = max(2, int((a1 - a0) / 3)); rods(m, mat, G, [W(a, z, d) for a in lin(a0, a1, n)], .016, 10)
    for a in lin(a0 + .5, a1 - .5, max(1, int((a1 - a0) / 22))): rods(m, "trim", G, [W(a, z, .03), W(a, z, d)], .011, 8)
def slab(m, mat, z, r=RI, hole=True, under=None):
    """a round floor at height z with the ladder's square opening"""
    if not hole: m.rev(mat, [(r, z), (.001, z)], n=120); return
    hx, hy, e = HOLE; cs = sorted({pi / 4 + pi / 2 * k for k in range(4)} | {2 * pi * i / 96 for i in range(96)}); cs.append(cs[0] + 2 * pi)
    def Q(t, s): c, n = cos(t), sin(t); i = e / max(abs(c), abs(n)); b = hx * c + hy * n; o = -b + sqrt(b * b - hx * hx - hy * hy + r * r); q = i + (o - i) * s; return (hx + q * c, hy + q * n, z)
    m.grid(mat, Q, cs, lin(0, 1, 6), uv=lambda t, s: Q(t, s)[:2])
def decks(m):
    slab(m, "deck", 0, hole=False); slab(m, "deck", D2); slab(m, "white", C1); hx, hy, e = HOLE
    for a, b in (((hx - e - .05, -e - .05), (hx - e, e + .05)), ((hx + e, -e - .05), (hx + e + .05, e + .05)), ((hx - e, -e - .05), (hx + e, -e)), ((hx - e, e), (hx + e, e + .05))): m.rb("trim", G, (*a, C1 - .012), (*b, D2 + .012), .008)
    for p in (-1, 1): rods(m, "blue_rail", G, [(hx - .50, p * (e + .10), D2), (hx - .50, p * (e + .10), D2 + 1.02), (hx + .55, p * (e + .10), D2 + 1.02), (hx + .55, p * (e + .10), D2)], .018)
    # wood-toned ceiling panel, as in NASA's picture of Cabin 1, and rings of light
    for k in range(-10, 11):
        y = k * .26; a = lambda q: sqrt(max(0, 2.93 ** 2 - (y + q) ** 2)); m.grid("wood", lambda t, q: (a(q) * t, y + q, C2 - .03 + .012 * (abs(q) / .124) ** 12), lin(-1, 1, 12), lin(-.124, .124, 12))
    m.rev("seam", [(3.0, C2 - .004), (.001, C2 - .004)], n=96); m.rev("white", [(2.90, C2), (2.90, C2 - .06), (2.98, C2 - .07)], n=120); m.rev("light", [(2.98, C2 - .068), (3.12, C2 - .068)], n=120); m.rev("white", [(3.12, C2 - .07), (3.2, C2 - .06), (3.9, C2 - .10), (RI + .03, C2 - .22)], n=120)
    for y in (-2.35, 0, 2.35): a, b = -sqrt(3.5 ** 2 - y * y), (1.95 if y == 0 else sqrt(3.2 ** 2 - y * y)); m.rb("white", G, (a - .02, y - .075, C1 - .028), (b + .02, y + .075, C1 + .01), .01, 1); m.box("light", G, (a, y - .05, C1 - .030), (b, y + .05, C1 - .028))
    for y in (-1.25, 1.25):
        for k in range(5): a = sqrt(3.2 ** 2 - 1.66 ** 2); x0 = -a + k * 2 * a / 5; x0 + 2 * a / 5 < 2.0 or abs(y) > HOLE[2] + .4; m.rb("wood", G, (x0 + .01, y - .42, C1 - .022), (x0 + 2 * a / 5 - .01, y + .42, C1 + .01), .008, 1)
def ladder(m):
    x = HOLE[0] + HOLE[2] - .10; [rods(m, "blue_rail", G, [(x, s * .23, 0), (x, s * .23, D2 + 1.0)], .02, 12) for s in (-1, 1)]; [rods(m, "inox", G, [(x, -.23, z), (x, .23, z)], .015, 10) for z in lin(.30, D2, 7)]
    for z in (1.1, C1 - .1, D2 + .95): [rods(m, "trim", G, [(x, s * .23, z), (x + .22, s * .23, z)], .012, 8) for s in (-1, 1) if z < 2 or z > D2]
# ---------------- seats ----------------
KN = [(.76, .10), (.70, .22), (.58, .46), (.47, .535), (.30, .49), (.08, .43), (-.10, .425), (-.195, .50), (-.25, .72), (-.30, .96), (-.355, 1.20), (-.395, 1.40), (-.42, 1.50)]
WD = [.17, .18, .19, .205, .22, .235, .235, .235, .238, .24, .205, .135, .085]
def curve(t):
    """point, normal and half width along the seat, t from 0 (feet) to 1 (head)"""
    n = len(KN) - 1; q = min(max(t, 0), .99999) * n; i = int(q); q -= i; p = [Vector((*KN[min(max(i + k, 0), n)], WD[min(max(i + k, 0), n)])) for k in (-1, 0, 1, 2)]
    v = .5 * (2 * p[1] + (p[2] - p[0]) * q + (2 * p[0] - 5 * p[1] + 4 * p[2] - p[3]) * q * q + (3 * p[1] - p[0] - 3 * p[2] + p[3]) * q ** 3); d = .5 * ((p[2] - p[0]) + 2 * (2 * p[0] - 5 * p[1] + 4 * p[2] - p[3]) * q + 3 * (3 * p[1] - p[0] - 3 * p[2] + p[3]) * q * q); d = Vector((d.x, d.y)).normalized(); return v, Vector((d.y, -d.x)) * -1, v.z
def seat(m, f, tilt=0.):
    """slim white shell with black pads, turning on a cradle bolted to the floor. Faces +x of f"""
    g = cloak(f, tilt)
    def P(t, u, d): v, n, w = curve(t); n = -n; lift = d + .075 * abs(u) ** 3 * min(1, (1 - t) / .22, .3 + t / .1); return g(v.x + n.x * lift, u * w, v.y + n.y * lift)
    T, U = lin(0, 1, few(60, 30)), lin(-1, 1, few(12, 6)); m.grid("shell", lambda t, u: P(t, u, 0), T, U); m.grid("shell", lambda t, u: P(t, u * .985, -.03), T, U); [m.grid("shell", lambda t, d: P(t, s * (1 if d == 0 else .985), d), T, [-.03, 0]) for s in (-1, 1)]; [m.grid("shell", lambda u, d: P(t, u, d), U, [-.03, 0]) for t in (0, 1)]
    for a, b, q in ((.03, .20, .80), (.245, .50, .84), (.545, .70, .84), (.71, .835, .84), (.885, .985, .86)):
        ed = lambda x: max(0., 1 - abs(x) ** 7) ** .5; h = lambda t, u: P(t, u * q, .002 + .042 * ed(min(1, abs(2 * (t - a) / (b - a) - 1))) * ed(abs(u))); m.grid("black_pad", h, [a + (b - a) * (.5 - .5 * cos(pi * k / few(14, 7))) for k in range(few(14, 7) + 1)], [-cos(pi * k / few(12, 6)) for k in range(few(12, 6) + 1)])
    for a, b, q in ((.60, .80, .30), (.815, .87, .55)): m.grid("trim", lambda t, u: P(t, u * q, -.040), lin(a, b, 12), lin(-1, 1, 6)); [m.grid("trim", lambda t, d: P(t, s * q, d), lin(a, b, 12), [-.040, -.028]) for s in (-1, 1)]; [m.grid("trim", lambda u, d: P(t, u * q, d), lin(-1, 1, 6), [-.040, -.028]) for t in (a, b)]
    for s in (-1, 1):                                                                 # cradle, belts
        m.rb("trim", f, (-.20, s * .285 - .018, 0), (.14, s * .285 + .018, .03), .006); rods(m, "trim", f, [(-.15, s * .285, .02), (-.05, s * .285, .44)], .017); rods(m, "trim", f, [(.09, s * .285, .02), (-.05, s * .285, .44)], .017); disc(m, "inox", f, (-.05, s * .285, .44), .05, .045, "y", 24)
        rods(m, "trim", g, [(-.05, s * .285, .44), (-.13, s * .25, .47)], .02)
        for k in range(14): t0, t1 = .60 + .2 * k / 14, .60 + .2 * (k + 1) / 14; q = lambda t: s * (.30 + .10 * (t - .6) / .2); m.q("belt", [P(t, q(t) + e, .052) for t, e in ((t0, -.09), (t0, .09), (t1, .09), (t1, -.09))])
def person(m, f, tilt=0.):
    """a suited crew member, 1.8 m, for scale. Our own plain suit"""
    g = cloak(f, tilt); hip, sh = (-.06, .56), (-.19, 1.08); m.rb("suit", lambda x, y, z: g(hip[0] + (sh[0] - hip[0]) * (z - hip[1]) / (sh[1] - hip[1]) + x, y, z), (-.10, -.19, .47), (.13, .19, 1.14), .085, 4)
    for s in (-1, 1):
        rods(m, "suit", g, [(-.02, s * .09, .58), (.24, s * .11, .635), (.49, s * .12, .655)], .078, 16); ball(m, "suit", g, (.49, s * .12, .655), .078); rods(m, "suit", g, [(.49, s * .12, .65), (.62, s * .12, .42), (.71, s * .12, .27)], .062, 16); m.rb("black", g, (.63, s * .12 - .052, .13), (.90, s * .12 + .052, .25), .04, 3)
        rods(m, "suit", g, [(sh[0] + .03, s * .20, 1.06), (-.06, s * .28, .90), (.04, s * .285, .78), (.20, s * .23, .78), (.33, s * .17, .79)], .050, 14); ball(m, "suit", g, (sh[0] + .03, s * .20, 1.06), .07); ball(m, "black", g, (.37, s * .165, .795), .05)
        rods(m, "trim", g, [(.02, s * .085, 1.10), (.055, s * .095, .62)], .008, 6)
    m.lathe("trim", g, (-.205, 0, 1.125), [(.11, 0), (.11, .03), (.09, .04)], 24); ball(m, "white", g, (-.20, 0, 1.29), .145, 1.08, 30, 18); m.grid("visor_b", lambda a, t: g(-.20 + .150 * cos(a) * cos(t), .150 * sin(a) * cos(t), 1.285 + .158 * sin(t)), lin(-1.15, 1.15, 16), lin(-.55, .62, 12))
# ---------------- crew deck ----------------
def cabinet(m, a0, a1, r0, z0, z1, doors, mat="panel", rows=1, top="white"):
    """curved cupboards against the wall, from radius r0 out"""
    P = lambda r: lambda a, z: (r * cos(radians(a)), r * sin(radians(a)), z); m.grid("trim", P(r0 + .024), lin(a0, a1, 24), [z0, z1]); [m.grid("panel", lambda r, z: P(r)(a, z), [r0 + .01, RI], [z0, z1]) for a in (a0, a1)]; [m.grid(top, lambda a, r: P(r)(a, z), lin(a0, a1, 24), [r0 - .01, RI]) for z in (z0, z1)]
    for i in range(doors):
        for j in range(rows):
            b0, b1 = [a0 + (a1 - a0) * (i + k) / doors for k in (0, 1)]; h0, h1 = [z0 + (z1 - z0) * (j + k) / rows for k in (0, 1)]; c = (b0 + b1) / 2; w = (b1 - b0) * pi / 180 * r0 / 2 - .005; f = face(c, h0, RI - r0); m.rb(mat, lambda u, v, h: f(u, v, h - .008 + (u / w) ** 2 * (r0 - sqrt(r0 * r0 - w * w)) * -1), (-w, .005, -.02), (w, h1 - h0 - .005, .012), .008, 2)
            m.rb("trim", f, (w - .05, (h1 - h0) / 2 - .07, .006), (w - .03, (h1 - h0) / 2 + .07, .03), .006)
def bunks(m, a0, a1):
    """three beds, curved with the wall, with straps for weightlessness"""
    P = lambda r, a, z: (r * cos(radians(a)), r * sin(radians(a)), z); A = lin(a0 + .5, a1 - .5, 20); r0 = 3.36
    for a in (a0 + .3, a1 - .3): c = radians(a); f = lambda u, v, z: (u * cos(c) - v * sin(c), u * sin(c) + v * cos(c), z); m.rb("panel", f, (r0 - .03, -.022, 0), (RI, .022, C1), .012)
    for k in range(3):
        z = .14 + .69 * k; m.grid("panel", lambda a, r: P(r, a, z - .05), A, [r0, RI]); m.grid("panel", lambda a, q: P(r0 + .015 * (abs(q) ** 4), a, z + .035 + .085 * q), A, lin(-1, 1, 6)); ed = lambda q: max(0., 1 - abs(2 * q - 1) ** 7) ** .5
        m.grid("white_pad", lambda a, r: P(r, a, z + .09 * ed((a - A[0]) / (A[-1] - A[0])) * ed((r - r0 - .02) / (RI - r0 - .03)) + .004), A, [r0 + .02 + (RI - r0 - .03) * (.5 - .5 * cos(pi * q / 12)) for q in range(13)])
        m.grid("white_pad", lambda a, h: W(a, z + h, .02 + .02 * ed(h / .60)), A, lin(0, .60, 8)); b0, b1 = a0 + 2, a0 + 7.5; m.grid("linen", lambda a, r: P(r, a, z + .085 + .075 * ed((a - b0) / (b1 - b0)) * ed((r - 3.50) / .55)), lin(b0, b1, 10), lin(3.50, 4.05, 10))
        m.grid("fabric", lambda a, r: P(r, a, z + .105 + .012 * sin(a * 2.1 + k) * sin(r * 9) - (.11 * max(0, (r0 + .08 - r) / .08))), lin(a0 + 11, a1 - 1.2, 30), lin(r0, 4.16, 14))
        for a in (a0 + 13, a0 + 22): m.grid("belt", lambda b, r: P(r, b, z + .128 - (.10 * max(0, (r0 + .08 - r) / .08))), [a - .45, a + .45], lin(r0 - .004, 4.18, 12)); f = face(a, z + .131, RI - r0 - .32); m.rb("trim", lambda u, v, h: f(u, h, v), (-.04, -.03, 0), (.04, .03, .014), .005)
        m.grid("light", lambda a, h: W(a, z + .585, .05 + h), lin(a0 + 2, a0 + 9, 6), [0, .035]); 
def hatch(m):
    f = face(HATCH); w = .475; m.rb("white", f, (-w - .11, .0, -.16), (-w, 1.98, .05), .015); m.rb("white", f, (w, .0, -.16), (w + .11, 1.98, .05), .015); m.rb("white", f, (-w - .11, 1.86, -.16), (w + .11, 1.98, .052), .015); m.rb("black", f, (-w, .0, -.12), (w, 1.87, -.09), .005)
    z0, z1 = 34.8 - Z0, 35.15 - Z0; h = [(-w + .02, .04, w - .02, z0), (-w + .02, z1, w - .02, 1.85), (-w + .02, z0, -.17, z1), (.17, z0, w - .02, z1)]; [m.rb("panel", f, (a, b, -.10), (c, d, -.03), .004, 1) for a, b, c, d in h]; m.rb("white_pad", f, (-.36, .20, -.032), (.36, 1.02, .005), .03, 3)
    for a, b in (((-.20, z0 - .03), (.20, z0)), ((-.20, z1), (.20, z1 + .03)), ((-.20, z0), (-.17, z1)), ((.17, z0), (.20, z1))): m.rb("black", f, (*a, -.05), (*b, -.018), .005)
    rods(m, "orange", f, [(.30, 1.08, -.03), (.30, 1.08, .05), (.30, 1.62, .05), (.30, 1.62, -.03)], .016); text(m, "ink", lambda u, v: f(u, v, .054), "HATCH", .05, 0, 1.92); g = face(HATCH - 8.9, 1.25); m.rb("black", g, (-.09, -.14, .0), (.09, .14, .06), .01); m.pic("s_door", lambda u, v: g(u, v, .0605), -.08, .08, -.09, .09)
def port(m):
    f = face(PORT[0], PORT[1]); L = lambda r, a, h: f(r * cos(a), r * sin(a), h); m.rev("white", [(.70, .0), (.69, .07), (.62, .075), (.60, .05), (.60, -.25)], L, 72); m.rev("trim", [(.60, -.06), (.52, -.05), (.51, -.07)], L, 72); m.rev("panel", [(.51, -.07), (.47, -.035), (.20, -.02), (.18, .0), (.001, .0)], L, 72)
    for k in range(6): a = pi / 3 * k + .2; d = lambda x, y, h: f(x * cos(a) - y * sin(a), x * sin(a) + y * cos(a), h); m.rb("trim", d, (.45, -.035, -.06), (.58, .035, -.015), .01)
    rods(m, "orange", f, [(.14 * cos(2 * pi * k / 24), .14 * sin(2 * pi * k / 24), .06) for k in range(25)], .013); [rods(m, "orange", f, [(0, 0, .03), (.14 * cos(a), .14 * sin(a), .06)], .010, 8) for a in (0, 2.09, 4.19)]; text(m, "ink", lambda u, v: f(u, v, .079), "", .05, 0, .65)
    g = face(PORT[0], 1.93, .052); text(m, "ink", lambda u, v: g(u, v, .004), "DOCKING PORT", .07, 0, 0)
def crewdeck(m, tilt=0., people=()):
    for k, (x, y) in enumerate(SEATS1): f = move(G, x, y, 0, pi); seat(m, f, tilt); k in people and person(m, f, tilt)
    for y in (-1.905, -1.335, -1.185, -.615, .615, 1.185, 1.335, 1.905): m.rb("trim", G, (-1.95, y - .022, 0), (1.85, y + .022, .008), .003, 1)
    hatch(m); port(m); ladder(m); cabinet(m, -13, 13, 3.62, .10, C1, 3, rows=3)
    cabinet(m, 14, 43, 3.35, .0, C1, 2, top="panel"); f = face(21.3, 1.55, RI - 3.35); text(m, "ink", lambda u, v: f(u, v, .016), "WASHROOM", .07, 0, .3)
    cabinet(m, -43, -14, 3.45, .0, .92, 3, top="inox"); cabinet(m, -43, -14, 3.80, 1.45, C1, 3); pad(m, -43, -14, .93, 1.44)            # galley
    f = face(-35, .92, .38); m.rb("trim", f, (-.20, 0, -.15), (.20, .40, .17), .02); m.pic("s_tablet", lambda u, v: f(u, v, .171), -.13, .13, .17, .35); f = face(-21, .92, .42); [mug(m, lambda x, y, z: f(x, z, y), (.13 * k, .0, 0), c) for k, c in enumerate(("white", "orange", "teal"))]; f = face(-28, .92, .45); bottle(m, lambda x, y, z: f(x, z, y), (0, 0, 0))
def flightdeck(m, tilt=0., people=(), mid="c_att"):
    F = lambda x, y, z: (x, y, D2 + z)
    for k, (x, y) in enumerate(SEATS2): f = move(F, x, y, 0, pi); seat(m, f, tilt); k in people and person(m, f, tilt)
    # the desk swings with the seats, so the screens stay in reach on the launch pad
    g = move(F, .25, 0, 0, pi); g = cloak(g, tilt)
    for s in (-1, 1): rods(m, "trim", g, [(-.05, s * .84, .44), (.30, s * .84, .36), (.72, s * .84, .50), (.80, s * .78, .66)], .026, 14); disc(m, "inox", F, (.30, s * .84, .44), .07, .07, "y", 28); rods(m, "trim", F, [(.18, s * .84, 0), (.30, s * .84, .44), (.42, s * .84, 0)], .02)
    lean = radians(20); w, h = .66, .42
    for k, n in ((-1, "c_orbit"), (0, mid), (1, "c_sys")):
        a = k * .20; cx, cy = .84 - .07 * abs(k), -k * .685                                  # -k: the first screen hangs on the crew's left
        def scr(u, v, d, a=a, cx=cx, cy=cy): X, Y, Z = -d * cos(lean) + v * sin(lean), -u, v * cos(lean) + d * sin(lean); return g(cx + X * cos(a) - Y * sin(a), cy + X * sin(a) + Y * cos(a), .90 + Z)
        m.rb("black", scr, (-w / 2, -h / 2, -.022), (w / 2, h / 2, .0), .01, 2); m.pic(n, lambda u, v: scr(u, v, .0008), -w / 2 + .012, w / 2 - .012, -h / 2 + .012, h / 2 - .012); m.rb("shell", scr, (-w / 2 + .03, -h / 2 + .03, -.045), (w / 2 - .03, h / 2 - .03, -.02), .012)
        m.rb("trim", scr, (-w / 2 + .01, -h / 2 - .085, -.03), (w / 2 - .01, -h / 2 - .008, -.002), .008)
        for j in range(7): x = -.27 + .09 * j; m.rb("red" if k == 0 and j in (2, 4) else "panel", scr, (x - .032, -h / 2 - .068, -.004), (x + .032, -h / 2 - .028, .008), .005)
        if k == 0: m.lathe("orange", lambda x, y, z: scr(x, -h / 2 - .048 + y, z), (0, 0, 0), [(.020, .0), (.020, .05), (.028, .055), (.028, .085), (.02, .092), (.001, .092)], 24)
    # low cupboards and two suits behind the seats
    cabinet(m, -62, -16, 3.72, D2 + .05, D2 + .95, 5); cabinet(m, 16, 62, 3.72, D2 + .05, D2 + .95, 5)
    for a in (-82, 82): c = radians(a); q = lambda x, y, z: F(3.72 * cos(c) + x * sin(c) + y * cos(c), 3.72 * sin(c) - x * cos(c) + y * sin(c), z); suit(m, q)
    for a in (-46, -24, 27, 46): f = face(a, D2 + .95, .28); cargo(m, lambda x, y, z: f(x, z, -y), (-.24, -.16, .005), (.24, .18, .30), seed=int(a))
def hullcut(m):
    """the outer steel and the floor's depth, for the cutaway"""
    m.grid("steel", lambda a, z: (R * cos(radians(a)), R * sin(radians(a)), z), lin(0, 360, 360), lin(BOT, TOP, 12), uv=lambda a, z: (a * pi / 180 * R, z)); m.rev("trim", [(.001, BOT), (R, BOT)], n=120)
def mats():
    out = kit.mats(float(os.environ.get("GLOW", 20)))
    def new(n, col, rough, bump=0., sc=900., sheen=0.):
        m = bpy.data.materials.new(n); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Sheen Weight"].default_value = sheen
        if bump: t = kit.S.T(m); t.put(b.inputs["Normal"], t.bump(t.noise(t.n.new("ShaderNodeTexCoord").outputs["Object"], sc, 3.), bump))
        out[n] = m; return b
    new("white_pad", (.80, .80, .785), .62, .0005, 1100., .15); new("black_pad", (.022, .023, .026), .58, .0006, 1000., .1); new("shell", (.82, .82, .82), .22); new("belt", (.05, .055, .065), .7); new("deck", (.20, .205, .212), .45, .0002, 600.); new("blue_rail", (.045, .05, .06), .3); new("visor_b", (.01, .01, .012), .05)
    for n, p in displays.make(os.path.join(HERE, "..", "out")).items(): b = new(n, (0, 0, 0), .12); m = out[n]; i = m.node_tree.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(p); m.node_tree.links.new(i.outputs[0], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = 1.5
    return out
def cut(m, a0, a1, r0=3.0):
    """drop the faces whose middle lies between two azimuths, outside radius r0"""
    for mat, (V, Fc, U, K) in m.d.items():
        F2, U2, K2, j = [], [], [], 0
        for f, k in zip(Fc, K):
            n = len(f); x, y = [sum(V[i][c] for i in f) / n for c in (0, 1)]; a = degrees(atan2(y, x)) % 360
            if not (a0 < a < a1 and hypot(x, y) > r0): F2.append(f); U2 += U[j:j + n]; K2.append(k)
            j += n
        Fc[:], U[:], K[:] = F2, U2, K2
def build(tilt=0., people1=(), people2=(), section=None, mid="c_att"):
    """list of meshes: walls, floors, crew deck, bunks, flight deck"""
    w, d, c, b, u = M(), M(), M(), M(), M(); walls(w); decks(d); crewdeck(c, tilt, people1); [bunks(b, *q) for q in BUNKS]; flightdeck(u, tilt, people2, mid)
    if section:                                                                       # the top ceiling goes, or it hides the flight deck
        for mat, (V, Fc, U, K) in d.d.items():
            k = [i for i, f in enumerate(Fc) if min(V[j][2] for j in f) < C2 - .3]; o = [0]; [o.append(o[-1] + len(f)) for f in Fc]; U[:] = [q for i in k for q in U[o[i]:o[i + 1]]]; K[:] = [K[i] for i in k]; Fc[:] = [Fc[i] for i in k]
        d.d = {n: q for n, q in d.d.items() if q[1]}
        hullcut(w); [cut(q, *section) for q in (w, c, b, u)]
    return [q for q in (w, d, c, b, u)]
