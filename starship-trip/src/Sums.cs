// Which gravity this game has, and what the trip's sums need from it. In a game with the mod Principia every world pulls at once, so Moon.real
// is set (Heavens.cs). In plain KSP nothing here does anything.
// It also finds a plan on another core, because with all worlds pulling the search is too long for the game to wait for, and it writes down how
// far a parked ship is from where our sums say it should be. That is how good the sums are in the game itself.
using System;
using System.Threading;
using StarshipRefuel;

namespace StarshipTrip
{
    static class Gravity
    {
        static bool asked, all;

        /// Every world pulls at once. The line "gravity = one" or "gravity = all" in PluginData/listen.cfg overrules what we find.
        public static bool All
        {
            get
            {
                if (asked)
                    return all;
                asked = true;
                foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                    all |= a.assembly.GetName().Name == "principia.ksp_plugin_adapter";
                ConfigNode c = Pilot.Settings();
                string said = c != null ? c.GetValue("gravity") : null;
                all = said == "all" || all && said != "one";
                UnityEngine.Debug.Log("[StarshipTrip] gravity: " + (all ? "all worlds at once, as with Principia" : "one world at a time, as in plain KSP"));
                return all;
            }
        }

        /// Which way a world's spin points. Principia tilts worlds its own way and leaves KSP's spin figure as it was, so there the world's own
        /// north tells it.
        public static Vector3d Spin(CelestialBody b)
        {
            return All ? (Vector3d)b.bodyTransform.up * -b.angularVelocity.magnitude : b.angularVelocity;
        }

        static void Add(Heavens h, Axes a, Orbit o, double mu, double side, double t)
        {
            h.Add(mu, a.In(o.getRelativePositionAtUT(t).xzy) * side, a.In(o.getOrbitalVelocityAtUT(t).xzy) * side);
        }

        /// Every world that pulls noticeably round this moon's planet, as it is now. null in plain KSP.
        public static Heavens Sky(CelestialBody moon, Axes a, double t)
        {
            CelestialBody p = moon.referenceBody;
            if (!All)
                return null;
            bool earth = Math.Abs(p.Radius / 6.371e6 - 1) < .01 && Math.Abs(p.gravParameter / 3.986e14 - 1) < .01;
            Heavens h = new Heavens(p.gravParameter, new Oblate(earth ? Heavens.EarthJ2 : 0, p.gravParameter, Heavens.EarthRadius, a.In(Spin(p))), t);
            Add(h, a, moon.orbit, moon.gravParameter, 1, t);
            foreach (CelestialBody m in p.orbitingBodies)
                if (m != moon)
                    Add(h, a, m.orbit, m.gravParameter, 1, t);
            Add(h, a, p.orbit, p.referenceBody.gravParameter, -1, t); // the star, seen from the planet
            return h;
        }
    }

    /// The search for a plan on another core. It only touches the world and the route it was given, never KSP, and stops when told to.
    class Search
    {
        readonly Route route;
        volatile bool stop, ready;
        volatile string broke = "";

        public Search(Route route)
        {
            this.route = route;
            ThreadPool.QueueUserWorkItem(x => Work());
        }

        public Route Of
        {
            get { return route; }
        }

        public bool Ready
        {
            get { return ready; }
        }

        /// What went wrong with the search itself. Empty: nothing.
        public string Broke
        {
            get { return broke; }
        }

        public void Stop()
        {
            stop = true;
        }

        void Work()
        {
            try
            {
                while (!stop && !route.done)
                    route.Work();
            }
            catch (Exception e)
            {
                broke = e.GetType().Name + ": " + e.Message;
            }
            ready = true;
        }
    }

    /// Follows a ship that coasts in space and writes down, every half hour of game time, how far it is from where the sums put it.
    class Parked
    {
        const double Every = 1800; // s
        Guid ship;
        World world;
        Axes axes;
        State start, all; // all: where the sums with every world have it
        double mass;
        CelestialBody body;

        /// True when this ship has coasted without interruption since the last look.
        bool Same(Vessel v, double now)
        {
            return world != null && ship == v.id && body == v.mainBody && Math.Abs(mass - v.totalMass) < .01 && now >= all.t;
        }

        static State Now(Vessel v, Axes a, CelestialBody moon, double now)
        {
            bool rails = v.packed;
            Vector3d r = rails ? v.orbit.getRelativePositionAtUT(now).xzy : v.CoMD - v.mainBody.position;
            Vector3d u = rails ? v.orbit.getOrbitalVelocityAtUT(now).xzy : v.obt_velocity;
            return new State { atMoon = v.mainBody == moon, t = now, r = a.In(r), v = a.In(u) };
        }

        public void Look(Vessel v, World w, CelestialBody moon, double zero)
        {
            double now = Planetarium.GetUniversalTime();
            if (w.moon.real == null)
                return;
            if (!Same(v, now))
            {
                world = w;
                axes = new Axes(moon, zero);
                ship = v.id;
                body = v.mainBody;
                mass = v.totalMass;
                start = all = Now(v, axes, moon, now);
                return;
            }
            if (now < all.t + Every)
                return;
            all = all.After(world, now - all.t);
            State real = Now(v, axes, moon, now), one = start;
            Conic.Coast(start.atMoon ? world.moon.mu : world.mu, ref one.r, ref one.v, now - start.t);
            V3 off = real.r - all.r, along = real.v.Unit;
            UnityEngine.Debug.Log(string.Format("[StarshipTrip] parked {0:F0} s round {1}: {2:F0} m from our sums with all worlds ({3:F0} along, {4:F0} up), "
                + "{5:F0} m from one world's pull alone", now - start.t, body.name, off.Mag, V3.Dot(off, along), V3.Dot(off, real.r.Unit),
                (real.r - one.r).Mag));
        }
    }
}
