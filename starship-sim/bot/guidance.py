"""Steers our Starship along a real flight's path: speed -> altitude and climb rate, read off the webcast.
This is only a test pilot for the ascent; the return and catch belong to the mod's own autopilot."""
import csv, math, pathlib, numpy as np
H = pathlib.Path(__file__).resolve().parent.parent
MU, RE, W = 3.986004418e14, 6371000., 7.2921e-5
class Reference:
    def __init__(s, flight=16, seco=489):
        R = [(float(r["t_s"]), float(r["speed_kmh"])/3.6, float(r["alt_km"])*1e3) for r in csv.DictReader(open(H/f"data/flight{flight}.csv")) if r["speed_kmh"] and r["alt_km"] and float(r["t_s"]) <= seco and r["stage"] == "ship"]
        t, v, h = np.array(R).T; s.t = np.arange(0, seco+1.); s.v, s.h = np.interp(s.t, t, v), np.interp(s.t, t, h); s.vs = np.zeros_like(s.t)
        for i, x in enumerate(s.t):
            k = abs(s.t-x) <= (6 if x < 140 else 12); s.vs[i] = np.polyfit(s.t[k]-x, s.h[k], 2)[1]
        s.mono = np.maximum.accumulate(s.v + 1e-4*s.t); s.v_end = s.v.max()
    def at(s, v):
        return float(np.interp(v, s.mono, s.h)), float(np.interp(v, s.mono, s.vs))
class Ascent:
    MECO_T, G_LIMIT, STAGE_GAP = 141., 2.57, 3.
    def __init__(s, ref): s.r = ref; s.phase = "boost"; s.t_stage = None; s.drag = 0.      # drag deceleration m/s2, set by the caller when it is known
    def step(s, t, v, h, vs, mass, thrust, lat=math.radians(26)):
        """t s, v surface speed, h m, vs climb rate, mass kg, thrust N at full throttle -> pitch deg, throttle, action"""
        act = None; thr = 1.; a = max(thrust, 1.)/mass
        if s.phase == "boost":
            v0 = float(np.interp(t, s.r.t, s.r.v)); dv0 = float(np.interp(t+1.5, s.r.t, s.r.v)-np.interp(t-1.5, s.r.t, s.r.v))/3      # hold the real flight's speed
            sg = 1. if v < 60 else vs/v; thr = max(.3, min(1., s.G_LIMIT*9.80665/a, (dv0 + 9.8*sg + .4*(v0-v) + s.drag)/a))
            if t >= s.MECO_T: s.phase, s.t_stage, act = "gap", t, "stage"
        if s.phase == "gap" and t - s.t_stage >= s.STAGE_GAP: s.phase = "ship"
        if s.phase == "ship":
            if v >= s.r.v_end: s.phase = "done"; return 0., 0., "cutoff"
            thr = min(1., 3.5*9.80665/a)
        if s.phase == "done": return 0., 0., None
        if v < 60: return 90., thr, act
        h0, vs0 = s.r.at(v); vh = math.sqrt(max(v*v - vs*vs, 0)); g = MU/(RE+h)**2 - (vh + W*RE*math.cos(lat))**2/(RE+h)
        if s.phase == "boost":           # low down, point close to the direction of flight
            gam = math.asin(max(-1, min(1, vs/v))); ang = lambda q: math.asin(max(-1, min(1, float(np.interp(q, s.r.t, s.r.vs))/float(np.interp(q, s.r.t, s.r.v)))))
            rate = (ang(t+3)-ang(t-3))/6 + .2*(ang(t)-gam) + (.15 if v > 250 else 0.)*max(-.1, min(.1, (float(np.interp(t, s.r.t, s.r.h))-h)/(8*v)))      # turn as the real flight did, and close any gap
            aoa = math.asin(max(-.25, min(.25, (v*rate + g*math.cos(gam))/(a*thr)))); return max(0., min(90., math.degrees(gam+aoa))), thr, act
        dv = 40.; ff = (s.r.at(v+dv)[1] - s.r.at(v-dv)[1])/(2*dv)*a*thr*.9; av = ff + .004*(h0-h) + .12*(vs0-vs)
        return math.degrees(math.asin(max(-.5, min(.95, (g+av)/(a*thr))))), thr, act
