"""Single source of truth: real Starship V3 dimensions, in-game scale and part list.

All lengths are REAL metres. The in-game size is applied once, at export.
Tags: P = published/press figure, E = estimated from photos (error +-0.1 to 0.8 m), D = our design.
Figures: https://github.com/spacecraft-models/starship/blob/main/dimensions.md (compiled 2026-10-03),
main figures cross-checked with https://en.wikipedia.org/wiki/SpaceX_Starship
"""
# ---- in-game size: change ONLY this line, then rerun build.py ----
GAME_DIAMETER = 9.0          # metres in KSP. Real size, chosen by the project owner 2026-12-31
# ------------------------------------------------------------------
DIAMETER = 9.0               # P
R = DIAMETER / 2
SCALE = GAME_DIAMETER / DIAMETER
SHIP_H = 52.1                # P
BOOSTER_H = 72.3             # P (nozzle exits to top of hot-staging truss)
STACK_H = SHIP_H + BOOSTER_H # P 124.4
RING = 1.83                  # P ring height
AFT_SPAN = 17.0              # P tip to tip across the aft flaps

# Ship joints (z = 0 at the skirt's bottom edge)
S_ENG_TOP = 7.3              # E top of the aft section
S_TANK_TOP = 32.9            # E top of the tanks, bottom of the payload bay
S_NOSE = 38.4                # E nosecone base
TILE_BARREL, TILE_NOSE, TILE_STEP = 105.0, 128.0, 39.5   # E degrees, degrees, z
HEX = 0.25                   # E tile width across flats
RVAC_R, RVAC_Z = 3.0, 0.15   # D within the bound (<= 3.2 m)
SSL_R, SSL_Z = 1.05, 0.30    # D

# Booster joints (z = 0 at the outer nozzle exits)
B_SKIRT, B_BAND_TOP = 2.75, 4.95   # E
B_TANK_TOP = 62.0            # D joint chosen below the grid fins
B_WALL_TOP = 69.3            # E top of tank wall, truss above
B_DOME_TOP = 71.2            # E
FIN_Z, FIN_DEPTH, FIN_W, FIN_L = 65.35, 0.5, 3.5, 3.9      # E
FIN_AZ = (0, 90, 270)        # P 90/90/180 spacing
ENG_RINGS = [                # count, radius E, exit z E, azimuths E
    (3, 1.1, -0.5, (0, 108, 252)),
    (10, 2.5, -0.2, tuple(18 + 36 * k for k in range(10))),
    (20, 4.4, 0.0, tuple(9 + 18 * k for k in range(20))),
]
CHINES = [(160, 36.8), (200, 36.8), (59, 28.8), (301, 28.8)]  # E azimuth, top z
CHINE_R = 5.85               # E outer face radius

# id, name, vehicle, number used on the full stack, basis
PARTS = [
    ("ship_nose",      "Nose cone",                        "Starship", 1, "V3"),
    ("ship_payload",   "Payload bay",                      "Starship", 1, "V3"),
    ("ship_cabin",     "Crew cabin (swaps with the payload bay)", "Starship", 0, "our design"),
    ("ship_tank",      "Main tank",                        "Starship", 1, "V3"),
    ("ship_engine",    "Engine section",                   "Starship", 1, "V3"),
    ("ship_flap_fl",   "Forward flap, left",               "Starship", 1, "V3"),
    ("ship_flap_fr",   "Forward flap, right",              "Starship", 1, "V3"),
    ("ship_flap_aft",  "Rear flap",                        "Starship", 2, "V3"),
    ("raptor_sl",      "Sea-level Raptor 3",               "Starship", 3, "V3"),
    ("raptor_vac",     "Vacuum Raptor 3",                  "Starship", 3, "V3"),
    ("ship_leg",       "Fold-out landing leg",             "Starship", 4, "our design"),
    ("boost_top",      "Top section with hot-staging truss", "Super Heavy", 1, "V3"),
    ("boost_tank",     "Main tank with chines",            "Super Heavy", 1, "V3"),
    ("boost_engine",   "Engine section",                   "Super Heavy", 1, "V3"),
    ("boost_cluster",  "33-Raptor cluster",                "Super Heavy", 1, "V3"),
    ("grid_fin",       "Grid fin",                         "Super Heavy", 3, "V3"),
    ("boost_leg",      "Fold-out landing leg",             "Super Heavy", 4, "our design"),
    ("thruster",       "Steering thruster",                "Both", 12, "our design"),
]
