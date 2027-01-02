// The same Starship flown to orbit by two autopilots from the moment the booster lets go: ours (Climb.cs) and the Space
// Shuttle's (Shuttle.cs). Our autopilot flies the booster both times, as the Shuttle's first stage also flew without PEG.
//   mcs -out:race.exe Core.cs Climb.cs Home.cs Ship.cs Shuttle.cs Race.cs && mono race.exe [flights] [folder]
// climb-shuttle flies our path: under 4 g to 160 km, up to 203 km with the engines off, and our short burn there.
// climb-shuttle-direct goes straight to 203 km at full push. Real Earth, without its bulge. Flown outside KSP.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using StarshipAutopilot;
static class Race {
    // the air is Sim.cs's
    static readonly double[] eh = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 14, 16, 18, 20, 24, 28, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 100, 110, 121.92, 140 }, ep = { 101.325, 89.95, 79.7, 70.47, 62.16, 54.69, 47.97, 41.95, 36.56, 31.74, 27.46, 20.34, 14.87, 10.77, 7.761, 5.613, 2.989, 1.625, 1.208, .5886, .2968, .1547, .0825, .04388, .0227, .01128, .005362, .002436, .001067, 4.569e-4, 1.927e-4, 8.121e-5, 3.53e-5, 8.14e-6, 2.4e-6, 1e-7 };
    static readonly double[] th = { 0, 8, 15, 21, 30, 42, 49.75, 60, 75, 91, 100, 110, 120, 140 }, tt = { 293, 250, 213, 213, 230, 258, 268, 247, 206, 191, 206, 256, 375, 560 };      // a warm day at 26 degrees north
    static double Line(double[] x, double[] y, double v) { int i = 1; while (i < x.Length - 1 && x[i] < v) i++; return y[i - 1] + (y[i] - y[i - 1]) * (v - x[i - 1]) / (x[i] - x[i - 1]); }
    static readonly double[] el = Array.ConvertAll(ep, Math.Log);
    static World Earth() { return new World { mu = 3.98600435e14, radius = 6371000, top = 140000, spin = new V3(0, 0, 2 * Math.PI / 86164.0989), air = h => { double T = Line(th, tt, h / 1000) + warm, p = Math.Exp(Line(eh, el, h / 1000)); return new Air { p = p, rho = p * 1000 / (287.05 * T), sound = Math.Sqrt(1.4 * 287.05 * T) }; } }; }
    static double warm = 0;
    class Wrong { public double push = 1, shipPush = 1, isp = 1, heavy = 1, lag = .3, drag = 1, air = 0; }
    class Result { public bool ok; public double fuel, low, high, tilt, time, dv, lost, g, stop; public string path = ""; }
    static string F(double x, int n) { return Math.Round(x, n).ToString(CultureInfo.InvariantCulture); }

    const double Dt = .05, Fuel = 1600, Dry = 100;
    static V3 Rot(V3 v, V3 w) { double a = w.Mag; if (a < 1e-12) return v; V3 k = w / a; return v * Math.Cos(a) + V3.Cross(k, v) * Math.Sin(a) + k * (V3.Dot(k, v) * (1 - Math.Cos(a))); }

    static Result Launch(bool shuttle, bool direct, double cargo, Wrong e, bool keep) {
        warm = e.air;
        World w = Earth();
        Booster b = new Booster { dry = 275, f1Sl = 2451.7, f1Vac = 2576.8, ispSl = 333, ispVac = 350 };
        double la = 25.9966 * Math.PI / 180, ship = (Dry + cargo) * e.heavy, fuel = Fuel, prop = 3650, t = 0, check = 0, q, sep = 0, push = 0, gave = 0, most = 0, cut = 0, far = 0;
        V3 up0 = new V3(Math.Cos(la), 0, Math.Sin(la)), r = up0 * (w.radius + 84), v = new V3(0, 0, 0), nose = up0;
        var g = new Guide(w, b) { target = up0 * (w.radius + 70), away = new V3(up0.z, 0, -up0.x) };
        var c = new Climb(w, r) { push = Climb.Push(w) };
        V3 plane = c.normal, gained = new V3(0, 0, 0);
        Shuttle s = null; bool on = true, done = false, round = false; // round: past the long burn
        var lines = new List<string>();
        for (int i = 0; t < 6000 && !done; t += Dt, i++) {
            double h = r.Mag - w.radius, p = h < w.top ? w.air(h).p / 101.325 : 0, F0, ve, m;
            if (on) { F0 = b.Thrust(33, p * 101.325) * e.push; ve = b.Isp(p * 101.325) * 9.80665; m = ship + fuel + b.dry + prop; }
            else { double d1 = 3 * 2451.7 / 333, d2 = 3 * 2697 / 380.0; F0 = (d1 * (350 - 17 * p) + d2 * (380 - 260 * p)) * e.shipPush * e.isp; ve = F0 / ((d1 + d2) * e.shipPush) * 9.80665; m = ship + fuel; }
            V3 now = Rot(plane, w.spin * -t), vo = v + V3.Cross(w.spin, r);
            c.Follow(now);
            Order o = c.Step(r, v, m / (on ? 1 : e.heavy), F0, ve / e.isp, on);
            round |= c.Rounding;
            if (!on && shuttle && (s == null ? c.leg == Leg.Insert : !s.done)) {
                // the Shuttle's sums are done among the stars; the ground's axes turn by spin * t
                V3 wt = w.spin * t;
                if (s == null) s = direct ? new Shuttle(w, c.orbit, c.orbit, 1e9) : new Shuttle(w, c.stop, c.orbit, c.gentle);
                o = s.Step(Rot(r, wt), Rot(vo, wt), plane, F0 / (m / e.heavy), ve / e.isp, Rot(gained, wt), Dt);
                o.nose = Rot(o.nose, wt * -1);
                done = direct && s.done;
            } else if (c.leg == Leg.Orbit) done = true;
            if (fuel <= 0) break;
            double turn = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, o.nose)))), step = Math.Min(turn, .07 * Dt);
            if (turn > 1e-6) nose = (nose * Math.Cos(step) + o.nose.Off(nose).Unit * Math.Sin(step)).Unit;
            bool still = !on && c.leg == Leg.Coast && push < 1;
            if (keep && (i % (still ? 1200 : round ? 5 : 40) == 0 || done)) { V3 u = r.Unit; lines.Add("[" + string.Join(",", F(t, 2), F(far, 0), F(h, 0), F(V3.Dot(vo, V3.Cross(now, u)), 1), F(V3.Dot(vo, u), 1), F(Math.Asin(V3.Dot(nose, u)) * 57.29578, 2), F(push / 1000, 2), F(on ? prop : 0, 1), F(fuel, 2), on ? "1" : still ? "3" : round ? "4" : "2") + "]"); }
            push += (o.throttle * F0 - push) * Math.Min(1, Dt / (on || o.throttle > .999 ? e.lag : .05));
            if (done) push = 0;
            gained = nose * (push / m * Dt); if (!on) { most = Math.Max(most, push / m / 9.80665); if (!round) cut = h; }
            if (done) break;
            v = v + (g.Accel(r, v, m, (on ? 45 : 40) * e.drag, out q) + nose * (push / m)) * Dt; r = r + v * Dt; far += v.Off(r.Unit).Mag * w.radius / r.Mag * Dt;
            double burn = push / ve * Dt; if (on) prop -= burn; else { fuel -= burn; gave += push / m * Dt; }
            if (on && t > check && h > .15 * w.top) { check = t + 1; double need = g.FuelNeeded(r, v); if (need < 900 && prop <= need && h > .25 * w.top) { sep = t; on = false; push = 0; } }
            if (on && prop <= 0) break;
        }
        V3 end = v + V3.Cross(w.spin, r);
        double low, high; c.Ends(r, v, out low, out high);
        double tilt = Math.Acos(Math.Min(1, V3.Dot(V3.Cross(r, end).Unit, Rot(plane, w.spin * -t)))) * 57.29578;
        return new Result { ok = done && low > w.top * 1.1 && high < w.top * 2, fuel = fuel, low = low, high = high, tilt = tilt, time = t, dv = gave, lost = sep, g = most, stop = cut, path = string.Join(",\n", lines) };
    }
    static string Say(Result o) { return string.Format("{0} {1:F2} t left, {2:F2} x {3:F2} km, tilt {4:F4}, {5:F1} s, {6:F0} m/s, let go {7:F0} s, most {8:F2} g, long burn ends at {9:F1} km", o.ok ? "orbit" : "LOST", o.fuel, o.low / 1000, o.high / 1000, o.tilt, o.time, o.dv, o.lost, o.g, o.stop / 1000); }
    static double Between(Random r, double a, double b) { return a + (b - a) * r.NextDouble(); }
    static int Main(string[] a) {
        int n = a.Length > 0 ? int.Parse(a[0]) : 20; string folder = a.Length > 1 ? a[1] : "", only = a.Length > 2 ? a[2] : "";
        foreach (string name in new[] { "climb-ours", "climb-shuttle", "climb-shuttle-direct" }) {
            bool shuttle = name != "climb-ours", direct = name == "climb-shuttle-direct"; if (only != "" && only != name) continue;
            foreach (double cargo in new[] { 100.0, 0 }) {
                Result one = Launch(shuttle, direct, cargo, new Wrong(), true); Console.WriteLine(name + " " + cargo + " t: " + Say(one));
                if (folder != "" && cargo > 50) File.WriteAllText(Path.Combine(folder, name + ".json"), "[" + one.path + "]");
            }
            if (n == 0) { // one error at a time, at both ends of its range
                Result plain = Launch(shuttle, direct, 100, new Wrong(), false);
                Action<string, Action<Wrong, int>> one = (what, set) => { string say = "   " + what + ":"; foreach (int k in new[] { -1, 1 }) { var e = new Wrong(); set(e, k); Result o = Launch(shuttle, direct, 100, e, false); say += string.Format(" fuel {0:+0.00;-0.00} t, orbit {1:F2} x {2:F2} km;", o.fuel - plain.fuel, o.low / 1000, o.high / 1000); } Console.WriteLine(say); };
                one("booster's push -3, +3 %", (e, k) => e.push = 1 + .03 * k); one("ship's push -3, +3 %", (e, k) => e.shipPush = 1 + .03 * k); one("efficiency -1, +1 %", (e, k) => e.isp = 1 + .01 * k); one("weight -1, +1 %", (e, k) => e.heavy = 1 + .01 * k);
                one("engine lag .1, .8 s", (e, k) => e.lag = k < 0 ? .1 : .8); one("drag -30, +30 %", (e, k) => e.drag = 1 + .3 * k); one("air 15 degrees colder, warmer", (e, k) => e.air = 15 * k); continue;
            }
            Random r = new Random(a.Length > 3 ? int.Parse(a[3]) : 99); int lost = 0; var rows = new List<string>();
            for (int i = 0; i < n; i++) {
                var e = new Wrong { push = Between(r, .97, 1.03), shipPush = Between(r, .97, 1.03), isp = Between(r, .99, 1.01), heavy = Between(r, .99, 1.01), lag = Between(r, .1, .8), drag = Between(r, .7, 1.3), air = Between(r, -15, 15) };
                Result o = Launch(shuttle, direct, 100, e, false); if (!o.ok) { lost++; if (lost < 4) Console.WriteLine("  " + i + " " + Say(o)); }
                rows.Add("[" + string.Join(",", o.ok ? "1" : "0", F(o.fuel, 3), F(o.low, 1), F(o.high, 1), F(o.tilt, 5), F(o.dv, 2), F(o.time, 2), F(o.g, 3), F(o.stop, 0)) + "]");
            }
            if (folder != "") File.WriteAllText(Path.Combine(folder, name + "-many" + (a.Length > 3 ? a[3] : "") + ".json"), "[" + string.Join(",", rows) + "]");
            Console.WriteLine("  " + (n - lost) + " of " + n + " in orbit");
        }
        return 0;
    }
}
