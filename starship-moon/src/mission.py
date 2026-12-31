"""Does the lander's trip add up?  python mission.py  ->  ../out/mission.json
No shortcuts: patched conics with KSP's own planet figures (and the real Earth and Moon), the rocket equation for each burn, and the landing and climb flown step by step."""
import json, os
from math import sqrt, exp, log, pi, atan2, sin, cos
import figures as f, stats
G0 = 9.80665
#            mu m3/s2,  radius m, air top, parking orbit | moon: mu, radius, orbit radius, sphere of influence, low orbit height
W = dict(kerbin=dict(mu=3.5316e12, r=6e5, park=1e5, mm=6.5138398e10, mr=2e5, a=1.2e7, soi=2429559.1, low=2e4, names=("Kerbin", "the Mun")),
         earth=dict(mu=3.986004418e14, r=6.371e6, park=2.5e5, mm=4.9048695e12, mr=1.7374e6, a=3.844e8, soi=6.61e7, low=1e5, names=("Earth", "the Moon")))
def transfer(w):
    """burn out of the parking orbit, and burn into (or out of) the low moon orbit"""
    r = w["r"] + w["park"]; vis = lambda r_, a: sqrt(w["mu"] * (2 / r_ - 1 / a)); a = (r + w["a"]) / 2
    out = vis(r, a) - sqrt(w["mu"] / r); vinf = sqrt(w["mu"] / w["a"]) - vis(w["a"], a); q = w["mr"] + w["low"]
    vq = sqrt(vinf ** 2 + 2 * w["mm"] / q - 2 * w["mm"] / w["soi"]); days = pi * sqrt(a ** 3 / w["mu"]) / 3600
    return out, vq - sqrt(w["mm"] / q), days
def raptors(world):
    t = stats.TUNE[world]; s, v = t["sl"], t["vac"]; sv = s["sl"] * s["isp"][0] / s["isp"][1]; F = 3 * (sv + v["vac"]); return F, F / (3 * sv / s["isp"][0] + 3 * v["vac"] / v["isp"][0]), 3 * v["vac"], v["isp"][0]
LAND = (f.THRUST * len(f.PODS) * f.NOZ, f.ISP_L[0])
def descent(w, m, F, isp, hand=60.0):
    """From low orbit: drop the low point to 8 km (Mun) or 15 km (Moon), brake on Raptors, then the landing engines for the last `hand` metres at 3 m/s average. Returns (delta-v, propellant)."""
    mu, R = w["mm"], w["mr"]; ra, rp = R + w["low"], R + (8e3 if R < 1e6 else 15e3); a = (ra + rp) / 2
    dv0 = sqrt(mu / ra) - sqrt(mu * (2 / ra - 1 / a)); m1 = m / exp(dv0 / G0 / isp); g = mu / R ** 2
    # fly braking: thrust at 90 % along -velocity, tilted up just enough to come down on a steady slope
    def fly(k):
        x, h, vx, vy, mm, t = 0., rp - R, sqrt(mu * (2 / rp - 1 / a)), 0., m1, 0.; dt = .25
        while t < 3000 and h > 0:
            v = sqrt(vx * vx + vy * vy); acc = k * F / mm
            if vx < 2: break
            gg = mu / (R + h) ** 2 - vx * vx / (R + h); left = vx / acc                  # seconds of braking left
            want = -2 * (h - hand - 200) / max(left, 1); ay = max(-gg, min(.8 * acc, (want - vy) / 8 + gg)); ay = max(0, ay); ax = sqrt(max(0, acc * acc - ay * ay))
            vx -= ax * dt; vy += (ay - gg) * dt; h += vy * dt; mm -= k * F / isp / G0 * dt; t += dt
        return h, vy, mm, t
    k = .9 if .9 * F / m1 < 12 else 12 * m1 / F                                            # no harder than 12 m/s2
    h, vy, mm, t = fly(k); drop = sqrt(max(vy, -999) ** 2 + 2 * g * max(0, h - hand)); mm2 = mm / exp(drop * 1.1 / G0 / isp)                   # stop the rest of the fall at the hand-over height
    Fl, il = LAND; secs = hand / 3.0; mm3 = mm2 * exp(-g * secs / G0 / il)                 # near-hover on the landing engines, low down
    dv = G0 * isp * log(m / mm2) + g * secs; return dv, m - mm3, dict(brake_s=round(t), height_after_braking=round(h), hover_s=round(secs), landing_twr=round(Fl / mm2 / g, 2), landed_t=round(mm3, 1))
