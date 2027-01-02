// All the worlds pulling at once, the kind of gravity Principia has, for test flights of the Moon trip autopilot. Our own sum, not Principia's code.
// Planet, moon, sun and a second moon pull as points; the real Earth is also flattened (J2). Places come from the tables worlds.py writes.
// Metres, seconds, seen from the planet.
using System;
using System.Collections.Generic;
using System.IO;
using StarshipRefuel;

namespace StarshipTrip
{
    public class NBody
    {
        readonly double planet, moon, sun, other, flat; // m3/s2; flat: 1.5 J2 mu R2
        readonly double step;
        readonly List<double[]> row = new List<double[]>();

        public NBody(string file, bool earth)
        {
            foreach (string line in File.ReadLines(file))
                row.Add(Array.ConvertAll(line.Split(' '), double.Parse));
            step = row[1][0] - row[0][0];
            planet = earth ? 3.986004418e14 : 3.5316e12;
            moon = earth ? 4.9028e12 : 6.5138398e10;
            sun = earth ? 1.32712440018e20 : 1.1723328e18;
            other = earth ? 0 : 1.7658e9;
            flat = earth ? 1.5 * 1.08262668e-3 * planet * 6378137.0 * 6378137.0 : 0;
        }

        static V3 At(double[] a, int i)
        {
            return new V3(a[i], a[i + 1], a[i + 2]);
        }

        int Row(double t)
        {
            int i = (int)Math.Floor(t / step);
            if (i < 0 || i + 1 >= row.Count)
                throw new InvalidOperationException("the table of worlds ends before " + t);
            return i;
        }

        /// The moon now, between two rows of the table (cubic, from places and speeds).
        public void Moon(double t, out V3 r, out V3 v)
        {
            int i = Row(t);
            double x = (t - row[i][0]) / step, y = x * x, z = y * x;
            V3 a = At(row[i], 1), u = At(row[i], 4) * step, b = At(row[i + 1], 1), w = At(row[i + 1], 4) * step;
            r = a * (2 * z - 3 * y + 1) + u * (z - 2 * y + x) + b * (3 * y - 2 * z) + w * (z - y);
            v = (a * (6 * y - 6 * x) + u * (3 * y - 4 * x + 1) + b * (6 * x - 6 * y) + w * (3 * y - 2 * x)) * (1 / step);
        }

        V3 Far(double t, int column)
        {
            int i = Row(t);
            double x = (t - row[i][0]) / step;
            return At(row[i], column) * (1 - x) + At(row[i + 1], column) * x;
        }

        static V3 Tide(double mu, V3 world, V3 r)
        {
            V3 d = world - r;
            double a = d.Mag, b = world.Mag;
            return d * (mu / (a * a * a)) - world * (mu / (b * b * b));
        }

        public V3 Pull(V3 r, double t)
        {
            V3 m, u;
            Moon(t, out m, out u);
            double d = r.Mag, k = flat / Math.Pow(d, 5), q = 5 * r.z * r.z / (d * d);
            V3 g = r * (-planet / (d * d * d)) + Tide(moon, m, r) + Tide(sun, Far(t, 7), r);
            if (other > 0)
                g = g + Tide(other, Far(t, 10), r);
            return g + new V3(k * r.x * (q - 1), k * r.y * (q - 1), k * r.z * (q - 3));
        }

        /// Seen from the planet, whichever world it was counted from.
        public State ToPlanet(State s)
        {
            V3 m, u;
            Moon(s.t, out m, out u);
            return s.atMoon ? new State { t = s.t, r = s.r + m, v = s.v + u } : s;
        }

        /// As KSP shows it: counted from the moon inside its sphere of influence.
        public State ToNearest(State s, double edge)
        {
            V3 m, u;
            Moon(s.t, out m, out u);
            return (s.r - m).Mag < edge ? new State { atMoon = true, t = s.t, r = s.r - m, v = s.v - u } : s;
        }

