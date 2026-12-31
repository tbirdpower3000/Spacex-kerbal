"""Starship V4: every figure, and how V3's shared scripts are set to it. Real metres, tonnes, kN, seconds.
P = published or said in public, E = our estimate, D = our own choice. V4 has not flown: every P here is a plan and can change.
V3's parts are not touched. V4 is V3's nose, bay, flaps and fins with longer tanks, nine engines on the ship and stronger engines.
Sources, read 2026-12-31
 [1] Elon Musk, 2026-11-16, quoted at https://universemagazine.com/en/higher-and-more-powerful-elon-musk-announced-a-new-version-of-starship/
     ship "~70m long", ">60% more propellant load", nine engines with three more vacuum ones
 [2] https://en.wikipedia.org/wiki/SpaceX_Starship  planned Block 4: booster 81 m and 4,050 t, thrust 10,000 tf (booster) and 2,700 tf (ship), 200 t to orbit; ship fuel "around 2500" t
 [3] https://en.wikipedia.org/wiki/SpaceX_Raptor  Musk, October 2026: Raptor 4 gives 300 tf at sea level at about Raptor 3's mass
 [4] https://theaceofspace.substack.com/p/starship-v4-the-upper-stage-alone  full stack "probably closer to 150m"
 [5] https://aeronaut.media/news-en/space-news-en/en-musk-revealed-starship-v4-specs/  Musk: a V4 tanker could deliver more than 200 t of propellant
The older plan of August 2025 had a 61 m ship, 2,300 t of fuel and a 142 m stack; the newer one [1][4] is used."""
import os, sys, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, "..", ".."); sys.path[:0] = [os.path.join(ROOT, d, "src") for d in ("starship-mod", "starship-refuel")]
import stats, shield, parts, textures, kspparts as k, makeparts as m
from spec import *
SHIP_4, BOOST_4 = 70.0, 81.0                      # P [1], P [2]; together 151 m
UP, BUP = SHIP_4 - SHIP_H, BOOST_4 - BOOSTER_H    # all of the extra length goes into the tanks: it holds the extra fuel (check.py)
TANK_TOP, B_TOP = S_TANK_TOP + UP, B_TANK_TOP + BUP
VAC_N, VAC_R, SL_R = 6, 3.2, .95                  # P [1]; D, so the nine nozzles clear each other
GIMBAL = 10                                       # D degrees: at more, a sea-level nozzle would touch a vacuum one (V3 has 15)
TF = 9.80665
BARREL = dict(ship=1.15, booster=1.1)             # E t for each extra metre: 4 mm of steel is .89 t, the rest stiffeners and (ship) tiles
FRAME = dict(ship=3.0, booster=5.0)               # E t of stronger engine frame, for a fifth more push on the booster and three more engines on the ship
CARGO = 200.0                                     # P [2] payload; the tanker's section holds this much propellant
V3 = {w: dict(t) for w, t in stats.TUNE.items()}; _v3 = stats.table; OLD = {w: _v3(w) for w in V3}
NEW = dict(
    earth=dict(boost_prop=4050, ship_prop=2560,   # P [2], P [1]: 1.6 times V3's 1,600 t
               sl=dict(V3["earth"]["sl"], sl=300 * TF), vac=dict(V3["earth"]["vac"], vac=300 * TF),     # P [3]; E a ninth of the ship's 2,700 tf [2]. Efficiency and mass: V3's, nothing newer is published
               ship_reserve=52, boost_reserve=390, payload=200),                                        # E V3's landing fuel, by weight
    kerbin=dict(boost_prop=1650, ship_prop=720,   # D the same growth as on the real Earth
                sl=dict(V3["kerbin"]["sl"], sl=1560), vac=dict(V3["kerbin"]["vac"], vac=1800), ship_reserve=66, boost_reserve=165, payload=200))
