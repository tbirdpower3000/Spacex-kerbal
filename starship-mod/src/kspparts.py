"""Writes the flyable set: every part as a KSP part, the real-Earth patch and a ready-made craft file.
python kspparts.py  ->  out/KSP/GameData/StarshipV3
Every part is plain and fixed for now: flaps, grid fins and legs don't move yet."""
import shield, lights
import os, sys, json, shutil, numpy as np
from math import pi, cos, sin, radians
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import spec, parts, textures, muwrite, stats, dragcube; from spec import *; from build import png
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "out", "KSP", "GameData", "StarshipV3"); S = SCALE; H = BOOSTER_H; SIZE = max(1, round(GAME_DIAMETER / 1.25))
NAME = {p[0]: "StarshipV3." + "".join(w if i == 0 else w.capitalize() for i, w in enumerate(p[0].split("_"))) for p in PARTS}   # KSP doesn't allow "_" in craft files
pol = parts.pol; org = lambda p: np.array(parts.ORIGIN[p], float)
SL_TOP, VAC_TOP = 2.9, 4.1                       # where each Raptor bolts on, above its nozzle exit
SHIP_ENG = [("sl%d" % (k + 1), "raptor_sl", a, pol(SSL_R, a, SSL_Z)) for k, a in enumerate((0, 120, 240))] + [("vac%d" % (k + 1), "raptor_vac", a, pol(RVAC_R, a, RVAC_Z)) for k, a in enumerate((60, 180, 300))]
# stack nodes in the part's own real metres: name -> (xyz, up or down, size)
up, dn = 1, -1
NODES = dict(ship_nose=dict(bottom=((0, 0, S_NOSE), dn)), ship_payload=dict(top=((0, 0, S_NOSE), up), bottom=((0, 0, S_TANK_TOP), dn)), ship_cabin=dict(top=((0, 0, S_NOSE), up), bottom=((0, 0, S_TANK_TOP), dn)), ship_tank=dict(top=((0, 0, S_TANK_TOP), up), bottom=((0, 0, S_ENG_TOP), dn)),
    ship_engine=dict(top=((0, 0, S_ENG_TOP), up), bottom=((0, 0, 0), dn), **{n: (tuple(np.add(p, (0, 0, SL_TOP if e == "raptor_sl" else VAC_TOP))), dn) for n, e, _, p in SHIP_ENG}),
    raptor_sl=dict(top=((0, 0, SL_TOP), up)), raptor_vac=dict(top=((0, 0, VAC_TOP), up)), boost_top=dict(top=((0, 0, H), up), bottom=((0, 0, B_TANK_TOP), dn)), boost_tank=dict(top=((0, 0, B_TANK_TOP), up), bottom=((0, 0, B_BAND_TOP), dn)),
    boost_engine=dict(top=((0, 0, B_BAND_TOP), up), bottom=((0, 0, B_SKIRT), dn)), boost_cluster=dict(top=((0, 0, B_SKIRT), up)))
small = lambda p, n: 2 if p.startswith("raptor") or n[:2] in ("sl", "va") else SIZE
# simple solid shapes for collisions: (radius, z) rings; parts not listed get a box
RINGS = dict(ship_cabin=[(R, S_TANK_TOP), (R, S_NOSE)], ship_nose=[(parts.ogive(z), z) for z in (S_NOSE, 42, 45.5, 48.5, 50.6)] + [(.35, SHIP_H)], ship_payload=[(R, S_TANK_TOP), (R, S_NOSE)], ship_tank=[(R, S_ENG_TOP), (R, S_TANK_TOP)], ship_engine=[(R, 0), (R, S_ENG_TOP)],
    raptor_sl=[(.65, 0), (.3, 1.4), (.3, SL_TOP)], raptor_vac=[(1.2, 0), (.35, 2.9), (.3, VAC_TOP)], boost_top=[(R, B_TANK_TOP), (R, H)], boost_tank=[(R, B_BAND_TOP), (R, B_TANK_TOP)], boost_engine=[(R, B_SKIRT), (R, B_BAND_TOP)], boost_cluster=[(R, -.5), (R, B_SKIRT)])
CENTRE = dict(ship_nose=43.8, ship_payload=35.6, ship_cabin=35.6, ship_tank=20.1, ship_engine=3.6, raptor_sl=1.6, raptor_vac=2.6, boost_top=66.5, boost_tank=33.5, boost_engine=3.8, boost_cluster=1.4)   # centre of mass and drag, height
FOLD = 70
FIN_HINGE = .4                                   # D grid fin hinge line, metres outside the hull
def middle(pid, P):
    c = np.array((0, 0, CENTRE[pid])) if pid in CENTRE else (P.min(0) + P.max(0)) / 2; return ((c - org(pid)) * S)[[0, 2, 1]]
