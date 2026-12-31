"""Builds the crewed Starship that can be refueled.  python makecrew.py  ->  ../out/GameData/StarshipCrew, ../out/crafts, ../out/crafts-real-earth
The ship is the crewed Starship plus the tanker's refueling socket plus one new part, the crew docking port. Shared scripts are imported, never changed.
Needs StarshipV3 and StarshipRefuel in the game."""
import os, sys, shutil, struct, numpy as np
import crewshapes as cs; from crewshapes import *; import makeparts as mp, kspparts as k, stats, shield, muwrite
from makeparts import parse, dump, get, put, vec, name_of
OUT = os.path.join(HERE, "..", "out"); GD = os.path.join(OUT, "GameData", "StarshipCrew")
PORT, NAME = "port_crew", "StarshipCrew.portCrew"; PORT_MASS = .5     # t, E: the same as a refueling port
TITLE = "Starship V3 Crew docking port"; CRAFT = "Starship V3 Crewed Refuelable"
DESC = "Lets crews cross between Starship and the Moon lander without a spacewalk. Goes on the bare steel side of the crew cabin, away from the refueling side. It slides out when a ship with a matching port comes near, and pulls in again. Fits KSP's own standard docking ports."
k.NAME[PORT] = NAME; parts.ORIGIN[PORT] = (0, 0, 0); shield.SHAPE[PORT] = "mounted"; shield.STEEL[PORT] = 2400
_table = stats.table
def table(world): T = _table(world); T[PORT] = dict(mass=PORT_MASS); return T
stats.table = table
CATCH = [("captureRange", .3), ("captureMinFwdDot", .996), ("captureMaxRvel", .3), ("acquireRange", 1.0), ("acquireMinFwdDot", .97), ("acquireForce", 5), ("acquireTorque", 5), ("undockEjectionForce", 40), ("minDistanceToReEngage", 3.0)]
def config():
    return [("name", NAME), ("module", "Part"), ("author", "tbirdpower3000"), ("MODEL", [("model", f"StarshipCrew/Parts/{PORT}/{PORT}")]), ("scale", 1.0), ("rescaleFactor", 1.0), ("node_stack_top", f"{OUT_C}, 0.0, 0.0, 1.0, 0.0, 0.0, 1"), ("node_attach", "0.0, 0.0, 0.0, 1.0, 0.0, 0.0"), ("attachRules", "1,1,1,0,1"),
        ("TechRequired", "start"), ("entryCost", 0), ("cost", 500), ("category", "Coupling"), ("subcategory", 0), ("title", TITLE), ("manufacturer", "Unofficial Starship V3 Parts"), ("description", DESC + " Unofficial and fan-made."), ("mass", PORT_MASS), ("dragModelType", "default"), ("maximum_drag", .2), ("minimum_drag", .2), ("angularDrag", 2),
        ("crashTolerance", 20), ("breakingForce", 200000), ("breakingTorque", 200000), ("maxTemp", 2400), ("bulkheadProfiles", "size1, srf"), ("fuelCrossFeed", False), ("CoMOffset", "0.100, 0.000, 0.000"),
        ("MODULE", [("name", "ModuleCrewTunnel"), ("slideName", "tunnel"), ("travel", round(TRAVEL, 3)), ("time", 8)]),
        ("MODULE", [("name", "ModuleDockingNode"), ("referenceAttachNode", "top"), ("nodeType", "size1"), ("nodeTransformName", "dockingNode"), ("controlTransformName", "controlNode"), ("stagingEnabled", False)] + CATCH)] + shield.modules(PORT)
