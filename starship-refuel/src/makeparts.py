"""Builds the tanker, depot and refueling ports for KSP.  python makeparts.py  ->  ../out/GameData/StarshipRefuel, ../out/crafts, ../out/meshes, ../out/textures
Needs the StarshipV3 parts (version with steering thrusters) in the game."""
import os, sys, json, shutil, struct, numpy as np
from math import radians, cos, sin
import shapes as sh; from shapes import *; import stats, muwrite, shield, kspparts as k
def png(p, a): k.png(p, a)
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "out"); GD = os.path.join(OUT, "GameData", "StarshipRefuel")
CARGO = 100                                       # t in the tanker section and in the depot's bay tank
INSUL = 2.0                                       # E insulation blanket, t
BOIL = dict(depot_tank=(.62, True), ship_tanker=(6.5, False))      # t a day, from orbital-refueling/refuel.py: insulated; bare steel nose to the sun
PARTS = dict(ship_tanker=("Starship V3 Tanker section", "FuelTank", "Carries 100 t of propellant in place of the payload bay. The probe rods slide out in orbit when a docking partner is near."),
    depot_nose=("Starship V3 Depot nose", "Pods", "Flight computer, batteries, steady power and reaction wheels for the propellant depot. No heat shield: the depot stays in orbit."),
    depot_bay=("Starship V3 Depot upper tank", "FuelTank", "Holds 100 t. Sockets on one side for tankers, probe rods on the other for the ship being filled."),
    depot_tank=("Starship V3 Depot main tank", "FuelTank", "Main tank with an insulation blanket, so little propellant boils away."),
    depot_engine=("Starship V3 Depot engine section", "Structural", "Holds six Raptors, with room for a refueling port on both sides."),
    port_drogue=("Starship V3 Refueling port (socket)", "Coupling", "Goes low on the back of a ship that receives fuel. Docks with a refueling port that has probes. Both noses must point the same way."),
    port_probe=("Starship V3 Refueling port (probe)", "Coupling", "Goes low on the back of a tanker. Docks with a socket port. Moves about 150 kg of propellant a second."),
    port_probe_big=("Starship V3 Depot refueling port (probe)", "Coupling", "Wide lines for filling a ship from the depot, about 425 kg a second."))
NAME = {p: "StarshipRefuel." + "".join(w if i == 0 else w.capitalize() for i, w in enumerate(p.split("_"))) for p in PARTS}; TWIN = dict(depot_nose="ship_nose", depot_bay="ship_payload", depot_tank="ship_tank", depot_engine="ship_engine", ship_tanker="ship_payload")
PORTS = ("port_drogue", "port_probe", "port_probe_big"); PORT_MASS = .5
for p, t in TWIN.items():
    for d in (k.NODES, k.RINGS, k.CENTRE, parts.ORIGIN): d[p] = d[t]
for p in PORTS: parts.ORIGIN[p] = (0, 0, 0)
k.NAME.update(NAME)
_table = stats.table
def table(world):
    T = _table(world); t = stats.TUNE[world]
    T["ship_tanker"] = dict(mass=T["ship_payload"]["mass"], prop=CARGO); T["depot_bay"] = dict(T["ship_tanker"]); T["depot_nose"] = dict(mass=T["ship_nose"]["mass"]); T["depot_engine"] = dict(mass=T["ship_engine"]["mass"])
    T["depot_tank"] = dict(mass=round(T["ship_tank"]["mass"] + INSUL, 3), prop=t["ship_prop"]); T.update({p: dict(mass=PORT_MASS) for p in PORTS}); return T
stats.table = table
KEEP = {w: stats.TUNE[w]["ship_reserve"] - stats.TUNE[w]["header"] for w in ("kerbin", "earth")}       # t left in the main tank for coming home, on top of the nose tank
# Fly home needs more on Kerbin than the climb's sums set aside: 65 t in all for a catch by the tower, 12 of them in the nose.
# From our simulator, and the limit the autopilot refused at in KSP on 2027-01-01. 2 t spare for backing away.
KEEP["kerbin"] = max(KEEP["kerbin"], 55)
# ---------------------------------------------------------------- configs
def refuel(pid, flow, keep): return ("MODULE", [("name", "ModuleRefuelPort"), ("maxFlow", flow), ("keep", keep)])
def slide(name, tr): return ("MODULE", [("name", "ModuleRefuelProbe"), ("slideName", name), ("travel", round(tr, 3))])
def boil(pid): r, on = BOIL[pid]; return ("MODULE", [("name", "ModuleBoilOff"), ("perDay", r), ("on", on)])
def extra(pid):
    if pid == "depot_nose": return [x for x in k.EXTRA["ship_nose"] if x[0] != "resourcePriorityOffset"]
    return ([boil(pid)] if pid in BOIL else []) + ([slide("probes", upper_rods((140, 220))[1])] if pid == "ship_tanker" else [slide("probes", upper_rods((40, 320))[1])] if pid == "depot_bay" else [])
