"""Builds Starship V4's Moon lander and depot for KSP: python makemoon4.py  ->  adds to ../out/GameData/StarshipV4, ../out/crafts, ../out/crafts-real-earth. Run make4.py first.
Needs the StarshipV3, StarshipV4, StarshipMoon and StarshipRefuel parts in the game."""
import os, shutil, sys
import moon4; from moon4 import *
OUT = os.path.join(HERE, "..", "out"); GD = os.path.join(OUT, "GameData", "StarshipV4"); HEAD = "// Unofficial fan-made part. Written by starship-v4/src/makemoon4.py; edit the script, not this file.\n"
CRAFTS = (("Starship V4 Moon Lander", "lander"), ("Starship V4 Depot", "depot"))
ABOUT = dict(lander="Starship V4 Moon lander on Super Heavy. Refuel it in orbit, then land. G lowers the legs, 1 switches to the landing engines.", depot="Starship V4 propellant depot: stays in orbit, tankers fill it, then it fills a ship. Room for %s t.")
MODEL = dict(lander_cabin="StarshipMoon/Parts/lander_cabin/lander_cabin", lander_ring="StarshipMoon/Parts/lander_ring/lander_ring", lander_engine="StarshipMoon/Parts/lander_engine/lander_engine",
    depot_bay="StarshipRefuel/Parts/depot_bay/depot_bay", depot_engine="StarshipRefuel/Parts/depot_engine/depot_engine")                                  # drawn already; the others are V4's own
def one(t, a, b, n=1): assert t.count(a) == n, (a, t.count(a)); return t.replace(a, b)
def write(pid, t):
    d = os.path.join(GD, "Parts", pid); os.makedirs(d, exist_ok=True); own = f"StarshipV4/Parts/{pid}/{pid}"; t = one(t, next(x for x in (f"{f}/Parts/{pid}/{pid}" for f in ("StarshipRefuel", "StarshipMoon")) if x in t), MODEL.get(pid, own)); t = one(t, "Unofficial Starship V3 Parts", "Unofficial Starship V4 Parts")
    open(os.path.join(d, pid + ".cfg"), "w", newline="\n").write(HEAD + t.split("\n", 1)[1])
def model(pid, A, c, n, scale, org, col, **more):
    d = os.path.join(GD, "Parts", pid); shutil.rmtree(d, ignore_errors=True); os.makedirs(d); tf = [pid + "_c"] + ([pid + "_NRM"] if n is not None else [])
    np.savez(os.path.join(OUT, "meshes", pid + ".npz"), P=A[0], N=A[1], U=A[2], I=A[3])
    for t, a in zip(tf, (c, n)): k.png(os.path.join(d, t + ".png"), a); shutil.copy(os.path.join(d, t + ".png"), os.path.join(OUT, "textures"))
    print(pid, k.muwrite.build(os.path.join(d, pid + ".mu"), pid, A, scale, org, tf, colliders=col, **more), "bytes,", len(A[3]), "triangles")
def build_parts():
    L.extras(); T = stats.table("kerbin"); f = lambda pid, mod, key, v: next(b for a, b in k.EXTRA[pid] if a == "MODULE" and b[0][1] == mod).__setitem__(next(i for i, e in enumerate(next(b for a, b in k.EXTRA[pid] if a == "MODULE" and b[0][1] == mod)) if e[0] == key), (key, v))
    f("lander_cabin", "ModuleMoonLift", "maxDrop", DROP); f("lander_ring", "ModuleMoonThrust", "feet", "%.3f" % (TANK4 - GROUND))
    A = {"lander_tank": tank_mesh(), **{p: getattr(ms, p)().arrays() for p in ("lander_cabin", "lander_ring", "lander_engine", "lander_leg")}}
    model("lander_tank", A["lander_tank"], *ms.paint("lander_tank"), SCALE, k.org("lander_tank"), [k.collider("lander_tank", A["lander_tank"][0])])
    model("lander_leg", A["lander_leg"], *ms.paint("lander_leg"), SCALE * LEG, np.zeros(3), [ms.box_col((-.1, -.7, -.4), (.2, .7, .4))], hinges=L.hinges("lander_leg"))
    for p in LANDER:
        P = A[p][0] + ((0, 0, UP) if p in ("lander_cabin", "lander_ring") else (0, 0, 0)); com = k.middle(p, P) * (LEG if p == "lander_leg" else 1); t = k.config(p, "@@", "Both", T, com, [])
        write(p, one(t, f"StarshipV3/Parts/{p}", f"StarshipMoon/Parts/{p}").replace("Starship V3 @@", "Starship V4 " + L.PARTS[p][0]))
    A = v4.mesh("ship_tank"); model("depot_tank", A, *m.paint("depot_tank"), SCALE, k.org("depot_tank"), [k.collider("depot_tank", A[0])])
    for p in DEPOT: write(p, m.hull_config(p, k.middle(p, None)))
    names = {p: k.NAME[p] for p in MINE}; old = os.path.join(GD, "Patches", "RealEarth.cfg"); head = "// Written by starship-v4/src/makemoon4.py"; t = open(old).read().split(head)[0].rstrip("\n") + "\n"
    open(old, "w", newline="\n").write(t + stats.earth_patch(names).replace("// Written by stats.py", head))
def craft(title, kind, world):
    was = k.craft
    def tall(sizes, name, bay=None, *a): t, rows = was((AFT_SPAN, SHIP_4 + BOOST_4 + .5, AFT_SPAN), name, bay or "ship_payload", *a); return t, rows
    k.craft = tall
    try: t = L.craft(title, world) if kind == "lander" else m.craft(title, "depot", world)
    finally: k.craft = was
    room = lambda w: round(stats.TUNE[w]["ship_prop"] + CARGO); d = next(l for l in t.split("\n") if l.startswith("description = ")); i = next(l for l in t.split("\n") if l.startswith("persistentId = ")); say = ABOUT[kind] if kind == "lander" else ABOUT[kind] % f"{room(world):,}"
    return one(one(t, d, "description = " + say + " Unofficial and fan-made. Launch it straight from the launch pad's list."), i + "\n", "persistentId = %d\n" % (712044809 if kind == "lander" else 712044810))
def build_crafts():
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")):
        for n, kind in CRAFTS: n += " Earth" * (w == "earth"); open(os.path.join(OUT, folder, n + ".craft"), "w", newline="\n").write(craft(n, kind, w))
if __name__ == "__main__": moon4.setup(); build_parts(); build_crafts()
