"""Writes the flyable F-104: 13 KSP parts, their settings and a ready-made plane.   python makeparts.py   ->  ../out/GameData/F104, ../out/crafts
P = published figure (f104_figures.json or the notes in README.md), E = our estimate, D = our choice for KSP."""
import os, sys, shutil, numpy as np
from math import cos, sin, radians, hypot
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path[:0] = [HERE, os.path.join(HERE, "..", "..", "starship-mod", "src")]
import dragcube, mutree; from mutree import node, quat; from kspparts import block, EC
OUT = os.path.join(HERE, "..", "out"); Z = np.load(os.path.join(HERE, "..", "shape", "f104.npz"))
W = lambda x, s, z: np.array((x, z, 8.3 - s), float)                       # hangar axes: x right, y up, z toward the nose (left-handed, as Unity)
cols = lambda *c: np.array(c, float).T
B = cols((1, 0, 0), (0, 0, 1), (0, -1, 0))                                  # how a part lies in a plane: its y to the nose, its z to the belly
D10 = radians(10); WINGL = cols((cos(D10), sin(D10), 0), (0, 0, 1), (sin(D10), -cos(D10), 0)); FIN = cols((0, -1, 0), (0, 0, 1), (-1, 0, 0))
flip = lambda R: np.diag((-1., 1, 1)) @ R @ np.diag((1., 1, -1))            # the same part turned over, for the right-hand side
ZW = lambda x: -.10 - (x - .95) * np.tan(D10); LE = lambda x: 8.00 + (x - .95) * np.tan(radians(26.5)); TE = lambda x: 11.25 - (x - .95) * .63 / 2.16
HW = lambda x: LE(x) + .70 * (TE(x) - LE(x)); HF = lambda z: (lambda le, te: le + .74 * (te - le))(11.8 + (z - .5) * np.tan(radians(43)), 15.2 + (z - .5) * .3 / 2.2)      # hinge lines: wing, fin
mid = lambda a, b: (np.array(a) + b) / 2
FL = [W(-x, HW(x), ZW(x)) for x in (.95, 2.0)]; AL = [W(-x, HW(x), ZW(x)) for x in (2.0, 3.0)]; RU = [W(0, HF(z), z) for z in (.75, 1.99)]
TANKZ = ZW(3.11); STAB = W(0, 14.75, 2.70)
#          own origin in the plane, how it lies
FRAME = dict(cockpit=(W(0, 6.5, 0), B), body=(W(0, 10, 0), B), tail=(W(0, 14.5, 0), B), engine=(W(0, 15.9, 0), B), wing=(W(-.95, 9.6, ZW(.95)), WINGL), flap=(mid(*FL), WINGL), aileron=(mid(*AL), WINGL), tank=(W(-3.11, 9.9, TANKZ), B),
    fin=(W(0, 13.6, .72), FIN), rudder=(mid(*RU), FIN), stabilator=(STAB, B), brakeL=(W(-.80, 11.75, -.05), cols((0, 1, 0), (0, 0, 1), (1, 0, 0))), brakeR=(W(.80, 11.75, -.05), cols((0, -1, 0), (0, 0, 1), (-1, 0, 0))))
HINGE = dict(flap=FL, aileron=AL, rudder=RU, stabilator=[STAB, STAB + (1, 0, 0)])
NAME = {k: "F104." + k for k in FRAME}
def local(pid, p): O, R = FRAME[pid]; return (np.asarray(p, float) - O) @ R
def mesh(pid): P, N, U, T = [Z[f"{pid}_{k}"] for k in "PNUT"]; w = P[:, [0, 2, 1]].astype(float); return w, N[:, [0, 2, 1]].astype(float), U, T[:, [0, 2, 1]]
def hull(P, n=46):
    """a simple solid shape round the points: at most 46 corners, so KSP's physics takes it"""
    from scipy.spatial import ConvexHull
    i = np.arange(n) + .5; ph = np.arccos(1 - 2 * i / n); th = np.pi * (1 + 5 ** .5) * i; d = np.c_[np.cos(th) * np.sin(ph), np.sin(th) * np.sin(ph), np.cos(ph)]; c = P.mean(0); s = np.maximum(np.ptp(P, 0), .03)
    V = P[np.unique(((P / s) @ d.T).argmax(0))]; V = np.where(np.ptp(P, 0) < .03, V + (V - c) * 0, V); h = ConvexHull(V, qhull_options="QJ"); T = h.simplices.copy(); m = V.mean(0)
    for t in T:
        if np.dot(np.cross(V[t[1]] - V[t[0]], V[t[2]] - V[t[0]]), V[t].mean(0) - m) < 0: t[1], t[2] = t[2], t[1]
    return V, T
