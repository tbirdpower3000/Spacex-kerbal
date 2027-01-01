// Test flights for Dips.cs, outside the game: the whole way from the Moon (or the Mun) to a low orbit, with errors the guidance isn't told about.
//   dipsim.exe <Earth or Kerbin> <flights> <far end after the engine braking, km> <most heat, W/cm2> [trace or track]
// track: one flight without errors, and every step in the air for heat.py: s, m/s, kg/m3, speed of sound.
// Errors: drag -10 to +30 % against the plan, air that is thicker or thinner from dip to dip (15 %, one standard deviation),
// engines 1 %, and the height of the first pass 3 km. The air is the same as in Sim.cs. Ends with an error code when a ship is lost,
// or gets more than a tenth hotter than planned.
using System;
using System.Collections.Generic;
using StarshipAutopilot;

static class DipSim
{
    const double Day = 86400;
    static readonly double[] zh = { 0, 8, 15, 21, 30, 42, 49.75, 60, 75, 91, 100, 110, 120, 140 },
        zt = { 293, 250, 213, 213, 230, 258, 268, 247, 206, 191, 206, 256, 375, 560 },
        eh = { 0, 10, 20, 30, 40, 50, 60, 70, 80, 86, 90, 95, 100, 105, 110, 120, 130, 140 },
        er =
        {
            1.225, .4135, .0889, .01841, .003996, .001027, 3.097e-4, 8.283e-5, 1.846e-5,
            6.958e-6, 3.416e-6, 1.393e-6, 5.604e-7, 2.325e-7, 9.708e-8, 2.222e-8, 8.152e-9, 3.831e-9,
        },
        el = Array.ConvertAll(er, x => Math.Log(x));

    class Result
    {
        public bool home;
        public double dips, days, engines, celsius, fuel, high, inAir;
    }

    static double Line(double[] x, double[] y, double v)
    {
        int i = 1;
        while (i < x.Length - 1 && x[i] < v)
            i++;
        return y[i - 1] + (y[i] - y[i - 1]) * (v - x[i - 1]) / (x[i] - x[i - 1]);
    }

    static Air Earth(double h)
    {
        return new Air { rho = Math.Exp(Line(eh, el, h / 1000)), sound = Math.Sqrt(1.4 * 287 * Line(zh, zt, h / 1000)) };
    }

    static Air Kerbin(double h)
    {
        double t = h < 11000 ? 288 - 6.5e-3 * h : 217,
            p = 101.325 * Math.Exp(-h / 5600);
        return new Air { p = p, rho = p * 1000 / (287 * t), sound = Math.Sqrt(1.4 * 287 * t) };
    }

    static World Planet(bool earth)
    {
        if (earth)
            return new World { mu = 3.98600435e14, radius = 6371000, top = 140000, spin = new V3(0, 0, 2 * Math.PI / 86164.1), air = Earth };
        return new World { mu = 9.81 * 600000.0 * 600000, radius = 600000, top = 70000, spin = new V3(0, 0, 2.9157e-4), air = Kerbin };
    }

    static double Normal(Random r)
    {
        return Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
    }

    class Ship
    {
        public World w;
        public V3 r, v;
        public double mass, drag, day = 1, heat, slowing;
        public static bool track;

        V3 Pull(V3 at)
        {
            return at * (-w.mu / Math.Pow(at.Mag, 3));
        }

