"""Starbase and Johnson Space Center buildings, built from code. Each function returns (mesh, colliders)."""
import numpy as np
from math import cos, sin, pi, radians, atan2
from meshkit import Mesh
from figures import *
# texture atlas: 4 x 4 cells, see textures.py
CELL = {k: i for i, k in enumerate("concrete concrete2 steel dark tank white panel glass window grid yellow roof orange scorch door black".split())}
def cuv(c, u, v):
    i = CELL[c]; m = .012; return ((i % 4 + m + (1 - 2 * m) * u) / 4, (i // 4 + m + (1 - 2 * m) * v) / 4)
FULL = [(0, 0), (1, 0), (1, 1), (0, 1)]
class B:
    """A mesh plus the simple convex shapes KSP collides with."""
    def __init__(s): s.m = Mesh(); s.col = []
    def quad(s, p, c, uv=FULL): s.m.add(p, [(0, 1, 2, 3)], [[cuv(c, *q) for q in uv]])
    def wall(s, a, b, z0, z1, c, du=12., dv=12.):
        """Vertical wall from a to b, outside on the right of a->b, split in tiles of about du x dv so the texture repeats."""
        a, b = np.array(a, float), np.array(b, float); n = max(1, round(np.linalg.norm(b - a) / du)); k = max(1, round((z1 - z0) / dv)); P = lambda i, j: (*(a + (b - a) * i / n), z0 + (z1 - z0) * j / k)
        for i in range(n):
            for j in range(k): s.quad([P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1)], c)
    def flat(s, x0, x1, y0, y1, z, c, up=True, d=15.):
        n, k = max(1, round((x1 - x0) / d)), max(1, round((y1 - y0) / d)); X, Y = np.linspace(x0, x1, n + 1), np.linspace(y0, y1, k + 1)
        for i in range(n):
            for j in range(k):
                q = [(X[i], Y[j], z), (X[i + 1], Y[j], z), (X[i + 1], Y[j + 1], z), (X[i], Y[j + 1], z)]; s.quad(q if up else q[::-1], c)
    def box(s, x0, x1, y0, y1, z0, z1, side="concrete", top=None, solid=True, du=12., dv=12., bottom=False):
        s.wall((x0, y0), (x1, y0), z0, z1, side, du, dv); s.wall((x1, y0), (x1, y1), z0, z1, side, du, dv); s.wall((x1, y1), (x0, y1), z0, z1, side, du, dv); s.wall((x0, y1), (x0, y0), z0, z1, side, du, dv)
        s.flat(x0, x1, y0, y1, z1, top or side)
        if bottom: s.flat(x0, x1, y0, y1, z0, side, False)
        if solid: s.hull([(x, y, z) for z in (z0, z1) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))])
    def hull(s, c):
        """Collider from 8 corners: bottom four then top four, counterclockwise from above."""
        F = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]; s.col.append((np.array(c, float), np.array([t for f in F for t in ((f[0], f[1], f[2]), (f[0], f[2], f[3]))])))
    def beam(s, a, b, w, c="steel", h=None):
        a, b = np.array(a, float), np.array(b, float); d = (b - a) / np.linalg.norm(b - a); up = np.array([0, 0, 1.]) if abs(d[2]) < .95 else np.array([0, 1., 0]); x = np.cross(d, up); x /= np.linalg.norm(x); y = np.cross(x, d); h = h or w
        R = [(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)]; V = [p + x * u + y * v for p in (a, b) for u, v in R]
        s.m.add(V, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (3, 2, 1, 0), (4, 5, 6, 7)], [[cuv(c, *q) for q in FULL]] * 6)
    def rev(s, prof, n, c, at=(0, 0, 0), axis="z", collide=None):
        """Turned shape. axis 'x' lays it down along +x."""
        def P(r, z, a):
            p = (r * cos(a), r * sin(a), z) if axis == "z" else (z, r * cos(a), r * sin(a)); return np.array(p) + at
        for k in range(len(prof) - 1):
            (r0, z0), (r1, z1) = prof[k], prof[k + 1]; cc = c if isinstance(c, str) else c[k]
            for i in range(n):
                a, b = 2 * pi * i / n, 2 * pi * (i + 1) / n; u0, u1 = (i % 4) / 4, (i % 4 + 1) / 4; q = [P(r0, z0, a), P(r0, z0, b), P(r1, z1, b), P(r1, z1, a)]
                if r0 < 1e-6: s.m.add([q[0], q[2], q[3]], [(0, 1, 2)], [[cuv(cc, .5, 0), cuv(cc, u1, 1), cuv(cc, u0, 1)]])
                elif r1 < 1e-6: s.m.add([q[0], q[1], q[2]], [(0, 1, 2)], [[cuv(cc, u0, 0), cuv(cc, u1, 0), cuv(cc, .5, 1)]])
                else: s.quad(q, cc, [(u0, 0), (u1, 0), (u1, 1), (u0, 1)])
        if collide:
            r, z0, z1 = collide; K = 12; V = np.array([P(r, z, 2 * pi * i / K) for z in (z0, z1) for i in range(K)])
            T = [t for i in range(K) for t in ((i, (i + 1) % K, K + (i + 1) % K), (i, K + (i + 1) % K, K + i))] + [(0, i + 1, i) for i in range(1, K - 1)] + [(K, K + i, K + i + 1) for i in range(1, K - 1)]; s.col.append((V, np.array(T)))

