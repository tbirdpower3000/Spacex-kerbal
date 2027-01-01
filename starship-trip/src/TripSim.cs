// Test flights for the Moon trip, without KSP: from a low orbit to the moon, into a low orbit there, and home again. The pull is
// KSP's (one world at a time). The ship turns slowly, its engines are weak or strong, late and a bit crooked, and now and then a
// reading is nonsense. The guidance is told none of that.
//   R=../../starship-refuel/src; mcs -out:trip.exe $R/Dock.cs $R/Meet.cs Sky.cs Route.cs Guide.cs TripSim.cs
//   mono trip.exe [flights per world] [Mun, Minmus or Moon] [seed] [number of the first flight]
// Metres, seconds, tonnes, kN, radians.
using System;
using System.Collections.Generic;
using System.Linq;
using StarshipRefuel;

namespace StarshipTrip
{
    static class TripSim
    {
        const double G0 = 9.80665, Dt = .04, Rad = Math.PI / 180;

        class Place
        {
            public string name;
            public World world;
            public double dry, full, thrust, exhaust; // t, t, kN, m/s
            public double low, high, tilt; // m and rad: the orbits to start from
        }

        class Wrong
        {
            public double push = 1, lag, crooked, quick = 2 * Rad; // share, s, rad, rad/s
            public bool blind, reload; // reload: the game is loaded again on the way, so the guidance starts afresh
            public double engines = 1; // share of the push that is left, which the ship knows
        }

        class Leg
        {
            public bool there, refused;
            public string why = "";
            public double grow, back, low, high, tilt, planned, spent, days, fuel, wait;
            public int fixes;
        }

        // KSP's own figures. The real Moon: Real Solar System's, from memory of its files, so not exact. Ships: starship-moon/src/figures.py
        static Place Make(string name)
        {
            if (name == "Moon")
            {
                World e = new World { mu = 3.986004418e14, radius = 6.371e6, park = 2.03e5, floor = 1.45e5, tilt = 28.9 * Rad };
                e.moon = Body(e.mu, 4.9028e12, 1.7371e6, 6.61e7, 1e5, 3.84308e8, .0533, 28.36);
                return new Place { name = name, world = e, dry = 107.4, full = 1600, thrust = 15820, exhaust = 365 * G0, low = 1.8e5, high = 3e5, tilt = 26 };
            }
            World k = new World { mu = 3.5316e12, radius = 6e5, park = 1.013e5, floor = 7.5e4, tilt = 5.5 * Rad };
            k.moon = name == "Mun"
                ? Body(k.mu, 6.5138398e10, 2e5, 2429559.1, 2e4, 1.2e7, 0, 0)
                : Body(k.mu, 1.7658e9, 6e4, 2247428.4, 2e4, 4.7e7, 0, 6);
            return new Place { name = name, world = k, dry = 176.2, full = 450, thrust = 8790, exhaust = 343 * G0, low = 8.5e4, high = 1.6e5, tilt = 5.2 };
        }

        static Moon Body(double planet, double mu, double radius, double edge, double low, double half, double stretch, double tilt)
        {
            double r = half * (1 - stretch), v = Math.Sqrt(planet * (1 + stretch) / r);
            V3 y = new V3(0, Math.Cos(tilt * Rad), Math.Sin(tilt * Rad));
            return new Moon { mu = mu, radius = radius, edge = edge, low = low, r0 = new V3(r, 0, 0), v0 = y * v };
        }

        static double Between(Random d, double a, double b)
        {
            return a + d.NextDouble() * (b - a);
        }

        static State Orbit(Random d, double mu, double low, double high, double tilt)
        {
            double a = d.NextDouble() * 2 * Math.PI, b = d.NextDouble() * 2 * Math.PI, r = Between(d, low, high), top = Between(d, r, high);
            V3 x = new V3(Math.Cos(a), Math.Sin(a), 0), y = new V3(-Math.Sin(a), Math.Cos(a), 0);
            y = y * Math.Cos(tilt) + new V3(0, 0, Math.Sin(tilt));
            State s = new State { t = Between(d, 0, 3e6), r = x * r, v = y * Math.Sqrt(mu * (2 / r - 2 / (r + top))) };
            double t = s.t;
            Conic.Coast(mu, ref s.r, ref s.v, b / 7 * Orbits.Period(mu, s.r, s.v));
            s.t = t;
            return s;
        }

        // ---- the ship
        class Ship
        {
            readonly Place p;
            public readonly Wrong e;
            readonly Random dice;
            public State s;
            public double mass, fast, tick; // t, m/s2 now, steps
            public V3 nose = new V3(1, 0, 0);