def box(x0, x1, h): V, F = mp.col_box(None, x0, x1); return V * (1, h / .62, h / .62), F
def build_part():
    [shutil.rmtree(os.path.join(OUT, x), ignore_errors=True) for x in ("GameData", "meshes", "textures", "crafts", "crafts-real-earth")]; d = os.path.join(GD, "Parts", PORT); [os.makedirs(p) for p in (d, os.path.join(OUT, "meshes"), os.path.join(OUT, "textures"))]
    A = port_crew().arrays(); T4 = tunnel().arrays(); c, n = paint(PORT); tf = [PORT + "_c"] + ([PORT + "_NRM"] if n is not None else []); np.savez(os.path.join(OUT, "meshes", PORT + ".npz"), P=A[0], N=A[1], U=A[2], I=A[3])
    np.savez(os.path.join(OUT, "meshes", PORT + "_open.npz"), P=T4[0], N=T4[1], U=T4[2], I=T4[3])
    for t, a in zip(tf, (c, n)): k.png(os.path.join(d, t + ".png"), a); shutil.copy(os.path.join(d, t + ".png"), os.path.join(OUT, "textures"))
    f = os.path.join(d, PORT + ".mu"); size = muwrite.build(f, PORT, A, SCALE, np.zeros(3), tf, colliders=[box(-.3, .15, .62)], hinges=[("tunnel", (0, 0, 0), (1, 0, 0), T4, [box(IN_C - 1.2, IN_C - .05, .46)])], empties=[("dockingNode", (OUT_C, 0, 0)), ("controlNode", (OUT_C, 0, 0), (1., 0, 0))])
    mp.turn_node(f, "dockingNode"); open(os.path.join(d, PORT + ".cfg"), "w", newline="\n").write("// Unofficial fan-made part. Written by starship-crew/src/makecrew.py; edit the script, not this file.\n" + k.block("PART", config(), 0) + "\n"); print(PORT, size, "bytes,", len(A[3]), "triangles")
    os.makedirs(os.path.join(GD, "Plugins")); shutil.copy(os.path.join(OUT, "plugin", "StarshipCrew.dll"), os.path.join(GD, "Plugins"))
    os.makedirs(os.path.join(GD, "Patches")); open(os.path.join(GD, "Patches", "RealEarth.cfg"), "w", newline="\n").write("// Written by starship-crew/src/makecrew.py. Used only when Real Solar System is installed.\n" + shield.earth({PORT: NAME}))
def craft(title, world="kerbin"):
    """the tanker thread's refuelable rocket, with the cabin in place of the payload bay and the crew port on its side"""
    plain = k.craft; k.craft = lambda sizes, name, bay="ship_payload", *a, **q: plain(sizes, name, "ship_cabin", *a, **q)
    try: C = parse(mp.craft(title, "ship", world))
    finally: k.craft = plain
    ps = {name_of(v): v for a, v in C if a == "PART"}; cabin = ps[k.NAME["ship_cabin"]]; model = ps[mp.NAME["port_drogue"]]; f = lambda v: ",".join(f"{x:.7g}" for x in v); u = NAME + "_4294400000"; h = radians(CREW_AZ); rel = np.array((CREW_R * cos(h), CREW_Z - S_TANK_TOP, CREW_R * sin(h))); q = (0, -sin(h / 2), 0, cos(h / 2)); v = f"{OUT_C:g}|0|0"
    b = [list(e) for e in model if e[0] not in ("link", "attN", "srfN") and not isinstance(e[1], list)]
    for key, x in (("part", u), ("persistentId", 712048000), ("pos", f(vec(get(cabin, "pos")) + rel)), ("attPos0", f(rel)), ("rot", f(q)), ("attRot0", f(q))): put(b, key, x)
    b += [["attN", f"top,Null_0_{v}_1|0|0_{v}_1|0|0"], ["srfN", f"srfAttach,{get(cabin, 'part')},col0,0|0|0,1|0|0,0|0|0"], ["EVENTS", []], ["ACTIONS", []], ["PARTDATA", []]]; C.append(["PART", b])
    at = max(j for j, e in enumerate(cabin) if e[0] in ("link", "sameVesselCollision", "modSize")); cabin.insert(at + 1, ["link", u])
    next(e for e in C if e[0] == "persistentId")[1] = "712044010"; next(e for e in C if e[0] == "description")[1] = "Crewed Starship, 16 seats. Fill it in orbit, meet the Moon lander, bring its crew home. Unofficial and fan-made. Launch it straight from the launch pad's list."
    return "\n".join(dump(C)) + "\n"
def build_crafts():
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")): d = os.path.join(OUT, folder); os.makedirs(d); n = CRAFT + " Earth" * (w == "earth"); open(os.path.join(d, n + ".craft"), "w", newline="\n").write(craft(n, w))
if __name__ == "__main__": build_part(); build_crafts()