def area(pid):      # flat area seen along the part's z, and its centre
    w, _, _, T = mesh(pid); q = local(pid, w)[T]; n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])[:, 2]; a = np.maximum(n, 0) / 2; return a.sum(), (q.mean(1) * a[:, None]).sum(0) / a.sum()
AREA = {k: area(k) for k in ("wing", "flap", "aileron", "fin", "rudder", "stabilator")}
WREF = 18.22; share = WREF / 2 / sum(AREA[k][0] for k in ("wing", "flap", "aileron"))       # P wing area, which counts the part inside the body
UNIT = 3.52                                                                                # KSP: m2 for one unit of lift
LIFT = {k: AREA[k][0] * share / UNIT for k in ("wing", "flap", "aileron")} | dict(fin=(AREA["fin"][0] + 1.0) / UNIT, rudder=AREA["rudder"][0] / UNIT, stabilator=4.48 / UNIT, brakeL=.38 / UNIT, brakeR=.38 / UNIT)      # P stabilator 4.48; fin includes the keel (about 1.0)
# tonnes. The dry parts and the wheels add up to the published 6.07 t empty; the tip tanks come on top.
MASS = dict(cockpit=1.30, body=.87, tail=.60, engine=1.65, wing=.30, flap=.04, aileron=.03, tank=.08, fin=.12, rudder=.03, stabilator=.15, brakeL=.03, brakeR=.03)      # E, engine about P 1.6 to 1.7
GEAR = dict(main=("GearSmall", .25), nose=("SmallGearBay", .045))          # KSP's own wheels
FUEL = dict(body=528, tank=100)                                             # units of 5 kg: P 2,641 kg inside, P/E 500 kg in each tip tank
# where each part's weight, drag and lift act, as stations
COM_S = dict(cockpit=4.9, body=9.1, tail=14.2, engine=12.9, tank=9.5); COP_S = dict(cockpit=5.0, body=10.0, tail=14.4, engine=16.0, tank=10.0)
BODYLIFT = dict(cockpit=.6, body=1, tail=1, engine=1, tank=.5)             # D: a needle nose lifts less than KSP's box rule says
def offs(pid):
    if pid in AREA: c = AREA[pid][1] * (1, 1, 0); return c, c, c
    if pid.startswith("brake"): c = np.array((0, -.5, 0)); return c, c, c
    f = lambda s: local(pid, W(FRAME[pid][0][0], s, FRAME[pid][0][1])); return f(COM_S[pid]), f(COP_S[pid]), f(COP_S[pid])
SLIM = .5                                                                   # D: KSP counts a body's sides as rough boxes; halved, the plane's drag comes nearer the published 0.0172 x 18.2 m2
def cube(pid):
    w, _, _, T = mesh(pid); q = local(pid, w)
    if pid == "body": T = T[~((abs(q[T][:, :, 1] - (10 - 7.5)) < 1e-3).all(1))]       # the engine faces deep in the intakes let the air through
    A = q[:, [0, 2, 1]]; _, c = dragcube.cube("Default", A[T], (0, 0, 0), cell=.03); c = [v * (SLIM if i in (0, 3, 12, 15) else 1) for i, v in enumerate(c)]; lo, hi = q[T].min((0, 1)), q[T].max((0, 1))
    f = lambda v: ",".join(f"{x:.4g}" for x in v); return "Default, " + ", ".join(f(c[i:i + 3]) for i in range(0, 18, 3)) + f", {f((lo + hi) / 2)}, {f(hi - lo)}", c
