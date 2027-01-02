"""Starship V4's Moon lander and depot: every figure, and how V3's lander and depot scripts are set to it. Real metres, tonnes, kN, seconds.
E = our estimate, D = our own choice. Nobody has published a V4 lander or a V4 depot, or said which version the real ones will be (looked up 2027-01-01:
 https://en.wikipedia.org/wiki/Starship_HLS gives the lander 52.3 m and six Raptors, V3's size; for the depot no size is given at all). So both are ours: V3's lander and depot with V4's tanks and engines.
The V3 lander and depot are not touched. Shared with them, as they are: both noses, the lander's legs' drawing, its cabin and its landing engine ring.
V4 is set up first, then the lander's scripts are loaded on top, so import this before anything else of the lander's."""
import os, sys
import v4; from v4 import *
v4.setup(); stats.table = m.table                  # the lander's table builds on the one that knows the ports
sys.path.insert(0, os.path.join(ROOT, "starship-moon", "src"))
import makelander as L, moonshapes as ms, figures as fig
LEG = 1.25                                         # D the legs, a quarter larger: the ship is 18 m taller. It tips past 15 degrees, V3's lander past 17; larger legs gain little, since they also lift the ship
LEG_T = 1.5                                        # E leg weight against V3's: size squared, rounded down
STRETCH = (TANK_TOP - S_ENG_TOP) / (S_TANK_TOP - S_ENG_TOP)      # main tank's length against V3's
RING_TOP, TANK4 = L.S_TANK_TOP + UP, fig.L_TOP + UP              # the lander's ring sits at the top of the longer tank
GROUND = fig.LEG_Z + (ms.GROUND - fig.LEG_Z) * LEG               # height of the soles with the legs open, below the skirt
DROP = 60                                          # m of lift cable; the door is 55 m up
V3_MOON = {w: dict(t) for w, t in fig.MASS.items()}
def _more(w, part, t): return round(V3_MOON[w][part] * (1 + t / V3_MOON["earth"][part]), 2)      # t on the real Earth; on Kerbin in V3's own proportion
for _w in V3_MOON: fig.MASS[_w].update(tank=_more(_w, "tank", UP * BARREL["ship"]), engine=_more(_w, "engine", FRAME["ship"]), leg=round(V3_MOON[_w]["leg"] * LEG_T, 2))
L.RING_SHARE = .05                                 # the ring is V3's and holds what V3's holds
LANDER = ("lander_cabin", "lander_ring", "lander_tank", "lander_engine", "lander_leg"); DEPOT = ("depot_bay", "depot_tank", "depot_engine"); MINE = LANDER + DEPOT
m.INSUL = round(m.INSUL * STRETCH, 1)              # E blanket, by area
m.BOIL["depot_tank"] = (round(m.BOIL["depot_tank"][0] * STRETCH, 2), True)      # E t a day, by area from V3's .62 (orbital-refueling/refuel.py)
def setup():
    up = lambda q: tuple(np.add(q, (0, 0, UP)))
    for p in ("lander_nose", "lander_cabin", "lander_ring"):
        L.O[p] = up(L.O[p]); k.CENTRE[p] += UP
        if p != "lander_cabin": k.NODES[p] = {n: (up(q), d) for n, (q, d) in k.NODES[p].items()}      # the cabin's came from V4's own bay
    L.O["lander_tank"] = (0, 0, (S_ENG_TOP + TANK4) / 2); k.CENTRE["lander_tank"] = L.O["lander_tank"][2]; k.NODES["lander_tank"] = dict(top=((0, 0, TANK4), 1), bottom=((0, 0, S_ENG_TOP), -1)); k.RINGS["lander_tank"] = [(R, S_ENG_TOP), (R, TANK4)]
    textures.HULLS["lander_tank"] = (S_ENG_TOP, TANK4); textures.SIZE["lander_tank"] = (2048, 4096)
    for d, s in m.TWIN.items():
        if d.startswith("depot"):
            for t in (k.NODES, k.RINGS, k.CENTRE, parts.ORIGIN, textures.HULLS, textures.SIZE): t[d] = t[s]
    for p in MINE:
        n = name4(p); k.NAME[p] = n
        if p in DEPOT: m.NAME[p] = n
        else: L.NAME[p] = n
    say = lambda p, a, b: k.LOOK.__setitem__(p, (a, b))
    say("lander_cabin", "Pods", "Seats for %d Kerbals, two airlocks and a lift down to the ground, 55 m below. The inside view is KSP's own." % fig.CREW)
    say("lander_ring", "Engine", "The same 18 small engines and five solar arrays as on V3's lander, 18 m higher up. Press 1 to switch between them and the Raptors.")
    say("lander_tank", "FuelTank", "V4's longer tanks in white insulation. No heat shield: this ship never comes back into air.")
    say("lander_engine", "Structural", "Holds three sea-level and six vacuum Raptors and the landing legs. No flaps."); say("lander_leg", "Ground", "A quarter larger than V3's lander's, because the ship is taller. Press G.")
    for p, a, b in (("depot_bay", "FuelTank", "Holds 200 t. Sockets on one side for tankers, probe rods on the other for the ship being filled."), ("depot_tank", "FuelTank", "V4's longer tank with an insulation blanket, so little propellant boils away."), ("depot_engine", "Structural", "Holds nine Raptors, with room for a refueling port on both sides.")): m.PARTS[p] = (m.PARTS[p][0].replace("V3", "V4"), a, b)
def table(world): return stats.table(world)
def dry(world):
    """the lander's empty weight, as mission.py counts it, with V4's nine engines"""
    M, t = fig.MASS[world], stats.TUNE[world]; return sum(M[q] * (4 if q == "leg" else 1) for q in M) + 3 * t["sl"]["mass"] + VAC_N * t["vac"]["mass"] + .5 + 4 * .05
def depot_dry(world):
    T = m.table(world); t = stats.TUNE[world]; return sum(T[p]["mass"] for p in ("depot_nose", "depot_bay", "depot_tank", "depot_engine")) + 3 * t["sl"]["mass"] + VAC_N * t["vac"]["mass"] + 2 * .5 + 4 * .05
def tank_mesh():
    hull, race, rails = ms.hull, ms.raceways, ms.rails; q = hull(ms.Mesh(), S_ENG_TOP, TANK4, top="white", bot="steel_lt"); race(q, S_ENG_TOP, TANK4); rails(q, S_ENG_TOP, TANK4); return q.arrays()
