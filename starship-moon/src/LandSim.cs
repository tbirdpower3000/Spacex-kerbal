// Test flights for the automatic Moon landing, without KSP. The ship here turns as a stiff body, with limited controls,
// late engines, wrong push and wrong ground, none of which the guidance is told.
//   mcs -out:land.exe Descent.cs Planner.cs LandSim.cs && mono land.exe [flights per world] [Mun, Minmus or Moon] [seed]
// Metres, seconds, tonnes, kN, radians.
using System;
using System.Collections.Generic;

namespace StarshipMoon
{
    static class LandSim
    {
        const double G0 = 9.80665, Dt = .04;

        class World
        {
            public string name;
            public Moon moon;
            public double dry, tank, raptors, exhaust, orbitLow, orbitHigh;
        }

        /// How far this flight is from what the guidance believes.
        class Wrong
        {
            public bool blind; // now and then a reading is nonsense
            public double low = -1; // s into coming down upright, for one second: the ground is reported 3 m under the soles
            public double raptors = 1, ring = 1, weakAt; // shares of the push left, and when that starts, s; nobody tells the ship
            public double push = 1, lag = .3, controls = 1, ground; // ground: m between the measured and the real height
        }

        class Result
        {
            public bool down;
            public string why = "";
            public double hit, slide, lean, miss, fuel, left, planned, slope, minutes;
        }

        // sizes and weights: starship-moon/src/figures.py and starship-mod/src/stats.py; planets: mission.py
        static World[] Worlds()
        {
            return new[]
            {
                new World
                {
                    name = "Mun", moon = Make(6.5138398e10, 2e5, 138984.38, 2500),
                    dry = 176.2, tank = 450, raptors = 3 * 1430 + 3 * 1500,
                    exhaust = 343 * G0, orbitLow = 12000, orbitHigh = 60000,
                },
                new World
                {
                    name = "Minmus", moon = Make(1.7658e9, 6e4, 40400, 2000),
                    dry = 176.2, tank = 450, raptors = 3 * 1430 + 3 * 1500,
                    exhaust = 343 * G0, orbitLow = 10000, orbitHigh = 30000,
                },
                new World
                {
                    name = "Moon", moon = Make(4.9048695e12, 1.7374e6, 2360591.5, 4000),
                    dry = 107.4, tank = 1600, raptors = 3 * 2576.8 + 3 * 2696.8,
                    exhaust = 365 * G0, orbitLow = 30000, orbitHigh = 200000,
                },
            };
        }

        static Moon Make(double mu, double radius, double day, double hills)
        {
            Moon m = new Moon { mu = mu, radius = radius, spin = new V3(0, 0, 2 * Math.PI / day), top = hills * .8 };
            m.ground = d => Hills(d * radius, hills);
            return m;
        }

        /// Made-up ground: rolling hills with rougher and smoother regions.
        static double Hills(V3 p, double size)
        {
            double h = 0, big = size * .5, wave = 21000;
            double rough = .5 + .5 * Math.Sin(p.x / 13000 + 1) * Math.Sin(p.y / 17000 + 2) * Math.Cos(p.z / 15000);
            for (int i = 0; i < 6; i++)
            {
                h += big * Math.Sin(p.x / wave + i) * Math.Sin(p.y / wave * 1.1 + 2 * i) * Math.Cos(p.z / wave * .9 + 3 * i);
                big *= .33 * (.4 + .6 * rough);
                wave *= .37;
            }
            return h;
        }

        static double Between(Random r, double a, double b)
        {
            return a + (b - a) * r.NextDouble();
        }

