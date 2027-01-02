// Finds the trip: when to burn, which way and how hard. Plain maths, no KSP. Call Work until done is true; each call is short, so
// the game doesn't freeze while it looks.
// Out: Lambert's problem from the ship's own orbit to the moon, over every start in the coming weeks and several flying times.
// Home: every start in the coming weeks from the orbit round the moon, onto a path that drops to the planet.
// Flyby: the same, a bit faster than the cheapest way, so that the moon's pull throws the ship back to the planet by itself.
// All are then put exactly right with Aim. Waiting has a price, because a trip that is a little cheaper in two weeks isn't better.
using System;
using System.Collections.Generic;
using StarshipRefuel;

namespace StarshipTrip
{
    public class Plan
    {
        public bool home;
        public bool swing; // past the moon without stopping, and home
        public double at; // s, the middle of the burn
        public V3 change; // m/s
        public double burn, brake; // m/s: leaving, and braking at the other end
        public double back; // m/s: what the way home takes later, on a trip to the moon
        public bool dips; // it brakes in the air at home
        public double round; // s that takes, about
        public double arrive; // s, when it is lowest at the other end
        public double pass, passHeight; // s and m: when and how high it is lowest over the moon, on a flyby

        const double Nudges = 100; // m/s: the corrections on a flyby, and tilting the way home

        /// Whether the fuel covers this leg, with 3 % and 20 m/s to spare. t, t, m/s.
        public bool Enough(double mass, double fuel, double exhaust)
        {
            return exhaust * Math.Log(mass / Math.Max(1, mass - fuel)) > 1.03 * (burn + brake) + 20 + (swing ? Nudges : 0);
        }
    }

    public class Route
    {
        public const double Wait = 1 / 1500.0; // m/s: what one second of waiting may cost. 25 minutes for 1 m/s, as for docking and launching
        const double Turning = 180, Thinking = 180; // s before the engines start: to turn the ship, and more when the search itself takes long
        public const double Late = 1.3; // of the flying time: meeting the moon later than that isn't this flight
        const double Month = .6; // of the moon's time round the planet: how far ahead to look
        const int Parts = 36; // starts tried in each time round
        const int Lot = 40; // tries in one call
        static readonly double[] Flights = { .7, .8, .9, 1, 1.1 }; // of the cheapest flying time
        const int Hops = 10, Halves = 5; // steps in looking for the flying time of a flyby

        public bool done;
        public Plan best; // null when nothing was found
        public string why = "";
        readonly World w;
        readonly Reading now;
        readonly State ship;
        readonly bool home, swing;
        readonly double soonest; // s before the engines start
        readonly double turn, month, flight, least; // s, s, s, m/s
        double at; // s from the start
        double found = 1e99, foundAt, foundFlight; // m/s, s, s: the best so far
        readonly List<double[]> others = new List<double[]>(); // what was best before that: price, start, flight

        /// swing: fly past the moon and home instead of stopping there.
        public Route(World w, Reading now, bool swing = false)
        {
            this.w = w;
            this.now = now;
            ship = now.s;
            soonest = w.moon.real != null ? Turning + Thinking : Turning;
            home = ship.atMoon;
            this.swing = swing && !home;
            turn = Orbits.Period(home ? w.moon.mu : w.mu, ship.r, ship.v);
            month = Orbits.Period(w.mu, w.moon.r0, w.moon.v0);
            double r = ship.r.Mag, far = w.moon.r0.Mag, half = (r + far) / 2;
            flight = Math.PI * Math.Sqrt(half * half * half / w.mu);
            least = home ? 0 : Cheapest(w, r, this.swing);
            at = soonest;
        }

        /// The ship when the planning began.
        public State From
        {
            get { return ship; }
        }

        /// m/s for the burn and the braking on the textbook path. Real ones cost about this or more.
        static double Cheapest(World w, double r, bool swing)
        {
            double far = w.moon.r0.Mag, half = (r + far) / 2;
            double fast = Math.Sqrt(w.mu * (2 / r - 1 / half)), slow = Math.Sqrt(w.mu * (2 / far - 1 / half));
            return fast - Conic.Round(w.mu, r) + (swing ? 0 : Stop(w, w.moon.v0.Mag - slow));
        }

        /// m/s to brake from this speed at the edge of the moon's pull into the low orbit.
        static double Stop(World w, double speed)
        {
            double low = w.moon.radius + w.moon.low, left2 = speed * speed - 2 * w.moon.mu / w.moon.edge;
            return Conic.Fast(w.moon.mu, low, left2) - Conic.Round(w.moon.mu, low);
        }

