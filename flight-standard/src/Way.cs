// Tests of the way home in stages, and of the spherical coordinates that describe it.
using System;
using StarshipAutopilot;

static partial class Tests
{
    const double Deg = Math.PI / 180;

    static void WayHome()
    {
        ThereAndBack();
        KnownPlaces();
        TurningPlanet();
        Ranges();
        FirstPass(true);
        FirstPass(false);
        Stages();
    }

    // ---- spherical coordinates

    static Globe Simple(double radius)
    {
        return new Globe(new V3(0, 0, 1), new V3(1, 0, 0), new V3(0, 1, 0), radius);
    }

    static double Changed(Globe g, V3 r, V3 v)
    {
        V3 r1,
            v1;
        g.Back(g.From(r, v), out r1, out v1);
        return Math.Max((r1 - r).Mag / r.Mag, (v1 - v).Mag / Math.Max(1, v.Mag));
    }

    /// Into spherical coordinates and back, everywhere: over the poles, at the date line and in vertical flight too.
    static void ThereAndBack()
    {
        // a planet that lies askew in the game's axes, and one whose axes are the other way round, as KSP's are
        V3 n = new V3(.3, -.5, .8).Unit,
            z = new V3(1, .2, 0).Off(n).Unit;
        foreach (Globe g in new[] { Simple(6371e3), new Globe(n, z, V3.Cross(n, z), 6e5), new Globe(n, z, V3.Cross(z, n), 6e5) })
        {
            double worst = 0;
            for (int la = -90; la <= 90; la += 15)
            for (int lo = -180; lo <= 180; lo += 30)
            for (int up = -90; up <= 90; up += 30)
            for (int h = 0; h < 360; h += 45)
            {
                var s = new Spherical { radius = 7e6, latitude = la * Deg, longitude = lo * Deg, speed = 7800 };
                s.climb = up * Deg;
                s.heading = h * Deg;
                V3 r,
                    v;
                g.Back(s, out r, out v);
                worst = Math.Max(worst, Changed(g, r, v));
            }
            Near("FS-50", "to spherical coordinates and back changes nothing, 9,464 places and directions", worst, 0, 1e-12);
        }
    }

    static void KnownPlaces()
    {
        Globe g = Simple(6371e3);
        V3 pole = new V3(0, 0, 7e6);
        Near("FS-50", "over the north pole, latitude", g.From(pole, new V3(100, 0, 0)).latitude / Deg, 90, 1e-9);
        Near("FS-50", "exactly over a pole nothing is lost", Changed(g, pole, new V3(3, -4, 5)), 0, 1e-12);
        Near("FS-50", "nor over the other one", Changed(g, -pole, new V3(3, -4, 5)), 0, 1e-12);
        Near("FS-50", "nor a millimeter beside it", Changed(g, pole + new V3(0, .001, 0), new V3(3, -4, 5)), 0, 1e-12);
        V3 west = new V3(-7e6, -1, 0),
            east = new V3(-7e6, 1, 0),
            r,
            v;
        double a = g.From(west, new V3(0, 0, 1)).longitude,
            b = g.From(east, new V3(0, 0, 1)).longitude;
        Is("FS-50", "the date line: -180 on one side, 180 on the other", a < -3.14 && b > 3.14, a / Deg + " and " + b / Deg);
        g.Back(new Spherical { radius = 7e6, longitude = Math.PI }, out r, out v);
        Near("FS-50", "both are the same place, m", (r - new V3(-7e6, 0, 0)).Mag, 0, 1e-6);
        Spherical up = g.From(new V3(7e6, 0, 0), new V3(50, 0, 0)),
            down = g.From(new V3(7e6, 0, 0), new V3(-50, 0, 0));
        Is("FS-50", "straight up is 90 degrees, straight down -90",
            Math.Abs(up.climb / Deg - 90) < 1e-9 && Math.Abs(down.climb / Deg + 90) < 1e-9, "");
        Is("FS-50", "with no heading, and none made up", up.heading.Equals(0) && down.heading.Equals(0), "");
        Spherical still = g.From(new V3(7e6, 0, 0), new V3(0, 0, 0));
        Is("FS-50", "standing still gives no bad number", !double.IsNaN(still.climb) && !double.IsNaN(still.heading), "");
        Spherical ne = g.From(new V3(7e6, 0, 0), new V3(0, 5, 5));
        Near("FS-50", "northeast is heading 45", ne.heading / Deg, 45, 1e-9);
    }

    /// Standing on the turning planet is no motion over it, but it is one seen from the stars: 465 m/s east on Earth.
    static void TurningPlanet()
    {
        Globe g = Simple(6378e3);
        V3 spin = new V3(0, 0, 7.2921e-5);
        Spherical s = g.Inertial(new V3(6378e3, 0, 0), new V3(0, 0, 0), spin);
        Near("FS-50", "the Earth's turning at the equator, m/s", s.speed, 465.1, .1);
        Near("FS-50", "is to the east", s.heading / Deg, 90, 1e-9);
        double la = 26 * Deg;
        s = g.Inertial(new V3(6378e3 * Math.Cos(la), 0, 6378e3 * Math.Sin(la)), new V3(0, 0, 0), spin);
        Near("FS-50", "and less at 26 degrees north, m/s", s.speed, 418.0, .1);
    }

