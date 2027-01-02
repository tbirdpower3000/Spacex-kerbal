"""Walks through the packed rooms: reads ../out/StarshipCabin/PluginData like the plugin does. Draws the two walking maps to /tmp/walkmap.png."""
import os, struct
import numpy as np
from PIL import Image
from math import pi
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "out", "StarshipCabin", "PluginData"); D2, HX, BAD = 2.35, 2.75, 0
def ok(t, c):
    global BAD; BAD += not c; print("ok  " if c else "BAD ", t)
def read(n):
    b = b"".join(open(p, "rb").read() for p in [os.path.join(OUT, n + ".room" + (str(i) if i > 1 else "")) for i in range(1, 9)] if os.path.exists(p)); assert b[:5] == b"ROOM1"; k = 5; c, = struct.unpack_from("<i", b, k); k += 4; parts = []
    for _ in range(c):
        t, l = b[k], b[k + 1]; name = b[k + 2:k + 2 + l].decode(); k += 2 + l; p, q = struct.unpack_from("<2i", b, k); k += 8; P = np.frombuffer(b, "<f4", p * 3, k).reshape(-1, 3); k += p * 12; U = np.frombuffer(b, "<f4", p * 2, k).reshape(-1, 2); k += p * 8; I = np.frombuffer(b, "<i4", q, k).reshape(-1, 3); k += q * 4; parts.append((t, name, P, U, I))
    cell, x0, y0, nx, ny = struct.unpack_from("<3f2i", b, k); k += 20; m = np.frombuffer(b, "u1", nx * ny, k).reshape(nx, ny) != 0; assert len(b) == k + nx * ny; return parts, (cell, x0, y0), m
S = {}
for n in ("deck1", "deck2"):
    parts, (c, x0, y0), m = read(n); S[n] = m; at = lambda x, y: m[int((x - x0) / c), int((y - y0) / c)]; ok(f"{n}: {len(parts)} pieces, {sum(len(p[4]) for p in parts)} triangles, {m.sum() * c * c:.1f} m2", all(p[4].max() < len(p[2]) and np.isfinite(p[2]).all() for p in parts)); ok(f"{n}: picture coordinates inside the picture", all(p[3].min() > -.01 and p[3].max() < 1.01 for p in parts if p[0] == 0))
    f = os.path.join(OUT, n + ".bc7"); s = b"".join(open(q, "rb").read() for q in (f, f + "2") if os.path.exists(q)); w, = struct.unpack_from("<i", s, 4); want = 0; q = w
    while True:
        want += max(1, (q + 3) // 4) ** 2 * 16
        if q == 1: break
        q //= 2
    ok(f"{n}: picture {w} x {w} with all its small copies, {len(s) / 2**20:.0f} MB", len(s) == 12 + want); ok(f"{n}: nobody walks through the wall", not any(m[i, j] and np.hypot(x0 + (i + .5) * c, y0 + (j + .5) * c) > 4.06 for i in range(len(m)) for j in range(len(m))))
    places = {"deck1": {"start": (-2.9, 0), "hatch": (-3.7, 0), "middle aisle": (0, 0), "beside the seats": (0, 2.4), "other side": (0, -2.4), "galley": (2.6, -1.5), "crew port": (-2.1, 2.75), "foot of the ladder": (HX - .36, 0)}, "deck2": {"start": (1.35, 0), "behind the pilots": (1.35, 1.2), "windows, left": (-.8, -2.6), "windows, right": (-.8, 2.6), "in front of the desk": (-2.2, 0), "cupboards": (2.6, 2.0), "top of the ladder": (HX - .36, 0)}}[n]
    for t, (x, y) in places.items(): ok(f"{n}: you can stand at the {t}", any(at(x + a * .05, y + b * .05) for a in range(-3, 4) for b in range(-3, 4)))
im = np.concatenate([np.kron(S[k][::-1].astype("u1") * 200 + 30, np.ones((4, 4), "u1")) for k in S], 1); Image.fromarray(im).save("/tmp/walkmap.png"); print("ALL OK" if not BAD else "%d BAD" % BAD)
