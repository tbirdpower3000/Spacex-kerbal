// Test flights for the Moon trip, without KSP: from a low orbit to the moon, into a low orbit there, and home again. The pull is
// KSP's (one world at a time) unless asked otherwise. The ship turns slowly, its engines are weak or strong, late and a bit crooked, and now and then a
// reading is nonsense. The guidance is told none of that.
//   sh sim.sh trip.exe && mono trip.exe [flights per world] [Mun, Minmus, Moon, MunDips, MinmusDips or MoonDips] [seed] [number of the first flight]
// The same names with Past behind them, such as MunDipsPast, are flybys: past the moon without stopping, and home.
// The same names with All behind them, such as MoonDipsPastAll, fly with every world pulling at once, as in a game with Principia (Truth.cs).
// The ones with Dips come home by dips into the air (Down.cs). There the real drag is 10 % under to 30 % over the plan's, the air is
// 15 % thicker or thinner from dip to dip (one standard deviation), and the ship has to turn round for every burn.
// Metres, seconds, tonnes, kN, radians.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using StarshipRefuel;
using Vec = StarshipAutopilot.V3;

namespace StarshipTrip
{
    static class TripSim
    {
        const double G0 = 9.80665, Dt = .04, Rad = Math.PI / 180;

        class Place
        {
            public string name;
            public World world;
            public double dry, full, thrust, exhaust; // t, t, kN, m/s: every engine
            public double vacuum, best; // kN and m/s: the vacuum engines alone
            public double low, high, tilt; // m and rad: the orbits to start from
            public Truth truth; // every world pulls. null: KSP's own gravity
            public bool past; // flies past the moon and home without stopping
            public double landing = .5; // share of the fuel that a landing takes at most
        }

        class Wrong
        {
            public double push = 1, lag, crooked, quick = 2 * Rad; // share, s, rad, rad/s
            public bool amid; // the same in the middle of its second dip
            public bool blind, reload; // reload: the game is loaded again on the way, so the guidance starts afresh
            public double engines = 1; // share of the push that is left, which the ship knows
            public double drag = 1; // real drag over the plan's
        }

        class Leg
        {
            public bool there, refused;
            public string why = "";
            public double grow, back, low, high, tilt, planned, spent, days, fuel, wait;
            public int fixes;
            public double pass, freePass, freeHome; // m: height over the moon, and that and the one at home had it never corrected
            public double dips, heat, hard, air, late, heatMost, round; // number, W/cm2, m/s2, min, rad from square to the air while it is hot, W/cm2, s
        }

        // KSP's own figures. The real Moon: Real Solar System's, from memory of its files, so not exact. Ships: starship-moon/src/figures.py
        static Place Make(string name)
        {
            if (name.EndsWith("All", StringComparison.Ordinal))
            {
                Place a = Make(name.Substring(0, name.Length - 3));
                bool mun = name.StartsWith("Mun", StringComparison.Ordinal);
                a.name = name;
                a.truth = a.world.radius > World.Big ? Truth.Of(a.world) : Truth.Of(a.world, mun ? Minmus(a.world.mu) : Mun(a.world.mu));
                return a;
            }
            if (name.EndsWith("Past", StringComparison.Ordinal))
            {
                Place f = Make(name.Substring(0, name.Length - 4));
                f.name = name;
                f.past = true;
                f.world.moon.pass = Moon.Pass(f.world.moon.radius);
                return f;
            }
            if (name.EndsWith("Dips", StringComparison.Ordinal))
            {
                Place d = Make(name.Substring(0, name.Length - 4));
                bool earth = d.name == "Moon";
                d.world.Use(new Belly(Skies.Of(d.world.mu, d.world.radius), 1), 0);
                d.dry = earth ? 135 : 215; // the crewed Starship, V3
                d.landing = .1;
                d.name = name;
                return d;
            }
            if (name == "Moon")
            {
                World e = new World { mu = 3.986004418e14, radius = 6.371e6, park = 2.03e5, floor = 1.45e5, tilt = 28.9 * Rad };
                e.moon = Body(e.mu, 4.9028e12, 1.7371e6, 6.61e7, 1e5, 3.84308e8, .0533, 28.36);
                return new Place
                {
                    name = name,
                    landing = .25,
                    world = e,
                    dry = 107.4,
                    full = 1600,
                    thrust = 15820,
                    exhaust = 365 * G0,
                    vacuum = 8090,
                    best = 380 * G0,
                    low = 1.8e5,
                    high = 3e5,
                    tilt = 26,
                };
            }
            World k = new World { mu = 3.5316e12, radius = 6e5, park = 1.013e5, floor = 7.5e4, tilt = 5.5 * Rad };
            k.moon = name == "Mun" ? Mun(k.mu) : Minmus(k.mu);
            return new Place { name = name, world = k, dry = 176.2, full = 450, thrust = 8790, exhaust = 343 * G0, vacuum = 4500, best = 355 * G0,
                low = 8.5e4, high = 1.6e5, tilt = 5.2 };
        }