    static void Ranges()
    {
        Globe g = Simple(1e6);
        double along,
            right;
        Spherical s = g.From(new V3(1.1e6, 0, 0), new V3(0, 100, 0)); // over the equator, flying east
        g.Range(s, new V3(Math.Cos(.2), Math.Sin(.2), 0), out along, out right);
        Near("FS-50", "a place straight ahead, m along the ground", along, 2e5, 1e-3);
        Near("FS-50", "and nothing to the side", right, 0, 1e-3);
        g.Range(s, new V3(Math.Cos(.1), 0, -Math.Sin(.1)), out along, out right);
        Near("FS-50", "a place to the south is to its right, m", right, 1e5, 1e-3);
        g.Range(s, new V3(Math.Cos(.1), -Math.Sin(.1), 0), out along, out right);
        Near("FS-50", "one it has passed is behind it, m", along, -1e5, 1e-3);
    }

    // ---- the way home

    /// In a round orbit through the tower's latitude. turned: how far the planet has turned under it since it passed.
    static ShipBody InOrbit(bool earth, double turned, double phase, out V3 goal)
    {
        double la = Worlds.Latitude(earth);
        V3 up = new V3(Math.Cos(la), 0, Math.Sin(la)),
            k = new V3(0, 0, 1),
            n = Home.Turn(V3.Cross(up, new V3(0, 1, 0)).Unit, k, turned);
        World w = Worlds.Get(earth);
        goal = up * (w.radius + Worlds.Ground(earth) + 60.9);
        V3 r = Home.Turn(Home.Turn(up, k, turned), n, phase) * (w.radius + (earth ? 200e3 : 100e3)),
            vi = V3.Cross(n, r).Unit * Math.Sqrt(w.mu / r.Mag);
        return new ShipBody(earth, 0, earth ? 60 : 100) { r = r, v = vi - V3.Cross(w.spin, r), nose = -vi.Unit, belly = -r.Unit };
    }

    static ShipGuide Homeward(ShipBody s, V3 goal)
    {
        var up = goal.Unit;
        var home = new Home(s.w) { goal = goal, arms = true, away = -new V3(0, 0, 1).Off(up).Unit };
        home.Start();
        return new ShipGuide(s.w, s.r) { ret = home };
    }

    /// Coasting in orbit, gravity only.
    static void CoastFor(ShipBody s, double time)
    {
        V3 k = s.w.spin.Unit,
            vi = s.v + V3.Cross(s.w.spin, s.r),
            r = s.r;
        int n = (int)(time * 2) + 1;
        double dt = time / n;
        for (int i = 0; i < n; i++)
        {
            V3 a = r * (-s.w.mu / Math.Pow(r.Mag, 3)),
                r1 = r + vi * dt + a * (.5 * dt * dt);
            vi = vi + (a + r1 * (-s.w.mu / Math.Pow(r1.Mag, 3))) * (.5 * dt);
            r = r1;
        }
        double turn = -s.w.spin.Mag * time;
        s.r = Home.Turn(r, k, turn);
        s.v = Home.Turn(vi, k, turn) - V3.Cross(s.w.spin, s.r);
    }

    /// It works the burn out again shortly before it. That must not make it skip the pass it was waiting for.
    static void FirstPass(bool earth)
    {
        for (int i = 0; i < 6; i++)
        {
            V3 goal;
            ShipBody s = InOrbit(earth, (60 * i + 10) * Deg, 1 + i % 3, out goal);
            ShipGuide g = Homeward(s, goal);
            g.Go(s.Told(s.Height, 0));
            double planned = g.ret.burnAt,
                now = Math.Max(0, planned - 94);
            CoastFor(s, now);
            g.Go(s.Told(s.Height, now));
            string what = "keeps to the pass it chose, " + (earth ? "Earth" : "Kerbin") + ", planet turned " + (60 * i + 10) + " degrees";
            Near("FS-52", what + ", s", g.ret.burnAt, planned, 20);
        }
    }

    /// Beside the tower first, and only when it falls flat and slowly the tower itself.
    static void Stages()
    {
        V3 goal,
            at = new V3(0, 0, 0);
        ShipBody s = InOrbit(false, 0, 1, out goal);
        ShipGuide g = Homeward(s, goal);
        double t = 0,
            fall,
            first = 0;
        bool early = false;
        ShipOrder o = g.Go(s.Told(s.Height, t));
        double wait = Math.Max(0, g.ret.burnAt - 200);
        CoastFor(s, wait);
        double place = goal.Mag - s.w.radius;
        for (t = wait; t < wait + 4000 && s.Height > place + 150; t += .02)
        {
            o = g.Go(s.Told(s.Height - place - 18, t));
            if (!g.ret.narrow)
            {
                early |= g.ret.way < Way.Coast && g.ret.narrow;
                first = s.v.Mag;
                if (s.Height < 20000 && s.v.Mag < 520)
                    g.ret.Fall(s.r, s.v, s.Mass, g.ret.alpha, g.ret.bank, g.ret.stopAt, out at, out fall);
            }
            s.Step(o, .02);
        }
        double beside = V3.Dot(at - goal, g.ret.away),
            off = (goal.Unit * at.Mag - at).Off(goal.Unit).Mag;
        double end = (s.r - goal).Off(goal.Unit).Mag;
        Is("FS-51", "while it steers with its lift, it would come down beside the tower on the open side",
            beside > 150 && off < 500, beside.ToString("F0") + " m, " + off.ToString("F0") + " m off");
        Is("FS-51", "it goes for the tower only when it falls flat, under 480 m/s", g.ret.narrow && !early && first < 490, first.ToString("F0") + " m/s");
        string how = end.ToString("F0") + " m off, " + s.prop.ToString("F0") + " t left";
        Is("FS-51", "and is over the tower's arms for the last 150 m", end < 30 && s.prop > 5, how);
    }
}
