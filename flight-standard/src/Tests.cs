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
        OwnError();
        OwnErrorShip();
        BadOrders();
        ShipReadings();
        RealGround();
        OrbitalDrag();
        ShipBeside();
        Balanced();
        NoJump();
        Systems();
        Release();
        Hover();
        Beside();
        Dumping();
        Planned();
        TurningBack();
        Flat();
        LowClimb();
        DeadEngines();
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
            Math.Sqrt(3.5 * 3.5 + 2 * g.SlowRate * (g.slowFrom - 8)),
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
        foreach (double at in new[] { 0.0, 5, 100, 200, 230, 250 })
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

    /// The guidance itself fails: an error in the middle of its sums must not leave the engines running on an old order.
    static void OwnError()
    {
        Craft s;
        Guide g = Plant.Start(out s);
        var guard = new Guard();
        Order o = guard.Step(g, s, Plant.Dt);
        for (int i = 0; i < 60; i++)
            o = guard.Step(g, s, Plant.Dt);
        Order before = o;
        var air = g.w.air;
        g.w.air = Fails;
        o = guard.Step(g, s, Plant.Dt);
        bool held = guard.fault != "" && o.engines == before.engines && o.throttle == before.throttle;
        for (double t = 0; t < Guard.Hold + .1; t += Plant.Dt)
            o = guard.Step(g, s, Plant.Dt);
        Is("FS-54", "booster: an error inside the guidance holds the last order", before.engines > 0 && held, guard.fault);
        Is("FS-54", "booster: after " + Guard.Hold + " s the engines are off", guard.Cut && o.engines == 0 && o.throttle == 0,
            o.engines + " engines");
        g.w.air = air;
    }

    static Air Fails(double height)
    {
        throw new InvalidOperationException("no air at " + height);
    }

    /// The same for Starship, falling at 22 km.
    static void OwnErrorShip()
    {
        World w = Plant.Kerbin();
        V3 up = new V3(1, 0, 0);
        var f = new Flight { r = up * (w.radius + 22000), v = up * -300, nose = new V3(0, 1, 0), belly = -up, mass = 230, cda = 235, prop = 50,
                             f3 = 4000, f6 = 7000, low3 = 3900, low6 = 5169, ve3 = 3000, ve = 3200, thrust = 7000, height = 22000, spinUp = .1,
                             time = 10 };
        var ship = new ShipGuide(w, f.r) { landing = true };
        var guard = new Guard();
        ShipOrder told = guard.Go(ship, f, .02);
        bool well = guard.fault == "";
        var air = w.air;
        w.air = Fails;
        told = guard.Go(ship, f, .02);
        bool held = guard.fault != "" && guard.crash != "";
        for (double t = 0; t < Guard.Hold + .1; t += .02)
            told = guard.Go(ship, f, .02);
        Is("FS-54", "Starship: the same", well && held && guard.Cut && told.engines == 0 && told.throttle == 0,
            guard.fault + guard.Trace);
        w.air = air;
        guard.Go(ship, f, .02);
        Is("FS-54", "and it goes on by itself once the sums work again", guard.fault == "" && !guard.Cut, "fault: " + guard.fault);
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

    // ---- the real ground, and the air at orbital speed

    /// Super Heavy falling so far from its tower, m, over land so high, m. Where it ended and how fast it was.
    static Flown FallAway(double off, double land, double from)
    {
        Craft s;
        Guide g = Plant.Start(out s);
        double tower = g.target.Mag;
        V3 up = (g.target.Unit + new V3(0, 1, 0) * (off / tower)).Unit;
        s.r = up * (g.w.radius + from);
        s.v = up * -700;
        s.nose = up;
        s.prop = 200;
        s.mass = g.b.dry + s.prop;
        s.sees = true;
        g.phase = Phase.Fins;
        var f = new Flown();
        for (; f.time < 300; f.time += Plant.Dt)
        {
            s.ground = s.r.Mag - g.w.radius - land;
            f.final = f.guard.Step(g, s, Plant.Dt);
            if (g.phase == Phase.Lost || s.ground < .3)
                break;
            Plant.Move(g, f.final, ref s);
        }
        f.end = g.phase;
        f.fuel = s.prop;
        f.last = s;
        return f;
    }

    static void RealGround()
    {
        foreach (double land in new[] { 0.0, 600, 2290 })
        foreach (double off in new[] { 950.0, 1400, 4000, 60000 })
        {
            Flown f = FallAway(off, land, 25000);
            Is(
                "FS-23",
                "Super Heavy " + off / 1000 + " km from its tower lands softly on ground " + land + " m high",
                f.last.ground < .5 && f.last.v.Mag < 4 && f.last.nose.Off(f.last.r.Unit).Mag < .1,
                Tell(f) + ", " + f.last.ground.ToString("F1") + " m up at " + f.last.v.Mag.ToString("F1") + " m/s"
            );
        }
        Flown near = FallAway(0, 0, 25000);
        Is("FS-23", "over its tower it still stops at the arms", near.last.ground > 90, Tell(near));
        Flown blind = Fly(
            (t, s) =>
            {
                s.sees = true;
                s.ground = double.NaN;
                return s;
            }
        );
        Is("FS-23", "a ground height that is not a number is not used", blind.end == Phase.Caught, Tell(blind));
    }

    /// KSP's own multipliers for drag, from its Physics.cfg: they are for all speeds, ours are fitted below Mach 5.
    static void OrbitalDrag()
    {
        var fast = new Dictionary<double, double> { { 4, 1 }, { 10, .85 / .6 }, { 14, .9 / .6 }, { 25, .95 / .6 } };
        foreach (var k in fast)
            Near("FS-24", "drag at Mach " + k.Key, Home.Fast(k.Key), k.Value, .05 * k.Value);
        var thin = new Dictionary<double, double> { { .0001, 3 }, { .01, 2 }, { .1, 1.2 }, { 1, 1 } };
        foreach (var k in thin)
            Near("FS-24", "drag in air of density times speed " + k.Key, Home.Thin(k.Key), k.Value, .05 * k.Value);
    }

    /// Fly home pressed with another ship beside it: seconds until it's clear by thrusters, or -1 if they never come.
    static string Leave(double clearAfter, double stopAfter)
    {
        var d = new Departure();
        d.Press();
        double asked = -1;
        int tries = 0;
        for (double t = 0; t < 200; t += .5)
        {
            bool crowded = clearAfter < 0 || asked < 0 || t < asked + clearAfter,
                backing = clearAfter >= 0 && asked >= 0 && crowded && t < asked + stopAfter;
            Act a = d.Next(crowded, backing, t);
            if (a == Act.BackAway)
            {
                asked = t;
                tries++;
            }
            if (a == Act.Go)
                return crowded ? "went too early" : "went when clear";
            if (a == Act.GiveUp)
                return "gave up after " + tries;
        }
        return "never ended";
    }

    static void ShipBeside()
    {
        string a = Leave(60, 1e9),
            b = Leave(60, 20),
            c = Leave(-1, 0);
        Is("FS-25", "with a ship beside it, it backs away first and then goes home", a == "went when clear", a);
        Is("FS-25", "stopped halfway by the pilot, it doesn't go", b == "gave up after 1", b);
        Is("FS-25", "without thrusters to move it, it doesn't go", c == "gave up after 3", c);
        var alone = new Departure();
        alone.Press();
        Is("FS-25", "with nobody near it goes at once", alone.Next(false, false, 0) == Act.Go, "went");
    }

    /// The Tanker that tipped over: 100 t empty, 12 t in the nose, 26 t in the main tank, on the real Earth.
    static void Balanced()
    {
        double[] at = { 43.8, 35.6, 20.1 },
            have = { 12, 0, 25.6 },
            room = { 0, 100, 1560 };
        const double Rear = 7.8,
            Span = 38;
        double before = Balance.Effort((Center(at, have) - Rear) / Span);
        int from,
            to,
            steps = 0;
        while (Balance.Pump(at, have, room, out from, out to) && steps++ < 1000)
        {
            double t = Math.Min(.02, have[from]);
            have[from] -= t;
            room[from] += t;
            have[to] += t;
            room[to] -= t;
        }
        double after = Balance.Effort((Center(at, have) - Rear) / Span);
        Is("FS-26", "the Tanker that tipped over had no travel left", before > .9, before.ToString("P0"));
        Is("FS-26", "pumped down, its flaps can hold it", after < .65 && steps < 1000, after.ToString("P0"));
        Near("FS-26", "pumping loses no fuel", have[0] + have[1] + have[2], 37.6, 1e-9);
        Is("FS-26", "thrusters come on 10 degrees off and stay until 4", Balance.Thrusters(false, .2)
            && Balance.Thrusters(true, .1) && !Balance.Thrusters(true, .05) && !Balance.Thrusters(false, .1), "yes");
    }

    static double Center(double[] at, double[] fuel)
    {
        double sum = 100 * 20.8,
            mass = 100;
        for (int i = 0; i < at.Length; i++)
        {
            sum += at[i] * fuel[i];
            mass += fuel[i];
        }
        return sum / mass;
    }

    /// Falling through 480 m/s with the tower 1,000 km away: the wanted direction must turn, not jump.
    static void NoJump()
    {
        World w = Plant.Kerbin();
        V3 up = new V3(1, 0, 0),
            east = new V3(0, 1, 0);
        var home = new Home(w);
        home.Start();
        home.way = Way.Fall;
        home.goal = (up + east * 1.5).Unit * w.radius;
        var s = new Flight { r = up * (w.radius + 22000), mass = 230, cda = 235, prop = 50, f3 = 4000, f6 = 7000, low3 = 3900,
            low6 = 5169, ve = 3000, ve3 = 2942, thrust = 7000, height = 22000, spinUp = .1 };
        var guide = new ShipGuide(w, s.r) { ret = home };
        double most = 0;
        V3 was = new V3(0, 0, 0);
        for (int i = 0; i < 400; i++)
        {
            double speed = 520 - .2 * i;
            s.v = (up * -.6 + east * .8) * speed;
            s.time += .02;
            if (i == 0)
                s.nose = (up * .8 + east * .6).Unit;
            ShipOrder o = guide.Go(s);
            if (i > 0)
                most = Math.Max(most, V3.Cross(was, o.nose).Mag);
            was = s.nose = o.nose;
        }
        Is("FS-26", "from the glide to falling flat the wanted direction doesn't jump", most < .004,
            (most * 57.3).ToString("F2") + " degrees at most in a step");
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