BACK = dict(kerbin=465, earth=560)                # E t of fuel the booster keeps for its way home: V3's, by empty weight
def grown(world):
    """V4's empty masses: V3's part by part, plus the longer tanks and stronger frames, in V3's own Kerbin to Earth proportion"""
    o, e = OLD[world], OLD["earth"]; add = lambda p, t: round(o[p]["mass"] * (1 + t / e[p]["mass"]), 3)
    return dict(ship_tank=add("ship_tank", UP * BARREL["ship"]), ship_engine=add("ship_engine", FRAME["ship"]), boost_tank=add("boost_tank", BUP * BARREL["booster"]), boost_engine=o["boost_engine"]["mass"],
        boost_cluster=round(33 * NEW[world]["sl"]["mass"] + FRAME["booster"] * (o["boost_engine"]["mass"] / e["boost_engine"]["mass"]), 3))
def table(world):
    T = {p: dict(v) for p, v in OLD[world].items()}; t = stats.TUNE[world]
    for p, v in grown(world).items(): T[p]["mass"] = v
    T["ship_tank"]["prop"] = t["ship_prop"] - t["header"]; T["boost_tank"]["prop"] = t["boost_prop"]; T["raptor_sl"]["mass"] = t["sl"]["mass"]; T["raptor_vac"]["mass"] = t["vac"]["mass"]; return T
def dry(world):
    T = table(world); t = stats.TUNE[world]; return (sum(n * T[p]["mass"] for p, (n, _) in stats.SHIP.items()) + 3 * t["sl"]["mass"] + VAC_N * t["vac"]["mass"], sum(n * T[p]["mass"] for p, (n, _) in stats.BOOST.items()) + T["boost_cluster"]["mass"])
