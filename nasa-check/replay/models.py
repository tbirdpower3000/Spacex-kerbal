"""The two ships of the docking replay, from our own meshes and pictures. Run sh build.sh first.   python3 models.py <repository> <out folder>
Writes ships.bin (numbers for the browser), ships.json (where each piece starts) and one small picture for each texture."""
import json, os, sys, numpy as np
from PIL import Image
ROOT, OUT = sys.argv[1], sys.argv[2]; sys.path[:0] = [os.path.join(ROOT, "starship-mod/src"), os.path.join(ROOT, "starship-refuel/src")]; os.makedirs(OUT, exist_ok=True)
import parts, shapes as sh
from spec import BOOSTER_H as H, R
DIRS = [os.path.join(ROOT, d, "out") for d in ("starship-refuel", "starship-mod")]; find = lambda *f: next(p for p in (os.path.join(d, *f) for d in DIRS) if os.path.exists(p))
blob, pieces, tex = [], [], {}; size = 0
def turned(a): c, s = np.cos(np.radians(a)), np.sin(np.radians(a)); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])
def put(ship, pid, M, t, look=None):
    """into the simulator's axes: nose along y, heat shield towards x, middle of the ship 24 m up"""
    global size
    d = np.load(find("meshes", pid + ".npz")); base = look or pid.replace("_open", ""); W = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]])
    p = (d["P"] @ M.T + t) @ W.T - [0, 24, 0]; n = d["N"] @ M.T @ W.T
    if base not in tex: im = Image.open(find("textures", base + "_c.png")); tex[base] = im; im.convert("RGB").resize((min(1024, im.width), min(1024, im.height))).save(os.path.join(OUT, base + ".jpg"), quality=82)
    a = [p.astype("<f4"), n.astype("<f4"), d["U"].astype("<f4"), d["I"].astype("<u4")]; pieces.append(dict(ship=ship, tex=base, at=size, verts=len(p), tris=len(a[3])))
    for x in a: b = x.tobytes(); blob.append(b); size += len(b)
for ship in ("ship", "tanker"):
    for pid, a, t in parts.assembly():
        if t[2] < H - 1: continue
        M = turned(a)
        if pid == "thruster" and a in parts.RCS_FLIP: M = M @ np.diag([1, -1, -1])
        q = "ship_tanker" if ship == "tanker" and pid == "ship_payload" else pid; put(ship, q, M, np.array(t) - [0, 0, H])
        if q == "ship_tanker": _, tr, d = sh.upper_rods((140, 220)); put(ship, q + "_rods", turned(0), np.array([d * tr, 0, 0]), q)
    k = "port_probe" if ship == "tanker" else "port_drogue"; c = np.array(sh.pol(R, 180, sh.AFT_PORT_Z)); put(ship, k, turned(180), c)
    if ship == "tanker": put(ship, k + "_rods", turned(180), c + np.array(sh.pol(sh.low_rods()[1], 180, 0)), k)
open(os.path.join(OUT, "ships.bin"), "wb").write(b"".join(blob)); json.dump(pieces, open(os.path.join(OUT, "ships.json"), "w")); print(len(pieces), "pieces,", size // 1000, "kB,", sum(p["tris"] for p in pieces), "triangles")
