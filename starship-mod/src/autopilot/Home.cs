// Starship's way home from orbit to a chosen spot: when to brake, how to steer the belly-first fall, and the landing burn onto the spot. Plain maths, no KSP.
// Real burns only: the ship pays for the braking burn and the landing with its own fuel, and nothing is moved by hand.
// Steering is the real idea: the nose stays about 65 degrees off the airflow, so the belly makes lift. Rolling that lift left or right moves the landing point sideways, and raising or lowering the nose moves it nearer or further.
using System;
namespace StarshipAutopilot {
public enum Way { None, Wait, Turn, Brake, Coast, Fall, Land }
public class Home {
    public World w; public Way way = Way.None; public V3 goal, away; public bool arms;         // goal: where the ship's foot should end up, from the planet's centre, in the axes of this moment. arms: a tower catches it there; away: level, away from that tower
    public double burnAt = -1, sideMiss, miss = -1, wait, brakeV, low; public string why = ""; public double kD = 1, kL = 1, alpha, bank, stopAt = 1500, cap; double nextLook, lastMiss = 1e99, clockOld; V3 vOld; bool hasOld; double lookAlpha, lookBank;
    public static double Deep = 0;       // how low the braking burn aims, as a share of the air's height. Higher than this, the ship's own lift makes it skip off the air and come round again
    public Home(World w) { this.w = w; low = w.radius + Deep * w.top; }
    static double Clamp(double x, double a, double b) { return x < a ? a : x > b ? b : x; }
    public static V3 Turn(V3 v, V3 k, double a) { return v * Math.Cos(a) + V3.Cross(k, v) * Math.Sin(a) + k * (V3.Dot(k, v) * (1 - Math.Cos(a))); }
    /// Drag area and lift area, m2, for this much nose angle and Mach number. Fitted to KSP's log of the return on 2026-12-31 (326 t, 67 km down to 4 km); kD and kL correct them during the fall.
    public static double Drag(double a, double M) { double c = Math.Cos(a), b = M < .75 ? 225 : M < .9 ? 225 + (M - .75) * 600 : M < 1.1 ? 315 + (M - .9) * 650 : M < 1.4 ? 445 - (M - 1.1) * 170 : M < 2 ? 394 - (M - 1.4) * 230 : 256; return b * (1 - .95 * c * c); }
    public static double Lift(double a, double M) { double k = M < 1.5 ? 45 : M < 2.4 ? 45 + (M - 1.5) * 20 : M < 4 ? 63 + (M - 2.4) * 71 : 176; return k * Math.Sin(2 * a); }
    /// Nose angle off the airflow at this speed: 65 degrees while it's hot, lying flat by 450 m/s. "more" is the steering.
    static double Lean(double sp, double more) { double k = Clamp((sp - 450) / 750, 0, 1); return (90 - (25 - more * 57.29578) * k) / 57.29578; }
    V3 Pull(V3 r, V3 v, double m, double a, double roll, out double q) {
        double R = r.Mag, h = R - w.radius; V3 acc = r * (-w.mu / (R * R * R)) - 2 * V3.Cross(w.spin, v) - V3.Cross(w.spin, V3.Cross(w.spin, r)); q = 0; if (h >= w.top) return acc;
        Air A = w.air(h); double s = v.Mag, M = s / A.sound; q = .5 * A.rho * s * s / 1000; if (q < 1e-7) return acc; V3 d = v / s; acc = acc - d * (q * kD * Drag(a, M) / m); V3 up = (r / R).Off(d); if (up.Mag > .02 && a < 1.5707) acc = acc + Turn(up.Unit, d, roll) * (q * kL * Lift(a, M) / m); return acc;
    }
    /// Falls from here with the same steering all the way, to a height above sea level. Where that brings it down, and when: the flip and the landing burn are flown ahead too.
    public bool Fall(V3 r, V3 v, double m, double more, double roll, double stop, out V3 at, out double t) {
        t = 0; at = r; double q, end = w.radius + stop; while (t < 6000) {
            double h = r.Mag - w.radius, sp = v.Mag, dt = h > w.top ? 5 : h > .75 * w.top ? 2 : sp > 450 ? 1 : .5; if (h > w.top && V3.Dot(r, v) < 0) dt = Clamp((h - w.top) / Math.Max(1, -V3.Dot(r, v) / r.Mag) * .5, .5, 5);
            V3 a = Pull(r, v, m, Lean(sp, more), roll, out q), r1 = r + v * dt + a * (.5 * dt * dt), v1 = v + a * dt, b = Pull(r1, v1, m, Lean(v1.Mag, more), roll, out q); v = v + (a + b) * (.5 * dt);
            if (r1.Mag <= end) { double k = Clamp((r.Mag - end) / Math.Max(1e-6, r.Mag - r1.Mag), 0, 1); at = r + (r1 - r) * k; t += k * dt; V3 u = at.Unit; double vy = Math.Max(40, -V3.Dot(v, u)); double took; carry = burn.Carry(u, Math.Max(0, at.Mag - goal.Mag), v.Off(u), vy, m, (flat ? heading : v.Off(u)).Off(v.Unit).Unit, out took); at = at + carry; return true; } r = r1; t += dt; if (h > 40 * w.top) return false; } return false;
    }
    /// The speed change that brings the low point down to "low", backwards along the path. Metres a second.
    public double Need(V3 r, V3 vi) { double lo = 0, hi = vi.Mag * .8; for (int i = 0; i < 40; i++) { double x = (lo + hi) / 2; if (Lowest(r, vi * (1 - x / vi.Mag)) > low) lo = x; else hi = x; } return hi; }
    double Lowest(V3 r, V3 vi) { double e = V3.Dot(vi, vi) / 2 - w.mu / r.Mag, a = -w.mu / 2 / e, hh = V3.Cross(r, vi).Mag; return a * (1 - Math.Sqrt(Math.Max(0, 1 - hh * hh / (w.mu * a)))); }
    static double Angle(V3 a, V3 b, V3 n) { double x = Math.Atan2(V3.Dot(V3.Cross(a, b), n), V3.Dot(a, b)); return x < 0 ? x + 2 * Math.PI : x; }
    /// Looks ahead through up to a day and a bit of orbits for the first pass that comes near enough to the spot, and sets the moment to brake.
    public bool Plan(V3 r, V3 v, double m, double now) {
        why = ""; burnAt = -1; V3 sp = w.spin, k = sp.Unit; double W = sp.Mag, day = 2 * Math.PI / Math.Max(1e-9, W); V3 vi = v + V3.Cross(sp, r), n = V3.Cross(r, vi).Unit; double e = V3.Dot(vi, vi) / 2 - w.mu / r.Mag; if (e >= 0 || -w.mu / 2 / e > 1.6 * w.radius) { why = "Too high: first brake into a low orbit."; return false; }
        double year = 2 * Math.PI * Math.Sqrt(Math.Pow(-w.mu / 2 / e, 3) / w.mu), dt = year / 720, best = 1e99, theta, fly; V3 at, vb, a = r * (-w.mu / Math.Pow(r.Mag, 3)); if (!Try(r, vi, m, out theta, out fly, out at, n, 0)) { why = "Can't work out a way down from this orbit."; return false; }
        // how far lift can push the landing point sideways, from a sharp roll all the way down
        V3 x1, x2; double tt; vb = vi * (1 - Need(r, vi) / vi.Mag) - V3.Cross(sp, r); Fall(r, vb, m, 0, .9, stopAt, out x1, out tt); Fall(r, vb, m, 0, -.9, stopAt, out x2, out tt); cap = .3 * (x1 - x2).Mag;
        double last = 9, t = 0, first = 90; V3 p = r, u = vi; while (t < Math.Max(day * 1.15, 3 * year)) {
            V3 p1 = p + u * dt + a * (.5 * dt * dt), a1 = p1 * (-w.mu / Math.Pow(p1.Mag, 3)); u = u + (a + a1) * (.5 * dt); p = p1; a = a1; t += dt; if (t < first) continue;
            V3 G = Turn(goal, k, W * (t + fly)); double d = Angle(p, G.Off(n), n) - theta; if (d > Math.PI) d -= 2 * Math.PI; if (d < -Math.PI) d += 2 * Math.PI; double side = Math.Asin(Clamp(V3.Dot(G.Unit, n), -1, 1)) * w.radius;
            if (last > 0 && d <= 0 && last < .5) { if (Math.Abs(side) < Math.Abs(best)) best = side; if (Math.Abs(side) < cap) { burnAt = now + t + d / (last - d + 1e-12) * dt; sideMiss = side; break; } } last = d; }
        if (burnAt < 0) { why = "No pass comes near enough to Starbase: the closest is " + Math.Abs(best / 1000).ToString("F0") + " km to the side."; return false; }
        // sharpen it: fly the whole way down from that moment and move the moment by what's left over
        for (int i = 0; i < 6; i++) { double T = burnAt - now; Coast(r, vi, T, out p, out u); if (!Try(p, u, m, out theta, out fly, out at, n, 0)) break; V3 G = Turn(goal, k, W * (T + fly)); double d = Angle(p, G.Off(n), n) - theta; if (d > Math.PI) d -= 2 * Math.PI; double dT = d / (2 * Math.PI) * year; burnAt += dT; if (Math.Abs(dT) < .05) break; }
        Coast(r, vi, Math.Max(0, burnAt - now), out p, out u); brakeV = Need(p, u); return true;
    }
    void Coast(V3 r, V3 vi, double T, out V3 p, out V3 u) { p = r; u = vi; int n = Math.Max(1, (int)(T / 4)); double dt = T / n; V3 a = p * (-w.mu / Math.Pow(p.Mag, 3)); for (int i = 0; i < n; i++) { V3 p1 = p + u * dt + a * (.5 * dt * dt), a1 = p1 * (-w.mu / Math.Pow(p1.Mag, 3)); u = u + (a + a1) * (.5 * dt); p = p1; a = a1; } }
    // braking here all at once: the angle flown from there to the landing, seen from the stars, and the time
    bool Try(V3 p, V3 u, double m, out double theta, out double fly, out V3 at, V3 n, double roll) { V3 ub = u * (1 - Need(p, u) / u.Mag); theta = 0; bool ok = Fall(p, ub - V3.Cross(w.spin, p), m, 0, roll, stopAt, out at, out fly); if (!ok) return false; V3 A = Turn(at, w.spin.Unit, w.spin.Mag * fly); theta = Angle(p, A.Off(n), n); return true; }
    // lift is planned a little low until it's measured: too much is easy to lose on the way, too little can't be made up
    public void Start() { way = Way.Wait; burnAt = -1; alpha = bank = 0; kD = 1; kL = .88; nextLook = 0; hasOld = flat = false; lastMiss = 1e99; waited = 0; }
    /// One step. True while this part of the flight is its business; the flip and landing burn use Aim().
    public bool Go(Flight s, ShipOrder o) {
        V3 up = s.r.Unit, vi = s.v + V3.Cross(w.spin, s.r), d = s.v.Unit; double h = s.r.Mag - w.radius, now = s.time, sp = s.v.Mag, q; o.aim = true; o.throttle = 0; o.engines = -1; stopAt = goal.Mag - w.radius + Math.Max(300, o.flipAt); double dt = now - clockOld; clockOld = now;
        if (way == Way.Wait) {
            if (burnAt < 0 && !Plan(s.r, s.v, s.mass, now)) { way = Way.None; return false; }
            wait = burnAt - now; o.step = Step.Ready; o.wait = wait; o.nose = -vi.Unit; o.belly = -up; if (wait < 100) { if (wait > 25 && lastMiss > 1e98 && wait < 95) { lastMiss = 1e90; Plan(s.r, s.v, s.mass, now); if (burnAt < 0) { way = Way.None; return false; } } way = wait < 60 ? Way.Turn : way; } return true;
        }
        if (way == Way.Turn) { wait = burnAt - now; o.step = Step.Ready; o.wait = wait; o.nose = -vi.Unit; o.belly = -up; o.now = true; if (wait <= s.mass * brakeV / Math.Max(1, s.f3 * .7) / 2 && V3.Dot(s.nose, o.nose) > .995) { way = Way.Brake; lastMiss = 1e99; nextLook = 0; } else if (wait < -40) { why = "Missed the moment to brake: looking for the next one."; Start(); } return true; }
        if (way == Way.Brake) {      // brake until the way down ends at the spot; stop short of a second burn
            o.step = Step.Brake; o.nose = -vi.Unit; o.belly = -up; V3 at; double t, l = Lowest(s.r, vi), over = 1e9; if (l < low + .25 * w.top && Fall(s.r, s.v, s.mass, 0, 0, stopAt, out at, out t)) { over = Along(at, s.r, vi); fallFor = t; }
            miss = Math.Abs(over); if (over <= 0 || l < low - .15 * w.top) { way = Way.Coast; o.throttle = 0; return true; }
            double rate = lastMiss < 1e8 && dt > 0 && lastMiss > over ? over / ((lastMiss - over) / dt) : 99; lastMiss = over; o.engines = 3; o.throttle = V3.Dot(s.nose, o.nose) < .97 ? 0 : Clamp(rate / 2.5 * Math.Max(.05, s.throttle), .03, .7); return true;
        }
        if (h < w.top) Measure(s, dt); vOld = s.v; hasOld = h < w.top; V3 hit; double tt;
        if (way == Way.Coast && h < w.top * .98 && V3.Dot(s.v, up) < 0) way = Way.Fall;
        if (now >= nextLook) { nextLook = now + (sp < 700 ? .5 : 1); if (Fall(s.r, s.v, s.mass, alpha, bank, stopAt, out hit, out tt)) { fallFor = tt; miss = (goal.Unit * hit.Mag - hit).Off(goal.Unit).Mag; if (sp > 480) Steer(s, hit, tt); } }
        if (sp > 480 || way == Way.Coast) {
            double step = Math.Max(0, Math.Min(dt, 1)); lookAlpha += Clamp(alpha - lookAlpha, -.02 * step, .02 * step); lookBank += Clamp(bank - lookBank, -.09 * step, .09 * step); o.step = Step.Entry; double a = Lean(sp, lookAlpha); V3 side = up.Off(d); if (side.Mag < .05) side = s.nose.Off(d); side = Turn(side.Unit, d, lookBank); o.nose = (d * Math.Cos(a) + side * Math.Sin(a)).Unit; o.belly = d.Off(o.nose).Unit; return true;
        }
        // lying flat, falling nearly straight down: dip the nose towards where it should go, or lift it to go backwards
        o.step = Step.Flop; way = Way.Fall; { flat = true; heading = s.nose; Fall(s.r, s.v, s.mass, 0, 0, stopAt, out hit, out tt); V3 aim = goal.Unit * hit.Mag, e = (aim - hit).Off(up), side = s.nose.Off(d).Unit; double T = Math.Max(6, tt); V3 want = e * (3 / (T * T)); Air A = w.air(Math.Max(0, h)); q = .5 * A.rho * sp * sp / 1000; double M = sp / A.sound, most = q * kL * Lift(Math.PI / 4, M) / s.mass, along = V3.Dot(want, side); miss = e.Mag;
            double tilt = .5 * Math.Asin(Clamp(along / Math.Max(1e-3, most), -.5, .5)); V3 way2 = (aim - hit + carry).Off(d); if (way2.Mag > 60) { V3 c = V3.Cross(side, way2.Unit); double ang = Math.Atan2(V3.Dot(c, d), V3.Dot(side, way2.Unit)); side = Turn(side, d, Clamp(ang, -.35, .35)).Unit; }
            o.nose = (d * Math.Sin(tilt) + side * Math.Cos(tilt)).Unit; o.belly = d.Off(o.nose).Unit; }
        return true;
    }
    public double fallFor; public Burner burn; bool flat; V3 heading, carry;       // carry: how far the flip and the landing burn take it sideways
    double Along(V3 at, V3 r, V3 vi) { V3 fwd = V3.Cross(V3.Cross(r, vi).Unit, at.Unit).Unit; return V3.Dot(at - goal.Unit * at.Mag, fwd); }        // plus: past the spot
    // how the real drag and lift compare with the figures above
    void Measure(Flight s, double dt) {
        if (!hasOld || dt <= 0 || dt > .5) return; double q; V3 free = Pull(s.r, s.v, s.mass, Math.PI / 2, 0, out q); Air A = w.air(s.r.Mag - w.radius); double sp = s.v.Mag, M = sp / A.sound, a = Math.Acos(Clamp(V3.Dot(s.nose, s.v / sp), -1, 1)); if (q < .15 || a < .7 || a > 2) return; V3 d = s.v / sp; double full = q * kD * Drag(Math.PI / 2, M) / s.mass; free = free + d * full;
        V3 dv = (s.v - vOld) / dt - free, side = s.nose.Off(d).Unit; double D = -V3.Dot(dv, d) * s.mass / q / Drag(a, M), k = Math.Min(1, dt / (q < 1 ? 8 : 3)); kD += (Clamp(D, .4, 2.5) - kD) * k; double li = Lift(a, M); if (li > 40) { double L = V3.Dot(dv, side) * s.mass / q / li; kL += (Clamp(L, .3, 3) - kL) * k; }
    }
    // three falls: as steered now, with the nose a little different, with the roll a little different; then solve for no miss
    void Steer(Flight s, V3 hit, double t) {
        V3 u = goal.Unit, n = V3.Cross(s.r, s.v).Unit, f = V3.Cross(n, u).Unit, l = V3.Cross(u, f), h1, h2; double t1, da = alpha > .1 ? -.05 : .05, db = bank > .4 ? -.15 : .15; if (!Fall(s.r, s.v, s.mass, alpha + da, bank, stopAt, out h1, out t1) || !Fall(s.r, s.v, s.mass, alpha, bank + db, stopAt, out h2, out t1)) return;
        V3 e = goal.Unit * hit.Mag - hit; double ex = V3.Dot(e, f), ey = V3.Dot(e, l), a = V3.Dot(h1 - hit, f) / da, b = V3.Dot(h2 - hit, f) / db, c = V3.Dot(h1 - hit, l) / da, g = V3.Dot(h2 - hit, l) / db, soft = 2e6 / Math.Max(1, t); double aa = a * a + c * c + soft, bb = b * b + g * g + soft, ab = a * b + c * g, x = a * ex + c * ey, y = b * ex + g * ey, det = aa * bb - ab * ab; if (Math.Abs(det) < 1e-3) return;
        double dA = Clamp((bb * x - ab * y) / det, -.12, .12), dB = Clamp((aa * y - ab * x) / det, -.35, .35); alpha = Clamp(alpha + .7 * dA, -.14, .26); bank = Clamp(bank + .7 * dB, -1.05, 1.05);
    }
    // near the ground but not over the spot yet: wait at 25 m (50 m above a tower's arms) while there's fuel for it
    double waited; public bool Early(Flight s) { V3 u = goal.Unit; double off = (s.r - goal).Off(u).Mag; if (s.prop < (arms ? 6 : 12) && off < 150 || !arms && (waited > 30 || off > 150) || off < (arms ? 1.2 : 5) && s.v.Off(u).Mag < (arms ? 1 : 2)) return false; waited += .02; return true; }
    // the last 100 m: gently, so it ends upright. Further off it crosses faster, up to 25 m/s, because hovering costs more than a tonne a second
    public V3 Settle(V3 r, V3 v) { V3 u = goal.Unit, off = (r - goal).Off(u); miss = off.Mag; return ((off * -.22).Cap(Cross(off.Mag)) - v.Off(u)) * .55; }
    static double Cross(double off) { return Clamp(Math.Sqrt(1.1 * off), 6, 25); }
    /// Not enough fuel left to hover across to the tower: "lost" asks for a landing on the ground right here.
    public bool lost; public void Reach(Flight s, double g, double ve) { if (!arms || lost) return; double off = (s.r - goal).Off(goal.Unit).Mag; if (off < 60) return; double t = off / (.75 * Cross(off)) + 20; if (s.prop < t * s.mass * g / ve * 1.05 + 4) { lost = true; why = "Not enough fuel to reach the tower: landing on the ground here."; } }
}
}