MINE = ("ship_tank", "ship_engine", "raptor_sl", "raptor_vac", "boost_top", "boost_tank", "boost_cluster")      # V4's own parts; everything else on the rocket is V3's
MESHED = ("ship_tank", "boost_tank")              # the only new shapes; the others show V3's model
ORIGIN3 = dict(parts.ORIGIN)
m.CARGO = CARGO; TANKER3 = m.hull_config("ship_tanker", k.middle("ship_tanker", m.sh.ship_tanker().arrays()[0]))   # before anything moves: a section's own frame doesn't change
def name4(p): return "StarshipV4." + "".join(w if i == 0 else w.capitalize() for i, w in enumerate(p.split("_")))
def setup():
    for w in NEW: stats.TUNE[w] = dict(V3[w], **NEW[w], ship_dry=None, boost_dry=None)
    stats.table = table; m._table = table; m.KEEP.update({w: stats.TUNE[w]["ship_reserve"] - stats.TUNE[w]["header"] for w in NEW})
    up = lambda p, d: tuple(np.add(p, (0, 0, d)))
    high = ("ship_nose", "ship_payload", "ship_cabin", "ship_tanker", "ship_flap_fl", "ship_flap_fr")
    for p in high + ("boost_top", "grid_fin"):
        d = UP if p in high else BUP; parts.ORIGIN[p] = up(ORIGIN3[p], d)
        if p in k.NODES: k.NODES[p] = {n: (up(q, d), s) for n, (q, s) in k.NODES[p].items()}
        if p in k.CENTRE: k.CENTRE[p] += d
    for p, lo, hi in (("ship_tank", S_ENG_TOP, TANK_TOP), ("boost_tank", B_BAND_TOP, B_TOP)):
        parts.ORIGIN[p] = (0, 0, (lo + hi) / 2); k.NODES[p] = dict(top=((0, 0, hi), 1), bottom=((0, 0, lo), -1)); k.RINGS[p] = [(R, lo), (R, hi)]; k.CENTRE[p] = (lo + hi) / 2; textures.HULLS[p] = (lo, hi)
    textures.SIZE["ship_tank"] = (2048, 4096)
    parts.SHIP_RCS = (parts.SHIP_RCS[0], (parts.SHIP_RCS[1][0], parts.SHIP_RCS[1][1] + UP)); parts.BOOST_RCS = (parts.BOOST_RCS[0], (parts.BOOST_RCS[1][0], parts.BOOST_RCS[1][1] + BUP))
    k.H = BOOST_4; pol = parts.pol
    k.SHIP_ENG = [(f"sl{i + 1}", "raptor_sl", a, pol(SL_R, a, SSL_Z)) for i, a in enumerate((0, 120, 240))] + [(f"vac{i + 1}", "raptor_vac", a, pol(VAC_R, a, RVAC_Z)) for i, a in enumerate(range(30, 390, 60))]
    k.NODES["ship_engine"] = dict(top=((0, 0, S_ENG_TOP), 1), bottom=((0, 0, 0), -1), **{n: (tuple(np.add(q, (0, 0, k.SL_TOP if e == "raptor_sl" else k.VAC_TOP))), -1) for n, e, _, q in k.SHIP_ENG})
    k.NAME.update({p: name4(p) for p in MINE + ("ship_tanker",)}); m.NAME["ship_tanker"] = name4("ship_tanker")
    f = lambda b, key, v: b.__setitem__(next(i for i, e in enumerate(b) if e[0] == key), (key, v))
    ret = next(b for a, b in k.EXTRA["boost_top"] if a == "MODULE" and b[0][1] == "ModuleBoosterReturn"); f(ret, "engineArm", round((B_TOP - .3) * SCALE, 3))
    f(k.LAST["ship_engine"][0][1], "pinHeight", round((k.HOLD_Z + UP - S_ENG_TOP) * SCALE, 3))
    smoke = lambda pid, runs, *mods: k.EXTRA.__setitem__(pid, [k.effects(runs), *mods])
    smoke("raptor_sl", [("running", "thrustTransform", "fx_smokeTrail_light")], k.engine("SL", "running", "thrustTransform", 1, "sl"), k.gimbal(GIMBAL), k.alt(3), k.surf("thrustTransform", 75))
    smoke("raptor_vac", [("running", "thrustTransform", None)], k.engine("Vac", "running", "thrustTransform", 1, "vac"), k.alt(3), k.surf("thrustTransform", 75))
    mid = k.engine("Mid13", "running_mid", "thrustMid", 13, "sl"); mid[1].insert(1, ("stagingEnabled", False)); c = k.EXTRA["boost_cluster"]
    k.EXTRA["boost_cluster"] = [c[0], c[1], k.engine("All33", "running_all", "thrustTransform", 33, "sl"), k.engine("Center3", "running_center", "thrustCenter", 3, "sl"), mid, k.gimbal(8), k.alt(30)]
    shield.RING_Z["ship_tank"] = (S_ENG_TOP, TANK_TOP); shield.BACKUP["ship_tank"] = round(shield.BACKUP["ship_tank"] * (TANK_TOP - S_ENG_TOP) / (S_TANK_TOP - S_ENG_TOP), -1)
    say = lambda p, t: k.LOOK.__setitem__(p, (k.LOOK[p][0], t))
    say("ship_tank", "Starship V4's main tanks, 17.9 m longer than V3's."); say("ship_engine", "Holds three sea-level and six vacuum Raptors."); say("raptor_sl", "A fifth stronger than Raptor 3. Steers up to 10 degrees, so it clears the six vacuum engines."); say("raptor_vac", "Six of these on a V4. Efficient in space, weak near the ground.")
    say("boost_top", "V4's: lets go of Starship at staging, then flies Super Heavy home to be caught by the tower."); say("boost_tank", "Super Heavy V4's main tanks, 8.7 m longer than V3's.")
def mesh(pid):
    """the longer tanks, drawn by V3's own shapes with the joint moved up"""
    was = parts.S_TANK_TOP, parts.B_TANK_TOP; parts.S_TANK_TOP, parts.B_TANK_TOP = TANK_TOP, B_TOP
    try: return getattr(parts, pid)().arrays()
    finally: parts.S_TANK_TOP, parts.B_TANK_TOP = was
def paint(pid):
    """V3's paint, with the heat tiles' nose rules kept off the longer tank"""
    was, step = textures.hexes, textures.TILE_STEP
    def low(s, z): i, j, e, x, h = was(s, z); return i, j, e, x, np.minimum(h, 50.5)
    textures.hexes, textures.TILE_STEP = low, 99
    try: return textures.make(pid)
    finally: textures.hexes, textures.TILE_STEP = was, step