CUBES = {k: cube(k) for k in ("cockpit", "body", "tail", "engine", "tank")}
STACK = dict(cockpit=dict(bottom=(7.158, -1)), body=dict(top=(7.158, 1), bottom=(13.008, -1)), tail=dict(top=(13.008, 1), bottom=(15.9, -1)), engine=dict(top=(15.9, 1)))
AIM = cols((1, 0, 0), (0, 0, 1), (0, -1, 0)); AHEAD = cols((1, 0, 0), (0, 0, -1), (0, 1, 0))      # a point's z to the tail; z to the nose
HATCH = W(-.95, 5.75, .30); LADDER = W(-.92, 5.75, -.55); FACE = cols((0, 0, -1), (0, 1, 0), (1, 0, 0))
def model(pid):
    O, R = FRAME[pid]; w, n, U, T = mesh(pid); P, N = (w - O) @ R, n @ R; kids = []
    def solid(P): return node("col%d" % len(kids), col=hull(P))
    if pid in HINGE:
        a, b = HINGE[pid]; x = R.T @ (b - a); x /= np.linalg.norm(x); x = x * np.sign(x[0]); H = cols(x, np.cross((0, 0, 1), x), (0, 0, 1)); Q = P @ H
        return node(pid, kids=[node("hinge", M=H, kids=[node("ctrl", kids=[node("skin", mesh=(Q, N @ H, U, T)), node("col0", col=hull(Q))])])])
    if pid.startswith("brake"):
        H = cols((-1, 0, 0), (0, 0, 1), (0, 1, 0)); Q = P @ H; return node(pid, kids=[node("base", M=H, kids=[node("ctrl", kids=[node("skin", mesh=(Q, N @ H, U, T)), node("col0", col=hull(Q))])])])
    kids.append(node("skin", mesh=(P, N, U, T))); pts = P
    if pid == "cockpit": pts = P[P[:, 1] < 6.5 - 1.4]                                   # not the thin pitot tube
    if pid == "tail":
        keel = (w[:, 1] < -.70) & (w[:, 2] < 8.3 - 12.4); kids.append(solid(P[keel])); pts = P[~keel]
    kids.append(solid(pts)); pt = lambda nm, p, M: node(nm, pos=local(pid, p), M=M)
    if pid == "cockpit": kids += [node("airlock", pos=local(pid, HATCH), M=R.T @ FACE, tag="Airlock", layer=21, box=(.6, .8, .5)), node("ladder", pos=local(pid, LADDER), M=R.T @ FACE, tag="Ladder", layer=21, box=(.5, 1.9, .4))]
    if pid == "body": kids.append(pt("Intake", W(0, 6.7, .05), AHEAD))
    if pid == "engine": kids += [pt("thrustTransform", W(0, 16.45, 0), AIM), pt("smokePoint", W(0, 16.0, 0), AIM)]
    return node(pid, kids=kids)
