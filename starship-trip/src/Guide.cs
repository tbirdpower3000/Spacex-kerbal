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

    public class Guide
    {
        public const double Hard = 25; // m/s2, the hardest push asked for
        const double Turn = 150; // s before a burn to start pointing
        const double Straight = .05; // rad from the wanted direction where the engines may push
        const double Rough = .3; // the same when the engines push it out of the air
        const double Ease = 1.5; // s, over which a burn fades out
        const double Closing = 8; // m/s: from here on the path stays as it is
        const double Small = 2; // m/s: from here on the ship keeps its direction
        const double Again = 2; // s between looking ahead in a burn
        const double Patience = .5; // s without good readings before the engines are cut
        static readonly double[] Checks = { .06, .5, .88 }; // parts of a leg where the course is looked at

        public readonly World w;
        public readonly bool home;
        public Stage stage;
        public string why = ""; // it failed
        public Plan plan; // null when it took over a ship already on its way
        public double left; // m/s still to burn
        public double next; // s, game time of the next burn or check
        public double arrive; // s, game time of the lowest point
        public double low; // m, its height there
        public double spent; // m/s burnt so far
        public int refused; // readings that could not be true
        public Down down; // only while it comes home by dips
        bool fresh, pushed, steering;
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

        /// From an orbit, with a plan.
        public Guide(World w, Plan plan)
        {
            this.w = w;
            this.plan = plan;
            home = plan.home;
            stage = Stage.Wait;
            next = plan.at;
            arrive = plan.arrive;
            left = plan.burn;
        }

        /// A ship that is already on its way, or between its dips.
        public Guide(World w, bool home, bool dips = false)
        {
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
            return plan != null ? arrive + (Route.Late - 1) * (arrive - plan.at) : s.t + .6 * Orbits.Period(w.mu, w.moon.r0, w.moon.v0);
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
            lost = 0;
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
                return Follows(a.s, dt);
            // nothing to compare with yet, a new world or a long gap: believe it when two in a row agree
            known = last.mass > 0 && last.s.atMoon == a.s.atMoon && Follows(a.s, dt);
            last = a;
            return known;
        }

        /// Whether this state can follow the last one, and its speed fits the way the ship really moved.
        bool Follows(State s, double dt)
        {
            double gone = s.t - last.s.t;
            if (gone < 0 || gone > 1e8)
                return false;
            State due = last.s.After(w, gone);
            // engines can't burn in time warp, so a long gap is no excuse for a large change
            double most = (Math.Min(1, gone) + lost + dt) * (Hard + 10) + 20;
            bool near = (due.v - s.v).Mag < most && (due.r - s.r).Mag < 2 * most + 2000 + gone;
            return near && (gone <= 0 || gone > 1 || (s.r - last.s.r - s.v * gone).Mag < 300 * gone + 5);
        }

        Order Blind(double dt)
        {
            refused++;
            lost += dt;
            if (lost > Patience)
                kept.push = 0;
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

        Order Waiting(Reading a)
        {
            double start = plan.at - Long(a, plan.burn) / 2;
            next = start;
            left = plan.burn;
            if (a.s.t < start - Turn)
                return new Order { free = start - Turn };
            if (!fresh && !Freshen(a))
                return new Order();
            if (a.s.t > start + Turn)
            {
                Fail("the moment for the burn has passed");
                return new Order();
            }
            Order o = new Order { point = true, aim = plan.change.Unit };
            if (a.s.t < start || a.nose.Angle(o.aim) > Straight)
                return o;
            stage = Stage.Burn;
            allowed = plan.burn * 1.15 + 40;
            looked = 0;
            return Burning(a);
        }

        /// The plan once more, from where the ship really is.
        bool Freshen(Reading a)
        {
            fresh = true;
            State s = a.s.After(w, plan.at - a.s.t);
            V3 more;
            Plan p = null;
            if (Aim.Fix(x => Route.Miss(w, x, home, By(x)), s.Push(plan.change), 2, out more))
                p = Route.Judge(w, s, plan.change + more, home, By(s));
            if (p == null || p.burn > plan.burn * 1.1 + 20)
            {
                Fail("the orbit has changed since the plan was made");
                return false;
            }
            plan = p;
            arrive = p.arrive;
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
            bool ok = Orbits.Lambert(mu, s.r, mark.Off(plane), markAt - s.t, plane, 0, false, out x, out y);
            return ok ? x - s.v : was;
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
                if (Aim.Fix(x => Route.Miss(w, x, home, By(x)), a.s.Push(gain), 2, out more) && more.Mag < 200)
                {
                    gain = gain + more;
                    SetMark(a.s.Push(gain));
                }
                path = a.s.Push(gain);
            }
            Order o = Chase(gain);
            if (steering)
                return o;
            Begin(a.s);
            return new Order();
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
        }

        /// Looks ahead: when and how low the ship arrives. false: it isn't going there.
        bool Look(State s)
        {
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
            double mu = home ? w.mu : w.moon.mu;
            arrive = p.t + Conic.ToLow(mu, p.r, p.v);
            low = Orbits.Low(mu, p.r, p.v) - (home ? w.radius : w.moon.radius);
            legTo = edge > 0 ? edge : arrive;
            return true;
        }

        double Wanted
        {
            get { return home ? w.park : w.moon.low; }
        }

        /// m the lowest point may be off before it is worth a burn: less on the last leg.
        double Slack(State s)
        {
            return s.atMoon == home ? .1 * Wanted : .025 * Wanted;
        }

        Order Coasting(Reading a)
        {
            if (legFrom <= 0 || legMoon != a.s.atMoon)
                Begin(a.s);
            if (legTo <= 0 && !Look(a.s))
            {
                // not going there yet: right after a poor burn, or taken over from the pilot
                return Correct(a, true);
            }
            bool final = a.s.atMoon != home;
            double speed = Conic.Fast(home ? w.mu : w.moon.mu, (home ? w.radius : w.moon.radius) + low, 0) * .5;
            double start = arrive - Long(a, speed) / 2 - 2 * Turn;
            if (final && a.s.t > start)
                return Arriving(a, speed);
            double at = check < Checks.Length ? legFrom + Checks[check] * (legTo - legFrom) : 1e99;
            if (final && at > start - 2 * Turn)
                at = 1e99;
            if (a.s.t >= at)
            {
                check++;
                return Correct(a, false);
            }
            bool off = Math.Abs(low - Wanted) > Slack(a.s);
            next = Math.Min(off ? at : 1e99, final ? start : legTo + 20);
            return new Order { free = next };
        }

        Order Correct(Reading a, bool must)
        {
            V3 change;
            if (!must && Look(a.s) && Math.Abs(low - Wanted) < Slack(a.s))
                return new Order { free = a.s.t + 30 };
            // it takes a while to turn: work it out for then
            State s = a.s.After(w, Turn);
            int only = home ? 1 : 2;
            if (!Aim.Fix(x => Route.Miss(w, x, home, By(x)), s, only, out change))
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
            return new Order { point = true, aim = hold };
        }

        Order Fixing(Reading a)
        {
            if (a.s.atMoon != path.atMoon)
            {
                Begin(a.s);
                return new Order();
            }
            V3 gain = ToGo(a.s);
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
                down = new Down(w.belly, a);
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
                double burn = Long(a, left), start = a.s.t + to - burn / 2;
                arrive = a.s.t + to;
                next = start;
                bool now = a.s.t >= start || to < 0 || V3.Dot(a.s.r, a.s.v) > 0;
                if (!now)
                    return new Order { point = true, aim = ToRound(mu, a.s.After(w, Math.Max(0, start - a.s.t))).Unit };
            }
            Order o = Chase(ToRound(mu, a.s));
            if (steering || stage == Stage.Failed)
                return o;
            stage = Stage.There;
            return new Order();
        }
    }
}