def port_config(pid, com):
    out = OUT_F if pid == "port_drogue" else OUT_P; title, cat, desc = PARTS[pid]; female = pid == "port_drogue"; flow = 30 if pid == "port_probe" else 85
    b = [("name", NAME[pid]), ("module", "Part"), ("author", "tbirdpower3000"), ("MODEL", [("model", f"StarshipRefuel/Parts/{pid}/{pid}")]), ("scale", 1.0), ("rescaleFactor", 1.0), ("node_stack_top", f"{out}, 0.0, 0.0, 1.0, 0.0, 0.0, 4"), ("node_attach", "0.0, 0.0, 0.0, 1.0, 0.0, 0.0"), ("attachRules", "1,1,1,0,1"),
        ("TechRequired", "start"), ("entryCost", 0), ("cost", 500), ("category", cat), ("subcategory", 0), ("title", title), ("manufacturer", "Unofficial Starship V3 Parts"), ("description", desc + " Unofficial and fan-made."), ("mass", PORT_MASS), ("dragModelType", "default"), ("maximum_drag", .2), ("minimum_drag", .2), ("angularDrag", 2),
        ("crashTolerance", 20), ("breakingForce", 200000), ("breakingTorque", 200000), ("maxTemp", 2400), ("bulkheadProfiles", "size3, srf"), ("fuelCrossFeed", False), ("CoMOffset", "%.3f, %.3f, %.3f" % tuple(com))]
    dock = ("MODULE", [("name", "ModuleDockingNode"), ("referenceAttachNode", "top"), ("nodeType", "StarshipRefuel"), ("nodeTransformName", "dockingNode"), ("controlTransformName", "controlNode"), ("stagingEnabled", False), ("gendered", True), ("genderFemale", female), ("snapRotation", False),
        ("captureRange", .3), ("captureMinFwdDot", .996), ("captureMinRollDot", .99), ("captureMaxRvel", .3), ("acquireRange", 2.0), ("acquireMinFwdDot", .97), ("acquireMinRollDot", .96), ("acquireForce", 40), ("acquireTorque", 200), ("undockEjectionForce", 40), ("minDistanceToReEngage", 3.0)])
    return b + [dock, refuel(pid, flow, KEEP["kerbin"])] + ([] if female else [slide("probes", low_rods()[1])])
def head(): return "// Unofficial fan-made part. Written by starship-refuel/src/makeparts.py; edit the script, not this file.\n"
def hull_config(pid, com):
    title, cat, desc = PARTS[pid]; k.LOOK[pid] = (cat, desc); keep = k.EXTRA.pop(pid, None); k.EXTRA[pid] = extra(pid)
    t = k.config(pid, "@@", "Both", table("kerbin"), com, []); return head() + t.split("\n", 1)[1].replace(f"StarshipV3/Parts/{pid}", f"StarshipRefuel/Parts/{pid}").replace("Starship V3 @@", title)
def turn_node(path, name):
    """The docking point must look straight out (+Z along the part's +X) with +Y to the nose; muwrite can't aim that way, so set it here."""
    b = bytearray(open(path, "rb").read()); key = bytes([len(name)]) + name.encode(); i = b.index(key) + len(key) + 12; assert struct.unpack_from("<4f", b, i) == (0, 0, 0, 1); struct.pack_into("<4f", b, i, 0, .5 ** .5, 0, .5 ** .5); open(path, "wb").write(b)