def plinth(b, x0, x1, y0, y1, h, slope=3., deep=25.):
    """Sloped sides of a raised apron, then a skirt far into the ground so no gap can show."""
    I = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]; e = h * slope; O = [(x0 - e, y0 - e), (x1 + e, y0 - e), (x1 + e, y1 + e), (x0 - e, y1 + e)]
    for k in range(4):
        i0, i1, o0, o1 = (np.array(p) for p in (I[k], I[(k + 1) % 4], O[k], O[(k + 1) % 4])); n = 6
        for j in range(n):
            f, g = j / n, (j + 1) / n; b.quad([(*(o0 + (o1 - o0) * f), -h), (*(o0 + (o1 - o0) * g), -h), (*(i0 + (i1 - i0) * g), 0), (*(i0 + (i1 - i0) * f), 0)], "concrete2")
        b.wall(O[k], O[(k + 1) % 4], -h - deep, -h, "concrete2", 40, 25)

def pad():
    b = B(); X0, X1, Y0, Y1 = APRON; T, H, D = TRENCH_X, TRENCH_HALF, TRENCH_D
    # apron around the trench opening
    plinth(b, X0, X1, Y0, Y1, PLINTH)
    for r in ((X0, X1, Y0, -H), (X0, X1, H, Y1), (X0, -T, -H, H), (T, X1, -H, H)): b.flat(*r, 0, "concrete")
    e = PLINTH * 3
    for x0, x1, y0, y1 in ((X0, X1, Y0, -H), (X0, X1, H, Y1), (X0, -T, -H, H), (T, X1, -H, H)): b.hull([(x, y, z) for z in (-PLINTH - 5, 0) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))])
    for (ax, ay, bx, by) in ((X0, Y0, X1, Y0), (X1, Y0, X1, Y1), (X1, Y1, X0, Y1), (X0, Y1, X0, Y0)):     # berm you can walk or drive up
        sx, sy = (0, -1) if ay == by == Y0 else (0, 1) if ay == by else (1, 0) if ax == X1 else (-1, 0); d = np.array([sx, sy]) * e; A, C = np.array([ax, ay]), np.array([bx, by])
        b.hull([(*(A + d), -PLINTH - 5), (*(C + d), -PLINTH - 5), (*C, -PLINTH - 5), (*A, -PLINTH - 5), (*(A + d), -PLINTH - .01), (*(C + d), -PLINTH - .01), (*C, 0), (*A, 0)])
    # trench: flat floor, ramps out to both ends, two-sided deflector
    F = TRENCH_FLAT; b.flat(-F, F, -H, H, -D, "scorch")
    for s in (-1, 1):
        p = [(s * F, -H, -D), (s * T, -H, 0), (s * T, H, 0), (s * F, H, -D)]; b.quad(p if s > 0 else p[::-1], "scorch")
        w = [(-T, s * H), (T, s * H)][::s]; n = 8
        for i in range(n):
            xs = [w[0][0] + (w[1][0] - w[0][0]) * k / n for k in (i, i + 1)]; zf = [-D if abs(x) <= F else -D * (T - abs(x)) / (T - F) for x in xs]
            q = [(xs[0], s * H, zf[0]), (xs[1], s * H, zf[1]), (xs[1], s * H, 0), (xs[0], s * H, 0)]; b.quad(q, "scorch")
        for x0, x1 in ((-T, -MOUNT_X), (MOUNT_X, T)): b.box(x0, x1, *sorted((s * H, s * (H + .8))), 0, 1.1, "concrete2", solid=False)
        # curved deflector face with water pipes
        n = 10; c = [(s * 11 * (1 - sin(pi / 2 * k / n)), -D + CREST * (1 - cos(pi / 2 * k / n))) for k in range(n + 1)]
        for (xa, za), (xb, zb) in zip(c, c[1:]): q = [(xa, -H + .3, za), (xa, H - .3, za), (xb, H - .3, zb), (xb, -H + .3, zb)]; b.quad(q if s > 0 else q[::-1], "steel")
        for y in np.arange(-H + .9, H - .5, 1.1):
            for (xa, za), (xb, zb) in list(zip(c, c[1:]))[::2]: b.beam((xa, y, za + .1), (xb, y, zb + .1), .16, "dark")
    b.hull([(x, y, z) for z, r in ((-D - 5, F), (-D, F)) for x, y in ((-r, -H), (r, -H), (r, H), (-r, H))])
    # launch mount: two thick walls beside the trench, a deck with the ring hole, open to east and west
    M, N, Z = MOUNT_X, MOUNT_Y, DECK_Z; under = Z - 5.5
    for s in (-1, 1):
        y0, y1 = sorted((s * H, s * N)); b.box(-M, M, y0, y1, 0, under, "panel", du=7, dv=7)
        for x in (-M, M):
            for k in range(3): z = 2.5 + 4 * k; b.box(x - .5, x + .5, y0 + .7, y1 - .7, z, z + .5, "steel", solid=False)
    K = 40; sq = []
    for i in range(K):                                   # square outline matched to the hole
        a = 2 * pi * i / K; c, s_ = cos(a), sin(a); t = min(M / max(abs(c), 1e-9), N / max(abs(s_), 1e-9)); sq.append((t * c, t * s_))
    for k, (cx, cy) in enumerate(((M, N), (-M, N), (-M, -N), (M, -N))):  # snap the nearest point to each corner
        i = min(range(K), key=lambda j: (sq[j][0] - cx) ** 2 + (sq[j][1] - cy) ** 2); sq[i] = (cx, cy)
    ring = [(HOLE_R * cos(2 * pi * i / K), HOLE_R * sin(2 * pi * i / K)) for i in range(K)]
    for i in range(K):
        j = (i + 1) % K; b.quad([(*ring[i], Z), (*sq[i], Z), (*sq[j], Z), (*ring[j], Z)], "steel"); b.quad([(*sq[i], under), (*ring[i], under), (*ring[j], under), (*sq[j], under)], "scorch")
        b.quad([(*sq[i], under), (*sq[j], under), (*sq[j], Z), (*sq[i], Z)], "panel"); b.quad([(*ring[j], under), (*ring[i], under), (*ring[i], Z), (*ring[j], Z)], "dark")
    for x0, x1, y0, y1 in ((-M, M, HOLE_R, N), (-M, M, -N, -HOLE_R), (-M, -HOLE_R, -HOLE_R, HOLE_R), (HOLE_R, M, -HOLE_R, HOLE_R)): b.hull([(x, y, z) for z in (under, Z) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))])
    b.hull([(x, y, z) for z in (REST_Z - 2, REST_Z) for x, y in ((-HOLE_R, -HOLE_R), (HOLE_R, -HOLE_R), (HOLE_R, HOLE_R), (-HOLE_R, HOLE_R))])   # hidden support
    for i in range(CLAMPS):
        a = 2 * pi * (i + .5) / CLAMPS; r = lambda q, w, z: (q * cos(a) - w * sin(a), q * sin(a) + w * cos(a), z)
        b.beam(r(HOLE_R + 1.3, 0, Z), r(HOLE_R + 1.3, 0, Z + .43), .9, "dark"); b.beam(r(HOLE_R + .9, 0, Z + .2), r(4.75, 0, Z + .2), .34, "yellow")
    for (x0, y0), (x1, y1) in zip(((-M, -N), (M, -N), (M, N), (-M, N)), ((M, -N), (M, N), (-M, N), (-M, -N))):  # handrail
        n = 8
        for k in range(n): f = k / n; p = (x0 + (x1 - x0) * f, y0 + (y1 - y0) * f); b.beam((*p, Z), (*p, Z + 1.1), .07, "yellow")
        for h in (.55, 1.1): b.beam((x0, y0, Z + h), (x1, y1, Z + h), .06, "yellow")
    for k in range(16):                                   # stairs on the south wall
        b.box(-M + 1 + k * 1.5, -M + 2.6 + k * 1.5, -N - 1.6, -N, k * Z / 16, k * Z / 16 + .2, "grid", solid=False, bottom=True)
    for i, x in enumerate((-9, -5, 5, 9)): b.beam((x, Y1 - 6, .8), (x, N, .8), .9, "tank"); b.beam((x, N + .5, .8), (x, N + .5, under - 1), .9, "tank")   # water mains
    for x, y in ((X0 + 12, Y0 + 12), (X1 - 12, Y0 + 12)):    # floodlight masts
        b.beam((x, y, 0), (x, y, 32), .5, "white"); b.box(x - 1.8, x + 1.8, y - .3, y + .3, 31, 33.5, "glass", solid=False, bottom=True)
    return b

