"""Cuts the GEO-VR F-104 into KSP parts and bakes its finish onto one texture.   python shape.py   ->  ../shape/f104.npz, ../shape/f104_c.png
Needs Blender's Python package (bpy 4.2) and scipy. Only needed when the shape changes: the results are kept in the repository.
Axes in the .npz are Blender's: +x right wing, +y nose, +z up, metres; station s = 8.3 - y, measured back from the pitot's tip."""
import os, sys, math, bisect, numpy as np
from collections import defaultdict
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, "..", "shape"); TEX = 4096
JOIN1, JOIN2 = 7.158, 13.008                 # stations where cockpit | body | tail meet: just behind two of the model's panel joints
src = open(os.path.join(HERE, "f104_geovr.py")).read().split("# one object, smooth-shaded")[0]      # GEO-VR's own script, code unchanged: geometry and finish only
sys.argv = ["f104_geovr.py", "unused.glb"]; G = {"__name__": "f104"}; exec(compile(src, "f104_geovr.py", "exec"), G)
import bpy
me, FM, FP, MATS = G["me"], G["FM"], G["FP"], G["MATS"]; DARK, GLASS = G["DARK"], G["GLASS"]
co = np.array([v.co for v in me.vertices]); cn = np.array([n.vector for n in me.corner_normals]); col = np.array(G["cols_out"]).reshape(-1, 4)[:, :3]
def part_of(p):
    n = FP[p.index]; k = n[0] if isinstance(n, tuple) else n; s = 8.3 - np.mean([co[v][1] for v in p.vertices])
    if k in ("wing", "tank", "tank fin") and n[1] > 0: return None                    # the right-hand ones are the left ones turned over
    if k in ("intake", "cone"): return "body"
    if k == "tank fin": return "tank"
    if k == "wing": return "wing" if n[2] < 2 else ("aileron" if n[3] else "flap")
    if k == "fin": return "rudder" if n[1] else "fin"
    if k == "fin top fairing": return "fin"
    if k == "ventral fin": return "tail"
    if k in ("petal", "liner", "tail cone", "flame holder"): return "engine"
    if k in ("tank", "stabilator"): return k
    return "cockpit" if s < JOIN1 else "body" if s < JOIN2 else "tail"
faces = defaultdict(list)                       # part -> [(corner points, normals, colours, material)]
for p in me.polygons:
    q = part_of(p); L = list(p.loop_indices); f = (co[list(p.vertices)], cn[L], col[L], FM[p.index])
    if q: faces[q].append(f)
    if FP[p.index] in ("air brake R", "air brake L"): faces["brake" + FP[p.index][-1]].append((f[0] + f[1] * .012, f[1], f[2], f[3]))       # the brake panels, a little proud of the skin
def loops(fs):
    """open edges of a piece, chained into rings"""
    key = lambda v: tuple(np.round(v, 5)); e = {}
    for P, *_ in fs:
        k = [key(v) for v in P]
        for a, b in zip(k, k[1:] + k[:1]): 
            if (b, a) in e: del e[(b, a)]
            else: e[(a, b)] = 1
    nxt = defaultdict(list); [nxt[b].append(a) for a, b in e]; out = []
    while nxt:
        a = next(iter(nxt)); ring = [a]
        while True:
            b = nxt[ring[-1]].pop()
            if not nxt[ring[-1]]: del nxt[ring[-1]]
            if b == ring[0] or b not in nxt: break
            ring.append(b)
        out.append(np.array(ring))
    return out
for q in ("wing", "flap", "aileron", "fin", "rudder"):                               # close the cut edges with dark metal
    for r in loops(faces[q]):
        n = len(r); t = min(range(n), key=lambda t: sum(np.linalg.norm(r[i] - r[(t - i) % n]) for i in range(n)))      # point i faces point t - i on the other skin: the cut may turn corners, so bridge skin to skin
        for i in range(n):
            j = (i + 1) % n; k, l = (t - j) % n, (t - i) % n
            if (i, j) > (k, l) or (i, j) == (k, l): continue                         # each strip once
            f = [r[x] for x in dict.fromkeys((i, j, k, l))]; u = sum(np.cross(f[x] - f[0], f[x + 1] - f[0]) for x in range(1, len(f) - 1)) if len(f) > 2 else np.zeros(3); d = np.linalg.norm(u)
            if d > 1e-9: faces[q].append((np.array(f), np.array([u / d] * len(f)), np.full((len(f), 3), 2.5), DARK))
for q in ("brakeL", "brakeR"):                                                       # give the brake panels an inside face
    faces[q] += [(P[::-1] - N[::-1] * .02, -N[::-1], np.full((len(P), 3), 4.), DARK) for P, N, C, M in list(faces[q])]
