// Automatic Moon landing: choosing the spot and proving the trip before anything burns. Plain maths, no KSP.
// It looks along the next orbit for flat ground, works out the burn that lowers the orbit, then flies the whole landing
// ahead in the maths with the same Guide that will fly it. A plan is offered only if that flight lands with fuel left.
// Metres, seconds, tonnes, kN, radians. All limits are our own choice.
using System;
using System.Collections.Generic;

namespace StarshipMoon
{
    public class Plan
    {
        public double burnAt; // s, on the ship's clock: the middle of the lowering burn
        public double low; // m from the centre: the lowest point of the lowered orbit
        public V3 site; // unit: the spot, as the ground lies when planning starts
        public double siteHeight; // m above the world's radius
        public double slope; // steepest rise found under the ship, rad
        public double score; // lower is better
        public double fuel, takes, clear; // from the flight ahead: t burnt, s from the start of planning, least m above ground
    }

    public class Planner
    {
        const int Steps = 120; // burn times tried along one orbit
        const double Lead = 90; // s from planning to the first burn, for turning the ship
        const double SlopeOk = .1; // rad, about 6 degrees. The ship tips at about 17
        const double Clear = 500; // m the flight ahead must stay above the ground until it is near the spot
        const double Near = 3000; // m from the spot, where that stops
        const double Spare = 1.1; // times the fuel worked out must be aboard
        const int MostTried = 12; // plans flown ahead before giving up

        public Plan best; // the answer, once done
        public bool done;
        public string why = ""; // there is no answer
        public double missed = -1; // m from the wanted spot to the nearest pass, if one was wanted
        readonly Moon w;
        readonly Ship ship;
        readonly double floor; // m added over the highest ground on the way
        readonly V3 wanted; // unit, or zero for any flat spot
        readonly double reach; // m the ship can move aside from its path
        readonly Func<V3, bool> lit;
        readonly double period;
        readonly int total;
        readonly List<Plan> found = new List<Plan>();
        int step, tried;

        /// wanted: the direction of a place to land near, or zero. lit: is there sunlight at this place.
        public Planner(Moon w, Ship ship, V3 wanted, Func<V3, bool> lit)
        {
            this.w = w;
            this.ship = ship;
            this.wanted = wanted;
            this.lit = lit;
            floor = Math.Max(1000, .001 * w.radius) + w.over;
            reach = Math.Max(600, .003 * w.radius);
            why = Refuse();
            done = why != "";
            period = done ? 0 : Orbit.Period(w.mu, Orbit.Axis(w.mu, ship.r, ship.v));
            total = wanted.Mag > .5 ? 3 * Steps : Steps;
        }

        string Refuse()
        {
            V3 r = ship.r, v = ship.v;
            double a = Orbit.Axis(w.mu, r, v);
            if (a <= 0)
                return "Go into an orbit round this world first";
            if (Orbit.Lowest(w.mu, r, v) < w.radius + 2000)
                return "The orbit is too low to plan a landing. Raise its low point first";
            if (a * (1 + Orbit.Shape(w.mu, r, v).Mag) > 2 * w.radius)
                return "Lower the orbit first: its high point is too far up";
            // braking burns fuel first, so the landing engines carry less than the ship weighs now
            double landed = Math.Max(ship.mass - ship.fuel, ship.mass * Math.Exp(-Math.Sqrt(w.mu / w.radius) / ship.raptors.exhaust));
            if (ship.small.thrust < 1.5 * landed * w.G(w.radius))
                return "The ship is too heavy for its landing engines";
            return ship.raptors.thrust < 2 * ship.mass * w.G(w.radius) ? "There is not enough engine push to land" : "";
        }

