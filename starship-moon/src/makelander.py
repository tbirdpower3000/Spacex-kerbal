"""Builds the Moon lander for KSP.  python makelander.py  ->  ../out/GameData/StarshipMoon, ../out/crafts, ../out/crafts-real-earth
Needs the StarshipV3 parts and the StarshipRefuel ports in the game. Shared scripts are imported, never changed."""
import os, sys, struct, shutil, numpy as np
import moonshapes as ms; from moonshapes import *; import makeparts as mp, kspparts as k, stats, muwrite
from makeparts import parse, dump, get, put, vec, name_of
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "out"); GD = os.path.join(OUT, "GameData", "StarshipMoon")
PARTS = dict(lander_nose=("Moon Lander nose", "Pods", "Flight computer, batteries and reaction wheels, with a docking port under the nose cap. Fits KSP's own standard docking ports."),
    lander_cabin=("Moon Lander crew cabin", "Pods", "Seats for %d Kerbals, two airlocks and a lift down to the ground. The inside view is KSP's own." % CREW),
    lander_ring=("Moon Lander landing engines", "Engine", "18 small engines high on the hull, so they don't dig up the ground. Press 1 to switch between them and the Raptors. Five solar arrays fold out."),
    lander_tank=("Moon Lander main tank", "FuelTank", "Main tanks in white insulation. No heat shield: this ship never comes back into air."),
    lander_engine=("Moon Lander engine section", "Structural", "Holds six Raptors and the landing legs. No flaps."),
    lander_leg=("Moon Lander landing leg", "Ground", "Wide folding leg with a level foot. Press G."))
NAME = {p: "StarshipMoon." + "".join(w if i == 0 else w.capitalize() for i, w in enumerate(p.split("_"))) for p in PARTS}; k.NAME.update(NAME)
O = parts.ORIGIN; O.update(lander_nose=(0, 0, S_NOSE), lander_cabin=(0, 0, S_TANK_TOP), lander_ring=(0, 0, L_TOP), lander_tank=(0, 0, (S_ENG_TOP + L_TOP) / 2), lander_engine=(0, 0, S_ENG_TOP), lander_leg=(0, 0, 0))
k.NODES.update(lander_nose=dict(top=((0, 0, PORT_Z), 1), bottom=((0, 0, S_NOSE), -1)), lander_cabin=k.NODES["ship_cabin"], lander_ring=dict(top=((0, 0, S_TANK_TOP), 1), bottom=((0, 0, L_TOP), -1)), lander_tank=dict(top=((0, 0, L_TOP), 1), bottom=((0, 0, S_ENG_TOP), -1)), lander_engine=k.NODES["ship_engine"])
k.RINGS.update(lander_nose=[(ogive(z), z) for z in (S_NOSE, 42, 45.5, 48.5)] + [(R_CAP, CAP_Z - .1), (.62, CAP_Z + .3)], lander_cabin=[(R, S_TANK_TOP), (R, S_NOSE)], lander_ring=[(R, L_TOP), (R, S_TANK_TOP)], lander_tank=[(R, S_ENG_TOP), (R, L_TOP)], lander_engine=k.RINGS["ship_engine"])
k.CENTRE.update(lander_nose=43.3, lander_cabin=35.6, lander_ring=31.7, lander_tank=18.85, lander_engine=3.6)
_small = k.small; k.small = lambda p, n: 1 if (p, n) == ("lander_nose", "top") else _small(p, n)
_table = stats.table
def table(world):
    T = _table(world); M = MASS[world]; f = stats.TUNE[world]["ship_prop"]
    for p, m in (("lander_nose", "nose"), ("lander_cabin", "cabin"), ("lander_ring", "ring"), ("lander_tank", "tank"), ("lander_engine", "engine"), ("lander_leg", "leg")): T[p] = dict(mass=M[m])
    r = round(f * RING_SHARE * 2) / 2; T["lander_ring"]["prop"] = r; T["lander_tank"]["prop"] = f - r; return T
