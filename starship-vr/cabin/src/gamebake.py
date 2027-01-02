"""Cabin -> two rooms for the game with light and colour baked in: deck1 (crew deck) and deck2 (flight deck). python gamebake.py deck1|deck2  ->  ../out/walk. SIZE, SPP as in station-interior/walk-inside/src/bake.py, whose baking it uses."""
import os, sys, importlib.util
os.environ["FEW"] = "1"
from cabin import *
import cabin
WI = os.path.join(ROOT, "station-interior", "walk-inside", "src"); CUT = (C1 + D2) / 2
def load(n):
    f = os.path.join(WI, n + ".py"); m = importlib.util.module_from_spec(importlib.util.spec_from_file_location("walk_" + n, f)); t = open(f).read(); k = "bmesh.ops.connect_verts_nonplanar(b, angle_limit=.0005, faces=b.faces[:]); "; assert n != "bake" or k in t          # the bent faces are split here, see flat()
    exec(compile(t.replace(k, ""), f, "exec"), m.__dict__); return m
LIVE = ("c_orbit", "c_att", "c_sys", "c_belly")                                         # the touchscreens are drawn by the plugin
def flat(P):
    """a bent face becomes triangles here: Blender's own way of doing that takes an hour for this many"""
    if len(P) < 4: return True
    p = [Vector(v) for v in P]; N = [(p[i] - p[0]).cross(p[i + 1] - p[0]) for i in range(1, len(p) - 1)]; N = [v.normalized() for v in N if v.length > 1e-12]; return all(v.dot(N[0]) > 1 - 1e-7 for v in N)
def deck(k):
    """everything of one deck in one mesh"""
    out = M()
    for m in build():
        for mat, (V, F, U, K) in m.d.items():
            j = 0
            for f, sm in zip(F, K):
                n = len(f); z = sum(V[i][2] for i in f) / n
                if (z > CUT) == (k == "deck2"):
                    P, Q, seen = [], [], set()                                             # corners closer than .1 mm become one point later; a face with one point twice hangs Blender
                    for i, u in zip(f, U[j:j + n]):
                        r = tuple(round(c, 4) for c in V[i])
                        if r not in seen: seen.add(r); P.append(V[i]); Q.append(u)
                    for q in ([] if len(P) < 3 else [range(len(P))] if flat(P) else [(0, i, i + 1) for i in range(1, len(P) - 1)]): out.q(mat, [P[i] for i in q], [Q[i] for i in q], sm)
                j += n
    return out
def groups(kind, number):
    d = (m := deck(kind)).d; pics = [k for k in d if k[:2] in ("s_", "p_")]; return m, [k for k in d if k not in pics and k not in ("clear", "glass", "frost") + LIVE], pics, []
def setup():
    b = load("bake"); b.groups = groups; b.mats = lambda g: cabin.mats(); b.HALF = ["deck1", "deck2"]; b.OUT = os.path.join(HERE, "..", "out", "walk"); os.makedirs(b.OUT, exist_ok=True); return b
def eyes(k): z0 = D2 if k == "deck2" else 0; return [Vector((x, y, z0 + z)) for x in (-3.4, -2.6, -.9, .7, 2.2, 3.0) for y in (-2.6, -1.25, 0, 1.25, 2.6) for z in (.9, 1.65) if hypot(x, y) < 3.6 and not (x > 2.9 and y > 1)]
if __name__ == "__main__":
    b = setup()
    for k in sys.argv[1:]: b.EYES[:] = eyes(k); b.bake(k)
