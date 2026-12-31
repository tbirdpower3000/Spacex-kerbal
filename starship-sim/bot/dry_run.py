"""Flies guidance.py in a point-mass Earth simulation with KSP's stock drag, before any use in the game.  python dry_run.py Physics.cfg"""
import sys, math, pathlib, numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]/"src")); from check import *; from guidance import *
D = K.Drag(sys.argv[1]); e = stats.TUNE["earth"]; s, vac = e["sl"], e["vac"]; ref = Reference(); A = Ascent(ref); pay = float(sys.argv[2]) if len(sys.argv) > 2 else 0
full = K.stack(K.SHIP+K.BOOST); ship = K.stack(K.SHIP); m = (e["boost_dry"]+e["boost_prop"]+e["ship_dry"]+e["ship_prop"]+pay)*1e3; fuel = e["boost_prop"]*1e3; t = 0.; x = y = vx = vy = 0.; dt = .05; log = []; up = False; slv = s["sl"]*s["isp"][0]/s["isp"][1]; hdg = math.cos(LAT)
while t < 560:
    v = math.hypot(vx, vy); rho, c, p = atm(max(y, 0))
    if not up: isp = s["isp"][0]+(s["isp"][1]-s["isp"][0])*p; F = 33*s["sl"]*1e3*isp/s["isp"][1]
    else: F = 3*(slv*(1-p*(1-s["isp"][1]/s["isp"][0]))+vac["vac"]*(1-p*(1-vac["isp"][1]/vac["isp"][0])))*1e3; isp = 365
    A.drag = .5*rho*v*v*D.cda(ship if up else full, v/c, rho, v)/m; pit, th, act = A.step(t, v, y, vy, m, F)
    if act == "stage": print(f"staging T+{t:.0f}: {v*3.6:.0f} km/h, {y/1e3:.1f} km, booster fuel left {fuel/1e3:.0f} t"); up = True; m = (e["ship_dry"]+e["ship_prop"]+pay)*1e3; fuel = e["ship_prop"]*1e3
    if act == "cutoff": print(f"engine cutoff T+{t:.0f}: {v*3.6:.0f} km/h, {y/1e3:.1f} km, climb {vy:.0f} m/s, ship fuel left {fuel/1e3:.0f} t"); break
    if A.phase == "gap": F = 0
    T = F*th; dm = T/isp/G0*dt; m -= dm; fuel -= dm
    assert fuel > 0, f"out of fuel T+{t:.0f}"
    drag = .5*rho*v*v*D.cda(ship if up else full, v/c, rho, v); ux, uy = (vx/v, vy/v) if v > 1 else (0, 1); g = MU/(RE+y)**2; r = RE+y
    ax = T/m*math.cos(math.radians(pit)) - drag/m*ux - vx*vy/r; ay = T/m*math.sin(math.radians(pit)) - drag/m*uy - g + (vx+W*r*hdg)**2/r
    vx += ax*dt; vy += ay*dt; y = max(0, y+vy*dt); t += dt; log.append((t, v*3.6, y/1e3, pit, th))
L = np.array(log); vi = vx + W*(RE+y)*hdg; E = (vi**2+vy**2)/2 - MU/(RE+y); hh = (RE+y)*vi; a = -MU/2/E; ec = math.sqrt(max(0, 1+2*E*hh*hh/MU**2)); print(f"orbit about {(a*(1-ec)-RE)/1e3:.0f} x {(a*(1+ec)-RE)/1e3:.0f} km")
for q in (30, 60, 90, 120, 200, 300, 400, 480): print(f"T+{q}: ours {np.interp(q,L[:,0],L[:,1]):6.0f} km/h {np.interp(q,L[:,0],L[:,2]):6.1f} km | Flight 16 {np.interp(q,ref.t,ref.v)*3.6:6.0f} km/h {np.interp(q,ref.t,ref.h)/1e3:6.1f} km  pitch {np.interp(q,L[:,0],L[:,3]):.0f} throttle {np.interp(q,L[:,0],L[:,4]):.2f}")
