// Can the flaps and wheels hold the belly square to the air in a dip? One dip at a time, with the ship as a stiff body: every flap and
// hull section gets its own push from the air (starship-failures/src/ShipBody.cs). It comes in with the nose 80 degrees wrong, as
// after a burn at the far end, and time runs 4 times as fast as soon as it points right. No thrusters: in the game they help.
//   holdsim.exe        Ends with an error code when the belly strays over 15 degrees while the air is hot.
using System;
using StarshipAutopilot;

static class HoldSim
{
    const double Deg = 180 / Math.PI,
        Lead = 150; // s before the air to start turning

    /// On an orbit with these ends, heights in m, falling, this many seconds above the air. In axes that turn with the planet.
    static void Place(ShipBody s, double low, double high)
    {
        World w = s.w;
        double a = w.radius + low,
            b = w.radius + high,
            r = w.radius + w.top,
            level = Math.Sqrt(2 * w.mu * b / (a * (a + b))) * a / r,
            fast = Math.Sqrt(2 * w.mu * (1 / r - 1 / (a + b)));
        s.r = new V3(r, 0, 0);
        s.v = new V3(Math.Sqrt(Math.Max(0, fast * fast - level * level)), level * .88, level * .47);
        s.v = s.v * (fast / s.v.Mag);
        for (int i = 0; i < Lead * 10; i++) // back in time: out of the air the way it came
        {
            V3 pull = s.r * (-w.mu / Math.Pow(s.r.Mag, 3));
            s.v = s.v + pull * .1;
            s.r = s.r + s.v * .1;
        }
        s.v = s.v * -1;
        s.v = s.v - V3.Cross(w.spin, s.r);
    }

    /// Degrees from square to the air at worst while it is hot, and how the dip went.
    static double Fly(bool earth, double fuel, double low, double high, double roll)
    {
        var s = new ShipBody(earth, 0, fuel);
        Place(s, low, high);
        V3 up = s.r.Unit,
            go = s.v.Off(up).Unit;
        s.nose = Home.Turn(go, V3.Cross(up, go), 10 / Deg);
        s.belly = Home.Turn((up * -1).Off(s.nose).Unit, s.nose, roll / Deg);
        double worst = 0,
            hot = 0,
            flap = 0,
            dt = .02;
        for (double t = 0; t < 6000 && (t < Lead + 60 || s.Height < s.w.top); t += dt)
        {
            V3 wind = s.v.Unit,
                nose = s.r.Unit.Off(wind).Unit;
            s.Step(new ShipOrder { nose = nose, belly = wind, step = Step.Coast }, dt);
            Air air = s.Here();
            double speed = s.v.Mag,
                heat = s.Height < s.w.top ? 1.7415e-8 * Math.Sqrt(air.rho / 4.5) * Math.Pow(speed, 3) : 0,
                off = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(s.nose, nose)))) * Deg,
                twist = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(s.belly, wind)))) * Deg;
            dt = Math.Max(off, twist) < 6 && s.Height < s.w.top ? .08 : .02;
            hot = Math.Max(hot, heat);
            if (heat < 1)
                continue;
            worst = Math.Max(worst, Math.Max(off, twist));
            flap = Math.Max(flap, Math.Max(Math.Abs(s.fold[0] - s.fold[2]), Math.Abs(s.fold[1] - s.fold[3])));
        }
        const string Line = "{0}, {1,3:F0} t of fuel, far end {2,6:F0} km: most heat {3,4:F1} W/cm2, {4,4:F1} degrees from square, "
            + "front and rear flaps {5,3:F0} degrees apart";
        Console.WriteLine(Line,
            earth ? "Earth " : "Kerbin", fuel, high / 1000, hot, worst, flap);
        return worst;
    }

    static int Main()
    {
        double worst = 0;
        foreach (double fuel in new double[] { 20, 60, 120, 180 })
        {
            foreach (double roll in new double[] { 0, 170 })
            {
                worst = Math.Max(worst, Fly(true, fuel, 84e3, 20000e3, roll));
                worst = Math.Max(worst, Fly(true, fuel, 80e3, 3000e3, roll));
                worst = Math.Max(worst, Fly(true, fuel, 92e3, 700e3, roll));
                worst = Math.Max(worst, Fly(false, fuel, 41e3, 3000e3, roll));
                worst = Math.Max(worst, Fly(false, fuel, 48e3, 500e3, roll));
            }
        }
        Console.WriteLine("belly square to the air within {0:F1} degrees in every dip", worst);
        return worst > 15 ? 1 : 0;
    }
}