def tower():
    b = B(); W, Y, Hh, n = TOWER_W / 2, TOWER_Y, TOWER_H, TOWER_N; base = 7.; sec = (Hh - base) / n; C = [(-W, Y - W), (W, Y - W), (W, Y + W), (-W, Y + W)]
    b.box(-W - 1.5, W + 1.5, Y - W - 1.5, Y + W + 1.5, 0, base, "panel", "steel", du=5, dv=7)
    for x, y in C: b.beam((x, y, base), (x, y, Hh), 1.1, "dark")
    for k in range(2 * n):
        z0, z1 = base + k * sec / 2, base + (k + 1) * sec / 2
        for i in range(4):
            (x0, y0), (x1, y1) = C[i], C[(i + 1) % 4]; mx, my = (x0 + x1) / 2, (y0 + y1) / 2; b.beam((x0, y0, z1), (x1, y1, z1), .75, "dark")
            b.beam((x0, y0, z0), (mx, my, z1), .5, "dark"); b.beam((x1, y1, z0), (mx, my, z1), .5, "dark")
        if k % 2: b.box(-W + .5, W - .5, Y - W + .5, Y + W - .5, z1 - .1, z1 + .1, "grid", solid=False, bottom=True)
        s = 1 if k % 2 else -1; b.beam((s * 3.5, Y + 3.6, z0), (-s * 3.5, Y + 3.6, z1), 1.1, "grid", .3)       # stairs
    b.box(-2, 1.5, Y - 1.5, Y + 1.8, base, Hh + 3, "panel", solid=False, du=4, dv=8)                                  # lift shaft
    for x in (-W, W): b.beam((x, Y - W - .75, base), (x, Y - W - .75, Hh), .5, "steel")                                 # rails for the arms
    b.box(-W - .6, W + .6, Y - W - .6, Y + W + .6, Hh - .5, Hh, "dark", "grid", solid=False, bottom=True); b.beam((0, Y, Hh + 3), (0, Y, Hh + ROD_H), .25, "white")
    b.beam((0, Y - W - 1, Hh - 2.5), (0, Y + W + 3, Hh - 2.5), 1.6, "dark"); 
    for x in (-3, 3): b.beam((x, Y - W - .9, Hh - 2), (x, Y - W - .9, ARM_Z + 6), .12, "black")                       # hoist cables
    b.hull([(x, y, z) for z in (0, Hh) for x, y in C])
    # ship fuel arm, swung aside
    z = 91.; p = (W, Y - W, z); q = (W + 13, Y - W - 7, z)
    for o in (-1.4, 1.4):
        for h in (0, 3.4): b.beam((p[0], p[1] + o, z + h), (q[0], q[1] + o, z + h), .4, "dark")
    for k in range(6):
        f, g = k / 6, (k + 1) / 6; L = lambda t, o, h: (p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t + o, z + h)
        for o in (-1.4, 1.4): b.beam(L(f, o, 0), L(g, o, 3.4), .25, "dark"); b.beam(L(g, o, 0), L(g, o, 3.4), .25, "dark")
    b.beam((q[0], q[1], z + 1.7), (q[0] + 1.4, q[1] - .75, z + 1.7), 2.6, "steel")
    return b