        /// Does a little of the work. Call it until done.
        public void Work()
        {
            if (done)
                return;
            if (step < total)
            {
                Try(step++);
                if (step == total)
                    found.Sort((a, b) => a.score.CompareTo(b.score));
                return;
            }
            if (tried >= found.Count || tried >= MostTried)
            {
                done = true;
                why = Reason();
                return;
            }
            Plan p = found[tried++];
            if (!Flight.Ahead(w, ship, p, Near))
                return;
            if (p.clear < Clear || p.fuel * Spare > ship.fuel)
                return;
            best = p;
            done = true;
        }

        string Reason()
        {
            if (wanted.Mag > .5 && missed > reach)
                return "Your orbit passes " + (missed / 1000).ToString("F0") + " km from the target. Tilt the orbit to pass over it, or clear the target";
            if (found.Count == 0)
                return "No flat ground was found under this orbit. Try again, or tilt the orbit";
            return "No safe way down was found with the fuel aboard";
        }

        /// The ground at a place in space, t seconds from now, as a direction at the start of planning.
        V3 Under(V3 r, double t)
        {
            return r.Unit.Turned(w.spin * -t);
        }

        void Try(int i)
        {
            double t = Lead + period * i / Steps;
            V3 r = ship.r, v = ship.v;
            Orbit.Later(w.mu, ref r, ref v, t);
            // where the lowest point will be, first for a guess at its height
            Plan p = new Plan { burnAt = ship.time + t, low = w.radius + floor };
            V3 axis = V3.Cross(r, v).Unit;
            for (int k = 0; k < 2; k++)
            {
                V3 to = After(r, v, p.low);
                p.low = w.radius + floor + Highest(to, axis, t);
            }
            if (Orbit.Lowest(w.mu, r, v) < p.low)
                return;
            V3 slow = v - v.Unit * Orbit.Braking(w.mu, r, v, p.low);
            double half = Orbit.Period(w.mu, Orbit.Axis(w.mu, r, slow)) / 2;
            double brake = Distance(p.low);
            V3 end = After(r, v, p.low).Turned(axis * (brake * .5 / w.radius));
            Search(p, end, axis, t + half, brake);
        }

        V3 After(V3 r, V3 v, double low)
        {
            return Orbit.Shape(w.mu, r, v - v.Unit * Orbit.Braking(w.mu, r, v, low)).Unit;
        }

        double Distance(double low)
        {
            double full = Guide.Pull(w, ship) * Guide.Start;
            return w.mu / low / (2 * full);
        }

        /// The highest ground from well before the braking to its end.
        double Highest(V3 low, V3 axis, double t)
        {
            double top = -1e9, arc = 2.5 * Distance(w.radius) / w.radius;
            for (int k = 0; k <= 10; k++)
                top = Math.Max(top, w.ground(Under(low.Turned(axis * (arc * (k / 10.0 - .7))), t)));
            return top;
        }

        // ---- the spot itself
        void Search(Plan p, V3 end, V3 axis, double t, double brake)
        {
            V3 here = Under(end, t), side = Under(axis, t);
            if (wanted.Mag > .5)
            {
                double along = Math.Asin(V3.Dot(V3.Cross(here, wanted), side)) * w.radius;
                double across = Math.Abs(Math.Asin(V3.Dot(wanted, side))) * w.radius;
                if (V3.Dot(here, wanted) < 0 || Math.Abs(along) > Math.Max(brake * .3, w.radius * 4 / Steps))
                    return;
                missed = missed < 0 ? across : Math.Min(missed, across);
                if (across > reach)
                    return;
                Ring(p, wanted, side, 200, t);
                return;
            }
            Ring(p, here, side, Math.Min(2500, brake * .1), t);
        }

