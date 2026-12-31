"""python build.py  ->  out/GameData/StarbaseJSC (KSP models and texture), out/meshes, out/report.json. Needs numpy only."""
import os, sys, json, struct, zlib, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import sites, textures, muwrite, figures as f
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "out"); G = os.path.join(OUT, "GameData", "StarbaseJSC", "Models"); os.makedirs(G, exist_ok=True); os.makedirs(os.path.join(OUT, "meshes"), exist_ok=True)
def png(p, a):
    h, w, c = a.shape; raw = b"".join(b"\0" + a[i].tobytes() for i in range(h)); k = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    open(p, "wb").write(b"\x89PNG\r\n\x1a\n" + k(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) + k(b"IDAT", zlib.compress(raw, 6)) + k(b"IEND", b""))
png(os.path.join(G, "buildings.png"), textures.make(sites.CELL)); rep = {}
for n, fn in sites.MODELS.items():
    b = fn(); P, N, U, I = b.m.arrays(30); np.savez(os.path.join(OUT, "meshes", n + ".npz"), P=P, N=N, U=U, I=I)
    for V, T in b.col: v = V[T]; q = np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]); s = ((v.mean(1) - V.mean(0)) * q).sum(1); assert s.min() > -1e-6, (n, "collider faces must point outward", V)
    muwrite.build(os.path.join(G, n + ".mu"), n, (P, N, U, I), 1.0, np.zeros(3), ["buildings"], shader="KSP/Specular", colliders=b.col, empties=[("spawn", (0, 0, f.REST_Z))] if n == "starbase_pad" else [])
    rep[n] = dict(size_m=np.round(P.max(0) - P.min(0), 2).tolist(), top_m=round(float(P[:, 2].max()), 2), vertices=len(P), triangles=len(I), colliders=len(b.col)); print(n, rep[n])
c = [("tower with rod", rep["starbase_tower"]["top_m"], 146.0), ("Saturn V length", f.SATURN_L, 110.6)]
for w, m, p in c: print(w, m, "published", p); assert abs(m / p - 1) < .02
json.dump(rep, open(os.path.join(OUT, "report.json"), "w"), indent=1)