def ascent(w, m, F, isp):
    """Up on the landing engines to 100 m, then Raptors, pitching over to a low orbit. Returns (delta-v, propellant)."""
    mu, R = w["mm"], w["mr"]; g = mu / R ** 2; Fl, il = LAND; s = sqrt(2 * 100 / (Fl / m - g)); m1 = m * exp(-Fl / m * s / G0 / il); dv = Fl / m * s; h, vy, vx, mm, t = 100., (Fl / m - g) * s, 0., m1, 0.; dt = .1; top = w["low"]; F = min(F, 12 * m1)
    while True:
        r = R + h; e = (vx * vx + vy * vy) / 2 - mu / r; L = r * vx; a = -mu / 2 / e; ecc = sqrt(max(0, 1 + 2 * e * L * L / mu / mu)); apo = a * (1 + ecc) - R
        if apo >= top: break
        acc = F / mm; gg = mu / r ** 2 - vx * vx / r; climb = max(0, 25 - vy) / 10 + gg; ay = min(.7 * acc, climb); ax = sqrt(acc * acc - ay * ay); vx += ax * dt; vy += (ay - gg) * dt; h += vy * dt; mm -= F / isp / G0 * dt; t += dt
    ra = R + top; c = sqrt(mu / ra) - sqrt(max(0, mu * (2 / ra - 1 / a))); m2 = mm / exp(c / G0 / isp); return dv + G0 * isp * log(m1 / m2), m - m2
def dry(world): M = f.MASS[world]; t = stats.TUNE[world]; return sum(M[k] * (4 if k == "leg" else 1) for k in M) + 3 * (t["sl"]["mass"] + t["vac"]["mass"]) + .5 + 4 * .05      # + refueling port and four steering thrusters
def to_orbit(world, up):
    """fuel left in the parking orbit after launch, and the same sums the ship uses in stats.py"""
    t = stats.TUNE[world]; s = t["sl"]; T = stats.table(world); db = sum(n * T[p]["mass"] for p, (n, _) in stats.BOOST.items()) + 33 * s["mass"] + 4 * .05; F, i, _, _ = raptors(world)
    ib = s["isp"][1] * .3 + s["isp"][0] * .7; full = up + db + t["boost_prop"]; back = dict(kerbin=435, earth=530)[world]
    dv1 = G0 * ib * log(full / (full - t["boost_prop"] + back)); return up / exp((t["need"] - dv1) / G0 / i), full, 33 * s["sl"] / full / G0
def run(world, cargo):
    w = W[world]; d = dry(world) + cargo; cap = stats.TUNE[world]["ship_prop"]; F, i, Fv, iv = raptors(world); out, mo, hours = transfer(w); o = dict(world=world, cargo_t=cargo, empty_t=round(d, 1), tank_t=cap)
    left, full, twr = to_orbit(world, d + cap); o.update(liftoff_t=round(full), liftoff_twr=round(twr, 2), fuel_in_orbit_unrefueled=round(left - d, 1)); need = lambda m, dv, isp: m - m / exp(dv / G0 / isp); trips = {}
    for tag, fuel in (("no refueling", left - d), ("full tanks in orbit", cap)):
        m = d + fuel; legs = []
        def burn(n, dv, isp=i):
            nonlocal m; q = need(m, dv, isp); m -= q; legs.append(dict(step=n, dv=round(dv), fuel=round(q, 1), left=round(m - d, 1)))
        burn("leave %s's orbit" % w["names"][0], out); burn("brake into low orbit", mo); dv, q, info = descent(w, m, F, i); m -= q; legs.append(dict(step="land", dv=round(dv), fuel=round(q, 1), left=round(m - d, 1), **info))
        dv, q = ascent(w, m, F, i) if m > d else (0, 0); m -= q; legs.append(dict(step="climb back to low orbit", dv=round(dv), fuel=round(q, 1), left=round(m - d, 1)))
        burn("head home", mo); burn("brake into orbit at home, engines only", out); trips[tag] = legs
    o.update(coast_hours=round(hours, 1), trips=trips); return o
if __name__ == "__main__":
    R = [run("kerbin", 0), run("kerbin", 50), run("earth", 0), run("earth", 100)]
    for r in R:
        print({k: v for k, v in r.items() if k != "trips"})
        for t, l in r["trips"].items(): print("  ", t); [print("     ", x) for x in l]
    os.makedirs(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "out"), exist_ok=True); json.dump(R, open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "out", "mission.json"), "w"), indent=1)
