// Starship's own guidance: what to do at every moment from launch to landing. Plain maths, no KSP, shared by the game and the test flights.
// The same answer is used two ways: the HUD shows it to the person flying (the dot to follow, the throttle, the next step), or the autopilot follows it.
// The way down copies the real order: heat shield first, belly flop, engines lit for the flip, tail-first burn. Asked to fly home, Home.cs chooses the moment to brake and steers all of it to a spot at Starbase; otherwise it lands where the fall takes it.
using System;
namespace StarshipAutopilot {
public enum Step { Pad, Up, Lean, Raise, Coast, Orbit, InOrbit, Ready, Brake, Entry, Flop, Flip, Burn, Down, NoAir }
public struct Flight { public V3 r, v, nose, belly; public double mass, prop, thrust, ve, f3, f6, ve3, height, spinUp, throttle, cda, low3, low6; public bool booster, ground; public double time; }   // low3/low6: the same at the ground. thrust/ve: what's lit now, flat out. f3/f6: three or six ship engines here, kN. height: feet above ground. cda: drag area lying flat, m2. spinUp: turning speed gained each second, rad/s2
public class ShipOrder { public V3 nose, belly; public bool aim, tooHeavy, now; public double throttle, wait = -1, flipAt, low, high; public int engines = -1; public Step step; }
/// The landing burn's figures: thrust at any height, how hard the ship can slow down there, the speed to have at each height, and where the burn carries it sideways.
public class Burner {
    public World w; public double low, vac, m, g, ve = 3200, swing = 4, ground, off, v0 = 1.5, share = .95; double sea; double[] sq = new double[1]; const double dh = 20;
    World tableOf; Air[] table; double setAt = -1e9; int setN; bool setArms;
    /// The air at a height, from a table every 100 m up to 60 km: the game's own answer is slow to ask thousands of times a second.
    Air At(double h) {
        if (tableOf != w) { tableOf = w; table = new Air[601]; for (int i = 0; i < 601; i++) table[i] = i * 100 < w.top ? w.air(i * 100) : new Air { sound = 300 }; }
        double x = h / 100; int k = (int)x; if (k >= 600) return h < w.top ? w.air(h) : table[600]; Air A = table[k], C = table[k + 1]; x -= k; return new Air { p = A.p + (C.p - A.p) * x, rho = A.rho + (C.rho - A.rho) * x, sound = A.sound + (C.sound - A.sound) * x };
    }
    /// Forces on the ship tail first with engines lit, m2 of area (times air pressure in kPa gives kN). b: angle between the tail and the way it flies. Side: pushes the nose's lean back, thrust included in steering against it. From the recording of 2026-12-31, second flight, 5 km down to 200 m, 389 to 300 t.
    public static double Side(double b, double q) { return (330 * (b > .8 ? Math.Max(.2, Math.Sin(2 * b)) : Math.Sin(2 * b)) + 80 * Math.Sin(b)) * (1 + Math.Exp(-q / 2)); }
    public static double Drag(double b, double q) { double s = Math.Sin(b); return (70 + 170 * s * s) * (1 + .4 * Math.Exp(-q / 2)); }
    public void Set(World w, Flight s, int n, double g, double floor, bool arms) {
        if (this.w == w && s.time - setAt < .25 && s.time >= setAt && setN == n && setArms == arms && Math.Abs(ground - floor) < 1) return; this.w = w; setAt = s.time; setN = n; setArms = arms; m = s.mass; this.g = g; ve = s.ve3 > 100 ? s.ve3 : 3200; ground = floor; double now = n == 3 ? s.f3 : s.f6, l = n == 3 ? s.low3 : s.low6, h = s.r.Mag - w.radius; if (w.top <= 0 || l < 1) { low = vac = now; sea = 0; } else { sea = At(0).p; double x = h < w.top ? At(h).p / sea : 0; low = l; if (x < .9 || vac < low) vac = x < .99 ? Math.Max(l, l + (now - l) / (1 - x)) : l; }
        off = arms ? 50 : 0; v0 = arms ? Math.Sqrt(80) : 1.5; share = arms ? .9 : .95; int c = 600; if (sq.Length != c) sq = new double[c]; double y = v0 * v0; for (int i = 0; i < c; i++) { sq[i] = y; y += 2 * share * dh * Brake(Math.Sqrt(y), ground + off + i * dh); }
    }
    public double Thrust(double h) { return sea <= 0 ? low : low + (vac - low) * (1 - Math.Max(0, Math.Min(1, At(Math.Max(0, h)).p / sea))); }
    double Held(double v, double h) { return w.top <= 0 || h > w.top ? 0 : .5 * At(Math.Max(0, h)).rho * v * v / 1000 * 60 / m; }      // what the air alone takes off, m/s2, a little low
    public double Engines(double h) { return Math.Max(.5, Math.Min(7, .75 * (Thrust(h) / m - g))); }
    public double Brake(double v, double h) { return Math.Min(7, Engines(h) + Held(v, h)); }
    /// The part of that braking the engines have to do.
    public double Push(double v, double h) { return Math.Max(0, Brake(v, h) - Held(v, h)); }
    /// The downward speed to have at this height over the landing place.
    public double Want(double H) { double x = Math.Max(0, H - off) / dh; int i = (int)x; if (i >= sq.Length - 1) return Math.Sqrt(sq[sq.Length - 1]); return Math.Sqrt(sq[i] + (sq[i + 1] - sq[i]) * (x - i)); }
    /// Flies the flip and the burn ahead, engines straight against the motion, and says how far that carries the ship sideways. H: height to go, side: level speed, dn: falling speed, nose: now. t: how long.
    public V3 Carry(V3 u, double H, V3 side, double dn, double mass, V3 nose, out double t) {
        V3 at = new V3(0, 0, 0), n0 = nose; const double dt = .25; double end = Math.Max(off, 15), first = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, (u * dn - side).Unit)))), sw = first < .1 ? 0 : swing * Math.Min(1, first / 1.4); bool ease = first > 1.2; t = 0; while (t < 150 && H > end && dn > 3) {
            V3 v = side - u * dn; double V = v.Mag, h = ground + H, th; V3 back = v * (-1 / V), n = back; Air A = At(Math.Max(0, h)); double q = .5 * A.rho * V * V / 1000, F = Thrust(h);
            if (t < sw) { double k = t / sw; if (ease) k = k * k * (3 - 2 * k); V3 c = back.Off(n0); double all = Math.Atan2(c.Mag, V3.Dot(back, n0)); n = n0 * Math.Cos(all * k) + c.Unit * Math.Sin(all * k); }
            double up = V3.Dot(n, u), brake = Push(V, h); if (up < .85) th = Math.Min(.8, (Engines(h) + g) * mass / F); else th = Math.Max(0, Math.Min(1, (g + share * brake + 1.2 * (dn - Want(H))) * mass / F / Math.Max(.5, up)));
            V3 lean = n.Off(back); double b = Math.Atan2(lean.Mag, V3.Dot(n, back)); V3 a = n * (th * F / mass) + back * (q * Drag(b, q) / mass) - u * g; if (lean.Mag > .01) a = a - lean.Unit * (q * Side(b, q) / mass); side = side + a.Off(u) * dt; dn -= V3.Dot(a, u) * dt; at = at + side * dt; H -= dn * dt; mass -= th * F / ve * dt; t += dt; }
        return at + side * 2;
    }
}
public class ShipGuide {
    public World w; public Climb climb; public double orbit; public double push = 1; public Burner burn = new Burner(); public bool home, landing, burning, arms; int set;       // arms: count the slow last stretch into a tower's arms in the fuel to keep
    public Home ret;       // ret: the flight back to Starbase, when it's asked for
    public ShipGuide(World w, V3 r) { this.w = w; if (w.top > 0) { climb = new Climb(w, r); orbit = climb.orbit; } }
    public ShipOrder Go(Flight s) {
        var o = new ShipOrder { nose = s.nose, step = Step.NoAir }; V3 up = s.r.Unit; double h = s.r.Mag - w.radius, vy = V3.Dot(s.v, up), g = w.mu / s.r.Mag / s.r.Mag;
        if (climb == null) { if (s.ground) o.step = Step.Down; else if (vy < -5) Land(s, o, up, vy, g, true); return o; }
        if (ret != null) { burn.swing = SwingTime(s.spinUp); if (ret.burn != burn || ret.way < Way.Coast) burn.Set(w, s, s.f3 / s.mass > 1.9 * g ? 3 : 6, g, ret.goal.Mag - w.radius, ret.arms); ret.burn = burn; }
        climb.Ends(s.r, s.v, out o.low, out o.high); bool round = o.low > w.top * 1.02 && !(climb.leg == Leg.Insert && s.throttle > .03 && !home);      // clear of the air, and the last burn finished: at 97 % KSP still called it sub-orbital
        if (s.ground) { if (ret != null && ret.way == Way.Land) ret = null; if (s.booster || !landing) { o.step = Step.Pad; o.nose = up; o.aim = true; o.throttle = 1; home = false; if (!s.booster) { climb = new Climb(w, s.r); } } else o.step = Step.Down; return o; }
        if (landing && vy > 15 && s.throttle > .5 && s.ve * Math.Log(s.mass / Math.Max(1, s.mass - s.prop)) > Math.Sqrt(w.mu / s.r.Mag) - s.v.Mag) { landing = burning = home = false; ret = null; climb = new Climb(w, s.r); }      // taking off again, if there's fuel for orbit; if not it stays on the way down
        if (landing && !home && !burning && s.throttle > .3 && h > .6 * w.top) landing = false;      // lit late, still going for orbit
        if (!s.booster) { if (round) { home = true; landing = burning = false; } else if (home || vy < -30 && s.throttle < .02) landing = true; }
        if (ret != null && ret.way != Way.None && !s.booster) { if (ret.way < Way.Coast) { if (ret.Go(s, o)) return o; } else { landing = true; round = false; } }
        if (round && !s.booster) { o.step = Step.InOrbit; return o; }
        if (!landing) {
            climb.push = push; Order c = climb.Step(s.r, s.v, s.mass, s.thrust, s.ve, s.booster); o.nose = c.nose; o.throttle = c.throttle; o.aim = true; if (!s.booster) o.engines = 6; Leg l = climb.leg;
            o.step = l == Leg.Rise || l == Leg.Pad ? Step.Up : l == Leg.Turn ? Step.Lean : l == Leg.Raise ? Step.Raise : l == Leg.Coast ? Step.Coast : Step.Orbit; if (l == Leg.Coast) { o.wait = climb.wait; o.engines = -1; } if (l == Leg.Orbit) { o.throttle = 0; } return o;
        }
        Land(s, o, up, vy, g, false); return o;
    }
    /// Fuel to keep for coming home, tonnes: the braking burn out of orbit, then the flip and landing burn from the speed the belly flop settles to, with half as much again to spare.
    public double Reserve(Flight s, double low, double high) {
        if (w.top <= 0) return -1; double dry = s.mass - s.prop, g = w.mu / w.radius / w.radius, cda = s.cda > 50 ? s.cda : 240, keep = 40; Air A = w.air(1000); for (int i = 0; i < 4; i++) {
            double m = dry + keep * .6, F = s.low3 / m > 1.9 * g ? s.low3 : Math.Max(s.low6, 1.3 * g * m), brake = Math.Min(7, .75 * (F / m - g)), v = Math.Sqrt(2 * m * 1000 * g / (A.rho * cda)), t = v / Math.Max(.5, brake) + SwingTime(s.spinUp); double land = dry * (Math.Exp((v + g * t) * 1.5 / s.ve3) - 1), down = 0;
            if (!landing || low > .3 * w.top) { double top = Math.Max(w.top * 1.2, high < 1e8 ? high : 1e8), hi = w.radius + top, now = w.radius + Math.Max(low, w.top * 1.1), aim = w.radius + .3 * w.top; down = Math.Sqrt(w.mu * 2 * now / hi / (hi + now)) - Math.Sqrt(w.mu * 2 * aim / hi / (hi + aim)); down = (dry + land) * (Math.Exp(1.2 * down / s.ve3) - 1); } keep = land + down + (arms ? dry * (Math.Exp(g * 14 / s.ve3) - 1) : 0); } return keep;
    }
    // Height needed to flip and stop: the swing first, then braking as hard as the engines and the air allow at each height. It starts at the speed the fall will have settled to by then, so it asks again until height and speed agree.
    public double Room(double v0, double ground, double m, double g, double spinUp, double cda) {
        double H = 500; const double dt = .2; for (int i = 0; i < 8; i++) {
            Air A = w.air(Math.Max(0, ground + H)); double v = Math.Min(v0, 1.08 * Math.Sqrt(2 * m * 1000 * g / Math.Max(1e-6, A.rho * cda))), t = 0, y = 0, T = SwingTime(spinUp); while (t < 150 && v > 1.5) { double h = ground + H - y, k = Math.Min(1, t / T), th = Math.PI / 2 * (1 - k * k * (3 - 2 * k)), a = k < 1 ? Math.Min(.8 * burn.Thrust(h) / m, burn.Engines(h) + g) * Math.Cos(th) - g * (1 - .6 * Math.Sin(th)) : burn.Brake(v, h); v -= a * dt; y += v * dt; t += dt; } H = .5 * H + .5 * y; } return H;
    }
    static double SwingTime(double spinUp) { return Math.Max(3.5, 2.4 * Math.Sqrt(Math.PI / 2 / Math.Max(.02, spinUp))); }
    void Land(Flight s, ShipOrder o, V3 up, double vy, double g, bool noAir) {
        double sp = s.v.Mag, h = s.r.Mag - w.radius; V3 d = s.v.Unit, level = s.v.Off(up); o.aim = true;
        int n = burning && set > 0 ? set : s.f3 / s.mass > 1.9 * g ? 3 : 6; set = n; double F = n == 3 ? s.f3 : s.f6; o.tooHeavy = F / s.mass < 1.2 * g; if (o.tooHeavy) F = Math.Max(F, 1.2 * g * s.mass); double cda = s.cda > 50 ? s.cda : 240; bool there = ret != null && ret.way >= Way.Coast, arm = there && ret.arms;
        burn.swing = SwingTime(s.spinUp); burn.Set(w, s, n, g, there ? ret.goal.Mag - w.radius : h - s.height, arm); double brake = burn.Engines(h);
        o.flipAt = noAir ? 0 : Room(-vy, h - s.height, s.mass, g, s.spinUp, cda) * 1.1 + (arm ? 80 : 40);
        if (!burning && vy < -20 && sp < 400) { o.wait = (s.height - o.flipAt) / -vy; if (o.wait <= 0) burning = true; } if (noAir) burning = true;
        if (!burning) {
            o.step = sp > 450 ? Step.Entry : Step.Flop; o.throttle = 0; double a = (sp > 1200 ? 65 : sp > 450 ? 65 + 25 * (1200 - sp) / 750 : 90) * Math.PI / 180;      // nose this far off the direction of travel. 60 to 70 degrees is the range usually given for the real ship
            V3 side = up.Off(d); if (side.Mag < .35) side = s.nose.Off(d); if (side.Mag < .05) side = V3.Cross(d, new V3(d.y, -d.x, .3)); o.nose = (d * Math.Cos(a) + side.Unit * Math.Sin(a)).Unit; o.belly = d.Off(o.nose).Unit; if (ret != null && ret.way >= Way.Coast) ret.Go(s, o); return;
        }
        // tail first: lean against the drift, and slow down on a steady line to 1.5 m/s at the ground
        double H = Math.Max(0, s.height - 2), want = burn.Want(H), slow = burn.Push(sp, h); if (there && !ret.arms && H < 90 && ret.Early(s)) want = Math.Min(want, H > 25 ? Math.Sqrt(2 * 3 * (H - 25)) : (H - 25) * .3); double ay = g + (H > 1 && want > 1 ? .95 * slow : 0) + 1.2 * (-vy - want), upright = V3.Dot(s.nose, up);
        V3 push = level * -.45, spot = there ? ret.goal : up;
        if (arm) {      // into a tower's arms: slower, from a little way off the tower, and over the middle before the foot goes between them. Then down to rest where they close
            H = Math.Max(0, s.height - .3); ret.goal = spot + ret.away * (8 * Math.Max(0, Math.Min(1, (H - 60) / 70))); want = H > 50 ? burn.Want(H) : Math.Sqrt(1.6 * H) + .05; if (H > 35 && H < 100 && ret.Early(s)) want = Math.Min(want, (H - 50) * .4); ay = g + 1.2 * (-vy - want) + (H > 50 && want > 5 ? .9 * slow : H > .5 && want > .5 ? .8 : 0);
            if (upright > .95 && H < 600) o.belly = ret.away * (V3.Dot(s.belly, ret.away) < 0 ? -1 : 1);      // flaps out to the sides, over the arms
        }
        double q = w.top > 0 && h < w.top ? .5 * w.air(Math.Max(0, h)).rho * sp * sp / 1000 : 0;
        if (there && H > 100 && vy < -12) {
            // Fast: look where the burn would end with the engines straight against the motion, and lean from there. In thick air the air pushes harder on a leaning ship than the engines do, so it leans the other way; in between, neither wins and it doesn't lean at all.
            double T, power = Math.Max(.3, Math.Min(1, ay * s.mass / F)) * F, wins = power - 640 * q; V3 e = (ret.goal - s.r).Off(up) - burn.Carry(up, H, level, -vy, s.mass, s.nose, out T); ret.way = Way.Land; ret.goal = spot; ret.miss = e.Mag; T = Math.Max(8, T); V3 a = (e * (12 / (T * T))).Off(d), back = -d; double lean = Math.Abs(wins) < .3 * power ? 0 : Math.Max(-.3, Math.Min(.3, a.Mag * s.mass / wins)); o.nose = a.Mag < 1e-6 ? back : (back * Math.Cos(lean) + a.Unit * Math.Sin(lean)).Unit;
            double tip = V3.Dot(o.nose, up); if (tip < .9) o.nose = (up * .9 + o.nose.Off(up).Unit * .436).Unit; o.engines = n; o.step = upright < .85 ? Step.Flip : Step.Burn; o.now = upright < .85; o.throttle = o.step == Step.Flip ? Math.Min(.8, (brake + g) * s.mass / F) : Math.Max(.15, Math.Min(1, ay * s.mass / F / Math.Max(.5, upright))); return;
        }
        if (there) { ret.way = Way.Land; if (H > 3 || arm) push = ret.Settle(s.r, s.v); ret.goal = spot; ret.Reach(s, g, burn.ve); }
        V3 al = push.Cap((arm && H > 44 && H < 100 && level.Mag > 4 ? .3 : there && H < 100 ? H < 12 ? .05 : .14 : there && H > 200 ? .4 : .28) * Math.Max(g * .6, ay)); o.nose = (up * Math.Max(g * .6, ay) + al).Unit; o.engines = n; o.step = upright < .85 ? Step.Flip : Step.Burn; o.now = upright < .85; o.throttle = o.step == Step.Flip ? Math.Min(.8, (brake + g) * s.mass / F) : Math.Max(0, Math.Min(1, ay * s.mass / F / Math.Max(.5, upright)));
        if (vy > 3) o.throttle = 0;
    }
}
}
