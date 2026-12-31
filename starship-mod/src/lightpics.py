"""Night pictures of the lights, drawn from the same text the game reads.  python lightpics.py OUT PICS [view...]
Brightness is only a guess at how KSP will show it; places, directions, sizes and colours are the real ones."""
import sys, os; A = sys.argv; VIEW = A[3:]; sys.argv = A[:3]
from render import *; import lights, kspparts as k
from math import atan2, sqrt
def glow(c, s): m = bpy.data.materials.new("g"); m.use_nodes = True; n = m.node_tree; n.nodes.clear(); e = n.nodes.new("ShaderNodeEmission"); e.inputs[0].default_value = (*c, 1); e.inputs[1].default_value = s; o = n.nodes.new("ShaderNodeOutputMaterial"); n.links.new(e.outputs[0], o.inputs[0]); return m
nums = lambda s: [float(x) for x in s.split(",")]; back = lambda s: np.array(nums(s))[[0, 2, 1]]
def fit(pid, M, off=()):
    """M: 4x4 of the part (ship z frame)"""
    d = {a: b for a, b in (lights.module(pid) or [(0, [])])[0][1]}; o = np.array(parts.ORIGIN[lights.TWIN.get(pid, pid)], float); R3 = M.to_3x3(); P = lambda s: M @ Vector(back(s) / spec.SCALE + o); D = lambda s: (R3 @ Vector(back(s))).normalized()
    for w in filter(None, d.get("windows", "").split(";")):
        p, n, q = w.strip().split("|"); a, b, c, r = nums(q); n = D(n); up = Vector((0, 0, 1)); x = up.cross(n).normalized(); y = n.cross(x); V = []
        for j in range(4):
            for i in range(9): t = (j + i / 8) * np.pi / 2; u = (1 if j in (0, 3) else -1) * (a / 2 - c) + c * np.cos(t); v = (1 if j < 2 else -1) * (b / 2 - c) + c * np.sin(t); V.append(tuple(P(p) + n * (.025 - u * u / 2 / r) + x * u + y * v))
        me = bpy.data.meshes.new("w"); me.from_pydata(V, [], [tuple(range(len(V)))]); me.materials.append(glow(nums(d["windowColour"]), 3)); bpy.context.collection.objects.link(bpy.data.objects.new("w", me))
    for l in filter(None, d.get("lamps", "").split(";")):
        kind, p, n, a, c, q = l.strip().split("|"); reach, ang, pw, size = nums(q); p, n, a, c = P(p), D(n), D(a), nums(c); rot = a.to_track_quat("Z", "Y").to_euler(); spot = kind == "spot"
        bpy.ops.mesh.primitive_cylinder_add(radius=size * (1 if spot else 1.3), depth=.3 if spot else .06, location=p - a * (.05 if spot else 0), rotation=rot); m = bpy.data.materials.new("s"); m.diffuse_color = (.2,) * 3 + (1,); bpy.context.object.data.materials.append(m)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=size * .8, location=p + a * (.08 if spot else .05)); bpy.context.object.scale = (1, 1, 1); bpy.context.object.data.materials.append(glow(c, 12 if spot else 25))
        if spot: L = bpy.data.lights.new("l", "SPOT"); L.energy = 9000 * pw; L.spot_size = radians(ang); L.spot_blend = .5; L.shadow_soft_size = .12; L.color = c; ob = bpy.data.objects.new("l", L); ob.location = p + a * .3; ob.rotation_euler = a.to_track_quat("-Z", "Y").to_euler(); bpy.context.collection.objects.link(ob)
def ship(bay, rot=0, at=(0, 0, 0)):
    G = Matrix.Translation(at) @ Matrix.Rotation(radians(rot), 4, "Z")
    for pid, r, t in parts.assembly():
        if t[2] < H - 1: continue
        pid = bay if pid == "ship_payload" else pid; o = put(pid); o.matrix_world = G @ Matrix.Translation((t[0], t[1], t[2] - H)) @ Matrix.Rotation(radians(r), 4, "Z") @ (Matrix.Rotation(radians(180), 4, "X") if pid == "thruster" and r in parts.RCS_FLIP else Matrix())
        if lights.module(pid): fit(pid, G)
def night(ground, z=0, moon=.6):
    reset(sun=(40, 0, 60), ground=ground, z=z); bpy.data.objects["s"].data.energy = moon; w = bpy.context.scene.world.node_tree; [setattr(n.inputs[1], "default_value", .012) for n in w.nodes if n.type == "BACKGROUND"]
for v in VIEW:
    if v == "lights-crew": night(False); ship("ship_cabin", 100); shoot(v, (9, -40, 41), (0, 0, 39.5), 34, (1300, 1000))
    if v == "lights-landing": night(True); ship("ship_cabin", 100, (0, 0, 16)); shoot(v, (28, -95, 22), (0, 0, 30), 44, (1000, 1300))
    if v == "lights-docking": night(False, moon=.35); ship("ship_payload", 0, (17, 0, 0)); ship("ship_payload", 180, (-17, 0, 0)); shoot(v, (10, -105, 45), (0, 0, 28), 40, (1300, 1300))
    if v == "lights-depot":
        sys.path.insert(0, "../../starship-refuel/src"); sys.argv = ["p"]; import importlib.util as iu, os; sp = iu.spec_from_file_location("rp", "../../starship-refuel/src/pictures.py"); q = iu.module_from_spec(sp); sp.loader.exec_module(q)
        night(False, moon=.35); q.craft("depot", (-13, 0, 0)); q.craft("ship", (13, 0, 0))
        for x, ids in ((-13, ("depot_nose", "depot_bay", "depot_engine")), (13, ("ship_nose", "ship_payload", "ship_engine"))): [fit(p, Matrix.Translation((x, 0, 0))) for p in ids]
        shoot(v, (-8, -95, 40), (0, 0, 27), 38, (1300, 1300))
    if v == "lights-lander":
        sys.path.insert(0, "../../starship-moon/src"); os.chdir("../../starship-moon/src"); sys.argv = ["p"]; import importlib.util as iu; sp = iu.spec_from_file_location("mp", "pictures.py"); q = iu.module_from_spec(sp); sp.loader.exec_module(q)
        night(True, z=-3.4, moon=.5); w = bpy.context.scene.world.node_tree; [w.links.remove(l) for n in w.nodes if n.type == "BACKGROUND" for l in list(n.inputs[0].links)]; [n.inputs[0].__setattr__("default_value", (.01, .01, .012, 1)) for n in w.nodes if n.type == "BACKGROUND"]
        q.ship(legs=1, arrays=1, lift=20); [fit(p, Matrix()) for p in ("lander_nose", "lander_cabin", "lander_engine")]; shoot(v, (85, -48, 20), (0, 0, 23), 42, (1000, 1300))
