"""Pictures of the lander.  python pictures.py view [view ...]  (landed, launch, stack, lift, pods, nose, thumbs)"""
import sys, os, numpy as np
VIEWS = sys.argv[1:]; HERE = os.path.dirname(os.path.abspath(__file__)); PICS = os.path.join(HERE, "..", "pictures"); SMOD = os.path.join(HERE, "..", "..", "starship-mod", "out")
import moonshapes as ms; from moonshapes import *; from build import png
sys.argv = ["render.py", SMOD, PICS]; import render as r, bpy
TEX = os.environ.get("MOON_TMP", "/tmp") + "/moontex"; os.makedirs(TEX, exist_ok=True); cache = {}
_img = r.img
def material(pid):
    keep = r.OUT; c, n = ms.paint(pid); os.makedirs(TEX + "/textures", exist_ok=True); png(f"{TEX}/textures/{pid}_c.png", c)
    if n is not None: png(f"{TEX}/textures/{pid}_NRM.png", n)
    return pid
def obj(m, tex, key, move=None, a=0, t=(0, 0, 0)):
    """draw one of our meshes with a part's texture"""
    if key not in cache: P, N, U, I = m().arrays(); cache[key] = (P, N, U, I)
    P, N, U, I = cache[key]; Q = move(P) if move else P
    if move: base = move(np.zeros((1, 3))); N = move(N) - base
    if not os.path.exists(f"{TEX}/textures/{tex}_c.png") or tex not in done: material(tex); done.add(tex)
    os.makedirs(TEX + "/meshes", exist_ok=True); k = f"{key}#{len(done2)}"; done2.append(k); f = tex + "_open"; np.savez(f"{TEX}/meshes/{f}.npz", P=Q, N=N, U=U, I=I); r.meshes.pop(f, None); o = r.OUT; r.OUT = TEX; b = r.put(f, a, t); r.OUT = o; r.meshes.pop(f, None); return b
done, done2 = set(), []
def ship(legs=1, arrays=1, cap=0, lift=None, z=0, booster=False):
    """lift: None = folded, or metres below the door"""
    T = (0, 0, z)
    for p in ("lander_nose", "lander_cabin", "lander_ring", "lander_tank", "lander_engine"): obj(getattr(ms, p), p, p, t=T)
    obj(nose_cap, "lander_nose", "cap", lambda P: spin(P, np.array((-R_CAP, 0, CAP_Z)), np.array((0, 1., 0)), -115 * cap), t=T)
    for a in ARRAYS: ax = np.array((-sin(radians(a)), cos(radians(a)), 0)); piv = np.array(pol(ARR_X, a, ARR_Z)); obj(lambda: solar_array(a), "lander_leg", f"arr{a}", lambda P: spin(P, piv, ax, -90 * arrays), t=T)
    for p, a, q in [("raptor_sl", a, pol(SSL_R, a, SSL_Z)) for a in (0, 120, 240)] + [("raptor_vac", a, pol(RVAC_R, a, RVAC_Z)) for a in (60, 180, 300)]: r.put(p, a, np.array(q) + T)
    pose = leg_pose(legs)
    for a in LEGS:
        o = np.array(pol(R + .02, a, LEG_Z)) + T; obj(lander_leg, "lander_leg", "leg0", None, a, o); obj(leg_beam, "lander_leg", "leg1", pose["leg"], a, o); obj(leg_foot, "lander_leg", "leg2", pose["foot"], a, o)
        for k in range(3): obj(lambda: strut(k)[0], "lander_leg", f"st{k}", pose[f"strut{k}"], a, o)
    drop = 0 if lift is None else lift; obj(lift_mesh, "lander_leg", "lift", lambda P: spin(P, np.array(L_PIV), np.array(L_AX, float), 0 if lift is None else -L_FOLD) - (0, 0, drop), t=T)
    if lift: [obj(lambda: cable(p), "lander_leg", f"cab{i}", lambda P: (P - p) * (1, 1, drop) + p, t=T) for i, p in enumerate(CABLE)]
    for h, (azs, zs) in ((0, parts.SHIP_RCS),):
        for zz in zs:
            for a in azs: o = r.put("thruster", a, np.array(pol(R, a, zz)) + T); o.rotation_euler[0] = radians(180) if a in parts.RCS_FLIP else 0