stats.table = table
mod = lambda *kv: ("MODULE", list(kv)); fl = lambda o: "%.3f" % o
def swing(what, hinges, ang, time, power=0): return mod(("name", "ModuleMoonSwing"), ("what", what), ("hinges", ", ".join(hinges)), ("angle", ang), ("time", time), ("power", power))
def extras():
    keep = {"ModuleReactionWheel", "ModuleSAS", "ModuleDataTransmitter"}; nose = [x for x in k.EXTRA["ship_nose"] if x[0] == "MODULE" and dict(e for e in x[1] if len(e) == 2)["name"] in keep]
    k.EXTRA["lander_nose"] = [("vesselType", "Lander"), mod(("name", "ModuleCommand"), ("minimumCrew", 0), k.EC(.08)), ("RESOURCE", [("name", "ElectricCharge"), ("amount", 4000), ("maxAmount", 4000)])] + nose + [
        mod(("name", "ModuleGenerator"), ("isAlwaysActive", True), ("OUTPUT_RESOURCE", [("name", "ElectricCharge"), ("rate", 1)])),                                      # a trickle, so a ship left with its arrays shut can still wake up
        mod(("name", "ModuleDockingNode"), ("referenceAttachNode", "top"), ("nodeType", "size1"), ("nodeTransformName", "dockingNode"), ("stagingEnabled", False), ("captureRange", .3), ("captureMinFwdDot", .996)), swing("Nose cap", ["cap"], fl(CAP_TURN), 5)]
    k.EXTRA["lander_cabin"] = [("CrewCapacity", CREW), ("vesselType", "Lander"), ("INTERNAL", [("name", "MK3_CrewCab_Int")]), mod(("name", "ModuleCommand"), ("minimumCrew", 1)), mod(("name", "ModuleScienceContainer"), ("reviewActionName", "Review data"), ("storeActionName", "Store experiments"), ("evaOnlyStorage", True), ("storageRange", 2.0)),
        mod(("name", "ModuleMoonLift"), ("openAngle", fl(L_FOLD)), ("maxDrop", 40), ("floor", fl(DOOR_Z - S_TANK_TOP)), ("x0", fl(L_X)), ("x1", fl(L_X + LIFT[0])), ("half", fl(LIFT[1] / 2)))]
    prop = lambda n, r, g: ("PROPELLANT", [("name", n), ("ratio", r)] + ([("DrawGauge", True)] if g else [])); n = len(PODS) * NOZ
    fx = k.effects([("running", "thrustTransform", None)]); fx = ("EFFECTS", [(a, [(c, [(x, PLUME if x == "modelName" else y) for x, y in d]) for c, d in b]) for a, b in fx[1]])
    k.EXTRA["lander_ring"] = [fx, mod(("name", "ModuleEnginesFX"), ("stagingEnabled", False), ("engineID", "Landing"), ("runningEffectName", "running"), ("thrustVectorTransformName", "thrustTransform"), ("exhaustDamage", False), ("ignitionThreshold", .1), ("minThrust", 0), ("maxThrust", THRUST * n), ("heatProduction", 10), ("fxOffset", "0, 0, 0"), ("EngineType", "LiquidFuel"), prop("LiquidFuel", .9, True), prop("Oxidizer", 1.1, False), k.curve(ISP_L)),
        k.surf("thrustTransform", 60), mod(("name", "ModuleMoonThrust"), ("feet", fl(L_TOP - GROUND))), swing("Solar arrays", [f"array{a}" for a in ARRAYS], fl(ARRAY_TURN), 14, 10)]
    k.EXTRA["lander_leg"] = [mod(("name", "ModuleMoonLeg"), ("open", fl(-OPEN)), ("level", fl(LEG_DOWN)), ("time", 6))]
PLUME = "Squad/FX/Monoprop_big"
# our angles turn the other way in KSP, whose axes are mirrored
# at 175 the open cap lies below the port's face, so it clears a flat hull such as the crewed Starship's
CAP_TURN, ARRAY_TURN = 175, 90
def hinges(pid):
    """(name, pivot, axis, arrays, colliders) as muwrite wants them"""
    if pid == "lander_nose": b = box_col((-.8, -.8, CAP_Z + .55), (.8, .8, SHIP_H - .35)); return [("cap", (-R_CAP, 0, CAP_Z), (0, 1, 0), nose_cap().arrays(), [b])]
    if pid == "lander_ring": return [(f"array{a}", tuple(pol(ARR_X, a, ARR_Z)), (-sin(radians(a)), cos(radians(a)), 0), solar_array(a).arrays(), []) for a in ARRAYS]
    if pid == "lander_cabin": return [("lift", L_PIV, L_AX, lift_mesh().arrays(), lift_cols())] + [(f"cable{i}", p, (0, 0, 1), cable(p).arrays(), []) for i, p in enumerate(CABLE)]
    if pid == "lander_leg": return [("leg", HINGE, AX, leg_beam().arrays(), [box_col((.12, -.6, .3), (.6, .6, LEG_L - .1))]), ("foot", ANKLE, AX, leg_foot().arrays(), [foot_col()])] + [(f"strut{i}", p, d, m.arrays(), []) for i, (m, p, d) in enumerate(strut(i) for i in range(3))]
    return []
