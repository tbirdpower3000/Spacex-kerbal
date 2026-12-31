"""Pictures of the finished KSP parts, put together the way the plane file says.   python pictures.py [quarter rear side parts]   ->  ../pictures   (bpy 4.2)
KSP's own wheels are left out: they belong to the game."""
import os, sys, math, numpy as np, bpy
from mathutils import Vector
import check as c
P = os.path.join(c.HERE, "..", "pictures"); os.makedirs(P, exist_ok=True); want = sys.argv[1:] or ["quarter", "rear", "side", "parts"]
MOVED = dict(flapL=-30, flapR=30, aileronL=12, aileronR=12, stabilator=10, rudder=18, brakeL=-55, brakeR=-55)
def scene(spin, apart=0):
    bpy.ops.wm.read_factory_settings(use_empty=True); S = bpy.context.scene; mt = bpy.data.materials.new("skin"); mt.use_nodes = True; nt = mt.node_tree; b = nt.nodes["Principled BSDF"]; t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(c.ROOT, "Models", "f104_c.png")); t.image.alpha_mode = "CHANNEL_PACKED"
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"]); mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["To Min"].default_value = .75; mr.inputs["To Max"].default_value = .28; nt.links.new(t.outputs["Alpha"], mr.inputs["Value"]); nt.links.new(mr.outputs["Result"], b.inputs["Roughness"]); b.inputs["Metallic"].default_value = .35
    A, _ = c.plane(spin); uv = {k: c.mesh(k)[2] for k in c.FRAME}; y0 = 6 - c.GROUND
    for k, kind, V, N, T in A:
        if kind != "skin": continue
        pid = next(p for p in sorted(c.FRAME, key=len, reverse=True) if k.startswith(p)); V = V - (0, y0, 0); m = V.mean(0); V = V + apart * np.array(dict(cockpit=(0, 0, 1.6), body=(0, 0, 0), tail=(0, 0, -1.6), engine=(0, 0, -3.2), fin=(0, 1.2, -1.6), rudder=(0, 1.2, -2.4), stabilator=(0, 2.0, -1.8)).get(pid, (np.sign(m[0]) * dict(wing=1.2, flap=1.2, aileron=1.2, tank=2.4).get(pid, .9), 0, dict(flap=-.8, aileron=-.8).get(pid, 0))))
        me = bpy.data.meshes.new(k); me.from_pydata([(float(x), float(z), float(y)) for x, y, z in V], [], [(int(a), int(e), int(d)) for a, d, e in T]); l = me.uv_layers.new(); idx = np.array([v for q in me.polygons for v in q.vertices]); l.data.foreach_set("uv", uv[pid][idx].ravel().astype("f4")); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.normals_split_custom_set_from_vertices([(float(x), float(z), float(y)) for x, y, z in N]); me.materials.append(mt); S.collection.objects.link(bpy.data.objects.new(k, me))
    g = bpy.data.materials.new("floor"); g.use_nodes = True; g.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.17, .17, .165, 1); bpy.ops.mesh.primitive_plane_add(size=300, location=(0, 0, -1.6)); bpy.context.object.data.materials.append(g)
    s = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); s.data.energy = 3.5; s.data.angle = .03; s.rotation_euler = (.7, .25, .6); S.collection.objects.link(s); w = bpy.data.worlds.new("sky"); w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.5, .64, .85, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .7; S.world = w
    S.render.engine = "CYCLES"; S.cycles.samples = 24; S.cycles.use_denoising = True; S.render.resolution_x, S.render.resolution_y = 1280, 720; S.view_settings.view_transform = "AgX"; return S
def shot(S, name, at, look=(0, 0, .5), lens=50):
    k = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); S.collection.objects.link(k); S.camera = k; k.data.lens = lens; k.location = at; k.rotation_euler = (Vector(look) - Vector(at)).to_track_quat("-Z", "Y").to_euler(); S.render.filepath = os.path.join(P, name + ".png"); bpy.ops.render.render(write_still=True); print(name)
VIEW = dict(quarter=(0, 0, (-13, 15, 5.5), (0, 0, .3)), side=(0, 0, (-27, .5, 1.8), (0, 0, .5)), rear=(MOVED, 0, (-9, -15, 5.5), (0, -2, .3)), parts=({}, 1, (-17, 17, 13), (0, -.8, .4)))
for n in want: spin, ap, at, look = VIEW[n]; shot(scene(spin or {}, ap), n, at, look)