        static Ship Begin(World w, Random r)
        {
            double fuel = w.tank * Between(r, w.name == "Moon" ? .25 : .23, w.name == "Moon" ? .4 : .7);
            double a = w.moon.radius + Between(r, w.orbitLow, w.orbitHigh), low = w.moon.radius + Between(r, w.orbitLow, a - w.moon.radius);
            double tilt = Between(r, 0, Math.PI), turn = Between(r, 0, 6.28);
            V3 x = new V3(1, 0, 0).Turned(new V3(0, 0, turn)), y = new V3(0, Math.Cos(tilt), Math.Sin(tilt)).Turned(new V3(0, 0, turn));
            double speed = Math.Sqrt(w.moon.mu * (2 / a - 2 / (a + low)));
            Ship s = new Ship { r = x * a, v = y * speed, mass = w.dry + fuel, fuel = fuel, feet = 26 };
            s.quick = 2000 / (s.mass * 52 * 52 / 12);
            Orbit.Later(w.moon.mu, ref s.r, ref s.v, Between(r, 0, 3000));
            s.nose = new V3(Between(r, -1, 1), Between(r, -1, 1), Between(r, -1, 1)).Unit;
            s.raptors = new Engines(w.raptors, w.exhaust);
            s.small = new Engines(1800, 325 * G0);
            return s;
        }

        static Wrong Errors(Random r)
        {
            return new Wrong
            {
                push = Between(r, .93, 1.05),
                lag = Between(r, .1, .8),
                controls = Between(r, .6, 1.1),
                ground = Between(r, -8, 8),
                blind = r.Next(4) == 0,
                low = r.Next(4) == 0 ? r.NextDouble() * 25 : -1,
            };
        }

        /// In one flight of three some of the push is missing and nobody says so: from the start, or from some time in the last
        /// five minutes.
        static void Weaken(Random r, Wrong e, double down)
        {
            bool weak = r.Next(3) == 0, late = r.Next(2) == 0;
            double a = Between(r, .5, 1), b = Between(r, .3, 1), when = down - 300 * r.NextDouble();
            if (!weak)
                return;
            e.raptors = a;
            e.ring = b;
            e.weakAt = late ? when : 0;
        }

        static Planner Choose(World w, Ship s, V3 wanted)
        {
            Planner p = new Planner(w.moon, s, wanted, d => d.x > 0);
            while (!p.done)
                p.Work();
            return p;
        }

        // ---- the real ship
        class Craft
        {
            public Ship s;
            public V3 turning; // rad/s
            public double push; // kN now
            public int lit;
            public double switched = 9; // s since the engines were swapped
        }

        static void Turn(Craft c, Order o, Wrong e)
        {
            double inertia = c.s.mass * 52 * 52 / 12;
            double torque = 2000 + (c.lit == 1 ? c.push * .5 * .259 * 20 : 0);
            V3 cross = V3.Cross(c.s.nose, o.nose);
            double angle = c.s.nose.Angle(o.nose);
            V3 to = cross.Mag > 1e-9 ? cross.Unit : V3.Cross(c.s.nose, new V3(.3, .5, .8)).Unit;
            V3 other = V3.Cross(c.s.nose, to);
            double a = Steer.Axis(angle, V3.Dot(c.turning, to), inertia, torque, 2000) * torque / inertia * e.controls;
            double b = Steer.Axis(0, V3.Dot(c.turning, other), inertia, torque, 2000) * torque / inertia * e.controls;
            c.turning = c.turning.Off(c.s.nose) + (to * a + other * b) * Dt;
            c.s.nose = c.s.nose.Turned(c.turning * Dt).Unit;
        }

        static double Left(Craft c, Wrong e)
        {
            return c.s.time < e.weakAt ? 1 : c.lit == 2 ? e.ring : e.raptors;
        }

        static void Fly(World w, Craft c, Order o, Wrong e)
        {
            if (o.engines != c.lit && o.engines != 0)
            {
                c.lit = o.engines;
                c.push = 0;
                c.switched = 0;
            }
            c.switched += Dt;
            Engines k = c.lit == 2 ? c.s.small : c.s.raptors;
            double want = o.engines == 0 || c.switched < .3 || c.s.fuel <= 0 ? 0 : o.throttle * k.thrust * e.push * Left(c, e);
            c.push += (want - c.push) * Math.Min(1, Dt / e.lag);
            Turn(c, o, e);
            V3 a = c.s.nose * (c.push / c.s.mass) - c.s.r.Unit * w.moon.G(c.s.r.Mag);
            c.s.r = c.s.r + c.s.v * Dt + a * (Dt * Dt / 2);
            c.s.v = c.s.v + a * Dt;
            double burn = c.push / k.exhaust * Dt;
            c.s.mass -= burn;
            c.s.fuel -= burn;
            c.s.time += Dt;
        }

