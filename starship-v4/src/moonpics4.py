"""Pictures of V4's Moon lander and depot.  python moonpics4.py view [view...]  ->  ../pictures   (landers, lander, lander_stack, filling, depot, thumbs; Blender through bpy 4.2; run make4.py and makemoon4.py first)"""
import atexit, importlib.util, os, shutil, sys, tempfile
os.environ["MOON_TMP"] = TMP = tempfile.mkdtemp(); atexit.register(shutil.rmtree, TMP, True)      # one folder a run, so several can draw at once
VIEWS = sys.argv[1:]; import moon4; from moon4 import *
from math import cos, radians, sin
import shapes as sh
v4.setup = lambda: None                            # it moves V3's figures up once; the pictures script below would do it again
def script(name, folder):
    sys.argv = ["pictures.py"]; s = importlib.util.spec_from_file_location(name, os.path.join(ROOT, folder, "src", "pictures.py")); q = importlib.util.module_from_spec(s); s.loader.exec_module(q); return q
RCS3 = (parts.SHIP_RCS[0], (parts.SHIP_RCS[1][0], parts.SHIP_RCS[1][1] - UP)); TANK3 = {n: getattr(textures, n).get("lander_tank") for n in ("HULLS", "SIZE")}
moon4.setup(); mp = script("moonpictures", "starship-moon"); vp = script("v4pictures", "starship-v4"); r, bpy = vp.r, vp.bpy; from mathutils import Matrix; import render; assert render is r
vp.MESHED = vp.MESHED + ("depot_tank",); PICS = vp.PICS; SEEN = set()
def v3_lander(x, **kw):
    """V3's own picture of its lander, moved to x, and a little nearer so that it stands clear of the big one's shadow"""
    was = parts.SHIP_RCS, mp.TEX, {n: getattr(textures, n).get("lander_tank") for n in TANK3}; parts.SHIP_RCS = RCS3; r.load, r.img = ours, plain; mp.TEX += "3"
    for n, d in TANK3.items(): getattr(textures, n).__setitem__("lander_tank", d)
    mp.ship(**kw); move(x, y=-16); parts.SHIP_RCS, mp.TEX, old = was; mp.cache.clear(); mp.done.clear()
    for n, d in old.items(): getattr(textures, n).__setitem__("lander_tank", d)
ours = lambda p: np.load(os.path.join(r.OUT, "meshes", p + ".npz"))
def plain(n, data=False): i = bpy.data.images.load(os.path.join(r.OUT, "textures", n)); i.colorspace_settings.name = "Non-Color" if data else "sRGB"; i.alpha_mode = "CHANNEL_PACKED"; return i
def seen(): SEEN.clear(); SEEN.update(o.name for o in bpy.data.objects)
def move(x, turn=0, z=0, y=0):
    """put everything drawn since the last call at x, turned"""
    T = Matrix.Translation((x, y, z)) @ Matrix.Rotation(radians(turn), 4, "Z"); bpy.context.view_layer.update()
    for o in bpy.data.objects:
        if o.type == "MESH" and o.name not in SEEN and not o.name.startswith(("moon", "Plane")): o.matrix_world = T @ o.matrix_world
        SEEN.add(o.name)
