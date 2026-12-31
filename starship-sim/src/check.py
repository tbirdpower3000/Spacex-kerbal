"""First check: our Starship's real-Earth stats against webcast telemetry of the V3 flights.  python check.py Physics.cfg
The flight-path angle comes from the real flight, so only thrust, mass and drag are being tested."""
import sys, csv, json, pathlib, numpy as np
H = pathlib.Path(__file__).resolve().parent.parent; sys.path[:0] = [str(H/"src"), str(H.parent/"starship-mod/src")]
import stats, kspaero as K
G0, RE, MU, W, LAT = 9.80665, 6371e3, 3.986004e14, 7.2921e-5, np.radians(26)
def atm(h):
    """US Standard Atmosphere 1976 to 84.9 km, then a 7 km scale height. rho, sound speed, pressure (atm)."""
    L = [(0,288.15,-.0065),(11e3,216.65,0),(20e3,216.65,.001),(32e3,228.65,.0028),(47e3,270.65,0),(51e3,270.65,-.0028),(71e3,214.65,-.002)]
    z = min(h*6356766/(6356766+h), 84852); p = 101325.
    for i, (b, T, l) in enumerate(L):
        top = L[i+1][0] if i < 6 else 84852; x = min(z, top) - b; T1 = T + l*x
        p *= (T1/T)**(-G0/(287.053*l)) if l else np.exp(-G0*x/(287.053*T))
        if z <= top: break
    p *= np.exp(-max(0, h-86e3)/7000); return p/(287.053*T1), np.sqrt(1.4*287.053*T1), p/101325
def load(f, stage):
    R = [r for r in csv.DictReader(open(H/f"data/flight{f}.csv")) if r["stage"] == stage and r["speed_kmh"] and r["alt_km"] and "speed:read;alt:read" == r["provenance"]]
    return np.array([(float(r["t_s"]), float(r["speed_kmh"])/3.6, float(r["alt_km"])*1e3) for r in R])
def smooth(t, y, n):
    out = np.empty_like(y); d = np.empty_like(y)
    for i, x in enumerate(t):
        k = abs(t-x) <= n; c = np.polyfit(t[k]-x, y[k], min(2, k.sum()-1)); out[i], d[i] = c[-1], c[-2]
    return out, d
def real_cda(m):  # typical slender-rocket drag number on the 9 m circle, our estimate
    return 63.6*np.interp(m, [0,.6,.9,1.1,1.5,2,3,5,10], [.25,.25,.35,.55,.48,.38,.28,.22,.2])
def booster(f, D, aero, thrust=1., glim=2.57, t1=126):
    d = load(f, "booster"); d = d[d[:,0] <= 145]; t, v, h = d.T; hs, hd = smooth(t, h, 6); sing = np.clip(hd/np.maximum(v, 1), 0, 1); sing[v < 60] = 1
    e = stats.TUNE["earth"]; s = e["sl"]; m = (e["boost_dry"]+e["ship_dry"]+e["ship_prop"]+PAY)*1e3 + e["boost_prop"]*1e3; m0 = m; F = K.stack(K.SHIP+K.BOOST)
    F = [x for x in F]; dt = .1; x = 0.; T = np.arange(3, t1, dt); out = []
    x = np.interp(3, t, v)
    for q in T:
        a = np.interp(q, t, hs); rho, c, p = atm(a); isp = s["isp"][0] + (s["isp"][1]-s["isp"][0])*p; full = 33*s["sl"]*1e3*isp/s["isp"][1]*thrust
        cda = 0 if aero == "none" else real_cda(x/c) if aero == "real" else D.cda(F, x/c, rho, x); drag = .5*rho*x*x*cda
        th = min(full, glim*G0*m + drag); m -= th/isp/G0*dt; g = MU/(RE+a)**2 - W*W*(RE+a)*np.cos(LAT)**2
        x += ((th-drag)/m - g*np.interp(q, t, sing))*dt; out.append((q, x, a, drag/1e3, th/full, (th-drag)/m/G0))
    o = np.array(out); return o, d, m0/1e3, e["boost_prop"] - (m0-m)/1e3