def cubes(pid, P, I):
    if pid in ("ship_tank", "thruster"): return [dragcube.cube("Default", P[I], org(pid), S)[0]]        # KSP still remembers the 5 m test tank
    if pid == "grid_fin":        # out, and hinged up flat against the hull by the autopilot plugin
        up = dragcube.spin(P, np.array((R + FIN_HINGE, 0, FIN_Z)), np.array((0, 1, 0)), -90); assert up[:, 2].max() < B_WALL_TOP and up[:, 0].min() > R - .6; return [dragcube.cube(n, Q[I], org(pid), S)[0] for n, Q in (("Open", P), ("Folded", up))]
    if pid not in parts.SPLIT: return []
    F, M = [getattr(parts, "SPLIT")[pid](w).arrays() for w in ("fixed", "moving")]; piv, ax = [np.array(v, float) for v in parts.HINGE[pid]]; o = []
    for name, a in (("Out", 0), ("In", FOLD)):
        best = min((dragcube.spin(M[0], piv, ax, s * a) for s in (1, -1)), key=lambda Q: Q[:, 0].mean())      # folds to leeward, -x
        o.append(dragcube.cube(name, np.concatenate([F[0][F[3]], best[M[3]]]), org(pid), S)[0])
    return o
def collider(pid, P):
    if pid in RINGS:
        rg = RINGS[pid]; K = 24 if len(rg) < 4 else 16
        V = np.array([(r * cos(2 * pi * i / K), r * sin(2 * pi * i / K), z) for r, z in rg for i in range(K)]); t = (len(rg) - 1) * K
        F = [q for j in range(0, t, K) for i in range(K) for q in ((j + i, j + (i + 1) % K, j + K + (i + 1) % K), (j + i, j + K + (i + 1) % K, j + K + i))] + [(0, i + 1, i) for i in range(1, K - 1)] + [(t, t + i, t + i + 1) for i in range(1, K - 1)]
    else:
        a, b = P.min(0), P.max(0); V = np.array([(x, y, z) for z in (a[2], b[2]) for x, y in ((a[0], a[1]), (b[0], a[1]), (b[0], b[1]), (a[0], b[1]))])
        F = [(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7)] + [q for i in range(4) for q in ((i, (i + 1) % 4, 4 + (i + 1) % 4), (i, 4 + (i + 1) % 4, 4 + i))]
    v = V[np.array(F)]; n = np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]); assert ((v.mean(1) - V.mean(0)) * n).sum(1).min() > 0 and len(F) < 256, pid
    return V, F
def empties(pid):
    if pid == "raptor_sl": return [("gimbal", (0, 0, 0), True, ("thrustTransform",)), ("smokePoint", (0, 0, 0))]      # the thrust must hang from the swivel, or the engine doesn't steer (gimbalcheck.py)
    if pid == "raptor_vac": return [("thrustTransform", (0, 0, 0), True), ("smokePoint", (0, 0, 0))]
    if pid == "boost_cluster":     # centre 13 steer; "thrustMid" marks those 13, "thrustCenter" the 3 used for landing
        o = [("smokePoint", (0, 0, 0))]
        for k, (_, r, z, azs) in enumerate(ENG_RINGS):
            for a in azs: o += [("gimbal", pol(r, a, z), True, ("thrustTransform", "thrustMid", "thrustCenter") if k == 0 else ("thrustTransform", "thrustMid"))] if k < 2 else [("thrustTransform", pol(r, a, z), True)]
        return o
    if pid == "thruster": return [("RCSthruster", tuple(np.array((.17, 0, 0)) + np.array(d) * .57), tuple(float(x) for x in d)) for d in parts.JETS]
    return []
HATCH = pol(R + .45, 180, 34.5)                  # just outside the cabin door; Kerbals come out here, facing the hull
TRIGGERS = dict(ship_cabin=[("Airlock", HATCH, 0, (.6, .9, .5)), ("Ladder", HATCH, 0, (.6, 1.8, .5))])
SEATS = 16
# ---------------------------------------------------------------- configs
def block(name, body, t=1):
    """dict/list -> KSP config text"""
    p = "\t" * t; o = [p + name, p + "{"]
    for k, v in body:
        if isinstance(v, list): o.append(block(k, v, t + 1))
        else: o.append(f"{p}\t{k} = {v}")
    return "\n".join(o + [p + "}"])