            public Ship(Place p, Wrong e, State s, double mass, Random dice)
            {
                this.p = p;
                this.e = e;
                this.s = s;
                this.mass = mass;
                this.dice = dice;
            }

            /// clean: without the nonsense now and then.
            public Reading Read(bool clean = false)
            {
                tick++;
                Reading a = new Reading { s = s, nose = nose, mass = mass, fuel = mass - p.dry, thrust = p.thrust * e.engines, exhaust = p.exhaust };
                if (e.blind && !clean && tick % 900 < 6)
                {
                    a.s.v = dice.Next(2) == 0 ? new V3(double.NaN, 0, 0) : a.s.v * 3;
                    a.mass = dice.Next(3) == 0 ? 0 : a.mass;
                }
                return a;
            }

            public void Move(Order o, double dt)
            {
                if (o.point)
                {
                    double angle = nose.Angle(o.aim);
                    V3 axis = V3.Cross(nose, o.aim);
                    if (axis.Mag < 1e-9)
                        axis = V3.Cross(nose, Math.Abs(nose.x) < .9 ? new V3(1, 0, 0) : new V3(0, 1, 0));
                    nose = nose.Turn(axis, Math.Min(angle * Math.Min(1, dt), e.quick * dt)).Unit;
                }
                double have = p.thrust * e.engines, want = Math.Min(o.push * mass / have, 1);
                want = mass <= p.dry ? 0 : want * have * e.push / mass;
                fast += (want - fast) * Math.Min(1, dt / Math.Max(dt, e.lag));
                V3 way = nose.Turn(V3.Cross(nose, new V3(.3, .5, .8)), e.crooked), a = way * fast;
                mass -= fast * mass / p.exhaust * dt;
                double mu = s.atMoon ? p.world.moon.mu : p.world.mu;
                V3 g = s.r * (-mu / Math.Pow(s.r.Mag, 3)) + a, mid = s.r + s.v * (dt / 2) + g * (dt * dt / 8);
                V3 g2 = mid * (-mu / Math.Pow(mid.Mag, 3)) + a;
                s.r = s.r + s.v * dt + g2 * (dt * dt / 2);
                s.v = s.v + g2 * dt;
                s.t += dt;
                Edge();
            }

            /// KSP hands the ship from one world to the other.
            void Edge()
            {
                V3 m, u;
                p.world.moon.At(p.world.mu, s.t, out m, out u);
                if (!s.atMoon && (s.r - m).Mag < p.world.moon.edge)
                    s = new State { atMoon = true, t = s.t, r = s.r - m, v = s.v - u };
                else if (s.atMoon && s.r.Mag > p.world.moon.edge)
                    s = new State { t = s.t, r = s.r + m, v = s.v + u };
            }

            /// Fast time warp: along the orbit, without thrust, never past a change of worlds.
            public void Warp(double until)
            {
                State at;
                bool change = s.atMoon ? Path.Leave(p.world, s, out at) : Path.Enter(p.world, s, until - s.t, out at);
                s = change && at.t < until ? at : s.After(p.world, until - s.t);
                fast = 0;
            }
        }

        static Leg Fly(Place p, Ship ship, bool home)
        {
            Leg l = new Leg();
            Route route = new Route(p.world, ship.Read(true));
            for (int i = 0; i < 1000000 && !route.done; i++)
                route.Work();
            if (route.best == null)
            {
                l.why = route.why;
                return l;
            }
            if (!route.best.Enough(ship.mass, ship.mass - p.dry, p.exhaust))
            {
                l.refused = true;
                l.why = "not enough fuel";
                return l;
            }
            if (!home)
                l.back = Back(p.world, ship.s, route.best);
            l.grow = Grow(p.world, ship.s, route.best);
            if (Checked.Count < 12)
                Checked.Add(Apart(p.world, ship.s, route.best));
            l.planned = route.best.burn + route.best.brake;
            l.wait = route.best.at - ship.s.t;
            double mass = ship.mass, began = ship.s.t;
            Steer(p, ship, new Guide(p.world, route.best), l);
            Measure(p, ship.s, home, l);
            l.spent = p.exhaust * Math.Log(mass / ship.mass);
            l.fuel = ship.mass - p.dry;
            l.days = (ship.s.t - began) / 86400;
            return l;
        }

        static void Steer(Place p, Ship ship, Guide g, Leg l)
        {
            double began = ship.s.t;
            Stage was = Stage.Wait;
            for (int i = 0; i < 4000000 && g.stage != Stage.There && g.stage != Stage.Failed; i++)
            {
                Order o = g.Step(ship.Read(), Dt);
                if (ship.e.reload && g.stage == Stage.Coast && ship.s.t > began + l.wait + 9000)
                {
                    ship.e.reload = false;
                    g = new Guide(p.world, g.home);
                    continue;
                }
                if (g.stage != was)
                {
                    was = g.stage;
                    l.fixes += was == Stage.Fix ? 1 : 0;
                    Tell(ship.s.t - began, g);
                }
                if (o.free > ship.s.t + 20)
                    ship.Warp(o.free - 5);
                else
                    ship.Move(o, Dt);
            }
            l.there = g.stage == Stage.There;
            l.why = g.why;
        }