HATCH = (R + 1.0, 0, DOOR_Z + .75)
def build_parts():
    for d in (GD, os.path.join(OUT, "meshes")): shutil.rmtree(d, ignore_errors=True); os.makedirs(d)
    extras(); T = table("kerbin")
    for pid, (title, cat, desc) in PARTS.items():
        d = os.path.join(GD, "Parts", pid); os.makedirs(d); A = getattr(ms, pid)().arrays(); c, n = ms.paint(pid); tf = [pid + "_c"] + ([pid + "_NRM"] if n is not None else []); [k.png(os.path.join(d, t + ".png"), a) for t, a in zip(tf, (c, n))]
        em = [("thrustTransform", p, True) for p in nozzles()] + [("smokePoint", (0, 0, L_TOP))] if pid == "lander_ring" else [("dockingNode", (0, 0, PORT_Z))] if pid == "lander_nose" else ()
        cols = [box_col((-.1, -.7, -.4), (.2, .7, .4))] if pid == "lander_leg" else [k.collider(pid, A[0])]; tr = [("Airlock", HATCH, 0, (.9, 1.4, .8))] if pid == "lander_cabin" else ()
        f = os.path.join(d, pid + ".mu"); size = muwrite.build(f, pid, A, SCALE, k.org(pid), tf, colliders=cols, empties=em, hinges=hinges(pid), triggers=tr)
        if pid == "lander_nose": b = bytearray(open(f, "rb").read()); key = b"\x0bdockingNode"; i = b.index(key) + len(key) + 12; assert struct.unpack_from("<4f", b, i) == (0, 0, 0, 1); struct.pack_into("<4f", b, i, -.5 ** .5, 0, 0, .5 ** .5); open(f, "wb").write(b)      # +Z out of the nose
        k.LOOK[pid] = (cat, desc); t = k.config(pid, "@@", "Both", T, k.middle(pid, A[0]), []); t = t.split("\n", 1)[1].replace(f"StarshipV3/Parts/{pid}", f"StarshipMoon/Parts/{pid}").replace("Starship V3 @@", "Starship V3 " + title)
        open(os.path.join(d, pid + ".cfg"), "w", newline="\n").write("// Unofficial fan-made part. Written by starship-moon/src/makelander.py; edit the script, not this file.\n" + t); print(pid, size, "bytes,", len(A[3]), "triangles")
    os.makedirs(os.path.join(GD, "Patches")); open(os.path.join(GD, "Patches", "RealEarth.cfg"), "w", newline="\n").write(stats.earth_patch(NAME).replace("Written by stats.py", "Written by starship-moon/src/makelander.py"))
    dll = os.path.join(OUT, "plugin", "StarshipMoon.dll"); os.makedirs(os.path.join(GD, "Plugins"))
    if os.path.exists(dll): shutil.copy(dll, os.path.join(GD, "Plugins"))
    else: print("NO PLUGIN YET: run make_plugin.sh")