EC = lambda rate: ("RESOURCE", [("name", "ElectricCharge"), ("rate", rate)])
def curve(isp): return ("atmosphereCurve", [("key", f"0 {isp[0]}"), ("key", f"1 {isp[1]}"), ("key", "12 0.001")])
def thrust(world, kind):
    e = stats.TUNE[world][kind]; return e["isp"], (e["vac"] if kind == "vac" else e["sl"] * e["isp"][0] / e["isp"][1])
def engine(eid, fx, tf, n, kind):
    isp, f = thrust("kerbin", kind)
    return ("MODULE", [("name", "ModuleEnginesFX"), ("engineID", eid), ("runningEffectName", fx), ("thrustVectorTransformName", tf), ("exhaustDamage", False), ("ignitionThreshold", .1), ("minThrust", 0), ("maxThrust", round(f * n, 1)), ("heatProduction", 60), ("fxOffset", "0, 0, 0"), ("EngineType", "LiquidFuel"),
        ("PROPELLANT", [("name", "LiquidFuel"), ("ratio", .9), ("DrawGauge", True)]), ("PROPELLANT", [("name", "Oxidizer"), ("ratio", 1.1)]), curve(isp)])
def effects(runs):
    """runs: (effect name, transform, smoke). The flame and sounds are KSP's own."""
    o = []
    for fx, tf, smoke in runs:
        b = [("AUDIO", [("channel", "Ship"), ("clip", "sound_rocket_spurts"), ("volume", "0.0 0.0"), ("volume", "1.0 1.0"), ("pitch", "0.0 0.2"), ("pitch", "1.0 1.0"), ("loop", "true")])]
        if smoke: b.append(("PREFAB_PARTICLE", [("prefabName", smoke), ("transformName", "smokePoint"), ("emission", "0.0 0.0"), ("emission", "0.05 0.0"), ("emission", "0.075 0.25"), ("emission", "1.0 1.25"), ("speed", "0.0 0.25"), ("speed", "1.0 1.0"), ("localOffset", "0, 0, 0")]))
        b.append(("MODEL_MULTI_PARTICLE", [("modelName", "Squad/FX/ks25_Exhaust"), ("transformName", tf), ("emission", "0.0 0.0"), ("emission", "0.05 0.0"), ("emission", "0.075 0.25"), ("emission", "1.0 1.25"), ("speed", "0.0 0.5"), ("speed", "1.0 1.2"), ("localPosition", "0, 0, -0.08")])); o.append((fx, b))
    o.append(("engage", [("AUDIO", [("channel", "Ship"), ("clip", "sound_vent_soft"), ("volume", 1.0), ("pitch", 2.0), ("loop", "false")])]))
    o.append(("flameout", [("PREFAB_PARTICLE", [("prefabName", "fx_exhaustSparks_flameout_2"), ("transformName", "smokePoint"), ("oneShot", "true")]), ("AUDIO", [("channel", "Ship"), ("clip", "sound_explosion_low"), ("volume", 1.0), ("pitch", 2.0), ("loop", "false")])]))
    return ("EFFECTS", o)
gimbal = lambda deg: ("MODULE", [("name", "ModuleGimbal"), ("gimbalTransformName", "gimbal"), ("gimbalRange", deg), ("gimbalResponseSpeed", 8), ("useGimbalResponseSpeed", "true")])
surf = lambda tf, d: ("MODULE", [("name", "ModuleSurfaceFX"), ("thrustProviderModuleIndex", 0), ("fxMax", 1), ("maxDistance", d), ("falloff", 1.5), ("thrustTransformName", tf)])
alt = lambda r: ("MODULE", [("name", "ModuleAlternator"), EC(r)])
BELLY = ("CONTROLPOINT", [("name", "belly"), ("displayName", "Heat shield down"), ("orientation", "0,90,0")])     # makes S pull the nose away from the heat shield, as on a plane
def flap(pid):
    x, y, z = np.array((cos(radians(OUTWARD[pid])), 0, sin(radians(OUTWARD[pid])))); return [("MODULE", [("name", "ModuleStarshipFlap"), ("hingeName", "hinge"), ("outward", f"{x:.4f}, 0, {z:.4f}"), ("maxFold", FOLD), ("speed", 45), ("area", 51 if pid == "ship_flap_aft" else 13.5)])]
