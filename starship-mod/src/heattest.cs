// Tests of HeatMath.cs outside the game: sh heattest.sh. With a flight (lines of seconds, m/s, kg/m3, degrees from nose to motion) it also flies that one.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using StarshipV3;

static class HeatTest
{
    static int bad;
    static void Check(string what, bool ok, string found) { Console.WriteLine((ok ? "ok    " : "WRONG ") + what + ": " + found); if (!ok) bad++; }
    static string F(double x, string f = "0.0") { return x.ToString(f, CultureInfo.InvariantCulture); }
    static HeatAir Air(double v, double rho, double lean) { double a = lean * Math.PI / 180; return new HeatAir { speed = v, density = rho, outside = 220, along = Math.Cos(a), belly = Math.Sin(a) }; }

    sealed class Flight { public double hot, average, wall, inside, load; public int lost; public double at; }
    static Flight Fly(HeatSkin s, List<double[]> path, double dt, double perArea)
    {
        s.Start(300, 300); var f = new Flight { inside = 300 };
        for (int i = 1; i < path.Count; i++)
        {
            double[] p = path[i - 1], q = path[i]; double T = q[0] - p[0]; int n = Math.Max(1, (int)Math.Round(T / dt));
            for (int k = 0; k < n; k++)
            {
                double u = (k + .5) / n; HeatResult r = s.Step(Air(p[1] + (q[1] - p[1]) * u, p[2] + (q[2] - p[2]) * u, p[3] + (q[3] - p[3]) * u), f.inside, T / n);
                f.inside += r.into * T / n / perArea; if (r.skin > f.hot && r.limit > 1700) { f.hot = r.skin; f.at = q[1]; }
                f.average = Math.Max(f.average, r.average); f.wall = Math.Max(f.wall, r.wall); f.load = Math.Max(f.load, r.heating); f.lost = Math.Max(f.lost, r.lost);
            }
        }
        return f;
    }
    static List<double[]> Read(string file)
    {
        var o = new List<double[]>(); foreach (string l in File.ReadAllLines(file)) { string[] p = l.Split(' '); if (p.Length == 4) o.Add(Array.ConvertAll(p, x => double.Parse(x, CultureInfo.InvariantCulture))); } return o;
    }

