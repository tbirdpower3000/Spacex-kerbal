"""Builds Starship V4 for KSP: python make4.py  ->  ../out/GameData/StarshipV4, ../out/crafts, ../out/crafts-real-earth, ../out/meshes, ../out/textures
Needs the StarshipV3 and StarshipRefuel parts in the game: V4 shares their nose, bay, flaps, fins, legs, thrusters and ports."""
import os, shutil, numpy as np
import v4; from v4 import *
OUT = os.path.join(HERE, "..", "out"); GD = os.path.join(OUT, "GameData", "StarshipV4"); TITLE = {p: t.replace("Raptor 3", "Raptor 4") for p, t, *_ in PARTS}; VEH = {p: v for p, _, v, *_ in PARTS}
HEAD = "// Unofficial fan-made part. Written by starship-v4/src/make4.py; edit the script, not this file.\n"
CRAFTS = (("Starship V4", "ship", "ship_payload"), ("Starship V4 Crewed", "ship", "ship_cabin"), ("Starship V4 Tanker", "tanker", None))
ABOUT = {"Starship V4": "Starship V4 with 200 t of room for cargo and a refueling port.", "Starship V4 Crewed": "Starship V4 with seats for 16 and a refueling port.", "Starship V4 Tanker": "Starship V4 tanker: 200 t of propellant for a depot or another ship, plus what is left in its tanks."}
def config(pid, com, dc):
    t = k.config(pid, TITLE[pid].split(" (")[0], VEH[pid], table("kerbin"), com, dc).split("\n", 1)[1]; assert f"StarshipV3/Parts/{pid}/{pid}" in t
    if pid in MESHED: t = t.replace(f"StarshipV3/Parts/{pid}", f"StarshipV4/Parts/{pid}")
    return HEAD + t.replace(" V3 " + TITLE[pid].split(" (")[0], " V4 " + TITLE[pid].split(" (")[0]).replace("Unofficial Starship V3 Parts", "Unofficial Starship V4 Parts")
def build_parts():
    for d in (GD, os.path.join(OUT, "meshes"), os.path.join(OUT, "textures")): shutil.rmtree(d, ignore_errors=True); os.makedirs(d)
    for pid in MINE:
        d = os.path.join(GD, "Parts", pid); os.makedirs(d); A = mesh(pid) if pid in MESHED else getattr(parts, pid)().arrays(); org, com = np.array(parts.ORIGIN[pid], float), k.middle(pid, A[0])
        if pid not in MESHED: org3 = np.array(v4.ORIGIN3[pid], float); assert np.allclose(com, ((np.array((0, 0, k.CENTRE[pid])) - org) * SCALE)[[0, 2, 1]]), pid
        else:
            c, n = paint(pid); tf = [pid + "_c", pid + "_NRM"]; np.savez(os.path.join(OUT, "meshes", pid + ".npz"), P=A[0], N=A[1], U=A[2], I=A[3])
            for t, a in zip(tf, (c, n)): k.png(os.path.join(d, t + ".png"), a); shutil.copy(os.path.join(d, t + ".png"), os.path.join(OUT, "textures"))
            size = k.muwrite.build(os.path.join(d, pid + ".mu"), pid, A, SCALE, org, tf, colliders=[k.collider(pid, A[0])]); print(pid, size, "bytes,", len(A[3]), "triangles")
        open(os.path.join(d, pid + ".cfg"), "w", newline="\n").write(config(pid, com, k.cubes(pid, A[0], A[3]) if pid in MESHED else []))
    d = os.path.join(GD, "Parts", "ship_tanker"); os.makedirs(d); T = table("kerbin"); T3 = v4.OLD["kerbin"]; t = v4.TANKER3
    for a, b in ((m.head(), HEAD), ("StarshipRefuel.shipTanker", v4.name4("ship_tanker")), ("Starship V3 Tanker section", "Starship V4 Tanker section"), ("Carries 100 t", "Carries 200 t"), ("Unofficial Starship V3 Parts", "Unofficial Starship V4 Parts")): assert t.count(a) == 1, a; t = t.replace(a, b)
    open(os.path.join(d, "ship_tanker.cfg"), "w", newline="\n").write(t)
    names = {p: k.NAME[p] for p in MINE + ("ship_tanker",)}; stats.table = m.table                    # knows the tanker section too
    keep = k.NAME; txt = stats.earth_patch(names).replace("Written by stats.py", "Written by starship-v4/src/make4.py") + k.earth_engines() + shield.earth(names)
    os.makedirs(os.path.join(GD, "Patches")); open(os.path.join(GD, "Patches", "RealEarth.cfg"), "w", newline="\n").write(txt); stats.table = v4.table
def craft(title, kind, bay, world):
    was = k.craft
    def tall(sizes, name, b, *a): t, rows = was((AFT_SPAN, v4.SHIP_4 + v4.BOOST_4 + .5, AFT_SPAN), name, bay or b, *a); return t.replace("persistentId = 71204400", "persistentId = 71204800"), rows
    k.craft = tall
    try: t = m.craft(title, kind, world)
    finally: k.craft = was
    d = next(l for l in t.split("\n") if l.startswith("description = ")); return t.replace(d, "description = " + ABOUT[title.replace(" Earth", "")] + " Unofficial and fan-made. Launch it straight from the launch pad's list.", 1)
def build_crafts():
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")):
        d = os.path.join(OUT, folder); shutil.rmtree(d, ignore_errors=True); os.makedirs(d)
        for n, kind, bay in CRAFTS: n += " Earth" * (w == "earth"); open(os.path.join(d, n + ".craft"), "w", newline="\n").write(craft(n, kind, bay, w))
if __name__ == "__main__": v4.setup(); build_parts(); build_crafts()