MID13 = engine("Mid13", "running_mid", "thrustMid", 13, "sl"); MID13[1].insert(1, ("stagingEnabled", False))      # only the autopilot lights this set (autopilot/Autopilot.cs)
PIN_Z = 63.8                                     # E height of the catch pins, just under the grid fins
OUTWARD = {"ship_flap_aft": 90, "ship_flap_fl": 98, "ship_flap_fr": -98}     # which way side-mounted parts reach out; the rest reach along +x
RCS_KN, RCS_ISP = 12, 280                         # D: thrust of each nozzle and its efficiency, in both worlds
def rcs():
    fx = ("EFFECTS", [("running", [("AUDIO", [("channel", "Ship"), ("clip", "sound_rocket_mini"), ("volume", "0.0 0.0"), ("volume", "0.02 0.1"), ("volume", "0.5 0.2"), ("volume", "1.0 0.3"), ("pitch", "0.0 0.6"), ("pitch", "1.0 1.0"), ("loop", "true")]),
        ("MODEL_MULTI_PARTICLE", [("modelName", "Squad/FX/Monoprop_big"), ("transformName", "RCSthruster"), ("emission", "0.0 0.0"), ("emission", "0.1 0.0"), ("emission", "1.0 1.0"), ("speed", "0.0 0.8"), ("speed", "1.0 1.0"), ("localRotation", "-90, 0, 0")])])])
    prop = lambda n, r: ("PROPELLANT", [("name", n), ("ratio", r), ("resourceFlowMode", "STAGE_PRIORITY_FLOW")])      # vessel-wide, so the booster's top ones can reach its tank
    return [("PhysicsSignificance", 1), ("fuelCrossFeed", True), fx, ("MODULE", [("name", "ModuleRCSFX"), ("stagingEnabled", False), ("thrusterTransformName", "RCSthruster"), ("thrusterPower", RCS_KN), ("resourceFlowMode", "STAGE_PRIORITY_FLOW"), ("runningEffectName", "running"), prop("LiquidFuel", .9), prop("Oxidizer", 1.1), curve((RCS_ISP, 120))])]
EXTRA = dict(
    thruster=rcs(),
    grid_fin=[("MODULE", [("name", "ModuleGridFin"), ("force", 11.6), ("maxAngle", 22), ("hinge", FIN_HINGE * S)])],
    ship_flap_aft=flap("ship_flap_aft"), ship_flap_fl=flap("ship_flap_fl"), ship_flap_fr=flap("ship_flap_fr"),
    ship_cabin=[("CrewCapacity", SEATS), ("vesselType", "Ship"), ("INTERNAL", [("name", "MK3_CrewCab_Int")]), ("MODULE", [("name", "ModuleCommand"), ("minimumCrew", 1), BELLY]), ("MODULE", [("name", "ModuleScienceContainer"), ("reviewActionName", "Review data"), ("storeActionName", "Store experiments"), ("evaOnlyStorage", True), ("storageRange", 2.0)])],
    ship_nose=[("vesselType", "Ship"), ("resourcePriorityOffset", -10), ("MODULE", [("name", "ModuleCommand"), ("minimumCrew", 0), EC(.08), BELLY]), ("RESOURCE", [("name", "ElectricCharge"), ("amount", 4000), ("maxAmount", 4000)]),
        ("MODULE", [("name", "ModuleReactionWheel"), ("PitchTorque", 2000), ("YawTorque", 2000), ("RollTorque", 900), EC(2)]), ("MODULE", [("name", "ModuleSAS"), ("SASServiceLevel", 3)]),
        ("MODULE", [("name", "ModuleDataTransmitter"), ("antennaType", "INTERNAL"), ("packetInterval", 1.0), ("packetSize", 2), ("packetResourceCost", 12.0), ("requiredResource", "ElectricCharge"), ("antennaPower", 5000), ("packetFloor", .1), ("packetCeiling", 5)]),
        ("MODULE", [("name", "ModuleGenerator"), ("isAlwaysActive", True), ("OUTPUT_RESOURCE", [("name", "ElectricCharge"), ("rate", 6)])])],   # stands in for solar panels; keeps the ship steerable on long coasts
    raptor_sl=[effects([("running", "thrustTransform", "fx_smokeTrail_light")]), engine("SL", "running", "thrustTransform", 1, "sl"), gimbal(15), alt(3), surf("thrustTransform", 75)],
    raptor_vac=[effects([("running", "thrustTransform", None)]), engine("Vac", "running", "thrustTransform", 1, "vac"), alt(3), surf("thrustTransform", 75)],
    boost_top=[("fuelCrossFeed", False), ("stageOffset", 1), ("childStageOffset", 1), ("fx_gasBurst_white", "0.0, %.3f, 0.0, 0.0, 1.0, 0.0, decouple" % ((H - B_TANK_TOP) * S)), ("sound_decoupler_fire", "decouple"), ("MODULE", [("name", "ModuleDecouple"), ("ejectionForce", 1000), ("isOmniDecoupler", "false"), ("explosiveNodeID", "top")]),
        # the booster's own flight computer; the wheels stand in for its gas thrusters
        ("vesselType", "Probe"), ("MODULE", [("name", "ModuleCommand"), ("minimumCrew", 0), EC(.05)]), ("RESOURCE", [("name", "ElectricCharge"), ("amount", 2000), ("maxAmount", 2000)]), ("MODULE", [("name", "ModuleReactionWheel"), ("PitchTorque", 1500), ("YawTorque", 1500), ("RollTorque", 1000), EC(2)]),
        ("MODULE", [("name", "ModuleGenerator"), ("isAlwaysActive", True), ("OUTPUT_RESOURCE", [("name", "ElectricCharge"), ("rate", 8)])]), ("MODULE", [("name", "ModuleBoosterReturn"), ("pinHeight", round((PIN_Z - B_TANK_TOP) * S, 3)), ("engineArm", round((B_TANK_TOP - .3) * S, 3))])],
    boost_cluster=[effects([("running_all", "thrustTransform", "fx_smokeTrail_veryLarge"), ("running_mid", "thrustMid", "fx_smokeTrail_veryLarge"), ("running_center", "thrustCenter", "fx_smokeTrail_light")]),
        ("MODULE", [("name", "MultiModeEngine"), ("primaryEngineID", "All33"), ("primaryEngineModeDisplayName", "All 33 engines"), ("secondaryEngineID", "Center3"), ("secondaryEngineModeDisplayName", "3 center engines (landing)")]),
        engine("All33", "running_all", "thrustTransform", 33, "sl"), engine("Center3", "running_center", "thrustCenter", 3, "sl"), MID13, gimbal(8), alt(30)])
