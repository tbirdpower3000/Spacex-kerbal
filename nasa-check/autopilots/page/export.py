"""The Moon lander (legs open and folded) and the climbing Starship with its booster, for sprites.js. python3 export.py <built repository> <out>"""
import json, os, sys, numpy as np
from math import radians
from PIL import Image
ROOT, OUT = sys.argv[1], sys.argv[2]; sys.path[:0] = [os.path.join(ROOT, d, "src") for d in ("starship-moon", "starship-mod", "starship-refuel")]
import moonshapes as ms, parts
from moonshapes import *
SM = os.path.join(ROOT, "starship-mod", "out"); blob, pieces, tex, size = [], [], set(), 0
def put(ship, name, P, N, U, I, image):
    global size
    if name not in tex: tex.add(name); im = image() ; im.convert("RGB").resize((min(2048, im.width), min(2048, im.height))).save(f"{OUT}/{name}.jpg", quality=92)
    a = [np.asarray(P).astype("<f4"), np.asarray(N).astype("<f4"), np.asarray(U).astype("<f4"), np.asarray(I).astype("<u4").ravel()]; pieces.append(dict(ship=ship, tex=name, at=size, verts=len(a[0]), tris=len(a[3])))
    for x in a: b = x.tobytes(); blob.append(b); size += len(b)
def paint(pid):
    c, n = ms.paint(pid); c = np.asarray(c); return Image.fromarray(c if c.dtype == np.uint8 else (np.clip(c, 0, 1) * 255).astype("uint8"))
def turn(a): c, s = np.cos(radians(a)), np.sin(radians(a)); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])
def obj(ship, m, t, move=None, a=0, at=(0, 0, 0)):
    P, N, U, I = m().arrays(); Q = move(P) if move else P
    if move: N = move(N) - move(np.zeros((1, 3)))
    put(ship, t, Q @ turn(a).T + np.array(at, float), N @ turn(a).T, U, I, lambda: paint(t))
def part(ship, pid, a, at, flip=False):
    f = next(p for p in (f"{SM}/meshes/{pid}.npz", f"{SM}/meshes/{pid}_open.npz") if os.path.exists(p)); d = np.load(f); M = turn(a) @ (np.diag([1, -1, -1]) if flip else np.eye(3)); base = pid.replace("_open", "")
    put(ship, base, d["P"] @ M.T + np.array(at, float), d["N"] @ M.T, d["U"], d["I"], lambda: Image.open(f"{SM}/textures/{base}_c.png"))
for ship, legs in (("legs", 1), ("fold", 0)):
    for p in ("lander_nose", "lander_cabin", "lander_ring", "lander_tank", "lander_engine"): obj(ship, getattr(ms, p), p)
    obj(ship, nose_cap, "lander_nose")
    for a in ARRAYS: ax = np.array((-sin(radians(a)), cos(radians(a)), 0)); piv = np.array(pol(ARR_X, a, ARR_Z)); obj(ship, lambda: solar_array(a), "lander_leg", lambda P: spin(P, piv, ax, 0))
    for p, a, q in [("raptor_sl", a, pol(SSL_R, a, SSL_Z)) for a in (0, 120, 240)] + [("raptor_vac", a, pol(RVAC_R, a, RVAC_Z)) for a in (60, 180, 300)]: part(ship, p, a, q)
    pose = leg_pose(legs)
    for a in LEGS:
        o = np.array(pol(R + .02, a, LEG_Z)); obj(ship, lander_leg, "lander_leg", None, a, o); obj(ship, leg_beam, "lander_leg", pose["leg"], a, o); obj(ship, leg_foot, "lander_leg", pose["foot"], a, o)
        for k in range(3): obj(ship, lambda: strut(k)[0], "lander_leg", pose[f"strut{k}"], a, o)
for pid, a, t in parts.assembly():
    part("top" if t[2] >= BOOSTER_H - 1 else "booster", pid, a, t, pid == "thruster" and a in parts.RCS_FLIP)
open(f"{OUT}/s.bin", "wb").write(b"".join(blob)); json.dump(pieces, open(f"{OUT}/s.json", "w")); print(len(pieces), size // 1000, "kB", sorted(tex), "ground", GROUND, "booster", BOOSTER_H)