# ---------------------------------------------------------------- the ready-made rocket
def quat(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
def craft(title, world="kerbin"):
    text, _ = k.craft((9.8, STACK_H + .5, 9.8), title, "ship_payload"); swap = dict(ship_nose="lander_nose", ship_payload="lander_cabin", ship_tank="lander_tank", ship_engine="lander_engine", ship_leg="lander_leg")
    for a, b in swap.items(): text = text.replace(k.NAME[a] + "_", NAME[b] + "_")
    C = parse(text); drop = {k.NAME[p] for p in ("ship_flap_fl", "ship_flap_fr", "ship_flap_aft")}; gone = {get(v, "part") for a, v in C if a == "PART" and name_of(v) in drop}; C = [e for e in C if not (e[0] == "PART" and get(e[1], "part") in gone)]; ps = [v for a, v in C if a == "PART"]
    for v in ps: v[:] = [e for e in v if not (e[0] == "link" and e[1] in gone) and not (e[0] == "MODULE" and get(e[1], "name") == "ModuleCommand")]
    one = lambda p: next(v for v in ps if name_of(v) == NAME[p]); nose, cabin, tank, eng = map(one, ("lander_nose", "lander_cabin", "lander_tank", "lander_engine")); f = lambda v: ",".join(f"{x:.7g}" for x in v); base = vec(get(eng, "pos"))[1] - S_ENG_TOP      # height of the skirt's edge
    put(nose, "resPri", 0); at = lambda p: f((0, base + O[p][2], 0)); ring = [list(e) if not isinstance(e[1], list) else [e[0], [list(x) for x in e[1]]] for e in tank]; ru = f"{NAME['lander_ring']}_4294400000"; tu, cu, eu = get(tank, "part"), get(cabin, "part"), get(eng, "part")
    def node(p, n, to): z = k.NODES[p][n][0][2] - O[p][2]; d = k.NODES[p][n][1]; v = f"0|{z:.7g}|0"; return f"{n},{to}_{v}_0|{d}|0_{v}_0|{d}|0"
    def nodes(v, p, up, dn): keep = [e for e in v if e[0] != "attN"]; i = next(j for j, e in enumerate(v) if e[0] == "attN"); v[:] = keep[:i] + [["attN", node(p, "top", up)], ["attN", node(p, "bottom", dn)]] + keep[i:]
    for key, val in (("part", ru), ("persistentId", 712047000), ("pos", at("lander_ring"))): put(ring, key, val)
    ring[:] = [e for e in ring if e[0] != "link"]; i = next(j for j, e in enumerate(ring) if e[0] == "attN"); ring.insert(i, ["link", tu]); next(e for e in cabin if e == ["link", tu])[1] = ru
    put(tank, "pos", at("lander_tank")); nodes(ring, "lander_ring", cu, tu); nodes(tank, "lander_tank", ru, eu); nose_kid = cu; nodes(nose, "lander_nose", "Null_0", nose_kid)
    for e in cabin:
        if e[0] == "attN" and e[1].startswith("bottom,"): e[1] = e[1].replace(tu, ru)
    ps.append(ring); C.insert(next(j for j, e in enumerate(C) if e[1] is tank), ["PART", ring])
    for v, a in zip([v for v in ps if name_of(v) == NAME["lander_leg"]], LEGS): p = pol(R + .02, a, 0); assert abs(np.degrees(np.arctan2(vec(get(v, "pos"))[2], vec(get(v, "pos"))[0])) % 360 - a) < .01; put(v, "pos", f((p[0], base + LEG_Z, p[1])))
    # refueling socket on the back, the tanker thread's own part
    model = next(v for v in ps if name_of(v) == k.NAME["thruster"]); pu = f"{mp.NAME['port_drogue']}_4294500000"; b = [list(e) for e in model if e[0] not in ("link", "attN", "srfN") and not isinstance(e[1], list)]; q = (0, -1, 0, 0)
    for key, v in (("part", pu), ("persistentId", 712046000), ("pos", f((-R, base + mp.AFT_PORT_Z, 0))), ("rot", f(q)), ("attRot0", f(q))): put(b, key, v)
    v = f"{mp.OUT_F:g}|0|0"; b += [["attN", f"top,Null_0_{v}_1|0|0_{v}_1|0|0"], ["srfN", f"srfAttach,{eu},col0,0|0|0,1|0|0,0|0|0"], ["EVENTS", []], ["ACTIONS", []], ["PARTDATA", []], ["MODULE", [["name", "ModuleRefuelPort"], ["isEnabled", "True"], ["keep", "0"], ["push", "0.1"], ["real", "True"], ["stagingEnabled", "True"], ["EVENTS", []], ["ACTIONS", []], ["UPGRADESAPPLIED", []]]]]
    C.append(["PART", b]); ps.append(b); i = max(j for j, e in enumerate(eng) if e[0] in ("link", "sameVesselCollision", "modSize")); eng.insert(i + 1, ["link", pu])
    by = {get(v, "part"): v for v in ps}
    for v in ps:                                    # every child's place in its parent's frame, worked out again
        for e in v:
            if e[0] == "link": c = by[e[1]]; put(c, "attPos0", f(quat(vec(get(v, "rot"))).T @ (vec(get(c, "pos")) - vec(get(v, "pos")))))
    T = table(world); back = {v: p for p, v in k.NAME.items()}
    for v in ps:
        t = T[back[name_of(v)]]; r = [e[1] for e in v if e[0] == "RESOURCE"]
        if "prop" not in t: v[:] = [e for e in v if e[0] != "RESOURCE"]; continue
        for e, n in zip(r, stats.units(t["prop"])): put(e, "amount", n); put(e, "maxAmount", n)
        assert len(r) == 2, name_of(v)
    next(e for e in C if e[0] == "vesselType")[1] = "Lander"; next(e for e in C if e[0] == "persistentId")[1] = "712044009"; next(e for e in C if e[0] == "description")[1] = "Starship Moon lander on Super Heavy. Refuel it in orbit, then land. G lowers the legs, 1 switches to the landing engines. Unofficial and fan-made. Launch it straight from the launch pad's list."; return "\n".join(dump(C)) + "\n"
def build_crafts():
    for w, folder in (("kerbin", "crafts"), ("earth", "crafts-real-earth")): d = os.path.join(OUT, folder); shutil.rmtree(d, ignore_errors=True); os.makedirs(d); n = "Starship V3 Moon Lander" + " Earth" * (w == "earth"); open(os.path.join(d, n + ".craft"), "w", newline="\n").write(craft(n, w))
if __name__ == "__main__": build_parts(); build_crafts()