HOLD_Z = 42.0                                    # E height above the ship's foot where the catch arms take it: just under the forward flaps, whose lowest edge is at 42.4
LAST = dict(ship_engine=[("MODULE", [("name", "ModuleShipCatch"), ("pinHeight", round((HOLD_Z - S_ENG_TOP) * S, 3))])])      # after everything else, so ships already flying keep their saved settings in order
LOOK = dict(thruster=("Control", "Turns and slides Starship and Super Heavy in space. Press R to switch RCS on. Burns the main tanks' own fuel."), ship_cabin=("Pods", "Seats for 16 Kerbals. Goes where the payload bay goes. The inside view is KSP's own."), ship_nose=("Pods", "Flight computer, batteries, steady power, reaction wheels and a small landing-fuel tank for Starship."), ship_payload=("Structural", "Payload bay. The door doesn't open yet."), ship_tank=("FuelTank", "Starship's main tanks."), ship_engine=("Structural", "Holds three sea-level and three vacuum Raptors."),
    ship_flap_fl=("Aero", "Folds to steer Starship while it falls belly first."), ship_flap_fr=("Aero", "Folds to steer Starship while it falls belly first."), ship_flap_aft=("Aero", "Folds to steer Starship while it falls belly first."), raptor_sl=("Engine", "Steers up to 15 degrees."), raptor_vac=("Engine", "Efficient in space, weak near the ground."), ship_leg=("Ground", "Our own design. Doesn't unfold yet."),
    boost_top=("Coupling", "Lets go of Starship at staging, then flies Super Heavy home to be caught by the tower."), boost_tank=("FuelTank", "Super Heavy's main tanks."), boost_engine=("Structural", "Joins the tank to the engines."), boost_cluster=("Engine", "All 33 engines in one part. Switch to the 3 center engines for landing."), grid_fin=("Aero", "Steers Super Heavy while it falls tail first. Can be folded by hand."), boost_leg=("Ground", "Our own design. Doesn't unfold yet."))
def node_text(pid):
    o = []
    for n, (p, d) in NODES.get(pid, {}).items(): x, y, z = (np.array(p) - org(pid)) * S; o.append((f"node_stack_{n}", f"{x:.4f}, {z:.4f}, {y:.4f}, 0.0, {d}.0, 0.0, {small(pid, n)}"))
    if pid in NODES: o.append(("node_attach", f"0.0, 0.0, {-R * S:.4f}, 0.0, 0.0, 1.0")) if not pid.startswith("raptor") else None; o.append(("attachRules", "1,0,1,1,0"))
    else: a = radians(OUTWARD.get(pid, 0)); o += [("node_attach", f"0.0, 0.0, 0.0, {cos(a):.4f}, 0.0, {sin(a):.4f}"), ("attachRules", "0,1,0,0,1")]
    return o