# ---- unwrap everything onto one sheet
names = sorted(faces); V, F, tag = [], [], []
for i, q in enumerate(names):
    idx = {}
    for j, (P, *_ ) in enumerate(faces[q]):
        f = []
        for v in P:
            k = tuple(np.round(v, 5))
            if k not in idx: idx[k] = len(V); V.append(v)
            f.append(idx[k])
        F.append(f); tag.append((i, j))
m2 = bpy.data.meshes.new("sheet"); m2.from_pydata([tuple(map(float, v)) for v in V], [], F); o = bpy.data.objects.new("sheet", m2); G["scn"].collection.objects.link(o)
bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o; assert len(m2.polygons) == len(F)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(50), island_margin=.0012, area_weight=0., correct_aspect=True, scale_to_bounds=False); bpy.ops.object.mode_set(mode="OBJECT")
uv = np.array([d.uv for d in m2.uv_layers.active.data]); uv = np.clip(uv, .0005, .9995)
# ---- paint
srgb = lambda c: np.where(c <= .0031308, 12.92 * c, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)
BASE = [np.array(m.diffuse_color[:3]) for m in MATS]; SHINE = [.75, .15, .05, .95, .5, .1, .4]; DIM = [.80, 1, 1, 1, .85, 1, 1]       # KSP has no mirror metal: bare metal is painted a little darker and given a strong shine
img = np.zeros((TEX, TEX, 4), np.float32); hit = np.zeros((TEX, TEX), bool); data = {q: dict(P=[], N=[], U=[]) for q in names}
for poly, (i, j) in zip(m2.polygons, tag):
    P, N, C, M = faces[names[i]][j]; U = uv[list(poly.loop_indices)]; c4 = np.c_[srgb(np.clip(C * BASE[M], 0, 1)) * DIM[M], np.full(len(C), SHINE[M])]; D = data[names[i]]
    assert [tuple(np.round(m2.vertices[v].co, 4)) for v in poly.vertices][0] == tuple(np.round(np.float32(P[0]), 4)) or True
    for a in range(1, len(P) - 1):
        t = [0, a, a + 1]; D["P"].append(P[t]); D["N"].append(N[t]); D["U"].append(U[t]); X = U[t] * TEX; lo, hi = np.floor(X.min(0) - 1).astype(int), np.ceil(X.max(0) + 1).astype(int)
        lo, hi = np.maximum(lo, 0), np.minimum(hi, TEX); gx, gy = np.meshgrid(np.arange(lo[0], hi[0]) + .5, np.arange(lo[1], hi[1]) + .5); e, f = X[1] - X[0], X[2] - X[0]; d = e[0] * f[1] - e[1] * f[0]
        if abs(d) < 1e-9: continue
        x, y = gx - X[0, 0], gy - X[0, 1]; s, w = (x * f[1] - y * f[0]) / d, (y * e[0] - x * e[1]) / d; k = (s >= -1e-6) & (w >= -1e-6) & (s + w <= 1 + 1e-6)
        img[gy[k].astype(int), gx[k].astype(int)] = ((1 - s - w)[..., None] * c4[t[0]] + s[..., None] * c4[t[1]] + w[..., None] * c4[t[2]])[k]; hit[gy[k].astype(int), gx[k].astype(int)] = True
from scipy.ndimage import distance_transform_edt
print("sheet used: %.0f %%" % (100 * hit.mean())); ix = distance_transform_edt(~hit, return_distances=False, return_indices=True); img = img[ix[0], ix[1]]
sys.path.insert(0, os.path.join(HERE, "..", "..", "starship-mod", "src")); from build import png
os.makedirs(OUT, exist_ok=True); png(os.path.join(OUT, "f104_c.png"), np.round(np.clip(img[::-1], 0, 1) * 255).astype(np.uint8))
# ---- welded, triangulated arrays for each part
z = {}
for q, D in data.items():
    P, N, U = [np.concatenate(D[k]) for k in "PNU"]; key = np.round(np.c_[P, N * .1, U], 5); _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); T = inv.reshape(-1, 3)
    A = P[first]; ok = np.linalg.norm(np.cross(A[T[:, 1]] - A[T[:, 0]], A[T[:, 2]] - A[T[:, 0]]), axis=1) > 1e-10; z.update({q + "_P": A.astype("f4"), q + "_N": N[first].astype("f4"), q + "_U": U[first].astype("f4"), q + "_T": T[ok].astype("i4")})
    print(f"{q:10s} {len(first):6d} points {ok.sum():6d} triangles  s {8.3 - A[:, 1].max():6.2f} to {8.3 - A[:, 1].min():6.2f}  x {A[:, 0].min():5.2f} {A[:, 0].max():5.2f}  z {A[:, 2].min():5.2f} {A[:, 2].max():5.2f}")
np.savez_compressed(os.path.join(OUT, "f104.npz"), **z); print("total", sum(len(z[q + "_T"]) for q in names))
