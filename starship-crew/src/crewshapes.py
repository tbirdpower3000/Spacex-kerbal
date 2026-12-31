"""The crew docking port on the side of Starship's nose cone, in real metres. Shared pieces are imported, never changed.
Published: SpaceX fits a standard Version 3 Starship with a docking assembly on its nose cone for Artemis III, and the Moon lander's port is on its nose
(NASA, IAC 2026, section 4.1.2: https://ntrs.nasa.gov/api/citations/20260008717/downloads/HLS%20IAC%202026%20FINAL.pdf). Where on the cone, and the shape, are our own design."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
for d in ("starship-mod", "starship-refuel", "starship-moon"): sys.path.insert(1, os.path.join(HERE, "..", "..", d, "src"))
import shapes; from shapes import *; from parts import ogive
CREW_Z = 40.4                                     # height of the port's middle on the ship: above the cabin, below the forward flaps
CREW_AZ = 180                                     # the bare steel side, over the hatch
CREW_R = ogive(CREW_Z)                            # the nose cone's radius there
OUT_C = .55                                       # how far the port's face stands out
def port_crew():
    """origin on the hull, +x outward"""
    m = Mesh(); q = Mesh()                        # drawn standing up, then laid on its side
    rev(q, [(1.12, -.35), (1.12, .1), (.98, .2), (.72, .26), (.66, .3), (.66, OUT_C - .12), (.61, OUT_C), (.585, OUT_C), (.585, OUT_C - .16), (.4, OUT_C - .16), (.38, OUT_C - .22), (.001, OUT_C - .22)], 48, ("steel_lt", "steel_lt", "steel_lt", "steel", "steel", "steel", "steel_lt", "dark", "plate", "dark", "steel"))      # the step inside takes the lander's guide petals
    for i in range(8): a = 22.5 + 45 * i; tube(q, [pol(.99, a, .15), pol(.99, a, .235)], .04, 8, "steel")                     # bolts
    q.v = [(v[2], v[1], -v[0]) for v in map(tuple, q.v)]
    m.join(q); y = .86                            # a small target for lining up by hand
    hexa(m, [(.1, y - .13, -.98), (.3, y - .13, -.98), (.3, y + .13, -.98), (.1, y + .13, -.98), (.1, y - .13, -.72), (.3, y - .13, -.72), (.3, y + .13, -.72), (.1, y + .13, -.72)], "white")
    hexa(m, [(.3, y - .1, -.865), (.31, y - .1, -.865), (.31, y + .1, -.865), (.3, y + .1, -.865), (.3, y - .1, -.835), (.31, y - .1, -.835), (.31, y + .1, -.835), (.3, y + .1, -.835)], "black"); hexa(m, [(.3, y - .015, -.95), (.31, y - .015, -.95), (.31, y + .015, -.95), (.3, y + .015, -.95), (.3, y - .015, -.75), (.31, y - .015, -.75), (.31, y + .015, -.75), (.3, y + .015, -.75)], "black")
    return m
paint = textures.make
