"""python pictures.py view [view...]  ->  ../pictures   (Blender through bpy 4.2)"""
import sys, os
VIEWS = sys.argv[1:]; HERE = os.path.dirname(os.path.abspath(__file__)); import shapes as sh; from shapes import *
SHARED = os.path.join(HERE, "..", "..", "starship-mod", "out"); OWN = os.path.join(HERE, "..", "out"); PICS = os.path.join(HERE, "..", "pictures"); os.makedirs(PICS, exist_ok=True)
sys.argv = ["render", SHARED, PICS]; import render as r, bpy; from math import radians, cos, sin
where = lambda *f: next(p for p in (os.path.join(d, *f) for d in (OWN, SHARED)) if os.path.exists(p))
r.load = lambda pid: np.load(where("meshes", pid + ".npz"))
def img(n, data=False): i = bpy.data.images.load(where("textures", n)); i.colorspace_settings.name = "Non-Color" if data else "sRGB"; i.alpha_mode = "CHANNEL_PACKED"; return i
r.img = img; _ex = os.path.exists; r.os.path.exists = lambda p: _ex(p) or _ex(p.replace(SHARED, OWN))
TW = dict(depot=dict(ship_nose="depot_nose", ship_payload="depot_bay", ship_tank="depot_tank", ship_engine="depot_engine"), tanker=dict(ship_payload="ship_tanker"), ship={})
def rodmesh(pid):
    if pid + "_rods" not in r.meshes:
        d = r.load(pid + "_rods"); me = bpy.data.meshes.new(pid + "_rods"); me.from_pydata(d["P"].tolist(), [], d["I"].tolist()); uv = me.uv_layers.new(); uv.data.foreach_set("uv", d["U"][d["I"].ravel()].astype("f").ravel()); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.normals_split_custom_set_from_vertices(d["N"].tolist()); me.materials.append(r.mesh(pid).materials[0]); r.meshes[pid + "_rods"] = me
    return pid + "_rods"
def craft(kind, at=(0, 0, 0), turn=0, out=(), booster=False):
    """out: azimuths whose probe rods are extended"""
    A = lambda p: (p[0] * cos(radians(turn)) - p[1] * sin(radians(turn)) + at[0], p[0] * sin(radians(turn)) + p[1] * cos(radians(turn)) + at[1], p[2] + at[2])
    for pid, a, t in parts.assembly():
        s = t[2] >= BOOSTER_H - 1
        if (not s and not booster) or (kind == "depot" and s and ("flap" in pid or "leg" in pid)): continue
        p = TW[kind].get(pid, pid); z = t[2] - (0 if booster else BOOSTER_H); o = r.put(p, a + turn, A((t[0], t[1], z)))
        if pid == "thruster" and a in parts.RCS_FLIP: o.rotation_euler[0] = radians(180)
        if p in ("ship_tanker", "depot_bay"): az = 180 if p == "ship_tanker" else 0; _, tr, d = upper_rods((140, 220) if az else (40, 320)); rodmesh(p); r.put(p + "_rods", turn, A((d * tr * (az in out), 0, z)))
    for pid, a in dict(ship=[("port_drogue", 180)], tanker=[("port_probe", 180)], depot=[("port_drogue", 180), ("port_probe_big", 0)])[kind]:
        z = AFT_PORT_Z + (BOOSTER_H if booster else 0); c = pol(R, a, z); r.put(pid, a + turn, A(c))
        if pid != "port_drogue": rodmesh(pid); e = low_rods()[1] * (a in out); r.put(pid + "_rods", a + turn, A(c + pol(e, a, 0)))
def space(energy=3.6, sun=(62, 0, 35)):
    r.reset(sun=sun, ground=False); nt = bpy.context.scene.world.node_tree; b = [n for n in nt.nodes if n.type == "BACKGROUND"][0]
    for l in list(b.inputs[0].links): nt.links.remove(l)
    b.inputs[0].default_value = (.10, .13, .19, 1); b.inputs[1].default_value = .55; bpy.data.objects["s"].data.energy = energy if "s" in bpy.data.objects else 0
P = (-AXES, 0, 0)
for v in VIEWS:
    if v == "family": r.reset(z=-.6); [craft(kd, (x, 0, 0), t) for kd, x, t in (("ship", -17, 90 + 0), ("tanker", 0, 90 + 0), ("depot", 17, 90 + 0))]; r.shoot(v, (0, -130, 24), (0, 0, 26), 30, (1300, 1200))
    if v == "docked": space(); craft("depot", out=()); craft("tanker", P, 180, (180,)); r.shoot(v, (-14, -88, 34), (-5, 0, 25), 40, (1300, 1300))
    if v == "filling": space(); craft("depot", out=(0,)); craft("ship", (AXES, 0, 0), 0); r.shoot(v, (20, -88, 34), (5, 0, 25), 40, (1300, 1300))
    if v == "port": space(5, (55, 0, 10)); craft("depot"); craft("tanker", P, 180, (180,)); r.shoot(v, (-5.0, -15, 6.5), (-5, 0, 3.1), 34, (1400, 900))
    if v == "plates": space(5, (50, 0, -30)); [r.put(p, 0, (0, y, 0)) or None for p, y in (("port_drogue", -1.2), ("port_probe", 1.2))]; r.shoot(v, (4.5, -3.2, 2.2), (.2, 0, 0), 38, (1200, 800))
    if v == "thumbs":                              # KSP's launch-list pictures, 256 x 256, clear background
        r.PICS = os.path.join(OWN, "thumbs"); os.makedirs(r.PICS, exist_ok=True)
        for n, kd in (("Tanker", "tanker"), ("Depot", "depot"), ("Refuelable", "ship")): r.reset(ground=False); bpy.context.scene.render.film_transparent = True; craft(kd, turn=125, booster=True); r.shoot("starship_VAB_Starship V3 " + n, (0, -330, 75), (0, 0, 61.5), 22.5, (256, 256))
        r.PICS = PICS; bpy.context.scene.render.film_transparent = False