        static void Tell(double t, Guide g)
        {
            const string Form = "   {0,12:F0} {1,-6} low {2:F0} left {3:F2} spent {4:F1} {5}";
            if (Loud)
                Console.WriteLine(Form, t, g.stage, g.low, g.left, g.spent, g.why);
        }

        static void Measure(Place p, State s, bool home, Leg l)
        {
            double mu = home ? p.world.mu : p.world.moon.mu, ground = home ? p.world.radius : p.world.moon.radius;
            l.low = Orbits.Low(mu, s.r, s.v) - ground;
            l.high = 2 * Conic.Half(mu, s.r, s.v) - l.low - 2 * ground;
            l.tilt = V3.Cross(s.r, s.v).Angle(p.world.axis) / Rad;
        }

        static bool Loud;

        static Wrong Trouble(Random d, int i)
        {
            return new Wrong
            {
                push = Between(d, .93, 1.05),
                lag = Between(d, .1, .8),
                crooked = Between(d, 0, .01),
                quick = Between(d, .7, 3) * Rad,
                blind = i % 4 == 0,
                reload = i % 5 == 1,
                engines = i % 7 == 3 ? .5 : 1,
            };
        }

        static bool Good(Place p, Leg l, bool home)
        {
            double want = home ? p.world.park : p.world.moon.low;
            return l.there && l.low > .9 * want && l.high < 1.1 * want;
        }

        static string Spread(IEnumerable<double> all, string form)
        {
            double[] x = all.ToArray();
            if (x.Length == 0)
                return "none";
            double mean = x.Average(), dev = Math.Sqrt(x.Sum(y => (y - mean) * (y - mean)) / Math.Max(1, x.Length - 1));
            return mean.ToString(form) + " +- " + dev.ToString(form) + " (" + x.Min().ToString(form) + " to " + x.Max().ToString(form) + ")";
        }

        static void Say(string what, List<Leg> l)
        {
            if (l.Count == 0)
                return;
            Console.WriteLine("{0}: {1} flights", what, l.Count);
            Console.WriteLine("  orbit at the end, km, low {0}, high {1}",
                Spread(l.Select(x => x.low / 1000), "F1"), Spread(l.Select(x => x.high / 1000), "F1"));
            Console.WriteLine("  tilt, degrees {0}", Spread(l.Select(x => x.tilt), "F1"));
            Console.WriteLine("  burns planned, m/s {0}", Spread(l.Select(x => x.planned), "F0"));
            Console.WriteLine("  burnt above the plan, % {0}", Spread(l.Select(x => 100 * (x.spent / x.planned - 1)), "F2"));
            Console.WriteLine("  km the low point moves for 1 m/s {0}", Spread(l.Select(x => x.grow / 1000).Where(x => !double.IsNaN(x)), "F0"));
            Console.WriteLine("  corrections {0}", Spread(l.Select(x => (double)x.fixes), "F1"));
            Console.WriteLine("  days, waiting first {0}, all {1}", Spread(l.Select(x => x.wait / 86400), "F2"), Spread(l.Select(x => x.days), "F2"));
        }

        /// The sums against a plain step-by-step calculation that knows nothing of orbits. Returns how far apart they put the lowest
        /// point, m. This is the accuracy of the plan itself.
        static double Apart(World w, State s, Plan plan)
        {
            State p = s.After(w, plan.at - s.t).Push(plan.change), q = p;
            double low = 1e99, dt = 1;
            V3 m, u;
            for (int i = 0; i < 3000000 && q.t < plan.arrive + 600; i++)
            {
                double mu = q.atMoon ? w.moon.mu : w.mu;
                // small steps near a world, longer ones far from it
                dt = Math.Min(60, .002 * Math.Sqrt(Math.Pow(q.r.Mag, 3) / mu) + .05);
                // and the smallest at the edge between the two
                w.moon.At(w.mu, q.t, out m, out u);
                double gap = Math.Abs((q.atMoon ? q.r : q.r - m).Mag - w.moon.edge);
                dt = Math.Min(dt, Math.Max(.01, gap / 8000));
                q = Rk4(q, mu, dt);
                w.moon.At(w.mu, q.t, out m, out u);
                if (!q.atMoon && (q.r - m).Mag < w.moon.edge)
                    q = new State { atMoon = true, t = q.t, r = q.r - m, v = q.v - u };
                else if (q.atMoon && q.r.Mag > w.moon.edge)
                    q = new State { t = q.t, r = q.r + m, v = q.v + u };
                if (q.atMoon != plan.home)
                    low = Math.Min(low, q.r.Mag);
            }
            return low - (plan.home ? w.radius + w.park : w.moon.radius + w.moon.low);
        }

