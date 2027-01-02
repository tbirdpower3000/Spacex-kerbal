// Every world pulling at once, the way the real sky and the mod Principia have it. Only for a game with Principia in it: in plain KSP
// Moon.real is null, nothing here runs, and the trip is worked out with one world at a time as before.
// Principia tells other mods nothing about the time to come, so this works it out: it reads where the planet, its moons and the star are
// now, and moves them and the ship on step by step. The real Earth is flattened too, which turns a low orbit by several degrees a day.
// Left out: the other planets, and the finer bumps in the gravity of Earth and Moon. Our own sums, not Principia's code.
// Metres, seconds, seen from the planet, in the trip's axes. Plain maths, no KSP.
using System;
using System.Collections.Generic;
using StarshipRefuel;

namespace StarshipTrip
{
    /// A world flattened by its own spin.
    public struct Oblate
    {
        public double much; // m5/s2: 1.5 J2 mu R2. 0: a ball
        public V3 axis;

        public Oblate(double j2, double mu, double radius, V3 axis)
        {
            much = 1.5 * j2 * mu * radius * radius;
            this.axis = axis.Unit;
        }

        /// What the flattening adds to the pull at r, seen from its centre.
        public V3 Pull(V3 r)
        {
            double d2 = V3.Dot(r, r), up = V3.Dot(r, axis), k = much / (d2 * d2 * Math.Sqrt(d2));
            return r * (k * (5 * up * up / d2 - 1)) - axis * (2 * k * up);
        }
    }

    public class Heavens
    {
        public const double EarthJ2 = 1.08262668e-3, EarthRadius = 6378136.3; // as Principia has them, from the EGM2008 model
        const double Share = .01; // of a radian: how far a world moves between two rows
        const int Rows = 40000; // the most, so that it always ends: 4 years at the real Moon, 100 days at the Mun
        const int Steps = 400000; // the most in one coast
        const double Mark = 1800; // s between the places kept along a long coast
        const double Longest = 7200; // s, the ship's longest step
        public double fine = .03; // rad, the ship's step
        protected readonly double planet; // m3/s2
        readonly Oblate flat;
        readonly double t0;
        readonly List<double> mu = new List<double>();
        protected readonly List<V3[]> place = new List<V3[]>(), speed = new List<V3[]>(); // a row: the trip's moon first, then the others and the star
        protected double step; // s between two rows
        State from;
        readonly List<State> kept = new List<State>();

        public Heavens(double planet, Oblate flat, double t0)
        {
            this.planet = planet;
            this.flat = flat;
            this.t0 = t0;
        }

        /// A world that pulls: the trip's moon first, then the other moons and the star. Where it is at t0.
        public void Add(double pull, V3 r, V3 v)
        {
            mu.Add(pull);
            if (place.Count == 0)
            {
                place.Add(new V3[0]);
                speed.Add(new V3[0]);
                step = 1e99;
            }
            place[0] = With(place[0], r);
            speed[0] = With(speed[0], v);
            step = Math.Min(step, Share * Math.Sqrt(Math.Pow(r.Mag, 3) / (planet + pull)));
        }

        static V3[] With(V3[] a, V3 b)
        {
            V3[] c = new V3[a.Length + 1];
            a.CopyTo(c, 0);
            c[a.Length] = b;
            return c;
        }

        // ---- the worlds
        static V3 To(double mu, V3 d)
        {
            double a = V3.Dot(d, d);
            return d * (mu / (a * Math.Sqrt(a)));
        }

        /// How the worlds pull each other, seen from the planet, which is pulled too.
        V3[] Worlds(V3[] r)
        {
            V3[] g = new V3[r.Length];
            V3 own = new V3(0, 0, 0);
            for (int i = 0; i < r.Length; i++)
                own = own + To(mu[i], r[i]);
            for (int i = 0; i < r.Length; i++)
            {
                g[i] = To(planet, -r[i]) - own + flat.Pull(r[i]);
                for (int j = 0; j < r.Length; j++)
                    if (j != i)
                        g[i] = g[i] + To(mu[j], r[j] - r[i]);
            }
            return g;
        }

        static V3[] On(V3[] a, V3[] b, double k, V3[] c, double q)
        {
            V3[] d = new V3[a.Length];
            for (int i = 0; i < a.Length; i++)
                d[i] = a[i] + b[i] * k + c[i] * q;
            return d;
        }

        /// One more row (Nystrom's fourth-order step, for pulls that don't depend on speed).
        void Lay()
        {
            V3[] r = place[place.Count - 1], v = speed[speed.Count - 1];
            double h = step;
            V3[] a = Worlds(r), b = Worlds(On(r, v, h / 2, a, h * h / 8)), c = Worlds(On(r, v, h, b, h * h / 2)), sum = On(a, b, 2, c, 0);
            place.Add(On(r, v, h, sum, h * h / 6));
            speed.Add(On(v, On(a, b, 4, c, 1), h / 6, c, 0));
        }

        /// The row before this moment, and how far it is to the next one, 0 to 1.
        int Row(double t, out double share)
        {
            double at = (t - t0) / step;
            int i = (int)Math.Max(0, Math.Min(Rows, Math.Floor(at)));
            while (place.Count < i + 2)
                Lay();
            share = Math.Min(at - i, 1);
            return i;
        }

        /// A world between two rows (a cubic through both places and speeds).
        V3 Between(int i, int world, double x)
        {
            double y = x * x, z = y * x;
            return place[i][world] * (2 * z - 3 * y + 1) + speed[i][world] * ((z - 2 * y + x) * step)
                + place[i + 1][world] * (3 * y - 2 * z) + speed[i + 1][world] * ((z - y) * step);
        }

