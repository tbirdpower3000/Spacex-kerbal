// Flies the trip: waits, burns, corrects on the way and brakes at the other end. Plain maths, no KSP, so the same code flies in
// the game and in the test flights (TripSim.cs).
// Steering is the way Apollo did it: every moment it works out the speed still to be gained, points there and burns until nothing
// is left. Every two seconds the path itself is worked out again
// from where the ship is, so a late start or weak engines correct themselves.
using System;
using StarshipRefuel;

namespace StarshipTrip
{
    public enum Stage
    {
        Wait, // in orbit, until the burn
        Burn, // leaving
        Coast, // on the way
        Fix, // a small correction
        Brake, // waiting to brake at the lowest point, and braking
        Dips, // the same by dips into the air (Down.cs)
        There,
        Failed,
    }

    /// What the guidance is told at every step.
    public struct Reading
    {
        public State s;
        public V3 nose, belly; // belly: where the tiles face
        public double slow; // m/s2, what the air takes, as the ship feels it
        public double hot; // the hottest part, as a share of its limit
        public double mass, fuel; // t
        public double thrust; // kN, all the engines it may use
        public double exhaust; // m/s
        public bool rails; // KSP moves it along its orbit, as in time warp
        public bool spins; // KSP turns its axes with the planet here, so in time warp the ship doesn't keep the way it points
    }

    /// What it asks for.
    public struct Order
    {
        public bool point; // turn the nose to aim
        public V3 aim;
        public V3 belly; // where the tiles should face; 0: anywhere
        public bool brisk; // in the air, but time may run up to 4 times as fast
        public double push; // m/s2
        public double free; // s, game time: nothing to do until then, so time warp is fine. 0: no time warp
    }

    /// A wait for a burn. The ship turns first, because it can't turn in time warp, and then time may run fast until shortly before the
    /// engines start.
    public class Turned
    {
        public const double Early = 45; // s before the engines start, where the wait ends. The owner's figure, the same in all our systems
        const double Slow = 300; // s it is given to turn
        const double Later = 150; // s before the engines start, where the wait ends for a ship that may still have to turn then
        double since = -1;
        bool yes, tired;

        public void Again()
        {
            since = -1;
            yes = tired = false;
        }

        public bool Yes
        {
            get { return yes; }
        }

        /// Until when time may run fast, s of game time, or 0. off: rad between the nose and where it has to point when the engines start.
        public double Free(Reading a, double off, double straight, double start)
        {
            since = since < 0 ? a.s.t : since;
            yes |= off < straight;
            tired |= !yes && a.s.t > since + Slow;
            double end = start - (yes && !a.spins ? Early : Later);
            return (yes || tired) && a.s.t < end ? end : 0;
        }
    }

    public class Guide
    {
        public const double Hard = 25; // m/s2, the hardest push asked for
        const double Turn = 150; // s a ship is given to turn
        const double Straight = .05; // rad from the wanted direction where the engines may push
        const double Rough = .3; // the same when the engines push it out of the air
        const double Ease = 1.5; // s, over which a burn fades out
        const double Closing = 8; // m/s: from here on the path stays as it is
        const double Behind = .7; // share of the turn round the planet in the rest of a burn that the nose stays behind
        const double Leaning = .5; // rad, the most of it
        const double Small = 2; // m/s: from here on the ship keeps its direction
        const double Again = 2; // s between looking ahead in a burn
        const double Level = .02; // rad the orbit at home may be flatter than wanted
        const double Tilting = 150; // m/s, the most a burn for that may take
        const double Dear = 15; // m/s, the most for passing the moon at the planned side too
        const int Deaf = 25; // readings refused in a row that end a wait. In time warp one step can be seconds long, so they are counted
        const double Patience = .5; // s without good readings before the engines are cut
        static readonly double[] Checks = { .06, .5, .88 }; // parts of a leg where the course is looked at