def col_box(P, x0, x1): V = np.array([(x, y, z) for z in (-.62, .62) for x, y in ((x0, -.62), (x1, -.62), (x1, .62), (x0, .62))]); return V, [(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7)] + [q for i in range(4) for q in ((i, (i + 1) % 4, 4 + (i + 1) % 4), (i, 4 + (i + 1) % 4, 4 + i))]
def build_parts():
    for d in (GD, os.path.join(OUT, "meshes"), os.path.join(OUT, "textures")): shutil.rmtree(d, ignore_errors=True); os.makedirs(d)
    rep = {}
    for pid in PARTS:
        d = os.path.join(GD, "Parts", pid); os.makedirs(d); A = getattr(sh, pid)().arrays(); c, n = paint(pid); tf = [pid + "_c"] + ([pid + "_NRM"] if n is not None else []); np.savez(os.path.join(OUT, "meshes", pid + ".npz"), P=A[0], N=A[1], U=A[2], I=A[3])
        for t, a in zip(tf, (c, n)): png(os.path.join(d, t + ".png"), a); shutil.copy(os.path.join(d, t + ".png"), os.path.join(OUT, "textures"))
        hg, em = [], ()
        if pid in PORTS:
            out = OUT_F if pid == "port_drogue" else OUT_P; cols = [col_box(None, -.25, .12), col_box(None, .12, out - .05)]; em = [("dockingNode", (out, 0, 0)), ("controlNode", (out, 0, 0), (1., 0, 0))]; org = np.zeros(3); com = (.1, 0, 0)
            rods, piv, ax = (low_rods()[0] if pid != "port_drogue" else None), (0, 0, 0), (1, 0, 0)
        else:
            cols = [k.collider(pid, A[0])]; org = k.org(pid); com = k.middle(pid, A[0]); rods = None
            if pid in ("ship_tanker", "depot_bay"): rods, _, s = upper_rods((140, 220) if pid == "ship_tanker" else (40, 320)); piv, ax = (0, 0, UP_Z), (s, 0, 0)
        if rods is not None: R4 = rods.arrays(); hg = [("probes", piv, ax, R4, [])]; np.savez(os.path.join(OUT, "meshes", pid + "_rods.npz"), P=R4[0], N=R4[1], U=R4[2], I=R4[3])
        f = os.path.join(d, pid + ".mu"); rep[pid] = muwrite.build(f, pid, A, SCALE, org, tf, colliders=cols, empties=em, hinges=hg)
        if pid in PORTS: turn_node(f, "dockingNode")
        t = head() + k.block("PART", port_config(pid, com), 0) + "\n" if pid in PORTS else hull_config(pid, com); open(os.path.join(d, pid + ".cfg"), "w", newline="\n").write(t); print(pid, rep[pid], "bytes,", len(A[3]), "triangles")
    os.makedirs(os.path.join(GD, "Patches")); names = {p: NAME[p] for p in PARTS}
    txt = stats.earth_patch(names).replace("// Written by stats.py.", "// Written by starship-refuel/src/makeparts.py.") + "".join(f"@PART[{NAME[p]}]:NEEDS[RealSolarSystem]\n{{\n\t@MODULE[ModuleRefuelPort]\n\t{{\n\t\t@keep = {KEEP['earth']}\n\t}}\n}}\n" for p in PORTS) + shield.earth({p: n for p, n in names.items() if p == "ship_tanker"}); open(os.path.join(GD, "Patches", "RealEarth.cfg"), "w", newline="\n").write(txt)
    os.makedirs(os.path.join(GD, "Plugins")); shutil.copy(os.path.join(OUT, "plugin", "StarshipRefuel.dll"), os.path.join(GD, "Plugins"))
# ---------------------------------------------------------------- ready-made rockets
def parse(t):
    root = []; st = [root]; last = None
    for l in (x.strip() for x in t.splitlines()):
        if l == "{": st.append(last[1])
        elif l == "}": st.pop()
        elif "=" in l: a, b = l.split("=", 1); st[-1].append([a.strip(), b.strip()])
        elif l: last = [l, []]; st[-1].append(last)
    assert len(st) == 1; return root
def dump(n, t=0):
    p = "\t" * t; o = []
    for a, b in n: o += [p + a, p + "{"] + dump(b, t + 1) + [p + "}"] if isinstance(b, list) else [f"{p}{a} = {b}"]
    return o
