// What the autopilot tells the flight recorder (starship-measure): where the nose should point, the fuel the way home needs, the
// engines' real push, leaks, the landing it expects, and how far the climb is from its plan. The recorder finds Shared.Seen and
// Shared.Drift by name. Everything here only reads: nothing steers by it, and a fault here only leaves a column empty.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;

namespace StarshipAutopilot
{
    public static partial class Shared
    {
        const double No = double.NaN;
        const double Lost = 1e8; // m: the guidance's sign for "it never comes down there"
        static Plotted plotted;

        /// Fuel the way home needs, t; fuel there will be then, t; the wanted nose x, y, z; the push felt, % of what the engines
        /// should give; fuel lost, t/s; where it will come down, m from its aim; 1 if the fuel is the booster's. NaN: not known
        /// now.
        public static double[] Seen(Vessel v)
        {
            var a = new[] { No, No, No, No, No, No, No, No, 0 };
            var b = v.FindPartModuleImplementing<ModuleBoosterReturn>();
            ShipPilot p = Hud.Pilot(v);
            if (p != null && p.order != null)
                p.Tell(a);
            if (b != null)
                b.Tell(a, p != null);
            if (a[7] < 0 || a[7] >= Lost)
                a[7] = No;
            return a;
        }

        /// Metres above the planned climb, to the right of it, and ahead. Null when there is no plan for now.
        public static double[] Drift(Vessel v)
        {
            ShipPilot p = Hud.Pilot(v);
            if (p == null || p.order == null)
                return null;
            double now = Planetarium.GetUniversalTime();
            bool old = plotted != null && (plotted.craft != v.id || now < plotted.start);
            if (old || p.now.ground)
                plotted = null;
            if (p.now.ground)
                return null;
            if (plotted == null && p.Plans)
                plotted = p.Plot(now);
            return plotted == null || plotted.course == null ? null : plotted.course.Drift(now - plotted.start, p.Seat);
        }

        internal static void Point(double[] a, V3 nose)
        {
            a[2] = nose.x;
            a[3] = nose.y;
            a[4] = nose.z;
        }
    }

    /// The plan of one climb. It is worked out on another core, so at first there is none.
    class Plotted
    {
        public Guid craft;
        public double start; // game time, s
        public volatile Course course;
    }

    partial class Hud
    {
        /// The pilot of this Starship, or null.
        internal static ShipPilot Pilot(Vessel v)
        {
            var h = FindObjectOfType<Hud>();
            return h == null || h.pilot == null || h.pilot.v != v ? null : h.pilot;
        }

        internal static bool KeepsFuel(ShipPilot p)
        {
            return p.booster == null && p.guide != null && p.Returns && Keeps(p.order.step) && OneHull(p.v);
        }
    }

    partial class ShipPilot
    {
        const double Enough = .3; // share of the throttle from which the felt push means something

        /// Still on its way up, with a guidance that can be flown ahead.
        internal bool Plans
        {
            get
            {
                Climb c = guide == null ? null : guide.climb;
                return c != null && !guide.home && !guide.landing && guide.ret == null && c.leg < Leg.Orbit && !c.Rounding && v.verticalSpeed > 0;
            }
        }

        internal Spherical Seat
        {
            get { return Planet.From(now.r, now.v); }
        }

        internal void Tell(double[] a)
        {
            if (order.aim)
                Shared.Point(a, order.nose);
            if (now.booster)
                return;
            if (now.throttle > Enough)
                a[5] = computer.health.power * 100;
            a[6] = computer.health.loss;
            if (guide.ret != null && guide.ret.way >= Way.Coast)
                a[7] = guide.ret.miss;
            if (Plans)
            { // the flight computer's last look ahead: fuel left in orbit, and what the landing needs then
                if (computer.say == "" || computer.keep <= 0 || !Returns)
                    return;
                a[0] = computer.keep;
                a[1] = computer.ahead.left;
                return;
            }
            if (!Hud.KeepsFuel(this))
                return;
            a[0] = guide.Least(now, order.low, order.high > 0 ? order.high : 1e8);
            a[1] = now.prop;
        }

        /// The engines of one kind as designed. Failure practice lowers a broken engine's own figures.
        static Burns Group(List<ModuleEnginesFX> all)
        {
            var g = new Burns();
            foreach (ModuleEnginesFX e in all)
            {
                Part made = e.part.partInfo == null ? null : e.part.partInfo.partPrefab;
                ModuleEngines d = made == null ? null : made.FindModuleImplementing<ModuleEngines>();
                if (d == null)
                    d = e;
                g.push += d.maxThrust;
                g.space = d.atmosphereCurve.Evaluate(0);
                g.ground = d.atmosphereCurve.Evaluate(1);
            }
            return g;
        }

        /// Starts the sum of the whole climb from here, on another core and with a planet of its own.
        internal Plotted Plot(double time)
        {
            var s = new Stack { r = now.r, v = now.v, nose = now.nose, shipFuel = now.prop, ship = now.mass - now.prop,
                                engines = new[] { Group(sl), Group(vac) } };
            if (booster != null)
            {
                double mass;
                s.boost = booster.Ahead(out mass, out s.boostFuel);
                s.ship -= mass;
            }
            Climb c = Ahead.Apart(guide.climb);
            Globe globe = Planet;
            var p = new Plotted { craft = v.id, start = time };
            ThreadPool.QueueUserWorkItem(
                _ =>
                {
                    try
                    {
                        p.course = new Course(globe, c, s);
                    }
                    catch (Exception e)
                    {
                        U.Log("no plan to compare the climb with: " + e.Message);
                    }
                });
            return p;
        }
    }

    public partial class ModuleBoosterReturn
    {
        const double Known = 900; // t: a need above this means it can't get home

        /// riding: Starship's pilot has already said where to point.
        internal void Tell(double[] a, bool riding)
        {
            if (flying && g != null)
            {
                Shared.Point(a, last.nose);
                a[7] = g.phase >= Phase.Coast && g.phase < Phase.Caught ? g.miss : double.NaN;
                return;
            }
            if (!riding || need <= 0 || need >= Known)
                return;
            a[0] = need;
            a[1] = Fuel();
            a[8] = 1;
        }

        /// Its guidance with a planet of its own, for a sum on another core; its whole weight and its fuel, t.
        internal Guide Ahead(out double mass, out double prop)
        {
            Weigh(out mass, out prop);
            Guide q = Make();
            q.w = new World { mu = q.w.mu, radius = q.w.radius, top = q.w.top, spin = q.w.spin, air = q.w.air };
            q.b.dry = mass - prop;
            Aim(q, -28);
            return q;
        }
    }
}
