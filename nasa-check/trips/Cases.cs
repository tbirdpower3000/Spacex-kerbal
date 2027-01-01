// Writes down what the Moon trip's autopilot plans and where its own sums say a ship then goes, so that GMAT can work out the same.
// It compiles the autopilot's own files in unchanged: Route.cs finds the burn, Sky.cs says where the ship goes.
//   mono cases.exe <trips of each kind> <folder> [file with the real Moon's places]
// One file of flights for each kind of trip, one flight a line: numbers in metres and seconds, axes that never turn.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using StarshipRefuel;

namespace StarshipTrip
{
    static class Cases
    {
        const double Rad = Math.PI / 180, G0 = 9.80665, Before = 100; // s before the burn at which a flight starts
        const double Speed = .02, Clock = .1; // m/s along each axis, and s: how far off a burn is, one standard deviation. Our judgement
        const int Draws = 100, Drawn = 10, Cuts = 40; // random flights for a plan, plans that get them, places on the way
        static StreamWriter file;

        // The same worlds and ships as in starship-trip/src/TripSim.cs. The real Moon's figures there are from memory, so not exact.
        static World Make(string name)
        {
            if (name == "Moon")
            {
                World e = new World { mu = 3.986004418e14, radius = 6.371e6, park = 2.03e5, floor = 1.45e5, tilt = 28.9 * Rad };
                e.moon = Body(e.mu, 4.9028e12, 1.7371e6, 6.61e7, 1e5, 3.84308e8, .0533, 28.36);
                return e;
            }
            World k = new World { mu = 3.5316e12, radius = 6e5, park = 1.013e5, floor = 7.5e4, tilt = 5.5 * Rad };
            k.moon = name == "Mun" ? Body(k.mu, 6.5138398e10, 2e5, 2429559.1, 2e4, 1.2e7, 0, 0) : Body(k.mu, 1.7658e9, 6e4, 2247428.4, 2e4, 4.7e7, 0, 6);
            return k;
        }

        static Moon Body(double planet, double mu, double radius, double edge, double low, double half, double stretch, double tilt)
        {
            double r = half * (1 - stretch), v = Math.Sqrt(planet * (1 + stretch) / r);
            V3 y = new V3(0, Math.Cos(tilt * Rad), Math.Sin(tilt * Rad));
            return new Moon { mu = mu, radius = radius, edge = edge, low = low, pass = Moon.Pass(radius), r0 = new V3(r, 0, 0), v0 = y * v };
        }

        static double Between(Random d, double a, double b)
        {
            return a + d.NextDouble() * (b - a);
        }

        static double Normal(Random d)
        {
            return Math.Sqrt(-2 * Math.Log(1 - d.NextDouble())) * Math.Cos(2 * Math.PI * d.NextDouble());
        }

        /// A low orbit to start from, as in the test flights.
        static State Orbit(Random d, World w, bool earth, double from)
        {
            double low = w.radius + (earth ? 1.8e5 : 8.5e4), high = w.radius + (earth ? 3e5 : 1.6e5), tilt = ((earth ? 26 : 5.2) + Between(d, 0, 2)) * Rad;
            double a = Between(d, 0, 2 * Math.PI), r = Between(d, low, high), top = Between(d, r, high);
            V3 x = new V3(Math.Cos(a), Math.Sin(a), 0), y = new V3(-Math.Sin(a), Math.Cos(a), 0) * Math.Cos(tilt) + new V3(0, 0, Math.Sin(tilt));
            return new State { t = from, r = x * r, v = y * Math.Sqrt(w.mu * (2 / r - 2 / (r + top))) };
        }

        static Plan Find(World w, State s, bool earth, bool past)
        {
            Reading now = new Reading { s = s, nose = s.v.Unit, belly = s.r.Unit, mass = earth ? 1500 : 560, fuel = earth ? 1390 : 380 };
            now.thrust = earth ? 15820 : 8790;
            now.exhaust = (earth ? 365 : 343) * G0;
            Route route = new Route(w, now, past);
            for (int i = 0; i < 1000000 && !route.done; i++)
                route.Work();
            return route.best;
        }

        // ---- one flight by our sums, written down
        static string N(double x)
        {
            return double.IsNaN(x) || double.IsInfinity(x) ? "null" : x.ToString("R", CultureInfo.InvariantCulture);
        }

        static string List(IEnumerable<double> x)
        {
            return "[" + string.Join(",", x.Select(N)) + "]";
        }

        static string Six(V3 r, V3 v)
        {
            return List(new[] { r.x, r.y, r.z, v.x, v.y, v.z });
        }

        static string MoonAt(World w, double t)
        {
            V3 m, u;
            w.moon.At(w.mu, t, out m, out u);
            return Six(m, u);
        }

