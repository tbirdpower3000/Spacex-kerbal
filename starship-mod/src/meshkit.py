"""Small deterministic mesh toolkit (numpy only). z is up; azimuth 0 = +x, counterclockwise from above."""
import numpy as np
from math import cos, sin, pi, radians, atan2
SW = 16                      # swatch columns in the strip at the bottom of every texture
STRIP = 1 / 16               # height of that strip, as a fraction of the texture
S = {k: i for i, k in enumerate(
    "steel dark tile nozzle nozzle_in copper glass white pipe black vac_low steel_lt rust plate foil red".split())}

# Small parts, listed in parts.FINE (engines, fins, legs, thrusters) use a patch of real texture for each material instead of one flat color.
# Every patch is (left, bottom, width, height) as fractions of the texture; textures.py paints them.
FINE = False
PATCH = dict(nozzle=(0, 0, .5, .5), nozzle_in=(.5, 0, .5, .25), vac_low=(.5, .25, .5, .25), **{k: (i % 4 / 4, .5 + i // 4 / 4, .25, .25) for i, k in enumerate("steel steel_lt dark pipe copper black white plate".split())})
def fine(make):
    """Wraps a function that draws a part, so that its faces point at the patches"""
    def run(*a, **k):
        global FINE; old, FINE = FINE, True
        try: return make(*a, **k)
        finally: FINE = old
    return run
def patch(name, u, v): x, y, w, h = PATCH[name]; m = .004; return (x + m + (w - 2 * m) * min(1, max(0, u)), y + m + (h - 2 * m) * min(1, max(0, v)))
def flat(name, pts, size=1.2):
    """UVs for one flat face, true size where it fits, from a spot in the patch that depends on where the face is"""
    p = [np.asarray(q, float) for q in pts]; n = np.cross(p[1] - p[0], p[2] - p[0]); n = np.cross(p[2] - p[0], p[-1] - p[0]) if n @ n < 1e-12 else n; e = [p[(i + 1) % len(p)] - p[i] for i in range(len(p))]; x = max(e, key=lambda q: q @ q); x = x / (np.linalg.norm(x) or 1); y = np.cross(n / (np.linalg.norm(n) or 1), x)
    a = np.array([[(q - p[0]) @ y, (q - p[0]) @ x] for q in p]); a -= a.min(0); w = a.max(0); k = max(size, w.max()); a /= k; o = (np.abs(np.sin(p[0] @ (12.9, 78.2, 37.7) + np.array([0, 2.4])) * 437.5) % 1) * (1 - w / k); return [patch(name, *(q + o)) for q in a]
def sw(name): return ((S[name] + .5) / SW, STRIP / 2)
def pol(r, a, z): a = radians(a); return np.array([r * cos(a), r * sin(a), z])

class Mesh:
    def __init__(s): s.v, s.f, s.uv = [], [], []
    def add(s, verts, faces, uvs):
        """uvs: one (u,v) for every face, or a list of per-corner uv lists."""
        b = len(s.v); s.v += [np.asarray(p, float) for p in verts]
        for i, f in enumerate(faces):
            s.f.append([b + k for k in f])
            s.uv.append([uvs] * len(f) if isinstance(uvs, tuple) else uvs[i])
        return s
    def join(s, o, rot=0, t=(0, 0, 0)):
        c, n = cos(radians(rot)), sin(radians(rot)); M = np.array([[c, -n, 0], [n, c, 0], [0, 0, 1]])
        b = len(s.v); s.v += [M @ p + np.asarray(t, float) for p in o.v]
        s.f += [[b + k for k in f] for f in o.f]; s.uv += [list(u) for u in o.uv]; return s
    def mirror_y(s):
        s.v = [p * (1, -1, 1) for p in s.v]; s.f = [f[::-1] for f in s.f]; s.uv = [u[::-1] for u in s.uv]; return s

    def arrays(s, crease=38):
        """Triangulated, unwelded arrays with smooth normals split at sharp edges."""
        V = np.array(s.v); tri, tuv = [], []
        for f, u in zip(s.f, s.uv):
            for i in range(1, len(f) - 1):
                tri.append((f[0], f[i], f[i + 1])); tuv.append((u[0], u[i], u[i + 1]))
        tri = np.array(tri); tuv = np.array(tuv, float)
        n = np.cross(V[tri[:, 1]] - V[tri[:, 0]], V[tri[:, 2]] - V[tri[:, 0]])
        ar = np.linalg.norm(n, axis=1); k = ar > 1e-9; tri, tuv, n, ar = tri[k], tuv[k], n[k], ar[k]
        un = n / ar[:, None]
        _, w = np.unique(np.round(V, 5), axis=0, return_inverse=True); w = w.ravel()
        adj = {}
        for i, t in enumerate(tri):
            for c in t: adj.setdefault(w[c], []).append(i)
        cc = cos(radians(crease)); out = {}; P, N, U, I = [], [], [], []
        for i, t in enumerate(tri):
            row = []
            for j, c in enumerate(t):
                a = adj[w[c]]; m = un[a] @ un[i] > cc
                q = (n[a] * m[:, None]).sum(0); q = q / np.linalg.norm(q)
                key = (w[c], *np.round(q, 3), *np.round(tuv[i, j], 5))
                if key not in out:
                    out[key] = len(P); P.append(V[c]); N.append(q); U.append(tuv[i, j])
                row.append(out[key])
            I.append(row)
        return np.array(P), np.array(N), np.array(U), np.array(I)

def rev(m, prof, n=64, uv="steel", hull=None, caps=(False, False), ctr=(0, 0), a0=0):
    """Turn a (r,z) profile, listed bottom to top on the outside, about the axis.
    hull=(z0,z1) maps the surface onto the hull area of the texture; otherwise a flat swatch."""
    rows = []; verts = []
    for r, z in prof:
        rows.append(len(verts))
        for i in range(n + 1):
            a = -pi + 2 * pi * i / n + a0; verts.append((r * cos(a) + ctr[0], r * sin(a) + ctr[1], z))
    F, U = [], []; ln = lambda k: uv if isinstance(uv, str) else uv[k]; arc = [np.hypot(prof[k + 1][0] - prof[k][0], prof[k + 1][1] - prof[k][1]) for k in range(len(prof) - 1)]
    vv = lambda z: STRIP + (1 - STRIP) * min(1, max(0, (z - hull[0]) / (hull[1] - hull[0])))
    for k in range(len(prof) - 1):
        for i in range(n):
            F.append((rows[k] + i, rows[k] + i + 1, rows[k + 1] + i + 1, rows[k + 1] + i))
            if hull:
                v0, v1 = vv(prof[k][1]), vv(prof[k + 1][1]); U.append([(i / n, v0), ((i + 1) / n, v0), ((i + 1) / n, v1), (i / n, v1)])
            elif FINE:
                a = k; b = k
                while a and ln(a - 1) == ln(k): a -= 1
                while b < len(arc) - 1 and ln(b + 1) == ln(k): b += 1
                L = sum(arc[a:b + 1]); v0 = sum(arc[a:k]) / L; v1 = v0 + arc[k] / L; U.append([patch(ln(k), x, y) for x, y in ((i / n, v0), ((i + 1) / n, v0), ((i + 1) / n, v1), (i / n, v1))])
            else: U.append([sw(uv if isinstance(uv, str) else uv[k])] * 4)
    m.add(verts, F, U)
    for c, k in zip(caps, (0, -1)):
        if c:
            r, z = prof[k]; ring = [(r * cos(2 * pi * i / n) + ctr[0], r * sin(2 * pi * i / n) + ctr[1], z) for i in range(n)]
            f = tuple(range(n)) if k else tuple(range(n))[::-1]; c = c if isinstance(c, str) else "steel"; m.add(ring, [f], [flat(c, [ring[j] for j in f])] if FINE else sw(c))
    return m

def frame(d):
    d = d / np.linalg.norm(d); h = np.array([0, 0, 1.]) if abs(d[2]) < .9 else np.array([1., 0, 0])
    x = np.cross(h, d); x /= np.linalg.norm(x); return x, np.cross(d, x), d

def tube(m, pts, r, n=8, uv="pipe", closed=False):
    pts = [np.asarray(p, float) for p in pts]; rs = r if hasattr(r, "__len__") else [r] * len(pts)
    V, F = [], []; k = len(pts); x = None
    for i, p in enumerate(pts):
        a = pts[i - 1] if (i or closed) else p; b = pts[(i + 1) % k] if (i < k - 1 or closed) else p
        d = b - a; d /= np.linalg.norm(d)
        if x is None: x = frame(d)[0]
        x = x - d * (x @ d); x /= np.linalg.norm(x); y = np.cross(d, x)
        V += [p + rs[i] * (x * cos(2 * pi * j / n) + y * sin(2 * pi * j / n)) for j in range(n)]
    for i in range(k if closed else k - 1):
        for j in range(n):
            a, b = i * n, ((i + 1) % k) * n; F.append((a + j, a + (j + 1) % n, b + (j + 1) % n, b + j))
    if not closed: F += [tuple(range(n))[::-1], tuple((k - 1) * n + j for j in range(n))]
    if not FINE: return m.add(V, F, sw(uv))
    P = pts + pts[:1] if closed else pts; d = np.r_[0, np.cumsum([np.linalg.norm(b - a) for a, b in zip(P, P[1:])])]; T = max(d[-1], 1.2 if not closed else 0); U = []
    for i in range(k if closed else k - 1):
        for j in range(n): U.append([patch(uv, x, y / T) for x, y in ((j / n, d[i]), ((j + 1) / n, d[i]), ((j + 1) / n, d[i + 1]), (j / n, d[i + 1]))])
    return m.add(V, F, U + [flat(uv, [V[c] for c in f]) for f in F[len(U):]])

def torus(m, R, z, r, n=48, k=6, uv="pipe", ctr=(0, 0)):
    return tube(m, [(R * cos(2 * pi * i / n) + ctr[0], R * sin(2 * pi * i / n) + ctr[1], z) for i in range(n)], r, k, uv, True)

def hexa(m, c, uv="steel"):
    """Box from 8 corners: bottom four then top four, each counterclockwise seen from above."""
    F = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]; return m.add(c, F, [flat(uv, [c[i] for i in f]) for f in F] if FINE else sw(uv))

def rbox(m, az, r0, r1, w, z0, z1, uv="steel", r1t=None, w1=None):
    """Box on the hull at an azimuth: radial r0..r1, width w round the hull, height z0..z1. r1t = outer radius at the top."""
    c, s = cos(radians(az)), sin(radians(az)); w1 = w if w1 is None else w1; r1t = r1 if r1t is None else r1t
    P = lambda r, y, z: (r * c - y * s, r * s + y * c, z)
    return hexa(m, [P(r0, -w/2, z0), P(r1, -w1/2, z0), P(r1, w1/2, z0), P(r0, w/2, z0),
                    P(r0, -w/2, z1), P(r1t, -w1/2, z1), P(r1t, w1/2, z1), P(r0, w/2, z1)], uv)

def inset(poly, d):
    """Move every edge of a convex counterclockwise polygon inward by d."""
    P = np.array(poly, float); n = len(P); L = []
    for i in range(n):
        a, b = P[i], P[(i + 1) % n]; e = (b - a) / np.linalg.norm(b - a); L.append((a + d * np.array([-e[1], e[0]]), e))
    out = []
    for i in range(n):
        (p, e), (q, g) = L[i - 1], L[i]; t = np.linalg.solve(np.array([e, -g]).T, q - p); out.append(p + e * t[0])
    return out

def slab(m, poly, thick, place, uvbox, face_uv=("a", "b"), steps=3):
    """Flat panel with rounded edges. poly is convex, counterclockwise in (o,z). thick(o) gives thickness.
    place(o,z,t) -> xyz. Each face uses its own half of the texture: 'a' left, 'b' right."""
    rows = []; V = []
    T = max(thick(p[0]) for p in poly)
    for k in range(-steps, steps + 1):
        th = pi / 2 * k / steps; q = inset(poly, T / 2 * (1 - cos(th))) if k else [np.array(p, float) for p in poly]
        rows.append((len(V), q)); V += [place(p[0], p[1], thick(p[0]) / 2 * sin(th)) for p in q]
    (o0, o1, z0, z1), n = uvbox, len(poly)
    def uv(p, h): return ((0 if h == "a" else .5) + .01 + .48 * (p[0] - o0) / (o1 - o0), STRIP + .005 + (.99 - STRIP) * (p[1] - z0) / (z1 - z0))
    F, U = [], []
    for k in range(2 * steps):
        (a, p), (b, q) = rows[k], rows[k + 1]; h = face_uv[0] if k < steps else face_uv[1]
        for i in range(n):
            j = (i + 1) % n; F.append((a + i, a + j, b + j, b + i)); U.append([uv(p[i], h), uv(p[j], h), uv(q[j], h), uv(q[i], h)])
    a, p = rows[0]; F.append(tuple(a + i for i in range(n))[::-1]); U.append([uv(x, face_uv[0]) for x in p][::-1])
    a, p = rows[-1]; F.append(tuple(a + i for i in range(n))); U.append([uv(x, face_uv[1]) for x in p])
    return m.add(V, F, U)
