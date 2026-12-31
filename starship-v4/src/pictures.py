"""python pictures.py view [view...]  ->  ../pictures   (Blender through bpy 4.2). Draws each rocket exactly as its craft file places the parts."""
import sys, os
VIEWS = sys.argv[1:]; import make4 as b, v4; from v4 import *; import shapes as sh
OWN = b.OUT; PICS = os.path.join(HERE, "..", "pictures"); os.makedirs(PICS, exist_ok=True); ROOTS = [OWN, os.path.join(ROOT, "starship-refuel", "out"), os.path.join(ROOT, "starship-mod", "out")]
sys.argv = ["render", ROOTS[2], PICS]; import render as r, bpy; from mathutils import Matrix; from math import radians, cos, sin
ROWS3 = k.craft((1, 1, 1))[1]; H3 = k.H; v4.setup(); ORG4 = dict(parts.ORIGIN)
def where(four, *f): return next(p for p in (os.path.join(d, *f) for d in ROOTS[0 if four else 1:]) if os.path.exists(p))
def tex(four, n, data): i = bpy.data.images.load(where(four, "textures", n)); i.colorspace_settings.name = "Non-Color" if data else "sRGB"; i.alpha_mode = "CHANNEL_PACKED"; return i
def part(pid, four):
    key = pid + "4" * (four and pid in MESHED)
    if key not in r.meshes:
        f = key != pid; r.load = lambda p: np.load(where(f, "meshes", p + ".npz")); r.img = lambda n, data=False: tex(f, n, data); ex = os.path.exists
        r.os.path.exists = lambda p: ex(p) or any(ex(p.replace(ROOTS[2], q)) for q in ROOTS[0 if f else 1:])
        try: r.meshes[key] = fresh(pid)
        finally: r.os.path.exists = ex
    return r.meshes[key]
def fresh(pid): old = r.meshes.pop(pid, None); me = r.mesh(pid); r.meshes.pop(pid); r.meshes.update({pid: old} if old else {}); return me
def rocket(four=True, kind="tanker", x=0, y=0, turn=0, ship=True, booster=True, drop=0):
    """rows of the craft file: position and turn of every part; drop lowers it (a ship standing alone)"""
    rows = k.craft((1, 1, 1))[1] if four else ROWS3; H = BOOST_4 if four else H3; T = Matrix.Translation((x, y, -drop)) @ Matrix.Rotation(radians(turn), 4, "Z")
    for w in rows:
        if not (ship if w["ship"] else booster): continue
        pid = "ship_tanker" if w["pid"] == "ship_payload" and kind == "tanker" else "ship_cabin" if w["pid"] == "ship_payload" and kind == "crewed" else w["pid"]
        org = ORG4[pid] if four and w["pid"] in MESHED else v4.ORIGIN3.get(w["pid"], (0, 0, 0)); o = bpy.data.objects.new(pid, part(pid, four)); bpy.context.collection.objects.link(o)
        flip = Matrix.Rotation(radians(180), 4, "X") if w["flip"] else Matrix.Identity(4); o.matrix_world = T @ Matrix.Translation(w["pos"]) @ Matrix.Rotation(radians(w["rot"]), 4, "Z") @ flip @ Matrix.Translation([-c for c in org])
    if ship: o = bpy.data.objects.new("port", part("port_probe" if kind == "tanker" else "port_drogue", False)); bpy.context.collection.objects.link(o); o.matrix_world = T @ Matrix.Translation(parts.pol(R, 180, H + sh.AFT_PORT_Z)) @ Matrix.Rotation(radians(180), 4, "Z")
for v in VIEWS:
    if v == "beside_v3": r.reset(); rocket(False, "tanker", -17, 0, -55); rocket(True, "tanker", 17, 0, -55); r.shoot(v, (0, -400, 45), (0, 0, 75), 23.5, (1200, 1500))
    if v == "tankers": r.reset(z=-.6); [rocket(f, "tanker", x, 0, 125, booster=False, drop=h) for f, x, h in ((False, -13, H3), (True, 13, BOOST_4))]; r.shoot(v, (0, -170, 26), (0, 0, 34.5), 25.5, (1100, 1300))
    if v == "engines": r.reset(sun=(115, 0, 150), ground=False); rocket(True, "tanker", 0, 0, 200, booster=False); r.shoot(v, (4, -17, BOOST_4 - 17), (0, 0, BOOST_4 + 2.4), 42, (1300, 1000))
    if v == "family": r.reset(z=-.6); [rocket(True, kd, x, 0, 125, booster=False, drop=BOOST_4) for kd, x in (("cargo", -20), ("tanker", 0), ("crewed", 20))]; r.shoot(v, (0, -190, 26), (0, 0, 34.5), 24, (1300, 1300))
    if v == "nose": r.reset(); rocket(True, "crewed", 0, 0, 120); r.shoot(v, (10, -75, BOOST_4 + 50), (0, 0, BOOST_4 + 50), 42, (1200, 1300))
    if v == "thumbs":
        r.PICS = os.path.join(OWN, "thumbs"); os.makedirs(r.PICS, exist_ok=True)
        for n, _, _ in b.CRAFTS: r.reset(ground=False); bpy.context.scene.render.film_transparent = True; rocket(True, "crewed" if "Crewed" in n else "tanker" if "Tanker" in n else "cargo", turn=125); r.shoot("starship_VAB_" + n, (0, -400, 90), (0, 0, 75), 22.5, (256, 256))
        r.PICS = PICS; bpy.context.scene.render.film_transparent = False