def config(pid, title, veh, T, com, dc):
    cat, desc = LOOK[pid]; t = T[pid]
    b = [("name", NAME[pid]), ("module", "Part"), ("author", "tbirdpower3000"), ("MODEL", [("model", f"StarshipV3/Parts/{pid}/{pid}")]), ("scale", 1.0), ("rescaleFactor", 1.0)] + node_text(pid)
    b += [("TechRequired", "start"), ("entryCost", 0), ("cost", round(sum(stats.units(t["prop"])) * .9) if "prop" in t else round(t["mass"] * 400)), ("category", cat), ("subcategory", 0), ("title", f"{veh.replace('Both', 'Starship')} V3 {title}"), ("manufacturer", "Unofficial Starship V3 Parts"), ("description", desc + " Unofficial and fan-made."), ("mass", round(t["mass"] - shield.less(pid), 3)),
        ("dragModelType", "default"), ("maximum_drag", .2), ("minimum_drag", .2), ("angularDrag", 2), ("crashTolerance", 20), ("breakingForce", 200000), ("breakingTorque", 200000), ("maxTemp", 2400), ("bulkheadProfiles", f"size{SIZE}, srf")] + [(n, "%.3f, %.3f, %.3f" % tuple(com)) for n in ("CoMOffset", "CoPOffset", "CoLOffset")] + ([("DRAG_CUBE", [("cube", c) for c in dc])] if dc else [])
    if "prop" in t: b += [("RESOURCE", [("name", n), ("amount", a), ("maxAmount", a)]) for n, a in zip(("LiquidFuel", "Oxidizer"), stats.units(t["prop"]))]
    return "// Unofficial fan-made part. Written by kspparts.py; edit the script, not this file.\n" + block("PART", b + EXTRA.get(pid, []) + shield.modules(pid) + LAST.get(pid, []) + lights.module(pid), 0) + "\n"
def earth_engines():
    o = []
    for pid, eid, n, kind in (("raptor_sl", "SL", 1, "sl"), ("raptor_vac", "Vac", 1, "vac"), ("boost_cluster", "All33", 33, "sl"), ("boost_cluster", "Mid13", 13, "sl"), ("boost_cluster", "Center3", 3, "sl")):
        isp, f = thrust("earth", kind); o.append(f"@PART[{NAME[pid]}]:NEEDS[RealSolarSystem]\n" + "{\n" + block(f"@MODULE[ModuleEnginesFX]:HAS[#engineID[{eid}]]", [("@maxThrust", round(f * n, 1))]).replace("\n\t}", "\n\t\t!atmosphereCurve {}\n" + block(*curve(isp), 2) + "\n\t}") + "\n}")
    return "\n".join(o) + "\n"
