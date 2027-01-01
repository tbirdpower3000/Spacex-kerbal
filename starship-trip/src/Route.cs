// Finds the trip: when to burn, which way and how hard. Plain maths, no KSP. Call Work until done is true; each call is short, so
// the game doesn't freeze while it looks.
// Out: Lambert's problem from the ship's own orbit to the moon, over every start in the coming weeks and several flying times.
// Home: every start in the coming weeks from the orbit round the moon, onto a path that drops to the planet.
// Both are then put exactly right with Aim. Waiting has a price, because a trip that is a little cheaper in two weeks isn't better.
using System;
using System.Collections.Generic;
using StarshipRefuel;

namespace StarshipTrip
{
    public class Plan
    {
        public bool home;
        public double at; // s, the middle of the burn
        public V3 change; // m/s
        public double burn, brake; // m/s: leaving, and braking at the other end
        public double back; // m/s: what the way home takes later, on a trip to the moon
        public bool dips; // it brakes in the air at home
        public double round; // s that takes, about
        public double arrive; // s, when it is lowest at the other end

        /// Whether the fuel covers this leg, with 3 % and 20 m/s to spare. t, t, m/s.
        public bool Enough(double mass, double fuel, double exhaust)
        {
            return exhaust * Math.Log(mass / Math.Max(1, mass - fuel)) > 1.03 * (burn + brake) + 20;
        }
    }

    public class Route
    {
        public const double Wait = 1 / 1500.0; // m/s: what one second of waiting may cost. 25 minutes for 1 m/s, as for docking and launching
        const double Soonest = 180; // s before the engines start, to turn the ship
        public const double Late = 1.3; // of the flying time: meeting the moon later than that isn't this flight
        const double Month = .6; // of the moon's time round the planet: how far ahead to look
        const int Parts = 36; // starts tried in each time round
        const int Lot = 40; // tries in one call
        static readonly double[] Flights = { .7, .8, .9, 1, 1.1 }; // of the cheapest flying time

        public bool done;
        public Plan best; // null when nothing was found
        public string why = "";
        readonly World w;
        readonly Reading now;
        readonly State ship;
        readonly bool home;
        readonly double turn, month, flight, least; // s, s, s, m/s
        double at; // s from the start
        double found = 1e99, foundAt, foundFlight; // m/s, s, s: the best so far
        readonly List<double[]> others = new List<double[]>(); // what was best before that: price, start, flight

        public Route(World w, Reading now)
        {
            this.w = w;
            this.now = now;
            ship = now.s;
            home = ship.atMoon;
            turn = Orbits.Period(home ? w.moon.mu : w.mu, ship.r, ship.v);
            month = Orbits.Period(w.mu, w.moon.r0, w.moon.v0);
            double r = ship.r.Mag, far = w.moon.r0.Mag, half = (r + far) / 2;
            flight = Math.PI * Math.Sqrt(half * half * half / w.mu);
            least = home ? 0 : Cheapest(w, r);
            at = Soonest;
        }

        /// The ship when the planning began.
        public State From
        {
            get { return ship; }
        }

        /// m/s for the burn and the braking on the textbook path. Real ones cost about this or more.
        static double Cheapest(World w, double r)
        {
            double far = w.moon.r0.Mag, half = (r + far) / 2;
            double fast = Math.Sqrt(w.mu * (2 / r - 1 / half)), slow = Math.Sqrt(w.mu * (2 / far - 1 / half));
            return fast - Conic.Round(w.mu, r) + Stop(w, w.moon.v0.Mag - slow);
        }

        /// m/s to brake from this speed at the edge of the moon's pull into the low orbit.
        static double Stop(World w, double speed)
        {
            double low = w.moon.radius + w.moon.low, left2 = speed * speed - 2 * w.moon.mu / w.moon.edge;
            return Conic.Fast(w.moon.mu, low, left2) - Conic.Round(w.moon.mu, low);
        }

        public void Work()
        {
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
            return a - Guide.Long(now, speed) / 2 >= Soonest;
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
            return !OutPath(a, f, out change, out stop) || !InTime(a, change.Mag) ? 1e99 : change.Mag + stop + a * Wait;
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
            done = true;
            if (found > 1e98)
            {
                why = "No way found from this orbit";
                return;
            }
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
            double mu = home ? w.mu : w.moon.mu;
            q.arrive = p.t + Conic.ToLow(mu, p.r, p.v);
            State low = p.After(w, q.arrive - p.t);
            q.brake = low.v.Mag - Conic.Round(mu, low.r.Mag);
            q.back = q.brake + w.Stop();
            q.dips = home && w.belly != null;
            if (q.dips)
            {
                q.brake = w.belly.Cost(low.r.Mag, low.v.Mag);
                q.round = w.belly.takes;
            }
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