# ---------------------------------------------------------------- engine: a J79
KN = dict(dry=42.7, wet=65.8); ISP = dict(dry=4286, wet=1832)                # P thrust at rest; fuel use 0.84 and 1.965 lb per lbf per hour, E from memory of J79 data, not checked in a source
VEL = dict(dry=[(0, 1, 0, 0), (.4, .93, 0, 0), (1, 1.05, .25, .25), (1.6, 1.1, 0, 0), (2.3, .3, -1.2, -1.2), (2.6, 0, 0, 0)], wet=[(0, 1, 0, 0), (.3, .98, 0, 0), (1, 1.45, .55, .55), (1.8, 1.75, 0, 0), (2.1, 1.35, -2, -2), (2.5, .5, -1.2, -1.2), (2.8, 0, 0, 0)])       # D shaped so the plane reaches its published speeds in KSP's air
ATM = dict(dry=[(0, 0, 1.07, .9), (.072, .085, 1.4, 1.4), (.17, .25, 1.35, 1.35), (.34, .47, 1.0, 1.0), (1, 1, .75, .75)], wet=[(0, 0, 2.0, 2.0), (.072, .14, 1.7, 1.7), (.17, .29, 1.35, 1.35), (.34, .50, 1.0, 1.0), (1, 1, .75, .75)])
keys = lambda K: [("key", " ".join(f"{v:g}" for v in k)) for k in K]
def jet(eid, k, air, on):
    return ("MODULE", [("name", "ModuleEnginesFX"), ("engineID", eid), ("thrustVectorTransformName", "thrustTransform"), ("exhaustDamage", False), ("ignitionThreshold", .1), ("minThrust", 0), ("maxThrust", KN[k]), ("heatProduction", 15 if k == "dry" else 60), ("useEngineResponseTime", True), ("engineAccelerationSpeed", .5 if k == "dry" else .8), ("engineDecelerationSpeed", .6), ("useVelocityCurve", False), ("flameoutEffectName", "flameout"), on, ("engageEffectName", "engage"), ("disengageEffectName", "disengage"), ("spoolEffectName", "running_" + k), ("engineSpoolIdle", .05), ("engineSpoolTime", 2.0), ("EngineType", "Turbine"), ("clampPropReceived", True),
        ("PROPELLANT", [("name", "IntakeAir"), ("ignoreForIsp", True), ("ratio", air)]), ("PROPELLANT", [("name", "LiquidFuel"), ("resourceFlowMode", "STAGE_STACK_FLOW_BALANCE"), ("ratio", 1), ("DrawGauge", True)]), ("atmosphereCurve", [("key", f"0 {ISP[k]} 0 0")]), ("atmChangeFlow", True), ("useVelCurve", True), ("useAtmCurve", True), ("flowMultCap", 1.3), ("machLimit", 2.3), ("machHeatMult", 8.0), ("velCurve", keys(VEL[k])), ("atmCurve", keys(ATM[k]))])
def sound(clip, vol, pit, loop="true"): return ("AUDIO", [("channel", "Ship"), ("clip", clip)] + [("volume", v) for v in vol] + [("pitch", v) for v in pit] + [("loop", loop)])
def smoke(top): return ("PREFAB_PARTICLE", [("prefabName", "fx_smokeTrail_light"), ("transformName", "smokePoint")] + [("emission", e) for e in ("0.0 0.0", "0.05 0.0", f"0.075 {top}", "1.0 1.25")] + [("speed", "0.0 0.25"), ("speed", "1.0 1.0"), ("localOffset", "0, 0, 1"), ("localRotation", "1, 0, 0, -90")])
FX = ("EFFECTS", [("running_dry", [smoke(.25), sound("sound_jet_low", ("0.0 0.0", "0.05 0.2", "1.0 0.4"), ("0.0 0.2", "0.05 0.4", "1.0 0.5"))]), ("power_dry", [sound("sound_jet_deep", ("0.0 0.0", "0.05 0.6", "1.0 1.3"), ("0.0 0.3", "1.0 0.6"))]), ("running_wet", [smoke(.5), sound("sound_jet_low", ("0.0 0.0", "0.05 0.2", "1.0 0.35"), ("0.0 0.2", "0.05 0.4", "1.0 0.6"))]),
    ("power_wet", [sound("sound_rocket_spurts", ("0.0 0.0", "0.1 0.4", "1.0 1.0"), ("0.0 0.5", "0.33 0.8", "1.0 1.5")), ("MODEL_MULTI_PARTICLE", [("modelName", "Squad/FX/afterburner_shock"), ("transformName", "smokePoint")] + [("emission", e) for e in ("0.0 0.0", "0.05 0.05", "0.33 0.1", "1.0 1.0")] + [("speed", e) for e in ("0.0 0.0", "0.05 0.05", "0.33 0.16", "1.0 1.0")] + [("energy", e) for e in ("0.0 1.5", "0.33 1.0", "1.0 1.0")])]),
    ("engage", [sound("sound_vent_medium", (1.0,), (2.0,), "false")]), ("disengage", [sound("sound_vent_soft", (1.0,), (2.0,), "false")]), ("flameout", [("PREFAB_PARTICLE", [("prefabName", "fx_exhaustSparks_flameout_2"), ("transformName", "smokePoint"), ("oneShot", "true")]), sound("sound_explosion_low", (1.0,), (2.0,), "false")])])