        static Moon Mun(double planet)
        {
            return Body(planet, 6.5138398e10, 2e5, 2429559.1, 2e4, 1.2e7, 0, 0);
        }

        static Moon Minmus(double planet)
        {
            return Body(planet, 1.7658e9, 6e4, 2247428.4, 2e4, 4.7e7, 0, 6);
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
            public double mass, fast, tick, gone; // t, m/s2 now, steps, m/s burnt
            public V3 nose = new V3(1, 0, 0), belly = new V3(0, 1, 0);
            public double day = 1, heat, hard, air, late; // the air today, and the worst so far
            double slow;

            public Ship(Place p, Wrong e, State s, double mass, Random dice)
            {
                this.p = p;
                this.e = e;
                this.s = s;
                this.mass = mass;
                this.dice = dice;
            }

            /// As Trip.cs picks them: the vacuum engines in space, every engine in the air or when some have failed.
            bool Space
            {
                get
                {
                    Belly b = p.world.belly;
                    return e.engines >= 1 && (s.atMoon || b == null || s.r.Mag > b.sky.radius + b.sky.top);
                }
            }

            double Push
            {
                get { return Space ? p.vacuum : p.thrust; }
            }

            public double Exhaust
            {
                get { return Space ? p.best : p.exhaust; }
            }

            /// clean: without the nonsense now and then.
            public Reading Read(bool clean = false)
            {
                tick++;
                Reading a = new Reading { s = s, nose = nose, belly = belly, slow = slow, mass = mass, fuel = mass - p.dry };
                a.thrust = Push * e.engines;
                a.exhaust = Exhaust;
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
                    Turn(o, dt);
                double have = Push * e.engines, want = Math.Min(o.push * mass / have, 1);
                want = mass <= p.dry ? 0 : want * have * e.push / mass;
                fast += (want - fast) * Math.Min(1, dt / Math.Max(dt, e.lag));
                V3 way = nose.Turn(V3.Cross(nose, new V3(.3, .5, .8)), e.crooked), a = way * fast;
                mass -= fast * mass / Exhaust * dt;
                gone += fast * dt;
                double mu = s.atMoon ? p.world.moon.mu : p.world.mu;
                a = a + Air(o, dt);
                if (p.truth != null)
                {
                    s = p.truth.Move(s, a, dt, p.world.moon.edge);
                    return;
                }
                V3 g = s.r * (-mu / Math.Pow(s.r.Mag, 3)) + a, mid = s.r + s.v * (dt / 2) + g * (dt * dt / 8);
                V3 g2 = mid * (-mu / Math.Pow(mid.Mag, 3)) + a;
                s.r = s.r + s.v * dt + g2 * (dt * dt / 2);
                s.v = s.v + g2 * dt;
                s.t += dt;
                Edge();
            }

            public double Normal()
            {
                return Math.Sqrt(-2 * Math.Log(1 - dice.NextDouble())) * Math.Cos(2 * Math.PI * dice.NextDouble());
            }

            void Turn(Order o, double dt)
            {
                V3 axis = V3.Cross(nose, o.aim);
                if (axis.Mag < 1e-9)
                    axis = V3.Cross(nose, Math.Abs(nose.x) < .9 ? new V3(1, 0, 0) : new V3(0, 1, 0));
                double angle = nose.Angle(o.aim), step = Math.Min(angle * Math.Min(1, dt), e.quick * dt);
                nose = nose.Turn(axis, step).Unit;
                belly = belly.Turn(axis, step).Off(nose).Unit;
                V3 want = o.belly.Off(nose);
                if (o.belly.Mag < .5 || want.Mag < .1)
                    return;
                angle = belly.Angle(want);
                belly = belly.Turn(nose * (V3.Dot(V3.Cross(belly, want), nose) < 0 ? -1 : 1), Math.Min(angle * Math.Min(1, dt), e.quick * dt)).Unit;
            }

            /// What the air does, m/s2.
            V3 Air(Order o, double dt)
            {
                slow = 0;
                Belly b = p.world.belly;
                if (s.atMoon || b == null || s.r.Mag > b.sky.radius + b.sky.top)
                    return new V3(0, 0, 0);
                Skies.Felt f = Skies.Meet(b.sky, To(s.r), To(s.v), To(nose), mass, b.size, e.drag, day);
                slow = f.slow.Mag;
                air += dt / 60;
                heat = Math.Max(heat, f.heat);
                hard = Math.Max(hard, slow);
                if (o.belly.Mag > .5 && o.push <= 0 && f.heat > 1)
                    late = Math.Max(late, Math.Max(nose.Angle(o.aim), belly.Angle(o.belly)));
                return new V3(f.slow.x, f.slow.y, f.slow.z);
            }

            static Vec To(V3 a)
            {
                return new Vec(a.x, a.y, a.z);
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
                fast = 0;
                if (p.truth != null)
                {
                    p.truth.Cross(s, until - s.t, p.world.moon.edge, out s);
                    return;
                }
                bool change = s.atMoon ? Path.Leave(p.world, s, out at) : Path.Enter(p.world, s, until - s.t, out at);
                s = change && at.t < until ? at : s.After(p.world, until - s.t);
            }
        }

