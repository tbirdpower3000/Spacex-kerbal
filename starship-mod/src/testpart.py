"""Makes the first in-game test: the ship's main tank as one KSP part.  python testpart.py  ->  out/test/GameData/StarshipV3"""
import os, sys, numpy as np
from math import pi, cos, sin
sys.path.insert(0, os.path.dirname(__file__)); import spec, parts, textures, muwrite, stats; from build import png
pid = "ship_tank"; S = spec.SCALE; o = np.array(parts.ORIGIN[pid], float); A = parts.ship_tank().arrays(); c, n = textures.make(pid)
d = os.path.join(os.path.dirname(__file__), "..", "out", "test", "GameData", "StarshipV3", "Parts", pid); os.makedirs(d, exist_ok=True)
png(os.path.join(d, pid + "_c.png"), c); png(os.path.join(d, pid + "_NRM.png"), n)
K = 24; z0, z1 = spec.S_ENG_TOP, spec.S_TANK_TOP      # simple convex collider: a 24-sided cylinder
P = np.array([(spec.R * cos(2 * pi * i / K), spec.R * sin(2 * pi * i / K), z) for z in (z0, z1) for i in range(K)])
F = [t for i in range(K) for t in ((i, (i + 1) % K, K + (i + 1) % K), (i, K + (i + 1) % K, K + i))] + [(0, i + 1, i) for i in range(1, K - 1)] + [(K, K + i, K + i + 1) for i in range(1, K - 1)]
muwrite.build(os.path.join(d, pid + ".mu"), pid, A, S, o, [pid + "_c", pid + "_NRM"], colliders=[(P, F)])
half = (z1 - z0) / 2 * S; r = spec.R * S; T = stats.table("kerbin")[pid]; units = sum(stats.units(T["prop"]))
size = max(1, round(spec.GAME_DIAMETER / 1.25))
open(os.path.join(d, pid + ".cfg"), "w", newline="\n").write(f"""// Unofficial fan-made part. Written by testpart.py; edit the script, not this file.
PART
{{
	name = StarshipV3.shipTank
	module = Part
	author = tbirdpower3000
	MODEL
	{{
		model = StarshipV3/Parts/{pid}/{pid}
	}}
	scale = 1.0
	rescaleFactor = 1.0
	node_stack_top = 0.0, {half:.4f}, 0.0, 0.0, 1.0, 0.0, {size}
	node_stack_bottom = 0.0, {-half:.4f}, 0.0, 0.0, -1.0, 0.0, {size}
	node_attach = 0.0, 0.0, {-r:.4f}, 0.0, 0.0, 1.0
	attachRules = 1,1,1,1,0
	TechRequired = start
	entryCost = 0
	cost = {round(units * .9)}
	category = FuelTank
	subcategory = 0
	title = Starship V3 Main Tank (test)
	manufacturer = Unofficial Starship V3 Parts
	description = First test part. Unofficial and fan-made.
	mass = {T['mass']}
	dragModelType = default
	maximum_drag = 0.2
	minimum_drag = 0.2
	angularDrag = 2
	crashTolerance = 10
	breakingForce = 2000
	breakingTorque = 2000
	maxTemp = 2400
	bulkheadProfiles = size{size}, srf
{stats.rcfg(T["prop"])}}}
""")
pd = os.path.join(d, "..", "..", "Patches"); os.makedirs(pd, exist_ok=True); open(os.path.join(pd, "RealEarth.cfg"), "w", newline="\n").write(stats.earth_patch({pid: "StarshipV3.shipTank"}))
v = P[F]; nrm = np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0]); assert ((v.mean(1) - P.mean(0)) * nrm).sum(1).min() > 0, "collider faces must point outward"
print(open(os.path.join(d, pid + ".cfg")).read()); print(os.listdir(d))