        public readonly World w;
        public bool home; // from the planet's side: on a flyby it turns true once the moon is passed
        public bool swing; // going past the moon without stopping, until it is passed
        public double pass, passHeight; // s and m: when and how high it is lowest over the moon, on a flyby
        public Stage stage;
        public string why = ""; // it failed
        public Plan plan; // null when it took over a ship already on its way
        public double left; // m/s still to burn
        public double next; // s, game time of the next burn or check
        public double arrive; // s, game time of the lowest point
        public double low; // m, its height there
        public double spent; // m/s burnt so far
        int blind; // the same, in a row
        public int refused; // readings that could not be true
        public Down down; // only while it comes home by dips
        public Action<string> Say = s => { }; // what it does and why, for the player
        readonly Turned turned = new Turned();
        bool fresh, pushed, steering, told;
        V3 hold; // direction kept at the end of a burn
        V3 mark; // m, where the path changes worlds
        double markAt; // s, and when
        State path; // the burns fly onto this path
        double looked, allowed, legFrom, legTo, lost;
        int check;
        double mass; // t, at the last step
        bool legMoon;
        Reading last; // the newest one it believes
        bool known; // and whether there is one
        Order kept;
        State started; // the ship when the engines start, as worked out at startSeen
        double startSeen, fineSeen = -1e99; // s
        bool fine;

        /// From an orbit, with a plan.
        public Guide(World w, Plan plan)
        {
            this.w = w;
            this.plan = plan;
            home = plan.home;
            swing = plan.swing;
            pass = plan.pass;
            passHeight = plan.passHeight;
            stage = Stage.Wait;
            next = plan.at;
            arrive = plan.arrive;
            left = plan.burn;
        }

        /// A ship that is already on its way, or between its dips.
        public Guide(World w, bool home, bool dips = false, bool swing = false)
        {
            this.swing = swing && !home;
            this.w = w;
            this.home = home;
            stage = dips ? Stage.Dips : Stage.Coast;
        }

        public bool Steering
        {
            get { return steering; }
        }

        /// The latest moment to meet the moon on this flight. Without a plan: as long as the slowest path there takes.
        double By(State s)
        {
            if (plan != null && swing)
                return pass + (Route.Late - 1) * (pass - plan.at);
            return plan != null ? arrive + (Route.Late - 1) * (arrive - plan.at) : s.t + .6 * Orbits.Period(w.mu, w.moon.r0, w.moon.v0);
        }

        // ---- where it should go
        double[] Miss(State s)
        {
            return swing ? Path.SwingMiss(w, s, By(s)) : Route.Miss(w, s, home, By(s));
        }

        /// The change that puts a path right.
        bool Fix(State s, out V3 change)
        {
            if (!swing)
                return Aim.Fix(Miss, s, 2, out change);
            // Passing further to the side does no harm, and holding that too can take a lot of speed when the moon will be nearly straight
            // behind the planet. So it is left open in the burn out, and put right on the way if that is cheap.
            V3 loose;
            bool some = Aim.Fix(Miss, s, 2, out loose, Aim.Fine);
            if (stage == Stage.Coast && Aim.Fix(Miss, s, 3, out change) && (!some || change.Mag < loose.Mag + Dear))
                return true;
            change = loose;
            return some || Past(s, out change);
        }

        /// Too far off to see the way home from here: first past the moon at the right height, and then home if that works. The height
        /// alone is a good part of it, and there is a later check.
        bool Past(State s, out V3 change)
        {
            V3 more;
            State at;
            if (!Aim.Fix(x => Path.MoonMiss(w, x, By(x), w.moon.pass, out at), s, 2, out change))
                return false;
            if (Aim.Fix(Miss, s.Push(change), 2, out more, Aim.Fine))
                change = change + more;
            return true;
        }

        Plan Judge(State s, V3 change)
        {
            return swing ? Route.JudgeSwing(w, s, change, By(s)) : Route.Judge(w, s, change, home, By(s));
        }

        void Fail(string text)
        {
            stage = Stage.Failed;
            why = text;
        }

        // ---- every step
        public Order Step(Reading a, double dt)
        {
            if (!Sane(a, dt))
                return Blind(dt);
            lost = blind = 0;
            last = a;
            if (pushed && a.mass < mass)
                spent += a.exhaust * Math.Log(mass / a.mass);
            mass = a.mass;
            kept = Act(a, dt);
            kept.push = Math.Max(0, Math.Min(kept.push, Math.Min(Hard, a.thrust / a.mass)));
            if (kept.push > 0 && a.nose.Angle(kept.aim) > (down != null && down.Climbing ? Rough : Straight))
                kept.push = 0;
            pushed = kept.push > 0;
            return kept;
        }