        /// The trip's moon at this moment.
        public void Moon(double t, out V3 r, out V3 v)
        {
            Place(0, t, out r, out v);
        }

        /// A world at this moment, by its number in the order they were added.
        protected void Place(int k, double t, out V3 r, out V3 v)
        {
            double x;
            int i = Row(t, out x);
            r = Between(i, k, x);
            double y = x * x;
            v = (place[i][k] - place[i + 1][k]) * ((6 * y - 6 * x) / step) + speed[i][k] * (3 * y - 4 * x + 1) + speed[i + 1][k] * (3 * y - 2 * x);
        }

        // ---- the ship
        /// What pulls a ship at r, m/s2.
        protected virtual V3 Pull(V3 r, double t)
        {
            return To(-planet, r) + Extra(r, t);
        }

        /// The part of it that doesn't come from a round planet.
        public V3 Extra(V3 r, double t)
        {
            double x;
            int i = Row(t, out x);
            V3 g = new V3(0, 0, 0);
            if (flat.much > 0)
                g = g + flat.Pull(r);
            for (int k = 0; k < mu.Count; k++)
            {
                V3 w = Between(i, k, x);
                g = g + To(mu[k], w - r) - To(mu[k], w);
            }
            return g;
        }

        /// s: the longest step that stays exact here.
        double Long(State s)
        {
            V3 m, u;
            Moon(s.t, out m, out u);
            V3 d = s.r - m;
            double a = V3.Dot(s.r, s.r), b = V3.Dot(d, d);
            return Math.Min(Longest, fine * Math.Sqrt(Math.Min(a * Math.Sqrt(a) / planet, b * Math.Sqrt(b) / mu[0])));
        }

        protected State Step(State s, double h)
        {
            V3 a = Pull(s.r, s.t), b = Pull(s.r + s.v * (h / 2) + a * (h * h / 8), s.t + h / 2), c = Pull(s.r + s.v * h + b * (h * h / 2), s.t + h);
            s.r = s.r + s.v * h + (a + b * 2) * (h * h / 6);
            s.v = s.v + (a + b * 4 + c) * (h / 6);
            s.t += h;
            return s;
        }

        /// Forward or back to this moment.
        State Run(State s, double until)
        {
            double side = until < s.t ? -1 : 1;
            for (int i = 0; i < Steps && Math.Abs(until - s.t) > 1e-6; i++)
                s = Step(s, side * Math.Min(Long(s), Math.Abs(until - s.t)));
            return s;
        }

        /// Counted from the planet, or from the moon.
        public State From(State s, bool moon)
        {
            if (s.atMoon == moon)
                return s;
            V3 m, u;
            Moon(s.t, out m, out u);
            double k = moon ? -1 : 1;
            return new State { atMoon = moon, t = s.t, r = s.r + m * k, v = s.v + u * k };
        }

        /// Where the ship is so much later, counted from the same world as before.
        public State After(State s, double seconds)
        {
            State p = From(s, false);
            if (seconds < 4 * Mark)
                return From(Run(p, s.t + seconds), s.atMoon);
            bool again = from.t == p.t && (from.r - p.r).Mag <= 0 && (from.v - p.v).Mag <= 0;
            if (!again)
                kept.Clear();
            from = p;
            return From(again ? Kept(p, seconds) : Run(p, s.t + seconds), s.atMoon);
        }

        // the search asks for thousands of moments of one long coast, so from the second question on places along it are kept
        State Kept(State p, double seconds)
        {
            if (kept.Count == 0)
                kept.Add(p);
            int n = (int)Math.Min(seconds / Mark, Rows);
            while (kept.Count <= n)
                kept.Add(Run(kept[kept.Count - 1], p.t + kept.Count * Mark));
            return Run(kept[n], p.t + seconds);
        }

        /// Coasts until KSP counts the ship from the other world. false: it doesn't within that many seconds, and at is where it is then.
        public bool Cross(State s, double within, double edge, out State at)
        {
            State p = From(s, false);
            double until = s.t + within;
            bool there = s.atMoon;
            for (int i = 0; i < Steps && there == s.atMoon && p.t < until - 1e-6; i++)
            {
                p = Step(p, Math.Min(Long(p), until - p.t));
                there = From(p, true).r.Mag < edge;
            }
            at = From(p, there);
            return there != s.atMoon;
        }

        /// The ship just before its lowest point round the world it is counted from, or as it is when that is behind it. Near that point one
        /// orbit round one world tells the height and the time well enough; from far off it doesn't.
        public State Lowest(State s)
        {
            const double Most = 40 * 86400; // s
            V3 m, u;
            Moon(s.t, out m, out u);
            double until = s.t + Most;
            // fresh from the moon it may still be rising from the planet: over the top first
            State p = s;
            bool high = !s.atMoon && s.r.Mag > .3 * m.Mag;
            for (int i = 0; i < Steps && high && V3.Dot(p.r, p.v) >= 0; i++)
            {
                if (p.t > until || p.r.Mag > 4 * m.Mag)
                    return s; // it isn't coming back
                p = Step(p, Long(p));
            }
            State low = p;
            for (int i = 0; i < Steps && p.t < until && V3.Dot(p.r, p.v) < 0; i++)
            {
                low = p;
                p = After(p, Long(From(p, false)) / 4);
            }
            return low;
        }
    }
}