        /// How errors grow: m the lowest point moves for each m/s too much at the end of the burn.
        static double Grow(World w, State s, Plan plan)
        {
            const double Bit = .05;
            State p = s.After(w, plan.at - s.t).Push(plan.change), q = p.Push(p.v.Unit * Bit);
            double by = plan.arrive + plan.arrive - plan.at;
            double[] a = Route.Miss(w, p, plan.home, by), b = Route.Miss(w, q, plan.home, by);
            return a == null || b == null ? double.NaN : Math.Abs(b[0] - a[0]) / Bit;
        }

        /// m above the planet where a ship that never brakes at the moon comes back, NaN when it doesn't.
        static double Back(World w, State s, Plan plan)
        {
            State m, p;
            if (!Path.Enter(w, s.After(w, plan.at - s.t).Push(plan.change), 1e7, out m) || !Path.Leave(w, m, out p))
                return double.NaN;
            return Orbits.Low(w.mu, p.r, p.v) - w.radius;
        }

        static State Rk4(State s, double mu, double dt)
        {
            Func<V3, V3> g = r => r * (-mu / Math.Pow(r.Mag, 3));
            V3 a1 = g(s.r), v2 = s.v + a1 * (dt / 2), a2 = g(s.r + s.v * (dt / 2)), v3 = s.v + a2 * (dt / 2);
            V3 a3 = g(s.r + v2 * (dt / 2)), v4 = s.v + a3 * dt, a4 = g(s.r + v3 * dt);
            s.r = s.r + (s.v + v2 * 2 + v3 * 2 + v4) * (dt / 6);
            s.v = s.v + (a1 + a2 * 2 + a3 * 2 + a4) * (dt / 6);
            s.t += dt;
            return s;
        }

        static readonly List<double> Checked = new List<double>();

        static readonly List<Leg> outs = new List<Leg>(), homes = new List<Leg>();

        /// One flight there and back: 1 done, 0 refused, -1 lost.
        static int Round(Place p, int seed, int i)
        {
            Random d = new Random(seed * 10007 + i);
            Wrong e = Trouble(d, i);
            State s = Orbit(d, p.world.mu, p.world.radius + p.low, p.world.radius + p.high, (p.tilt + Between(d, 0, 2)) * Rad);
            Ship ship = new Ship(p, e, s, p.dry + p.full * Between(d, .75, 1), d);
            Leg leg = Fly(p, ship, false);
            string what = "out";
            if (Good(p, leg, false))
            {
                outs.Add(leg);
                ship.mass -= (ship.mass - p.dry) * Between(d, 0, p.name == "Moon" ? .25 : .5); // what a landing takes
                leg = Fly(p, ship, true);
                what = "home";
                if (Good(p, leg, true))
                {
                    homes.Add(leg);
                    return 1;
                }
            }
            if (leg.refused)
                return 0;
            Console.WriteLine("flight {0} {1}: LOST, {2}, low {3:F0} high {4:F0} fuel {5:F0}", i, what, leg.why, leg.low, leg.high, leg.fuel);
            return -1;
        }

        static int Main(string[] a)
        {
            int n = a.Length > 0 ? int.Parse(a[0]) : 20, seed = a.Length > 2 ? int.Parse(a[2]) : 1, from = a.Length > 3 ? int.Parse(a[3]) : 0;
            Place p = Make(a.Length > 1 ? a[1] : "Mun");
            Loud = n == 1;
            int[] count = new int[3];
            for (int i = from; i < from + n; i++)
                count[Round(p, seed, i) + 1]++;
            Say("To the " + p.name, outs);
            Say("Home again", homes);
            double worst = Checked.Count > 0 ? Checked.Max(x => Math.Abs(x)) : 0;
            Console.WriteLine("  never braking, back at the planet at km {0}", Spread(outs.Select(x => x.back / 1000).Where(x => !double.IsNaN(x)), "F0"));
            Console.WriteLine("lowest point, worked out step by step instead, is at most {0:F0} m from the plan's ({1} plans)", worst, Checked.Count);
            Console.WriteLine("{0}: {1} of {2} there and back, {3} refused for too little fuel, {4} lost", p.name, count[2], n, count[1], count[0]);
            return count[0] > 0 || worst > 300 ? 1 : 0;
        }
    }
}