        Order Act(Reading a, double dt)
        {
            switch (stage)
            {
                case Stage.Wait:
                    return Waiting(a);
                case Stage.Burn:
                    return Burning(a);
                case Stage.Coast:
                    return Coasting(a);
                case Stage.Fix:
                    return Fixing(a);
                case Stage.Brake:
                    return Braking(a);
                case Stage.Dips:
                    return Dipping(a, dt);
                default:
                    return new Order();
            }
        }

        // ---- readings that can't be true (the flight standard's rule 5)
        static bool Number(double x)
        {
            return !double.IsNaN(x) && !double.IsInfinity(x);
        }

        bool Sane(Reading a, double dt)
        {
            double all = a.s.r.x + a.s.r.y + a.s.r.z + a.s.v.x + a.s.v.y + a.s.v.z + a.nose.x + a.nose.y + a.nose.z + a.s.t;
            if (!Number(all) || !Number(a.thrust + a.exhaust + a.fuel + a.slow + a.hot + V3.Dot(a.belly, a.belly)) || !(a.mass > 1) || a.s.r.Mag < 1000)
                return false;
            if (known && a.s.atMoon == last.s.atMoon && lost < 4 * Patience)
                return Follows(a, dt);
            // nothing to compare with yet, a new world or a long gap: believe it when two in a row agree
            known = last.mass > 0 && last.s.atMoon == a.s.atMoon && Follows(a, dt);
            last = a;
            return known;
        }

        /// Whether this state can follow the last one, and its speed fits the way the ship really moved. Going into time warp or out of
        /// it KSP measures the place in another way, which can be one step of travel off.
        bool Follows(Reading a, double dt)
        {
            State s = a.s;
            double slip = a.rails != last.rails ? 2 * dt * s.v.Mag : 0;
            double gone = s.t - last.s.t;
            if (gone < 0 || gone > 1e8)
                return false;
            State due = last.s.After(w, gone);
            // engines can't burn in time warp, so a long gap is no excuse for a large change
            double most = (Math.Min(1, gone) + lost + dt) * (Hard + 10) + 20;
            bool near = (due.v - s.v).Mag < most && (due.r - s.r).Mag < 2 * most + 2000 + gone + slip;
            return near && (gone <= 0 || gone > 1 || (s.r - last.s.r - s.v * gone).Mag < 300 * gone + 5 + slip);
        }

        Order Blind(double dt)
        {
            refused++;
            lost += dt;
            if (lost > Patience)
                kept.push = 0;
            if (++blind >= Deaf)
                kept.free = 0;
            return kept;
        }

        // ---- leaving
        /// s the engines need for this much speed.
        public static double Long(Reading a, double speed)
        {
            double flow = a.thrust / Math.Max(1, a.exhaust), t = a.mass / Math.Max(1e-6, flow) * (1 - Math.Exp(-speed / Math.Max(1, a.exhaust)));
            return Math.Max(t, speed / Hard) + Ease;
        }

        /// s before the middle of a burn that the engines start: when half its speed is gained, not half its time is up. A ship gets
        /// lighter and pushes harder as it burns, so the first half takes longer.
        public static double Ahead(Reading a, double speed)
        {
            return Long(a, speed / 2) - Ease / 2;
        }

        Order Waiting(Reading a)
        {
            double start = plan.at - Ahead(a, plan.burn);
            next = start;
            left = plan.burn;
            if (a.s.t < start - Turned.Early)
                return Ready(a, First(a, start), start);
            if (!fresh && !Freshen(a))
                return new Order();
            if (a.s.t > start + Turn)
            {
                Fail("the moment for the burn has passed");
                return new Order();
            }
            Order o = new Order { point = true, aim = First(a, start) };
            if (a.s.t < start || a.nose.Angle(o.aim) > Straight)
                return o;
            stage = Stage.Burn;
            allowed = plan.burn * 1.15 + 40;
            looked = 0;
            Say("Engines on. Looking at the path ahead every " + Words.Num(Again, "F0") + " s, so a weak engine corrects itself.");
            return Burning(a);
        }