        /// Tries spots around a place and keeps the flattest.
        void Ring(Plan p, V3 centre, V3 side, double size, double t)
        {
            V3 ahead = V3.Cross(side, centre).Unit;
            double least = 1e9;
            for (int k = 0; k < 12; k++)
            {
                double a = 2 * Math.PI * k / 12, far = size * (1 + k % 3 * .4) / w.radius;
                V3 spot = (centre + ahead * (Math.Cos(a) * far) + side * (Math.Sin(a) * Math.Min(far, reach / 2 / w.radius))).Unit;
                double s = Slope(w, spot, 1);
                if (s >= least)
                    continue;
                least = s;
                p.site = spot;
            }
            p.slope = Slope(w, p.site, 3);
            if (p.slope > SlopeOk)
                return;
            p.siteHeight = w.ground(p.site);
            p.score = p.slope / .02 + t / period * 2 + (lit(p.site) ? 0 : 10);
            found.Add(p);
        }

        /// The steepest slope from the middle to a ring of points: 12 m, 25 m and 50 m out.
        public static double Slope(Moon w, V3 spot, int rings)
        {
            V3 a = V3.Cross(spot, Math.Abs(spot.x) < .8 ? new V3(1, 0, 0) : new V3(0, 1, 0)).Unit, b = V3.Cross(spot, a);
            double middle = w.ground(spot), worst = 0;
            for (int ring = 0; ring < rings; ring++)
            {
                double far = rings == 1 ? 25 : 12.5 * (1 << ring);
                for (int k = 0; k < 4 * rings; k++)
                {
                    double at = 2 * Math.PI * k / (4 * rings);
                    V3 to = (spot + (a * Math.Cos(at) + b * Math.Sin(at)) * (far / w.radius)).Unit;
                    worst = Math.Max(worst, Math.Abs(w.ground(to) - middle) / far);
                }
            }
            return Math.Atan(worst);
        }
    }

    /// The whole landing flown ahead with perfect engines and a slow turn.
    public static class Flight
    {
        const double Turn = .07; // rad/s
        const double Longest = 60000; // steps

        /// True if it lands. Fills in what it takes.
        public static bool Ahead(Moon w, Ship s, Plan p, double near)
        {
            Guide g = new Guide(w, p.burnAt, p.low);
            double began = s.time, had = s.fuel;
            p.clear = 1e9;
            for (int i = 0; i < Longest; i++)
            {
                s.site = p.site.Turned(w.spin * (s.time - began)) * (w.radius + p.siteHeight);
                V3 below = s.r.Unit.Turned(w.spin * (began - s.time));
                double over = s.r.Mag - s.feet - w.radius - w.ground(below);
                s.above = over;
                s.standing = over <= 0;
                s.legsDown = g.Low;
                Order o = g.Go(s);
                if (g.off > near)
                    p.clear = Math.Min(p.clear, over);
                if (g.stage == Stage.Down || g.stage == Stage.Failed)
                    break;
                if (s.fuel <= 0 || over < -30 || over <= 0 && g.stage != Stage.Final)
                    return false;
                Move(w, ref s, o, o.wait > 20 ? 10 : g.Low ? .1 : .25);
            }
            p.fuel = had - s.fuel;
            p.takes = s.time - began;
            return g.stage == Stage.Down;
        }

        public static void Move(Moon w, ref Ship s, Order o, double dt)
        {
            double turn = s.nose.Angle(o.nose);
            if (turn > 1e-9)
                s.nose = s.nose.Turned(V3.Cross(s.nose, o.nose).Unit * Math.Min(turn, Turn * dt)).Unit;
            s.time += dt;
            if (s.standing)
            {
                s.v = V3.Cross(w.spin, s.r);
                s.r = s.r + s.v * dt;
                return;
            }
            if (o.engines == 0 || o.throttle <= 0)
            {
                Orbit.Later(w.mu, ref s.r, ref s.v, dt);
                return;
            }
            Engines e = o.engines == 1 ? s.raptors : s.small;
            double push = o.throttle * e.thrust, burn = push / e.exhaust * dt;
            V3 a = s.nose * (push / s.mass) - s.r.Unit * w.G(s.r.Mag);
            s.r = s.r + s.v * dt + a * (dt * dt / 2);
            s.v = s.v + a * dt;
            s.mass -= burn;
            s.fuel -= burn;
        }
    }
}