PAY = 44
if __name__ == "__main__":
    D = K.Drag(sys.argv[1]); res = {}
    print("BOOSTER: speed (km/h) our Starship reaches minus the real one, same flight path. 44 t payload.")
    for f in (13, 14, 15, 16):
        for aero in ("none", "real", "ksp"):
            o, d, m0, left = booster(f, D, aero); row = []
            for q in (30, 60, 90, 120): row.append(round(3.6*(np.interp(q, o[:,0], o[:,1]) - np.interp(q, d[:,0], d[:,1]))))
            print(f"flight {f} drag={aero:5s} t=30/60/90/120: {row}  peak drag {o[:,3].max():6.0f} kN  fuel left at T+126: {left:4.0f} t"); res[f"{f}_{aero}"] = dict(diff=row, peak_drag_kN=round(o[:,3].max()), left=round(left))
    print("\nDRAG AREA Cd x A (m2), nose first: mach, KSP stock, typical slender rocket")
    F = K.stack(K.SHIP+K.BOOST)
    for m, h in ((.3,2e3),(.8,7e3),(1.1,9e3),(1.5,13e3),(2,18e3),(3,27e3),(5,40e3)):
        r, c, _ = atm(h); print(f"  {m:4.1f} {D.cda(F, m, r, m*c):7.1f} {real_cda(m):7.1f}")
    print("\nBOOSTER FALLING, engines off, tail first: drag deceleration / dynamic pressure -> Cd x A per tonne")
    e = stats.TUNE["earth"]; B = K.stack(K.BOOST, False)
    for f in (13, 14, 16):
        d = load(f, "booster"); d = d[(d[:,0] > 300) & (d[:,2] > 11e3) & (d[:,2] < 28e3)]; t, v, h = d.T; vs, vd = smooth(t, v, 4); hs, hd = smooth(t, h, 4)
        for i in range(0, len(t), 4):
            rho, c, _ = atm(hs[i]); g = MU/(RE+hs[i])**2; a = -vd[i] - g*hd[i]/vs[i]; q = .5*rho*vs[i]**2; m = e["boost_dry"] + 60
            print(f"  flight {f} T+{t[i]:.0f} {hs[i]/1e3:5.1f} km Mach {vs[i]/c:4.1f}  real CdA for a {m} t booster {a/q*m*1e3:6.1f} m2   KSP {D.cda(B, vs[i]/c, rho, vs[i]):6.1f} m2")
    print("\nSHIP BELLY FLOP")
    for f, m in ((12, 140), (16, 140)):
        d = load(f, "ship"); d = np.array([r for r in csv.DictReader(open(H/f"data/flight{f}.csv")) if r["stage"] == "ship" and r["speed_kmh"] and r["alt_km"] and float(r["t_s"]) > 3000 and 2 < float(r["alt_km"]) < 14], dtype=object)
        t, v, h = [np.array([float(r[k]) for r in d]) for k in ("t_s", "speed_kmh", "alt_km")]; v = v/3.6; h = h*1e3; vs, vd = smooth(t, v, 8); hs, hd = smooth(t, h, 8)
        for a in (12e3, 10e3, 8e3, 6e3, 4.5e3, 3e3):
            i = abs(hs-a).argmin()
            if abs(hs[i]-a) > 400: continue
            rho, c, _ = atm(hs[i]); g = MU/(RE+hs[i])**2; s = np.clip(-hd[i]/vs[i], 0, 1); acc = g*s - vd[i]; q = .5*rho*vs[i]**2
            k = D.cda(K.belly(), vs[i]/c, rho, vs[i]); print(f"  flight {f} {hs[i]/1e3:4.1f} km {vs[i]*3.6:4.0f} km/h Mach {vs[i]/c:.2f} sin={s:.2f}  mass per CdA real {q/acc:5.0f} kg/m2 -> CdA {m*1e3/(q/acc):4.0f} m2 if {m} t   KSP CdA {k:4.0f} m2 (falls at {np.sqrt(2*m*1e3*g/rho/k)*3.6:4.0f} km/h)")
    json.dump(res, open(H/"out/check.json", "w"), indent=1)
