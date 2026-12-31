// What the tests fly: two planets and a simple booster that turns at 6 degrees a second.
using System;
using StarshipAutopilot;

static class Plant
{
    public const double Dt = .05;
    const double TurnRate = .105; // radians a second, as in Guide.Finish
    const double TrueDrag = 48; // m2

    public static World Kerbin()
    {
        const double R = 600000,
            G = 9.81,
            Scale = 5600;
        return new World
        {
            mu = G * R * R,
            radius = R,
            top = 70000,
            spin = new V3(0, 0, 2.9157e-4),
            air = h => Gas(101.325 * Math.Exp(-h / Scale), h < 11000 ? 288 - 6.5e-3 * h : 217),
        };
    }

    /// The same planet without air or turning, where the answers are known exactly.
    public static World Bare()
    {
        World w = Kerbin();
        w.top = 0;
        w.spin = new V3(0, 0, 0);
        return w;
    }

    static Air Gas(double p, double T)
    {
        return new Air
        {
            p = p,
            rho = p * 1000 / (287 * T),
            sound = Math.Sqrt(1.4 * 287 * T),
        };
    }

    /// A booster just after separation: 40 km up, 1,100 m/s along the ground and 600 m/s up.
    public static Guide Start(out Craft s)
    {
        World w = Kerbin();
        double latitude = -5.23 * Math.PI / 180;
        V3 up0 = new V3(Math.Cos(latitude), 0, Math.Sin(latitude)),
            east = new V3(0, 1, 0),
            north = V3.Cross(up0, east);
        var g = new Guide(w, new Booster()) { target = up0 * (w.radius + 113), away = -north };
        V3 up = (up0 + east * (35200 / w.radius)).Unit,
            r = up * (w.radius + 40000),
            v = east.Off(up).Unit * 1100 + up * 600;
        double fuel = g.FuelNeeded(r, v);
        s = new Craft
        {
            r = r,
            v = v,
            nose = v.Unit,
            mass = g.b.dry + fuel,
            prop = fuel,
        };
        return g;
    }

    public static void Move(Guide g, Order o, ref Craft s)
    {
        s.nose = Turn(s.nose, o.nose, s.r);
        double h = s.r.Mag - g.w.radius,
            q;
        Air air = h < g.w.top ? g.w.air(h) : new Air { sound = 300 };
        V3 a = g.Accel(s.r, s.v, s.mass, 0, out q);
        if (q > 0)
            a = a + Wind(g.b, s, q, s.v.Mag / air.sound);
        double push = o.engines == 0 ? 0 : g.b.Thrust(o.engines, air.p) * o.throttle;
        double burnt = Math.Min(s.prop, push / (g.b.Isp(air.p) * Guide.G0) * Dt);
        a = a + s.nose * (push / s.mass);
        s.prop -= burnt;
        s.mass -= burnt;
        s.v = s.v + a * Dt;
        s.r = s.r + s.v * Dt;
    }

    static V3 Turn(V3 nose, V3 want, V3 r)
    {
        double angle = Math.Atan2(V3.Cross(nose, want).Mag, V3.Dot(nose, want)),
            step = Math.Min(angle, TurnRate * Dt);
        if (angle < 1e-6)
            return nose;
        V3 side = want.Off(nose);
        if (side.Mag < 1e-6)
            side = V3.Cross(nose, r);
        return (nose * Math.Cos(step) + side.Unit * Math.Sin(step)).Unit;
    }

    static V3 Wind(Booster b, Craft s, double q, double mach)
    {
        V3 along = s.v.Unit,
            across = along.Off(s.nose);
        double lean = across.Mag;
        double drag = q * .8 * (TrueDrag + Booster.SideCda * lean) * Booster.DragMach(mach) / s.mass;
        double lift = lean < .7 ? q * b.lift * Booster.LiftMach(mach) * lean * lean / s.mass : 0;
        return along * -drag - across.Unit * lift;
    }
}