        /// With TRIP_LISTEN=<the Rust library> in the environment the Rust sums listen along, as in the game. The flights must come out the same.
        static readonly string Library = Environment.GetEnvironmentVariable("TRIP_LISTEN");
        static readonly Ear Ears = string.IsNullOrEmpty(Library) ? null : new Ear(Library, Environment.GetEnvironmentVariable("TRIP_GMAT"), "gmat-work");

        static void Hears(Place p, Route route, bool home)
        {
            if (Ears == null)
                return;
            Stopwatch clock = Stopwatch.StartNew();
            Ears.Hear(p.world, route.From, route.best, home ? "home" : "to the moon");
            Console.Error.WriteLine("took {0:F2} ms", clock.Elapsed.TotalMilliseconds);
            for (string s = Ears.Say(); s != null || Ears.Busy; s = Ears.Say())
                if (s != null)
                    Console.Error.WriteLine(s);
                else
                    Thread.Sleep(1);
            for (string s = Ears.Say(); s != null; s = Ears.Say())
                Console.Error.WriteLine(s);
        }

        /// What the game would show the guidance now, when every world pulls.
        static void Tell(Place p, Ship ship)
        {
            if (p.truth != null)
                p.truth.Tell(p.world, ship.s.t);
        }

        static Leg Fly(Place p, Ship ship, bool home)
        {
            Leg l = new Leg();
            Tell(p, ship);
            Route route = new Route(p.world, ship.Read(true), p.past);
            for (int i = 0; i < 1000000 && !route.done; i++)
                route.Work();
            if (route.best == null)
            {
                l.why = route.why;
                return l;
            }
            Hears(p, route, home);
            if (!route.best.Enough(ship.mass, ship.mass - p.dry, ship.Exhaust))
            {
                l.refused = true;
                l.why = "not enough fuel";
                return l;
            }
            if (!home && !p.past)
                l.back = Back(p.world, ship.s, route.best);
            l.grow = p.past ? Spoilt(p.world, ship.s, route.best) : Grow(p.world, ship.s, route.best);
            if (Checked.Count < 12 && p.truth == null)
                Checked.Add(Apart(p.world, ship.s, route.best));
            l.planned = route.best.burn + route.best.brake;
            l.wait = route.best.at - ship.s.t;
            double was = ship.gone, began = ship.s.t;
            Steer(p, ship, new Guide(p.world, route.best), l);
            Measure(p, ship.s, home || p.past, l);
            l.spent = ship.gone - was;
            l.fuel = ship.mass - p.dry;
            l.days = (ship.s.t - began) / 86400;
            return l;
        }