        /// upright: s since it began to come down upright.
        static Ship Seen(Ship s, Wrong e, int i, double upright)
        {
            if (e.low >= 0 && upright > e.low && upright < e.low + 1)
                s.above = 3;
            if (e.blind && i % 2500 < 6)
                s.v = new V3(double.NaN, 0, 0);
            return s;
        }

        /// Landing near a wanted place on the path, refusing one far off it, and refusing without the fuel.
        static int Asked(World w)
        {
            Ship s = Begin(w, new Random(11));
            Planner free = Choose(w, s, new V3(0, 0, 0));
            V3 pole = V3.Cross(s.r, s.v).Unit;
            V3 place = free.best.site;
            Planner near = Choose(w, s, place), far = Choose(w, s, (place + pole).Unit);
            Ship dry = s;
            dry.fuel = free.best.fuel * .9;
            Planner none = Choose(w, dry, new V3(0, 0, 0));
            double miss = near.best == null ? 1e9 : near.best.site.Angle(place) * w.moon.radius;
            bool ok = miss < 500 && Land(w, s, near.best, new Wrong()).down && far.best == null && none.best == null;
            Console.WriteLine(w.name + " asked: " + (ok ? "right" : "WRONG") + ", " + miss.ToString("F0") + " m from the place. " + far.why + ". " + none.why);
            return ok ? 0 : 1;
        }

        /// The player moving the spot at some moments of the flight.
        class Moves
        {
            public Random r;
            public double next, last; // s on the ship's clock: the next one, and the end of them
            public readonly int[] answers = new int[6];
            public int landed, lost;
            public double hit, miss, over = -99, under = 99; // the worst landings, and t burnt beyond what was said
            public double most; // m moved at once
            public double left = -1; // t of fuel that was to be left at the ground after the latest move

            public void Add(Moves m, Result o, bool whole)
            {
                for (int i = 0; i < answers.Length; i++)
                    answers[i] += m.answers[i];
                most = Math.Max(most, m.most);
                landed += o.down ? 1 : 0;
                lost += o.down ? 0 : 1;
                if (!o.down)
                    return;
                hit = Math.Max(hit, o.hit);
                miss = Math.Max(miss, o.miss);
                if (!whole || m.left < 0)
                    return;
                double off = m.left - o.left;
                over = Math.Max(over, off);
                under = Math.Min(under, off);
            }
        }

        /// The world with its ground as it lies now.
        static Moon Now(World w, double time)
        {
            V3 turned = w.moon.spin * -time;
            Moon now = new Moon { mu = w.moon.mu, radius = w.moon.radius, spin = w.moon.spin, top = w.moon.top };
            now.ground = d => w.moon.ground(d.Turned(turned));
            return now;
        }

        /// Somewhere else, up to half as far away as the ship is high. One ask in four is much bolder.
        static void Ask(World w, Ship s, Guide g, Plan p, Wrong e, Moves m)
        {
            if (m == null || s.time < m.next || s.time > m.last || g.stage == Stage.Wait && m.r.Next(3) > 0)
                return;
            m.next = s.time + Between(m.r, 2, 60);
            V3 from = p.site.Turned(w.moon.spin * s.time), side = V3.Cross(from, new V3(.3, .5, .8)).Unit.Turned(from * Between(m.r, 0, 6.28));
            double far = Math.Max(40, g.high * (m.r.Next(4) == 0 ? 4 : .5)) * m.r.NextDouble();
            Redirect q = new Redirect(Now(w, s.time), s, g, from, p.siteHeight + e.ground, from + side * (far / w.moon.radius));
            while (q.answer == Answer.Working)
                q.Work();
            m.answers[(int)q.answer]++;
            if (q.answer != Answer.Yes)
                return;
            m.most = Math.Max(m.most, far);
            m.left = s.fuel - q.now.fuel;
            p.site = q.site.Turned(w.moon.spin * -s.time);
            p.siteHeight = q.height;
            g.moved = true;
        }