def ctrl(pid, rng, speed, **more): return ("MODULE", [("name", "ModuleControlSurface"), ("useInternalDragModel", True), ("dragCoeff", .5), ("deflectionLiftCoeff", round(LIFT[pid], 3)), ("ctrlSurfaceRange", rng), ("ctrlSurfaceArea", 1), ("actuatorSpeed", speed), ("transformName", "ctrl")] + list(more.items()))
wingm = lambda pid: ("MODULE", [("name", "ModuleLiftingSurface"), ("useInternalDragModel", True), ("deflectionLiftCoeff", round(LIFT[pid], 3)), ("dragAtMaxAoA", .3), ("dragAtMinAoA", 0.0)])
M = lambda n, *b: ("MODULE", [("name", n), *b])
def brake(pid): return [M("ModuleAeroSurface", ("useInternalDragModel", True), ("dragCoeff", .6), ("deflectionLiftCoeff", round(LIFT[pid], 3)), ("ctrlSurfaceRange", 60), ("ctrlRangeFactor", .2), ("ctrlSurfaceArea", 1), ("actuatorSpeed", 30), ("transformName", "ctrl"), ("defaultActionGroup", "Brakes"), ("liftingSurfaceCurve", "SpeedBrake"), ("ignorePitch", "true"), ("ignoreYaw", "true"), ("ignoreRoll", "true"), ("uncasedTemp", 1200), ("casedTemp", 2400)),
    M("ModuleF104Opens", ("hinge", "ctrl"), ("edge", "0,0,-1"), ("toward", "0,0,-1"))]                          # P 60 degrees
FLAPDEG = 15                                                                # P takeoff setting, as we remember it; the slider goes to the full 45
EXTRA = dict(
    cockpit=[("vesselType", "Plane"), ("CrewCapacity", 1), ("INTERNAL", [("name", "mk1CockpitInternal")]), M("ModuleCommand", ("minimumCrew", 1)), M("ModuleSAS", ("SASServiceLevel", 0)), ("RESOURCE", [("name", "ElectricCharge"), ("amount", 100), ("maxAmount", 100)]),
        M("ModuleScienceContainer", ("reviewActionName", "Review data"), ("storeActionName", "Store experiments"), ("evaOnlyStorage", True), ("storageRange", 1.3)), M("ModuleDataTransmitter", ("antennaType", "INTERNAL"), ("packetInterval", 1.0), ("packetSize", 2), ("packetResourceCost", 12.0), ("requiredResource", "ElectricCharge"), ("antennaPower", 5000), ("packetFloor", .1), ("packetCeiling", 5))],
    body=[M("ModuleResourceIntake", ("resourceName", "IntakeAir"), ("checkForOxygen", "true"), ("area", .025), ("intakeSpeed", 15), ("intakeTransformName", "Intake"), ("machCurve", keys([(0, 1, 0, 0), (1, 1, 0, 0), (2.2, .95, -.1, -.1), (4, .4, 0, 0)]))), ("RESOURCE", [("name", "IntakeAir"), ("amount", 5), ("maxAmount", 5)])],
    tail=[], engine=[FX, M("MultiModeEngine", ("primaryEngineID", "Dry"), ("primaryEngineModeDisplayName", "Without afterburner"), ("secondaryEngineID", "Wet"), ("secondaryEngineModeDisplayName", "Afterburner"), ("carryOverThrottle", True), ("autoSwitchAvailable", False)), jet("Dry", "dry", 40, ("powerEffectName", "power_dry")), jet("Wet", "wet", 12, ("runningEffectName", "power_wet")), M("ModuleAlternator", ("engineName", "Wet"), EC(3.0)), M("ModuleAlternator", ("engineName", "Dry"), EC(3.0))],
    wing=[wingm("wing")], fin=[wingm("fin")], flap=[ctrl("flap", 30, 12, ignorePitch=True, ignoreYaw=True, ignoreRoll=True, deployAngle=FLAPDEG), M("ModuleF104Opens", ("hinge", "ctrl"), ("edge", "0,-1,0"))], aileron=[ctrl("aileron", 15, 30, ignorePitch=True, ignoreYaw=True)],      # P 45 flap at most, 15 aileron, 20 rudder
    rudder=[ctrl("rudder", 20, 30, ignorePitch=True, ignoreRoll=True)], stabilator=[ctrl("stabilator", 12, 25, ignoreYaw=True, ignoreRoll=True)],                                                                                             # P stabilator 17 one way, 5 the other
    tank=[("resourcePriorityOffset", 10), ("fx_gasBurst_white", "0.0, 0.0, 0.2, 0.0, 0.0, 1.0, decouple"), ("sound_decoupler_fire", "decouple"), M("ModuleDecouple", ("ejectionForce", 15), ("explosiveNodeID", "srf"), ("stagingEnabled", False))], brakeL=brake("brakeL"), brakeR=brake("brakeR"))