        /// One step under a steady push.
        public State Step(State s, V3 push, double dt)
        {
            double h = dt / 2, t = s.t;
            V3 a = Pull(s.r, t) + push, v2 = s.v + a * h, b = Pull(s.r + s.v * h, t + h) + push;
            V3 v3 = s.v + b * h, c = Pull(s.r + v2 * h, t + h) + push, v4 = s.v + c * dt, d = Pull(s.r + v3 * dt, t + dt) + push;
            return new State { t = t + dt, r = s.r + (s.v + v2 * 2 + v3 * 2 + v4) * (dt / 6), v = s.v + (a + b * 2 + c * 2 + d) * (dt / 6) };
        }

        /// s: the longest step that stays exact here.
        public double Long(State s)
        {
            V3 m, u;
            Moon(s.t, out m, out u);
            double a = Math.Sqrt(Math.Pow(s.r.Mag, 3) / planet), b = Math.Sqrt(Math.Pow((s.r - m).Mag, 3) / moon);
            return Math.Min(600, .03 * Math.Min(a, b));
        }

        /// Coasts until then, or until KSP would count the ship from the other world.
        public State Coast(State s, double until, double edge)
        {
            bool was = s.atMoon;
            State p = ToPlanet(s);
            for (int i = 0; i < 5000000 && p.t < until - 1e-6; i++)
            {
                p = Step(p, new V3(0, 0, 0), Math.Min(Long(p), until - p.t));
                if (ToNearest(p, edge).atMoon != was)
                    break;
            }
            return ToNearest(p, edge);
        }

        // ---- for the trial guidance (prototype.py)
        const double Mark = 1800; // s between the places kept along a long coast
        State from;
        readonly List<State> kept = new List<State>();

        State Run(State p, double until)
        {
            for (int i = 0; i < 5000000 && p.t < until - 1e-6; i++)
                p = Step(p, new V3(0, 0, 0), Math.Min(Long(p), until - p.t));
            return p;
        }

        /// Where the ship is so much later, counted from the same world as before.
        public State After(State s, double seconds)
        {
            State p = ToPlanet(s);
            if (seconds < 0)
                p = Back(p, seconds);
            else if (seconds < 4 * Mark)
                p = Run(p, s.t + seconds);
            else
                p = Kept(p, seconds);
            V3 m, u;
            Moon(p.t, out m, out u);
            return s.atMoon ? new State { atMoon = true, t = p.t, r = p.r - m, v = p.v - u } : p;
        }

        State Back(State p, double seconds)
        {
            double until = p.t + seconds;
            for (int i = 0; i < 5000000 && p.t > until + 1e-6; i++)
                p = Step(p, new V3(0, 0, 0), -Math.Min(Long(p), p.t - until));
            return p;
        }

        // the search asks for thousands of moments of one long coast, so places along it are kept
        State Kept(State p, double seconds)
        {
            if (kept.Count == 0 || from.t != p.t || (from.r - p.r).Mag > 0 || (from.v - p.v).Mag > 0)
            {
                kept.Clear();
                kept.Add(p);
                from = p;
            }
            int n = (int)(seconds / Mark);
            while (kept.Count <= n)
                kept.Add(Run(kept[kept.Count - 1], p.t + kept.Count * Mark));
            return Run(kept[n], p.t + seconds);
        }

        /// Coasts until the ship changes from one world to the other. false: it doesn't within that many seconds.
        public bool Cross(State s, double within, double edge, out State at)
        {
            at = Coast(s, s.t + within, edge);
            return at.atMoon != s.atMoon;
        }

        /// The ship one step before its lowest point round the world it is counted from, or as it is when that is behind it.
        public State Lowest(State s)
        {
            // fresh from the moon it may still be rising from the planet: over the top first
            V3 m, u;
            Moon(s.t, out m, out u);
            bool high = !s.atMoon && s.r.Mag > .3 * m.Mag;
            for (int i = 0; i < 20000 && high && V3.Dot(s.r, s.v) >= 0; i++)
                s = After(s, Long(ToPlanet(s)));
            State p = s;
            for (int i = 0; i < 200000 && V3.Dot(s.r, s.v) < 0; i++)
            {
                p = s;
                s = After(s, Long(ToPlanet(s)) / 4);
            }
            return p;
        }
    }
}