def arms():
    """The fixed carriage that holds the two catch arms."""
    b = B(); W, Y = TOWER_W / 2, TOWER_Y - TOWER_W / 2; Z = ARM_Z
    for z in (Z - 4, Z + 5): b.beam((-W - 1.5, Y - 1.6, z), (W + 1.5, Y - 1.6, z), 1.4, "dark")
    for x in (-W - .9, W + .9):
        b.beam((x, Y - 1.6, Z - 4.6), (x, Y - 1.6, Z + 5.6), 1.6, "dark")
        for z in (Z - 4, Z + 5): b.beam((x, Y - 1.6, z), (x, Y + 1.6, z), .9, "steel")
        for z in (Z - 6, Z + 1.2): b.beam((x, Y - 1.8, z), (x, HINGE[1] - .6, z), 1.5, "steel", .5)      # hinge lugs above and below the arm
    b.beam((-W, Y - 1.6, Z - 3.5), (W, Y - 1.6, Z + 4.5), .7, "dark"); b.beam((W, Y - 1.6, Z - 3.5), (-W, Y - 1.6, Z + 4.5), .7, "dark")
    return b

def arm(s):
    """One catch arm (s = 1 east, -1 west). Its origin is the hinge; it points straight south, at the pad, with no opening angle."""
    b = B(); L = ARM_LEN; k = 9; P = lambda t, w, z: (-s * w, -t, z); hh = lambda t: 5.6 - 2.6 * t / L       # w > 0 is the side facing the rocket
    for w in (-1.3, 1.3):
        b.beam(P(0, w, 0), P(L, w, 0), .8, "dark"); b.beam(P(0, w, -hh(0)), P(L, w, -hh(L)), .6, "dark")
        for i in range(k):
            t, u = L * i / k, L * (i + 1) / k; b.beam(P(t, w, -hh(t)), P((t + u) / 2, w, 0), .38, "dark"); b.beam(P((t + u) / 2, w, 0), P(u, w, -hh(u)), .38, "dark")
    for i in range(k + 1): t = L * i / k; b.beam(P(t, -1.3, 0), P(t, 1.3, 0), .35, "dark"); b.beam(P(t, -1.3, -hh(t)), P(t, 1.3, -hh(t)), .35, "dark")
    b.beam((0, 0, -hh(0) - .4), (0, 0, .9), .9, "steel")                                                       # hinge pin
    b.beam(P(L * .35, 0, .65), P(L, 0, .65), 1.5, "steel", .5); b.beam(P(L * .35, 1.5, .1), P(L, 1.5, .1), .5, "black", 1.2)   # catch rail, and bumper on the rocket's side
    b.hull([(x, y, z) for z in (-3, .9) for x, y in ((-1.6, -L), (1.6, -L), (1.6, 0), (-1.6, 0))]); return b