get = lambda p, key: next((v for a, v in p if a == key), None); name_of = lambda p: get(p, "part").rsplit("_", 1)[0]; vec = lambda s: np.array([float(x) for x in s.split(",")])
def put(p, key, v): next(e for e in p if e[0] == key)[1] = v
def craft(title, kind, world="kerbin"):
    """kind: ship, tanker or depot. Starts from the parts thread's own ready-made rocket."""
    bay = dict(ship="ship_payload", tanker="ship_tanker", depot="depot_bay")[kind]; text, _ = k.craft((AFT_SPAN, STACK_H + .5, AFT_SPAN), title, bay); C = parse(text); ps = [v for a, v in C if a == "PART"]
    if kind == "depot":
        for a, b in (("ship_nose", "depot_nose"), ("ship_tank", "depot_tank"), ("ship_engine", "depot_engine")): text = text.replace(k.NAME[a] + "_", NAME[b] + "_")
        C = parse(text); drop = [k.NAME[p] for p in ("ship_flap_fl", "ship_flap_fr", "ship_flap_aft", "ship_leg")]; gone = {get(v, "part") for a, v in C if a == "PART" and name_of(v) in drop}; C = [e for e in C if not (e[0] == "PART" and get(e[1], "part") in gone)]
        for a, v in C:
            if a == "PART": v[:] = [e for e in v if not (e[0] == "link" and e[1] in gone)]
    ps = {name_of(v): v for a, v in C if a == "PART"}; aft = ps[NAME["depot_engine"] if kind == "depot" else k.NAME["ship_engine"]]; nose = NAME["depot_nose"] if kind == "depot" else k.NAME["ship_nose"]
    P0 = vec(get(aft, "pos")); model = next(v for a, v in C if a == "PART" and name_of(v) == k.NAME["thruster"]); num = 4294500000
    for i, (pid, az) in enumerate(dict(ship=[("port_drogue", 180)], tanker=[("port_probe", 180)], depot=[("port_drogue", 180), ("port_probe_big", 0)])[kind]):
        rel = np.array((R * cos(radians(az)), AFT_PORT_Z - S_ENG_TOP, R * sin(radians(az)))); u = f"{NAME[pid]}_{num - 100 * i}"; f = lambda v: ",".join(f"{x:.7g}" for x in v); q = (0, sin(radians(-az) / 2), 0, cos(radians(az) / 2)); out = OUT_F if pid == "port_drogue" else OUT_P
        b = [list(e) for e in model if e[0] not in ("link", "attN", "srfN") and not isinstance(e[1], list)]
        for key, v in (("part", u), ("persistentId", 712046000 + i), ("pos", f(P0 + rel)), ("attPos0", f(rel)), ("rot", f(q)), ("attRot0", f(q)), ("autostrutMode", "Grandparent"), ("rigidAttachment", "True")): put(b, key, v)      # unlike the thrusters, a port has a body of its own and carries the docked ship
        v = f"{out:g}|0|0"; b += [["attN", f"top,Null_0_{v}_1|0|0_{v}_1|0|0"], ["srfN", f"srfAttach,{get(aft, 'part')},col0,0|0|0,1|0|0,0|0|0"], ["EVENTS", []], ["ACTIONS", []], ["PARTDATA", []],
            ["MODULE", [["name", "ModuleRefuelPort"], ["isEnabled", "True"], ["keep", "0" if kind == "depot" else str(KEEP[world])], ["push", "0.1"], ["real", "True"], ["stagingEnabled", "True"], ["EVENTS", []], ["ACTIONS", []], ["UPGRADESAPPLIED", []]]]]
        C.append(["PART", b]); at = max(j for j, e in enumerate(aft) if e[0] in ("link", "sameVesselCollision", "modSize")); aft.insert(at + 1, ["link", u])
    T = table(world); back = {v: p for p, v in {**k.NAME, **NAME}.items()}
    for a, v in C:
        if a != "PART": continue
        t = T[back[name_of(v)]]; v[:] = [e for e in v if not (e[0] == "RESOURCE" and get(e[1], "name") == "Ablator" and back[name_of(v)] not in shield.BACKUP)]; r = [e[1] for e in v if e[0] == "RESOURCE" and get(e[1], "name") != "Ablator"]      # the depot has no heat shield
        if "prop" not in t: v[:] = [e for e in v if not (e[0] == "RESOURCE" and get(e[1], "name") != "Ablator")]; continue
        assert len(r) == 2, name_of(v)
        for e, n in zip(r, stats.units(t["prop"])): put(e, "amount", n); put(e, "maxAmount", n)
    next(e for e in C if e[0] == "description")[1] = dict(ship="Starship with a refueling port, ready to be filled in orbit.", tanker="Starship tanker: 100 t of propellant for a depot or another ship.", depot="Propellant depot: stays in orbit, tankers fill it, then it fills a ship.")[kind] + " Unofficial and fan-made. Launch it straight from the launch pad's list."
    return "\n".join(dump(C)) + "\n"
CRAFTS = (("Starship V3 Tanker", "tanker"), ("Starship V3 Depot", "depot"), ("Starship V3 Refuelable", "ship"))
def build_crafts():
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")):
        d = os.path.join(OUT, folder); shutil.rmtree(d, ignore_errors=True); os.makedirs(d)
        for n, kind in CRAFTS: n += " Earth" * (w == "earth"); open(os.path.join(d, n + ".craft"), "w", newline="\n").write(craft(n, kind, w))
if __name__ == "__main__": build_parts(); build_crafts()