        /// Ends the search without a plan.
        public void Drop(string reason)
        {
            done = true;
            best = null;
            why = reason;
        }

        public void Work()
        {
            if (starts != null)
            {
                Swing();
                return;
            }
            for (int i = 0; i < Lot && !done; i++)
            {
                if (at > month * Month + turn || .97 * least + at * Wait > found)
                {
                    Finish();
                    return;
                }
                Try(at);
                at += turn / Parts;
            }
        }

        void Try(double a)
        {
            if (home)
            {
                Keep(HomeCost(a), a, 0);
                return;
            }
            if (swing)
            {
                double cost = OutCost(a, flight * usual);
                Keep(cost, a, flight * usual);
                Note(cost, a);
                return;
            }
            foreach (double f in Flights)
                Keep(OutCost(a, flight * f), a, flight * f);
        }

        void Keep(double cost, double a, double f)
        {
            if (cost >= found)
                return;
            if (found < 1e98)
                others.Add(new[] { found, foundAt, foundFlight });
            found = cost;
            foundAt = a;
            foundFlight = f;
        }

        /// Whether there is time to turn the ship before a burn with its middle at a. A long burn starts well before that.
        bool InTime(double a, double speed)
        {
            return a - Guide.Ahead(now, speed) >= soonest;
        }

        // ---- out to the moon
        bool OutPath(double a, double f, out V3 change, out double stop)
        {
            State s = ship.After(w, a);
            V3 m, u, x, y;
            w.moon.At(w.mu, s.t + f, out m, out u);
            change = new V3(0, 0, 0);
            stop = 0;
            // only when the moon will be on the far side: anything else is dear
            if (V3.Dot(s.r.Unit, m.Unit) > -.5 || !Orbits.Lambert(w.mu, s.r, m, f, V3.Cross(s.r, s.v), 0, false, out x, out y))
                return false;
            change = x - s.v;
            stop = Stop(w, (y - u).Mag);
            return Orbits.Low(w.mu, s.r, x) > w.radius + w.floor || V3.Dot(s.r, x) > 0;
        }

        double OutCost(double a, double f)
        {
            V3 change;
            double stop;
            return !OutPath(a, f, out change, out stop) || !InTime(a, change.Mag) ? 1e99 : change.Mag + (swing ? 0 : stop) + a * Wait;
        }

        // ---- home from the moon
        /// The burn that leaves on a path home; side: whether that path comes in heading a bit north (+) or south (-).
        bool HomePath(double a, double side, out V3 change)
        {
            State s = ship.After(w, a);
            V3 m, u;
            w.moon.At(w.mu, s.t, out m, out u);
            change = new V3(0, 0, 0);
            V3 p = m.Unit, east = V3.Cross(w.axis, p).Unit, north = V3.Cross(p, east);
            double far = m.Mag, half = (w.radius + w.park + far) / 2;
            double lean = Math.Acos(Math.Min(1, Math.Cos(w.Lean) / V3.Cross(w.axis, p).Mag));
            V3 want = (east * Math.Cos(lean) + north * (side * Math.Sin(lean))) * Math.Sqrt(w.mu * (2 / far - 1 / half)) - u;
            double left2 = V3.Dot(want, want) - 2 * w.moon.mu / w.moon.edge;
            if (left2 <= 0)
                return false;
            // the speed here that ends up going that way (Battin, "Mathematics and Methods of Astrodynamics")
            V3 go = want.Unit, up = s.r.Unit;
            double open = 1 + V3.Dot(go, up), left = Math.Sqrt(left2);
            if (open < .02)
                return false;
            double d = Math.Sqrt(w.moon.mu / (s.r.Mag * open) + left2 / 4);
            V3 speed = go * (d + left / 2) + up * (d - left / 2);
            change = speed - s.v;
            return V3.Dot(speed, s.r) >= 0 || Orbits.Low(w.moon.mu, s.r, speed) > w.moon.radius + w.moon.low / 2;
        }

        double HomeCost(double a)
        {
            V3 north, south;
            double x = HomePath(a, 1, out north) ? north.Mag : 1e99, y = HomePath(a, -1, out south) ? south.Mag : 1e99;
            return !InTime(a, Math.Min(x, y)) ? 1e99 : Math.Min(x, y) + a * Wait;
        }

