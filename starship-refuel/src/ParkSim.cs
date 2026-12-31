// Test flights for parking beside another ship, with KSP's rule for which thruster nozzles fire, and then three hours without thrust.
// mcs ParkSim.cs Park.cs Meet.cs Dock.cs && mono ParkSim.exe [flights] [seed] [reach of both ships together, m]
using System; using System.Collections.Generic; using StarshipRefuel;
static class ParkSim
{
    // X, Y, Z: the ship's axes (Y = nose, X = heat shield, the doors look along -X); w: its turning; noz: each nozzle's place and direction, both in those axes
    class Body
    {
        public V3 r, v, X, Y, Z, w, I; public double m; public List<V3[]> noz = new List<V3[]>();
        public V3 Out(V3 a) { return X * a.x + Y * a.y + Z * a.z; }
        public V3 In(V3 a) { return new V3(V3.Dot(a, X), V3.Dot(a, Y), V3.Dot(a, Z)); }
        public void Spin(double dt)
        {
            V3 k = Out(w); double a = k.Mag * dt;
            if (a < 1e-15) return;
            X = X.Turn(k, a); Y = Y.Turn(k, a).Off(X).Unit; Z = V3.Cross(X, Y); X = X.Unit;
        }
    }
    static double U(Random q, double a, double b) { return a + (b - a) * q.NextDouble(); }
    static V3 Dir(Random q)
    {
        V3 a;
        do a = new V3(U(q, -1, 1), U(q, -1, 1), U(q, -1, 1)); while (a.Mag > 1 || a.Mag < .1);
        return a.Unit;
    }
    static Body Ship(Random q, double m)
    {
        var b = new Body { m = m, I = new V3(m * 230, m * 18, m * 230) }; V3 y = new V3(0, 1, 0);
        b.X = Dir(q); b.Y = V3.Cross(b.X, Dir(q)).Unit; b.Z = V3.Cross(b.X, b.Y);
        foreach (double h in new[] { 5.6, 37.0 }) foreach (double az in new[] { 114.0, 246 })
        {
            double a = az / 57.29578, lean = 24 / 57.29578, f = az > 180 ? -1 : 1;
            V3 o = new V3(Math.Cos(a), 0, Math.Sin(a)), t = new V3(-Math.Sin(a), 0, Math.Cos(a));
            foreach (V3 d in new[] { t, -t, y, -y, o * Math.Cos(lean) - t * (f * Math.Sin(lean)) }) b.noz.Add(new[] { o * 4.8 + y * (h - 24), d });
        }
        return b;
    }
    // What the thrusters can push along an axis, the weaker way, kN
    static double Cap(Body b, V3 d)
    {
        double p = 0, m = 0;
        foreach (var n in b.noz) { double k = V3.Dot(n[1], d); if (k > 0) p += k * k * 12; else m += k * k * 12; }
        return Math.Min(p, m);
    }
    static double Weakest(Body b) { return Math.Min(Cap(b, new V3(1, 0, 0)), Math.Min(Cap(b, new V3(0, 1, 0)), Cap(b, new V3(0, 0, 1)))) / b.m; }
    static double Need(Body b, double a, int ax)
    {
        V3 d = ax == 0 ? new V3(1, 0, 0) : ax == 1 ? new V3(0, 1, 0) : new V3(0, 0, 1); d = d * -Math.Sign(a); double p = 0;
        foreach (var n in b.noz) { double k = V3.Dot(n[1], d); if (k > 0) p += k * k * 12; }
        return a * b.m / Math.Max(p, .001);
    }
    static V3 Pull(double mu, V3 r) { return r * (-mu / Math.Pow(r.Mag, 3)); }
    static readonly List<double> minutes = new List<double>(), fuels = new List<double>(), ends = new List<double>();

    static void Start(Random q, double reach, out double mu, out Body it, out Body me)
    {
        bool earth = q.Next(3) == 0; mu = earth ? 3.986e14 : 3.5316e12;
        double r0 = (earth ? 6.371e6 + U(q, 1.8e5, 6e5) : 6e5 + U(q, 8e4, 3e5)), far = Math.Exp(U(q, Math.Log(reach + 5), Math.Log(1800)));
        // never faster than its thrusters can stop before the other ship
        it = Ship(q, U(q, 100, 1500)); me = Ship(q, U(q, 180, 750));
        it.r = new V3(r0, 0, 0).Turn(new V3(0, 1, 0), U(q, 0, 1));
        it.v = V3.Cross(new V3(0, 0, 1), it.r).Unit * (Math.Sqrt(mu / r0) * U(q, .999, 1.004)) + Dir(q) * U(q, 0, 2);
        me.r = it.r + Dir(q) * far;
        me.v = it.v + Dir(q) * U(q, 0, Math.Min(12, .7 * Math.Sqrt(2 * Weakest(me) * (far - reach)))); me.w = Dir(q) * U(q, 0, .04);
    }