        /// Where the nose has to point when the engines start: behind the middle of the burn, because it turns along with the path.
        V3 First(Reading a, double start)
        {
            a.s = AtStart(a.s, start);
            return Lean(a, plan.change).Unit;
        }

        /// The ship when the engines start. With all worlds pulling that takes real work, so the answer is kept until 2 % of the wait is over.
        State AtStart(State s, double start)
        {
            double wait = Math.Max(0, start - s.t);
            if (w.moon.real == null)
                return s.After(w, wait);
            if (Math.Abs(started.t - start) > 1 || s.t > startSeen + .02 * wait + .5)
            {
                started = s.After(w, wait);
                startSeen = s.t;
            }
            return started;
        }

        /// Points the ship for the next burn. Once it does, time may run fast.
        Order Ready(Reading a, V3 aim, double start)
        {
            bool was = turned.Yes;
            double off = a.nose.Angle(aim);
            if (!told && off > Straight)
                Say("Turning " + Words.Num(off * 57.3, "F0") + " degrees for a burn of " + Speed(left) + ".");
            told = true;
            Order o = new Order { point = true, aim = aim, free = turned.Free(a, off, Straight, start) };
            if (turned.Yes && !was)
                Say("Pointing the right way. The engines start in " + Words.Long(start - a.s.t) + ".");
            return o;
        }

        static string Speed(double v)
        {
            return Words.Num(v, v < 10 ? "F1" : "F0") + " m/s";
        }

        static string Km(double m)
        {
            return Words.Num(m / 1000, Math.Abs(m) < 1e5 ? "N1" : "N0") + " km";
        }

        /// The plan once more, from where the ship really is.
        bool Freshen(Reading a)
        {
            fresh = true;
            State s = a.s.After(w, plan.at - a.s.t);
            V3 more;
            Plan p = null;
            if (Fix(s.Push(plan.change), out more))
                p = Judge(s, plan.change + more);
            if (p == null || p.burn > plan.burn * 1.1 + 20)
            {
                Fail("the orbit has changed since the plan was made");
                return false;
            }
            Say("Worked the burn out again from where the ship really is: " + Speed(p.burn) + ", the plan said " + Speed(plan.burn) + ".");
            plan = p;
            arrive = p.arrive;
            pass = p.pass;
            passHeight = p.passHeight;
            path = s.Push(p.change);
            SetMark(path);
            return true;
        }

        /// Remembers where the path changes worlds. Flying through that place at that moment is nearly right from anywhere.
        void SetMark(State s)
        {
            State p;
            if (!Route.Arrival(w, s, home, By(s), out p))
                return;
            markAt = p.t;
            mark = s.After(w, p.t - s.t).r;
        }

        /// The speed still to be gained to pass the mark in time (Lambert's problem), or what it was when there is no answer.
        V3 ToMark(State s, V3 was)
        {
            V3 x, y;
            double mu = s.atMoon ? w.moon.mu : w.mu;
            // the place is nearly straight behind the planet, where the smallest error turns the whole plane: so keep the path's own plane
            V3 plane = V3.Cross(path.r, path.v).Off(s.r.Unit).Unit;
            if (w.moon.real != null)
                return Shoot(s, was, plane);
            return Orbits.Lambert(mu, s.r, mark.Off(plane), markAt - s.t, plane, 0, false, out x, out y) ? x - s.v : was;
        }