LOOK = dict(cockpit=("Pods", "Cockpit and Nose", "One seat. The inside view is KSP's own."), body=("FuelTank", "Body and Intakes", "Holds the fuel. Air for the engine comes in at the sides."), tail=("Structural", "Tail Body", "Joins the body to the engine nozzle."), engine=("Engine", "J79 Engine", "A turbojet with an afterburner. The engine itself sits inside the tail; this is its nozzle."), wing=("Aero", "Wing", "Short, thin and drooping by 10 degrees."), flap=("Aero", "Flap", "Lower it for takeoff and landing."), aileron=("Aero", "Aileron", "Rolls the plane."), tank=("FuelTank", "Tip Tank", "Can be dropped in flight."), fin=("Aero", "Tail Fin", "Keeps the nose straight."), rudder=("Aero", "Rudder", "Turns the nose left and right."), stabilator=("Aero", "Stabilator", "The whole tailplane turns to raise or lower the nose."), brakeL=("Aero", "Left Air Brake", "Opens with the brakes."), brakeR=("Aero", "Right Air Brake", "Opens with the brakes."))
v3 = lambda p: ", ".join(f"{x:.4f}" for x in np.asarray(p, float) + 0.)
def config(pid):
    cat, title, desc = LOOK[pid]; com, cop, col = offs(pid); body = pid in CUBES; b = [("name", NAME[pid]), ("module", "Part"), ("author", "tbirdpower3000"), ("MODEL", [("model", "F104/Models/" + pid)]), ("scale", 1.0), ("rescaleFactor", 1.0)]
    for n, (s, d) in STACK.get(pid, {}).items(): b.append((f"node_stack_{n}", f"{v3(local(pid, W(0, s, 0)))}, 0.0, {d}.0, 0.0, 1"))
    if pid not in ("cockpit", "body", "tail", "engine"): b.append(("node_attach", "0.0, 0.0, 0.0, " + ("0.0, 0.0, 1.0, 1" if pid.startswith("brake") or pid == "stabilator" else "1.0, 0.0, 0.0, 1")))
    b += [("attachRules", "1,0,1,1,0" if pid in STACK else "0,1,0,1,1"), ("TechRequired", "start"), ("entryCost", 0), ("cost", round(MASS[pid] * 1200) + round(FUEL.get(pid, 0) * .8)), ("category", cat), ("subcategory", 0), ("title", "F-104 " + title), ("manufacturer", "Unofficial F-104 Parts"), ("description", desc + " Unofficial and fan-made."), ("mass", MASS[pid]), ("dragModelType", "default" if body else "none"), ("maximum_drag", .1 if body else .02), ("minimum_drag", .1 if body else .02), ("angularDrag", 2), ("crashTolerance", 20 if pid in ("cockpit", "body", "tail") else 12), ("breakingForce", 2000), ("breakingTorque", 2000), ("maxTemp", 1400 if pid != "engine" else 2000), ("skinMaxTemp", 2000), ("fuelCrossFeed", True), ("bulkheadProfiles", "size1, srf"), ("CoMOffset", v3(com)), ("CoPOffset", v3(cop)), ("CoLOffset", v3(col))]
    if body: b += [("bodyLiftMultiplier", BODYLIFT[pid]), ("DRAG_CUBE", [("cube", CUBES[pid][0])])]
    if pid in FUEL: b.append(("RESOURCE", [("name", "LiquidFuel"), ("amount", FUEL[pid]), ("maxAmount", FUEL[pid])]))
    return "// Unofficial fan-made part. Written by makeparts.py; edit the script, not this file.\n" + block("PART", b + EXTRA[pid], 0) + "\n"