# ---------------------------------------------------------------- the ready-made rocket
def craft(sizes, name="Starship V3", bay="ship_payload", joints="Grandparent"):
    """Child order matters: the nose is the root and each part hangs from the one above. y is height above the lowest nozzle."""
    y0 = .5 * S + 2; rows = []   # (key, pid, parent key, our node, parent's node, azimuth turn, real position in stack axes, stage)
    add = lambda key, pid, par, a, b, rot, pos, ship, st=None, flip=False: rows.append(dict(flip=flip, key=key, pid=pid, par=par, a=a, b=b, rot=rot, pos=np.array(pos, float), ship=ship, st=st))
    at = lambda pid, h=0: org(pid) + (0, 0, h)
    chain = [("ship_nose", True), (bay, True), ("ship_tank", True), ("ship_engine", True), ("boost_top", False), ("boost_tank", False), ("boost_engine", False), ("boost_cluster", False)]
    for i, (p, sh) in enumerate(chain): add(p, p, chain[i - 1][0] if i else None, "top", "bottom", 0, at(p, H if sh else 0), sh, {"boost_top": 0, "boost_cluster": 1}.get(p))
    for n, e, a, p in SHIP_ENG: add(n, e, "ship_engine", "top", n, a, np.array(p) + (0, 0, H) + org(e), True, 0)
    turn = lambda p, a: np.array([p[0] * cos(radians(a)) - p[1] * sin(radians(a)), p[0] * sin(radians(a)) + p[1] * cos(radians(a)), p[2]])
    for p in ("ship_flap_fl", "ship_flap_fr"): add(p, p, "ship_nose", None, None, 0, at(p, H), True)
    for a in (0, 180): add(f"aft{a}", "ship_flap_aft", "ship_engine", None, None, a, turn(at("ship_flap_aft", H), a), True)
    for a in (45, 135, 225, 315): add(f"sleg{a}", "ship_leg", "ship_engine", None, None, a, pol(R + .03, a, H + parts.SHIP_LEG_Z), True)
    for a in FIN_AZ: add(f"fin{a}", "grid_fin", "boost_top", None, None, a, turn(at("grid_fin"), a), False)
    for a in (0, 90, 180, 270): add(f"bleg{a}", "boost_leg", "boost_tank", None, None, a, pol(R + .16, a, parts.BOOST_LEG_Z), False)
    for ship, (azs, zs), par in ((True, parts.SHIP_RCS, ("ship_engine", bay)), (False, parts.BOOST_RCS, ("boost_tank", "boost_top"))):
        for z, p in zip(zs, par):
            for a in azs: add(f"rcs{int(ship)}{z:.0f}{a}", "thruster", p, None, None, a, pol(R, a, z + H * ship), ship, None, a in parts.RCS_FLIP)
    uid = {r["key"]: f"{NAME[r['pid']]}_{4294600000 - 100 * i}" for i, r in enumerate(rows)}; by = {r["key"]: r for r in rows}; f = lambda *v: ",".join(f"{x:.7g}" for x in v)
    U = lambda p: (p[0] * S, p[2] * S, p[1] * S); world = lambda r: np.array(U(r["pos"])) + (0, y0, 0); q = lambda r: (cos(radians(r["rot"]) / 2), 0, -sin(radians(-r["rot"]) / 2), 0) if r["flip"] else (0, sin(radians(-r["rot"]) / 2), 0, cos(radians(r["rot"]) / 2)); err = 0
    o = [f"ship = {name}", "version = 1.12.4", "description = Starship and Super Heavy at real size. Unofficial and fan-made. Launch it straight from the launch pad's list.", "type = VAB", f"size = {f(*sizes)}", "steamPublishedFileId = 0", "persistentId = %d" % (712044001 + (bay != "ship_payload")), "rot = 0,0,0,0", "missionFlag = Squad/Flags/default", "vesselType = Ship",
        "OverrideDefault = False,False,False,False", "OverrideActionControl = 0,0,0,0", "OverrideAxisControl = 0,0,0,0", "OverrideGroupNames = ,,,"]
    order = {0: 0, 1: 0}
    for i, r in enumerate(rows):
        w = world(r); w0 = w - world(rows[0]) if i else w; pr = by.get(r["par"])
        if pr is not None:   # child position in its parent's frame
            d = w - world(pr); a = radians(-pr["rot"]); rel = (d[0] * cos(a) - d[2] * sin(a), d[1], d[0] * sin(a) + d[2] * cos(a))
        else: rel = w
        st = r["st"]; sidx = -1 if st is None else order[st]
        if st is not None: order[st] += 1
        inv = st if st is not None else (-1 if r["ship"] else 0); sep = -1 if r["ship"] else 0
        b = [("part", uid[r["key"]]), ("partName", "Part"), ("persistentId", 712045000 + i), ("pos", f(*w)), ("attPos", "0,0,0"), ("attPos0", f(*rel)), ("rot", f(*q(r))), ("attRot", "0,0,0,1"), ("attRot0", f(*q(r))), ("mir", "1,1,1"), ("symMethod", "Radial"), ("autostrutMode", "Off" if r["pid"] == "thruster" else joints), ("rigidAttachment", r["pid"] != "thruster"), ("istg", inv), ("resPri", -10 if r["pid"] == "ship_nose" else 0), ("dstg", max(0, sep)), ("sidx", sidx), ("sqor", -1 if st is None else st), ("sepI", sep), ("attm", 0 if r["a"] or i == 0 else 1), ("sameVesselCollision", False), ("modCost", 0), ("modMass", 0), ("modSize", "0,0,0")]
        b += [("link", uid[c["key"]]) for c in rows if c["par"] == r["key"]]
        for n, (p, d) in NODES.get(r["pid"], {}).items():
            loc = U(np.array(p) - org(r["pid"])); to = uid[r["par"]] if r["par"] and n == r["a"] else next((uid[c["key"]] for c in rows if c["par"] == r["key"] and c["b"] == n), "Null_0"); v = "|".join(f"{x:.7g}" for x in loc); b.append(("attN", f"{n},{to}_{v}_0|{d}|0_{v}_0|{d}|0"))
        if r["a"] and pr is not None:    # the two nodes must meet
            pa = r["pos"] + turn(np.array(NODES[r["pid"]][r["a"]][0]) - org(r["pid"]), r["rot"]); pb = pr["pos"] + np.array(NODES[pr["pid"]][r["b"]][0]) - org(pr["pid"]); err = max(err, np.abs(pa - pb).max())
        if not r["a"] and pr is not None: a = radians(OUTWARD.get(r["pid"], 0)); b.append(("srfN", f"srfAttach,{uid[r['par']]},col0,0|0|0,{cos(a):.6g}|0|{sin(a):.6g},0|0|0"))
        mod = [("MODULE", [("name", "ModuleCommand"), ("isEnabled", True), ("activeControlPointName", "belly"), ("stagingEnabled", True), ("EVENTS", []), ("ACTIONS", []), ("UPGRADESAPPLIED", [])])] if r["pid"] in ("ship_nose", "ship_cabin") else []
        o.append(block("PART", b + [("EVENTS", []), ("ACTIONS", []), ("PARTDATA", [])] + mod + ([("RESOURCE", [("name", n), ("amount", a), ("maxAmount", a), ("flowState", True), ("isTweakable", True), ("hideFlow", False), ("isVisible", True), ("flowMode", "Both")]) for n, a in zip(("LiquidFuel", "Oxidizer"), stats.units(stats.table("kerbin")[r["pid"]]["prop"]))] if "prop" in stats.table("kerbin")[r["pid"]] else []), 0))
    assert err < 1e-6, err; return "\n".join(o) + "\n", rows
