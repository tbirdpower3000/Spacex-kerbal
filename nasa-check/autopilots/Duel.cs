// The same Moon landing flown by two autopilots: ours (Descent.cs) and Apollo's (Apollo.cs).
//   mcs -out:duel.exe Descent.cs Apollo.cs Duel.cs && mono duel.exe [flights] [folder for the paths] [one series]
// Metres, seconds, tonnes, kN, radians. Flown outside KSP.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace StarshipMoon
{
    static class Duel
    {
        const double G0 = 9.80665, Dt = .04;

        class Craft
        {
            public string name;
            public double dry, fuel, feet, inertia, torque, swing; // inertia: m2 per tonne. swing: m from the engines to the middle
            public Engines main, small;
            public bool eagle;
        }

        class Wrong
        {
            public double push = 1, lag = .3, controls = 1, ground, range, fast, high, sink, heavy = 1;
        }

        class Result
        {
            public bool down;
            public string why = "";
            public double hit, slide, lean, miss, fuel, dv, time, atStart;
            public string path = "";
        }

        static readonly Moon Luna = new Moon
        {
            mu = 4.9048695e12, radius = 1.7374e6, spin = new V3(0, 0, 2 * Math.PI / 2360591.5), ground = d => 0,
        };

        // Starship: starship-moon/src/figures.py. Eagle: Luminary 099 pad loads (mass, thrust), DPS 311 s (published),
        // the rest estimated
        static Craft Starship()
        {
            return new Craft
            {
                name = "starship", dry = 107.4, fuel = 520, feet = 26, inertia = 52 * 52 / 12.0, torque = 2000, swing = 20,
                main = new Engines(3 * 2576.8 + 3 * 2696.8, 365 * G0), small = new Engines(1800, 325 * G0),
            };
        }

        static Craft Eagle()
        {
            Engines dps = new Engines(46.706, 311 * G0);
            return new Craft
            {
                name = "eagle", dry = 6.9, fuel = 8.2, feet = 3.5, inertia = 1.7, torque = 3, main = dps, small = dps, eagle = true,
            };
        }

        /// Both start in the same round orbit, 111 km up (Apollo 11's). Each lowers it in its own way: low is the height of
        /// its lowest point over the spot, before is how far before the spot that point lies.
        static Ship Begin(Craft k, Wrong e, double low, double before)
        {
            double far = Luna.radius + 111000, rate = Math.Sqrt(Luna.mu / (far * far * far));
            double half = Math.PI * Math.Sqrt(Math.Pow((far + Luna.radius + low) / 2, 3) / Luna.mu);
            double angle = Luna.spin.Mag * (BurnAt + half) - before / Luna.radius - Math.PI - rate * BurnAt;
            V3 up = new V3(Math.Cos(angle), Math.Sin(angle), 0), on = V3.Cross(Luna.spin.Unit, up);
            Ship s = new Ship { r = up * (far + e.high) + on * e.range, v = on * (rate * far + e.fast) - up * e.sink };
            s.nose = s.v.Unit * -1;
            s.fuel = k.fuel;
            s.mass = (k.dry + k.fuel) * e.heavy;
            s.feet = k.feet;
            s.raptors = k.main;
            s.small = k.small;
            return s;
        }

        const double BurnAt = 120; // s, the middle of the burn that lowers the orbit
        const double View = 560000; // m from the spot: from here on the flight is written down and timed
        static double oursLow = Luna.radius * .001 + 4000; // our planner's rule, with ground 4 km higher on the way

        class Body
        {
            public Ship s;
            public V3 turning;
            public double push, switched = 9, ordered;
            public int lit;
        }

        /// How hard the ship's own controls push, -1 to 1: as Steer.Axis in Descent.cs of pull request 29, kept here so that
        /// both autopilots fly the same ship whatever happens to that file.
        static double Controls(double error, double rate, double inertia, double torque, double sure)
        {
            double quick = torque / inertia, stop = Math.Sqrt(Math.Min(torque, sure) / inertia * Math.Abs(error));
            double linear = Math.Min(.8, 3 * Math.Sqrt(quick)) * Math.Abs(error);
            double want = Math.Sign(error) * Math.Min(.25, Math.Min(stop, linear));
            return Steer.Limit((want - rate) / (.4 * quick), -1, 1);
        }

        static void Turn(Craft k, Body c, Order o, Wrong e)
        {
            double inertia = c.s.mass * k.inertia;
            double torque = k.torque + (c.lit == 1 ? c.push * .5 * .259 * k.swing : 0);
            V3 cross = V3.Cross(c.s.nose, o.nose);
            double angle = c.s.nose.Angle(o.nose);
            V3 to = cross.Mag > 1e-9 ? cross.Unit : V3.Cross(c.s.nose, new V3(.3, .5, .8)).Unit;
            V3 other = V3.Cross(c.s.nose, to);
            double a = Controls(angle, V3.Dot(c.turning, to), inertia, torque, k.torque) * torque / inertia * e.controls;
            double b = Controls(0, V3.Dot(c.turning, other), inertia, torque, k.torque) * torque / inertia * e.controls;
            c.turning = c.turning.Off(c.s.nose) + (to * a + other * b) * Dt;
            c.s.nose = c.s.nose.Turned(c.turning * Dt).Unit;
        }

        /// One step of flight. Returns the speed the engines gave, m/s.
        static double Fly(Craft k, Body c, Order o, Wrong e)
        {
            if (o.engines != c.lit && o.engines != 0)
            {
                c.switched = k.eagle && c.lit != 0 ? 9 : 0;
                c.push = k.eagle ? c.push : 0;
                c.lit = o.engines;
            }
            c.switched += Dt;
            Engines n = c.lit == 2 ? c.s.small : c.s.raptors;
            bool off = o.engines == 0 || c.switched < .3 || c.s.fuel <= 0;
            c.ordered = off ? 0 : o.throttle * n.thrust;
            c.push += (c.ordered * e.push - c.push) * Math.Min(1, Dt / e.lag);
            Turn(k, c, o, e);
            double gain = c.push / c.s.mass;
            V3 a = c.s.nose * gain - c.s.r.Unit * Luna.G(c.s.r.Mag);
            c.s.r = c.s.r + c.s.v * Dt + a * (Dt * Dt / 2);
            c.s.v = c.s.v + a * Dt;
            double burn = c.push / n.exhaust * Dt;
            c.s.mass -= burn;
            c.s.fuel -= burn;
            c.s.time += Dt;
            return gain * Dt;
        }

        static string F(double x, int n)
        {
            return Math.Round(x, n).ToString(CultureInfo.InvariantCulture);
        }

        static Result Land(Craft k, Wrong e, Func<Pilot> make, bool keep)
        {
            Pilot p = make();
            Body c = new Body { s = Begin(k, e, p.Low, p.Before) };
            Result o = new Result();
            V3 spot = new V3(1, 0, 0);
            double legs = 0, start = c.s.fuel, began = -1;
            int shown = 0;
            var lines = new List<string>();
            for (int i = 0; i < 120000; i++)
            {
                c.s.site = spot.Turned(Luna.spin * c.s.time) * (Luna.radius + e.ground);
                double over = c.s.r.Mag - c.s.feet - Luna.radius;
                c.s.above = over < 2000 ? over : 1e9;
                c.s.legsDown = legs > 6;
                c.s.quick = k.torque / (c.s.mass * k.inertia);
                V3 up = c.s.r.Unit, v = c.s.v - V3.Cross(Luna.spin, c.s.r);
                double lean = c.s.nose.Angle(up) * 57.29578, off = up.Angle(c.s.site.Unit) * Luna.radius;
                double side = up.Off(c.s.site.Unit).Mag > 0 && V3.Dot(V3.Cross(up, c.s.site.Unit), Luna.spin) < 0 ? 1 : -1;
                if (began < 0 && c.s.time > 1000 && off < View)
                {
                    began = c.s.time;
                    shown = 0;
                }
                if (keep && began >= 0 && (shown++ % 25 == 0 || over <= 0))
                    lines.Add("[" + string.Join(",", F(c.s.time - began, 2), F(side * off, 1), F(over, 1), F(v.Off(up).Mag, 2), F(-V3.Dot(v, up), 2), F(V3.Dot(c.s.nose, V3.Cross(Luna.spin, up)) < 0 ? -lean : lean, 1), F(c.push, 1), F(start - c.s.fuel, 3), "\"" + p.Name() + "\"") + "]");
                if (over <= 0)
                {
                    o.hit = -V3.Dot(v, up);
                    o.slide = v.Off(up).Mag;
                    o.lean = lean;
                    o.miss = off;
                    o.fuel = start - c.s.fuel;
                    o.time = c.s.time - began;
                    o.down = o.hit < 2.5 && o.slide < 1.2 && o.lean < 6 && o.miss < 100;
                    o.why = o.down ? "" : "bad touchdown";
                    o.path = string.Join(",\n", lines);
                    return o;
                }
                Order order = p.Go(c.s, c.ordered > 0 ? c.push / c.ordered : 0);
                if (p.Failed() != "" || c.s.fuel <= 0)
                {
                    o.why = c.s.fuel <= 0 ? "out of fuel" : p.Failed();
                    return o;
                }
                legs += order.legs ? Dt : 0;
                if (o.atStart == 0 && began >= 0 && order.engines != 0)
                    o.atStart = off;
                if (order.wait > 90 && off > View + 60000)
                {
                    Orbit.Later(Luna.mu, ref c.s.r, ref c.s.v, 30);
                    c.s.time += 30;
                    continue;
                }
                o.dv += Fly(k, c, order, e);
            }
            o.why = "never came down";
            return o;
        }

        abstract class Pilot
        {
            public abstract Order Go(Ship s, double pushed);
            public abstract string Name();
            public abstract string Failed();
            public double Low, Before;
        }

        class Ours : Pilot
        {
            readonly Guide g;

            public Ours(double brake)
            {
                Low = oursLow;
                Before = brake / 2; // the planner's rule
                g = new Guide(Luna, BurnAt, Luna.radius + Low);
            }

            public override Order Go(Ship s, double pushed)
            {
                return g.Step(s, Dt);
            }

            public override string Name()
            {
                return g.stage.ToString();
            }

            public override string Failed()
            {
                return g.stage == Stage.Failed ? g.why : "";
            }
        }

        class Nasa : Pilot
        {
            public readonly Apollo g;
            Guide lower = new Guide(Luna, BurnAt, Luna.radius + 15240); // lowers the orbit as ours does, to Apollo's height

            public void LowerTo(double low)
            {
                lower = new Guide(Luna, BurnAt, Luna.radius + low);
            }

            public Nasa(bool eagle, double ignite)
            {
                Low = 15240;
                Before = ignite;
                g = new Apollo(Luna, ignite) { eagle = eagle };
            }

            public override Order Go(Ship s, double pushed)
            {
                return lower.stage < Stage.Coast ? lower.Step(s, Dt) : g.Step(s, pushed);
            }

            public override string Name()
            {
                return "P" + g.program;
            }

            public override string Failed()
            {
                return "";
            }
        }

        static double Between(Random r, double a, double b)
        {
            return a + (b - a) * r.NextDouble();
        }

        /// The Eagle's engine was known to about 1.5 % (our estimate); our Starship tests use a wider -7 to +5 %.
        static Wrong Errors(Random r, bool eagle)
        {
            double push = r.NextDouble();
            return new Wrong
            {
                push = eagle ? .985 + .03 * push : .93 + .12 * push, lag = Between(r, .1, .8), controls = Between(r, .6, 1.1), ground = Between(r, -8, 8),
                range = Between(r, -3000, 3000), fast = Between(r, -2, 2), high = Between(r, -500, 500), sink = Between(r, -2, 2),
                heavy = Between(r, .99, 1.01),
            };
        }

        static string Say(Result o)
        {
            string a = string.Format("{0:F2} down {1:F2} aside {2:F1} deg {3:F1} m off", o.hit, o.slide, o.lean, o.miss);
            return (o.down ? "landed " : "LOST ") + a + string.Format(", {0:F1} t, {1:F0} m/s, {2:F0} s, lit at {3:F0} km {4}", o.fuel, o.dv, o.time, o.atStart / 1000, o.why);
        }

        static string only = "";

        /// What one wrong thing at a time does: fuel in tonnes and metres from the spot, at both ends of its range.
        static void Spread(Craft k, Func<Pilot> make)
        {
            Result zero = Land(k, new Wrong(), make, false);
            Action<string, Wrong, Wrong> say = (what, a, b) =>
            {
                Result x = Land(k, a, make, false), y = Land(k, b, make, false);
                Console.WriteLine(string.Format("   {0}: fuel {1:+0.00;-0.00} to {2:+0.00;-0.00} t, miss {3:F1} to {4:F1} m", what, x.fuel - zero.fuel, y.fuel - zero.fuel, x.miss, y.miss));
            };
            say("push -7 to +5 %", new Wrong { push = .93 }, new Wrong { push = 1.05 });
            say("push -1.5 to +1.5 %", new Wrong { push = .985 }, new Wrong { push = 1.015 });
            say("mass -1 to +1 %", new Wrong { heavy = .99 }, new Wrong { heavy = 1.01 });
            say("start 3 km early to late", new Wrong { range = -3000 }, new Wrong { range = 3000 });
            say("speed -2 to +2 m/s", new Wrong { fast = -2 }, new Wrong { fast = 2 });
            say("height -500 to +500 m", new Wrong { high = -500 }, new Wrong { high = 500 });
            say("ground -8 to +8 m", new Wrong { ground = -8 }, new Wrong { ground = 8 });
            say("engine lag .1 to .8 s", new Wrong { lag = .1 }, new Wrong { lag = .8 });
        }

        static void Series(string name, Craft k, Func<Pilot> make, int flights, string folder)
        {
            if (only != "" && only != name)
                return;
            Result one = Land(k, new Wrong(), make, true);
            Console.WriteLine(name + ": " + Say(one));
            if (folder != "")
                File.WriteAllText(Path.Combine(folder, name + ".json"), "[" + one.path + "]");
            Spread(k, make);
            Random r = new Random(99);
            var rows = new List<string>();
            int lost = 0;
            for (int i = 0; i < flights; i++)
            {
                Result o = Land(k, Errors(r, k.eagle), make, false);
                if (!o.down && lost++ < 3)
                    Console.WriteLine("   " + i + " " + Say(o));
                rows.Add("[" + string.Join(",", o.down ? "1" : "0", F(o.fuel, 3), F(o.dv, 2), F(o.miss, 2), F(o.hit, 3), F(o.slide, 3), F(o.lean, 2), F(o.time, 1)) + "]");
            }
            if (folder != "")
                File.WriteAllText(Path.Combine(folder, name + "-many.json"), "[" + string.Join(",", rows) + "]");
            Console.WriteLine("   " + (flights - lost) + " of " + flights + " landed");
        }

        /// Apollo's law on the targets a hard-braking Starship needs: the same high gate, reached at 9.6 m/s2.
        static Target Hard()
        {
            const double after = 8, pull = 9.6;
            double rise = 1.0;
            // the state at high gate, carried on for a few seconds more so that the curve isn't used right at its end
            return new Target
            {
                x = 2337 - 43 * after + rise * after * after / 2, vx = -43 + rise * after, ax = rise,
                z = -8057 + 157 * after - pull * after * after / 2, vz = 157 - pull * after, az = -pull, jz = 0, end = after, guess = -200,
            };
        }

        static int Main(string[] a)
        {
            int flights = a.Length > 0 ? int.Parse(a[0]) : 100;
            string folder = a.Length > 1 ? a[1] : "";
            only = a.Length > 2 ? a[2] : "";
            oursLow = a.Length > 3 ? double.Parse(a[3]) : oursLow;
            const double lit = 438500; // about where the pad loads of Apollo 11 start the engine
            Series("eagle-apollo", Eagle(), () => new Nasa(true, lit), flights, folder);
            Series("eagle-ours", Eagle(), () => new Ours(Luna.mu / Luna.radius / (2 * .8 * 46.706 / 15.1)), flights, folder);
            Series("starship-apollo", Starship(), () => new Nasa(false, lit), flights, folder);
            Series("starship-ours", Starship(), () => new Ours(Luna.mu / Luna.radius / (2 * .8 * Guide.Hard)), flights, folder);
            Func<Pilot> tuned = () =>
            {
                Nasa n = new Nasa(false, 156000);
                n.g.brake = Hard();
                n.Low = oursLow;
                n.LowerTo(oursLow);
                return n;
            };
            Series("starship-apollo-tuned", Starship(), tuned, flights, folder);
            return 0;
        }
    }
}