        // ---- the last step: search closer, then aim exactly
        void Finish()
        {
            if (found > 1e98)
            {
                done = true;
                why = "No way found from this orbit";
                return;
            }
            if (swing)
            {
                Starts();
                return;
            }
            done = true;
            List<double[]> spare = new List<double[]>(others);
            Closer();
            best = Exact();
            for (int i = spare.Count - 1; i >= 0 && best == null; i--)
            {
                foundAt = spare[i][1];
                foundFlight = spare[i][2];
                best = Exact();
            }
            if (best == null)
                why = "No path from this orbit works out";
        }

        // ---- past the moon and home
        const int Begins = 6; // of the exact search
        const double Apart = 2.5; // rounds between two of them
        const int Rounds = 6; // tried on from a start that doesn't work out
        readonly List<double[]> rounds = new List<double[]>(); // the best try in each time round: price, start
        List<double[]> starts; // places to begin the exact search. null: not that far yet
        Plan near; // the best flyby from this start so far
        double price, paid, hop; // m/s with the waiting: of near and of best. s
        double usual = .78, fits; // share of the cheapest flying time: to look for starts with, and the one that fell home last
        bool tuned;
        int later;

        void Note(double cost, double a)
        {
            int n = (int)(a / turn);
            while (rounds.Count <= n)
                rounds.Add(new[] { 1e99, 0 });
            if (cost < rounds[n][0])
                rounds[n] = new[] { cost, a };
        }

        /// The search by one flying time is over. The first time round it finds the flying time that suits this moon, and looks again.
        void Starts()
        {
            Closer();
            if (!tuned && Past(foundAt) != null)
            {
                usual = fits;
                found = 1e99;
                rounds.Clear();
                at = soonest;
            }
            else
            {
                rounds.Sort((x, y) => x[0].CompareTo(y[0]));
                starts = new List<double[]>();
                foreach (double[] r in rounds)
                    if (starts.Count < Begins && r[0] < 1e98 && starts.TrueForAll(x => Math.Abs(x[1] - r[1]) > Apart * turn))
                        starts.Add(r);
            }
            tuned = true;
        }

        /// One step of the search for the best flyby. Each try is worked out exactly, because how fast to fly depends on where it starts.
        /// It climbs down from several starts, because the cheapest place by the rough sums isn't always near the cheapest flyby.
        void Swing()
        {
            if (near == null)
            {
                Begin();
                return;
            }
            double at = near.at - ship.t;
            if (Better(Past(at + hop)) || Better(Past(at - hop)))
                return;
            hop /= hop > .9 * turn && hop < 1.1 * turn ? 16 : 2; // whole rounds first, then parts of one
            if (hop > turn / 800)
                return;
            if (best == null || price < paid)
            {
                best = near;
                paid = price;
            }
            near = null;
            later = Rounds;
        }

        /// The next start. Where one doesn't work out, for example because it comes too soon, the same place a few rounds later may.
        void Begin()
        {
            if (later == Rounds)
            {
                starts.RemoveAt(0);
                later = 0;
            }
            if (starts.Count == 0)
            {
                done = true;
                why = best == null ? "No flyby that falls home works out from this orbit" : "";
                return;
            }
            hop = 8 * turn;
            Better(Past(starts[0][1] + later++ * turn));
        }

        bool Better(Plan p)
        {
            double cost = p == null ? 1e99 : p.burn + (p.at - ship.t) * Wait;
            if (p == null || near != null && cost >= price)
                return false;
            near = p;
            price = cost;
            return true;
        }

        /// The flyby that starts at a, or null. Each flying time gives one path that passes at the right height. Flying faster brings the ship
        /// home lower, so this looks for the flying time between one too low and one too high, and then aims exactly.
        Plan Past(double a)
        {
            const double Hop = .03;
            State s = ship.After(w, a);
            double by = s.t + Late * flight, f = usual, off, last = 0;
            V3 change, more;
            bool was = false;
            int way = 0;
            for (int i = 0; i < Hops; i++, f += way * Hop)
            {
                if (!Beside(s, a, f, by, out change, out off))
                    return null;
                if (was && off < 0 != last < 0)
                    break;
                was = true;
                last = off;
                way = off < 0 ? 1 : -1;
                if (i == Hops - 1)
                    return null;
            }
            double low = way > 0 ? f - Hop : f, high = low + Hop;
            for (int i = 0; i < Halves; i++)
            {
                f = (low + high) / 2;
                if (!Beside(s, a, f, by, out change, out off))
                    return null;
                if (off < 0)
                    low = f;
                else
                    high = f;
            }
            if (!Beside(s, a, f, by, out change, out off) || !Aim.Fix(x => Path.SwingMiss(w, x, by), s.Push(change), 3, out more)
                || more.Mag > 20 || !InTime(a, (change + more).Mag))
                return null;
            fits = f;
            return JudgeSwing(w, s, change + more, by);
        }