        public void Move(V3 nose, double push, double dt)
        {
            V3 more = nose * (push / mass);
            double h = r.Mag - w.radius;
            slowing = 0;
            if (h < w.top)
            {
                Air a = w.air(h);
                V3 wind = v - V3.Cross(w.spin, r);
                double s = wind.Mag,
                    rho = a.rho * day,
                    area = Home.Drag(Math.PI / 2, s / a.sound) * Home.Fast(s / a.sound) * Home.Thin(rho * s) * drag;
                V3 d = wind * (-.5 * rho * s * area / 1000 / mass);
                slowing = d.Mag;
                more = more + d;
                heat = Math.Max(heat, 1.7415e-8 * Math.Sqrt(rho / 4.5) * s * s * s);
                if (track)
                    Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, "air {0} {1:F2} {2:E5} {3:F2}", dt, s, rho, a.sound));
            }
            V3 now = Pull(r),
                next = r + v * dt + (now + more) * (.5 * dt * dt);
            v = v + more * dt + (now + Pull(next)) * (.5 * dt);
            r = next;
            mass -= push / (365 * 9.80665) * dt;
        }
    }

    /// On the way in from the Moon, 25 minutes before the nearest point.
    static Ship Coming(bool earth, Random rnd, double off)
    {
        World w = Planet(earth);
        double far = earth ? 384.4e6 : 12e6,
            near = w.radius + w.top + (earth ? 20e3 : 10e3) + off * 3e3 * Normal(rnd),
            tilt = rnd.NextDouble() * .9,
            v0 = Math.Sqrt(2 * w.mu * (1 / near - 1 / (far + near)));
        var s = new Ship { w = w, mass = earth ? 300 : 320, drag = 1.1 + off * .2 * (2 * rnd.NextDouble() - 1) };
        s.r = new V3(near, 0, 0);
        s.v = new V3(0, -v0 * Math.Cos(tilt), -v0 * Math.Sin(tilt));
        for (int i = 0; i < 1500; i++)
            s.Move(new V3(1, 0, 0), 0, 1);
        s.v = s.v * -1;
        return s;
    }

    static void Say(Dips g, Ship s, double day)
    {
        double high = g.count > 0 ? (Dips.High(s.r, s.v, s.w.mu) - s.w.radius) / 1000 : 0;
        Console.WriteLine("dip {0,2}, day {1:F2}: far end {2:F0} km, lowest {3:F1} km, drag x{4:F2}", g.count, day, high, g.plan.low / 1000, g.kD);
        Console.WriteLine("        engines so far {0:F0} m/s, air {1:F0} m/s", g.spent, g.saved);
    }

    /// How hot tiles get that shine the heat away again: 85 % as well as a black body.
    static double Celsius(double heat)
    {
        return Math.Pow(heat * 1e4 / (.85 * 5.67e-8), .25) - 273;
    }

    static double Pace(Dip phase, double h, double top)
    {
        if (phase == Dip.Trim || phase == Dip.Raise || phase == Dip.Brake || h < top * 1.02)
            return .5;
        return phase == Dip.Arrive ? 1 : Math.Min(15, Math.Max(.5, (h - top) / 12000));
    }

    static Result Fly(bool earth, int seed, double first, double heat, bool trace)
    {
        var rnd = new Random(900 + seed);
        double off = trace ? 0 : 1,
            t = 0;
        Ship s = Coming(earth, rnd, off);
        double start = s.mass;
        var g = new Dips(s.w) { most = earth ? 7355 : 3900, heatMost = heat, firstHigh = first };
        g.endHigh = earth ? 250e3 : 90e3;
        g.endLow = earth ? 200e3 : 80e3;
        var o = new Result();
        int was = -1;
        while (t < 200 * Day && g.phase != Dip.Done && g.phase != Dip.Lost)
        {
            double h = s.r.Mag - s.w.radius,
                dt = Pace(g.phase, h, s.w.top);
            DipOrder order = g.Step(s.r, s.v, s.mass, s.slowing, dt);
            if (g.count != was)
            {
                was = g.count;
                s.day = Math.Max(.5, 1 + off * .15 * Normal(rnd));
                if (trace)
                    Say(g, s, t / Day);
            }
            s.Move(order.nose, order.push * (1 + off * .01 * Normal(rnd)), dt);
            o.inAir += h < s.w.top ? dt / 60 : 0;
            t += dt;
        }
        o.home = g.phase == Dip.Done;
        o.dips = g.count;
        o.days = t / Day;
        o.engines = g.spent;
        o.celsius = Celsius(s.heat);
        o.fuel = start - s.mass;
        o.high = (s.r.Mag - s.w.radius) / 1000;
        if (!o.home)
            Console.WriteLine("flight {0} lost: {1}, {2} dips", seed, g.why, g.count);
        if (o.celsius > 1.1 * Celsius(heat))
        {
            Console.WriteLine("flight {0} got too hot: {1:F0} degrees C", seed, o.celsius);
            o.home = false;
        }
        return o;
    }

    static void Show(string what, List<Result> all, Func<Result, double> of)
    {
        var l = all.ConvertAll(x => of(x));
        l.Sort();
        Console.WriteLine("  {0}: {1:F1} at least, {2:F1} in the middle, {3:F1} at most", what, l[0], l[l.Count / 2], l[l.Count - 1]);
    }

    static int Main(string[] a)
    {
        bool earth = a[0] == "Earth",
            trace = a.Length > 4;
        Ship.track = trace && a[4] == "track";
        int n = trace ? 1 : int.Parse(a[1]);
        var good = new List<Result>();
        for (int i = 0; i < n; i++)
        {
            Result r = Fly(earth, i, double.Parse(a[2]) * 1000, double.Parse(a[3]), trace);
            if (r.home)
                good.Add(r);
        }
        Console.WriteLine("{0}, far end {1} km, heat {2} W/cm2: {3} of {4} reached low orbit", a[0], a[2], a[3], good.Count, n);
        if (good.Count > 0)
        {
            Show("dips", good, x => x.dips);
            Show("days", good, x => x.days);
            Show("minutes in the air", good, x => x.inAir);
            Show("engines, m/s", good, x => x.engines);
            Show("fuel, t", good, x => x.fuel);
            Show("tiles, degrees C", good, x => x.celsius);
            Show("height at the end, km", good, x => x.high);
        }
        return good.Count == n ? 0 : 1;
    }
}
