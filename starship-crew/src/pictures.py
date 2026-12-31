"""python pictures.py view [view...]  ->  ../pictures   (docked, in, out, touch, ship, thumbs; Blender through bpy 4.2; needs starship-mod's build.py and makecrew.py)"""
import sys, os, importlib.util
VIEWS = sys.argv[1:]; import makecrew as b; from makecrew import *; from check import TO_CREW, FACE; from shapes import AXES
def other(folder):
    """another folder's pictures.py, loaded without drawing anything"""
    sys.argv = ["x"]; s = importlib.util.spec_from_file_location("pictures_" + folder[9:], os.path.join(HERE, "..", "..", folder, "src", "pictures.py")); m = importlib.util.module_from_spec(s); s.loader.exec_module(m); return m
fuel = other("starship-refuel"); moon = other("starship-moon"); r = moon.r; bpy = moon.bpy; import mathutils
PICS = os.path.join(HERE, "..", "pictures"); SHARED = os.path.join(HERE, "..", "..", "starship-mod", "out"); r.PICS = PICS; r.OUT = SHARED
DIRS = lambda: (os.path.join(OUT), r.OUT, os.path.join(HERE, "..", "..", "starship-refuel", "out"), SHARED)
def where(*f): return next(p for p in (os.path.join(d, *f) for d in DIRS()) if os.path.exists(p))
fuel.where = where; r.load = lambda pid: np.load(where("meshes", pid + ".npz")); fuel.TW["crew"] = dict(ship_payload="ship_cabin")
def crew(booster=False, turn=0, out=0.):
    ship = fuel.TW["ship"]; fuel.TW["ship"] = fuel.TW["crew"]
    try: fuel.craft("ship", turn=turn, booster=booster)
    finally: fuel.TW["ship"] = ship
    c = lambda x: pol(CREW_R + x, CREW_AZ + turn, CREW_Z + BOOSTER_H * booster); r.put(PORT, CREW_AZ + turn, c(0)); r.put(PORT + "_open", CREW_AZ + turn, c(TRAVEL * out))
def tanker_docked():
    fuel.craft("tanker", (-AXES, 0, 0), 180, out=(180,))
    for o in bpy.data.objects:                       # the upper rods stay in beside a cabin
        if o.name.startswith("ship_tanker_rods"): o.location.x = -AXES
def lander_docked(**how):
    before = set(bpy.data.objects); moon.ship(**how); M = mathutils.Matrix([list(TO_CREW[i]) + [0] for i in range(3)] + [[0, 0, 0, 1]]); T = mathutils.Matrix.Translation(FACE) @ M @ mathutils.Matrix.Translation((0, 0, -moon.ms.PORT_Z)); bpy.context.view_layer.update()
    for o in set(bpy.data.objects) - before: o.matrix_world = T @ o.matrix_world
def main():
    os.makedirs(PICS, exist_ok=True)
    for v in VIEWS:
        if v == "docked": fuel.space(4.6, (50, 0, 215)); crew(out=1); tanker_docked(); lander_docked(legs=0, arrays=1, cap=1); r.shoot(v, (-105, 20, 112), (-13, 18, 28), 42, (1600, 1200))
        if v == "in": fuel.space(5, (48, 0, 235)); crew(); r.shoot(v, (-12.5, 9, 37.4), (-2.9, 3.2, 34.9), 40, (1400, 1000))
        if v == "out": fuel.space(5, (48, 0, 235)); crew(out=1); r.shoot(v, (-12.5, 9, 37.4), (-2.9, 3.2, 34.9), 40, (1400, 1000))
        if v == "touch": fuel.space(4.6, (40, 0, 235)); crew(out=1); tanker_docked(); lander_docked(legs=0, arrays=1, cap=1); r.shoot(v, (-13, 21, 56), (-4.6, 4.6, 34.6), 42, (1400, 1000))
        if v == "ship": r.reset(z=-.6); crew(turn=65); r.shoot(v, (0, -120, 34), (0, 0, 26.5), 27, (1000, 1400))
        if v == "thumbs":                              # KSP's launch-list picture, 256 x 256, clear background
            r.PICS = os.path.join(OUT, "thumbs"); os.makedirs(r.PICS, exist_ok=True); r.reset(ground=False); bpy.context.scene.render.film_transparent = True; crew(True, 125); r.shoot("starship_VAB_" + CRAFT, (0, -330, 75), (0, 0, 61.5), 22.5, (256, 256)); r.PICS = PICS; bpy.context.scene.render.film_transparent = False
if __name__ == "__main__": main()