    static void Sums(string[] a, HeatSkin all)
    {
        // known answer: in a steady wind the skin gives off what it takes in
        HeatAir wind = Air(6500, 1.2e-4, 90); var one = new HeatPoint(0, 1, 0, 1, 1, true); one.Start(300, 300); for (int i = 0; i < 20000; i++) one.Step(wind, 300, 1);
        double took = one.heating * (1 - 1100 * one.Skin / (6500.0 * 6500 / 2 + 2.2e5)), gave = .88 * 5.670e-8 * (Math.Pow(one.Skin, 4) - Math.Pow(250, 4)) + one.into;
        Check("steady heat in equals heat out", Math.Abs(took / gave - 1) < 1e-3, F(took / 1e4, "0.00") + " and " + F(gave / 1e4, "0.00") + " W/cm2 at " + F(one.Skin, "0") + " K");
        double hand = .75 * 1.7415e-4 * Math.Sqrt(1.2e-4) * Math.Pow(6500, 3); Check("Sutton and Graves's formula with the coating", Math.Abs(one.heating / hand - 1) < 1e-9, F(hand / 1e4, "0.00") + " W/cm2");
        // tile loss: far too much heat takes the tile, then the steel
        var hit = new HeatPoint(0, 1, 0, 1.2, 1, true); HeatAir moon = Air(10800, 4e-4, 90); double when = 0; while (!hit.gone && when < 600) { hit.Step(moon, 300, .02); when += .02; }
        double steel = when; while (hit.Skin < hit.Limit && steel < 900) { hit.Step(moon, 300, .02); steel += .02; }
        Check("a straight return from the Moon melts the nose tip", hit.gone && steel < 900, "tile after " + F(when) + " s, steel " + F(steel - when) + " s later");
        // colder than it should be, no wind, nonsense
        var calm = HeatSkin.Parse(File.ReadAllText(a[0])); calm.Start(900, 300); HeatResult c = null; for (int i = 0; i < 600; i++) c = calm.Step(Air(80, 1.2, 90), 300, 1); Check("cools down in the air near the ground", c.skin < 400 && c.skin > 200, F(c.skin) + " K after 10 minutes");
        Check("unreadable points are refused", HeatSkin.Parse("1, 2") == null && HeatSkin.Parse("") == null && HeatSkin.Parse("a,b,c,d,e,f") == null, "null");
        // the other thread gives the same answer, and the game's thread never waits
        HeatSkin direct = HeatSkin.Parse(File.ReadAllText(a[0])), other = HeatSkin.Parse(File.ReadAllText(a[0])); direct.Start(300, 300); var w = new HeatWorker(other, 300, 300); HeatResult d = null; double worst = 0, total = 0; var clock = new Stopwatch();
        for (int i = 0; i < 5000; i++) { HeatAir x = Air(7000 - i * .2, 5e-5, 64); d = direct.Step(x, 300, .02); clock.Restart(); w.Next(x, 300, .02); double ms = clock.Elapsed.TotalMilliseconds; if (i > 100) { worst = Math.Max(worst, ms); total += ms; } while (w.Busy) Thread.Sleep(0); }
        Check("the other thread gives the same answer", Math.Abs(w.Last.skin - d.skin) < 1e-9 && w.Wrong == null, F(w.Last.skin) + " K"); Console.WriteLine("      handing over takes " + F(total / 4900 * 1000) + " microseconds");
        clock.Restart(); for (int i = 0; i < 20000; i++) direct.Step(Air(7000, 5e-5, 64), 300, .02); Console.WriteLine("      a part's sums take " + F(clock.Elapsed.TotalMilliseconds / 20000 * 1000) + " microseconds");
        clock.Restart(); for (int i = 0; i < 20; i++) all.Step(Air(7000, 5e-5, 64), 300, .02); Console.WriteLine("      with all " + all.points.Length + " patches " + F(clock.Elapsed.TotalMilliseconds / 20 * 1000) + " microseconds");
        var slow = new HeatWorker(HeatSkin.Parse(File.ReadAllText(a[0])), 300, 300); slow.Next(new HeatAir { speed = double.NaN, density = 1 }, 300, .02); while (slow.Busy) Thread.Sleep(0); Check("nonsense from the game is reported, not passed on", slow.Wrong != null && slow.Last.skin == 300, "kept 300 K");
    }

    static int Main(string[] a)
    {
        HeatSkin few = HeatSkin.Parse(File.ReadAllText(a[0])), all = HeatSkin.Parse(File.ReadAllText(a[1]));
        if (a.Length == 2) Sums(a, all);
        for (int i = 2; i < a.Length; i++)
        {
            List<double[]> path = Read(a[i]); string name = Path.GetFileNameWithoutExtension(a[i]); const double Behind = 41000; // J/K for a m2 of nose: 14.5 t over 284 m2
            Flight f = Fly(few, path, .02, Behind), coarse = Fly(HeatSkin.Parse(File.ReadAllText(a[0])), path, .5, Behind), full = Fly(all, path, .5, Behind);
            Console.WriteLine("      " + name + ": hottest " + F(f.hot, "0") + " K at " + F(f.at, "0") + " m/s, " + F(f.load / 1e4) + " W/cm2, average skin " + F(f.average, "0") + " K, steel " + F(f.wall, "0") + " K, inside " + F(f.inside, "0") + " K, tiles lost " + f.lost);
            Check("  the few points against every patch", Math.Abs(f.hot - full.hot) < 15 && Math.Abs(f.average - full.average) < 25, "hottest " + F(f.hot - full.hot, "+0.0;-0.0") + " K, average " + F(f.average - full.average, "+0.0;-0.0") + " K of " + F(full.hot, "0") + " and " + F(full.average, "0"));
            Check("  long steps against short ones", Math.Abs(f.hot - coarse.hot) < 3, F(f.hot - coarse.hot, "+0.0;-0.0") + " K");
        }
        return bad > 0 ? 1 : 0;
    }
}
