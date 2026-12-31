"""Pictures of the built meshes with Blender: python render.py OUT PICS view [view...]"""
import bpy, sys, os, numpy as np
from math import radians
sys.path.insert(0, os.path.dirname(__file__)); import parts, spec
from mathutils import Vector, Matrix
OUT, PICS, VIEWS = sys.argv[1], sys.argv[2], sys.argv[3:]
H = spec.BOOSTER_H; meshes = {}
def load(pid): return np.load(os.path.join(OUT, "meshes", pid + ".npz"))
def img(n, data=False):
    i = bpy.data.images.load(os.path.join(OUT, "textures", n)); i.colorspace_settings.name = "Non-Color" if data else "sRGB"; i.alpha_mode = "CHANNEL_PACKED"; return i
def mesh(pid):
    if pid in meshes: return meshes[pid]
    base = pid.replace("_open", ""); d = load(pid); me = bpy.data.meshes.new(pid); me.from_pydata(d["P"].tolist(), [], d["I"].tolist())
    uv = me.uv_layers.new(); uv.data.foreach_set("uv", d["U"][d["I"].ravel()].astype("f").ravel()); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.normals_split_custom_set_from_vertices(d["N"].tolist())
    m = bpy.data.materials.new(pid); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; t = nt.nodes.new("ShaderNodeTexImage"); t.image = img(base + "_c.png"); nt.links.new(t.outputs[0], b.inputs["Base Color"])
    mt = nt.nodes.new("ShaderNodeMapRange"); mt.inputs[1].default_value = .3; mt.inputs[2].default_value = .7; nt.links.new(t.outputs[1], mt.inputs[0]); nt.links.new(mt.outputs[0], b.inputs["Metallic"])
    r = nt.nodes.new("ShaderNodeMapRange"); r.inputs[3].default_value = .8; r.inputs[4].default_value = .2; nt.links.new(t.outputs[1], r.inputs[0]); nt.links.new(r.outputs[0], b.inputs["Roughness"])
    if os.path.exists(os.path.join(OUT, "textures", base + "_NRM.png")):
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = img(base + "_NRM.png", True); k = nt.nodes.new("ShaderNodeNormalMap"); k.inputs[0].default_value = .6; nt.links.new(n.outputs[0], k.inputs[1]); nt.links.new(k.outputs[0], b.inputs["Normal"])
    me.materials.append(m); meshes[pid] = me; return me
def put(pid, rot=0, t=(0, 0, 0)):
    o = bpy.data.objects.new(pid, mesh(pid)); o.rotation_euler = (0, 0, radians(rot)); o.location = t; bpy.context.collection.objects.link(o); return o
