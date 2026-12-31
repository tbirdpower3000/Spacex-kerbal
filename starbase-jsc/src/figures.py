"""Single source of truth for the Starbase and Johnson Space Center models. All lengths are REAL metres.
Tags: P = published figure, E = our estimate (no figure found), D = our design for KSP.
z = 0 is the concrete apron. x = east, y = north. The middle of the launch ring is x = y = 0.
"""
# --- launch tower (Pad 2 style, short arms) ---
FT = .3048
TOWER_H = 469 * FT      # P 469 ft tower, FAA filing 2021-ASW-4185-OE (Pad 1; Pad 2 as-built height not found)
ROD_H = 10 * FT         # P 10 ft lightning rod -> 146 m total, matches Guinness
TOWER_N = 9             # P nine steel sections
TOWER_W = 12.0          # E width of the square truss
TOWER_Y = 27.0          # E tower middle to ring middle
ARM_LEN = 27.0          # E Pad 2 arms, published only as "about 10 m shorter than Pad 1's"
ARM_Z = 96.0            # D parked height of the catch arms
HINGE = (6.9, 18.4)       # D hinge of each arm: x = + or - 6.9, y = 18.4, at height ARM_Z. The booster catch plugin relies on it
ARM_OPEN = 17.0         # D degrees each arm is swung open, so a rocket clears them
# --- launch mount ---
DECK_Z = 65 * FT        # P "approximately 65 feet high" in the FAA 2022 assessment (proposal, not as-built)
HOLE_R = 5.9            # E measured from aerial photos by the starship-blender project
CLAMPS = 20             # P
MOUNT_X, MOUNT_Y = 14.0, 12.9   # E half sizes; south deck edge measured from video as 12.9 m
REST_Z = DECK_Z - 2.4   # D hidden support the booster's nozzles stand on; the skirt ends 0.35 m above the deck
# --- flame trench ---
TRENCH_X, TRENCH_FLAT, TRENCH_HALF, TRENCH_D = 39.5, 19.0, 8.5, 5.5   # E, E, E, D (kept above KSP's terrain)
CREST = 6.7             # E deflector height above the trench floor
APRON = (-75, 75, -45, 60)      # D
PLINTH = 6.0            # D the apron stands this far above the levelled ground, so the trench fits
# --- tank farm --- all E
FARM = (-150.0, 14.0)
# --- second pad: same layout as the first ---
PAD2 = (-357.0, 63.0)   # P-derived: Launch Library's published positions, 25.9962 -97.154423 and 25.99677 -97.15799
PAD2_TURN = -10.0       # E degrees, clockwise positive: ring-to-tower line measured from NOAA aerial photos of January 2026 (points 350 deg, give or take 5)
# --- Johnson Space Center ---
FLOOR = 5.2             # E storey height of the operations wing
MOW = (52.0, 52.0, 3)   # E, E, P three storeys
ADMIN = (86.0, 17.0, 3) # E, E, P
SOUTH = (48.0, 40.0, 5) # E, E, P five storeys (30 South)
SATURN_L, S1_D, S4_D, CSM_D = 110.6, 10.06, 6.6, 3.9   # P Saturn V
# --- Mega Bay (scenery only, KSP's own assembly building stays the working one) --- all E
BAY = (45.0, 60.0, 97.0)
BAY_AT = (-180.0, 300.0, -4.0)     # D offset from the launch ring, clear of both pads (the real one is a few km inland)
SATURN_AT = (0.0, -140.0, 0.0)     # D offset from Mission Control
