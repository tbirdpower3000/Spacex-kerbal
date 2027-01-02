// The sky the test flights fly in when every world pulls at once. It knows more than the guidance does, as Principia will: finer steps, and
// the next bumps in the gravity of Earth (J3, J4) and the Moon (J2). The guidance only gets what it can read in the game: where the worlds
// are at one moment. With TRIP_TABLE=<moon.txt from physics-study/worlds.py> the real Moon and Sun move as NASA's DE440 has them, with every
// planet's pull in it.
using System;
using System.Collections.Generic;
using System.IO;
using StarshipRefuel;

namespace StarshipTrip
{
    public class Truth : Heavens
    {
        const double J3 = -2.5324e-6, J4 = -1.6199e-6, MoonJ2 = 2.0322e-4, MoonRadius = 1.738e6; // EGM2008 and GRGM, as Principia has them
        const double Sun = 1.32712440018e20, Star = 1.1723328e18, Lean = 23.44 * Math.PI / 180;
        readonly bool earth;
        readonly double[] pulls;
        readonly Oblate moon;
        V3 push;

        Truth(double planet, bool earth, double[] pulls) : base(planet, Flat(planet, earth), 0)
        {
            this.earth = earth;
            this.pulls = pulls;
            fine = .015;
            moon = new Oblate(MoonJ2, pulls[0], MoonRadius, new V3(0, -Math.Sin(Lean), Math.Cos(Lean)));
        }

        static Oblate Flat(double planet, bool earth)
        {
            return new Oblate(earth ? EarthJ2 : 0, planet, EarthRadius, new V3(0, 0, 1));
        }

        /// The sky round this world's planet. others: its other moons.
        public static Truth Of(World w, params Moon[] others)
        {
            bool earth = w.radius > World.Big;
            string table = Environment.GetEnvironmentVariable("TRIP_TABLE");
            List<double> pulls = new List<double> { w.moon.mu };
            foreach (Moon m in others)
                pulls.Add(m.mu);
            pulls.Add(earth ? Sun : Star);
            Truth t = new Truth(w.mu, earth, pulls.ToArray());
            t.Add(w.moon.mu, w.moon.r0, w.moon.v0);
            foreach (Moon m in others)
                t.Add(m.mu, m.r0, m.v0);
            double far = earth ? 1.496e11 : 1.359984e10, tilt = earth ? Lean : 0, fast = Math.Sqrt(pulls[pulls.Count - 1] / far);
            t.Add(pulls[pulls.Count - 1], new V3(0, far * Math.Cos(tilt), far * Math.Sin(tilt)), new V3(-fast, 0, 0));
            if (earth && !string.IsNullOrEmpty(table))
                t.Load(table);
            return t;
        }

        static V3 At(double[] a, int i)
        {
            return new V3(a[i], a[i + 1], a[i + 2]);
        }

        /// Rows of time, the moon's place and speed, and the sun's place.
        void Load(string file)
        {
            double[][] row = Array.ConvertAll(File.ReadAllLines(file), x => Array.ConvertAll(x.Split(' '), double.Parse));
            step = row[1][0] - row[0][0];
            place.Clear();
            speed.Clear();
            for (int i = 0; i < row.Length; i++)
            {
                int a = Math.Max(0, i - 1), b = Math.Min(row.Length - 1, i + 1);
                place.Add(new[] { At(row[i], 1), At(row[i], 7) });
                speed.Add(new[] { At(row[i], 4), (At(row[b], 7) - At(row[a], 7)) * (1 / (row[b][0] - row[a][0])) });
            }
        }

        /// What the guidance is told: the moon as the game shows it now, and every world's place and speed at this moment.
        public void Tell(World w, double t)
        {
            Heavens h = new Heavens(planet, Flat(planet, earth), t);
            w.moon.t0 = t;
            Moon(t, out w.moon.r0, out w.moon.v0);
            for (int i = 0; i < pulls.Length; i++)
            {
                V3 r, v;
                Place(i, t, out r, out v);
                h.Add(pulls[i], r, v);
            }
            w.moon.real = h;
        }

        /// The bumps the guidance isn't told of.
        V3 Bumps(V3 r, V3 m)
        {
            double d = r.Mag, k = planet / (d * d), q = EarthRadius / d, s = r.z / d, s2 = s * s;
            V3 up = r * (1 / d), north = new V3(0, 0, 1);
            double three = J3 * q * q * q, four = J4 * q * q * q * q;
            // pull = -grad of mu/d (1 - sum J (R/d)^n P(s)), split along up and north
            V3 g = up * (k * three * (4 * (2.5 * s2 * s - 1.5 * s) + s * (7.5 * s2 - 1.5))) - north * (k * three * (7.5 * s2 - 1.5));
            g = g + up * (k * four * (5 * (35 * s2 * s2 - 30 * s2 + 3) / 8 + s * (17.5 * s2 * s - 7.5 * s))) - north * (k * four * (17.5 * s2 * s - 7.5 * s));
            return g + moon.Pull(r - m);
        }

        protected override V3 Pull(V3 r, double t)
        {
            V3 g = base.Pull(r, t) + push, m, u;
            if (!earth)
                return g;
            Moon(t, out m, out u);
            return g + Bumps(r, m);
        }

        /// One step of the ship under a push, m/s2, counted from the world KSP counts it from.
        public State Move(State s, V3 a, double dt, double edge)
        {
            push = a;
            State p = Step(From(s, false), dt);
            push = new V3(0, 0, 0);
            return From(p, From(p, true).r.Mag < edge);
        }
    }
}
