"""The crew docking port on the side of the crew cabin, in real metres. Shared pieces are imported, never changed.
Published: SpaceX fits a standard Version 3 Starship with a docking assembly on its nose cone for Artemis III, and the Moon lander's port is on its nose
(NASA, IAC 2026, section 4.1.2: https://ntrs.nasa.gov/api/citations/20260008717/downloads/HLS%20IAC%202026%20FINAL.pdf). Ours sits lower, on the cabin, and slides out like the tanker's probe rods: place, travel and shape are our own design."""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
for d in ("starship-mod", "starship-refuel", "starship-moon"): sys.path.insert(1, os.path.join(HERE, "..", "..", d, "src"))
import shapes; from shapes import *; from parts import ogive
CREW_Z = 34.6                                     # height of the port's middle on the ship: the cabin's own floor, in place of one side window
CREW_AZ = 126                                     # bare steel, 54 degrees round from the refueling side, so a tanker and the lander fit at the same time
CREW_R = R                                        # the barrel's radius
IN_C, OUT_C = .3, 1.3                             # how far the port's face stands out: pulled in, as much as the refueling socket; slid out, ready to dock
TRAVEL = OUT_C - IN_C
def lay(q):
    """from standing up to lying on its side: +z becomes +x"""
    q.v = [(v[2], v[1], -v[0]) for v in map(tuple, q.v)]; return q
def port_crew():
    """the part that stays put: a collar on the hull. Origin on the hull, +x outward"""
    m = Mesh(); q = Mesh(); rev(q, [(.86, -.3), (.86, .08), (.8, .15), (.7, .15), (.7, -.12)], 48, ("steel_lt", "steel_lt", "steel", "dark"))
    for i in range(8): a = 22.5 + 45 * i; tube(q, [pol(.78, a, .1), pol(.78, a, .175)], .03, 8, "steel")                     # bolts
    m.join(lay(q)); y, z = .78, -.8                # a small target for lining up by hand
    def block(x0, x1, dy, dz, c): hexa(m, [(x0, y - dy, z - dz), (x1, y - dy, z - dz), (x1, y + dy, z - dz), (x0, y + dy, z - dz), (x0, y - dy, z + dz), (x1, y - dy, z + dz), (x1, y + dy, z + dz), (x0, y + dy, z + dz)], c)
    block(-.25, .2, .11, .11, "white"); block(.2, .21, .085, .013, "black"); block(.2, .21, .013, .085, "black"); return m
def tunnel():
    """the part that moves, drawn pulled in: a tube with bellows and the docking ring. It hides behind the hull's skin until it slides out."""
    q = Mesh(); back = IN_C - 1.24; rib = []
    for i in range(7): x = back + .1 + .12 * i; rib += [(.6, x), (.65, x + .06)]
    face = [(.6, IN_C - .28), (.67, IN_C - .24), (.67, IN_C - .1), (.61, IN_C), (.585, IN_C), (.585, IN_C - .16), (.4, IN_C - .16), (.38, IN_C - .22), (.001, IN_C - .22)]      # the step inside takes the lander's guide petals
    pr = [(.6, back)] + rib + face; rev(q, pr, 48, ("steel_lt",) * (len(rib) + 1) + ("steel", "steel", "steel", "steel_lt", "dark", "plate", "dark", "steel")); return lay(q)
paint = textures.make
