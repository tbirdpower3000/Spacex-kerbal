"""Works backwards from the real flights: how hard must our Starship's engines push, and how much fuel is left?  python inverse.py Physics.cfg"""
import sys, csv, numpy as np
from check import *
D = K.Drag(sys.argv[1]); e = stats.TUNE["earth"]; s, vac = e["sl"], e["vac"]
def rows(f, stage, lo, hi):
    R = [r for r in csv.DictReader(open(H/f"data/flight{f}.csv")) if r["stage"] == stage and "speed:read" in r["provenance"] and r["alt_km"] and lo <= float(r["t_s"]) <= hi]
    return np.array([(float(r["t_s"]), float(r["speed_kmh"])/3.6, float(r["alt_km"])*1e3) for r in R]).T
def geff(h): return MU/(RE+h)**2 - W*W*(RE+h)*np.cos(LAT)**2
print("BOOST: push needed, as a share of our 33 engines' full thrust")
for f in (12, 13, 14, 15, 16):
  for pay in ((44,) if f != 15 else (44, 0)):
    t, v, h = rows(f, "booster", 0, 145); vs, vd = smooth(t, v, 3); hs, hd = smooth(t, h, 6); m = (e["boost_dry"]+e["ship_dry"]+e["ship_prop"]+pay+e["boost_prop"])*1e3; F = K.stack(K.SHIP+K.BOOST); th = []
    for i in range(1, len(t)):
        dt = t[i]-t[i-1]; rho, c, p = atm(hs[i]); sn = np.clip(hd[i]/max(vs[i], 1), 0, 1) if vs[i] > 60 else 1; isp = s["isp"][0]+(s["isp"][1]-s["isp"][0])*p; full = 33*s["sl"]*1e3*isp/s["isp"][1]
        T = m*(vd[i]+geff(hs[i])*sn) + .5*rho*vs[i]**2*real_cda(vs[i]/c); T = max(T, 0); th.append((t[i], T/full)); m -= T/isp/G0*dt
    th = np.array(th); a = lambda x, y: round(float(th[(th[:,0] >= x) & (th[:,0] < y), 1].mean()), 2)
    print(f"  flight {f} payload {pay:3d} t: T+8-30 {a(8,30)}  30-55 {a(30,55)}  55-75 {a(55,75)}  75-100 {a(75,100)}  100-125 {a(100,125)}  130-138 {a(130,138)}   fuel left at T+{t[-1]:.0f}: {e['boost_prop']-((e['boost_dry']+e['ship_dry']+e['ship_prop']+pay+e['boost_prop'])*1e3-m)/1e3:.0f} t (we plan {e['boost_reserve']})")
print("SHIP: same, six engines, vacuum")
slv = s["sl"]*s["isp"][0]/s["isp"][1]; full = 3*(slv+vac["vac"])*1e3; isp = full/1e3/(3*slv/s["isp"][0]+3*vac["vac"]/vac["isp"][0])
for f, pay, end in ((12, 37.5, 553), (13, 34, 484), (14, 44, 505), (15, 44, 490), (16, 40.6, 492)):
    t, v, h = rows(f, "ship", 150, end); n = np.arange(150, end+1.); v, h = np.interp(n, t, v), np.interp(n, t, h); t = n; vs, vd = smooth(t, v, 5); hs, hd = smooth(t, h, 10); m0 = m = (e["ship_dry"]+e["ship_prop"]+pay)*1e3; th = []; sg = np.clip(hd/vs, -1, 1); gam = np.arcsin(sg); _, gd = smooth(t, gam, 12)
    for i in range(len(t)):
        dt = t[i]-t[i-1] if i else t[0]-146
        al = vd[i]+geff(hs[i])*sg[i]; an = vs[i]*gd[i]+(geff(hs[i])-vs[i]**2/(RE+hs[i])-2*W*vs[i]*np.cos(LAT))*np.cos(gam[i]); T = m*np.hypot(al, max(an, 0)); th.append((t[i], T/full)); m -= T/isp/G0*dt
    th = np.array(th); q = [round(float(th[(th[:,0] >= x) & (th[:,0] < x+50), 1].mean()), 2) for x in range(150, int(end)-30, 50)]
    print(f"  flight {f}: every 50 s from T+150 {q}  fuel left at shutdown {e['ship_prop']-(m0-m)/1e3:4.0f} t of {e['ship_prop']} (landing fuel we plan: {e['ship_reserve']})  final speed {vs[-1]*3.6:.0f}")
print("ship isp", round(isp), "thrust kN", round(full/1e3))