        static void Steer(Place p, Ship ship, Guide g, Leg l)
        {
            double began = ship.s.t;
            Stage was = Stage.Wait;
            int dips = -1;
            double near = 0;
            for (int i = 0; i < 4000000 && g.stage != Stage.There && g.stage != Stage.Failed; i++)
            {
                Order o = g.Step(ship.Read(), Dt);
                if (Watch != null)
                    Watch(g, ship.s, ship.mass - p.dry);
                if (Loaded(ship, g, began + l.wait))
                {
                    l.pass = Math.Max(l.pass, g.passHeight);
                    Tell(p, ship);
                    g = new Guide(p.world, g.home, g.stage == Stage.Dips, g.swing);
                    continue;
                }
                if (g.stage != was)
                {
                    Alone(p, was, ship.s, l);
                    was = g.stage;
                    l.fixes += was == Stage.Fix ? 1 : 0;
                    Tell(ship.s.t - began, g);
                }
                if (g.down != null && g.down.Count != dips)
                {
                    dips = g.down.Count;
                    near = near > 0 ? near : ship.s.t;
                    ship.day = Math.Max(.5, 1 + .15 * ship.Normal());
                }
                if (o.free > ship.s.t + 15)
                {
                    Dropped += Keeps(g, ship) ? 0 : 1;
                    ship.Warp(o.free); // the ship doesn't turn meanwhile
                }
                else
                    ship.Move(o, o.brisk ? 2 * Dt : Dt); // KSP's fastest in the air: steps of .08 s
            }
            l.pass = Math.Max(l.pass, g.passHeight);
            l.round = near > 0 ? ship.s.t - near : 0;
            Felt(ship, g, l);
            l.there = g.stage == Stage.There;
            l.why = g.why;
        }

        /// Time warp starts: KSP now measures the place in another way, one step of travel off, and two readings are nonsense. The guidance
        /// must not end the wait for that, or time jumps in and out of warp, as on the first flyby in KSP.
        static bool Keeps(Guide g, Ship ship)
        {
            Stage was = g.stage;
            Reading a = ship.Read(true);
            a.rails = true;
            a.s.r = a.s.r + a.s.v * Dt;
            bool kept = g.Step(a, Dt).free > a.s.t;
            a.mass = 0;
            kept = kept & g.Step(a, Dt).free > a.s.t & g.Step(a, Dt).free > a.s.t;
            return kept || g.stage != was || g.next <= a.s.t + 1; // it had something else to do, or the wait was over
        }

        /// Where a flyby ends when nothing is corrected after the burn.
        static void Alone(Place p, Stage was, State s, Leg l)
        {
            if (was != Stage.Burn || !p.past)
                return;
            World w = p.world;
            State m, q;
            l.freePass = l.freeHome = double.NaN;
            if (!Path.Enter(w, s, 1e7, out m))
                return;
            l.freePass = Orbits.Low(w.moon.mu, m.r, m.v) - w.moon.radius;
            if (Path.Leave(w, m, out q))
                l.freeHome = Conic.Half(w.mu, q.r, q.v) > 0 ? Orbits.Low(w.mu, q.r, q.v) - w.radius : double.PositiveInfinity;
        }

        /// How errors grow on a flyby: m the lowest point at home moves for each m/s too much at the end of the burn.
        static double Spoilt(World w, State s, Plan plan)
        {
            const double Bit = .002;
            State p = s.After(w, plan.at - s.t).Push(plan.change);
            double[] a = Path.SwingMiss(w, p, plan.arrive), b = Path.SwingMiss(w, p.Push(p.v.Unit * Bit), plan.arrive);
            return a == null || b == null ? double.NaN : 2 * Math.Abs(b[0] - a[0]) / Bit;
        }

        /// The game is loaded again: the guidance has to start afresh from where the ship is.
        static bool Loaded(Ship ship, Guide g, double left)
        {
            bool coast = ship.e.reload && g.stage == Stage.Coast && ship.s.t > left + 9000;
            bool amid = ship.e.amid && g.down != null && g.down.Count == 1 && g.down.inAir;
            ship.e.reload &= !coast;
            ship.e.amid &= !amid;
            return coast || amid;
        }