        static Result Land(World w, Ship start, Plan p, Wrong e, Moves m = null)
        {
            Guide g = new Guide(w.moon, p.burnAt, p.low);
            Craft c = new Craft { s = start };
            Result o = new Result { planned = p.fuel, slope = p.slope };
            double legs = 0, upright = 0;
            for (int i = 0; i < 2000000; i++)
            {
                c.s.site = p.site.Turned(w.moon.spin * c.s.time) * (w.moon.radius + p.siteHeight + e.ground);
                double over = c.s.r.Mag - c.s.feet - w.moon.radius - w.moon.ground(c.s.r.Unit.Turned(w.moon.spin * -c.s.time));
                c.s.above = over < 2000 ? over : 1e9;
                c.s.legsDown = legs > 6;
                c.s.standing = false;
                c.s.quick = 2000 / (c.s.mass * 52 * 52 / 12);
                if (over <= 0)
                    return Touched(w, c, g, o, start, legs);
                Ask(w, c.s, g, p, e, m);
                Order order = g.Step(Seen(c.s, e, i, upright), Dt);
                upright += g.Low ? Dt : 0;
                if (g.stage == Stage.Failed || c.s.fuel <= 0)
                {
                    o.why = g.stage == Stage.Failed ? g.why : "out of fuel";
                    return o;
                }
                legs += order.legs ? Dt : 0;
                if (order.wait > 90)
                {
                    Orbit.Later(w.moon.mu, ref c.s.r, ref c.s.v, 30);
                    c.s.time += 30;
                    continue;
                }
                Fly(w, c, order, e);
            }
            o.why = "never came down";
            return o;
        }

        /// A landing stopped after so many seconds, and the way back up.
        class Back
        {
            public bool up;
            public Stage from;
            public string why = "";
            public double fuel, said, least = 1e9, low, high, began, along;
        }

        static void Note(Back o, Ascent a, double over, double burnt)
        {
            o.least = Math.Min(o.least, over);
            o.fuel = burnt;
            o.low = a.low;
            o.high = a.high;
            o.why = a.why;
            o.up = a.way == Way.Orbit;
        }

        static Back Up(World w, Ship start, Plan p, Wrong e, double after, Moves m)
        {
            Guide g = new Guide(w.moon, p.burnAt, p.low);
            Ascent a = null;
            Craft c = new Craft { s = start };
            Back o = new Back();
            double legs = 0, had = 0;
            V3 plane = V3.Cross(start.r, start.v);
            for (int i = 0; i < 2000000; i++)
            {
                c.s.site = p.site.Turned(w.moon.spin * c.s.time) * (w.moon.radius + p.siteHeight + e.ground);
                double over = c.s.r.Mag - c.s.feet - w.moon.radius - w.moon.ground(c.s.r.Unit.Turned(w.moon.spin * -c.s.time));
                c.s.above = over < 2000 || a != null ? over : 1e9;
                c.s.legsDown = legs > 6;
                c.s.quick = 2000 / (c.s.mass * 52 * 52 / 12);
                if (a == null && c.s.time - start.time > after)
                {
                    Moon now = Now(w, c.s.time);
                    a = new Ascent(now, plane, g.meter, g.weak);
                    o.from = g.stage;
                    o.began = over;
                    o.along = g.along;
                    o.said = Ascent.Need(now, c.s);
                    had = c.s.fuel;
                    m = null;
                }
                if (over <= 0 || c.s.fuel <= 0)
                {
                    o.why = over > 0 ? "out of fuel" : a == null ? "down already" : "hit the ground, " + a.way;
                    return o;
                }
                Ask(w, c.s, g, p, e, m);
                Order order = a == null ? g.Step(c.s, Dt) : a.Step(Seen(c.s, e, i, -1));
                legs += order.legs ? Dt : 0;
                if (a != null)
                {
                    Note(o, a, over, had - c.s.fuel);
                    if (a.way >= Way.Orbit)
                        return o;
                }
                if (order.wait > 90)
                {
                    Orbit.Later(w.moon.mu, ref c.s.r, ref c.s.v, 30);
                    c.s.time += 30;
                    continue;
                }
                Fly(w, c, order, e);
            }
            o.why = "never got there";
            return o;
        }