        /// cuts: how many places on each leg are written down besides its end. kind: what the flight is for.
        static void Fly(World w, State from, Plan plan, V3 off, double late, string kind, int trip, int cuts, bool swing)
        {
            State start = from.After(w, plan.at - from.t - Before), burn = start.After(w, Before + late), s = burn.Push(plan.change + off), next;
            double by = burn.t + 1.6 * ((swing ? plan.pass : plan.arrive) - plan.at);
            var legs = new List<string>();
            int changes = swing ? 2 : 1;
            for (int i = 0; i < changes; i++)
            {
                if (s.atMoon ? !Path.Leave(w, s, out next) : !Path.Enter(w, s, by - s.t, out next))
                    return; // it misses the moon: counted by the missing line
                legs.Add(Leg(w, s, next.t - s.t, cuts));
                s = next;
            }
            double mu = s.atMoon ? w.moon.mu : w.mu, ground = s.atMoon ? w.moon.radius : w.radius, rest = Conic.ToLow(mu, s.r, s.v);
            legs.Add(Leg(w, s, rest, cuts));
            file.WriteLine("{" + string.Join(",", new[]
            {
                "\"kind\":\"" + kind + "\"", "\"trip\":" + trip, "\"atMoon\":" + (start.atMoon ? "true" : "false"), "\"start\":" + Six(start.r, start.v),
                "\"moon\":" + MoonAt(w, start.t), "\"coast\":" + N(Before + late), "\"burn\":" + List(new[] { (plan.change + off).x, (plan.change + off).y, (plan.change + off).z }),
                "\"t\":" + N(start.t), "\"low\":" + N(Orbits.Low(mu, s.r, s.v) - ground), "\"seconds\":" + N(s.t + rest - burn.t),
                "\"legs\":[" + string.Join(",", legs) + "]",
            }) + "}");
        }

        static string Leg(World w, State s, double length, int cuts)
        {
            var parts = new List<string>();
            double done = 0;
            for (int i = 1; i <= cuts + 1; i++)
            {
                double to = length * i / (cuts + 1);
                State p = s.After(w, to);
                parts.Add("{\"dt\":" + N(to - done) + ",\"s\":" + Six(p.r, p.v) + ",\"m\":" + MoonAt(w, p.t) + "}");
                done = to;
            }
            return "{\"atMoon\":" + (s.atMoon ? "true" : "false") + ",\"cuts\":[" + string.Join(",", parts) + "]}";
        }

        /// The plan itself, each thing that can be off by itself, and for some plans everything off at once at random.
        static void All(World w, State from, Plan plan, int trip, bool swing, Random d)
        {
            State b = from.After(w, plan.at - from.t).Push(plan.change);
            V3 along = b.v.Unit, side = V3.Cross(b.r, b.v).Unit, above = V3.Cross(along, side);
            V3[] axes = { along, above, side };
            string[] names = { "along", "above", "side" };
            int cuts = trip == 0 ? Cuts : 0;
            Fly(w, from, plan, new V3(0, 0, 0), 0, "plan", trip, cuts, swing);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                string mark = sign > 0 ? "+" : "-";
                for (int i = 0; i < 3; i++)
                    Fly(w, from, plan, axes[i] * (sign * Speed), 0, names[i] + mark, trip, 0, swing);
                Fly(w, from, plan, new V3(0, 0, 0), sign * Clock, "late" + mark, trip, 0, swing);
            }
            for (int i = 0; i < Draws && trip < Drawn; i++)
            {
                V3 off = along * (Normal(d) * Speed) + above * (Normal(d) * Speed) + side * (Normal(d) * Speed);
                Fly(w, from, plan, off, Normal(d) * Clock, "random", trip, trip == 0 ? Cuts : 0, swing);
            }
        }

        static State Round(World w, State s, double at)
        {
            State p = s.After(w, at - s.t);
            p.v = (p.v - p.r.Unit * V3.Dot(p.v, p.r.Unit)).Unit * Conic.Round(w.moon.mu, p.r.Mag);
            return p;
        }

        static void Kind(string name, string world, int n, string folder, bool past, bool home)
        {
            World w = Make(world);
            bool earth = world == "Moon";
            Random d = new Random(2027);
            int none = 0;
            using (file = new StreamWriter(System.IO.Path.Combine(folder, name + ".jsonl")))
                for (int i = 0; i < n; i++)
                {
                    State s = Orbit(d, w, earth, Between(d, 0, 3e6)), m;
                    Plan plan = Find(w, s, earth, past);
                    if (plan != null && home)
                    {
                        // the way home starts where the way out ends, in a round orbit of the moon
                        bool met = Path.Enter(w, s.After(w, plan.at - s.t).Push(plan.change), 1e7, out m);
                        s = Round(w, m, plan.arrive);
                        plan = met ? Find(w, s, earth, false) : null;
                    }
                    if (plan == null)
                        none++;
                    else
                        All(w, s, plan, i, past, d);
                }
            Console.WriteLine("{0}: {1} trips, {2} without a plan", name, n, none);
        }

        /// The real Moon as GMAT places it, for many starts: the start and the Moon's moment in s, then x y z in m and m/s. Only the plans;
        /// GMAT then flies them with every real pull.
        static void Sky(string places, string folder)
        {
            Random d = new Random(2027);
            int i = 0;
            using (file = new StreamWriter(System.IO.Path.Combine(folder, "sky.jsonl")))
                foreach (string line in File.ReadAllLines(places))
                {
                    double[] x = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(a => double.Parse(a, CultureInfo.InvariantCulture)).ToArray();
                    World w = Make("Moon");
                    w.moon.t0 = x[1];
                    w.moon.r0 = new V3(x[2], x[3], x[4]);
                    w.moon.v0 = new V3(x[5], x[6], x[7]);
                    State s = Orbit(d, w, true, x[0]);
                    Plan plan = Find(w, s, true, false);
                    if (plan != null)
                        Fly(w, s, plan, new V3(0, 0, 0), 0, "plan", i, 0, false);
                    i++;
                }
            Console.WriteLine("sky: {0} days", i);
        }

        static int Main(string[] a)
        {
            int n = int.Parse(a[0]);
            if (a.Length > 3)
                Kind(a[2] + "-" + a[3], a[2], n, a[1], a[3] == "flyby", a[3] == "home");
            else
                Sky(a[2], a[1]);
            return 0;
        }
    }
}