        static void Felt(Ship ship, Guide g, Leg l)
        {
            l.dips = g.down != null ? g.down.Count : 0;
            l.heatMost = g.down != null ? g.down.Heat : 0;
            l.heat = ship.heat;
            l.hard = ship.hard;
            l.air = ship.air;
            l.late = ship.late;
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
        internal static Action<Guide, State, double> Watch; // for the pictures (Preview.cs): sees every step of the way, with the fuel

        /// One flight there and back for the pictures.
        internal static void One(string place, int number)
        {
            Round(Make(place), 1, number);
        }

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
                amid = i % 5 == 2,
                engines = i % 7 == 3 ? .5 : 1,
                drag = Between(d, .9, 1.3),
            };
        }

        static bool Good(Place p, Leg l, bool home)
        {
            Belly b = p.world.belly;
            if (home && b != null)
                return l.there && l.low > 1.05 * b.sky.top && l.high < 1.7 * b.end && l.heat < 1.5 * b.heat; // W/cm2; a tenth in degrees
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
            Console.WriteLine("  burnt above the plan, m/s {0}", Spread(l.Select(x => x.spent - x.planned), "F1"));
            Console.WriteLine("  fuel left then, t {0}", Spread(l.Select(x => x.fuel), "F2"));
            Console.WriteLine("  burnt above the plan, % {0}", Spread(l.Select(x => 100 * (x.spent / x.planned - 1)), "F2"));
            Console.WriteLine("  km the low point moves for 1 m/s {0}", Spread(l.Select(x => x.grow / 1000).Where(x => !double.IsNaN(x)), "F0"));
            Console.WriteLine("  corrections {0}", Spread(l.Select(x => (double)x.fixes), "F1"));
            if (l.Max(x => x.dips) > 0)
                Dipped(l);
            Console.WriteLine("  days, waiting first {0}, all {1}", Spread(l.Select(x => x.wait / 86400), "F2"), Spread(l.Select(x => x.days), "F2"));
        }

        /// Accuracy and precision of the dips, and what they do to ship and crew.
        static void Dipped(List<Leg> l)
        {
            const double Glow = .85 * 5.67e-8; // W/m2 K4: tiles shine 85 % as well as a black body
            Console.WriteLine("  dips {0}, minutes in the air {1}", Spread(l.Select(x => x.dips), "F1"), Spread(l.Select(x => x.air), "F0"));
            Console.WriteLine("  days from arriving to the low orbit {0}", Spread(l.Select(x => x.round / 86400), "F2"));
            Console.WriteLine("  heat it plans with at the end, W/cm2 {0}", Spread(l.Select(x => x.heatMost), "F1"));
            Console.WriteLine("  most heat, W/cm2 {0}", Spread(l.Select(x => x.heat), "F1"));
            Console.WriteLine("  that is, on real tiles, degrees C {0}", Spread(l.Select(x => Math.Pow(x.heat * 1e4 / Glow, .25) - 273), "F0"));
            Console.WriteLine("  most the crew feels from the air, g {0}", Spread(l.Select(x => x.hard / G0), "F2"));
            Console.WriteLine("  furthest from square to the air, degrees {0}", Spread(l.Select(x => x.late / Rad), "F1"));
            Console.WriteLine("  engines after arriving and before, m/s {0}", Spread(l.Select(x => x.spent), "F0"));
        }

        /// The sums against a plain step-by-step calculation that knows nothing of orbits. Returns how far apart they put the lowest
        /// point, m. This is the accuracy of the plan itself.
        static double Apart(World w, State s, Plan plan)
        {
            State p = s.After(w, plan.at - s.t).Push(plan.change), q = p;
            double low = 1e99, dt = 1;
            bool met = false; // the moon: a flyby's lowest point is the one at home after that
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
                met |= q.atMoon;
                if (plan.swing ? met && !q.atMoon : q.atMoon != plan.home)
                    low = Math.Min(low, q.r.Mag);
            }
            return low - (plan.home || plan.swing ? w.radius + w.park : w.moon.radius + w.moon.low);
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

