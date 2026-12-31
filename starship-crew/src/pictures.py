"""python pictures.py view [view...]  ->  ../pictures   (docked, port, ship, stack, thumbs; Blender through bpy 4.2; needs starship-mod's build.py and makecrew.py)"""
import sys, os, importlib.util
VIEWS = sys.argv[1:]; import makecrew as b; from makecrew import *; from check import TO_CREW, FACE
def other(folder):
    """another folder's pictures.py, loaded without drawing anything"""
    sys.argv = ["x"]; s = importlib.util.spec_from_file_location("pictures_" + folder[9:], os.path.join(HERE, "..", "..", folder, "src", "pictures.py")); m = importlib.util.module_from_spec(s); s.loader.exec_module(m); return m
fuel = other("starship-refuel"); moon = other("starship-moon"); r = moon.r; bpy = moon.bpy; import mathutils
PICS = os.path.join(HERE, "..", "pictures"); SHARED = os.path.join(HERE, "..", "..", "starship-mod", "out"); r.PICS = PICS; r.OUT = SHARED
DIRS = lambda: (os.path.join(OUT), r.OUT, os.path.join(HERE, "..", "..", "starship-refuel", "out"), SHARED)
def where(*f): return next(p for p in (os.path.join(d, *f) for d in DIRS()) if os.path.exists(p))
fuel.where = where; r.load = lambda pid: np.load(where("meshes", pid + ".npz")); fuel.TW["crew"] = dict(ship_payload="ship_cabin")
def crew(booster=False, turn=0):
    ship = fuel.TW["ship"]; fuel.TW["ship"] = fuel.TW["crew"]
    try: fuel.craft("ship", turn=turn, booster=booster)
    finally: fuel.TW["ship"] = ship
    c = pol(CREW_R, CREW_AZ + turn, CREW_Z + BOOSTER_H * booster); r.put(PORT, CREW_AZ + turn, c)
def lander_docked(**how):
    before = set(bpy.data.objects); moon.ship(**how); M = mathutils.Matrix([list(TO_CREW[i]) + [0] for i in range(3)] + [[0, 0, 0, 1]]); T = mathutils.Matrix.Translation(FACE) @ M @ mathutils.Matrix.Translation((0, 0, -moon.ms.PORT_Z)); bpy.context.view_layer.update()
    for o in set(bpy.data.objects) - before: o.matrix_world = T @ o.matrix_world
def main():
    os.makedirs(PICS, exist_ok=True)
    for v in VIEWS:
        if v == "docked": fuel.space(4.6, (58, 0, -28)); crew(); lander_docked(legs=0, arrays=1, cap=1); r.shoot(v, (-66, -112, 60), (-23, 0, 30), 42, (1600, 1200))
        if v == "port": fuel.space(5, (50, 0, -45)); crew(); r.shoot(v, (-13.5, -9.5, 42.5), (-3.6, 0, 39.2), 40, (1400, 1000))
        if v == "touch": fuel.space(4.6, (48, 0, -30)); crew(); lander_docked(legs=0, arrays=1, cap=1); r.shoot(v, (-13, -14, 47), (-5.2, 0, 40.2), 40, (1400, 1000))
        if v == "ship": r.reset(z=-.6); crew(turn=65); r.shoot(v, (0, -120, 34), (0, 0, 26.5), 27, (1000, 1400))
        if v == "thumbs":                              # KSP's launch-list picture, 256 x 256, clear background
            r.PICS = os.path.join(OUT, "thumbs"); os.makedirs(r.PICS, exist_ok=True); r.reset(ground=False); bpy.context.scene.render.film_transparent = True; crew(True, 125); r.shoot("starship_VAB_" + CRAFT, (0, -330, 75), (0, 0, 61.5), 22.5, (256, 256)); r.PICS = PICS; bpy.context.scene.render.film_transparent = False
if __name__ == "__main__": main()
