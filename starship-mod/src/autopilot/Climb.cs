// The climb to orbit: guidance only, no KSP, shared by the game and the test simulator like Core.cs.
// First stage: straight up past the tower, then a slow lean to the east, staying close to the direction of flight while the air is thick (a gravity turn).
// Second stage: an explicit law of the kind used on Apollo's lunar module (quadratic guidance): work out the time left to reach orbital speed, then the vertical push that arrives at the right height, level, at that moment.
// On a small planet the ship gets there too soon for one long burn, so it raises its path first, coasts up, and uses the same law for the last burn.
// Published: the law itself. Our own choices: heights, angles and limits.
using System;
namespace StarshipAutopilot {
public enum Leg { Pad, Rise, Turn, Raise, Coast, Insert, Orbit, Dry }
public class Climb {
    public World w; public double orbit, turnEnd, lowest, padAlt; public V3 normal; public Leg leg = Leg.Pad; public double togo, wantV, haveV, q; public double untilBurn, wait, push = 1; public bool twoBurns; double lean = 0;      // orbit: target height, m; normal: at right angles to the plane of the climb
    public Climb(World w, V3 r) { this.w = w; bool big = w.radius > 3e6; orbit = w.top > 0 ? w.top * (big ? 1.45 : 1.45) : 30000; turnEnd = .5 * w.top; lowest = big ? 28 : 35; twoBurns = !big; V3 up = r.Unit; normal = V3.Cross(up, V3.Cross(w.spin, up).Unit).Unit; padAlt = r.Mag - w.radius; }
    /// The autopilot's first-stage throttle. 95 % on a planet the Earth's size keeps our climb close to the real flights, whose engines push a little less than ours (starship-measure/README.md; the project owner's choice). Flying by hand, the aim stays at full.
    public static double Push(World w) { return w.radius > 3e6 ? .95 : 1; }
    /// r, v: position and speed over the ground. thrust: everything now lit, flat out, kN. ve: exhaust speed, m/s.
    public Order Step(V3 r, V3 v, double mass, double thrust, double ve, bool booster) {
        V3 up = r.Unit, fwd = V3.Cross(normal, up).Unit, vo = v + V3.Cross(w.spin, r); double h = r.Mag - w.radius, rt = w.radius + orbit; Air A = h < w.top ? w.air(h) : new Air { sound = 300 }; q = .5 * A.rho * V3.Dot(v, v) / 1000; var o = new Order { nose = up, throttle = 1 };
        double vh = V3.Dot(vo, fwd), vy = V3.Dot(vo, up), side = V3.Dot(vo, normal), across = V3.Dot(r, normal) / r.Mag * vh; wantV = Math.Sqrt(Math.Max(0, w.mu * (2 / r.Mag - 1 / rt))); haveV = vh;
        if (leg == Leg.Orbit || leg == Leg.Dry) { o.nose = fwd; o.throttle = 0; return o; }
        if (booster) {
            double k = Math.Min(1, Math.Max(0, (h - padAlt - 200) / turnEnd)), p = (90 - (90 - lowest) * Math.Sqrt(k)) * Math.PI / 180; leg = k > 0 ? Leg.Turn : Leg.Rise; o.throttle = push; o.nose = up * Math.Sin(p) + fwd * Math.Cos(p);
        } else {
            double dv = wantV - vh, a = thrust / Math.Max(1, mass);
            if (twoBurns && leg != Leg.Insert) {
                double low, high, up2; Ends(r, v, out low, out high); up2 = ToTop(r, vo); double vTop = Math.Sqrt(w.mu / rt), burn = Math.Max(0, vTop - V3.Dot(vo, vo) / Math.Max(1, vo.Mag) * r.Mag / rt) / Math.Max(.1, a); wait = high < orbit ? 0 : Math.Max(0, up2 - burn * .55); untilBurn = wait;
                if (leg != Leg.Coast || high < orbit - 3000 && h < w.top) {
                    if (high >= orbit + 300) leg = Leg.Coast; else { leg = Leg.Raise; double k = Math.Min(1, Math.Max(0, (h - padAlt - 200) / turnEnd)), p = Math.Max(10, (90 - (90 - lowest) * Math.Sqrt(k)) - Math.Max(0, h - turnEnd) / turnEnd * 25) * Math.PI / 180; o.nose = up * Math.Sin(p) + fwd * Math.Cos(p); o.throttle = Math.Max(.1, Math.Min(1, (orbit + 500 - high) / 6000)); }
                }
                if (leg == Leg.Coast) {      // engines off, only the wheels steer: in thin air even a small lean overpowers them, so stay along the path until it's gone
                    o.throttle = 0; o.nose = q > .05 && v.Mag > 100 ? v.Unit : fwd; if (wait <= 0) leg = Leg.Insert; }
            } else leg = Leg.Insert;
            if (leg == Leg.Insert) {
             if (dv < .3) { leg = Leg.Orbit; o.nose = fwd; o.throttle = 0; return o; }
            togo = mass * ve / Math.Max(1, thrust) * (1 - Math.Exp(-dv / ve)) / Math.Max(.5, Math.Cos(lean)); double T = Math.Max(8, togo), g = w.mu / r.Mag / r.Mag - vh * vh / r.Mag, ay = 6 * (orbit - h) / (T * T) - 4 * vy / T + g, sin = Math.Max(-.35, Math.Min(.85, ay / Math.Max(.1, a))); lean = Math.Asin(sin);
            double sideways = Math.Max(-.15, Math.Min(.15, (-side - across) / 40)); o.nose = (up * sin + fwd * Math.Cos(lean) + normal * sideways).Unit; o.throttle = Math.Max(.04, Math.Min(1, dv / a / 1.5)); }
        }
        if (q > 2 && v.Mag > 40) { V3 d = v.Unit; double most = Math.Min(15, 60 / q) * Math.PI / 180; V3 off = o.nose.Off(d); if (V3.Dot(o.nose, d) < Math.Cos(most)) o.nose = (d * Math.Cos(most) + off.Unit * Math.Sin(most)).Unit; }       // don't put its side to thick air
        return o;
    }
    /// Seconds until the highest point of the path.
    public double ToTop(V3 r, V3 vo) { double e = V3.Dot(vo, vo) / 2 - w.mu / r.Mag; if (e >= 0) return 1e9; double a = -w.mu / 2 / e, hh = V3.Cross(r, vo).Mag, ecc = Math.Sqrt(Math.Max(1e-9, 1 - hh * hh / (w.mu * a))), E = Math.Acos(Math.Max(-1, Math.Min(1, (1 - r.Mag / a) / ecc))); if (V3.Dot(r, vo) < 0) E = 2 * Math.PI - E; double M = E - ecc * Math.Sin(E); return ((Math.PI - M + 2 * Math.PI) % (2 * Math.PI)) / Math.Sqrt(w.mu / (a * a * a)); }
    /// Lowest and highest points of the path it's on now, metres above the surface.
    public void Ends(V3 r, V3 v, out double low, out double high) { V3 vo = v + V3.Cross(w.spin, r); double e = V3.Dot(vo, vo) / 2 - w.mu / r.Mag, a = -w.mu / 2 / e, hh = V3.Cross(r, vo).Mag, ecc = Math.Sqrt(Math.Max(0, 1 - hh * hh / (w.mu * a))); low = a * (1 - ecc) - w.radius; high = a * (1 + ecc) - w.radius; }
}
}
