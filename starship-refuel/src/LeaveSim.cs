// Test flights for leaving a ship after undocking, with KSP's rule for which thruster nozzles fire:
// two Starships back to back, about a metre between the hulls.
// mcs LeaveSim.cs Leave.cs Meet.cs Dock.cs && mono LeaveSim.exe [flights] [seed] ["turn": what happened before, a ship that turns round right after undocking]
using System; using System.Collections.Generic; using StarshipRefuel;
static class LeaveSim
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

    static readonly List<double> minutes = new List<double>(), fuels = new List<double>(), least = new List<double>(), burns = new List<double>();
    const double Reach = 60;

    // The gap between the two hulls, as 9 m wide cylinders with rounded ends
    static double Gap(Body a, Body b)
    {
        double best = 1e9;
        for (int i = 0; i <= 88; i++)
        {
            V3 p = a.r + a.Y * (-20 + i * .5) - b.r; double t = Math.Max(-20, Math.Min(24, V3.Dot(p, b.Y)));
            best = Math.Min(best, (p - b.Y * t).Mag);
        }
        return best - 9;
    }

    // Docked back to back, noses the same way, then let go with the small speeds and turns that a joint leaves behind
    static void Start(Random q, out double mu, out Body it, out Body me)
    {
        bool earth = q.Next(2) == 0; mu = earth ? 3.986e14 : 3.5316e12; double r0 = earth ? 6.371e6 + U(q, 1.8e5, 6e5) : 6e5 + U(q, 8e4, 3e5);
        it = Ship(q, U(q, 130, 1500)); me = Ship(q, U(q, 130, 1500));
        it.r = new V3(r0, 0, 0); it.v = new V3(0, Math.Sqrt(mu / r0) * U(q, .999, 1.004), 0);
        me.Y = it.Y; me.X = -it.X; me.Z = V3.Cross(me.X, me.Y);
        // the noses tipped together by up to 2.2 degrees, as in the flight where two ships hit each other
        double lean = U(q, 0, .028); me.X = me.X.Turn(it.Z, -lean); me.Y = me.Y.Turn(it.Z, -lean); me.Z = V3.Cross(me.X, me.Y);
        me.r = it.r - it.X * (10.3 - 21 * Math.Sin(lean)) + it.Y * U(q, -.3, .3);
        me.v = it.v + Dir(q) * U(q, 0, .02); me.w = Dir(q) * U(q, 0, .001); it.w = Dir(q) * U(q, 0, .001);
    }

    static bool Fly(int seed, bool print, bool turn)
    {
        var q = new Random(seed); double mu; Body it, me; Start(q, out mu, out it, out me);
        var g = new Leave { mu = mu, reach = Reach, way = -it.X }; V3 face = me.X, up = turn ? -it.v.Unit : me.Y;
        double dt = .02, t = 0, fuel = 0, near = Gap(me, it), bias = U(q, .85, 1.15), first = near; LeaveLeg last = g.leg; int n = 0;
        for (; t < 1800 && g.leg != LeaveLeg.Done && near > .05; t += dt)
        {
            g.accel = Weakest(me) * .9;
            V3 acc = turn ? new V3(0, 0, 0) : g.Go(me.r, me.v + Dir(q) * 2e-4, it.r, it.v, dt);
            V3 err = turn ? Dock.Error(me.Y, me.X, up, me.X.Off(up).Unit) : Dock.Error(me.X, me.Y, face, up);
            fuel += Push(me, acc, err, bias, dt, mu);
            it.v = it.v + Pull(mu, it.r) * dt; it.r = it.r + it.v * dt; it.w = it.w * (1 - .1 * dt); it.Spin(dt);
            if (n++ % 5 == 0) near = Math.Min(near, Gap(me, it));
            if (print && (g.leg != last || n % 1500 == 0)) 
                Console.WriteLine(t.ToString("F0") + " s " + g.leg + ", centres " + g.far.ToString("F1") + " m, hulls " + Gap(me, it).ToString("F2") + " m");
            last = g.leg;
        }
        return Judge(q, seed, print, mu, g, it, me, t, fuel, first, near);
    }

    // Three orbits of coasting, and a braking burn of 60 m/s some time later, as Fly home does it
    static bool Judge(Random q, int seed, bool print, double mu, Leave g, Body it, Body me, double t, double fuel, double first, double near)
    {
        double T = 2 * Math.PI * Math.Sqrt(Math.Pow(it.r.Mag, 3) / mu), low = Leave.Least(mu, me.r, me.v, it.r, it.v, 3 * T);
        V3 r = me.r, v = me.v, R = it.r, W = it.v; double wait = U(q, 60, 3 * T); Orbits.Coast(mu, ref r, ref v, wait); Orbits.Coast(mu, ref R, ref W, wait);
        double burn = Leave.Least(mu, r, v - v.Unit * 60, R, W, 600);
        bool ok = g.leg == LeaveLeg.Done && near > Math.Max(.02, first - .3) && low > Reach;
        if (print || !ok) Console.WriteLine(string.Format("{0} seed {1} {2} after {3:F1} min, hulls {4:F2} m at first, {5:F2} at least; "
            + "centres in three orbits {6:F0} m at least (it said {7:F0}); "
            + "braking after {8:F0} s passes at {9:F0} m; fuel {10:F2} t",
            ok ? "clear" : "FAILED", seed, g.leg, t / 60, first, near, low, g.nearest, wait, burn, fuel));
        if (ok) { minutes.Add(t / 60); fuels.Add(fuel); least.Add(low); burns.Add(burn); }
        return ok;
    }

    static int Main(string[] a)
    {
        int n = a.Length > 0 ? int.Parse(a[0]) : 40, s = a.Length > 1 ? int.Parse(a[1]) : 1, good = 0; bool turn = a.Length > 2 && a[2] == "turn";
        if (n == 0) return Fly(s, true, turn) ? 0 : 1;
        for (int i = 0; i < n; i++) if (Fly(s + i, false, turn)) good++;
        minutes.Sort(); fuels.Sort(); least.Sort(); burns.Sort(); int k = good;
        Console.WriteLine(good + " of " + n + " got clear.");
        if (k > 0) Console.WriteLine(string.Format("Minutes: middle {0:F1}, longest {1:F1}. "
            + "Fuel t: middle {2:F2}, most {3:F2}. Nearest in three orbits {4:F0} m. "
            + "Braking burn passes at {5:F0} m at worst, {6} of {7} under 60 m",
            minutes[k / 2], minutes[k - 1], fuels[k / 2], fuels[k - 1], least[0], burns[0], burns.FindAll(x => x < 60).Count, k));
        return good == n ? 0 : 1;
    }
}
