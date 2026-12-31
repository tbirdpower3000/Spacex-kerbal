// Booster return: the guidance itself. Plain maths, no KSP, so the same code runs in the game and in the test simulator (Sim.cs).
// Follows the published Flight 5 sequence: flip, 13-engine boostback, tail-first fall steered by the grid fins, 13-engine landing burn, 3 engines to the arms.
// Frame: fixed to the planet, origin at its centre. Metres, seconds, tonnes, kN, kPa.
using System;
namespace StarshipAutopilot {
public struct V3 {
    public double x, y, z; public V3(double a, double b, double c) { x = a; y = b; z = c; }
    public static V3 operator +(V3 a, V3 b) { return new V3(a.x + b.x, a.y + b.y, a.z + b.z); } public static V3 operator -(V3 a, V3 b) { return new V3(a.x - b.x, a.y - b.y, a.z - b.z); }
    public static V3 operator -(V3 a) { return new V3(-a.x, -a.y, -a.z); } public static V3 operator *(V3 a, double k) { return new V3(a.x * k, a.y * k, a.z * k); } public static V3 operator *(double k, V3 a) { return a * k; } public static V3 operator /(V3 a, double k) { return a * (1 / k); }
    public static double Dot(V3 a, V3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; } public static V3 Cross(V3 a, V3 b) { return new V3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
    public double Mag { get { return Math.Sqrt(Dot(this, this)); } } public V3 Unit { get { double m = Mag; return m > 1e-12 ? this / m : new V3(0, 0, 0); } }
    public V3 Off(V3 n) { return this - n * Dot(this, n); }                                   // the part at right angles to n
    public V3 Cap(double m) { double a = Mag; return a > m ? this * (m / a) : this; }
}
public struct Air { public double rho, p, sound; }                                           // kg/m3, kPa, m/s
public class World { public double mu, radius, top; public V3 spin; public Func<double, Air> air; }
public class Booster {
    public double dry = 300, f1Sl = 1300, f1Vac = 1430, ispSl = 300, ispVac = 330;            // tonnes, kN for one engine, seconds
    public double cda = 48, lift = 14900;                                                     // drag area m2, sideways push = lift * q * mach curve * sin^2(tilt); from the parts' own drag cubes
    public Booster Copy() { return (Booster)MemberwiseClone(); }
    public double Thrust(int n, double p) { return Math.Max(0, n * (f1Vac + (f1Sl - f1Vac) * p / 101.325)); }
    public double Isp(double p) { return Math.Max(50, ispVac + (ispSl - ispVac) * p / 101.325); }
    public const double SideCda = 480; public static double DragMach(double m) { return m < .8 ? .9 : m < 1.1 ? .9 + (m - .8) * 1.4 : m < 3 ? 1.32 - (m - 1.1) * .27 : .81; }
    public static double LiftMach(double m) { return m < .8 ? .167 : m < 1 ? .167 - (m - .8) * .21 : m < 5 ? .125 - (m - 1) * .0156 : .06; }
}
public enum Phase { Wait, Flip, Boostback, Coast, Fins, Landing13, Landing3, Hold, Caught, Lost }
public struct Craft { public V3 r, v, nose; public double mass, prop, pivot; }          // pivot: turning inertia / (mass * distance from the centre of mass to the engines), metres
public struct Order { public V3 nose; public int engines; public double throttle; public bool closeArms; }
public class Guide {
    public const double G0 = 9.80665;
    public World w; public Booster b; public V3 target; public V3 away;                      // target: where the centre of mass should end up; away: horizontal unit vector pointing away from the tower
    public Phase phase = Phase.Wait; public double clock, inPhase, miss = -1, fall, height, need; public string why = "";
    public double sideStep = 15, slowFrom = 105, slowRate = 1.0, tol = 1.6; double nextLook; V3 hit, vOld, sum; bool hasOld, lined, fine; V3 aimDir; double extra, togo; V3 noseOld, turn; bool hasNose; double cda0; double lastMiss = 1e99; public bool towerCatch = true;
    public Guide(World w, Booster b) { this.w = w; this.b = b; cda0 = b.cda; }
    /// Flown by hand for a while, or taken back from it: pick up from where the booster really is, not from where the plan had got to.
    public void Again(Craft s, double q) { if (phase == Phase.Lost || phase == Phase.Caught) return; double vy = V3.Dot(s.v, s.r.Unit), h = s.r.Mag - target.Mag; if (phase < Phase.Fins && vy < -60 && q > 1.5) Go(Phase.Fins); else if (phase == Phase.Coast && miss > 400 && miss < 1e8 && s.r.Mag - w.radius > .35 * w.top) { fine = false; lastMiss = 1e99; nextLook = 0; Go(Phase.Flip); } else if (phase >= Phase.Landing13 && h > lightAt * 1.5 + 500 && vy < -60) Go(Phase.Fins); }
    public void EnginesCut() { if (phase == Phase.Boostback && miss < 400) { togo = 0; Go(Phase.Coast); } }      // close enough: the fins make up the rest
    void Go(Phase p) { phase = p; inPhase = 0; }
    V3 Up { get { return target.Unit; } }
    public V3 Accel(V3 r, V3 v, double mass, double cda, out double q) {
        double R = r.Mag, h = R - w.radius; V3 a = r * (-w.mu / (R * R * R)) - 2 * V3.Cross(w.spin, v) - V3.Cross(w.spin, V3.Cross(w.spin, r)); q = 0;
        if (h < w.top) { Air A = w.air(h); double s = v.Mag; q = .5 * A.rho * s * s / 1000; a = a - v * (q * .8 * cda * Booster.DragMach(s / A.sound) / mass / Math.Max(1, s)); } return a;
    }
    /// Unpowered fall to a height above the target; false if it never gets there.
    V3 vEnd;
    public bool Fall(V3 r, V3 v, double mass, double above, out V3 at, out double t) {
        double q, stop = target.Mag + above; t = 0; at = r; if (r.Mag <= stop) return true;
        while (t < 1500) { double h = r.Mag - w.radius, dt = h > w.top ? 1 : h > w.top * .45 ? .5 : .25; V3 a = Accel(r, v, mass, b.cda + extra * .7, out q), r1 = r + v * dt + a * (.5 * dt * dt), v1 = v + a * dt, a1 = Accel(r1, v1, mass, b.cda + extra * .7, out q); v = v + (a + a1) * (.5 * dt);
            if (r1.Mag <= stop) { double k = (r.Mag - stop) / Math.Max(1e-6, r.Mag - r1.Mag); at = r + (r1 - r) * k; t += dt * k; vEnd = v + (v1 - v) * 0; return true; } r = r1; t += dt; }
        return false;
    }
    /// Braking burn straight against the motion with 13 engines at part throttle. Where and when it has slowed to walking pace, and the fuel it took.
    public V3 Brake(V3 r, V3 v, double mass, double f, out double t, out double used) {
        t = 0; used = 0; double q; while (t < 200) { double sp = v.Mag; if (sp <= SlowSpeed || V3.Dot(v, r) >= 0) break; Air A = w.air(Math.Max(0, r.Mag - w.radius)); double F = b.Thrust(13, A.p) * f, dt = Math.Min(sp > 120 ? .25 : .1, Math.Max(.02, (sp - SlowSpeed) / (F / mass)));
            V3 a = Accel(r, v, mass, b.cda, out q) - v * (F / mass / sp); r = r + v * dt + a * (.5 * dt * dt); v = v + a * dt; double k = F / (b.Isp(A.p) * G0) * dt; used += k; mass = Math.Max(b.dry, mass - k); t += dt; if (r.Mag < target.Mag - 3000) break; } return r;
    }
    double SlowSpeed { get { return Math.Sqrt(2.7 * 2.7 + 2 * slowRate * (slowFrom - 8)); } }
    const double Brakes = .85; public double lightAt = 2000, burnFuel = 60;
    /// Fall, then brake: the whole way down. Keeps lightAt, the height to light the engines, up to date.
    bool Down(V3 r, V3 v, double mass, int tries, out V3 at, out double t) {
        at = r; t = 0; double tb = 0; for (int i = 0; i < tries; i++) { V3 g; double from = Math.Min(lightAt, r.Mag - target.Mag - .01); if (!Fall(r, v, mass, from, out g, out t)) return false; at = Brake(g, vEnd, mass, Brakes, out tb, out burnFuel); double over = at.Mag - target.Mag - slowFrom; if (from < lightAt - 1) break; lightAt = Math.Max(300, lightAt - over * .8); if (Math.Abs(over) < (tries > 8 ? .5 : 5)) break; } t += tb; return true;
    }
    V3 Aim { get { return target + away * sideStep; } }
    void Look(Craft s, bool force) {
        if (clock < nextLook && !force) return; nextLook = clock + .2; double t; if (!Down(s.r, s.v, Math.Max(b.dry + 5, s.mass * Math.Exp(-togo / (b.Isp(0) * G0))), fine ? 9 : 2, out hit, out t)) { miss = 1e9; return; } fall = t; miss = (Aim - hit).Off(Up).Mag;
    }
    /// Fuel the booster must still have to get home from here if it separated now (tonnes).
    public double FuelNeeded(V3 r0, V3 v0) {
        double guess = 250; for (int pass = 0; pass < 3; pass++) {
            V3 r = r0, v = v0, at; double t, q, ve = b.Isp(0) * G0, F = b.Thrust(13, 0), mass = b.dry + guess, burn = 0, used = 0, turn = 13;
            for (; ; ) { if (burn > 200 || !Down(r, v, b.dry + burnFuel + 25, used > 0 ? 2 : 8, out at, out t) || t < 5) return need = 1e9; V3 e = (Aim - at).Off(Up); double left = e.Mag / Math.Max(20, t); if (left < 6 || used > 0 && left < 40 && V3.Dot(e, v) < 0) break;
                double dt = burn < turn ? 1 : left > 200 ? 2 : .5, a = burn < turn ? 0 : F / mass; V3 d = (e.Unit + r.Unit * .1).Unit; v = v + (Accel(r, v, mass, b.cda, out q) + d * a) * dt; r = r + v * dt; double m1 = Math.Max(b.dry, mass - F / ve * (burn < turn ? 0 : dt)); used += burn < turn ? 0 : F / ve * dt; mass = m1; burn += dt; }
            need = used + F * .12 / ve * 10 + burnFuel * 1.12 + 65; need *= 1.03; if (Math.Abs(need - guess) < 5) break; guess = need; } return need;
    }
    V3 Tilt(V3 axis, V3 side, double sin) { return (axis * Math.Sqrt(Math.Max(0, 1 - sin * sin)) + side.Unit * sin).Unit; }
    double f13 = .85;
    double Speed(double h) { return h <= 0 ? 0 : h < 8 ? .3 * h + .3 : h < slowFrom ? Math.Sqrt(2.7 * 2.7 + 2 * slowRate * (h - 8)) : Math.Sqrt(2.7 * 2.7 + 2 * slowRate * (slowFrom - 8) + 6 * (h - slowFrom)); }
    public Order Step(Craft s, double dt) {
        clock += dt; inPhase += dt; var o = new Order { nose = s.nose }; V3 up = s.r.Unit; double alt = s.r.Mag - w.radius, vy = V3.Dot(s.v, up); height = s.r.Mag - target.Mag; Air A = alt < w.top ? w.air(alt) : new Air { sound = 300 };
        double q = .5 * A.rho * V3.Dot(s.v, s.v) / 1000, mach = s.v.Mag / A.sound, g = w.mu / s.r.Mag / s.r.Mag, F13 = b.Thrust(13, A.p), F3 = b.Thrust(3, A.p);
        if (phase < Phase.Caught && height < -40) { Go(Phase.Lost); why = "came down below the arms"; } if (phase > Phase.Wait && phase < Phase.Caught && s.prop < .5) { Go(Phase.Lost); why = "ran out of fuel"; }
        double lean0 = s.nose.Off(s.v.Unit).Mag; extra += ((phase == Phase.Fins && V3.Dot(s.nose, s.v) < 0 ? Booster.SideCda * Math.Min(lean0, .15) : 0) - extra) * Math.Min(1, dt);       // leaning adds drag; the rest is measured on the way down
        if (hasOld && phase == Phase.Fins && q > 3 && dt > 0 && lean0 < .2) { double qq; V3 dv = (s.v - vOld) / dt - Accel(s.r, s.v, s.mass, 0, out qq); double c = -V3.Dot(dv, s.v.Unit) * s.mass / (q * .8 * Booster.DragMach(mach)) - Booster.SideCda * lean0; c = Math.Max(.4 * cda0, Math.Min(5 * cda0, c)); b.cda += (c - b.cda) * Math.Min(1, dt / 1.5); }
        if (hasNose && dt > 0) turn = turn + ((s.nose - noseOld) / dt - turn) * Math.Min(1, dt * 8); noseOld = s.nose; hasNose = true;
        vOld = s.v; hasOld = true;
        switch (phase) {
        case Phase.Wait: if (inPhase > 2) Go(Phase.Flip); break;
        case Phase.Flip: case Phase.Boostback: {
            Look(s, false); V3 e = (Aim - hit).Off(Up); double dv = togo = phase == Phase.Flip ? Math.Min(3000, e.Mag / Math.Max(20, fall)) : e.Mag / Math.Max(20, fall); o.nose = (e.Unit + up * .1).Unit; double on = V3.Dot(s.nose, o.nose);
            if (phase == Phase.Flip) { o.engines = 3; o.throttle = .5; if (on > .94) { Go(Phase.Boostback); lastMiss = 1e99; } break; }       // three engines swing the booster round, as on the real one
            if (fine || dv < 9) { if (!fine) { fine = true; lastMiss = 1e99; aimDir = o.nose; } if (dv > 1.5) aimDir = o.nose; o.nose = aimDir; nextLook = 0; o.engines = 3; o.throttle = Math.Min(.8, Math.Max(.02, dv * s.mass / F3 / 1.2)); double rest = V3.Dot(s.nose, (e.Unit + up * .1).Unit); if (rest < .8 && dv > 1.5) o.throttle = 0; if (dv < .06 || dv < 1.5 && miss > lastMiss + 6 || dv < 12 && rest < .2) { togo = 0; Go(Phase.Coast); o.engines = 0; o.throttle = 0; } }     // the last few m/s on three engines, for a precise cut-off. If it went a little past, stop: the fins can fly that, chasing it burns the landing fuel
            else { o.engines = 13; o.throttle = on < .8 ? .1 : Math.Min(1, Math.Max(.06, dv * s.mass / F13 / 1.2)); } lastMiss = Math.Min(lastMiss, miss); break; }
        case Phase.Coast: Look(s, false); o.nose = vy > -60 ? up : -s.v.Unit; if (vy < 0 && q > 1.5) Go(Phase.Fins); break;
        case Phase.Fins: {
            Look(s, false); V3 back = -s.v.Unit, e = (Aim - hit).Off(back); double go = Math.Max(4, fall - 18), want = 5 * e.Mag / (go * go), sin = Math.Sqrt(want * s.mass / Math.Max(1, q * b.lift * Booster.LiftMach(mach))); o.nose = Tilt(back, -e, Math.Min(sin, .12));       // lean away from where it should go: the air pushes the other way
            if (height < lightAt + 1500) { double tb, u; V3 stop = Brake(s.r + s.v * .3, s.v, s.mass, Brakes, out tb, out u); if (stop.Mag - target.Mag <= slowFrom) { f13 = Brakes; Go(Phase.Landing13); } } break; }
        case Phase.Landing13: case Phase.Landing3: case Phase.Hold: {
            double h = height; bool slow = h < 50 || s.v.Mag < SlowSpeed + 4;
            if (phase == Phase.Landing13 && !slow) {       // aim the burn: throttle for the right height, lean for the right place
                if (clock >= nextLook) { nextLook = clock + .1; double tb, u, tb2; hit = Brake(s.r, s.v, s.mass, f13, out tb, out u); V3 h2 = Brake(s.r, s.v, s.mass, f13 * 1.04, out tb2, out u); double over = hit.Mag - target.Mag - slowFrom, slope = (h2.Mag - hit.Mag) / (f13 * .04); if (slope > 1) f13 = Math.Max(.15, Math.Min(1, f13 - Math.Max(-.1, Math.Min(.1, over / slope)))); fall = Math.Max(2.5, tb); miss = (Aim - hit).Off(Up).Mag; }
                V3 back = -s.v.Unit, e = (Aim - hit).Off(back); double go = Math.Max(5, fall), sin = 3 * e.Mag / (go * go) * s.mass / Math.Max(1, f13 * F13); o.nose = Tilt(back, e, Math.Min(sin, Math.Min(.17, .5 * f13 * F13 / Math.Max(1, q * b.lift * Booster.LiftMach(mach))))); o.engines = 13; o.throttle = f13; if (-vy < 0) Go(Phase.Landing3); break; }
            // swinging the engines to turn also shoves the booster sideways, the wrong way. The point "pivot" metres above the centre of mass doesn't feel that, so steer that point instead
            V3 off = (s.r - target).Off(up), vl = s.v.Off(up), po = off + s.nose.Off(up) * s.pivot, pv = vl + turn.Off(up) * s.pivot; double want = Speed(h), D = q * .8 * b.cda * Booster.DragMach(mach) / s.mass;
            if (off.Mag < 3) lined = true; else if (off.Mag > 5 && h > 58) lined = false; if (!lined) want = Math.Min(want, h > 74 ? Math.Sqrt(2 * slowRate * (h - 74)) : Math.Max(-4, (h - 74) * .3)); else sum = (sum + off * dt).Cap(60);      // don't go in between the arms until it's lined up
            double ay = g + (h < 8 || want < 1 ? 0 : h < slowFrom ? slowRate : 3) + 1.2 * (-vy - want) - (vy < 0 ? D : 0); if (h <= 0) ay = g - .8 * vy - .5 * h; ay = Math.Max(.3 * g, ay);
            V3 wantV = (po * -.13 - sum * .006).Cap(off.Mag > 40 ? 9 : 5), al = ((wantV - pv) * .45).Cap((off.Mag > 15 ? .2 : .12) * ay), a = up * ay + al; o.nose = a.Unit; double thrust = a.Mag * s.mass;
            if (phase == Phase.Landing13 && thrust < .97 * F3) Go(Phase.Landing3); else if (phase != Phase.Landing13 && thrust > 1.05 * F3 && -vy > want + 2.5) Go(Phase.Landing13);
            o.engines = phase == Phase.Landing13 ? 13 : 3; o.throttle = Math.Max(0, Math.Min(1, thrust / (o.engines == 13 ? F13 : F3))); o.closeArms = h < 14 && off.Mag < 2.5;
            if (phase == Phase.Landing3 && h < 1.5) Go(Phase.Hold); if (phase == Phase.Hold && h > 6) Go(Phase.Landing3); break; }
        }
        return o;
    }
    public Guide Copy() { var g = (Guide)MemberwiseClone(); g.b = b.Copy(); return g; }
    /// Flies the rest of the way as a calculation, for when the booster is too far away for KSP to simulate it. Same guidance, simpler booster: it can lean at 6 degrees a second.
    public bool Finish(Craft s, out double time, out double left) {
        s.pivot = 0; const double dt = .05; double arms = 0; time = 0; double q; while (time < 1200) {
            Order o = Step(s, dt); time += dt; if (phase == Phase.Lost) break; arms = Math.Max(0, Math.Min(1, arms + (o.closeArms ? dt : -dt) / 5)); if ((arms >= 1 || !towerCatch) && InReach(s)) { phase = Phase.Caught; break; }
            V3 c = V3.Cross(s.nose, o.nose); double ang = Math.Atan2(c.Mag, V3.Dot(s.nose, o.nose)), step = Math.Min(ang, .105 * dt); if (ang > 1e-6) { V3 side = o.nose.Off(s.nose); if (side.Mag < 1e-6) side = V3.Cross(s.nose, s.r).Mag > 1e-6 ? V3.Cross(s.nose, s.r) : new V3(s.nose.y, -s.nose.x, 0); s.nose = (s.nose * Math.Cos(step) + side.Unit * Math.Sin(step)).Unit; }
            double h = s.r.Mag - w.radius; Air A = h < w.top ? w.air(h) : new Air { sound = 300 }; V3 a = Accel(s.r, s.v, s.mass, 0, out q); if (q > 0) { V3 vu = s.v.Unit, vp = vu.Off(s.nose); double sn = vp.Mag, M = s.v.Mag / A.sound; a = a - vu * (q * .8 * (b.cda + Booster.SideCda * sn) * Booster.DragMach(M) / s.mass) - vp.Unit * (sn < .7 ? q * b.lift * Booster.LiftMach(M) * sn * sn / s.mass : 0); }
            double F = o.engines == 0 ? 0 : b.Thrust(o.engines, A.p) * o.throttle, use = Math.Min(s.prop, F / (b.Isp(A.p) * G0) * dt); a = a + s.nose * (F / s.mass); s.prop -= use; s.mass -= use; s.v = s.v + a * dt; s.r = s.r + s.v * dt; }
        left = s.prop; return phase == Phase.Caught;
    }
    public double still = 1.5, upright = .996;                                                // what the catch accepts: m/s, and the cosine of the lean. The damped arms take more
    public bool InReach(Craft s) { V3 up = Up; return height < .4 && height > -1.6 && (s.r - target).Off(up).Mag < tol && s.v.Mag < still && V3.Dot(s.nose, up) > upright; }
}
/// The arms' shock absorber: starts with the booster's own movement and brings it to rest without a jolt or a bounce. Three for position, three for lean.
public class Damper {
    public V3 p, v, lean, spin; public double rate = 1.2; public double peak, sink;           // peak: hardest pull, m/s2. sink: furthest drop, m
    public void Step(double dt) { V3 a = p * (-rate * rate) - v * (2 * rate), b = lean * (-rate * rate) - spin * (2 * rate); peak = Math.Max(peak, a.Mag); v = v + a * dt; p = p + v * dt; spin = spin + b * dt; lean = lean + spin * dt; sink = Math.Min(sink, p.y); }
    public bool Still { get { return p.Mag < .01 && v.Mag < .01 && lean.Mag < .001 && spin.Mag < .001; } }
}
/// Points the booster: works out pitch, yaw and roll commands (-1..1) from the turn still to make, the spin and the turning force available.
public static class Attitude {
    public static V3 Command(V3 err, V3 rate, V3 inertia, V3 torque) { return new V3(One(err.x, rate.x, inertia.x, torque.x), One(err.y, rate.y, inertia.y, torque.y), One(err.z, rate.z, inertia.z, torque.z)); }
    static double One(double e, double w, double I, double T) { if (T <= 1e-6 || I <= 1e-6) return 0; double a = T / I, s = Math.Abs(e), k = Math.Min(1.5, Math.Sqrt(a) * 2.6 + .15), want = Math.Sign(e) * Math.Min(k * s, Math.Min(.35, Math.Sqrt(a * s))); return Math.Max(-1, Math.Min(1, (want - w) * 2.5 * k * I / T)); }
    /// Turn (axis times angle) that brings nose onto want, plus roll that brings side onto wantSide.
    public static V3 Error(V3 nose, V3 want, V3 side, V3 wantSide) {
        V3 c = V3.Cross(nose, want); double s = c.Mag, k = V3.Dot(nose, want), ang = Math.Atan2(s, k); V3 e = s > 1e-6 ? c * (ang / s) : k < 0 ? side * Math.PI : new V3(0, 0, 0);
        if (k > .8) { V3 a = side.Off(nose).Unit, b = wantSide.Off(nose).Unit; e = e + nose * Math.Atan2(V3.Dot(V3.Cross(a, b), nose), V3.Dot(a, b)); } return e;
    }
}
}
