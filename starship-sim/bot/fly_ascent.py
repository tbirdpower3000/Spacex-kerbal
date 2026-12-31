"""Test bot: flies Starship to orbit along Flight 16's path in the real-Earth KSP copy and logs it.
Start the test copy, open a save, start the kRPC server, then: python fly_ascent.py ["Starship V3 Earth"] [--launch] [--site NAME] [--out FOLDER]
NOT TESTED IN KSP YET. --launch puts the craft on the pad first; without it the bot flies the craft already there."""
import argparse, csv, json, math, pathlib, time, numpy as np, krpc
from guidance import Reference, Ascent
P = argparse.ArgumentParser(); P.add_argument("craft", nargs="?", default="Starship V3 Earth"); P.add_argument("--launch", action="store_true"); P.add_argument("--site", default="LaunchPad"); P.add_argument("--heading", type=float, default=97.); P.add_argument("--out", default="."); A = P.parse_args()
c = krpc.connect(name="Starship test bot"); sc = c.space_center
if A.launch: sc.launch_vessel("VAB", A.craft, A.site)
v = sc.active_vessel; body = v.orbit.body
assert body.equatorial_radius > 6e6, f"This is {body.name} with a {body.equatorial_radius/1e3:.0f} km radius, not the real Earth."
prop = sum(v.resources.amount(n) for n in ("LiquidFuel", "Oxidizer"))*.005; print(f"{v.name}: {v.mass/1e3:.0f} t, fuel {prop:.0f} t")
assert prop > 5000, "The craft has Kerbin fuel. Use the Earth version from earth_craft.py."
fl = v.flight(body.reference_frame); ut = c.add_stream(getattr, sc, "ut"); G = {n: c.add_stream(getattr, fl, n) for n in ("speed", "mean_altitude", "vertical_speed", "drag", "dynamic_pressure", "pitch", "g_force")}; mass, thr = (c.add_stream(getattr, v, n) for n in ("mass", "available_thrust"))
ap = v.auto_pilot; ap.reference_frame = v.surface_reference_frame; ap.target_pitch_and_heading(90, A.heading); ap.engage(); v.control.throttle = 1.; v.control.activate_next_stage(); t0 = ut(); g = Ascent(Reference()); rows = []; last = -1
while ut() - t0 < 700:
    t = ut() - t0; m = mass(); g.drag = float(np.linalg.norm(G["drag"]()))/m; pit, th, act = g.step(t, G["speed"](), G["mean_altitude"](), G["vertical_speed"](), m, thr())
    if act == "stage": v.control.activate_next_stage(); v = sc.active_vessel; mass, thr = (c.add_stream(getattr, v, n) for n in ("mass", "available_thrust"))
    v.control.throttle = th; ap.target_pitch_and_heading(pit, A.heading)
    if t - last >= .5: last = t; rows.append([round(t, 2), g.phase, *(round(G[n](), 3) for n in ("speed", "mean_altitude", "vertical_speed", "dynamic_pressure", "pitch", "g_force")), round(g.drag, 4), round(m), round(th, 3), round(pit, 2)])
    if act == "cutoff": break
    time.sleep(.02)
v.control.throttle = 0.; ap.disengage(); out = pathlib.Path(A.out); out.mkdir(exist_ok=True); name = time.strftime("ascent-%Y%m%d-%H%M%S")
with open(out/f"{name}.csv", "w", newline="") as f: w = csv.writer(f); w.writerow("t_s phase speed_ms alt_m climb_ms q_pa pitch g drag_ms2 mass_kg throttle target_pitch".split()); w.writerows(rows)
R = g.r; T = [r[0] for r in rows]; score = {q: dict(speed_pct=round(100*(np.interp(q, T, [r[2] for r in rows])/np.interp(q, R.t, R.v)-1), 1), alt_pct=round(100*(np.interp(q, T, [r[3] for r in rows])/np.interp(q, R.t, R.h)-1), 1)) for q in (60, 90, 120, 300, 480) if q <= T[-1]}
o = v.orbit; res = dict(cutoff_t=T[-1], phase=g.phase, orbit_km=[round(o.periapsis_altitude/1e3), round(o.apoapsis_altitude/1e3)], score=score); json.dump(res, open(out/f"{name}.json", "w"), indent=1); print(json.dumps(res, indent=1))