        static Redirect Answered(Moon w, Ship s, Plan p, V3 to)
        {
            Redirect q = new Redirect(w, s, new Guide(w, p.burnAt, p.low), p.site, p.siteHeight, to);
            while (q.answer == Answer.Working)
                q.Work();
            return q;
        }

        /// The same spot again costs next to nothing. A place far beside the orbit, a steep hill and too little fuel are refused.
        /// A line of sight finds the spot.
        static int Refusals(World w)
        {
            Ship s = Begin(w, new Random(11));
            Plan p = Choose(w, s, new V3(0, 0, 0)).best;
            Redirect same = Answered(w.moon, s, p, p.site), far = Answered(w.moon, s, p, V3.Cross(s.r, s.v));
            Ship dry = s;
            dry.fuel = same.now.fuel * 1.05;
            Moon hill = Now(w, 0);
            V3 level = V3.Cross(p.site, new V3(.3, .5, .8)).Unit;
            hill.ground = d => w.moon.ground(d) + .3 * V3.Dot(d - p.site, level) * w.moon.radius;
            V3 eye = (p.site + level * .01).Unit * (w.moon.radius + 9000), seen, spot = p.site * (w.moon.radius + p.siteHeight);
            bool found = Sight.Hit(w.moon, eye, (spot - eye).Unit, out seen) && seen.Angle(p.site) * w.moon.radius < 5;
            bool ok = found && same.answer == Answer.Yes && Math.Abs(same.Extra) < 1 && far.answer != Answer.Yes
                && Answered(w.moon, dry, p, p.site).answer == Answer.Dry && Answered(hill, s, p, p.site).answer == Answer.Steep;
            Console.WriteLine(w.name + " moves refused: " + (ok ? "right" : "WRONG " + found + " " + same.answer + " " + same.Extra + " " + far.answer));
            return ok ? 0 : 1;
        }

        static Moves Wander(Ship s, Plan p, int seed)
        {
            Random r = new Random(seed);
            return new Moves { r = r, next = s.time + p.takes - 500 * r.NextDouble(), last = s.time + p.takes * 2 };
        }

        /// Landings in which the spot is moved again and again. Every move the guide agrees to must end in a landing.
        static int Moved(World w, int flights, int seed)
        {
            Random r = new Random(seed);
            Moves sum = new Moves();
            for (int i = 0; i < flights; i++)
            {
                Ship s = Begin(w, r);
                Wrong e = Errors(r);
                Planner p = Choose(w, s, new V3(0, 0, 0));
                if (p.best == null)
                    continue;
                Weaken(r, e, s.time + p.best.takes);
                Moves m = Wander(s, p.best, seed + i);
                Result o = Land(w, s, p.best, e, m);
                sum.Add(m, o, e.raptors + e.ring == 2);
                if (!o.down)
                    Console.WriteLine("  " + i + " " + Say(o) + ", engines at " + e.raptors.ToString("F2") + " and " + e.ring.ToString("F2"));
            }
            int[] n = sum.answers;
            string a = "{0} moved: {1} landed, {2} lost. Moves: {3} taken, up to {4:F0} m; {5} out of reach, {6} too steep, {7} too late, {8} too dear.";
            string b = " Worst: {0:F1} m/s down, {1:F0} m off. Fuel with whole engines {2:F1} to {3:F1} t more than said at the last move";
            Console.WriteLine(string.Format(a, w.name, sum.landed, sum.lost, n[(int)Answer.Yes], sum.most, n[(int)Answer.Far],
                n[(int)Answer.Steep], n[(int)Answer.Late], n[(int)Answer.Dry]) + string.Format(b, sum.hit, sum.miss, sum.under, sum.over));
            return sum.lost;
        }

