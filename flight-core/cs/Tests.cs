// Flies the Rust sums next to the C# ones on many random orbits, calls them from several threads, and breaks the library on purpose.
//   mono tests.exe <library> [number of orbits]
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using StarshipRefuel;
using Conic = StarshipTrip.Conic;
using StarshipCore;

public static class Tests
{
    const int Threads = 4;
    static readonly double[] Mus = { 3.5316e12, 6.5138398e10, 3.986004418e14, 4.9048695e12 }; // Kerbin, Mun, Earth, Moon, m3/s2
    static readonly double[] Radii = { 6e5, 2e5, 6.371e6, 1.7374e6 }; // m
    static int failed;

    static void Check(string what, bool ok, string detail = "")
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what + (detail == "" ? "" : ": " + detail));
        if (!ok)
            failed++;
    }

    public class Case
    {
        public double mu, t;
        public V3 r, v;

        /// From nearly round to leaving for good, minutes to days ahead, also backwards.
        public Case(Random q)
        {
            int w = q.Next(Mus.Length);
            mu = Mus[w];
            double far = Radii[w] * (1.05 + 12 * Math.Pow(q.NextDouble(), 3));
            r = Any(q) * far;
            V3 side = V3.Cross(r, Any(q)).Unit, up = r.Unit;
            double round = Math.Sqrt(mu / far), slope = (q.NextDouble() - .5) * 2.4;
            v = (side * Math.Cos(slope) + up * Math.Sin(slope)) * (round * (.75 + .95 * q.NextDouble()));
            t = (q.NextDouble() < .1 ? -1 : 1) * far / round * Math.Pow(10, 2.5 * q.NextDouble() - 1);
        }

        static V3 Any(Random q)
        {
            double z = 2 * q.NextDouble() - 1, a = 2 * Math.PI * q.NextDouble(), s = Math.Sqrt(1 - z * z);
            return new V3(s * Math.Cos(a), s * Math.Sin(a), z);
        }
    }

    static Case[] Cases(int n)
    {
        var q = new Random(7);
        return Enumerable.Range(0, n).Select(_ => new Case(q)).ToArray();
    }

    /// Both versions on the same orbits. The differences are shares of the distance and of the speed.
    static void SameCoast(Case[] cases)
    {
        double worst = 0, metres = 0, fast = 0;
        int refused = 0, exact = 0;
        foreach (Case c in cases)
        {
            V3 r = c.r, v = c.v, p = c.r, q = c.v;
            Conic.Coast(c.mu, ref r, ref v, c.t);
            if (!FlightCore.Coast(c.mu, ref p, ref q, c.t))
            {
                refused++;
                continue;
            }
            exact += p.Equals(r) ? 1 : 0;
            metres = Math.Max(metres, (p - r).Mag);
            fast = Math.Max(fast, (q - v).Mag);
            worst = Math.Max(worst, (p - r).Mag / r.Mag);
        }
        Check("coasting is the same as in C#", refused == 0 && worst < 1e-9,
            string.Format("{0} orbits, at most {1:E1} m and {2:E1} m/s apart, {3:E1} of the distance, {5} the same to the last bit, {4} refused",
                cases.Length, metres, fast, worst, refused, exact));
    }

    /// The path between two places of one orbit, asked back. Also counts where only one of the two finds a path.
    static void SameLambert(Case[] cases)
    {
        double worst = 0;
        int direct = 0;
        var found = new int[4]; // by neither, by Rust only, by C# only, by both
        var q = new Random(11);
        foreach (Case c in cases)
        {
            V3 r = c.r, v = c.v, a, b, x, y;
            double t = Math.Abs(c.t);
            Conic.Coast(c.mu, ref r, ref v, t);
            int n = q.Next(4) == 0 ? q.Next(1, 4) : 0;
            bool big = q.Next(2) == 0;
            bool old = Orbits.Lambert(c.mu, c.r, r, t, V3.Cross(c.r, c.v), n, big, out a, out b);
            bool now = FlightCore.Lambert(c.mu, c.r, r, t, V3.Cross(c.r, c.v), n, big, out x, out y);
            if (old && now)
                worst = Math.Max(worst, Math.Max((a - x).Mag, (b - y).Mag));
            found[(old ? 2 : 0) + (now ? 1 : 0)]++;
            direct += !old && !now && n == 0 ? 1 : 0; // there is a path, but hardly: up and back to nearly the same place
        }
        Check("paths are the same as in C#", worst < 1e-3 && found[1] + found[2] == 0 && direct <= cases.Length / 10000,
            string.Format("{0} found by both, at most {1:E1} m/s apart; {2} by neither ({5} of them without full turns), {3} by C# only, {4} by Rust only",
                found[3], worst, found[0], found[2], found[1], direct));
    }

    /// The same questions from several threads at once must give the same answers to the last bit.
    static void ManyThreads(Case[] cases)
    {
        V3[] alone = Fly(cases);
        var answers = new V3[Threads][];
        var threads = Enumerable.Range(0, Threads).Select(i => new Thread(() => answers[i] = Fly(cases))).ToArray();
        foreach (Thread t in threads)
            t.Start();
        foreach (Thread t in threads)
            t.Join();
        Check("four threads at once, same to the last bit", answers.All(a => a.SequenceEqual(alone)));
    }

    static V3[] Fly(Case[] cases)
    {
        return cases.Select(c =>
        {
            V3 r = c.r, v = c.v;
            FlightCore.Coast(c.mu, ref r, ref v, c.t);
            return r;
        }).ToArray();
    }

    static void Nonsense()
    {
        V3 good = new V3(7e6, 0, 0), speed = new V3(0, 7500, 0), none = new V3(0, 0, 0), bad = new V3(double.NaN, 0, 0), a, b;
        bool coasts = false, paths = false;
        foreach (double x in new[] { double.NaN, double.PositiveInfinity, 0, -1 })
        {
            V3 r = good, v = speed;
            coasts |= FlightCore.Coast(x, ref r, ref v, 100) || !r.Equals(good) || !v.Equals(speed);
            paths |= FlightCore.Lambert(x, good, speed * 1000, 3000, new V3(0, 0, 1), 0, false, out a, out b);
            paths |= FlightCore.Lambert(Mus[2], good, speed * 1000, x, new V3(0, 0, 1), 0, false, out a, out b);
        }
        foreach (V3 x in new[] { none, bad })
        {
            V3 r = x, v = speed;
            coasts |= FlightCore.Coast(Mus[2], ref r, ref v, 100);
            paths |= FlightCore.Lambert(Mus[2], x, good, 3000, new V3(0, 0, 1), 0, false, out a, out b);
        }
        paths |= FlightCore.Lambert(Mus[2], good, good * -1, 3000, new V3(0, 0, 1), 0, false, out a, out b);
        paths |= FlightCore.Lambert(Mus[2], good, speed * 1000, 3000, new V3(0, 0, 1), -1, false, out a, out b);
        Check("impossible questions get no answer", !coasts && !paths);
    }

    /// No library, a file that isn't one, and one without our functions: the C# sums take over.
    static void Broken(string library)
    {
        bool windows = Environment.OSVersion.Platform == PlatformID.Win32NT;
        string junk = Path.GetTempFileName(), other = windows ? "C:\\Windows\\System32\\version.dll" : "/lib/x86_64-linux-gnu/libm.so.6";
        File.WriteAllText(junk, "not a library");
        bool fine = true;
        foreach (string file in new[] { "no/such/file", junk, other })
        {
            bool open = FlightCore.Open(file);
            V3 r = new V3(7e6, 0, 0), v = new V3(0, 7546, 0), a, b, p = r, q = v;
            Conic.Coast(Mus[2], ref p, ref q, 1000);
            bool flies = FlightCore.Coast(Mus[2], ref r, ref v, 1000) && r.Equals(p) && v.Equals(q);
            fine &= !open && flies && FlightCore.Lambert(Mus[2], new V3(7e6, 0, 0), p, 1000, new V3(0, 0, 1), 0, false, out a, out b);
            Console.WriteLine("     " + FlightCore.Why);
        }
        File.Delete(junk);
        Check("without a good library the C# sums take over", fine);
        Check("and the good one still loads after that", FlightCore.Open(library), FlightCore.Why);
    }

    /// How long a search over many paths takes, the heaviest thing the autopilot does.
    static double Search(Case[] cases, int threads)
    {
        Stopwatch clock = Stopwatch.StartNew();
        var all = Enumerable.Range(0, threads).Select(i => new Thread(() =>
        {
            V3 a, b;
            for (int k = i; k < cases.Length; k += threads)
            {
                Case c = cases[k];
                V3 goal = c.v.Unit * (1.5 * c.r.Mag);
                FlightCore.Lambert(c.mu, c.r, goal, Math.Abs(c.t) + 1000, V3.Cross(c.r, c.v), 0, false, out a, out b);
            }
        })).ToArray();
        foreach (Thread t in all)
            t.Start();
        foreach (Thread t in all)
            t.Join();
        return clock.Elapsed.TotalMilliseconds;
    }

    static void Speed(string library, Case[] cases)
    {
        double rust = Search(cases, 1), four = Search(cases, Threads);
        FlightCore.Close();
        double old = Search(cases, 1), oldFour = Search(cases, Threads);
        FlightCore.Open(library);
        Console.WriteLine("     {0} paths: C# {1:F0} ms, Rust {2:F0} ms; on {3} threads C# {4:F0} ms, Rust {5:F0} ms",
            cases.Length, old, rust, Threads, oldFour, four);
    }

    public static int Main(string[] args)
    {
        Check("the library loads and knows a known answer", FlightCore.Open(args[0]), FlightCore.Why);
        Case[] cases = Cases(args.Length > 1 ? int.Parse(args[1]) : 100000);
        SameCoast(cases);
        SameLambert(cases);
        ManyThreads(cases);
        Nonsense();
        Broken(args[0]);
        Speed(args[0], cases);
        return failed == 0 ? 0 : 1;
    }
}