        /// The burn that passes the moon at the right height after this share of the usual flying time. off: how much too high (+) or too
        /// low (-) it then comes home, m.
        bool Beside(State s, double a, double f, double by, out V3 change, out double off)
        {
            double stop;
            V3 more;
            State m;
            off = 0;
            if (!OutPath(a, flight * f, out change, out stop) || !Aim.Fix(x => Path.MoonMiss(w, x, by, w.moon.pass, out m), s.Push(change), 2, out more))
                return false;
            change = change + more;
            double[] miss = Path.SwingMiss(w, s.Push(change), by);
            off = miss != null ? miss[0] : 0;
            return miss != null;
        }

        /// What a burn for a flyby leads to. null when it isn't one.
        public static Plan JudgeSwing(World w, State s, V3 change, double by)
        {
            State m, p;
            if (!Path.Enter(w, s.Push(change), by - s.t, out m) || !Path.Leave(w, m, out p))
                return null;
            m = Path.Lowest(w, m);
            p = Path.Lowest(w, p);
            Plan q = new Plan { swing = true, at = s.t, change = change, burn = change.Mag };
            q.pass = m.t + Conic.ToLow(w.moon.mu, m.r, m.v);
            q.passHeight = Orbits.Low(w.moon.mu, m.r, m.v) - w.moon.radius;
            q.arrive = p.t + Conic.ToLow(w.mu, p.r, p.v);
            Brakes(w, q, p.After(w, q.arrive - p.t));
            return q;
        }

        /// The braking at the planet, in the air or on the engines. low: the ship at its lowest point there.
        static void Brakes(World w, Plan q, State low)
        {
            q.dips = w.belly != null;
            q.brake = q.dips ? w.belly.Cost(low.r.Mag, low.v.Mag) : low.v.Mag - Conic.Round(w.mu, low.r.Mag);
            q.round = q.dips ? w.belly.takes : 0;
        }

        void Closer()
        {
            double a = turn / Parts / 2, f = home ? 0 : flight * .05;
            for (int i = 0; i < 400 && a > .5; i++)
            {
                double before = found, x = foundAt, y = foundFlight;
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                        Keep(home ? HomeCost(x + j * a) : OutCost(x + j * a, y + k * f), x + j * a, y + k * f);
                if (found < before)
                    continue;
                a /= 2;
                f /= 2;
            }
        }

        bool Start(out V3 change)
        {
            double stop;
            if (!home)
                return OutPath(foundAt, foundFlight, out change, out stop);
            V3 north, south;
            bool x = HomePath(foundAt, 1, out north), y = HomePath(foundAt, -1, out south);
            change = x && (!y || north.Mag < south.Mag) ? north : south;
            return x || y;
        }

        Plan Exact()
        {
            V3 change, more;
            State s = ship.After(w, foundAt);
            if (!Start(out change) || !Aim.Fix(x => Miss(w, x, home, s.t + Late * foundFlight), s.Push(change), 2, out more))
                return null;
            return Judge(w, s, change + more, home, s.t + Late * foundFlight);
        }

        public static double[] Miss(World w, State s, bool home, double by)
        {
            return home ? Path.HomeMiss(w, s) : Path.MoonMiss(w, s, by);
        }

        /// What a burn at this state leads to.
        public static Plan Judge(World w, State s, V3 change, bool home, double by)
        {
            State p;
            Plan q = new Plan { home = home, at = s.t, change = change, burn = change.Mag };
            if (!Arrival(w, s.Push(change), home, by, out p))
                return null;
            p = Path.Lowest(w, p);
            double mu = home ? w.mu : w.moon.mu;
            q.arrive = p.t + Conic.ToLow(mu, p.r, p.v);
            State low = p.After(w, q.arrive - p.t);
            q.brake = low.v.Mag - Conic.Round(mu, low.r.Mag);
            q.back = q.brake + w.Stop();
            if (home)
                Brakes(w, q, low);
            return q;
        }

        /// The state once the ship is round the world it is going to.
        public static bool Arrival(World w, State s, bool home, double by, out State p)
        {
            p = s;
            if (s.atMoon != home)
                return true;
            return home ? Path.Leave(w, s, out p) : Path.Enter(w, s, by - s.t, out p);
        }
    }
}
