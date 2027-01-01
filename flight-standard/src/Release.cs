// How Super Heavy burns back (FS-55).
using System;
using StarshipAutopilot;

static partial class Tests
{
    static void Release()
    {
        foreach (bool earth in new[] { true, false })
        {
            string where = earth ? "Earth" : "Kerbin";
            double steep = BurnsUp(earth, .95),
                flat = BurnsUp(earth, .35);
            Is("FS-55", where + ", after a steep climb it burns back pointing down", steep < -.05, steep.ToString("F2"));
            Is("FS-55", where + ", after a flat climb it burns back pointing up", flat > .05, flat.ToString("F2"));
        }
    }

    static Guide Above(bool earth)
    {
        World w = Worlds.Get(earth);
        Booster b = earth
            ? new Booster
            {
                dry = 275,
                f1Sl = 2451.7,
                f1Vac = 2576.8,
                ispSl = 333,
                ispVac = 350,
            }
            : new Booster();
        return new Guide(w, b) { target = new V3(w.radius + 70, 0, 0), away = new V3(0, 0, -1) };
    }

    /// How far above level it points for the boostback burn, as a share. steep: its speed up over its speed along.
    static double BurnsUp(bool earth, double steep)
    {
        Guide g = Above(earth);
        double along = earth ? 1200 : 800,
            high = earth ? 50000 : 30000;
        V3 up = new V3(1, along * 35 / g.w.radius, 0).Unit,
            east = new V3(0, 1, 0).Off(up).Unit;
        V3 v = east * along + up * (along * steep);
        var s = new Craft
        {
            r = up * (g.w.radius + high),
            v = v,
            nose = v.Unit,
            mass = g.b.dry + 500,
            prop = 500,
        };
        Order o = g.Step(s, .05);
        for (double t = 0; t < 4 && g.phase != Phase.Flip; t += .05)
            o = g.Step(s, .05);
        o = g.Step(s, .05);
        return V3.Dot(o.nose, up);
    }
}
