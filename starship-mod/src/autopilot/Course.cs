// The planned climb: the whole way from liftoff to the end of the long burn, flown ahead once with the autopilot's own
// guidance, the engines as designed and nothing broken. The flight recorder compares the real path with it, second by
// second. An agency calls the two "nominal" and "as flown"; the difference is the drift.
// Nothing steers by it. Plain maths, no KSP.
using System;
using System.Collections.Generic;

namespace StarshipAutopilot
{
    /// Engines of one kind, all together: push in space, and efficiency in space and at 1 atmosphere.
    public struct Burns
    {
        public double push; // kN
        public double space; // s
        public double ground; // s

        public double Push(double atm)
        {
            return push * Isp(atm) / Math.Max(1, space);
        }

        public double Flow
        {
            get { return push / (Math.Max(1, space) * Guide.G0); }
        } // t/s

        double Isp(double atm)
        {
            return Math.Max(0, space + (ground - space) * atm);
        }
    }

    /// The rocket at the moment the plan is made.
    public class Stack
    {
        public V3 r; // from the planet's center, m
        public V3 v; // over the ground, m/s
        public V3 nose;
        public double ship; // the ship without its fuel, t
        public double shipFuel; // t
        public double boostFuel; // t; 0: on its own already
        public Guide boost; // the booster's guidance, for the fuel it keeps; it also knows the booster's weight and engines
        public Burns[] engines; // the ship's
        public double side = 40; // m2 of drag, nose first
    }

    public class Course
    {
        const double Longest = 1500; // s
        const double Dt = .25; // s
        const double TurnRate = .07; // rad/s the nose turns at, as in our test flights
        const int Engines = 33;

        readonly List<Spherical> path = new List<Spherical>(); // one a second
        readonly Globe globe;

        /// Seconds from the start to separation, and to the end of the plan. -1: no separation.
        public double Separation { get; private set; }
        public double End
        {
            get { return path.Count - 1; }
        }

        /// globe: the planet's axes at the moment of the plan. c: a climb that nobody else uses, with a World of its own.
        public Course(Globe globe, Climb c, Stack s)
        {
            this.globe = globe;
            Separation = -1;
            Fly(c, s);
            Headings();
        }

        void Fly(Climb c, Stack s)
        {
            World w = c.w;
            var air = new Guide(w, new Booster());
            V3 r = s.r,
                v = s.v,
                nose = s.nose;
            double ship = s.shipFuel,
                boost = s.boostFuel,
                need = 0,
                check = 0;
            int steps = (int)(Longest / Dt),
                second = (int)Math.Round(1 / Dt);
            for (int i = 0; i <= steps && ship > 0; i++)
            {
                double t = i * Dt,
                    h = r.Mag - w.radius,
                    atm = h < w.top ? w.air(h).p / 101.325 : 0,
                    q;
                if (i % second == 0)
                    path.Add(globe.From(r, v));
                bool on = boost > 0;
                double push,
                    flow,
                    mass = s.ship + ship + (on ? boost + s.boost.b.dry : 0);
                Power(s, on, atm, out push, out flow);
                Order o = c.Step(r, v, mass, push, push / flow, on);
                if (c.leg == Leg.Orbit || c.Rounding)
                    return;
                nose = Ahead.Toward(nose, o.nose, TurnRate * Dt);
                V3 a = air.Accel(r, v, mass, s.side, out q) + nose * (push * o.throttle / mass),
                    v1 = v + a * Dt;
                r = r + (v + v1) * (.5 * Dt);
                v = v1;
                c.Drift(Dt);
                if (!on)
                {
                    ship -= flow * o.throttle * Dt;
                    continue;
                }
                boost -= flow * o.throttle * Dt;
                if (h > .25 * w.top && t >= check)
                {
                    check = t + 1;
                    need = s.boost.FuelNeeded(r, v);
                }
                if (boost > need || need > 900)
                    continue;
                boost = 0;
                Separation = t;
            }
        }

        static void Power(Stack s, bool on, double atm, out double push, out double flow)
        {
            push = flow = 0;
            if (on)
            {
                push = s.boost.b.Thrust(Engines, atm * 101.325);
                flow = push / (s.boost.b.Isp(atm * 101.325) * Guide.G0);
                return;
            }
            foreach (Burns b in s.engines)
            {
                push += b.Push(atm);
                flow += b.Flow;
            }
        }

        /// Straight up there is no heading, so the first real one counts from the start.
        void Headings()
        {
            const double Steep = 1.5; // rad
            int first = path.FindIndex(p => p.climb < Steep && p.speed > 20);
            for (int i = 0; i < first; i++)
            {
                Spherical p = path[i];
                p.heading = path[first].heading;
                path[i] = p;
            }
        }

        /// How far it is from the planned place t seconds after the start, m: above, to the right, ahead. Null outside
        /// the plan. now: the same planet's axes at this moment.
        public double[] Drift(double t, Spherical now)
        {
            if (t < 0 || t >= End)
                return null;
            int i = (int)t;
            double k = t - i;
            Spherical a = path[i],
                b = path[i + 1];
            double lat = a.latitude + (b.latitude - a.latitude) * k,
                lon = a.longitude + Turn(b.longitude - a.longitude) * k,
                radius = a.radius + (b.radius - a.radius) * k,
                north = (now.latitude - lat) * radius,
                east = Turn(now.longitude - lon) * Math.Cos(lat) * radius,
                c = Math.Cos(a.heading),
                s = Math.Sin(a.heading);
            return new[] { now.radius - radius, east * c - north * s, north * c + east * s };
        }

        static double Turn(double a)
        {
            return Math.IEEERemainder(a, 2 * Math.PI);
        }
    }
}