def moon(z, sun=(62, 0, 35)):
    r.reset(sun=sun, ground=False); nt = bpy.context.scene.world.node_tree; b = [n for n in nt.nodes if n.type == "BACKGROUND"][0]; [nt.links.remove(l) for l in list(b.inputs[0].links)]; b.inputs[0].default_value = (.02, .021, .024, 1); b.inputs[1].default_value = 1.0
    bpy.data.objects["s"].data.energy = 6; bpy.data.objects["s"].data.angle = .009; n = 220; g = np.linspace(-1, 1, n); g = np.sign(g) * np.abs(g) ** 2.2 * 2500; X, Y = np.meshgrid(g, g); rng = np.random.default_rng(3); h = np.zeros_like(X)
    for _ in range(260):
        cx, cy = rng.uniform(-1, 1, 2) * rng.choice([90, 400, 1800]); c = rng.uniform(1.5, 9) * (1 if hypot(cx, cy) < 150 else 7)
        if hypot(cx, cy) < c + 24: continue
        d = np.hypot(X - cx, Y - cy) / c; h += c * .16 * np.where(d < 1, d * d - 1 + .25, .25 * np.exp(-(d - 1) * 3))
    d = np.hypot(X, Y); h += np.clip((d - 700) / 1800, 0, 1) ** 1.5 * 260 * (.5 + .5 * np.sin(X / 420 + 1) * np.cos(Y / 510)); V = np.column_stack([X.ravel(), Y.ravel(), h.ravel() + z]); F = [(i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j) for i in range(n - 1) for j in range(n - 1)]
    me = bpy.data.meshes.new("moon"); me.from_pydata(V.tolist(), [], F); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); m = bpy.data.materials.new("moon"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (.2, .195, .19, 1); b.inputs["Roughness"].default_value = 1
    t = m.node_tree.nodes.new("ShaderNodeTexNoise"); t.inputs["Scale"].default_value = 1.6; t.inputs["Detail"].default_value = 12; k = m.node_tree.nodes.new("ShaderNodeBump"); k.inputs["Strength"].default_value = .5; k.inputs["Distance"].default_value = .25; co = m.node_tree.nodes.new("ShaderNodeTexCoord"); m.node_tree.links.new(co.outputs["Object"], t.inputs["Vector"]); m.node_tree.links.new(t.outputs[0], k.inputs["Height"]); m.node_tree.links.new(k.outputs[0], b.inputs["Normal"])
    me.materials.append(m); bpy.context.collection.objects.link(bpy.data.objects.new("moon", me))
def main():
    r.PICS = PICS
    for v in VIEWS:
        if v == "landed": moon(GROUND, (68, 0, 60)); ship(1, 1, 0, -GROUND + DOOR_Z - 1.2); r.shoot(v, (62, -58, 9), (0, 0, 24), 44, (1300, 1300))
        if v == "launch": r.reset(z=-6); ship(0, 0); r.shoot(v, (52, -62, 24), (0, 0, 25), 44, (1000, 1300))
        if v == "lift": moon(GROUND, (60, 0, 60)); ship(1, 1, 0, 6); r.shoot(v, (20, -11, 33), (3, 0, 33), 52, (1300, 1000))
        if v == "pods": moon(GROUND, (60, 0, 20)); ship(1, 1); r.shoot(v, (16, -22, 24), (0, 0, 32), 42, (1300, 1000))
        if v == "nose": moon(GROUND, (60, 0, 60)); ship(1, 1, 1); r.shoot(v, (22, -20, 56), (0, 0, 46), 42, (1300, 1000))
        if v == "legs": moon(GROUND, (60, 0, 40)); ship(1, 1, 0, -GROUND + DOOR_Z - .1); r.shoot(v, (26, -19, 3), (0, 0, 2.5), 46, (1300, 900))
        if v == "stack": r.reset(z=-6); ship(0, 0, z=BOOSTER_H); r.stack(only="boost"); r.shoot(v, (170, -290, 40), (0, 0, 61), 22, (800, 1500))
        if v == "thumb":
            r.reset(ground=False); bpy.context.scene.render.film_transparent = True; r.PICS = os.path.join(HERE, "..", "out", "thumbs"); os.makedirs(r.PICS, exist_ok=True); ship(0, 0, z=BOOSTER_H); r.stack(only="boost"); r.shoot("starship_VAB_Starship V3 Moon Lander", (165, -286, 75), (0, 0, 61.5), 22.5, (256, 256)); r.PICS = PICS; bpy.context.scene.render.film_transparent = False
if __name__ == "__main__": main()