        static int Aborts(World w, int flights, int seed, bool moving)
        {
            Random r = new Random(seed);
            int lost = 0, dry = 0, done = 0;
            double more = -99, least = 1e9;
            for (int i = 0; i < flights; i++)
            {
                Ship s = Begin(w, r);
                Wrong e = Errors(r);
                Planner p = Choose(w, s, new V3(0, 0, 0));
                double share = r.NextDouble(), last = r.Next(4) == 0 ? 1e9 : 350;
                if (p.best == null)
                    continue;
                Weaken(r, e, s.time + p.best.takes);
                double first = Math.Max(p.best.burnAt - s.time - 20, p.best.takes - last);
                Back b = Up(w, s, p.best, e, first + (p.best.takes - first) * share, moving ? Wander(s, p.best, seed + i) : null);
                if (b.why == "down already" || b.began < 1)
                    continue;
                if (b.why == "out of fuel")
                    dry++;
                else if (!b.up)
                    lost++;
                if (!b.up)
                {
                    string text = "  {0} LOST from {1}, {2:F0} m up, {3:F0} m/s along: {4}. {5:F0} t burnt, {6:F0} said, orbit {7:F0} by {8:F0}";
                    Console.WriteLine(string.Format(text, i, b.from, b.began, b.along, b.why, b.fuel, b.said, b.low, b.high));
                    continue;
                }
                done++;
                more = Math.Max(more, (b.fuel / b.said - 1) * 100);
                least = b.began > 300 ? Math.Min(least, b.least) : least;
            }
            string sum = "{0} aborts" + (moving ? " after moving the spot" : "") + ": {1} back in orbit, {2} ran dry, {3} lost. "
                + "Those begun above 300 m never came closer than {4:F0} m to the ground, {5:F0} % more fuel than said";
            Console.WriteLine(string.Format(sum, w.name, done, dry, lost, least, more));
            return lost;
        }

        // ---- liftoff from the ground
        class Rise
        {
            public int up, lost;
            public double tilt, over = -99, under = 99; // rad from the plane wanted; % more fuel than said; m/s sideways at 100 m
        }

        static Craft Standing(World w, Random r)
        {
            double fuel = w.tank * (w.name == "Minmus" ? .1 : .25) * (1 + r.NextDouble());
            double lat = Math.Asin(Between(r, -.9, .9)), lon = Between(r, 0, 6.28);
            V3 n = new V3(Math.Cos(lat) * Math.Cos(lon), Math.Cos(lat) * Math.Sin(lon), Math.Sin(lat));
            Ship s = new Ship { mass = w.dry + fuel, fuel = fuel, feet = 26, standing = true, legsDown = true };
            s.r = n * (w.moon.radius + w.moon.ground(n) + s.feet);
            s.v = V3.Cross(w.moon.spin, s.r);
            s.nose = (n + V3.Cross(n, new V3(.3, .5, .8)).Unit * Between(r, -.1, .1)).Unit;
            s.raptors = new Engines(w.raptors, w.exhaust);
            s.small = new Engines(1800, 325 * G0);
            s.quick = 2000 / (s.mass * 52 * 52 / 12);
            return new Craft { s = s };
        }

        /// The ground holds the ship up until the engines do.
        static void Held(World w, Craft c, double over)
        {
            V3 up = c.s.r.Unit, ground = V3.Cross(w.moon.spin, c.s.r);
            c.s.standing = over <= .01 && V3.Dot(c.s.v, up) <= .01;
            if (!c.s.standing)
                return;
            c.s.v = ground;
            c.s.r = c.s.r - up * over;
            c.turning = new V3(0, 0, 0);
        }

