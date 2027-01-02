// Test flights without KSP: a rigid 72 m booster with gimbals, wheels, grid fins, body lift and drag, flown by the same Core.cs as the game.
// mcs -out:sim.exe Core.cs Sim.cs && mono sim.exe [trace]
using System; using System.Collections.Generic; using StarshipAutopilot;
static class Sim {
    // Earth as Real Solar System 20.2 has it: size, gravity, one turn a day, air up to 140 km. Pressures are the US Standard Atmosphere's.
    static readonly double[] eh = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 14, 16, 18, 20, 24, 28, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 100, 110, 121.92, 140 }, ep = { 101.325, 89.95, 79.7, 70.47, 62.16, 54.69, 47.97, 41.95, 36.56, 31.74, 27.46, 20.34, 14.87, 10.77, 7.761, 5.613, 2.989, 1.625, 1.208, .5886, .2968, .1547, .0825, .04388, .0227, .01128, .005362, .002436, .001067, 4.569e-4, 1.927e-4, 8.121e-5, 3.53e-5, 8.14e-6, 2.4e-6, 1e-7 };
    static readonly double[] th = { 0, 8, 15, 21, 30, 42, 49.75, 60, 75, 91, 100, 110, 120, 140 }, tt = { 293, 250, 213, 213, 230, 258, 268, 247, 206, 191, 206, 256, 375, 560 };      // a warm day at 26 degrees north
    static double Line(double[] x, double[] y, double v) { int i = 1; while (i < x.Length - 1 && x[i] < v) i++; return y[i - 1] + (y[i] - y[i - 1]) * (v - x[i - 1]) / (x[i] - x[i - 1]); }
    static readonly double[] el = Array.ConvertAll(ep, Math.Log); static double Lat(bool earth) { return (earth ? 25.9966 : -5.23) * Math.PI / 180; } static double Ground(bool earth) { return earth ? 4 : 47; }
    static World Earth() { return new World { mu = 3.98600435e14, radius = 6371000, top = 140000, spin = new V3(0, 0, 2 * Math.PI / 86164.0989), air = h => { double T = Line(th, tt, h / 1000) + warm, p = Math.Exp(Line(eh, el, h / 1000)); return new Air { p = p, rho = p * 1000 / (287.05 * T), sound = Math.Sqrt(1.4 * 287.05 * T) }; } }; }
    static double warm = 0;
    static World Planet(bool earth) {
        if (earth) return Earth(); double R = 600000, g = 9.81, H = 5600; return new World { mu = g * R * R, radius = R, top = 70000, spin = new V3(0, 0, 2.9157e-4),
            air = h => { double T = h < 11000 ? 288 - 6.5e-3 * h : 217, p = 101.325 * Math.Exp(-h / H); return new Air { p = p, rho = p * 1000 / (287 * T), sound = Math.Sqrt(1.4 * 287 * T) }; } };
    }
    public class Case { public string name; public bool earth; public double alt, vh, vv, prop, heavy = 1, guess = 1, cdaTrue = 48, liftK = 1, azim = 90, wind = 0, cross = 0; public bool auto = false, hand = false; }
    static int calcBad; static V3 Rot(V3 v, V3 w) { double a = w.Mag; if (a < 1e-12) return v; V3 k = w / a; return v * Math.Cos(a) + V3.Cross(k, v) * Math.Sin(a) + k * (V3.Dot(k, v) * (1 - Math.Cos(a))); }
    static bool Fly(Case c, bool trace) {
        World w = Planet(c.earth); Booster b = c.earth ? new Booster { dry = 275, f1Sl = 2451.7, f1Vac = 2576.8, ispSl = 333, ispVac = 350 } : new Booster();
        double la = Lat(c.earth), comUp = 27; V3 up0 = new V3(Math.Cos(la), 0, Math.Sin(la)), east = new V3(0, 1, 0), north = V3.Cross(up0, east); V3 target = up0 * (w.radius + Ground(c.earth) + 6 + 33 + comUp);
        // booster starts downrange, flying east (azim), as at staging
        double az = c.azim * Math.PI / 180; V3 fwd = east * Math.Sin(az) + north * Math.Cos(az); double range = c.cross > 0 ? c.cross : c.vh * (c.earth ? 42 : 32); V3 up = (up0 + fwd * (range / w.radius)).Unit, r = up * (w.radius + c.alt); fwd = fwd.Off(up).Unit; V3 v = fwd * c.vh + up * c.vv;
        V3 nose = v.Unit, side = V3.Cross(nose, up).Unit, om = new V3(0, 0, 0); double prop = c.prop, dt = .02; var g = new Guide(w, b) { target = target, away = -north };
        double top = 0, far = 0, high = 0; double needed = g.FuelNeeded(r, v); if (c.auto) prop = needed; { double ft, fl; var gc = g.Copy(); bool fok = gc.Finish(new Craft { r = r, v = v, nose = nose, mass = b.dry + prop, prop = prop }, out ft, out fl); Console.Write("[calculated: {0,-6} {1,4:F0}s {2,4:F0} t left] ", gc.phase, ft, fl); if (fok == c.name.Contains("must fail")) calcBad++; } double start = prop, maxq = 0, t = 0, vig = 0, hig = 0, tig = 0; Phase last = Phase.Wait; double fin = 0, tilt = 0; V3 u = new V3(0, 0, 0); double minGap = 99; double arms = 0; var late = new Queue<Order>();
        for (; t < 900; t += dt) {
            double mass = b.dry + prop, I = (195000 + 300 * prop) * b.dry / 300 * c.heavy; var s = new Craft { r = r, v = v, nose = nose, mass = mass, prop = prop, pivot = c.guess * I / mass / comUp, sees = true, ground = r.Mag - w.radius - Ground(c.earth) - comUp }; Order o = g.Step(s, dt); if (c.hand) { bool shut = o.closeArms; late.Enqueue(o); if (late.Count > 20) o = late.Dequeue(); else o = late.Peek(); o.throttle = Math.Round(o.throttle * 20) / 20; o.closeArms = shut; }      // by hand: following the dot .4 s late, throttle in steps of 5 %
            if (g.phase != last) { if (trace) Console.WriteLine("  {0,6:F1}s {1,-10} alt {2,7:F0} m  speed {3,6:F0} m/s  miss {4,8:F0} m  fuel {5,5:F0} t  lateral {6:F1}", t, g.phase, r.Mag - w.radius, v.Mag, g.miss, prop, (r - target).Off(target.Unit).Mag); if (g.phase == Phase.Landing13 && last == Phase.Fins) { vig = v.Mag; hig = g.height; tig = t; } last = g.phase; }
            if (g.phase == Phase.Lost) break; arms = Math.Max(0, Math.Min(1, arms + (o.closeArms ? dt / 5 : -dt / 5))); if (arms >= 1 && g.InReach(s)) { g.phase = Phase.Caught; break; }
            double h = r.Mag - w.radius; Air A = h < w.top ? w.air(h) : new Air { sound = 300 }; V3 va = v + north * (c.wind * Math.Min(1, 1)) * (h < 20000 ? 1 : 0); double sp = va.Mag, q = .5 * A.rho * sp * sp / 1000, M = sp / A.sound; maxq = Math.Max(maxq, q); top = Math.Max(top, sp); far = Math.Max(far, (r - target).Mag); high = Math.Max(high, h);
            // forces
            double q2; V3 a = g.Accel(r, v, mass, 0, out q2); V3 vu = va.Unit; a = a - vu * (q * .8 * (c.cdaTrue + 536 * nose.Off(vu).Mag * .9) * Booster.DragMach(M) / mass);
            V3 vp = vu.Off(nose); double sn = vp.Mag; V3 lift = vp.Unit * (-q * b.lift * c.liftK * Booster.LiftMach(M) * sn * sn * 1.0 * (sn < .7 ? 1 : 0)); a = a + lift / mass;
            V3 torque = V3.Cross(nose * (36.5 - comUp), lift); double thr = 0;
            // turning: gimbals on the steering engines, wheels, fins
            double Ir = mass * 16; double F = o.engines == 0 ? 0 : b.Thrust(o.engines, A.p) * o.throttle; thr = F; prop -= F / (b.Isp(A.p) * Guide.G0) * dt; prop = Math.Max(0, prop);
            double gim = F * Math.Sin(8 * Math.PI / 180) * comUp, finT = V3.Dot(vu, nose) < -.5 ? q * 13.65 * .85 * 39 : 0; double avail = gim + 1500 + finT; V3 wantSide = east.Off(o.nose).Unit;
            V3 err = Attitude.Error(nose, o.nose, side, wantSide); V3 third = V3.Cross(nose, side); Func<V3, V3> loc = z => new V3(V3.Dot(z, side), V3.Dot(z, nose), V3.Dot(z, third)); double rollT = 1000 + F * .139 * 1.5 + finT / 39 * 6;
            V3 cmd = Attitude.Command(loc(err), loc(om), new V3(I, Ir, I), new V3(avail, rollT, avail)); double lag = Math.Min(1, dt * 6); u = u + (cmd - u) * lag;      // gimbals and fins take a moment
            torque = torque + side * (u.x * avail) + nose * (u.y * rollT) + third * (u.z * avail); V3 tl = loc(torque), al = new V3(tl.x / I, tl.y / Ir, tl.z / I); om = om + (side * al.x + nose * al.y + third * al.z) * dt; 
            V3 gd = Rot(nose, (side * u.x + third * u.z) * (-8 * Math.PI / 180)); a = a + gd * (F / mass); if (finT > 0) { V3 ft = V3.Cross(side * u.x + third * u.z, nose) * (finT / 39); a = a + ft / mass; }
            nose = Rot(nose, om * dt).Unit; side = Rot(side, om * dt).Off(nose).Unit; v = v + a * dt; r = r + v * dt; if (g.phase >= Phase.Landing13 && r.Mag - target.Mag < 63) minGap = Math.Min(minGap, 10.9 - 4.5 - Math.Abs(V3.Dot(r - target, east)));
            if (trace && Math.Abs(t % 5) < dt && g.phase >= Phase.Fins) Console.WriteLine("      {0:F0}s h {1:F0} v {2:F1} vy {3:F1} miss {4:F0} lat {5:F1} vl {6:F1} q {7:F1} tilt {8:F1} thr {9:F2}x{10}", t, g.height, v.Mag, V3.Dot(v, up0), g.miss, (r - target).Off(up0).Mag, v.Off(up0).Mag, q, Math.Acos(Math.Min(1, V3.Dot(nose, r.Unit))) * 57.3, o.throttle, o.engines);
        }
        bool ok = g.phase == Phase.Caught; Console.WriteLine("{0,-36} {1,-7} {2,4:F0}s  need {3,4:F0} t  start {4,4:F0}  left {5,4:F0} t  maxq {6,3:F0}  ignition {7,5:F0} m at {8,4:F0} m/s, burn {9,3:F0}s  gap {10:F1}, up to {12:F0} m/s, {13:F0} km high, {14:F0} km from the tower  {11}", c.name, ok ? "CAUGHT" : g.phase.ToString(), t, needed, start, prop, maxq, hig, vig, t - tig, minGap, g.why, top, high / 1000, far / 1000); return ok;
    }
    /// A whole automatic launch: Climb.cs flies the stack, the fuel check chooses the moment to separate, the ship goes on to orbit; the booster's flight home is then flown as a separate case.
    static Case Launch(bool earth, double cargo, double tilt = 0) {
        World w = Planet(earth); Booster b = earth ? new Booster { dry = 275, f1Sl = 2451.7, f1Vac = 2576.8, ispSl = 333, ispVac = 350 } : new Booster(); double la = Lat(earth), ship = (earth ? 100 : 180) + cargo, fuel = earth ? 1600 : 450, prop = earth ? 3650 : 1500, q, t = 0, dt = .05; V3 up0 = new V3(Math.Cos(la), 0, Math.Sin(la)), r = up0 * (w.radius + Ground(earth) + 80), v = new V3(0, 0, 0), nose = up0;
        double slF = earth ? 2451.7 : 1300, slI0 = earth ? 350 : 330, slI1 = earth ? 333 : 300, vF = earth ? 2697 : 1500, vI0 = earth ? 380 : 355, vI1 = earth ? 120 : 100; if (!earth) slF = 1300;
        var g = new Guide(w, b) { target = up0 * (w.radius + Ground(earth) + 66), away = new V3(up0.z, 0, -up0.x) }; var c = new Climb(w, r) { push = Climb.Push(w) }; V3 plane0 = Rot(c.normal, up0 * (tilt * Math.PI / 180)); double check = 0, need = 1e9, maxq = 0, sep = 0, worst = 0; Case back = null;
        for (; t < 6000; t += dt) {
            double h = r.Mag - w.radius, p = h < w.top ? w.air(h).p / 101.325 : 0, F, ve, m; bool on = back == null; if (on) { F = b.Thrust(33, p * 101.325); ve = b.Isp(p * 101.325) * Guide.G0; m = ship + fuel + b.dry + prop; } else { double f1 = 3 * slF / slI1 * slI0, i1 = slI0 + (slI1 - slI0) * p, f2 = 3 * vF, i2 = vI0 + (vI1 - vI0) * p, d1 = f1 / slI0, d2 = f2 / vI0; F = d1 * i1 + d2 * i2; ve = F / (d1 + d2) * Guide.G0; m = ship + fuel; }
            if (tilt != 0)
                c.Follow(Rot(plane0, w.spin * -t)); // a plane fixed among the stars
            Order o = c.Step(r, v, m, F, ve, on); maxq = Math.Max(maxq, c.q); if (c.leg == Leg.Orbit || fuel <= 0) break; double turn = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, o.nose)))), step = Math.Min(turn, .07 * dt); if (turn > 1e-6) nose = (nose * Math.Cos(step) + o.nose.Off(nose).Unit * Math.Sin(step)).Unit; if (t > 5) worst = Math.Max(worst, turn);
            F *= o.throttle; v = v + (g.Accel(r, v, m, on ? 45 : 40, out q) + nose * (F / m)) * dt; r = r + v * dt; if (on) prop -= F / ve * dt; else fuel -= F / ve * dt;
            if (on && t > check && h > .15 * w.top) { check = t + 1; need = g.FuelNeeded(r, v); if (need < 900 && prop <= need && h > .25 * w.top) { V3 u = r.Unit; sep = t; back = new Case { name = (earth ? "Earth" : "Kerbin") + " automatic launch, " + cargo + " t", earth = earth, alt = h, vh = v.Off(u).Mag, vv = V3.Dot(v, u), prop = prop, cross = Math.Acos(V3.Dot(u, up0)) * w.radius }; } }
            if (on && prop <= 0) break;
        }
        if (tilt != 0)
            OffPlane(tilt, V3.Cross(r, v + V3.Cross(w.spin, r)).Unit, c.normal);
        double low, high; c.Ends(r, v, out low, out high); bool ok = c.leg == Leg.Orbit && low > w.top * 1.1 && high < w.top * 2; if (!ok) calcBad++; Console.WriteLine("{0} automatic launch with {1} t of cargo: booster lets go at T+{2:F0} s, {3:F0} km; {4} at T+{5:F0} s, orbit {6:F0} x {7:F0} km, {8:F0} t of ship fuel left, hardest air {9:F0} kPa, furthest off its aim {10:F0} deg{11}", earth ? "Earth" : "Kerbin", cargo, sep, back == null ? 0 : back.alt / 1000, c.leg, t, low / 1000, high / 1000, fuel, maxq, worst * 57.3, ok ? "" : "  <-- NOT IN ORBIT"); return back ?? new Case { name = "never separated", prop = 0 };
    }
    /// The way down, flown by following the advice: belly flop, flip, burn. human: reacts .5 s late, throttle in steps of 5 %, turns gently.
    static bool Down(bool earth, double fuel, double cargo, double alt, double vh, bool human) {
        World w = Planet(earth); double dry = (earth ? 100 : 180) + cargo; if (fuel < 0) { double f = earth ? 2451.7 * 3 : 3900, all = f + (earth ? 852 * 3 : 1269), i = (dry + 40) * 230; fuel = Math.Round(new ShipGuide(w, new V3(w.radius, 0, 0)) { landing = true }.Reserve(new Flight { mass = dry, low3 = f, low6 = all, ve3 = AtGround(earth), spinUp = (.8 * f * .259 * 17 + 2000) / i }, 0, w.top)); } double prop = fuel, t = 0, dt = .02, q; V3 up0 = new V3(1, 0, 0), e = new V3(0, 1, 0), r = up0 * (w.radius + alt), v = e * vh - up0 * 60, nose = (e * .9 + up0 * .3).Unit, om = new V3(0, 0, 0); var acc = new Guide(w, new Booster()) { target = up0 * w.radius }; var sg = new ShipGuide(w, r); var late = new Queue<ShipOrder>(); double thr = 0, flip = -1, used = 0; ShipOrder o = null; Step last = Step.Pad; bool heavy = false;
        for (; t < 900; t += dt) {
            double h = r.Mag - w.radius, m = dry + prop; Air A = h < w.top ? w.air(h) : new Air { sound = 300 }; double pp = A.p / 101.325, one = earth ? 2576.8 + (2451.7 - 2576.8) * pp : 1430 - 130 * pp, vac = earth ? 2697 * (1 - .684 * pp) : 1500 * (1 - .718 * pp), f3 = 3 * one, f6 = f3 + 3 * vac, I = m * 230, gim = Math.Max(.3, thr) * f3 * .259 * 17 + 2000, w3 = 3 * Flow(earth, false), w6 = w3 + 3 * Flow(earth, true), ve = f3 / w3;
            double low = h - 20 * V3.Dot(nose, r.Unit) - 4; var n = sg.Go(new Flight { r = r, v = v, nose = nose, mass = m, prop = prop, thrust = f6, ve = f6 / w6, f3 = f3, f6 = f6, ve3 = ve, height = h - 22, spinUp = (.8 * f3 * .259 * 17 + 2000) / I, throttle = thr, cda = 390, time = t, low3 = earth ? 2451.7 * 3 : 3900, low6 = earth ? 2451.7 * 3 + 852 * 3 : 5169 }); late.Enqueue(n); if (late.Count > (human ? 25 : 1)) o = late.Dequeue(); else o = o ?? n; heavy |= n.tooHeavy;
            if (n.step != last) { if (n.step == Step.Flip) flip = h; last = n.step; } if (low <= 0 || low < .3) break;
            double want = o.engines > 0 ? o.throttle : 0; if (human) want = Math.Round(want * 20) / 20; thr += Math.Max(-dt * 1.5, Math.Min(dt * 1.5, want - thr)); double F = (o.engines == 6 ? f6 : f3) * thr; if (prop <= 0) F = 0;
            V3 c = V3.Cross(nose, o.nose); double ang = Math.Atan2(c.Mag, V3.Dot(nose, o.nose)), al = gim * (human ? .7 : 1) / I + 1e-6, wantW = Math.Min(human ? .35 : .5, Math.Min(ang * 1.2, Math.Sqrt(al * ang))); V3 ow = c.Unit * wantW, dw = (ow - om).Cap(al * dt); om = om + dw; nose = Rot(nose, om * dt).Unit;
            double sn = nose.Off(v.Unit).Mag, qd = .5 * A.rho * v.Mag * v.Mag / 1000, cda = 60 + 330 * sn; v = v + (acc.Accel(r, v, m, 0, out q) - v.Unit * (qd * cda / m) + nose * (F / m)) * dt; r = r + v * dt; double use = Lit(o, w3, w6) * thr * dt; prop = Math.Max(0, prop - use); used += use;
        }
        double vy = V3.Dot(v, r.Unit), side = v.Off(r.Unit).Mag, tilt = Math.Acos(Math.Min(1, V3.Dot(nose, r.Unit))) * 57.3; bool ok = vy > -5 && side < 2.5 && tilt < 8 && prop > 0; bool expect = !heavy; Console.WriteLine("ship landing {0}, {1} t of fuel, {2} t of cargo, {3}: flip at {4:F0} m, touches down at {5:F1} m/s, sideways {6:F1}, leaning {7:F0} deg, burnt {8:F0} t{9}{10}", earth ? "Earth" : "Kerbin", fuel, cargo, human ? "by hand" : "autopilot", flip, -vy, side, tilt, used, heavy ? ", HUD warned: too heavy" : "", ok ? "" : "  <-- CRASH"); return ok == expect || ok;
    }
    /// Exhaust speed of the sea-level engines at the ground, m/s.
    static double AtGround(bool earth) { return earth ? 3235 : 2942; }
    static double Lit(ShipOrder o, double three, double six) { return o.engines == 6 ? six : three; }
    /// Just the fuel the button asks for, t, for a catch by the tower with 0 or 50 t of cargo.
    static double Tight(bool earth, bool cargo) {
        if (cargo) return earth ? 42 : 110;
        return earth ? 25 : 64;
    }
    /// Fuel one ship engine burns flat out, t/s: the same at any height; only its push falls in thick air.
    static double Flow(bool earth, bool vac) {
        if (vac) return (earth ? 2697 / 3727.0 : 1500 / 3481.0);
        return earth ? 2576.8 / 3432 : 1430 / 3236.0;
    }
    /// KSP's own tables, Physics.cfg: Mach number or density times speed, multiplier, slope before, slope after.
    static readonly double[][] fast = {
        new[] { 5, .6, 0, 0 }, new[] { 10, .85, .02198264, .02198264 }, new[] { 14, .9, .007694946, .007694946 },
        new[] { 25, .95, 0, 0 } };
    static readonly double[][] thin = {
        new[] { 0, 4, 0, -2975.412 }, new[] { .0001, 3, -251.1479, -251.1479 }, new[] { .01, 2, -19.63584, -19.63584 },
        new[] { .1, 1.2, -.7846036, -.7846036 }, new[] { 1.0, 1, 0, 0 } };
    static double Curve(double[][] c, double x) {
        if (x <= c[0][0]) return c[0][1];
        for (int i = 1; i < c.Length; i++) {
            if (x > c[i][0]) continue;
            double w = c[i][0] - c[i - 1][0], k = (x - c[i - 1][0]) / w, k2 = k * k, k3 = k2 * k;
            return (2 * k3 - 3 * k2 + 1) * c[i - 1][1] + (k3 - 2 * k2 + k) * w * c[i - 1][3] + (3 * k2 - 2 * k3) * c[i][1]
                + (k3 - k2) * w * c[i][2];
        }
        return c[c.Length - 1][1];
    }
    /// How much more KSP's air brakes at high Mach numbers and in thin air than Home.Drag says.
    static double Extra(double M, double rv) { return kspAir ? Curve(fast, M) / .6 * Curve(thin, rv) : 1; }
    static bool kspAir = Environment.GetEnvironmentVariable("AIR") != "0";
    static double hill = double.Parse(Environment.GetEnvironmentVariable("HILL") ?? "0"); // height of the land further than 50 km from the towers, m
    /// What the height is measured from, m: the land below, or near the tower (as in Hud.cs) its arms.
    static double Under(V3 r, V3 goal, double land, double arms) {
        double off = (r - goal).Off(goal.Unit).Mag;
        if (off > 50e3 && hill > 0) return hill;
        return off > 5000 ? land : Math.Max(land, arms);
    }
    /// The two flights of 2026-12-31 that came down 1,000 km short, with KSP's own drag: 294 and 40 t of fuel. Then two
    /// that can't reach the tower, over land 2,290 m high: they must land softly there.
    static int Crash(bool arms, bool earth) {
        if (!arms || !earth) return 0;
        int bad = 0;
        foreach (var c in new[] { new[] { 294, 1.19, 1.1 }, new[] { 40, 1.05, 1.1 }, new[] { 650, 1.15, 1.1 } })
            if (!Return(true, 203e3, 1, c[0], 0, c[1], c[2], 0, false, true)) bad++;
        hill = 2290;
        foreach (var c in new[] { new[] { 294, 1.6, .8 }, new[] { 40, 1.7, .8 } })
            if (!Return(true, 203e3, 1, c[0], 0, c[1], c[2], 0, false, true)) bad++;
        hill = 0;
        return bad;
    }
    /// The real Earth, flattened as the mod Principia has it, and the finer bumps (J3, J4) the guidance isn't told of.
    const double J2 = 1.08262668e-3, J3 = -2.5324e-6, J4 = -1.6199e-6, Equator = 6378136.3;
    static bool bulges; // it is flattened
    static bool told = true; // and the guidance knows
    static V3 Bulge(World w, V3 r)
    {
        if (!bulges)
            return new V3(0, 0, 0);
        double d = r.Mag, k = w.mu / (d * d), e = Equator / d, s = r.z / d, s2 = s * s;
        V3 up = r / d, north = new V3(0, 0, 1);
        double two = k * J2 * e * e, three = k * J3 * e * e * e, four = k * J4 * e * e * e * e;
        V3 a = up * (two * 1.5 * (5 * s2 - 1)) - north * (two * 3 * s);
        a = a + up * (three * (4 * (2.5 * s2 * s - 1.5 * s) + s * (7.5 * s2 - 1.5))) - north * (three * (7.5 * s2 - 1.5));
        a = a - north * (four * (17.5 * s2 * s - 7.5 * s));
        return a + up * (four * (5 * (35 * s2 * s2 - 30 * s2 + 3) / 8 + s * (17.5 * s2 * s - 7.5 * s)));
    }

    static World Shaped(bool earth)
    {
        World w = Planet(earth);
        w.flat = bulges && told ? 1.5 * J2 * w.mu * Equator * Equator : 0;
        return w;
    }

    /// flat <flights> <seed> [blind]
    static int Flattened(string[] a)
    {
        told = a.Length < 4;
        return Flattened(int.Parse(a[1]), int.Parse(a[2]));
    }

    /// Ways home round a flattened Earth, from all kinds of low orbits, with waits of up to a day.
    static int Flattened(int n, int seed)
    {
        int bad = 0;
        bulges = true;
        for (int i = 0; i < n; i++)
        {
            var q = new Random(seed + i);
            double alt = 180e3 + 120e3 * q.NextDouble();
            double phase = 2 * Math.PI * q.NextDouble(), tilt = -12 + 24 * q.NextDouble(), fuel = 50 + 130 * q.NextDouble();
            if (!Return(true, Math.Round(alt), phase, Math.Round(fuel), 0, .95 + .2 * q.NextDouble(), .85 + .3 * q.NextDouble(), tilt, false, true))
                bad++;
        }
        bulges = false;
        return bad;
    }

    /// Starship's whole way home from orbit: waits, brakes, steers the entry, flips and lands on the spot. kd, kl: how wrong our drag and lift figures are.
    static bool Return(bool earth, double alt, double phase, double fuel, double cargo, double kd, double kl, double tiltDeg, bool trace, bool arms = false, double kn = 1) {
        World w = Shaped(earth); double dry = (earth ? 100 : 180) + cargo, prop = fuel, la = Lat(earth), t = 0, q, vm = 0; V3 k = new V3(0, 0, 1), up0 = new V3(Math.Cos(la), 0, Math.Sin(la)), east = new V3(0, 1, 0), goal = up0 * (w.radius + Ground(earth) + (arms ? 60.9 : 0)), home = goal, away = -k.Off(up0).Unit, n0 = V3.Cross(up0, Home.Turn(east, up0, tiltDeg * Math.PI / 180)).Unit;
        V3 r = Home.Turn(up0, n0, phase) * (w.radius + alt), v = V3.Cross(n0, r).Unit * Math.Sqrt(w.mu / r.Mag) - V3.Cross(w.spin, r), nose = v.Unit, om = new V3(0, 0, 0), belly = -r.Unit; var g = new Guide(w, new Booster()) { target = goal }; var sg = new ShipGuide(w, r); sg.ret = new Home(w); sg.ret.Start(); ShipOrder o = null; double thr = 0, fall = 0; Step last = Step.Pad; string log = ""; double floor = goal.Mag - w.radius, shut = 0, near = 1e9, slow = 0, hot = 0, burnt = 0, side0 = 0, before = prop, h22 = 0; bool heavy = false, caughtIt = false, lost = false;
        for (; t < 400000; ) {
            double h = r.Mag - w.radius, m = dry + prop, dt = .02; Air A = h < w.top ? w.air(h) : new Air { sound = 300 }; double pp = A.p / 101.325, one = earth ? 2576.8 + (2451.7 - 2576.8) * pp : 1430 - 130 * pp, vac = earth ? 2697 * (1 - .684 * pp) : 1500 * (1 - .718 * pp), f3 = 3 * one, f6 = f3 + 3 * vac, I = m * 230, gim = Math.Max(0, thr) * f3 * .259 * 17 + 2000, w3 = 3 * Flow(earth, false), w6 = w3 + 3 * Flow(earth, true), ve = f3 / w3;
            sg.ret.goal = goal; sg.ret.arms = arms; sg.ret.away = away; o = sg.Go(new Flight { r = r, v = v, nose = nose, belly = belly, mass = m, prop = prop, thrust = f6, ve = f6 / w6, f3 = f3, f6 = f6, ve3 = ve, height = h - Under(r, home, Ground(earth), arms ? floor : 0) - 18, spinUp = (.8 * f3 * .259 * 17 + 2000) / I, throttle = thr, cda = 390 * .6, time = t, low3 = earth ? 2451.7 * 3 : 3900, low6 = earth ? 2451.7 * 3 + 852 * 3 : 5169 }); if (sg.ret != null && sg.ret.lost && !lost) { double under = Under(sg.ret.falls, home, Ground(earth), 0); arms = false; lost = true; goal = sg.ret.falls.Unit * (w.radius + under); floor = under; } heavy |= o.tooHeavy;
            if (sg.ret.way == Way.None && sg.ret.why != "") { Console.WriteLine("return {0}: {1}", earth ? "Earth" : "Kerbin", sg.ret.why); return false; }
            if (o.step != last) { if (trace) Console.WriteLine("  {0,8:F1} s  {1,-7} {2,7:F1} km  {3,5:F0} m/s  miss {4,8:F0} m  fuel {5:F0} t  kD {6:F2} kL {7:F2}  braking {8:F0} m/s side {9:F0} km of {10:F0}", t, o.step, h / 1000, v.Mag, sg.ret.miss, prop, sg.ret.kD, sg.ret.kL, sg.ret.brakeV, sg.ret.sideMiss / 1000, sg.ret.cap / 1000); if (o.step == Step.Flop) log += " belly flop from " + sg.ret.miss.ToString("F0") + " m off,"; if (o.step == Step.Flip) { log += " flip " + sg.ret.miss.ToString("F0") + " m off at " + h.ToString("F0") + " m,"; before = prop; } last = o.step; }
            if (trace && h < w.top && (t % 20) < dt) Console.WriteLine("      {0:F0} h {1:F1} v {2:F0} vy {3:F0} alpha {4:F1} bank {5:F0} miss {6:F0} q {7:F1} off {8:F1} kD {9:F2} kL {10:F2}", t, h / 1000, v.Mag, V3.Dot(v, r.Unit), sg.ret.alpha * 57.3, sg.ret.bank * 57.3, sg.ret.miss, .5 * A.rho * v.Mag * v.Mag / 1000, Math.Acos(Math.Min(1, V3.Dot(nose, o.nose))) * 57.3, sg.ret.kD, sg.ret.kL);
            if (o.step == Step.Ready && o.wait > 46 && V3.Dot(nose, o.nose) > .97) { double T = Math.Min(20, o.wait - 45); V3 vi = v + V3.Cross(w.spin, r); int c = (int)(T * 2); for (int i = 0; i < c; i++) { double d2 = T / c; V3 a1 = r * (-w.mu / Math.Pow(r.Mag, 3)) + Bulge(w, r), r2 = r + vi * d2 + a1 * (.5 * d2 * d2); vi = vi + (a1 + r2 * (-w.mu / Math.Pow(r2.Mag, 3)) + Bulge(w, r2)) * (.5 * d2); r = r2; } r = Home.Turn(r, k, -w.spin.Mag * T); vi = Home.Turn(vi, k, -w.spin.Mag * T); v = vi - V3.Cross(w.spin, r); nose = Home.Turn(nose, k, -w.spin.Mag * T); belly = Home.Turn(belly, k, -w.spin.Mag * T); t += T; continue; }
            double low = h - floor - 20 * V3.Dot(nose, r.Unit); if (!arms && low <= 0) break;
            if (trace && o.step >= Step.Flip && (t % 2) < dt) Console.WriteLine("      {0:F0} up {1:F0} vy {2:F1} off {3} side {4:F1} lean {5:F0} thr {6:F2} n {7}", t, h - floor - 18, V3.Dot(v, r.Unit), (r - goal).Off(goal.Unit).Mag.ToString("F0"), v.Off(r.Unit).Mag, Math.Acos(Math.Min(1, V3.Dot(nose, r.Unit))) * 57.3, thr, o.engines);
            if (arms && h < floor + 400) {      // tower: the arms take 5 s to close; the truss stands 21 m from the middle and reaches 91 m above the foot's resting place
                V3 pin = (r + nose * 24 - goal).Off(goal.Unit); double hi = low + 2, dn = -V3.Dot(v, r.Unit); slow += dt; for (int z = -18; z <= 34; z += 4) { V3 pt = r + nose * z - goal; if (V3.Dot(pt, goal.Unit) < 91) near = Math.Min(near, 21 - 4.5 + V3.Dot(pt, away)); } if (hi < Math.Min(25, Math.Max(3, 5.5 * dn + 1)) && hi > -2 && pin.Mag < 3) shut += dt; else shut = Math.Max(0, shut - dt);
                if (shut > 5 && Math.Abs(hi) < 1.5 && pin.Mag < 2.2 && v.Mag < 4 && V3.Dot(nose, r.Unit) > .988) { caughtIt = true; break; } if (hi < -4) break; }
            if (h > w.top) dt = o.step == Step.Brake || o.step == Step.Ready ? .05 : .25;
            double want = o.engines > 0 ? o.throttle : 0; thr += Math.Max(-dt * 1.5, Math.Min(dt * 1.5, want - thr)); double F = (o.engines == 6 ? f6 : f3) * thr; if (prop <= 0) F = 0;
            V3 cr = V3.Cross(nose, o.nose); double ang = Math.Atan2(cr.Mag, V3.Dot(nose, o.nose)), al = gim / I + 1e-6, wantW = Math.Min(.5, Math.Min(ang * 1.2, Math.Sqrt(al * ang))); V3 ow = cr.Unit * wantW, dw = (ow - om).Cap(al * dt); om = om + dw; nose = Rot(nose, om * dt).Unit; if (o.belly.Mag > .5) belly = o.belly;
            V3 d = v.Unit; double al2 = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, d)))), M = v.Mag / A.sound, qd = .5 * A.rho * v.Mag * v.Mag / 1000; if (o.step == Step.Entry) hot = Math.Max(hot, qd); V3 sd = nose.Off(d).Unit; double da, li; if (F > 1 && v.Mag < 400) { da = kd * Burner.Drag(Math.PI - al2, qd); li = -kn * Burner.Side(Math.PI - al2, qd); } else { da = kd * Math.Max(60, Home.Drag(al2, M)) * Extra(M, A.rho * v.Mag); li = kl * Home.Lift(al2, M); } V3 ac = g.Accel(r, v, m, 0, out q) + Bulge(w, r) - d * (qd * da / m) + sd * (qd * li / m) + nose * (F / m); v = v + ac * dt; r = r + v * dt; prop = Math.Max(0, prop - Lit(o, w3, w6) * thr * dt); t += dt;
        }
        double vy = V3.Dot(v, r.Unit), sv = v.Off(r.Unit).Mag, tilt = Math.Acos(Math.Min(1, V3.Dot(nose, r.Unit))) * 57.3, off = (r - goal).Off(goal.Unit).Mag; bool ok = vy > -5 && sv < 2.5 && tilt < 8 && off < 40 && prop > 0; if (arms) { ok = caughtIt && near > 2; log += (caughtIt ? " CAUGHT," : " not caught,") + " " + near.ToString("F0") + " m clear of the tower, last 400 m took " + slow.ToString("F0") + " s,"; } if (lost) { ok = vy > -5 && sv < 2.5 && tilt < 8 && prop > 0; log += " couldn't reach the tower, landed on the ground,"; } Console.WriteLine("return {0} from {1:F0} km, {2} t of fuel, {3} t of cargo, drag x{4} lift x{5}, tilted {6}: waits {7:F1} h, {8:F0} km to the side of {9:F0},{10} lands {11:F0} m off at {12:F1} m/s, leaning {13:F0} deg, {14:F0} t left, hardest air {15:F0} kPa{16}", earth ? "Earth" : "Kerbin", alt / 1000, fuel, cargo, kd, kl, tiltDeg, sg.ret.burnAt / 3600, sg.ret.sideMiss / 1000, sg.ret.cap / 1000, log, off, -vy, tilt, prop, hot, ok ? "" : "  <-- MISSED"); return ok;
    }
    /// Nearest distance between two straight hulls given by their ends, m.
    static double Between(V3 a0, V3 a1, V3 b0, V3 b1)
    {
        double least = 1e9;
        for (int i = 0; i <= 40; i++)
        {
            V3 p = a0 + (a1 - a0) * (i / 40.0),
                d = b1 - b0;
            double k = Math.Max(0, Math.Min(1, V3.Dot(p - b0, d) / V3.Dot(d, d)));
            least = Math.Min(least, (p - b0 - d * k).Mag);
        }
        return least;
    }

    /// The first seconds after separation, both ships flown by their own guidance. The room between the hulls must
    /// never shrink before it's wide. lofted: the path already tops out above orbit height, as in the flight where
    /// Super Heavy ran into the ship.
    class Parting
    {
        const double dt = .02; // s
        readonly bool earth, lofted;
        readonly double ship, full, prop, m; // Starship's mass t, its push kN, the booster's fuel t and mass t
        readonly Booster b;
        readonly Guide g;
        readonly Climb c;
        V3 rs, vs, rb, vb, // the two centres of mass, stacked at first: ship 52 m long, booster 72 m
            nose, back, // where each points
            om = new V3(0, 0, 0); // how fast the booster turns, rad/s
        double start, low = 1e9, turned = -1, room, power;

        public Parting(bool earth, double ship, bool lofted)
        {
            this.earth = earth;
            this.ship = ship;
            this.lofted = lofted;
            World w = Planet(earth);
            b = earth
                ? new Booster { dry = 275, f1Sl = 2451.7, f1Vac = 2576.8, ispSl = 333, ispVac = 350 }
                : new Booster();
            V3 up = new V3(1, 0, 0), east = new V3(0, 1, 0);
            rb = up * (w.radius + (earth ? 62e3 : 33e3));
            vb = east * (earth ? 1300 : 900) + up * (lofted ? (earth ? 1300 : 1050) : (earth ? 650 : 600));
            nose = back = vb.Unit;
            g = new Guide(w, b) { target = up * w.radius - east * 40000, away = new V3(0, 0, 1) };
            c = new Climb(w, up * w.radius);
            full = earth ? 3 * 2576.8 + 3 * 2697 : 3 * 1430 + 3 * 1500;
            prop = earth ? 500 : 390;
            m = b.dry + prop;
            c.Step(rb, vb, ship + m, full, 3400, true);
            c.leg = Leg.Turn;
            c.Step(rb, vb, ship + m, full, 3400, true);
            rs = rb + nose * 60;
            vs = vb;
        }

        void MoveShip()
        {
            double q;
            Order o = c.Step(rs, vs, ship, full, 3400, false);
            power += Math.Max(-dt, Math.Min(dt, o.throttle - power)); // engines take a second to build up
            double turn = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, o.nose)))), step = Math.Min(turn, .07 * dt);
            if (turn > 1e-6)
                nose = (nose * Math.Cos(step) + o.nose.Off(nose).Unit * Math.Sin(step)).Unit;
            vs = vs + (g.Accel(rs, vs, ship, 0, out q) + nose * (full * power / ship)) * dt;
            rs = rs + vs * dt;
        }

        void MoveBooster()
        {
            double q;
            Order p = g.Step(new Craft { r = rb, v = vb, nose = back, mass = m, prop = prop, pivot = 20 }, dt);
            double F = p.engines * b.f1Vac * p.throttle, I = 195000 + 300 * prop, can = (F * .139 * 27 + 1500) / I;
            V3 want = V3.Cross(back, p.nose) * .5 - om * 1.2;
            om = om + want.Unit * Math.Min(can, want.Mag) * dt;
            back = Rot(back, om * dt).Unit;
            vb = vb + (g.Accel(rb, vb, m, 0, out q) + back * (F / m)) * dt;
            rb = rb + vb * dt;
        }

        void Watch(double t)
        {
            if (g.phase != Phase.Wait && turned < 0)
            {
                turned = t;
                room = g.gap;
            }
            double gap = Between(rs - nose * 24, rs + nose * 28, rb - back * 27, rb + back * 36);
            if (t < dt)
                start = gap;
            low = Math.Min(low, gap - start);
            if (g.phase != Phase.Wait && gap < 40)
                low = Math.Min(low, -9);
        }

        public bool Clear()
        {
            for (double t = 0; t < 40; t += dt)
            {
                g.gap = (rs - rb).Mag - 60;
                MoveShip();
                MoveBooster();
                Watch(t);
            }
            bool ok = low > -.2;
            Console.WriteLine(
                "{0} separation, {1} t ship{2}: booster turns after {3:F1} s with {4:F0} m of room{5}",
                earth ? "Earth" : "Kerbin", ship, lofted ? ", already high enough" : "", turned, room,
                ok ? "" : "  <-- TOO CLOSE " + low.ToString("F1"));
            return ok;
        }
    }

    static int Apart()
    {
        int bad = 0;
        foreach (bool earth in new[] { false, true })
            foreach (double ship in new[] { 160.0, 280, 631, 730, 1700 })
                foreach (bool lofted in new[] { false, true })
                    if (!new Parting(earth, ship, lofted).Clear())
                        bad++;
        Console.WriteLine(bad == 0 ? "ALL AS EXPECTED" : bad + " NOT AS EXPECTED");
        return bad;
    }

    /// How far the orbit's plane is from the one it was given.
    static void OffPlane(double tilt, V3 round, V3 wanted)
    {
        double off = Math.Acos(Math.Min(1, V3.Dot(round, wanted))) * 57.3;
        Console.WriteLine("plane tilted {0} deg from east: ends {1:F2} deg off it", tilt, off);
        if (off > .3)
            calcBad++;
    }

    /// Automatic launches into tilted planes, as for a launch window, and the booster's way home from each.
    static int Planes()
    {
        int bad = 0;
        foreach (bool earth in new[] { false, true })
            foreach (double tilt in new[] { -40.0, -10, 10, 40 })
                if (!Fly(Launch(earth, 20, tilt), false))
                    bad++;
        bad += calcBad;
        Console.WriteLine(bad == 0 ? "ALL AS EXPECTED" : bad + " NOT AS EXPECTED");
        return bad;
    }

    static int Main(string[] a) {
        string what = a.Length > 0 ? a[0] : "";
        return what == "apart" ? Apart() : what == "plane" ? Planes() : what == "flat" ? Flattened(a) : Flights(a);
    }

    static int Flights(string[] a) {
        if (a.Length > 0 && a[0] == "home") { int no = 0; if (a.Length > 1 && a[1] == "fuel") { foreach (bool ea in new[] { false, true }) foreach (double cg in new[] { 0.0, 50 }) { double dr = (ea ? 100 : 180) + cg, f = ea ? 2451.7 * 3 : 3900, all = f + (ea ? 852 * 3 : 1269); double need = 0; for (int i = 0; i < 5; i++) need = 1 * new ShipGuide(Planet(ea), new V3(ea ? 6571000 : 700000, 0, 0)).Reserve(new Flight { mass = dr + need, prop = need, low3 = f, low6 = all, ve3 = AtGround(ea), cda = 235, spinUp = (.8 * f * .259 * 17 + 2000) / ((dr + 40) * 230) }, ea ? 200e3 : 100e3, ea ? 200e3 : 100e3); Console.Write("needs {0:F0} t: ", need); if (!Return(ea, ea ? 360e3 : 100e3, ea ? 2 : 1, Math.Round(need), cg, 1, 1, 0, false)) no++; } return no; } if (a.Length > 2) { Return(a[1][0] == 'e', 1000 * double.Parse(a[2]), a.Length > 3 ? double.Parse(a[3]) : 1, a.Length > 6 ? double.Parse(a[6]) : 100, 0, a.Length > 4 ? double.Parse(a[4]) : 1, a.Length > 5 ? double.Parse(a[5]) : 1, 0, true, a[1].EndsWith("arms"), a.Length > 7 ? double.Parse(a[7]) : 1); return 0; }
            // Three heavy with fuel, like the flight of 2026-12-31, and the tail-first side force 30 % off; then two
            // with just the fuel the button asks for.
            bool e = a.Length > 1 && a[1] == "e"; bool arms = a.Length == 2 && a[1].EndsWith("arms"); if (arms) e = a[1][0] == 'e'; double H = e ? 200 : 100, F0 = e ? 60 : 100; foreach (var c in new[] { new[] { H, 1, F0, 0, 1, 1, 0 }, new[] { H, 3, F0, 0, 1, 1, 0 }, new[] { H * .8, 5, F0, 0, 1, 1, 0 }, new[] { H * 1.8, 2, F0, 0, 1, 1, 0 }, new[] { H, 1, F0, 0, 1.25, 1, 0 }, new[] { H, 1, F0, 0, .8, 1, 0 }, new[] { H, 1, F0, 0, 1, .75, 0 }, new[] { H, 1, F0, 0, 1, 1.5, 0 }, new[] { H, 1, F0 + 60, 50, 1, 1, 0 }, new[] { H, 4, F0, 0, 1.1, .8, 8 }, new[] { H, 4, F0, 0, .9, 1.2, -20 }, new[] { H, 1, 209, 0, 1, 1, 0 }, new[] { H, 1, 209, 0, 1.15, .8, 0, .7 }, new[] { H, 1, 150, 0, .85, 1.2, 0, 1.3 }, new[] { H, 1, Tight(e, false), 0, 1, 1, 0 }, new[] { H, 1, Tight(e, true), 50, 1, 1, 0 } }) if (!Return(e, c[0] * 1000, c[1], c[2], c[3], c[4], c[5], c[6], false, arms, c.Length > 7 ? c[7] : 1)) no++; no += Crash(arms, e); Console.WriteLine(no == 0 ? "ALL AS EXPECTED" : no + " NOT AS EXPECTED"); return no; }
        var L = new List<Case>(); foreach (var s in new[] { new[] { 30e3, 800, 600 }, new[] { 40e3, 1100, 600 }, new[] { 45e3, 1400, 400 }, new[] { 55e3, 1000, 700 }, new[] { 28e3, 900, 350 }, new[] { 26e3, 700, 650 } }) L.Add(new Case { name = "Kerbin " + s[0] / 1000 + " km " + s[1] + "/" + s[2] + (s[1] > 1250 ? " (too fast, must fail)" : ""), alt = s[0], vh = s[1], vv = s[2], auto = true });
        foreach (double k in new[] { 30.0, 70, 180 }) L.Add(new Case { name = "Kerbin drag area " + k, alt = 40e3, vh = 1100, vv = 600, auto = true, cdaTrue = k }); foreach (double k in new[] { .5, 1.8 }) L.Add(new Case { name = "Kerbin body lift x" + k, alt = 40e3, vh = 1100, vv = 600, auto = true, liftK = k });
        L.Add(new Case { name = "Kerbin heading 60", alt = 40e3, vh = 1100, vv = 600, auto = true, azim = 60 }); L.Add(new Case { name = "Kerbin 5 m/s wind (KSP has none)", alt = 40e3, vh = 1100, vv = 600, auto = true, wind = 5 }); L.Add(new Case { name = "Earth 68 km 1450/800", earth = true, alt = 68e3, vh = 1450, vv = 800, auto = true }); L.Add(new Case { name = "Earth 62 km 1250/650", earth = true, alt = 62e3, vh = 1250, vv = 650, auto = true });
        if (a.Length > 0 && a[0] == "earth") { L.Clear(); foreach (var k in new[] { new[] { 48.0, 1, 90, 0 }, new[] { 30.0, 1, 90, 0 }, new[] { 90.0, 1, 90, 0 }, new[] { 180.0, 1, 90, 0 }, new[] { 48.0, .5, 90, 0 }, new[] { 48.0, 1.8, 90, 0 }, new[] { 48.0, 1, 97, 0 }, new[] { 48.0, 1, 60, 0 }, new[] { 48.0, 1, 90, 5 } }) L.Add(new Case { name = "Earth, drag " + k[0] + " lift x" + k[1] + " heading " + k[2] + " wind " + k[3], earth = true, alt = 57e3, vh = 1350, vv = 700, auto = true, cdaTrue = k[0], liftK = k[1], azim = k[2], wind = k[3] }); a = new string[0]; }
        foreach (double k in new[] { .7, 1.4 }) { L.Add(new Case { name = "Kerbin turning inertia x" + k, alt = 40e3, vh = 1100, vv = 600, auto = true, heavy = k }); L.Add(new Case { name = "Kerbin inertia misjudged x" + k, alt = 40e3, vh = 1100, vv = 600, auto = true, guess = k }); }
        L.Add(new Case { name = "Kerbin too little fuel (must fail)", alt = 40e3, vh = 1100, vv = 600, prop = 60 }); if (a.Length > 0 && a[0] == "launch") { L.Clear(); foreach (bool e in new[] { false, true }) foreach (double k in new[] { 0.0, 20, 100 }) L.Add(Launch(e, k)); a = new string[0]; } else if (a.Length > 1) { int from = int.Parse(a[0]), to = int.Parse(a[1]); L = L.GetRange(from, Math.Min(to, L.Count) - from); a = new string[0]; }
        if (a.Length > 0 && a[0] == "down") { int no = 0; foreach (bool e in new[] { false, true }) foreach (bool hu in new[] { false, true }) foreach (var k in new[] { new[] { 60.0, 0 }, new[] { 150.0, 0 }, new[] { 60.0, 50 }, new[] { 554.0, 0 }, new[] { -1.0, 0 }, new[] { -1.0, 50 }, new[] { -1.0, 100 } }) if (!Down(e, k[0], k[1], 25000, 350, hu)) no++; Console.WriteLine(no == 0 ? "ALL AS EXPECTED" : no + " NOT AS EXPECTED"); return no; }
        if (a.Length > 0 && a[0] == "hand") { L.Clear(); foreach (bool e in new[] { false, true }) foreach (double k in new[] { 1.0, 1.4 }) L.Add(new Case { name = (e ? "Earth" : "Kerbin") + " booster by hand" + (k > 1 ? ", heavier" : ""), earth = e, alt = e ? 62e3 : 32e3, vh = e ? 1250 : 1000, vv = e ? 650 : 600, auto = true, hand = true, heavy = k }); a = new string[0]; }
        int bad = 0; foreach (double sp in new[] { 1.0, 2, 4 }) { var d = new Damper { p = new V3(1.5, .3, 1), v = new V3(sp * .7, -sp * .7, 0), lean = new V3(.12, 0, .1), spin = new V3(.1, 0, 0) }; double tt = 0; while (!d.Still && tt < 60) { d.Step(.02); tt += .02; } if (L.Count == 5) Console.WriteLine("arms: booster moving {0:F0} m/s stops in {1:F0} s, sinks {2:F1} m, hardest pull {3:F1} m/s2", sp, tt, -d.sink, d.peak); if (!d.Still || d.peak > 14) bad++; }
        if (a.Length > 0) { Fly(L[int.Parse(a[0])], true); return 0; }
        foreach (var c in L) { bool ok = Fly(c, false); if (ok == c.name.Contains("must fail")) bad++; } bad += calcBad; Console.WriteLine(bad == 0 ? "ALL AS EXPECTED" : bad + " NOT AS EXPECTED"); return bad;
    }
}