def reset(sun=(50, 0, 130), ground=True, z=-1.6):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    w = bpy.data.worlds.get("W") or bpy.data.worlds.new("W"); bpy.context.scene.world = w; w.use_nodes = True; nt = w.node_tree; nt.nodes.clear(); s = nt.nodes.new("ShaderNodeTexSky"); s.sky_type = "NISHITA"; s.sun_disc = False
    s.sun_elevation = radians(35); s.sun_rotation = radians(200); b = nt.nodes.new("ShaderNodeBackground"); b.inputs[1].default_value = .13; o = nt.nodes.new("ShaderNodeOutputWorld"); nt.links.new(s.outputs[0], b.inputs[0]); nt.links.new(b.outputs[0], o.inputs[0])
    L = bpy.data.lights.new("s", "SUN"); L.energy = 3.2; L.angle = .02; l = bpy.data.objects.new("s", L); l.rotation_euler = [radians(a) for a in sun]; bpy.context.collection.objects.link(l)
    if ground:
        bpy.ops.mesh.primitive_plane_add(size=6000, location=(0, 0, z)); m = bpy.data.materials.new("g"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (.3, .3, .29, 1); b.inputs["Roughness"].default_value = .9; bpy.context.object.data.materials.append(m)
def shoot(name, eye, at, fov, res):
    c = bpy.data.cameras.new("c"); o = bpy.data.objects.new("c", c); bpy.context.collection.objects.link(o); o.location = eye; o.rotation_euler = (Vector(at) - Vector(eye)).to_track_quat("-Z", "Y").to_euler(); c.angle = radians(fov); c.clip_end = 9000
    s = bpy.context.scene; s.camera = o; s.render.engine = "CYCLES"; s.cycles.samples = 24; s.cycles.use_denoising = True; s.cycles.device = "CPU"; s.render.threads_mode = "FIXED"; s.render.threads = 4
    s.render.resolution_x, s.render.resolution_y = res; s.view_settings.view_transform = "AgX"; s.view_settings.look = "AgX - Medium High Contrast"
    s.render.filepath = os.path.join(PICS, name + ".png"); bpy.ops.render.render(write_still=True)
def stack(dx=0, dy=0, rot=0, only=None, dz=0, opened=False):
    for pid, r, t in parts.assembly():
        if only and only != ("ship" if t[2] >= H - 1 else "boost"): continue
        a = radians(rot); x, y = t[0] * np.cos(a) - t[1] * np.sin(a), t[0] * np.sin(a) + t[1] * np.cos(a)
        o = put(pid + "_open" if opened and pid.endswith("leg") else pid, r + rot, (x + dx, y + dy, t[2] + dz))
        if pid == "thruster" and r in parts.RCS_FLIP: o.rotation_euler[0] = radians(180)
FACE = {"ship_nose": 170, "ship_tank": 170, "ship_engine": 170, "ship_cabin": 100, "ship_payload": 100, "ship_flap_aft": 60, "ship_flap_fl": -70, "ship_flap_fr": -110, "boost_tank": -20, "ship_leg": -50, "boost_leg": -50, "thruster": -55}
def sheet():
    """Every part once, each scaled to fill its cell, legs unfolded."""
    reset(sun=(48, 0, -30), ground=False); nt = bpy.context.scene.world.node_tree; b = [n for n in nt.nodes if n.type == "BACKGROUND"][0]
    for l in list(b.inputs[0].links): nt.links.remove(l)
    b.inputs[0].default_value = (.62, .66, .72, 1); b.inputs[1].default_value = .75
    for k, (pid, *_) in enumerate(spec.PARTS):
        q = pid + "_open" if pid.endswith("leg") else pid; d = load(q)["P"]; lo, hi = d.min(0), d.max(0); s = 7.6 / max(hi - lo); o = put(q)
        tilt = -40 if pid in ("grid_fin", "boost_cluster", "raptor_sl", "raptor_vac", "ship_engine") else 18
        o.matrix_world = Matrix.Translation(((k % 6 - 2.5) * 10, 0, -(k // 6) * 10)) @ Matrix.Rotation(radians(tilt), 4, "X") @ Matrix.Rotation(radians(FACE.get(pid, -60)), 4, "Z") @ Matrix.Scale(s, 4) @ Matrix.Translation(-Vector((lo + hi) / 2))
    shoot("sheet", (0, -200, -10), (0, 0, -10), 17.6, (1800, 960))
def thumb(name, bay):
    """KSP's launch-list picture: 256 x 256, clear background."""
    reset(ground=False); bpy.context.scene.render.film_transparent = True
    for pid, r, t in parts.assembly(): a = radians(125); put(bay if pid == "ship_payload" else pid, r + 125, (t[0] * np.cos(a) - t[1] * np.sin(a), t[0] * np.sin(a) + t[1] * np.cos(a), t[2]))
    shoot(name, (0, -330, 75), (0, 0, 61.5), 22.5, (256, 256)); bpy.context.scene.render.film_transparent = False
for v in VIEWS:                       # the camera looks along +y
    if v == "stack": reset(); stack(-22, 0, -55); stack(22, 0, 125); shoot(v, (0, -330, 40), (0, 0, 61), 24, (1100, 1500))
    if v == "nose": reset(); stack(0, 0, -40, "ship"); shoot(v, (6, -52, H + 38), (0, 0, H + 41), 32, (1300, 1000))
    if v == "leeward": reset(); stack(0, 0, 110, "ship"); shoot(v, (8, -70, H + 26), (0, 0, H + 26), 46, (900, 1300))
    if v == "rcs": reset(); stack(0, 0, 130, "ship"); shoot(v, (6, -15, H + 40), (1.2, 0, H + 36.6), 38, (1300, 1000))
    if v == "fins": reset(); stack(0, 0, -50); shoot(v, (4, -38, 55), (0, 0, 68), 38, (1300, 1000))
    if v == "engines": reset(sun=(115, 0, 150), ground=False); stack(0, 0, 0, "boost"); shoot(v, (6, -20, -15), (0, 0, 3), 42, (1300, 1000))
    if v == "shipengines": reset(sun=(115, 0, 150), ground=False); stack(0, 0, 200, "ship"); shoot(v, (5, -19, H - 15), (0, 0, H + 3), 42, (1300, 1000))
    if v == "landed": reset(z=0); stack(-14, 0, 60, "ship", 2.35 - H, True); stack(16, 0, 30, "boost", 2.1, True); shoot(v, (0, -190, 20), (0, 0, 35), 32, (1200, 1300))
    if v == "sheet": sheet()
    if v == "thumbs": thumb("starship_VAB_Starship V3", "ship_payload"); thumb("starship_VAB_Starship V3 Crewed", "ship_cabin")