    // One step of the thrusters and wheels; returns the fuel burned, t
    static double Push(Body me, V3 acc, V3 err, double bias, double dt, double mu)
    {
        V3 a = me.In(acc), u = new V3(Need(me, a.x, 0), Need(me, a.y, 1), Need(me, a.z, 2)).Max(1);
        double l = Dock.Limiter(Math.Max(Math.Abs(u.x), Math.Max(Math.Abs(u.y), Math.Abs(u.z)))), fuel = 0;
        V3 s = Keep(u * (1 / l)), w = Dock.Steer(me.In(err), me.w, me.I, new V3(2000, 900, 2000)), force = new V3(0, 0, 0);
        V3 T = new V3(w.x * 2000, w.y * 900, w.z * 2000);
        foreach (var n in me.noz)
        {
            double p = Math.Min(1, Math.Max(0, -V3.Dot(n[1], s))) * 12 * l * bias; V3 f = n[1] * -p;
            force = force + f; T = T + V3.Cross(n[0], f); fuel += p / 2.746 / 1000 * dt;
        }
        me.v = me.v + (Pull(mu, me.r) + me.Out(force) * (1 / me.m)) * dt; me.r = me.r + me.v * dt;
        V3 h = new V3(me.I.x * me.w.x, me.I.y * me.w.y, me.I.z * me.w.z), dw = T - V3.Cross(me.w, h);
        me.w = me.w + new V3(dw.x / me.I.x, dw.y / me.I.y, dw.z / me.I.z) * dt; me.Spin(dt);
        return fuel;
    }
    static V3 Keep(V3 s) { return new V3(Math.Abs(s.x) < .05 ? 0 : s.x, Math.Abs(s.y) < .05 ? 0 : s.y, Math.Abs(s.z) < .05 ? 0 : s.z); }

    static bool Fly(int seed, bool print, double reach)
    {
        var q = new Random(seed); double mu; Body it, me; Start(q, reach, out mu, out it, out me);
        var g = new Park { mu = mu, reach = reach, up = me.Y }; double dt = .02, t = 0, fuel = 0, near = 1e9, bias = U(q, .85, 1.15), noise = 2e-4;
        V3 err = new V3(0, 0, 0); ParkLeg last = g.leg;
        for (; t < 5400 && g.leg != ParkLeg.Done; t += dt)
        {
            g.accel = Weakest(me) * .9;
            V3 acc = g.Go(me.r, me.v + Dir(q) * noise, it.r, it.v, err.Mag, me.Out(me.w), dt); err = Dock.Error(me.X * -1, me.Y, g.face, g.up);
            fuel += Push(me, acc, err, bias, dt, mu);
            it.v = it.v + Pull(mu, it.r) * dt; it.r = it.r + it.v * dt; near = Math.Min(near, (me.r - it.r).Mag);
            if (print && (g.leg != last || (int)(t / dt) % 3000 == 0))
                Console.WriteLine(t.ToString("F0") + " s " + g.leg + ", " + g.left.ToString("F2") + " m to go, off by "
                    + (g.error * 1000).ToString("F2") + " mm/s");
            last = g.leg;
        }
        return Judge(seed, print, reach, mu, g, it, me, t, fuel, near, err.Mag * 57.3);
    }

    // Three hours of time warp: it may never come nearer than both ships' reach, and should not wander off
    static bool Judge(int seed, bool print, double reach, double mu, Park g, Body it, Body me, double t, double fuel, double near, double off)
    {
        double start = (me.r - it.r).Mag, low = 1e9, end = 0; V3 r = me.r, v = me.v, R = it.r, W = it.v;
        for (int i = 0; i < 1080; i++)
        {
            Orbits.Coast(mu, ref r, ref v, 10); Orbits.Coast(mu, ref R, ref W, 10);
            end = (r - R).Mag; low = Math.Min(low, end);
        }
        bool ok = g.leg == ParkLeg.Done && near > reach - 1 && low > reach + 10 && end < start + 150 && Math.Abs(end - start - 3 * g.Drift) < 25;
        if (print || !ok) Console.WriteLine(string.Format("{0} seed {1} {2} {3} after {4:F1} min at {5:F1} m, nearest {6:F0}, doors off {7:F1} deg; "
            + "in three hours nearest {8:F1}, end {9:F1} m (it said {10:F0}), fuel {11:F2} t",
            ok ? "parked" : "FAILED", seed, g.leg, g.side > 0 ? "ahead" : "behind",
            t / 60, start, near, off, low, end, start + 3 * g.Drift, fuel));
        if (ok) { minutes.Add(t / 60); fuels.Add(fuel); ends.Add(end - start); }
        return ok;
    }

    static int Main(string[] a)
    {
        int n = a.Length > 0 ? int.Parse(a[0]) : 40, s = a.Length > 1 ? int.Parse(a[1]) : 1, good = 0;
        double reach = a.Length > 2 ? double.Parse(a[2]) : 80;
        if (n == 0) return Fly(s, true, reach) ? 0 : 1;
        for (int i = 0; i < n; i++) if (Fly(s + i, false, reach)) good++;
        minutes.Sort(); fuels.Sort(); ends.Sort(); int k = good;
        Console.WriteLine(good + " of " + n + " parked.");
        if (k > 0) Console.WriteLine(string.Format("Minutes: middle {0:F1}, longest {1:F1}. Fuel t: middle {2:F2}, most {3:F2}. "
            + "Drift in three hours: {4:F0} to {5:F0} m away",
            minutes[k / 2], minutes[k - 1], fuels[k / 2], fuels[k - 1], ends[0], ends[k - 1]));
        return good == n ? 0 : 1;
    }
}