        static int Liftoffs(World w, int flights, int seed)
        {
            Random r = new Random(seed);
            Rise sum = new Rise();
            for (int i = 0; i < flights; i++)
            {
                Craft c = Standing(w, r);
                Wrong e = Errors(r);
                Weaken(r, e, 300);
                V3 up = c.s.r.Unit, side = V3.Cross(up, new V3(.3, .5, .8)).Unit.Turned(up * Between(r, 0, 6.28));
                // a third go into the plane of another ship's orbit, up to 11 degrees off overhead
                V3 aim = i % 3 == 0 ? (side + up * Between(r, -.2, .2)).Unit : Liftoff.Against(w.moon, up);
                Liftoff before = new Liftoff(w.moon, c.s, aim);
                while (!before.done)
                    before.Work();
                if (!Risen(w, c, e, aim, before.fuel, sum))
                    sum.lost++;
            }
            string a = "{0} liftoffs: {1} in orbit, {2} lost. Worst: {3:F1} deg from the nearest plane,"
                + " fuel with whole engines {4:F0} to {5:F0} % more than said";
            Console.WriteLine(string.Format(a, w.name, sum.up, sum.lost, sum.tilt * 57.3, sum.under, sum.over));
            return sum.lost;
        }

        static bool Risen(World w, Craft c, Wrong e, V3 aim, double said, Rise sum)
        {
            Ascent a = new Ascent(Now(w, 0), aim, new Meter(w.moon));
            double had = c.s.fuel, least = Math.Asin(Math.Min(1, Math.Abs(V3.Dot(aim, c.s.r.Unit))));
            bool off = false;
            for (int i = 0; i < 1000000; i++)
            {
                double over = c.s.r.Mag - c.s.feet - w.moon.radius - w.moon.ground(c.s.r.Unit.Turned(w.moon.spin * -c.s.time));
                off |= over > 20;
                if (!off)
                    Held(w, c, over);
                c.s.above = over;
                c.s.quick = 2000 / (c.s.mass * 52 * 52 / 12);
                Order order = a.Step(Seen(c.s, e, i, -1));
                if (off && over <= 0 || c.s.fuel <= 0 || a.way == Way.Failed || i > 200000)
                {
                    string rest = ", fuel " + c.s.fuel.ToString("F0") + ", said " + said.ToString("F0");
                    Console.WriteLine("  LOST " + a.way + " " + over.ToString("F0") + " m up, " + a.why + rest);
                    return false;
                }
                if (a.way == Way.Orbit)
                    break;
                if (order.wait > 90)
                {
                    Orbit.Later(w.moon.mu, ref c.s.r, ref c.s.v, 30);
                    c.s.time += 30;
                    continue;
                }
                Fly(w, c, order, e);
            }
            sum.up++;
            sum.tilt = Math.Max(sum.tilt, V3.Cross(c.s.r, c.s.v).Angle(aim) - least);
            double more = ((had - c.s.fuel) / said - 1) * 100;
            if (e.raptors + e.ring < 2)
                return true;
            sum.over = Math.Max(sum.over, more);
            sum.under = Math.Min(sum.under, more);
            return true;
        }

        static Result Touched(World w, Craft c, Guide g, Result o, Ship start, double legs)
        {
            V3 up = c.s.r.Unit, v = c.s.v - V3.Cross(w.moon.spin, c.s.r);
            o.hit = -V3.Dot(v, up);
            o.slide = v.Off(up).Mag;
            o.lean = c.s.nose.Angle(up) * 57.3;
            o.miss = g.off;
            o.fuel = start.fuel - c.s.fuel;
            o.left = c.s.fuel;
            o.minutes = c.s.time / 60;
            o.down = o.hit < 2.5 && o.slide < 1 && o.lean < 4 && o.miss < 40 && legs > 6;
            o.why = o.down ? "" : "bad touchdown in " + g.stage;
            return o;
        }