        /// The same with all worlds pulling, where Lambert's problem has no ready answer: try, see how far it passes from the mark, and put that
        /// right, only within the path's plane. It goes from the path's own place to the ship's in short hops, each starting from the answer
        /// before, because from far off the trying can end on a path that is much dearer.
        V3 Shoot(State s, V3 was, V3 plane)
        {
            const double Hop = 5e4; // m
            const int Hops = 40;
            V3 ahead = mark.Off(plane).Unit, aside = V3.Cross(plane, ahead), more;
            Func<State, double[]> off = q =>
            {
                V3 d = q.After(w, markAt - q.t).r - mark;
                return new[] { V3.Dot(d, ahead), V3.Dot(d, aside) };
            };
            State p = path.After(w, s.t - path.t);
            V3 gap = s.r - p.r, from = p.r;
            int n = (int)Math.Min(Hops, 1 + gap.Mag / Hop);
            for (int i = 1; i <= n; i++)
            {
                p.r = from + gap * (i / (double)n);
                if (!Aim.Fix(off, p, 2, out more))
                    return was;
                p = p.Push(more);
            }
            return p.v - s.v;
        }

        /// The speed still to be gained, m/s, to be on the path.
        V3 ToGo(State s)
        {
            return path.After(w, s.t - path.t).v - s.v;
        }

        Order Burning(Reading a)
        {
            V3 gain = ToGo(a.s), more;
            if (gain.Mag > Closing && a.s.t > looked + Again)
            {
                // the ship is never quite where the plan was made for, so the path is put right from where it is now
                looked = a.s.t;
                gain = ToMark(a.s, gain);
                if (Fix(a.s.Push(gain), out more) && more.Mag < 200)
                {
                    gain = gain + more;
                    SetMark(a.s.Push(gain));
                }
                path = a.s.Push(gain);
            }
            Order o = Chase(Lean(a, gain));
            if (steering)
                return o;
            if (stage != Stage.Failed)
                Say("Engines off: on the path. " + Speed(spent) + " burnt.");
            Begin(a.s);
            return new Order();
        }

        /// The way to point in a long burn. Holding one direction wastes fuel: the cheapest burn turns its nose along with the flight path.
        /// The speed still to gain is about the middle of the directions to come, so the nose starts behind it and catches up as the burn
        /// runs out. How far behind was picked with test flights (starship-trip/README.md, "Cheaper burns").
        V3 Lean(Reading a, V3 gain)
        {
            V3 spin = V3.Cross(a.s.r, a.s.v);
            double rate = spin.Mag / V3.Dot(a.s.r, a.s.r), turn = Behind * rate * (Long(a, gain.Mag) - Ease);
            return gain.Turn(spin.Unit, -Math.Min(turn, Leaning));
        }

        /// Points along the speed to gain and burns it off. Sets steering to false when nothing is left.
        Order Chase(V3 gain)
        {
            left = gain.Mag;
            if (!steering || left > Small)
                hold = gain.Unit;
            double along = V3.Dot(gain, hold);
            steering = along > .01;
            if (steering && spent > allowed)
            {
                steering = false;
                Fail("the burn took more than planned");
            }
            return new Order { point = true, aim = hold, push = along / Ease + .002 };
        }

        // ---- on the way
        /// Starts a leg: from here to the other world's edge, or to the lowest point.
        void Begin(State s)
        {
            stage = stage == Stage.Failed ? stage : Stage.Coast;
            steering = false;
            check = 0;
            legFrom = s.t;
            legTo = 0;
            legMoon = s.atMoon;
            turned.Again();
            told = false;
        }

        /// Looks ahead: when and how low the ship arrives. false: it isn't going there.
        bool Look(State s)
        {
            if (swing)
                return LookPast(s);
            State p;
            double edge = 0;
            if (s.atMoon == home)
            {
                if (!Route.Arrival(w, s, home, By(s), out p))
                    return false;
                edge = p.t;
            }
            else
                p = s;
            p = Path.Lowest(w, p);
            double mu = home ? w.mu : w.moon.mu;
            arrive = p.t + Conic.ToLow(mu, p.r, p.v);
            low = Orbits.Low(mu, p.r, p.v) - (home ? w.radius : w.moon.radius);
            legTo = edge > 0 ? edge : arrive;
            return true;
        }