def start(f, *a, **kw): f(*a, **kw); seen()
def lander(x=0, turn=0, z=0, legs=1, arrays=1, cap=0, lift=None):
    """V4's lander: V3's drawing with everything above the tank 17.9 m higher, the longer tank, larger legs and nine engines"""
    r.load, r.img = ours, plain; U = (0, 0, UP); o_ = mp.obj; rad = radians
    class own:
        def __init__(s, p): s.p = p
        def __call__(s): d = np.load(os.path.join(HERE, "..", "out", "meshes", s.p + ".npz")); return type("A", (), dict(arrays=lambda _: (d["P"], d["N"], d["U"], d["I"])))()
    for p in ("lander_nose", "lander_cabin", "lander_ring"): o_(getattr(ms, p), p, p, t=U)
    o_(own("lander_tank"), "lander_tank", "tank4"); o_(ms.lander_engine, "lander_engine", "lander_engine")
    o_(ms.nose_cap, "lander_nose", "cap", lambda P: ms.spin(P, np.array((-ms.R_CAP, 0, ms.CAP_Z)), np.array((0, 1., 0)), -175 * cap), t=U)
    for a in fig.ARRAYS: ax = np.array((-sin(rad(a)), cos(rad(a)), 0)); piv = np.array(parts.pol(mp.ARR_X, a, mp.ARR_Z)); o_(lambda: ms.solar_array(a), "lander_leg", f"arr{a}", lambda P: ms.spin(P, piv, ax, -90 * arrays), t=U)
    for _, p, a, q in k.SHIP_ENG: r.put(p, a, q)
    pose = ms.leg_pose(legs)
    for a in fig.LEGS:
        at = np.array(parts.pol(R + .02, a, fig.LEG_Z))
        for f, key, mv in [(ms.lander_leg, "leg0", None), (ms.leg_beam, "leg1", pose["leg"]), (ms.leg_foot, "leg2", pose["foot"])] + [((lambda i: lambda: ms.strut(i)[0])(i), f"st{i}", pose[f"strut{i}"]) for i in range(3)]: o_(f, "lander_leg", key, mv, a, at).scale = (LEG,) * 3
    drop = lift or 0; o_(ms.lift_mesh, "lander_leg", "lift", lambda P: ms.spin(P, np.array(ms.L_PIV), np.array(ms.L_AX, float), 0 if lift is None else -ms.L_FOLD) - (0, 0, drop), t=U)
    if lift: [o_(lambda: ms.cable(p), "lander_leg", f"cab{i}", lambda P: (P - p) * (1, 1, drop) + p, t=U) for i, p in enumerate(ms.CABLE)]
    for zz in parts.SHIP_RCS[1]:
        for a in parts.SHIP_RCS[0]: o = r.put("thruster", a, parts.pol(R, a, zz)); o.rotation_euler[0] = rad(180) if a in parts.RCS_FLIP else 0
    move(x, turn, z)
def ship(kind, x=0, turn=0, z=0, out=()):
    """the depot or a tanker, V4's, engines at the bottom; out: the sides whose rods reach out"""
    T = Matrix.Translation((x, 0, z)) @ Matrix.Rotation(radians(turn), 4, "Z"); swap = dict(ship_nose="depot_nose", ship_payload="depot_bay", ship_tank="depot_tank", ship_engine="depot_engine") if kind == "depot" else dict(ship_payload="ship_tanker")
    def add(pid, M): o = bpy.data.objects.new(pid, vp.part(pid, True)); bpy.context.collection.objects.link(o); o.matrix_world = T @ M
    for w in k.craft((1, 1, 1))[1]:
        if not w["ship"] or kind == "depot" and ("flap" in w["pid"] or "leg" in w["pid"]): continue
        p = swap.get(w["pid"], w["pid"]); org = vp.ORG4.get(p, (0, 0, 0)) if p in vp.MESHED else (0, 0, 0) if p in swap.values() or p not in v4.ORIGIN3 else v4.ORIGIN3[p]
        if p in swap.values(): org = vp.ORG4["ship_tank"] if p == "depot_tank" else v4.ORIGIN3[w["pid"]]
        flip = Matrix.Rotation(radians(180), 4, "X") if w["flip"] else Matrix.Identity(4); add(p, Matrix.Translation((w["pos"][0], w["pos"][1], w["pos"][2] - BOOST_4)) @ Matrix.Rotation(radians(w["rot"]), 4, "Z") @ flip @ Matrix.Translation([-c for c in org]))
    for pid, a in dict(depot=[("port_drogue", 180), ("port_probe_big", 0)], tanker=[("port_probe", 180)])[kind]:
        M = Matrix.Translation(parts.pol(R, a, sh.AFT_PORT_Z)) @ Matrix.Rotation(radians(a), 4, "Z"); add(pid, M)
        if pid != "port_drogue": add_rods(pid, M @ Matrix.Translation((sh.low_rods()[1] * (a in out), 0, 0)), T)
    p, az = ("depot_bay", 0) if kind == "depot" else ("ship_tanker", 180); _, tr, d = sh.upper_rods((40, 320) if az == 0 else (140, 220)); add_rods(p, Matrix.Translation((d * tr * (az in out), 0, UP)), T)