# ---------------------------------------------------------------- the ready-made plane
GROUND = -1.55                                                              # D: height of the runway under the body's middle line
MAIN_S, NOSE_S, TRACK = 10.35, 5.75, .74                                    # wheels' own stations; D
BACK = cols((-1, 0, 0), (0, 1, 0), (0, 0, -1))
WHEEL = dict(gearL=("main", W(-TRACK, MAIN_S - .416, GROUND + 1.72), np.eye(3)), gearR=("main", W(TRACK, MAIN_S - .416, GROUND + 1.72), np.eye(3)), gearN=("nose", W(0, NOSE_S + .398, GROUND + 1.15), BACK))      # KSP's wheels hang 1.72 and 1.15 m below their mounts; the nose one is mounted back to front, as on KSP's own planes
def rows():
    """(key, part, parent, partner, position, how it lies)"""
    o = [("cockpit", "cockpit", None, None, *FRAME["cockpit"])] + [(k, k, p, None, *FRAME[k]) for k, p in (("body", "cockpit"), ("tail", "body"), ("engine", "tail"))]
    for k, p in (("wing", "body"), ("flap", "wing"), ("aileron", "wing"), ("tank", "wing")):
        O, R = FRAME[k]; o += [(k + "L", k, p if p == "body" else p + "L", k + "R", O, R), (k + "R", k, p if p == "body" else p + "R", k + "L", O * (-1, 1, 1), flip(R))]
    o += [(k, k, p, None, *FRAME[k]) for k, p in (("fin", "tail"), ("rudder", "fin"), ("stabilator", "fin"), ("brakeL", "body"), ("brakeR", "body"))]
    return o + [(k, GEAR[t][0], "cockpit" if t == "nose" else "body", dict(gearL="gearR", gearR="gearL").get(k), O, R) for k, (t, O, R) in WHEEL.items()]
GROUPS = dict(MultiModeEngine=("ModeAction", "Custom01"), ModuleControlSurface=("ActionToggle", "Custom02"), ModuleDecouple=("DecoupleAction", "Custom03"), ModuleWheelDeployment=("ActionToggle", "Gear"), ModuleWheelBrakes=("BrakeAction", "Brakes"))
STOCK = dict(GearSmall="Base Suspension Steering Brakes Deployment", SmallGearBay="Base Suspension Steering Brakes")
def modules(key, pid):
    names = [b[1][0][1] for b in EXTRA[pid] if b[0] == "MODULE"] if pid in EXTRA else ["ModuleWheel" + n for n in STOCK[pid].split()] + (["ModuleStatusLight", "ModuleWheelDeployment"] if pid == "SmallGearBay" else []); o = []
    for n in names:
        m = [("name", n), ("isEnabled", True)]; act = GROUPS.get(n)
        if n == "ModuleControlSurface": m += [("mirrorDeploy", key.endswith("R")), ("usesMirrorDeploy", True)] + [(k, dict(EXTRA[pid][0][1]).get(k, False)) for k in ("ignorePitch", "ignoreYaw", "ignoreRoll")] + [("deploy", False), ("deployInvert", False), ("partDeployInvert", False), ("authorityLimiter", 100)] + ([("deployAngle", FLAPDEG)] if pid == "flap" else []); act = act if pid == "flap" else None
        if n == "ModuleWheelSteering": m += [("steeringEnabled", pid == "SmallGearBay"), ("steeringInvert", False)]
        if n == "ModuleWheelDeployment": m += [("shieldedCanDeploy", False), ("stateString", ""), ("position", 1)]
        m += [("stagingEnabled", n != "ModuleDecouple"), ("EVENTS", []), ("ACTIONS", [(act[0], [("actionGroup", act[1])])] if act else []), ("UPGRADESAPPLIED", [])]; o.append(("MODULE", m))
    return o