def farm():
    b = B(); fx, fy = FARM; x0, x1, y0, y1 = fx - 48, fx + 48, fy - 38, fy + 38; plinth(b, x0, x1, y0, y1, PLINTH); b.flat(x0, x1, y0, y1, 0, "concrete"); b.hull([(x, y, z) for z in (-PLINTH - 5, 0) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))])
    for i in range(8):                                     # tall insulated tanks
        x, y = fx - 36 + 17 * (i % 4), fy + 8 + 17 * (i // 4); r = 6.; b.rev([(r, 0), (r, 6.5), (r, 13), (r, 19.5), (r * .8, 21.6), (r * .42, 22.8), (0, 23.2)], 32, ["tank"] * 3 + ["white"] * 3, (x, y, 0), collide=(r, 0, 21))
        b.beam((x, y - r - .5, 0), (x, y - r - .5, 21), .8, "grid", .15); b.beam((x, y, 22.8), (x, y, 25), .25, "steel")
    for i in range(9):                                     # horizontal tanks on saddles
        x, y = fx - 40, fy - 30 + 3.9 * i if i < 8 else fy - 30
        if i == 8: continue
        r = 1.65; L = 26.; b.rev([(0, 0), (r * .7, .35), (r, 1.2), (r, L / 2), (r, L - 1.2), (r * .7, L - .35), (0, L)], 20, "white", (x, y, 2.6), "x", collide=(r, .5, L - .5))
        for u in (4, L - 4): b.box(x + u - .4, x + u + .4, y - 1.3, y + 1.3, 0, 1.5, "concrete2", solid=False)
        if i % 2 == 0: b.rev([(0, 0), (r * .7, .35), (r, 1.2), (r, 20.8), (r * .7, 21.65), (0, 22)], 20, "white", (x + 32, y, 2.6), "x", collide=(r, .5, 21.5))
    for i in range(6): b.box(fx + 20 + (i % 3) * 8, fx + 26 + (i % 3) * 8, fy - 32 + 12 * (i // 3), fy - 23 + 12 * (i // 3), 0, 4.5, "panel", "grid", du=6, dv=5)   # pumps and chillers
    for k in range(4): y = fy + 3 + k * 1.3 - 2; b.beam((x0 + 6, y, 3 + .0 * k), (x1 + 88, y, 3), .6, ("tank", "white", "steel", "white")[k])                         # pipe rack to the pad
    for x in np.arange(x0 + 6, x1 + 88, 9): b.beam((x, fy + .4, 2.5), (x, fy + 5.6, 2.5), .3, "dark"); b.beam((x, fy + .6, -PLINTH - 1), (x, fy + .6, 2.6), .3, "dark"); b.beam((x, fy + 5.4, -PLINTH - 1), (x, fy + 5.4, 2.6), .3, "dark")
    for k in range(4): y = 46.9 + k * 1.3; b.beam((x0 + 14, y, 3), (-292, y, 3), .6, ("tank", "white", "steel", "white")[k])       # pipe rack to the second pad
    for x in np.arange(-290, x0 + 14, 9.4): b.beam((x, 46.3, 2.5), (x, 51.4, 2.5), .3, "dark"); b.beam((x, 46.4, -PLINTH - 1), (x, 46.4, 2.6), .3, "dark"); b.beam((x, 51.3, -PLINTH - 1), (x, 51.3, 2.6), .3, "dark")
    return b

def bay():
    """Mega Bay: a tall plain assembly hall. Scenery only."""
    b = B(); W, L, H = BAY; x0, x1, y0, y1 = -W / 2, W / 2, -L / 2, L / 2; plinth(b, x0 - 18, x1 + 18, y0 - 45, y1 + 12, 2.); b.flat(x0 - 18, x1 + 18, y0 - 45, y1 + 12, 0, "concrete"); b.hull([(x, y, z) for z in (-7, 0) for x, y in ((x0 - 18, y0 - 45), (x1 + 18, y0 - 45), (x1 + 18, y1 + 12), (x0 - 18, y1 + 12))])
    b.box(x0, x1, y0, y1, 0, H, "panel", "roof", du=15, dv=12)
    dw = 15.; b.wall((-dw, y0 - .3), (dw, y0 - .3), 0, H - 12, "door", 15, 9); b.flat(-dw, dw, y0 - .3, y0, H - 12, "dark")
    for z in np.linspace(0, H - 12, 9): b.beam((-dw - .4, y0 - .5, z), (dw + .4, y0 - .5, z), .5, "dark")
    for x in (-dw - .4, dw + .4): b.beam((x, y0 - .5, 0), (x, y0 - .5, H - 12), .9, "dark")
    for x in (x0 - .12, x1 + .12):
        for k in range(1, 8): z = k * H / 8; s = 1 if x > 0 else -1; p = [(x, -s * L * .42, z - 1), (x, s * L * .42, z - 1), (x, s * L * .42, z + 1.2), (x, -s * L * .42, z + 1.2)]; b.quad(p, "window", [(0, 0), (1, 0), (1, 1), (0, 1)])
    b.box(-W / 2 - .4, W / 2 + .4, y0 - .4, y1 + .4, H - 3, H + 1.2, "dark", "roof", solid=False, bottom=True)
    return b

def mission():
    """Mission Control, Building 30: windowless operations wing, lobby, office wing and the later five-storey south wing."""
    b = B(); A, C, n = MOW; h = n * FLOOR; plinth(b, -85, 85, -75, 70, 1.); b.flat(-85, 85, -75, 70, 0, "concrete"); b.hull([(x, y, z) for z in (-6, 0) for x, y in ((-85, -75), (85, -75), (85, 70), (-85, 70))])
    def fins(x0, x1, y0, y1, z0, z1, d=5.2):               # vertical ribs between the wall panels
        for x in np.arange(x0, x1 + .1, d):
            for y in (y0 - .15, y1 + .15): b.beam((x, y, z0), (x, y, z1), .4, "white")
        for y in np.arange(y0, y1 + .1, d):
            for x in (x0 - .15, x1 + .15): b.beam((x, y, z0), (x, y, z1), .4, "white")
    def offices(x0, x1, y0, y1, floors, fh, z=0.):
        for k in range(floors): b.box(x0, x1, y0, y1, z + k * fh, z + (k + 1) * fh, "window", "roof", solid=False, du=5.2, dv=fh)
        b.hull([(x, y, q) for q in (0, z + floors * fh) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]); t = z + floors * fh
        for w in ((x0 - .5, x1 + .5, y0 - .5, y0 + .3), (x0 - .5, x1 + .5, y1 - .3, y1 + .5), (x0 - .5, x0 + .3, y0, y1), (x1 - .3, x1 + .5, y0, y1)): b.box(*w, t - .2, t + 1.1, "white", solid=False, bottom=True)
    x0, x1, y0, y1 = 8, 8 + A, 6, 6 + C; b.box(x0, x1, y0, y1, 0, h + 1, "white", "roof", du=5.2, dv=FLOOR); fins(x0, x1, y0, y1, 0, h + 1)
    b.box(x0 - .5, x1 + .5, y0 - .5, y1 + .5, h + 1, h + 2, "white", "roof", solid=False, bottom=True)
    for i in range(6): b.box(x0 + 8 + 13 * (i % 3), x0 + 15 + 13 * (i % 3), y0 + 12 + 18 * (i // 3), y0 + 19 + 18 * (i // 3), h + 2, h + 4.6, "panel", "grid", solid=False, du=7, dv=4)
    offices(-18, 8, 22, 44, 3, 4.4)                         # lobby wing
    ax, ay, an = ADMIN; offices(-18 - ay, -18, -20, -20 + ax, an, 4.4)   # office wing, long side north to south
    b.box(-20, -12, 18, 22, 0, 4, "glass", "white", du=4, dv=4)
    sx, sy, sn = SOUTH; X0, Y1 = 10, -2; b.box(X0, X0 + sx, Y1 - sy, Y1, 0, sn * 4.6, "white", "roof", du=6, dv=4.6); fins(X0, X0 + sx, Y1 - sy, Y1, 0, sn * 4.6, 6)
    for k in range(1, sn): b.wall((X0 + 6, Y1 - sy - .1), (X0 + sx - 6, Y1 - sy - .1), k * 4.6 + 1, k * 4.6 + 3.2, "window", 6, 3)
    b.box(20, 40, -2, 6, 0, 9, "white", "roof", du=5, dv=4.5)
    b.box(-60, -40, -66, -50, 0, 6, "white", "roof", du=5, dv=6)        # emergency power building
    for x in (-54, -46): b.rev([(.6, 6), (.6, 10)], 10, "steel", (x, -58, 0))
    b.rev([(.9, 0), (.8, 4)], 12, "concrete", (-60, 40, 0))               # tracking dish
    n = 6; b.rev([(0, 4.2)] + [(5.5 * k / n, 4.2 + 2.2 * (k / n) ** 2) for k in range(1, n + 1)], 24, "white", (-60, 40, 0)); b.rev([(5.5 * k / n, 4.1 + 2.2 * (k / n) ** 2) for k in range(n, 0, -1)] + [(0, 4.1)], 24, "panel", (-60, 40, 0)); b.beam((-60, 40, 4.2), (-60, 40, 8.6), .2, "steel")
    return b

def saturn():
    """The Saturn V lying down at Rocket Park, on cradles."""
    b = B(); L = SATURN_L; r1, r4, rc = S1_D / 2, S4_D / 2, CSM_D / 2; z = r1 + 2.6; at = (-L / 2, 0, z); plinth(b, -66, 66, -16, 16, 1.); b.flat(-66, 66, -16, 16, 0, "concrete"); b.hull([(x, y, q) for q in (-6, 0) for x, y in ((-66, -16), (66, -16), (66, 16), (-66, 16))])
    P = [(0, 3.5), (r1, 3.5), (r1, 9), (r1, 14), (r1, 24), (r1, 30), (r1, 42), (r1, 48), (r1, 56), (r1, 66), (r4, 73), (r4, 80), (r4, 85), (rc, 93.6), (rc, 101), (.35, 104.6), (.35, 108.5), (0, L)]
    b.rev(P, 36, ["black", "white", "black", "white", "black", "white", "black", "white", "white", "white", "black", "white", "white", "tank", "white", "steel", "steel"], at, "x", collide=(r1, 0, 70)); 
    for q in range(5):
        a = pi / 4 + pi / 2 * q; y, w = (0, 0) if q == 4 else (3.6 * cos(a), 3.6 * sin(a)); b.rev([(1.75, -2.4), (1.35, -.5), (.75, 1.5), (.7, 3.5)], 20, "steel", (at[0], y, z + w), "x"); b.rev([(.65, 1.4), (1.3, -.5), (1.7, -2.4)][::1], 20, "black", (at[0], y, z + w), "x")
    for q in range(4):
        a = pi / 4 + pi / 2 * q; c, s = cos(a), sin(a); b.rev([(2.1, 3.4), (1.3, 7), (0, 10)], 16, "white", (at[0], 4.3 * c, z + 4.3 * s), "x"); b.beam((at[0] + 4.5, 5.6 * c, z + 5.6 * s), (at[0] + 4.5, 8.4 * c, z + 8.4 * s), .25, "white", 2.5)
    for x in np.r_[np.arange(8, 66, 9), 76, 84, 97]:
        r = r1 if x < 67 else r4 if x < 86 else rc; b.box(at[0] + x - .6, at[0] + x + .6, -r * .75, r * .75, 0, z - r * .66, "steel", solid=False)
    return b
MODELS = dict(starbase_pad=pad, starbase_tower=tower, starbase_arms=arms, starbase_arm_e=lambda: arm(1), starbase_arm_w=lambda: arm(-1), starbase_farm=farm, starbase_bay=bay, jsc_mission=mission, jsc_saturn=saturn)