        /// The same on a flyby: when and how high it passes the moon, and how low it then comes at the planet.
        bool LookPast(State s)
        {
            State p = s, q;
            if (!s.atMoon && !Path.Enter(w, s, By(s) - s.t, out p) || !Path.Leave(w, p, out q))
                return false;
            legTo = p.t;
            p = Path.Lowest(w, p);
            q = Path.Lowest(w, q);
            pass = p.t + Conic.ToLow(w.moon.mu, p.r, p.v);
            passHeight = Orbits.Low(w.moon.mu, p.r, p.v) - w.moon.radius;
            arrive = q.t + Conic.ToLow(w.mu, q.r, q.v);
            low = Orbits.Low(w.mu, q.r, q.v) - w.radius;
            legTo = s.atMoon ? pass : legTo;
            return true;
        }

        /// Whether the way home ends in an orbit too flat to pass over Starbase. A flyby comes home as the moon throws it, so that is put
        /// right early on the way back, where it costs little. More tilt than needed does no harm.
        bool Flat(State s)
        {
            if (!home || check > 1)
                return false;
            double[] off = Miss(s);
            return off != null && off[1] < -Level * (w.radius + w.park);
        }

        /// The same while nothing is happening. With all worlds pulling it takes real work, so it is looked at once in ten minutes.
        bool Still(State s)
        {
            if (w.moon.real != null && s.t < fineSeen + 600 && s.t >= fineSeen && legFrom < fineSeen)
                return fine;
            fineSeen = s.t;
            return fine = Fine(s);
        }

        /// Whether the path is good enough to leave alone.
        bool Fine(State s)
        {
            if (!swing)
                return Math.Abs(low - Wanted) < Slack(s) && !Flat(s);
            double[] off = Miss(s); // it also tells falling home backwards from falling home
            return off != null && Math.Abs(off[0]) < .1 * Wanted && passHeight > .9 * w.moon.pass && passHeight < 1.5 * w.moon.pass;
        }

        double Wanted
        {
            get { return home || swing ? w.park : w.moon.low; }
        }

        /// m the lowest point may be off before it is worth a burn: less on the last leg.
        double Slack(State s)
        {
            return s.atMoon == home ? .1 * Wanted : .025 * Wanted;
        }

        /// Past the moon: from here on it is a way home like any other, with its own checks.
        void Passed(State s)
        {
            if (!swing || !s.atMoon || V3.Dot(s.r, s.v) <= 0)
                return;
            Say("Past the moon, " + Km(passHeight) + " over the ground. Falling home from here.");
            swing = false;
            home = true;
            plan = null;
            Begin(s);
        }

        /// s, game time of the next look at the course. Not when there is too little time left to turn for a burn.
        double NextCheck(State s, double start)
        {
            double last = swing && s.atMoon ? pass - 4 * Turn : start - 2 * Turn;
            double at = check < Checks.Length ? legFrom + Checks[check] * (legTo - legFrom) : 1e99;
            return at > last ? 1e99 : at;
        }

        Order Coasting(Reading a)
        {
            Passed(a.s);
            if (legFrom <= 0 || legMoon != a.s.atMoon)
                Begin(a.s);
            if (legTo <= 0 && !Look(a.s))
            {
                // not going there yet: right after a poor burn, or taken over from the pilot
                return Correct(a, true);
            }
            bool final = a.s.atMoon != home && !swing;
            double speed = Conic.Fast(home ? w.mu : w.moon.mu, (home ? w.radius : w.moon.radius) + low, 0) * .5;
            double start = arrive - Ahead(a, speed) - 2 * Turn;
            if (final && a.s.t > start)
                return Arriving(a, speed);
            double at = NextCheck(a.s, final ? start : 1e99);
            if (a.s.t >= at)
            {
                check++;
                return Correct(a, false);
            }
            bool off = !Still(a.s);
            next = Math.Min(off ? at : 1e99, final ? start : legTo + 20);
            return new Order { free = next };
        }

