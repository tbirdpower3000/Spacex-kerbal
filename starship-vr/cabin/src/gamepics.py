"""The cabin as the game will show it: no lamps, only the baked pictures, and the plugin's own screens. python gamepics.py <folder of screen pictures from plugin/test/screenpic.py> view...  ->  ../pictures/game_<view>.png. The Kerbals in the seats are KSP's and are not in these pictures."""
import json
from cabin import *
from mathutils import Matrix
from gamebake import load
S = kit.S; A = os.path.join(HERE, "..", "out", "walk"); SCR = sys.argv[1]; E2 = D2 + 1.63; eye = lambda i: (.34, (-.42, .42)[i], D2 + 1.25)
VIEW = {"seat": (eye(1), (-.62, .22, D2 + .86), 78), "flight": ((1.35, 0, E2), (-1.7, 0, D2 + .75), 84), "windows": ((-2.6, 1.9, E2), (.9, -.5, D2 + .8), 84), "crew": ((-2.9, -.05, 1.63), (1.5, .1, .95), 84), "ladder": ((1.2, -1.9, 1.63), (3.3, .2, 1.45), 80)}
SHOW = {"seat": ("orbit", "attitude", "ship")}
def lit(path):
    m = bpy.data.materials.new("l"); m.use_nodes = True; n = m.node_tree.nodes; n.clear(); e = n.new("ShaderNodeEmission"); o = n.new("ShaderNodeOutputMaterial"); t = n.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path, check_existing=True); m.node_tree.links.new(t.outputs[0], e.inputs[0]); m.node_tree.links.new(e.outputs[0], o.inputs[0]); return m
def mesh(P, U, I, mat): me = bpy.data.meshes.new("x"); me.from_pydata([tuple(p) for p in P], [], [tuple(map(int, i)) for i in I]); uv = me.uv_layers.new(); uv.data.foreach_set("uv", np.asarray(U, "f")[np.asarray(I).ravel()].ravel()); me.materials.append(mat); bpy.context.collection.objects.link(bpy.data.objects.new("x", me))
def glass(k, u, v, d):
    """as Plan.OnScreen in the plugin"""
    n = k - 1; a = n * .20; l = radians(20); cx, cy = .84 - .07 * abs(n), -n * .685; x, y, z = -d * cos(l) + v * sin(l), -u, v * cos(l) + d * sin(l); return (.25 - (cx + x * cos(a) - y * sin(a)), -(cy + x * sin(a) + y * cos(a)), D2 + .90 + z)
if __name__ == "__main__":
    import numpy as np
    for v in sys.argv[2:]:
        S.reset((-.25, -.6, .75), 4.2, .01); S.earth((-1, .25, -.62), seed=.3)
        for k in [q for q in ("deck1", "deck2") if os.path.exists(os.path.join(A, q + ".jpg"))]:
            d = np.load(os.path.join(A, k + ".npz"))
            for g in {q[:-2] for q in d.files}:
                if len(d[g + "_I"]): mesh(d[g + "_P"], d[g + "_U"], d[g + "_I"], lit(os.path.join(A, k + ".jpg") if g == "solid" else next(p for p in (os.path.join(HERE, "..", "out", "screens", g[4:] + ".png"), os.path.join(ROOT, "station-interior", "out", "screens", g[4:] + ".png")) if os.path.exists(p))))
        for k, n in enumerate(SHOW.get(v, ("orbit", "attitude", "ship"))): w, h = .318, .198; mesh([glass(k, a, b, .002) for a, b in ((-w, -h), (-w, h), (w, h), (w, -h))], [(0, 0), (0, 1), (1, 1), (1, 0)], [(0, 1, 2), (0, 2, 3)], lit(os.path.join(SCR, n + ".png")))
        s = bpy.context.scene; s.view_settings.view_transform = "Standard"; s.view_settings.look = "None"; s.view_settings.exposure = 0; e, a, f = VIEW[v]; c = bpy.data.objects.new("c", bpy.data.cameras.new("c")); bpy.context.collection.objects.link(c); D = (Vector(a) - Vector(e)).normalized(); x = D.cross(Vector((0, 0, 1))).normalized(); y = x.cross(D); c.matrix_world = Matrix.Translation(e) @ Matrix((x, y, -D)).transposed().to_4x4(); c.data.angle = radians(f); c.data.clip_start = .05; c.data.clip_end = 2e7; s.camera = c
        s.render.engine = "CYCLES"; s.cycles.samples = 24; s.cycles.max_bounces = 2; s.cycles.use_denoising = False; s.render.resolution_x, s.render.resolution_y = 1600, 900; s.render.resolution_percentage = 100; s.render.filepath = os.path.join(HERE, "..", "pictures", "game_%s.png" % v); bpy.ops.render.render(write_still=True); print(v, flush=True)