def craft(name="F-104 Starfighter"):
    R_ = rows(); by = {r[0]: r for r in R_}; uid = {r[0]: f"{NAME.get(r[1], r[1])}_{4294500000 - 100 * i}" for i, r in enumerate(R_)}; f = lambda v: ",".join(f"{x + 0.:.7g}" for x in np.round(v, 7)); up = np.array((0, 6., 0)) - (0, GROUND, 0)
    o = [f"ship = {name}", "version = 1.12.4", "description = Unofficial and fan-made. Keys: 1 afterburner, 2 flaps, 3 drop the tip tanks, G wheels, B brakes and air brakes. Lift off at about 100 m/s. Come in with flaps down at about 100 m/s and touch down gently.", "type = SPH", "size = 6.7,4.4,16.6", "steamPublishedFileId = 0", "persistentId = 712104001", "rot = 0,0,0,0", "missionFlag = Squad/Flags/default", "vesselType = Plane", "OverrideDefault = False,False,False,False", "OverrideActionControl = 0,0,0,0", "OverrideAxisControl = 0,0,0,0", "OverrideGroupNames = ,,,"]
    for i, (k, pid, par, twin, O, R) in enumerate(R_):
        p = by.get(par); rel, turn = (p[5].T @ (O - p[4]), quat(p[5].T @ R)) if p else (O + up, quat(R)); st = pid == "engine"; gear = pid in STOCK
        b = [("part", uid[k]), ("partName", "Part"), ("persistentId", 712105000 + i), ("pos", f(O + up)), ("attPos", "0,0,0"), ("attPos0", f(rel)), ("rot", f(quat(R))), ("attRot", "0,0,0,1"), ("attRot0", f(turn)), ("mir", "1,1,1"), ("symMethod", "Mirror"), ("autostrutMode", "ForceHeaviest" if gear else "Grandparent" if p else "Off"), ("rigidAttachment", not gear), ("istg", 0), ("resPri", 10 if pid == "tank" else 0), ("dstg", 0), ("sidx", 0 if st else -1), ("sqor", 0 if st else -1), ("sepI", 0), ("attm", 0 if pid in STACK else 1), ("sameVesselCollision", False), ("modCost", 0), ("modMass", 0), ("modSize", "0,0,0")]
        b += [("link", uid[c[0]]) for c in R_ if c[2] == k] + ([("sym", uid[twin])] if twin else [])
        for n, (s, d) in STACK.get(pid, {}).items():
            to = uid[par] if n == "top" and par else next((uid[c[0]] for c in R_ if c[2] == k and c[1] in STACK), "Null_0"); v = "|".join(f"{x + 0.:.7g}" for x in np.round(local(pid, W(0, s, 0)), 6)); b.append(("attN", f"{n},{to}_{v}_0|{d}|0_{v}_0|{d}|0"))
        if pid not in STACK: nx = "0|0|1" if pid.startswith("brake") or pid == "stabilator" else "0|1|0" if gear else "1|0|0"; b.append(("srfN", f"srfAttach,{uid[par]},col0,0|0|0,{nx},0|0|0"))
        res = [("LiquidFuel", FUEL[pid])] if pid in FUEL else []; res += [("ElectricCharge", 100)] if pid == "cockpit" else []
        o.append(block("PART", b + [("EVENTS", []), ("ACTIONS", []), ("PARTDATA", [])] + modules(k, pid) + [("RESOURCE", [("name", n), ("amount", a), ("maxAmount", a), ("flowState", True), ("isTweakable", True), ("hideFlow", False), ("isVisible", True), ("flowMode", "Both")]) for n, a in res], 0))
    return "\n".join(o) + "\n"
def main():
    G = os.path.join(OUT, "GameData", "F104"); shutil.rmtree(os.path.join(OUT, "GameData"), ignore_errors=True)
    for d in ("Models", "Parts", "Plugins"): os.makedirs(os.path.join(G, d))
    for pid in FRAME: n = mutree.write(os.path.join(G, "Models", pid + ".mu"), model(pid), "f104_c"); open(os.path.join(G, "Parts", pid + ".cfg"), "w", newline="\n").write(config(pid)); print(pid, n, "bytes")
    shutil.copy(os.path.join(HERE, "..", "shape", "f104_c.png"), os.path.join(G, "Models")); shutil.copy(os.path.join(OUT, "plugin", "F104.dll"), os.path.join(G, "Plugins"))
    os.makedirs(os.path.join(OUT, "crafts"), exist_ok=True); open(os.path.join(OUT, "crafts", "F-104 Starfighter.craft"), "w", newline="\n").write(craft())
if __name__ == "__main__": main()
