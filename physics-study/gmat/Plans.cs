// Writes down the Moon trip autopilot's plans for a game where every world pulls (Heavens.cs), so that GMAT can fly them in its own sky.
//   mono plans.exe <file with the worlds' places> <number of this program> <programs side by side>
// Each line of that file is a start: its time in s, then the Moon and the Sun as seen from the Earth, x y z in m and m/s.
// The autopilot's own files are compiled in unchanged. Plain maths, no KSP.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using StarshipRefuel;

namespace StarshipTrip
{
    static class Plans
    {
        const double Rad = Math.PI / 180, G0 = 9.80665, Sun = 1.32712440018e20;
        static readonly V3 North = new V3(0, 0, 1);

        static V3 At(double[] x, int i)
        {
            return new V3(x[i], x[i + 1], x[i + 2]);
        }

        static void Look(World w, double[] x)
        {
            w.moon.t0 = x[0];
            w.moon.r0 = At(x, 1);
            w.moon.v0 = At(x, 4);
            w.moon.real = new Heavens(w.mu, new Oblate(Heavens.EarthJ2, w.mu, Heavens.EarthRadius, North), x[0]);
            w.moon.real.Add(w.moon.mu, At(x, 1), At(x, 4));
            w.moon.real.Add(Sun, At(x, 7), At(x, 10));
        }

        /// A low orbit round the Earth, or round the Moon near the plane the Moon moves in, which is how a trip ends there.
        static State Low(Random d, World w, double t, bool moon)
        {
            double a = d.NextDouble() * 2 * Math.PI, r = moon ? w.moon.radius + w.moon.low : w.radius + 1.8e5 + d.NextDouble() * 1.2e5;
            V3 up = moon ? V3.Cross(w.moon.r0, w.moon.v0).Unit : North, x = V3.Cross(up, new V3(Math.Cos(a), Math.Sin(a), 0)).Unit, y = V3.Cross(up, x);
            y = y * Math.Cos((26 + 2 * d.NextDouble()) * Rad) + up * Math.Sin((26 + 2 * d.NextDouble()) * Rad);
            return new State { atMoon = moon, t = t, r = x * r, v = y.Unit * Conic.Round(moon ? w.moon.mu : w.mu, r) };
        }

        static Plan Find(World w, State s)
        {
            Route route = new Route(w, new Reading { s = s, nose = s.v.Unit, belly = s.r.Unit, mass = 1500, fuel = 1390, thrust = 15820, exhaust = 365 * G0 });
            for (int i = 0; i < 1000000 && !route.done; i++)
                route.Work();
            return route.best;
        }

        static string Six(State s)
        {
            return "[" + string.Join(",", new[] { s.r.x, s.r.y, s.r.z, s.v.x, s.v.y, s.v.z }.Select(N)) + "]";
        }

        static string N(double x)
        {
            return x.ToString("R", CultureInfo.InvariantCulture);
        }

        /// low: the ship at its lowest point at the other end, seen from the world there.
        static void Say(World w, State s, Plan p, int i)
        {
            Heavens sky = w.moon.real;
            State from = sky.From(s, false), burn = s.After(w, p.at - s.t), low = sky.From(burn.Push(p.change), false);
            low = sky.From(low.After(w, p.arrive - p.at), !s.atMoon);
            V3 c = p.change;
            Console.WriteLine("{\"start\":" + i + ",\"home\":" + (s.atMoon ? "true" : "false") + ",\"t\":" + N(s.t) + ",\"from\":" + Six(from) + ",\"at\":" + N(p.at)
                + ",\"change\":[" + N(c.x) + "," + N(c.y) + "," + N(c.z) + "],\"arrive\":" + N(p.arrive) + ",\"low\":" + Six(low) + "}");
        }

        static void Main(string[] a)
        {
            string[] lines = File.ReadAllLines(a[0]);
            for (int i = int.Parse(a[1]); i < lines.Length; i += int.Parse(a[2]))
            {
                double[] x = lines[i].Split(' ').Select(q => double.Parse(q, CultureInfo.InvariantCulture)).ToArray();
                World w = new World { mu = 3.986004418e14, radius = 6.371e6, park = 2.03e5, floor = 1.45e5, tilt = 28.9 * Rad };
                w.moon = new Moon { mu = 4.9028e12, radius = 1.7371e6, edge = 6.61e7, low = 1e5 };
                Look(w, x);
                Random d = new Random(2027 + i);
                foreach (bool home in new[] { false, true })
                {
                    State s = Low(d, w, x[0], home);
                    Plan plan = Find(w, s);
                    if (plan != null)
                        Say(w, s, plan, i);
                }
            }
        }
    }
}