        /// What is special about flybys.
        static void Past(Place p)
        {
            Console.WriteLine("  km over the moon at the nearest {0}", Spread(homes.Select(x => x.pass / 1000), "F1"));
            Console.WriteLine("  fuel left, t {0}", Spread(homes.Select(x => x.fuel), "F1"));
            double top = p.world.belly != null ? p.world.belly.sky.top : p.world.floor;
            Console.WriteLine("  the same without corrections after the burn {0}, and then at home {1}", Spread(homes.Select(x => x.freePass / 1000), "F0"),
                Spread(homes.Select(x => x.freeHome / 1000).Where(x => x < 1e9), "F0"));
            int none = homes.Count(x => double.IsNaN(x.freePass)), hit = homes.Count(x => x.freePass < 0);
            Leg[] free = homes.Where(x => x.freePass >= 0).ToArray();
            int gone = free.Count(x => !(x.freeHome < 1e99)), air = free.Count(x => x.freeHome < top), high = free.Length - gone - air;
            Console.WriteLine("  had nothing been corrected after the burn: {0} miss the moon, {1} hit it, {2} leave the planet, "
                + "{3} fall into its air, {4} pass above it", none, hit, gone, air, high);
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
            string what = p.past ? "past" : "out";
            if (p.past && Good(p, leg, true) && leg.pass > .5 * p.world.moon.pass)
            {
                homes.Add(leg);
                return 1;
            }
            if (!p.past && Good(p, leg, false))
            {
                outs.Add(leg);
                ship.mass -= (ship.mass - p.dry) * Between(d, 0, p.landing); // what a landing takes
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

        static int Dropped; // waits it broke off for nothing

        static bool Ours()
        {
            Guid ship = Guid.NewGuid();
            Done none = new Done(), done = new Done(ship, 1000);
            return !none.Is(ship, 2000) && !none.Is(Guid.Empty, 2000) && done.Is(ship, 1000) && !done.Is(ship, 999) && !done.Is(Guid.NewGuid(), 2000);
        }

        static bool Theirs()
        {
            string[] down = { "Entry", "Flop", "Flip", "Burn" }, not = { "Coast", "InOrbit", "Ready", "Brake", "Down" };
            return down.All(Words.Landing) && !not.Any(Words.Landing);
        }

        /// The first flyby in KSP came home with just under 254 t where Fly home takes 225. The empty weight here is only an example.
        static bool Heavy()
        {
            double push = (225 + 180) * 1.3 * 9.81, over = Words.TooHeavy(push, 9.81, 180, 253.8);
            return Math.Abs(over - 28.8) < 1e-6 && Words.TooHeavy(push, 9.81, 180, 224) == 0 && Words.TooHeavy(0, 9.81, 180, 254) == 0
                && Words.Burn(over).Contains(" 29 t ") && Words.Burn(0) + Words.Ahead(0) == "";
        }

        /// After the trip: whose ship it is, and when it is too heavy to land.
        static bool Ends()
        {
            bool ours = Ours(), theirs = Theirs(), heavy = Heavy();
            if (!ours || !theirs || !heavy)
                Console.WriteLine("after the trip: FAILED (whose {0}, landing {1}, weight {2})", ours, theirs, heavy);
            return ours && theirs && heavy;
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
            Say(p.past ? "Past it and home" : "Home again", homes);
            if (p.past)
                Past(p);
            double worst = Checked.Count > 0 ? Checked.Max(x => Math.Abs(x)) : 0;
            Console.WriteLine("  never braking, back at the planet at km {0}", Spread(outs.Select(x => x.back / 1000).Where(x => !double.IsNaN(x)), "F0"));
            Console.WriteLine("lowest point, worked out step by step instead, is at most {0:F0} m from the plan's ({1} plans)", worst, Checked.Count);
            Console.WriteLine("{0}: {1} of {2} there and back, {3} refused for too little fuel, {4} lost", p.name, count[2], n, count[1], count[0]);
            if (Dropped > 0)
                Console.WriteLine("{0} waits broken off for a reading or two that made no sense", Dropped);
            return !Ends() || Dropped > 0 || count[0] > 0 || worst > (p.past ? 5000 : 300) ? 1 : 0; // a flyby lets every rounding grow at the moon
        }
    }
}
