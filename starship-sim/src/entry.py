"""Flight 16 ship coming home: how much air drag the real ship felt, against KSP's stock drag for our model side-on.  python entry.py Physics.cfg"""
from check import *
D = K.Drag(sys.argv[1]); M = 140e3    # ship mass at entry, our estimate: 100 t empty + 40 t landing fuel
R = [r for r in csv.DictReader(open(H/"data/flight16.csv")) if r["stage"] == "ship" and float(r["t_s"]) > 79000 and r["speed_kmh"] and r["alt_km"]]
t, v, h = np.array([(float(r["t_s"]), float(r["speed_kmh"])/3.6, float(r["alt_km"])*1e3) for r in R]).T
print("alt km, Mach, speed km/h, dynamic pressure kPa, real drag g, real CdA m2 (140 t), KSP CdA m2")
for x in range(79700, 81036, 60):
    k = abs(t-x) <= 25
    if k.sum() < 10: continue
    vd, vs = np.polyfit(t[k]-x, v[k], 2)[1:]; hd, hs = np.polyfit(t[k]-x, h[k], 2)[1:]; rho, c, _ = atm(hs); g = MU/(RE+hs)**2 - W*W*(RE+hs)*np.cos(LAT)**2
    a = -vd - g*hd/vs; q = .5*rho*vs*vs; print(f"{hs/1e3:5.1f} {vs/c:5.1f} {vs*3.6:7.0f} {q/1e3:6.2f} {a/G0:5.2f} {a*M/q:6.0f} {D.cda(K.belly(), vs/c, rho, vs):6.0f}")
