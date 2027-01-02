// The planned climb that the flight recorder compares the real one with (FS-95).
using System;
using StarshipAutopilot;

static partial class Tests
{
    static void Planned()
    {
        foreach (bool earth in new[] { true, false })
            Planned(earth, earth ? "Earth" : "Kerbin");
    }

    static Stack OnPad(World w, bool earth, out Climb climb)
    {
        double lat = Worlds.Latitude(earth);
        V3 up = new V3(Math.Cos(lat), 0, Math.Sin(lat)),
            r = up * (w.radius + Worlds.Ground(earth) + 80);
        climb = new Climb(w, r) { push = Climb.Push(w) };
        var boost = new Guide(new World { mu = w.mu, radius = w.radius, top = w.top, spin = w.spin, air = w.air }, Worlds.Booster(earth))
        {
            target = up * (w.radius + Worlds.Ground(earth) + 66),
            away = V3.Cross(new V3(0, 0, 1), up).Unit,
        };
        // V3's figures in starship-mod/src/stats.py
        var engines = earth
            ? new[] { new Burns { push = 7731, space = 350, ground = 333 }, new Burns { push = 8091, space = 380, ground = 120 } }
            : new[] { new Burns { push = 4290, space = 330, ground = 300 }, new Burns { push = 4500, space = 355, ground = 100 } };
        return new Stack
        {
            r = r, v = new V3(0, 0, 0), nose = up, ship = earth ? 100 : 180, shipFuel = earth ? 1600 : 450, boostFuel = earth ? 3650 : 1500,
            boost = boost, engines = engines,
        };
    }

    static void Planned(bool earth, string where)
    {
        World w = Worlds.Get(earth);
        var globe = new Globe(new V3(0, 0, 1), new V3(1, 0, 0), new V3(0, 1, 0), w.radius);
        Climb climb;
        Stack s = OnPad(w, earth, out climb);
        Leg before = climb.leg;
        var plan = new Course(globe, Ahead.Apart(climb), s);
        bool whole = plan.Separation > 60 && plan.Separation < 160 && plan.End > 240;
        Is("FS-95", where + ", the plan lets the booster go and ends with the long burn", whole, plan.Separation + " s, " + plan.End + " s");
        Is("FS-95", where + ", planning leaves the climb that is flown as it was", climb.leg == before && climb.haveV == 0, climb.leg.ToString());
        var start = globe.From(s.r, s.v);
        double[] d = plan.Drift(0, start);
        Is("FS-95", where + ", on the plan there is no drift", new V3(d[0], d[1], d[2]).Mag < .01, Three(d));
        // a climb to the east: 1 km north is to the left, 2 km east is ahead
        start.radius += 300;
        start.latitude += 1000 / w.radius;
        start.longitude += 2000 / (w.radius * Math.Cos(Worlds.Latitude(earth)));
        d = plan.Drift(0, start);
        bool near = Math.Abs(d[0] - 300) < 1 && Math.Abs(d[1] + 1000) < 120 && Math.Abs(d[2] - 2000) < 60;
        Is("FS-95", where + ", 300 m high, 1 km left and 2 km ahead are told as that", near, Three(d));
        bool none = plan.Drift(-1, start) == null && plan.Drift(plan.End, start) == null;
        Is("FS-95", where + ", outside the plan there is none", none, "");
    }

    static string Three(double[] d)
    {
        return d[0].ToString("F0") + " " + d[1].ToString("F0") + " " + d[2].ToString("F0");
    }
}
