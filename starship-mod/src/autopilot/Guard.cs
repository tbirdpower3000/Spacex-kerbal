// The guard between the game and the guidance: it checks every reading before the guidance sees it and every order
// before the engines get it.
// Why: one unusable reading while falling used to poison the drag estimate for the rest of the flight, and the booster
// was lost.
// Follows items g, j, k and l of NASA's SWE-134 (check inputs and outputs, react in time, handle errors, reach a safe
// state). Plain maths, no KSP.
using System;

namespace StarshipAutopilot
{
    /// Says what is wrong with a reading or an order, or null if it can be used.
    public static class Check
    {
        const double MinRadius = .5; // times the planet's radius: anything deeper is not a real position
        const double MaxSpeed = 100000; // m/s, faster than any of our flights can be
        const double UnitError = .1; // how far a direction's length may be from 1

        public static bool Finite(double x)
        {
            return !double.IsNaN(x) && !double.IsInfinity(x);
        }

        public static bool Finite(V3 a)
        {
            return Finite(a.x) && Finite(a.y) && Finite(a.z);
        }

        static bool Direction(V3 a)
        {
            return Finite(a) && System.Math.Abs(a.Mag - 1) < UnitError;
        }

        static string Motion(V3 r, V3 v, V3 nose, World w)
        {
            if (!Finite(r) || r.Mag < MinRadius * w.radius)
                return "position";
            if (!Finite(v) || v.Mag > MaxSpeed)
                return "speed";
            return Direction(nose) ? null : "direction";
        }

        static string Weight(double mass, double prop)
        {
            if (!Finite(mass) || mass <= 0)
                return "mass";
            return Finite(prop) && prop >= 0 && prop < mass ? null : "fuel";
        }

        public static string Reading(Craft s, World w)
        {
            string bad = Motion(s.r, s.v, s.nose, w) ?? Weight(s.mass, s.prop);
            return bad ?? (Finite(s.pivot) ? null : "pivot");
        }

        public static string Reading(Flight s, World w)
        {
            string bad = Motion(s.r, s.v, s.nose, w) ?? Weight(s.mass, s.prop);
            if (bad != null)
                return bad;
            if (!Finite(s.height) || !Finite(s.time) || !Finite(s.spinUp) || !Finite(s.cda))
                return "height, time or drag";
            if (!Finite(s.pivot) || !Finite(s.hang))
                return "pivot or hang";
            return Finite(s.thrust) && Finite(s.ve) && Finite(s.f3) && Finite(s.f6) ? null : "engines";
        }

        static bool Throttle(double x)
        {
            return Finite(x) && x >= 0 && x <= 1;
        }

        public static string Orders(Order o)
        {
            if (!Direction(o.nose))
                return "nose order";
            if (!Throttle(o.throttle))
                return "throttle order";
            return o.engines == 0 || o.engines == 3 || o.engines == 13 || o.engines == 33 ? null : "engine order";
        }

        public static string Orders(ShipOrder o)
        {
            if (o == null || !Direction(o.nose))
                return "nose order";
            if (!Throttle(o.throttle))
                return "throttle order";
            return o.engines == -1 || o.engines == 0 || o.engines == 3 || o.engines == 6 ? null : "engine order";
        }
    }

    /// Runs the guidance only on good readings. Through a short gap it holds the last good order; after a long one it
    /// shuts the engines down until readings are good again.
    /// Close to the ground or the arms it goes on holding: there the last throttle is safer than none.
    /// A reading that only jumps, as mass and push do at separation, is not refused.
    public class Guard
    {
        public const double Hold = .5; // seconds the last good order may be held. Our own choice
        public const double Low = 100; // metres up, below which the engines are never cut. Our own choice
        public string fault = ""; // what was wrong last time; empty while all is well
        public string crash = ""; // the last error inside the guidance, in full, for the log
        public int rejected; // readings and orders refused so far

        double gap,
            height = 1e9; // at the last good reading
        bool have;
        Order lastBooster;
        ShipOrder lastShip;

        /// The error in full if the fault is the guidance's own, otherwise nothing.
        public string Trace
        {
            get { return fault.StartsWith("calculation", StringComparison.Ordinal) ? "\n" + crash : ""; }
        }

        /// True once a gap has lasted too long and the engines are held off.
        public bool Cut
        {
            get { return gap > Hold && height > Low; }
        }

        /// The guidance itself failed. Treated like a bad reading: hold the last good order, then cut. It is asked again
        /// every step, so it goes on by itself if the next one works.
        string Broke(Exception e)
        {
            crash = e.ToString();
            return "calculation, " + e.GetType().Name;
        }

        void Refuse(string why, double dt)
        {
            fault = why;
            rejected++;
            gap += dt;
        }

        /// dt: seconds since the last call. The guidance is told the whole time that passed, gaps included.
        public Order Step(Guide g, Craft s, double dt)
        {
            string bad = Check.Reading(s, g.w);
            if (bad == null)
            {
                Order o = new Order();
                try
                {
                    o = g.Step(s, dt + gap);
                    bad = Check.Orders(o);
                }
                catch (Exception e)
                {
                    bad = Broke(e);
                }
                if (bad == null)
                {
                    gap = 0;
                    fault = "";
                    have = true;
                    height = g.height;
                    return lastBooster = o;
                }
            }
            Refuse(bad, dt);
            if (!have)
                lastBooster.nose = Upright(s.r);
            if (Cut || !have)
            {
                lastBooster.engines = 0;
                lastBooster.throttle = 0;
                lastBooster.closeArms = false;
            }
            return lastBooster;
        }

        public ShipOrder Go(ShipGuide g, Flight s, double dt)
        {
            string bad = Check.Reading(s, g.w);
            if (bad == null)
            {
                ShipOrder o = null;
                try
                {
                    o = g.Go(s);
                    bad = Check.Orders(o);
                }
                catch (Exception e)
                {
                    bad = Broke(e);
                }
                if (bad == null)
                {
                    gap = 0;
                    fault = "";
                    height = s.height;
                    return lastShip = o;
                }
            }
            Refuse(bad, dt);
            if (lastShip == null)
                lastShip = new ShipOrder { nose = Upright(s.r), step = global::StarshipAutopilot.Step.NoAir };
            if (Cut)
            {
                lastShip.engines = 0;
                lastShip.throttle = 0;
            }
            return lastShip;
        }

        static V3 Upright(V3 r)
        {
            return Check.Finite(r) && r.Mag > 1 ? r.Unit : new V3(1, 0, 0);
        }
    }
}
