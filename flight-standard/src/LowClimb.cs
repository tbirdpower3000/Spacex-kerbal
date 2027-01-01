// The gentle, low climb on a planet the Earth's size, from separation to the round orbit (FS-65 to FS-67).
using System;
using StarshipAutopilot;

static partial class Tests
{
    class Rise
    {
        public double most, // hardest push, g
            stop, // height where the long burn ended, m
            left, // t
            low,
            high; // ends of the last orbit, m
        public bool early; // called "in orbit" before the short burn
        public bool there; // called "in orbit" at the end
        public bool landing; // it thought it was on the way down
    }

    /// A ship as a point that turns at once. relight: the short burn's engines work.
    class Point
    {
        public World w;
        public V3 r,
            v,
            nose;
        public double dry, prop, F, ve, t, throttle = 1;

        public Point(bool earth, bool v4)
        {
            w = Worlds.Get(earth);
            double high = !earth ? 33e3 : v4 ? 50e3 : 56e3,
                along = !earth ? 900 : v4 ? 856 : 1254,
                rise = !earth ? 600 : v4 ? 951 : 973;
            r = new V3(w.radius + high, 0, 0);
            v = new V3(rise, along, 0);
            nose = v.Unit;
            dry = v4 ? 131 : 100;
            prop = !earth ? 450 : v4 ? 2560 : 1599;
            F = !earth ? 8790 : v4 ? 26478 : 15820;
            ve = (earth ? 365 : 342) * Guide.G0;
        }

        public Flight Told()
        {
            return new Flight
            {
                r = r,
                v = v,
                nose = nose,
                belly = new V3(0, 0, 1),
                mass = dry + prop,
                prop = prop,
                thrust = F,
                ve = ve,
                low3 = 7355,
                low6 = 9911,
                ve3 = 3267,
                throttle = throttle,
                time = t,
            };
        }

        public void Step(double dt)
        {
            double push = F * throttle / (dry + prop);
            V3 a = r * (-w.mu / (r.Mag * r.Mag * r.Mag)),
                turning = V3.Cross(v, w.spin) * 2 + r.Off(w.spin.Unit) * (w.spin.Mag * w.spin.Mag);
            v = v + (a + turning + nose * push) * dt;
            r = r + v * dt;
            prop -= F * throttle / ve * dt;
            t += dt;
        }
    }

    /// Flies the guidance from separation until it says "in orbit".
    static Rise Fly(bool earth, bool v4, bool relight)
    {
        var s = new Point(earth, v4);
        var g = new ShipGuide(s.w, new V3(s.w.radius, 0, 0));
        var c = new Rise();
        while (s.t < 8000 && !c.there)
        {
            ShipOrder o = g.Go(s.Told());
            bool rounding = g.climb.Rounding;
            if (rounding && c.stop <= 0)
                c.stop = s.r.Mag - s.w.radius;
            c.low = o.low;
            c.high = o.high;
            c.landing |= g.landing;
            c.there = o.step == Step.InOrbit;
            c.early = rounding;
            s.throttle = o.engines < 0 || rounding && !relight ? 0 : o.throttle;
            s.nose = o.nose;
            c.most = Math.Max(c.most, s.F * s.throttle / (s.dry + s.prop) / Guide.G0);
            if (!c.there)
                s.Step(.05);
        }
        c.left = s.prop;
        return c;
    }

    static void LowClimb()
    {
        foreach (bool v4 in new[] { false, true })
        {
            string ship = v4 ? "V4" : "V3";
            Rise c = Fly(true, v4, true);
            Is("FS-65", ship + ": hardest push under 4 g", c.most > 3.5 && c.most < 4.02, c.most.ToString("F2") + " g");
            Near("FS-65", ship + ": the long burn stops at, km", c.stop / 1000, 160, 2);
            Near("FS-65", ship + ": lowest point of the orbit, km", c.low / 1000, 203, 3);
            Near("FS-65", ship + ": highest point of the orbit, km", c.high / 1000, 203, 3);
            Is("FS-66", ship + ": in orbit only after the short burn", c.there && !c.early && !c.landing, "");
            Rise dead = Fly(true, v4, false);
            bool safe = dead.there && !dead.landing && dead.low > 150e3;
            Is("FS-66", ship + ": no relight, it stays in its orbit", safe, (dead.low / 1000).ToString("F0") + " km");
        }
        Rise k = Fly(false, false, true);
        bool same = k.there && k.stop <= 0 && Math.Abs(k.low - 101500) < 3000;
        Is("FS-67", "Kerbin: no low stop, same orbit", same, (k.low / 1000).ToString("F1") + " km");
    }
}
