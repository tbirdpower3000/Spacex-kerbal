// Test flights for the docking guidance, with KSP's own rule for which thruster nozzles fire. mcs DockSim.cs Dock.cs && mono DockSim.exe [flights] [seed]
// With "crew" as a third word, the Moon lander's nose goes to the port on the side of the crewed Starship's cabin, either one flying.
// With "both", a third ship is already there: the lander comes to a crewed ship with a tanker docked, or a tanker to one with the lander docked.
using System; using System.Collections.Generic; using StarshipRefuel;
static class DockSim
{
    class Body
    {
        public V3 r, v, X, Y, Z, w, I; public double m; public bool nose; public V3 port, face; public double size = 31; public List<V3[]> hulls = new List<V3[]> { new[] { new V3(0, 0, 0), new V3(0, 1, 0) } }; public List<V3[]> noz = new List<V3[]>();      // X,Y,Z: the ship's axes (Y = nose, X = heat shield); w in ship axes; port and nozzles in ship axes from the centre
        public V3 Out(V3 a) { return X * a.x + Y * a.y + Z * a.z; } public V3 In(V3 a) { return new V3(V3.Dot(a, X), V3.Dot(a, Y), V3.Dot(a, Z)); }
        public void Spin(double dt) { V3 k = Out(w); double a = k.Mag * dt; if (a < 1e-15) return; X = X.Turn(k, a); Y = Y.Turn(k, a).Off(X).Unit; Z = V3.Cross(X, Y); X = X.Unit; }
        V3 Up { get { return nose ? Z : Y; } }
        public Port P() { V3 p = Out(port); return new Port { pos = r + p, vel = v + V3.Cross(Out(w), p), face = Out(face), up = Up, centre = r, spin = Out(w), size = size }; }
    }
    static readonly Random R = new Random(); static double U(Random q, double a, double b) { return a + (b - a) * q.NextDouble(); }
    static V3 Dir(Random q) { V3 a; do a = new V3(U(q, -1, 1), U(q, -1, 1), U(q, -1, 1)); while (a.Mag > 1 || a.Mag < .1); return a.Unit; }
    static Body Ship(Random q, double m, double side)
    {
        var b = new Body { m = m, port = new V3(side * 5.0, 3 - 22, 0), face = new V3(side, 0, 0), I = new V3(m * 230, m * 18, m * 230) };
        double low = 24; b.port.y = 3 - low; V3 y = new V3(0, 1, 0); b.X = Dir(q); b.Y = V3.Cross(b.X, Dir(q)).Unit; b.Z = V3.Cross(b.X, b.Y);
        foreach (double h in new[] { 5.6, 37.0 }) foreach (double az in new[] { 114.0, 246 }) { double a = az / 57.29578, L = 24 / 57.29578; V3 o = new V3(Math.Cos(a), 0, Math.Sin(a)), t = new V3(-Math.Sin(a), 0, Math.Cos(a)); double f = az > 180 ? -1 : 1; foreach (V3 d in new[] { t, -t, y, -y, o * Math.Cos(L) - t * (f * Math.Sin(L)) }) b.noz.Add(new[] { o * 4.8 + y * (h - low), d }); }
        return b;
    }
    // crew docking: the lander's port looks out of its nose, the crewed Starship's looks sideways at 34.6 m, 126 degrees round (starship-crew, starship-moon)
    static bool crew, both; const double Az = 126 / 57.29578;
    static readonly V3 Side = new V3(Math.Cos(Az), 0, Math.Sin(Az)), Hatch = Side * 5.8 + new V3(0, 34.6 - 24, 0);
    static void Lander(Body b) { b.port = new V3(0, 50.97 - 24, 0); b.face = new V3(0, 1, 0); b.nose = true; }
    static void Crewed(Body b) { b.port = Hatch; b.face = Side; }
    static void Noses(int seed, Body me, Body it, Random q)
    {
        if (both) { Third(seed % 2 == 0, me, it, U(q, .3, .6)); return; }
        if (!crew) return;
        Lander(seed % 2 == 0 ? me : it); Crewed(seed % 2 == 0 ? it : me);
    }
    // a ship already docked to the crewed one: its hull is in the way, and the pair's centre lies between them
    static void Third(bool lander, Body me, Body it, double share)
    {
        V3 axis = lander ? new V3(0, 1, 0) : -Side, at = lander ? new V3(-10, 0, 0) : Hatch + Side * 26.97;
        it.hulls.Add(new[] { at, axis });
        if (lander) { Lander(me); Crewed(it); } else { it.port = new V3(-5, 3 - 24, 0); it.face = new V3(-1, 0, 0); }
        V3 shift = at * share; it.port = it.port - shift; it.size = 60;
        foreach (var h in it.hulls) h[0] = h[0] - shift;
    }
    static double Gap(Body a, Body b)
    {
        if (!crew && !both) return Near(a, b);
        double best = 1e9; foreach (var h in b.hulls) best = Math.Min(best, Slim(a.r, a.Y, b.r + b.Out(h[0]), b.Out(h[1]))); return best;
    }
    // the hull's radius; the nose cone starts 14.4 m above the centre. The lander's flat tip counts as a point.
    static double Wide(double y) { return y < 14.4 ? 4.5 : 4.5 - 4.2 * Math.Pow((y - 14.4) / 12.1, 2); }
    static double Slim(V3 a, V3 up, V3 b, V3 axis)
    {
        double best = 1e9;
        for (int i = 0; i <= 62; i++)
        {
            double y = -20 + i * .75; V3 p = a + up * y;
            double t = Math.Max(-20, Math.Min(26.5, V3.Dot(p - b, axis)));
            best = Math.Min(best, (p - b - axis * t).Mag - Wide(y) - Wide(t));
        }
        return best;
    }
    static double Near(Body a, Body b)       // gap between the two hulls, as 9 m wide cylinders with rounded ends
    {
        double best = 1e9; for (int i = 0; i <= 26; i++) { V3 p = a.r + a.Y * (-20 + i * 44 / 26.0); V3 q = p - b.r; double t = Math.Max(-20, Math.Min(24, V3.Dot(q, b.Y))); best = Math.Min(best, (p - b.r - b.Y * t).Mag); } return best - 9;
    }
    public static bool Fly(int seed, bool print, List<double> times)
    {
        var q = new Random(seed); var it = Ship(q, U(q, 180, 750), q.Next(2) == 0 ? -1 : 1); var me = Ship(q, U(q, 180, 750), -1); Noses(seed, me, it, new Random(seed + 9999)); double mu = 3.5316e12, r0 = 7e5; it.r = new V3(r0, 0, 0); it.v = new V3(0, Math.Sqrt(mu / r0), 0) + Dir(q) * U(q, 0, 30);
        me.r = it.r + Dir(q) * Math.Exp(U(q, Math.Log(80), Math.Log(1900))); me.v = it.v + Dir(q) * U(q, 0, Math.Min(5, ((me.r - it.r).Mag - 60) / 15)); it.w = Dir(q) * U(q, 0, .03); me.w = Dir(q) * U(q, 0, .05); double bias = U(q, .85, 1.15), torque = 2000;
        var g = new Dock(); double dt = .02, t = 0, lim = 1, near = 1e9, fuel = 0; V3 stick = new V3(0, 0, 0), wheel = stick, oldStick = stick; Leg last = g.leg; bool ok = false; string why = "time"; double hit = 0;
        if (print) Console.WriteLine("start " + (me.r - it.r).Mag.ToString("F0") + " m, " + (me.v - it.v).Mag.ToString("F1") + " m/s, masses " + me.m.ToString("F0") + " " + it.m.ToString("F0"));
        for (; t < 5400; t += dt)
        {
            Port a = me.P(), b = it.P(); V3 rel = a.pos - b.pos; double fd = -V3.Dot(a.face, b.face), rd = V3.Dot(a.up, b.up), sp = (a.vel - b.vel).Mag;
            if (rel.Mag < .3 && fd > .996 && rd > .99) { hit = sp; ok = sp <= .3; why = "speed"; if (ok) break; }
            // what each axis can do, by KSP's firing rule
            g.accel = Math.Min(Cap(me, new V3(1, 0, 0)), Math.Min(Cap(me, new V3(0, 1, 0)), Cap(me, new V3(0, 0, 1)))) / me.m; V3 acc = me.In(g.Go(a, b, dt) + (it.r * (-mu / Math.Pow(it.r.Mag, 3)) - me.r * (-mu / Math.Pow(me.r.Mag, 3)))), u = new V3(Need(me, acc.x, 0), Need(me, acc.y, 1), Need(me, acc.z, 2)); if (g.failed) { why = "gave up"; break; }
            u = u.Max(1); double l = Dock.Limiter(Math.Max(Math.Abs(u.x), Math.Max(Math.Abs(u.y), Math.Abs(u.z)))); V3 e = me.In(Dock.Error(a.face, a.up, g.face, g.up)); wheel = Dock.Steer(e, me.w, me.I, new V3(torque, 900, torque));
            // thrusters act on the last step's input with this step's limiter, as in the game
            V3 F = new V3(0, 0, 0), T = new V3(wheel.x * torque, wheel.y * 900, wheel.z * torque); V3 s = oldStick; if (Math.Abs(s.x) < .05) s.x = 0; if (Math.Abs(s.y) < .05) s.y = 0; if (Math.Abs(s.z) < .05) s.z = 0;
            foreach (var n in me.noz) { double p = Math.Min(1, Math.Max(0, -V3.Dot(n[1], s))); if (p <= 0) continue; V3 f = n[1] * (-p * 12 * lim * bias); F = F + f; T = T + V3.Cross(n[0], f); fuel += p * 12 * lim / 2.746 / 1000 * dt; }
            lim = l; oldStick = u * (1 / l);
            V3 ga = me.r * (-mu / Math.Pow(me.r.Mag, 3)), gb = it.r * (-mu / Math.Pow(it.r.Mag, 3)); me.v = me.v + (ga + me.Out(F) * (1 / me.m)) * dt; me.r = me.r + me.v * dt; it.v = it.v + gb * dt; it.r = it.r + it.v * dt;
            V3 h = new V3(me.I.x * me.w.x, me.I.y * me.w.y, me.I.z * me.w.z), dw = T - V3.Cross(me.w, h); me.w = me.w + new V3(dw.x / me.I.x, dw.y / me.I.y, dw.z / me.I.z) * dt; me.Spin(dt);
            it.w = it.w * (1 - .1 * dt); it.Spin(dt);                                       // the other ship's own stability system stops it
            if (((int)(t / dt)) % 10 == 0) { double c = Gap(me, it); if (c < near) near = c; if (c < .5) { why = "hulls touched, " + g.leg; break; } }
            if (print && (g.leg != last || ((int)(t / dt)) % 3000 == 0)) Console.WriteLine(t.ToString("F0") + " s " + g.leg + " gap " + g.gap.ToString("F2") + " aside " + g.aside.ToString("F2") + " tilt " + g.tilt.ToString("F2") + " roll " + g.roll.ToString("F2") + " v " + (a.vel - b.vel).Mag.ToString("F2")); last = g.leg;
        }
        if (print || !ok) Console.WriteLine((ok ? "docked" : "FAILED") + " seed " + seed + ": " + why + ", " + (t / 60).ToString("F1") + " min, touch " + hit.ToString("F2") + " m/s, aside " + g.aside.ToString("F2") + " tilt " + g.tilt.ToString("F2") + " leg " + g.leg + " gap " + g.gap.ToString("F1") + " tries " + g.tries + " nearest " + near.ToString("F1") + " fuel " + fuel.ToString("F2") + " t"); if (ok) { times.Add(t / 60); fuels.Add(fuel); hits.Add(hit); } return ok;
    }
    static readonly List<double> fuels = new List<double>(), hits = new List<double>();
    static double Cap(Body b, V3 d) { double p = 0, m = 0; foreach (var n in b.noz) { double k = V3.Dot(n[1], d); if (k > 0) p += k * k * 12; else m += k * k * 12; } return Math.Min(p, m); }
    static double Need(Body b, double a, int ax) { V3 d = ax == 0 ? new V3(1, 0, 0) : ax == 1 ? new V3(0, 1, 0) : new V3(0, 0, 1); d = d * -Math.Sign(a); double p = 0; foreach (var n in b.noz) { double k = V3.Dot(n[1], d); if (k > 0) p += k * k * 12; } return a * b.m / Math.Max(p, .001); }
    static int Main(string[] a)
    {
        int n = a.Length > 0 ? int.Parse(a[0]) : 40, s = a.Length > 1 ? int.Parse(a[1]) : 1, good = 0; var T = new List<double>(); crew = a.Length > 2 && a[2] == "crew"; both = a.Length > 2 && a[2] == "both"; if (n == 0) return Fly(s, true, T) ? 0 : 1;
        for (int i = 0; i < n; i++) if (Fly(s + i, false, T)) good++; T.Sort(); fuels.Sort(); hits.Sort(); Console.WriteLine(good + " of " + n + " docked. Minutes: middle " + (T.Count > 0 ? T[T.Count / 2].ToString("F1") + ", longest " + T[T.Count - 1].ToString("F1") + ". Fuel t: middle " + fuels[T.Count / 2].ToString("F2") + ", most " + fuels[T.Count - 1].ToString("F2") + ". Fastest touch " + hits[T.Count - 1].ToString("F2") + " m/s" : "")); return good == n ? 0 : 1;
    }
}
