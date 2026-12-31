"""Moon lander figures. Real metres, tonnes, kN, seconds.
P = published, R = read from renders or press descriptions of them, D = our design choice.
Sources
 [1] https://en.wikipedia.org/wiki/Starship_HLS                     height 52.3 m, 9 m wide, six Raptors, landing engines in the mid-body, takes over within 100 m of the ground, 100 t cargo
 [2] https://new.spacex.com/humanspaceflight/moon                   over 600 m3 of cabin, two airlocks, no flaps or heat shield
 [3] https://starshipdesk.com/hls/                                  lift about 115 ft (35 m) above the ground, airlock under the cabin, docking port on the nose
 [4] https://www.americaspace.com/2023/12/01/spacexs-new-design-for-lunar-starship-unveiled/   18 landing thrusters in six pods under the cabin, five solar arrays about 18 m long, one gap left for the lift, four legs flush at launch, black engine section (leaked renders, not confirmed)
"""
import os, sys
sys.path.insert(0, os.environ.get("STARSHIP_SRC") or os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "starship-mod", "src"))
from spec import *
L_TOP = 30.4                                       # D joint between the main tank and the landing engine ring
PODS, NOZ = (30, 90, 150, 210, 270, 330), 3        # P[4] six pods of three
ARRAYS = (60, 120, 180, 240, 300)                  # P[4] five, the gap is at 0 (the lift side)
ARR_L, ARR_W, ARR_Z = 18.0, 1.6, 31.9              # P[4] length; D width, hinge height
LEGS = (45, 135, 225, 315)                         # P[4] four
LEG_L, LEG_Z, LEG_DOWN = 7.4, 1.6, 36              # D leg length, hinge height, degrees below level when open
DOOR_Z = 33.1                                      # P[3] door sill, 35 m above the ground with the legs open
LIFT = (2.1, 2.3, 1.0)                             # D platform: reach, width, side wall height
CAP_Z = 50.55                                      # D the nose cap opens here; the docking port sits under it
THRUST, ISP_L = 100.0, (325, 200)                  # D per landing engine; no figure is published. Sized so 620 t weighs less than 60 % of the total on the Moon
CREW = 4                                           # P[1] 2 to 4
MASS = dict(kerbin=dict(nose=26, cabin=30, ring=14, tank=56, engine=19.5, leg=3.0), earth=dict(nose=14.5, cabin=22, ring=9, tank=30, engine=10.5, leg=2.0))      # D, same basis as starship-mod/src/stats.py
RING_SHARE = .08                                   # D share of the main tank's fuel held in the ring's part of the tank
