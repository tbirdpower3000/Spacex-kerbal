// Known-answer, safety and fault tests for the flight guidance. Each names the requirement it proves (REQUIREMENTS.md).
using System;
using System.Collections.Generic;
using StarshipAutopilot;

static partial class Tests
{
    static int failed;
    static readonly CultureHold hold = new CultureHold();

    class CultureHold
    {
        public CultureHold()
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        }
    }

    static void Is(string id, string what, bool ok, string saw)
    {
        if (!ok)
            failed++;
        Console.WriteLine("{0} {1} {2}: {3}", ok ? "PASS" : "FAIL", id, what, saw);
    }

    static void Near(string id, string what, double got, double want, double within)
    {
        Is(
            id,
            what,
            Math.Abs(got - want) <= within,
            string.Format("{0:G8}, should be {1:G8} within {2:G3}", got, want, within)
        );
    }

    static int Main()
    {
        if (hold == null)
            return 1;
        Orbits();
        Falling();
        Rocket();
        Arms();
        Pointing();
        WholeFlight();
        BadReadings();
        LongGap();
        BadOrders();
        ShipReadings();
        Systems();
        Console.WriteLine(failed == 0 ? "ALL PASS" : failed + " FAILED");
        return failed == 0 ? 0 : 1;
    }

    // ---- maths against exact answers

    static void Orbits()
    {
        World w = Plant.Kerbin();
        double low = w.radius + 80000,
            high = w.radius + 200000,
            a = (low + high) / 2;
        V3 r = new V3(low, 0, 0),
            vo = new V3(0, Math.Sqrt(w.mu * (2 / low - 1 / a)), 0),
            v = vo - V3.Cross(w.spin, r);
        var c = new Climb(w, r);
        double l,
            h;
        c.Ends(r, v, out l, out h);
        Near("FS-10", "lowest point of an 80 x 200 km orbit, m", l, 80000, .01);
        Near("FS-10", "highest point of an 80 x 200 km orbit, m", h, 200000, .01);
        double half = Math.PI * Math.Sqrt(a * a * a / w.mu);
        Near("FS-10", "seconds from lowest to highest point (Kepler)", c.ToTop(r, vo), half, .01);
    }

    static void Falling()
    {
        World w = Plant.Bare();
        var g = new Guide(w, new Booster()) { target = new V3(w.radius, 0, 0) };
        V3 at;
        double t,
            start = w.radius + 20000;
        bool landed = g.Fall(new V3(start, 0, 0), new V3(0, 0, 0), 300, 0, out at, out t);
        // time to fall straight down between two distances from a point mass, from rest
        double x = w.radius / start,
            exact = Math.Sqrt(start * start * start / (2 * w.mu)) * (Math.Acos(Math.Sqrt(x)) + Math.Sqrt(x * (1 - x)));
        Is("FS-10", "a fall without air reaches the ground", landed, t.ToString("F3") + " s");
        Near("FS-10", "seconds to fall 20 km without air", t, exact, .02);

        World k = Plant.Kerbin();
        double q;
        V3 r = new V3(k.radius + 80000, 0, 0),
            still = new V3(0, 0, 0);
        V3 pull = new Guide(k, new Booster()) { target = r }.Accel(r, still, 300, 48, out q);
        double want = -k.mu / (r.Mag * r.Mag) + k.spin.z * k.spin.z * r.Mag;
        Near("FS-10", "pull on a craft turning with the planet, m/s2", pull.x, want, 1e-9);
        Near("FS-10", "no air force above the air, kPa", q, 0, 0);
    }

    static void Rocket()
    {
        var b = new Booster();
        Near("FS-10", "33 engines at sea level, kN", b.Thrust(33, 101.325), 33 * b.f1Sl, 1e-6);
        Near("FS-10", "33 engines in space, kN", b.Thrust(33, 0), 33 * b.f1Vac, 1e-6);
        Guide g = new Guide(Plant.Bare(), b) { target = new V3(600000, 0, 0) };
        g.w.mu = 1e-9; // no pull, so the rocket equation is exact
        double t,
            used,
            m0 = 400,
            v0 = 1000,
            vEnd,
            ve = b.Isp(0) * Guide.G0;
        g.w.air = h => new Air { sound = 300 };
        g.Brake(new V3(900000, 0, 0), new V3(-v0, 0, 0), m0, .85, out t, out used);
        vEnd = v0 - ve * Math.Log(m0 / (m0 - used));
        Near(
            "FS-10",
            "braking burn against the rocket equation, speed left in m/s (0.5 % of the 986 m/s it takes off)",
            vEnd,
            Math.Sqrt(2.7 * 2.7 + 2 * g.slowRate * (g.slowFrom - 8)),
            5
        );
    }

    static void Arms()
    {
        var d = new Damper { p = new V3(1, 0, 0), v = new V3(2, 0, 0) };
        double t = 0;
        for (; t < 2 - 1e-9; t += .001)
            d.Step(.001);
        double exact = (1 + (2 + d.rate * 1) * t) * Math.Exp(-d.rate * t); // a critically damped spring
        Near("FS-10", "the arms' damper after 2 s, m", d.p.x, exact, .005);
        double peak = 0,
            sink = 0;
        foreach (double speed in new[] { 1.0, 2, 4 })
        {
            d = new Damper
            {
                p = new V3(1.5, .3, 1),
                v = new V3(speed * .7, -speed * .7, 0),
                lean = new V3(.12, 0, .1),
            };
            for (int i = 0; i < 1000 && !d.Still; i++)
                d.Step(.02);
            Is("FS-08", "the arms stop a ship at " + speed + " m/s within 20 s", d.Still, "still: " + d.Still);
            peak = Math.Max(peak, d.peak);
            sink = Math.Min(sink, d.sink);
        }
        Is(
            "FS-08",
            "the arms' hardest pull stays under 14 m/s2",
            peak < 14,
            peak.ToString("F1") + " m/s2, sinks " + (-sink).ToString("F1") + " m"
        );
    }

    static void Pointing()
    {
        V3 x = new V3(1, 0, 0),
            y = new V3(0, 1, 0),
            z = new V3(0, 0, 1);
        V3 e = Attitude.Error(x, y, z, z);
        Near("FS-10", "turn from x to y, radians about z", e.z, Math.PI / 2, 1e-9);
        Near("FS-10", "nothing to turn when already pointing there", Attitude.Error(x, x, y, y).Mag, 0, 1e-9);
        V3 huge = Attitude.Command(new V3(9, -9, 9), new V3(-5, 5, 0), new V3(1e6, 1e6, 1e6), new V3(1, 1, 1));
        bool capped = Math.Abs(huge.x) <= 1 && Math.Abs(huge.y) <= 1 && Math.Abs(huge.z) <= 1;
        Is("FS-06", "steering commands stay between -1 and 1", capped, huge.x + ", " + huge.y + ", " + huge.z);
        Near("FS-06", "no command without turning force", Attitude.Command(x, x, x, new V3(0, 0, 0)).Mag, 0, 0);
    }

    // ---- whole flights

    class Flown
    {
        public Phase end;
        public int badOrders,
            wrongTurns;
        public double fuel,
            time;
        public Craft last;
        public Order final;
        public Guard guard = new Guard();
    }

    /// Flies the booster home. spoil: changes a reading before the guidance sees it.
    static Flown Fly(Func<double, Craft, Craft> spoil)
    {
        Craft s;
        Guide g = Plant.Start(out s);
        var f = new Flown();
        double arms = 0;
        Phase was = g.phase;
        for (; f.time < 600; f.time += Plant.Dt)
        {
            Order o = f.final = f.guard.Step(g, spoil(f.time, s), Plant.Dt);
            if (Check.Orders(o) != null)
                f.badOrders++;
            if (!Allowed(was, g.phase))
                f.wrongTurns++;
            was = g.phase;
            arms = Math.Max(0, Math.Min(1, arms + (o.closeArms ? 1 : -1) * Plant.Dt / 5));
            if (arms >= 1 && g.InReach(s))
                g.phase = Phase.Caught;
            if (g.phase >= Phase.Caught || s.r.Mag < g.w.radius)
                break;
            Plant.Move(g, o, ref s);
        }
        f.end = g.phase;
        f.fuel = s.prop;
        f.last = s;
        return f;
    }

    /// The order of events. Landing may swap between 13 and 3 engines, and holding may drop back to 3.
    static bool Allowed(Phase a, Phase b)
    {
        if (a == b || b == Phase.Lost || b == a + 1)
            return true;
        return a == Phase.Landing3 && b == Phase.Landing13 || a == Phase.Hold && b == Phase.Landing3;
    }

    static string Tell(Flown f)
    {
        return string.Format(
            "{0} at {1:F0} s, {2:F0} t left, {3} readings refused",
            f.end,
            f.time,
            f.fuel,
            f.guard.rejected
        );
    }

    static void WholeFlight()
    {
        Flown a = Fly((t, s) => s),
            b = Fly((t, s) => s);
        Is("FS-07", "a normal return is caught", a.end == Phase.Caught, Tell(a));
        Is("FS-09", "the fuel worked out at separation is enough", a.fuel > 0, a.fuel.ToString("F1") + " t left");
        Is("FS-02", "phases only follow the planned order", a.wrongTurns == 0, a.wrongTurns + " wrong changes");
        Is("FS-06", "every order is in range", a.badOrders == 0, a.badOrders + " bad orders");
        Is("FS-05", "a normal flight has nothing refused", a.guard.rejected == 0, a.guard.rejected + " refused");
        bool same = a.time == b.time && a.fuel == b.fuel && (a.last.r - b.last.r).Mag == 0;
        Is("FS-11", "the same start gives exactly the same flight", same, Tell(b));
        double left = 0;
        Flown dry = Fly(
            (t, s) =>
            {
                if (t > 100)
                    s.prop = left;
                return s;
            }
        );
        Is(
            "FS-03",
            "out of fuel: it says so and shuts the engines down",
            dry.end == Phase.Lost && dry.final.engines == 0,
            Tell(dry)
        );
    }

    // ---- faults

    static readonly Dictionary<string, Func<Craft, Craft>> Faults = new Dictionary<string, Func<Craft, Craft>>
    {
        {
            "speed not a number",
            s =>
            {
                s.v = new V3(double.NaN, 0, 0);
                return s;
            }
        },
        {
            "no direction",
            s =>
            {
                s.nose = new V3(0, 0, 0);
                return s;
            }
        },
        {
            "position zero",
            s =>
            {
                s.r = new V3(0, 0, 0);
                return s;
            }
        },
        {
            "mass zero",
            s =>
            {
                s.mass = 0;
                return s;
            }
        },
        {
            "fuel infinite",
            s =>
            {
                s.prop = double.PositiveInfinity;
                return s;
            }
        },
    };

    static void BadReadings()
    {
        int lost = 0,
            tried = 0,
            unseen = 0;
        string which = "";
        foreach (var kind in Faults)
        foreach (double at in new[] { 0.0, 5, 100, 200, 230, 260 })
        {
            Flown f = Fly((t, s) => t >= at - 1e-6 && t < at + .24 ? kind.Value(s) : s);
            tried++;
            if (f.guard.rejected == 0)
                unseen++;
            if (f.end != Phase.Caught || f.badOrders > 0)
            {
                lost++;
                which += " [" + kind.Key + " at " + at + " s]";
            }
        }
        Is("FS-05", "every bad reading is noticed", unseen == 0, unseen + " of " + tried + " missed");
        Is(
            "FS-05",
            "a quarter second of bad readings never loses the booster",
            lost == 0,
            lost + " of " + tried + " lost" + which
        );
    }

    static void LongGap()
    {
        Craft s;
        Guide g = Plant.Start(out s);
        var guard = new Guard();
        Order o = guard.Step(g, s, Plant.Dt);
        for (int i = 0; i < 60; i++) // to the flip, engines lit
            o = guard.Step(g, s, Plant.Dt);
        int lit = o.engines;
        s.v = new V3(double.NaN, 0, 0);
        o = guard.Step(g, s, Plant.Dt);
        bool held = o.engines == lit;
        for (double t = 0; t < Guard.Hold + .1; t += Plant.Dt)
            o = guard.Step(g, s, Plant.Dt);
        Is("FS-04", "a short gap holds the last good order", lit > 0 && held, lit + " engines before, held: " + held);
        Is(
            "FS-04",
            "a gap over " + Guard.Hold + " s shuts the engines down",
            guard.Cut && o.engines == 0 && o.throttle == 0,
            o.engines + " engines, fault: " + guard.fault
        );
        bool down = HoldsNearArms();
        Is("FS-04", "in the last 100 m the engines are not cut", down, "still burning: " + down);
        var first = new Guard();
        o = first.Step(g, s, Plant.Dt);
        Is(
            "FS-01",
            "a bad first reading lights nothing",
            o.engines == 0 && Check.Orders(o) == null,
            o.engines + " engines"
        );
    }

    /// Flies to 50 m above the arms, then takes the readings away for a second.
    static bool HoldsNearArms()
    {
        Craft s;
        Guide g = Plant.Start(out s);
        var guard = new Guard();
        for (int i = 0; i < 12000 && !(g.phase >= Phase.Landing13 && g.height < 50); i++)
            Plant.Move(g, guard.Step(g, s, Plant.Dt), ref s);
        Order before = guard.Step(g, s, Plant.Dt),
            o = before;
        s.r = new V3(0, 0, 0);
        for (int i = 0; i < 20; i++)
            o = guard.Step(g, s, Plant.Dt);
        return before.engines > 0 && o.engines == before.engines && o.throttle == before.throttle && !guard.Cut;
    }

    static void BadOrders()
    {
        V3 up = new V3(1, 0, 0);
        Is(
            "FS-06",
            "a throttle over 1 is refused",
            Check.Orders(new Order { nose = up, throttle = 1.2 }) != null,
            "refused"
        );
        Is("FS-06", "7 engines is refused", Check.Orders(new Order { nose = up, engines = 7 }) != null, "refused");
        Is(
            "FS-06",
            "an order without a direction is refused",
            Check.Orders(new ShipOrder { throttle = 1 }) != null,
            "refused"
        );
        Is(
            "FS-06",
            "a good order passes",
            Check.Orders(
                new ShipOrder
                {
                    nose = up,
                    throttle = .5,
                    engines = 3,
                }
            ) == null,
            "passed"
        );
    }

    static Flight OnPad(World w)
    {
        V3 up = new V3(1, 0, 0);
        return new Flight
        {
            r = up * (w.radius + 200),
            v = up * 30,
            nose = up,
            belly = new V3(0, 1, 0),
            mass = 2530,
            prop = 450,
            thrust = 42900,
            ve = 3000,
            f3 = 3900,
            f6 = 5169,
            ve3 = 3200,
            low3 = 3900,
            low6 = 5169,
            height = 200,
            spinUp = .1,
            cda = 240,
            throttle = 1,
            booster = true,
            time = 10,
        };
    }

    /// Mass and push really do jump when the engines start and when the booster lets go.
    static void Separation(World w, Flight s)
    {
        var guide = new ShipGuide(w, s.r);
        var guard = new Guard();
        foreach (double part in new[] { 0.0, .01, 1 })
        {
            s.throttle = part;
            s.thrust = 42900 * part;
            guard.Go(guide, s, .02);
        }
        s.booster = false;
        s.mass = 630;
        s.thrust = 5169;
        guard.Go(guide, s, .02);
        Is(
            "FS-05",
            "engine start and separation are not taken for bad readings",
            guard.rejected == 0,
            guard.rejected + " refused, fault: " + guard.fault
        );
    }

    static void ShipReadings()
    {
        World w = Plant.Kerbin();
        Flight s = OnPad(w);
        var guide = new ShipGuide(w, s.r);
        var guard = new Guard();
        ShipOrder o = guard.Go(guide, s, .02);
        Is(
            "FS-06",
            "Starship's climb order is in range",
            Check.Orders(o) == null && guard.rejected == 0,
            "throttle " + o.throttle
        );
        s.mass = double.NaN;
        ShipOrder held = guard.Go(guide, s, .02);
        Is(
            "FS-05",
            "Starship: a bad reading is refused and the last order held",
            ReferenceEquals(held, o) && guard.fault == "mass",
            "fault: " + guard.fault
        );
        for (int i = 0; i < 40; i++)
            held = guard.Go(guide, s, .02);
        Is(
            "FS-04",
            "Starship: a long gap shuts the engines down",
            guard.Cut && held.throttle == 0,
            "throttle " + held.throttle
        );
        s.mass = 2530;
        o = guard.Go(guide, s, .02);
        Separation(w, s);
        Is(
            "FS-04",
            "Starship: it carries on when readings are good again",
            !guard.Cut && o.throttle > 0,
            "throttle " + o.throttle
        );
    }
}