        Order Correct(Reading a, bool must)
        {
            V3 change = new V3(0, 0, 0);
            if (!must && Look(a.s) && Fine(a.s))
            {
                Say("Course check: " + Course() + ". Close enough, so no correction.");
                return new Order { free = a.s.t + 30 };
            }
            // it takes a while to turn: work it out for then
            State s = a.s.After(w, Turn);
            bool tilts = Flat(a.s) && Aim.Fix(Miss, s, 2, out change) && change.Mag < Tilting;
            if (!tilts && !(home ? Aim.Fix(Miss, s, 1, out change) : Fix(s, out change)))
            {
                Fail(must ? "the ship isn't on a way there" : "no correction found");
                return new Order();
            }
            path = s.Push(change);
            next = s.t;
            left = change.Mag;
            steering = false;
            hold = change.Unit;
            allowed = spent + left * 1.3 + 10;
            stage = Stage.Fix;
            turned.Again();
            told = false;
            Say((must ? "Not on the way there yet" : "Course check: " + Course()) + ". Correcting it with " + Speed(left)
                + (tilts ? " to pass over Starbase." : "."));
            return new Order { point = true, aim = hold };
        }

        string Course()
        {
            return swing ? "passes the moon at " + Km(passHeight) + ", wanted " + Km(w.moon.pass) + ", and home at " + Km(low) + ", wanted " + Km(Wanted)
                : "lowest point " + Km(low) + ", wanted " + Km(Wanted);
        }

        Order Fixing(Reading a)
        {
            if (a.s.atMoon != path.atMoon)
            {
                Begin(a.s);
                return new Order();
            }
            V3 gain = ToGo(a.s);
            if (a.s.t < path.t - Turned.Early)
                return Ready(a, hold, path.t);
            if (a.s.t < path.t || !steering && a.nose.Angle(hold) > Straight && a.s.t < path.t + 4 * Turn)
                return new Order { point = true, aim = hold };
            Order o = Chase(gain);
            if (steering)
                return o;
            int was = check;
            double from = legFrom;
            Begin(a.s);
            legFrom = from;
            check = was;
            return new Order();
        }

        // ---- arriving
        /// The speed to gain for a round orbit at this height.
        static V3 ToRound(double mu, State s)
        {
            V3 up = s.r.Unit;
            return s.v.Off(up).Unit * Conic.Round(mu, s.r.Mag) - s.v;
        }

        Order Arriving(Reading a, double speed)
        {
            stage = home && w.belly != null ? Stage.Dips : Stage.Brake;
            turned.Again();
            told = false;
            if (stage == Stage.Dips)
                return Dipping(a, 0);
            allowed = spent + 2 * speed + 100;
            return Braking(a);
        }

        /// From the first braking burn to a low orbit, with the air doing most of the work.
        Order Dipping(Reading a, double dt)
        {
            if (down == null)
            {
                down = new Down(w.belly, a, w.moon.real);
                double r = a.s.r.Mag;
                allowed = spent + 1.5 * w.belly.Cost(r, a.s.v.Mag) + 200;
            }
            Order o = down.Step(a, dt);
            next = down.next;
            left = down.Left;
            low = down.low;
            steering = o.push > 0;
            if (down.Phase == StarshipAutopilot.Dip.Done)
                stage = Stage.There;
            else if (down.Phase == StarshipAutopilot.Dip.Lost)
                Fail("the air has caught the ship. Press Fly home now");
            else if (spent > allowed && !down.inAir)
                Fail("the burns took more than planned");
            return stage == Stage.Dips ? o : new Order();
        }

        Order Braking(Reading a)
        {
            double mu = home ? w.mu : w.moon.mu;
            if (!steering)
            {
                double to = Conic.ToLow(mu, a.s.r, a.s.v);
                State at = a.s.After(w, to);
                left = ToRound(mu, at).Mag;
                double start = a.s.t + to - Ahead(a, left);
                arrive = a.s.t + to;
                next = start;
                bool now = a.s.t >= start || to < 0 || V3.Dot(a.s.r, a.s.v) > 0;
                V3 aim = ToRound(mu, a.s.After(w, Math.Max(0, start - a.s.t))).Unit;
                if (!now)
                    return a.s.t < start - Turned.Early ? Ready(a, aim, start) : new Order { point = true, aim = aim };
            }
            if (!steering)
                Say("Braking into a low orbit: " + Speed(left) + ", half of it before the lowest point and half after.");
            Order o = Chase(ToRound(mu, a.s));
            if (steering || stage == Stage.Failed)
                return o;
            stage = Stage.There;
            return new Order();
        }
    }
}