def main():
    T = stats.table("kerbin"); shutil.rmtree(OUT, ignore_errors=True); made = [p for p in PARTS if p[0] in LOOK]; rep = {}
    for pid, title, veh, *_ in made:
        d = os.path.join(OUT, "Parts", pid); os.makedirs(d); A = getattr(parts, pid)().arrays(); c, n = textures.make(pid); tf = [pid + "_c"] + ([pid + "_NRM"] if n is not None else [])
        for t, a in zip(tf, (c, n)): png(os.path.join(d, t + ".png"), a)
        hg = []; fixed, cols = A, [collider(pid, A[0])]
        if pid in parts.SPLIT: fixed, mv = [parts.SPLIT[pid](w).arrays() for w in ("fixed", "moving")]; cols = [collider(pid, fixed[0])]; hg = [("hinge", *parts.HINGE[pid], mv, [collider(pid, mv[0])])]
        rep[pid] = muwrite.build(os.path.join(d, pid + ".mu"), pid, fixed, S, org(pid), tf, hinges=hg, colliders=cols, empties=empties(pid), triggers=TRIGGERS.get(pid, ()))
        open(os.path.join(d, pid + ".cfg"), "w", newline="\n").write(config(pid, title.split(" (")[0], veh, T, middle(pid, A[0]), cubes(pid, A[0], A[3]))); print(pid, rep[pid], "bytes")
    os.makedirs(os.path.join(OUT, "Patches")); open(os.path.join(OUT, "Patches", "RealEarth.cfg"), "w", newline="\n").write(stats.earth_patch({p[0]: NAME[p[0]] for p in made}) + earth_engines() + shield.earth({p[0]: NAME[p[0]] for p in made}))
    os.makedirs(os.path.join(OUT, "Ships", "VAB"))
    for name, bay in (("Starship V3", "ship_payload"), ("Starship V3 Crewed", "ship_cabin")):
        txt, rows = craft((AFT_SPAN * S, (STACK_H + .5) * S, AFT_SPAN * S), name, bay); open(os.path.join(OUT, "Ships", "VAB", name + ".craft"), "w", newline="\n").write(txt)
    os.makedirs(os.path.join(OUT, "Plugins")); [shutil.copy(os.path.join(OUT, "..", "..", "..", "plugin", d), os.path.join(OUT, "Plugins")) for d in ("StarshipV3.dll", "StarshipAutopilot.dll")]      # built by make_plugin.sh
    m = sum(T[r["pid"]]["mass"] + T[r["pid"]].get("prop", 0) for r in rows); print("craft:", len(rows), "parts,", round(m), "t without payload"); assert abs(m + 100 - stats.check("kerbin")["liftoff_mass"]) < 2
if __name__ == "__main__": main()
