"""Pictures with Blender: python render.py OUT PICS view...   Needs bpy 4.2. The Starship comes from the starship-mod build."""
import bpy, sys, os, numpy as np
from math import radians
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import figures as f
OUT, PICS, VIEWS = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2]), sys.argv[3:]; SHIP = os.environ.get("STARSHIP", os.path.join(OUT, "..", "..", "starship-mod")); os.makedirs(PICS, exist_ok=True); C = {}
def mat(name, col, nrm=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(col); t.image.alpha_mode = "CHANNEL_PACKED"; nt.links.new(t.outputs[0], b.inputs["Base Color"])
    r = nt.nodes.new("ShaderNodeMapRange"); r.inputs[3].default_value = .9; r.inputs[4].default_value = .25; nt.links.new(t.outputs[1], r.inputs[0]); nt.links.new(r.outputs[0], b.inputs["Roughness"])
    if nrm: k = nt.nodes.new("ShaderNodeMapRange"); k.inputs[1].default_value = .3; k.inputs[2].default_value = .7; nt.links.new(t.outputs[1], k.inputs[0]); nt.links.new(k.outputs[0], b.inputs["Metallic"])
    return m
def put(n, t=(0, 0, 0), rot=0, ship=False):
    if n not in C:
        d = np.load(os.path.join(SHIP, "out", "meshes", n + ".npz") if ship else os.path.join(OUT, "meshes", n + ".npz")); me = bpy.data.meshes.new(n); me.from_pydata(d["P"].tolist(), [], d["I"].tolist()); uv = me.uv_layers.new(); uv.data.foreach_set("uv", d["U"][d["I"].ravel()].astype("f").ravel())
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.normals_split_custom_set_from_vertices(d["N"].tolist())
        if ship: m = mat(n, os.path.join(SHIP, "out", "textures", n + "_c.png"), True)
        else: m = bpy.data.materials.get("bld") or mat("bld", os.path.join(OUT, "GameData", "StarbaseJSC", "Models", "buildings.png"))
        me.materials.append(m); C[n] = me
    o = bpy.data.objects.new(n, C[n]); o.location = t; o.rotation_euler = (0, 0, radians(rot)); bpy.context.collection.objects.link(o)
def reset(z, col, sun=(52, 0, 40)):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    w = bpy.data.worlds.get("W") or bpy.data.worlds.new("W"); bpy.context.scene.world = w; w.use_nodes = True; nt = w.node_tree; nt.nodes.clear(); s = nt.nodes.new("ShaderNodeTexSky"); s.sky_type = "NISHITA"; s.sun_disc = False; s.sun_elevation = radians(38); s.sun_rotation = radians(160)
    b = nt.nodes.new("ShaderNodeBackground"); b.inputs[1].default_value = .14; o = nt.nodes.new("ShaderNodeOutputWorld"); nt.links.new(s.outputs[0], b.inputs[0]); nt.links.new(b.outputs[0], o.inputs[0]); L = bpy.data.lights.new("s", "SUN"); L.energy = 3.2; L.angle = .02; l = bpy.data.objects.new("s", L); l.rotation_euler = [radians(a) for a in sun]; bpy.context.collection.objects.link(l)
    bpy.ops.mesh.primitive_plane_add(size=20000, location=(0, 0, z)); m = bpy.data.materials.new("g"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Roughness"].default_value = 1; bpy.context.object.data.materials.append(m)
def shoot(name, eye, at, fov, res):
    c = bpy.data.cameras.new("c"); o = bpy.data.objects.new("c", c); bpy.context.collection.objects.link(o); o.location = eye; o.rotation_euler = (Vector(at) - Vector(eye)).to_track_quat("-Z", "Y").to_euler(); c.angle = radians(fov); c.clip_end = 20000; s = bpy.context.scene; s.camera = o; s.render.engine = "CYCLES"; s.cycles.samples = int(os.environ.get("SAMPLES", 32)); s.cycles.use_denoising = True; s.cycles.device = "CPU"
    s.render.resolution_x, s.render.resolution_y = res; s.view_settings.view_transform = "AgX"; s.view_settings.look = "AgX - Medium High Contrast"; s.render.filepath = os.path.join(PICS, name + ".png"); bpy.ops.render.render(write_still=True)
def starship():
    sys.path.append(os.path.join(SHIP, "src")); import parts
    for pid, r, t in parts.assembly():
        if not pid.endswith("leg"): put(pid, np.array(t) + (0, 0, f.REST_Z + .5), r, True)
ARMS = f.ARM_OPEN
def starbase(ship=True):
    reset(-f.PLINTH, (.34, .31, .22)); [put("starbase_" + n) for n in ("pad", "tower", "arms", "farm")]; put("starbase_bay", f.BAY_AT); [put("starbase_arm_" + n, (q * f.HINGE[0], f.HINGE[1], f.ARM_Z), q * ARMS) for n, q in (("e", 1), ("w", -1))]
    q = radians(-f.PAD2_TURN); at = lambda x, y, z=0: (f.PAD2[0] + x * np.cos(q) - y * np.sin(q), f.PAD2[1] + x * np.sin(q) + y * np.cos(q), z)
    for n in ("pad", "tower", "arms"): put("starbase_" + n, at(0, 0), -f.PAD2_TURN)
    for n, k in (("e", 1), ("w", -1)): put("starbase_arm_" + n, at(k * f.HINGE[0], f.HINGE[1], f.ARM_Z), k * ARMS - f.PAD2_TURN)
    if ship: starship()
def jsc(): reset(-1, (.12, .19, .07)); put("jsc_mission"); put("jsc_saturn", f.SATURN_AT)
for v in VIEWS:
    if v == "starbase": starbase(); shoot(v, (190, -290, 62), (-22, 0, 66), 36, (1500, 1300))
    if v == "mount": starbase(); shoot(v, (52, -48, 30), (0, 2, 14), 48, (1500, 1050))
    if v == "overview": starbase(); shoot(v, (230, -560, 260), (-180, 60, 20), 50, (1700, 950))
    if v == "top": starbase(); shoot(v, (-180, 60, 1100), (-180, 60.01, 0), 46, (1500, 1300))
    if v == "pad2": starbase(); shoot(v, (-230, -190, 70), (-345, 60, 60), 44, (1500, 1100))
    if v == "jsc": jsc(); shoot(v, (130, -400, 130), (0, -62, 0), 34, (1700, 950))
    if v == "arms": starbase(); shoot(v, (34, -46, 122), (0, 8, 94), 44, (1000, 750))
    if v == "arms_closed": ARMS = 0; starbase(); shoot(v, (34, -46, 122), (0, 8, 94), 44, (1000, 750))