def add_rods(pid, M, T):
    if pid + "_rods" not in r.meshes:
        d = np.load(vp.where(False, "meshes", pid + "_rods.npz")); me = bpy.data.meshes.new(pid + "_rods"); me.from_pydata(d["P"].tolist(), [], d["I"].tolist()); uv = me.uv_layers.new(); uv.data.foreach_set("uv", d["U"][d["I"].ravel()].astype("f").ravel()); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.normals_split_custom_set_from_vertices(d["N"].tolist()); me.materials.append(vp.part(pid, True).materials[0]); r.meshes[pid + "_rods"] = me
    o = bpy.data.objects.new(pid + "_rods", r.meshes[pid + "_rods"]); bpy.context.collection.objects.link(o); o.matrix_world = T @ M
def space():
    r.reset(sun=(62, 0, 35), ground=False); nt = bpy.context.scene.world.node_tree; b = [n for n in nt.nodes if n.type == "BACKGROUND"][0]; [nt.links.remove(l) for l in list(b.inputs[0].links)]; b.inputs[0].default_value = (.10, .13, .19, 1); b.inputs[1].default_value = .55; bpy.data.objects["s"].data.energy = 3.6
DOWN = -GROUND + fig.DOOR_Z + UP - 1.2; AX = sh.AXES
for v in VIEWS:
    r.PICS = PICS
    if v == "landers": start(mp.moon, ms.GROUND, (68, 0, 60)); v3_lander(-17, lift=-ms.GROUND + fig.DOOR_Z - 1.2); lander(17, z=ms.GROUND - GROUND, lift=DOWN); r.shoot(v, (70, -135, 12), (3, 0, 33), 38, (1400, 1400))
    if v == "lander": start(mp.moon, GROUND, (68, 0, 60)); lander(lift=DOWN); r.shoot(v, (74, -72, 9), (0, 0, 31), 46, (1300, 1400))
    if v == "lander_stack": start(r.reset, z=-6); vp.rocket(True, "tanker", ship=False); seen(); lander(z=BOOST_4, legs=0, arrays=0); r.shoot(v, (200, -345, 45), (0, 0, 74), 23, (800, 1500))
    if v == "filling": space(); ship("depot", out=(0,)); seen(); lander(AX, legs=0, arrays=1); r.shoot(v, (24, -118, 46), (5, 0, 33.5), 42, (1300, 1400))
    if v == "depot": space(); ship("depot"); ship("tanker", -AX, 180, out=(180,)); r.shoot(v, (-18, -118, 46), (-5, 0, 33.5), 42, (1300, 1400))
    if v == "thumbs":
        r.PICS = os.path.join(HERE, "..", "out", "thumbs"); os.makedirs(r.PICS, exist_ok=True)
        for n in ("Moon Lander", "Depot"):
            r.reset(ground=False); bpy.context.scene.render.film_transparent = True; vp.rocket(True, "tanker", ship=False, turn=125); seen(); lander(z=BOOST_4, legs=0, arrays=0, turn=125) if "Moon" in n else ship("depot", z=BOOST_4, turn=125); r.shoot("starship_VAB_Starship V4 " + n, (0, -400, 90), (0, 0, 75), 22.5, (256, 256))
        bpy.context.scene.render.film_transparent = False