        static string Say(Result o)
        {
            string how = string.Format("{0:F1} m/s down, {1:F2} aside, {2:F1} deg lean, {3:F0} m off", o.hit, o.slide, o.lean, o.miss);
            string cost = string.Format("{0:F0} t burnt ({1:F0} planned), slope {2:F1} deg, {3:F0} min", o.fuel, o.planned, o.slope * 57.3, o.minutes);
            return (o.down ? "landed: " : "LOST: ") + how + ", " + cost + " " + o.why;
        }

        static int Series(World w, int flights, int seed)
        {
            Random r = new Random(seed);
            int lost = 0, refused = 0;
            double hit = 0, miss = 0, lean = 0, over = -99;
            for (int i = 0; i < flights; i++)
            {
                Ship s = Begin(w, r);
                Wrong e = Errors(r);
                Planner p = Choose(w, s, new V3(0, 0, 0));
                if (p.best == null)
                {
                    refused++;
                    Console.WriteLine("  " + i + " refused: " + p.why);
                    continue;
                }
                Weaken(r, e, s.time + p.best.takes);
                Result o = Land(w, s, p.best, e);
                if (!o.down)
                {
                    lost++;
                    Console.WriteLine("  " + i + " " + Say(o));
                }
                else
                {
                    hit = Math.Max(hit, o.hit);
                    miss = Math.Max(miss, o.miss);
                    lean = Math.Max(lean, o.lean);
                    over = Math.Max(over, (o.fuel / o.planned - 1) * 100);
                }
                if (i == 0)
                    Console.WriteLine("  first: " + Say(o));
            }
            string sum = string.Format("{0}: {1} of {2} landed, {3} refused.", w.name, flights - lost - refused, flights, refused);
            string worst = string.Format(" Worst: {0:F1} m/s down, {1:F1} deg lean, {2:F0} m off, {3:F0} % more fuel than planned", hit, lean, miss, over);
            Console.WriteLine(sum + worst);
            return lost;
        }

        /// The orbit sums against answers known another way.
        static int Sums(World w)
        {
            Ship s = Begin(w, new Random(3));
            V3 r = s.r, v = s.v, r2 = s.r, v2 = s.v;
            for (int i = 0; i < 100000; i++)
            {
                V3 a = r.Unit * -w.moon.G(r.Mag);
                r = r + v * .01 + a * .00005;
                v = v + (a + r.Unit * -w.moon.G(r.Mag)) * .005;
            }
            Orbit.Later(w.moon.mu, ref r2, ref v2, 1000);
            double low = w.moon.radius + 9000;
            double cut = Orbit.Braking(w.moon.mu, s.r, s.v, low), got = Orbit.Lowest(w.moon.mu, s.r, s.v - s.v.Unit * cut);
            bool ok = (r - r2).Mag < 1 && Math.Abs(got - low) < 1;
            Console.WriteLine(w.name + " sums: " + (ok ? "right" : "WRONG " + (r - r2).Mag + " " + (got - low)));
            return ok ? 0 : 1;
        }

        /// Landings that come in high, as into a deep basin behind mountains.
        static int High(World w, int flights, int seed)
        {
            int lost = 0;
            foreach (double over in new double[] { 5000, 9000 })
            {
                w.moon.over = over;
                Console.Write("from " + over + " m higher, ");
                lost += Series(w, flights, seed);
            }
            w.moon.over = 0;
            return lost;
        }

        static int All(World w, int flights, int seed)
        {
            return Sums(w) + Liftoffs(w, flights, seed + 5) + Asked(w) + Refusals(w) + High(w, Math.Max(3, flights / 10), seed + 2)
                + Aborts(w, flights, seed + 1, false)
                + Aborts(w, Math.Max(10, flights / 3), seed + 3, true) + Moved(w, Math.Max(10, flights / 3), seed + 4) + Series(w, flights, seed);
        }

        static int Main(string[] a)
        {
            int flights = a.Length > 0 ? int.Parse(a[0]) : 100, bad = 0;
            foreach (World w in Worlds())
                if (a.Length < 2 || a[1] == w.name)
                    bad += All(w, flights, a.Length > 2 ? int.Parse(a[2]) : 7);
            return bad == 0 ? 0 : 1;
        }
    }
}
