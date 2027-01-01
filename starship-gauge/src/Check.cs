// Checks the sums and the saving rules outside the game:  sh check.sh
// Trip.cs against the Moon lander's own mission sums (starship-moon/src/mission.py), Reach.cs against flown test dockings, Watch.cs against made-up flights.
using System;
using System.Collections.Generic;
using System.IO;
using StarshipGauge;
using AP = StarshipAutopilot;
using RF = StarshipRefuel;

static class Check
{
    static int bad, done;

    static void Is(string what, bool ok, string found)
    {
        done++;
        if (!ok)
            bad++;
        Console.WriteLine((ok ? "ok      " : "FAILED  ") + what + ": " + found);
    }

    static void Near(string what, double got, double want, double off)
    {
        Is(what, Math.Abs(got - want) <= off * Math.Abs(want), got.ToString("F0") + ", expected " + want.ToString("F0") + " within " + (off * 100).ToString("F0") + " %");
    }

    static Body Kerbin = new Body { name = "Kerbin", mu = 3.5316e12, radius = 6e5, air = 7e4, orbit = 1.36e10, soi = 8.4e7 };
    static Body Mun = new Body { name = "the Mun", mu = 6.5138398e10, radius = 2e5, orbit = 1.2e7, soi = 2429559.1 };
    static Body Earth = new Body { name = "Earth", mu = 3.986004418e14, radius = 6.371e6, air = 1.4e5, orbit = 1.5e11, soi = 9.2e8 };
    static Body Moon = new Body { name = "the Moon", mu = 4.9048695e12, radius = 1.7374e6, orbit = 3.844e8, soi = 6.61e7 };

    // ---- the sums
    static void Trips()
    {
        // speed changes in mission.py, 2026-12-31. The lander's six Raptors push 5,169 kN on Kerbin's figures
        Near("land on the Mun, m/s", Trip.Land(Mun, 449, 5169, 2e4, 2e4, 2e4, 550, 0), 783, .06);
        Near("climb from the Mun, m/s", Trip.Climb(Mun, 355, 5169), 635, .06);
        Near("leave the Mun, m/s", Trip.Leave(Mun, Kerbin, 2e4, 2e4, 1e5), 274, .02);
        Near("stop at Kerbin, m/s", Trip.Arrive(Mun, Kerbin), 842, .02);
        Near("land on the Moon, m/s", Trip.Land(Moon, 570, 9900, 1e5, 1e5, 1e5, 1630, 0), 1984, .06);
        Near("climb from the Moon, m/s", Trip.Climb(Moon, 328, 9900), 1769, .06);
        Near("leave the Moon, m/s", Trip.Leave(Moon, Earth, 1e5, 1e5, 2.5e5), 791, .02);
        Near("stop at Earth, m/s", Trip.Arrive(Moon, Earth), 3121, .02);
        // part way down it must not ask for more than from orbit, and it must fall to little near the ground
        double whole = Trip.Land(Mun, 449, 5169, 2e4, 2e4, 2e4, 550, 0),
            half = Trip.Land(Mun, 420, 5169, -5e4, 2e4, 6e3, 300, -60),
            end = Trip.Land(Mun, 380, 5169, -1.9e5, 100, 60, 4, -4);
        Is("landing fuel falls on the way down", whole > half && half > end && end < 80, whole.ToString("F0") + " > " + half.ToString("F0") + " > " + end.ToString("F0") + " m/s");
    }

    static AP.World Air()
    {
        double R = 600000,
            g = 9.81;
        return new AP.World
        {
            mu = g * R * R,
            radius = R,
            top = 70000,
            spin = new AP.V3(0, 0, 2.9157e-4),
            air = h => new AP.Air { p = 101.3 * Math.Exp(-h / 5600), rho = 1.225 * Math.Exp(-h / 5600), sound = 330 },
        };
    }

    // the autopilot's own fuel to keep, for a Starship on Kerbin's figures
    static double Keep(double dry, double low, double high)
    {
        var s = new AP.Flight { mass = dry + 60, prop = 60, low3 = 3900, low6 = 5169, ve3 = 3200, cda = 235, spinUp = .35 };
        return new AP.ShipGuide(Air(), new AP.V3(7e5, 0, 0)) { arms = true }.Reserve(s, low, high);
    }

    static Now Ship(double dry, double fuel, Body here)
    {
        return new Now { mass = dry + fuel, fuel = fuel, push = 5169, ve = 3450, flaps = true, here = here, home = Kerbin, low = 1e5, high = 1e5, height = 1e5, speed = 2246, reserve = Keep, tank = fuel };
    }

    static string Words(Now s)
    {
        string o = "";
        foreach (Row r in Trip.Ask(s))
            o += (o == "" ? "" : " | ") + r.name + ": " + r.say + ". " + r.note;
        return o;
    }

    static void Answers()
    {
        Is("fuel to come home from low orbit", Keep(180, 1e5, 1e5) > 25 && Keep(180, 1e5, 1e5) < 80, Keep(180, 1e5, 1e5).ToString("F0") + " t (the autopilot's figure)");
        // dry weight, caught by the arms or not, and the fuel below which the autopilot's own simulated landings ran dry (build hud-18)
        foreach (double[] x in new[] { new double[] { 230, 0, 65 }, new double[] { 280, 0, 95 }, new double[] { 180, 1, 55 }, new double[] { 200, 1, 72 }, new double[] { 230, 1, 95 }, new double[] { 280, 1, 160 } })
        {
            double yes = 1.2 * new AP.ShipGuide(Air(), new AP.V3(7e5, 0, 0)) { arms = x[1] > 0 }.Reserve(new AP.Flight { mass = x[0] + 60, prop = 60, low3 = 3900, low6 = 5169, ve3 = 2942, cda = 235, spinUp = .35 }, 1e5, 1e5);
            Is("a plain yes is enough to land " + x[0] + " t" + (x[1] > 0 ? " in the arms" : " on the ground"), yes > x[2], "yes from " + yes.ToString("F0") + " t, ran dry below " + x[2] + " t");
        }
        var s = Ship(180, 150, Kerbin);
        List<Row> r = Trip.Ask(s);
        Is("plenty in low orbit", r.Count == 1 && r[0].verdict == Verdict.Yes, Words(s));
        s = Ship(180, 1.1 * Keep(180, 1e5, 1e5), Kerbin);
        Is("under Fly home's own limit is only just", Trip.Ask(s)[0].verdict == Verdict.Tight, Words(s));
        foreach (double[] x in new[] { new double[] { 62, 1 }, new double[] { 45, 0 }, new double[] { 90, 2 } }) // fuel, and the answer: no, only just, yes
        {
            s = Ship(180, x[0], Kerbin);
            s.least = (dry, low, high) => 50;
            Row h = Trip.Ask(s)[0];
            Is("Fly home from 50 t, " + x[0] + " t aboard", h.verdict == (x[1] < 1 ? Verdict.No : x[1] < 2 ? Verdict.Tight : Verdict.Yes), Words(s));
        }
        s = Ship(180, 20, Kerbin);
        Is("too little in low orbit", Trip.Ask(s)[0].verdict == Verdict.No, Words(s));

        s = Ship(180, 60, Kerbin);
        s.other = "Depot";
        s.reach = 120;
        s.tank = 22;
        r = Trip.Ask(s);
        Is("tanker that could dock but not get home", r.Count == 2 && r[0].verdict != Verdict.Yes && r[0].say.Contains("not home") || r[0].note.Contains("only just"), Words(s));
        s.tank = 5;
        Is("tanker with too little above what it keeps", Trip.Ask(s)[0].verdict == Verdict.No, Words(s));
        s.reach = -1;
        s.searching = true;
        Is("still searching gives no answer", Trip.Ask(s)[0].verdict == Verdict.Unknown, Words(s));

        s = Ship(176, 273, Mun);
        s.flaps = false;
        s.low = s.high = s.height = 2e4;
        s.speed = 543;
        r = Trip.Ask(s);
        Is("lander with 273 t over the Mun lands and gets home, as in mission.py", r[0].verdict == Verdict.Yes && r[0].note.Contains("Then home"), Words(s));
        Near("fuel it lands with, t", 273 - r[0].need, 179, .05);
        s = Ship(176, 104, Mun);
        s.flaps = false;
        s.low = s.high = s.height = 2e4;
        s.speed = 543;
        Is("lander with 104 t lands but doesn't get home, as in mission.py", Trip.Ask(s)[0].verdict == Verdict.Tight && Trip.Ask(s)[0].say.Contains("not home"), Words(s));
        s = Ship(176, 179.3, Mun);
        s.flaps = false;
        s.landed = true;
        r = Trip.Ask(s);
        Near("on the Mun: fuel to Kerbin orbit, t", r[0].need, 144.6, .05);
        s = Ship(180, 90, Mun);
        s.low = s.high = 3e4;
        s.speed = 530;
        Is("Starship over the Mun", Trip.Ask(s).Count == 2, Words(s));
        s.high = -1;
        Is("flying past the Mun: no guess", Trip.Ask(s)[1].verdict == Verdict.Unknown, Words(s));
        s = Ship(180, 200, new Body { name = "Duna", mu = 3e11, radius = 3.2e5, air = 5e4, orbit = 2e10, soi = 4.8e7 });
        Is("other planets: says it can't tell", Trip.Ask(s)[0].verdict == Verdict.Unknown, Words(s));
        s = Ship(180, 0, Kerbin);
        s.reserve = null;
        Is("no figure, no answer", Trip.Ask(s)[0].verdict == Verdict.Unknown, Words(s));

        // never "yes" with less than it takes, whatever the numbers
        var q = new Random(5);
        int wrong = 0;
        for (int i = 0; i < 3000; i++)
        {
            s = Ship(120 + 200 * q.NextDouble(), 400 * q.NextDouble(), q.Next(2) == 0 ? Kerbin : Mun);
            s.flaps = q.Next(2) == 0;
            s.landed = q.Next(4) == 0;
            s.low = q.NextDouble() * 2e5 - 5e4;
            s.high = q.Next(6) == 0 ? -1 : Math.Max(s.low, 0) + q.NextDouble() * 5e5;
            s.height = Math.Max(10, s.low);
            s.climb = -30;
            s.other = q.Next(2) == 0 ? "Depot" : "";
            s.reach = q.NextDouble() * 900 - 50;
            s.plane = q.Next(2) * q.NextDouble() * 300;
            foreach (Row x in Trip.Ask(s))
                if (double.IsNaN(x.need) || double.IsInfinity(x.need) || x.verdict == Verdict.Yes && x.have < x.need || x.verdict != Verdict.Unknown && x.need < 0)
                    wrong++;
        }
        Is("3,000 random ships: no false yes, no nonsense", wrong == 0, wrong + " wrong");
    }

    // ---- getting to another ship: fly the docking plugin's own guidance and compare
    static void Make(double mu, double a, double e, double inc, double node, double arg, double nu, out RF.V3 r, out RF.V3 v)
    {
        double p = a * (1 - e * e),
            R = p / (1 + e * Math.Cos(nu)),
            k = Math.Sqrt(mu / p);
        RF.V3 z = new RF.V3(0, 0, 1),
            x = new RF.V3(1, 0, 0);
        r = new RF.V3(R * Math.Cos(nu), R * Math.Sin(nu), 0).Turn(z, arg).Turn(x, inc).Turn(z, node);
        v = new RF.V3(-k * Math.Sin(nu), k * (e + Math.Cos(nu)), 0).Turn(z, arg).Turn(x, inc).Turn(z, node);
    }

    static bool Fly(double mu, double floor, RF.V3 r, RF.V3 v, RF.V3 R, RF.V3 W, out double used)
    {
        var m = new RF.Meet { mu = mu, floor = floor, main = 8, small = .08 };
        used = 0;
        double t = 0,
            err = 0;
        RF.V3 nose = new RF.V3(1, 0, 0);
        while (t < 400000)
        {
            RF.Order o = m.Go(t, r, v, R, W, err, .05);
            if (m.way == RF.Way.There)
                return true;
            if (m.way == RF.Way.Cannot)
                return false;
            double dt = o.warpTo > t + 1 ? Math.Min(50, o.warpTo - t) : !(o.push > 0) && !(o.slide.Mag > 0) && o.aim.Mag < .5 ? .5 : .05;
            if (o.point && o.aim.Mag > .5)
            {
                RF.V3 ax = RF.V3.Cross(nose, o.aim);
                if (ax.Mag < 1e-9)
                    ax = RF.V3.Cross(nose, r);
                nose = nose.Turn(ax, Math.Min(nose.Angle(o.aim), .045 * dt)).Unit;
                err = nose.Angle(o.aim);
            }
            else
                err = 1;
            RF.V3 ac = nose * o.push + o.slide;
            used += ac.Mag * dt;
            v = v + ac * (dt / 2);
            RF.Orbits.Coast(mu, ref r, ref v, dt);
            v = v + ac * (dt / 2);
            RF.Orbits.Coast(mu, ref R, ref W, dt);
            t += dt;
        }
        return false;
    }

    static void Meetings(int n, int seed)
    {
        var q = new Random(seed);
        int tooLow = 0,
            met = 0,
            unsafeYes = 0;
        double worst = 0,
            sum = 0;
        for (int i = 0; i < n; i++)
        {
            bool earth = i % 3 == 0;
            double mu = earth ? Earth.mu : Kerbin.mu,
                body = earth ? Earth.radius : Kerbin.radius,
                floor = body + (earth ? 1.4e5 : 7e4) + 5000,
                lo = earth ? 1.9e5 : 9e4,
                hi = earth ? 6e5 : 3e5,
                inc = q.NextDouble(),
                node = 6.28 * q.NextDouble(),
                tilt = q.Next(2) == 0 ? .003 * q.NextDouble() : .05 * q.NextDouble();
            RF.V3 r, v, R, W;
            Make(mu, body + lo + (hi - lo) * q.NextDouble(), .003 * q.NextDouble(), inc, node, 6.28 * q.NextDouble(), 6.28 * q.NextDouble(), out r, out v);
            Make(mu, body + lo + (hi - lo) * q.NextDouble(), .003 * q.NextDouble(), inc + tilt, node, 6.28 * q.NextDouble(), 6.28 * q.NextDouble(), out R, out W);
            double plane,
                reach,
                used;
            if (!Reach.Find(mu, floor, r, v, R, W, out plane, out reach) || !Fly(mu, floor, r, v, R, W, out used))
                continue;
            met++;
            double least = (plane > 0 ? plane + 5 : 0) + reach * 1.1 + 10,
                safe = (plane > 0 ? plane * 1.5 + 60 : 0) + reach * 1.5 + 60;
            if (used > least)
            {
                tooLow++;
                Console.WriteLine("        " + (earth ? "Earth" : "Kerbin") + ": figure " + plane.ToString("F0") + " + " + reach.ToString("F0") + " m/s, flown " + used.ToString("F0") + ", planes " + (tilt * 57.3).ToString("F2") + " degrees apart");
            }
            if (used > safe)
                unsafeYes++;
            worst = Math.Max(worst, used - least);
            sum += used / least;
        }
        Is(n + " flown meetings: a plain yes always had enough", met >= .95 * n && unsafeYes == 0, met + " met, " + unsafeYes + " used more than the plain yes allows, " + tooLow + " more than the least figure (by " + worst.ToString("F0") + " m/s at most); used on average " + (100 * sum / met).ToString("F0") + " % of the least figure");
    }

    // ---- when it saves
    static string Run(params Look[] a)
    {
        var w = new Watch();
        string o = "";
        foreach (Look s in a)
        {
            Risk k = w.Go(s);
            if (k != Risk.None)
                o += (o == "" ? "" : ",") + k;
        }
        return o;
    }

    static Look At(double t, double h, double climb, Action<Look> more = null)
    {
        var s = new Look { ship = "a", time = t, height = h, ground = h, climb = climb, low = 1e5, air = 7e4, radius = 6e5, gravity = 9.8 };
        if (more != null)
            more(s);
        return s;
    }

    static void Saves()
    {
        var fall = new List<Look>(); // orbit, brake, fall, land, as a person would fly it
        for (double t = 0; t < 2000; t += 2)
        {
            double h = t < 400 ? 1e5 : t < 1000 ? 1e5 - (t - 400) * 100 : Math.Max(0, 4e4 - (t - 1000) * 90);
            fall.Add(At(t, h, t < 400 ? 0 : h > 0 ? -95 : 0, s => { s.auto = t > 200; s.orbiting = t < 400; s.low = t < 400 ? 1e5 : -3e5; s.toAir = t >= 400 && h > 7e4 ? (h - 7e4) / 100 : -1; s.landed = h <= 0; }));
        }
        Is("flight home", Run(fall.ToArray()) == "Home,Entry,Landing", Run(fall.ToArray()));
        // the same flight, loaded again just before the air and again just before the landing
        int i = fall.FindIndex(s => s.toAir >= 0 && s.toAir < 55) + 2;
        var again = fall.GetRange(i, fall.Count - i);
        double t0 = again[0].time;
        foreach (Look s in again)
            s.time -= t0;
        Is("loading the entry save doesn't save it again", Run(again.ToArray()) == "Landing", Run(again.ToArray()));
        i = again.FindIndex(s => s.ground < 6000 && s.ground > 0);
        var last = again.GetRange(i, again.Count - i);
        t0 = last[0].time;
        foreach (Look s in last)
            s.time -= t0;
        Is("loading the landing save doesn't save it again", Run(last.ToArray()) == "", "nothing saved");

        var up = new List<Look>(); // launch, coast, orbit
        for (double t = 0; t < 600; t += 1)
            up.Add(At(t, Math.Min(1e5, t * 250), t < 400 ? 250 : 0, s => { s.low = t < 420 ? -5e5 + t * 100 : 9e4; s.landed = t < 1; s.auto = t < 500; s.orbiting = t > 420; }));
        Is("launch on autopilot", Run(up.ToArray()) == "", "nothing saved");

        var dock = new List<Look>(); // the docking autopilot from far off, circling at 300 m, then undocking
        for (double t = 0; t < 900; t += 1)
        {
            double gap = t < 300 ? 5000 - t * 15 : t < 600 ? 300 + 60 * Math.Sin(t / 20) : t < 700 ? 0 : (t - 700) * 3;
            dock.Add(At(t, 1e5, 0, s => { s.docking = t > 20 && t < 600; s.near = t >= 600 && t < 700 ? "" : "b"; s.gap = gap; s.closing = 2; }));
        }
        Is("docking on autopilot: at the start and once near", Run(dock.ToArray()) == "Docking,Docking", Run(dock.ToArray()));
        foreach (Look s in dock)
            s.docking = false;
        Is("docking by hand: once", Run(dock.ToArray()) == "Docking", Run(dock.ToArray()));

        var mun = new List<Look>(); // orbit at 20 km, low point to 8 km, brake, land, take off again
        for (double t = 0; t < 1500; t += 1)
        {
            double h = t < 300 ? 2e4 : t < 900 ? 2e4 - (t - 300) * 20 : t < 1100 ? Math.Max(0, 8000 - (t - 900) * 45) : t < 1200 ? 0 : (t - 1200) * 100;
            mun.Add(At(t, h, t < 300 ? 0 : t < 900 ? -20 : h > 0 && t < 1100 ? -45 : t < 1200 ? 0 : 100, s => { s.air = 0; s.radius = 2e5; s.gravity = 1.63; s.low = t < 300 ? 2e4 : t < 900 ? 8e3 : -1e5; s.landed = h <= 0; }));
        }
        Is("landing on the Mun and leaving", Run(mun.ToArray()) == "Landing", Run(mun.ToArray()));

        var shelf = new Shelf();
        int gone = 0;
        for (int n = 0; n < 10; n++)
            foreach (Risk k in new[] { Risk.Docking, Risk.Entry })
                gone += shelf.Add(new Shelf.Item { folder = "g", kind = k, file = "Auto before x, Tanker, Y1 " + k + n }).Count;
        Is("keeps the last " + Shelf.Keep + " of each kind", shelf.items.Count == 2 * Shelf.Keep && gone == 14 && shelf.items[0].file.EndsWith("7"), shelf.items.Count + " kept, " + gone + " cleared, oldest kept " + shelf.items[0].file);
        var copy = new Shelf();
        copy.Read(shelf.Write() + "1|5|g|quicksave\n1|5|..|Auto before x\n1|5|g|Auto before ../quicksave\nrubbish\n");
        Is("its list survives a restart and names nothing but its own saves", copy.items.Count == shelf.items.Count && copy.Write() == shelf.Write(), copy.items.Count + " read back");
        var used = new HashSet<string>();
        for (int n = 0; n < 3; n++)
            used.Add(Shelf.Name(Risk.Docking, "Tanker: \"no. 2\" /..\\", "Y1 D2, 03:04", used.Contains));
        bool loads = true;
        foreach (string u in new List<string>(used) { Shelf.Name(Risk.Home, "S.N. 24 v1.5", "Y1 D05, 06.38:12", x => false), Shelf.Name(Risk.Entry, "...", "1. Jan {5}|<b>*?", x => false), Shelf.Plain("Auto before coming home, Starship V4 Crewed Earth, Y1 D05 06.38") })
            loads &= System.IO.Path.GetFileNameWithoutExtension(System.IO.Path.GetFileNameWithoutExtension(u + ".sfs")) == u && u.IndexOfAny("\\/.:|*?{}<>\"'#".ToCharArray()) < 0 && Shelf.Plain(u) == u;
        Is("KSP's load window finds every name again", loads, Shelf.Plain("Auto before coming home, Starship V4 Crewed Earth, Y1 D05 06.38"));
        var two = new Shelf();
        for (int n = 0; n < 9; n++)
            two.Add(new Shelf.Item { folder = "g", kind = Risk.Home, at = 1000 * n + 1, file = "Auto before coming home, " + (n < 2 ? "Crew" : "Tanker") + ", Y1 D0" + n + " 01h00" });
        Is("another ship's flights don't push out this one's saves", two.items.Count == 5 && two.items.FindAll(x => x.file.Contains("Crew")).Count == 2, two.items.Count + " kept");
        string once = "Auto before coming home, Tanker, Y1 D08 01h02";
        Is("Fly home again after loading the save makes no second one", two.Same("g", Risk.Home, once, 8002) && two.Same("g", Risk.Home, once, 8200) && !two.Same("g", Risk.Home, once, 8400) && !two.Same("g", Risk.Docking, once, 8002) && !two.Same("h", Risk.Home, once, 8002), "within 5 minutes of game time");
        var old = new Shelf();
        old.Read("2|5|g|Auto before coming home, Jeb, Y1 D05 06.38\n2|5|g|Auto before coming home, Jeb, Y1 D05 06h50|77\n");
        var bad = old.Broken();
        Is("older names are found once, then left alone for good", bad.Count == 1 && bad[0].file.EndsWith("06.38") && old.items.Count == 1 && old.items[0].at == 77 && old.Broken().Count == 0, bad.Count + " renamed");
        Is("names are plain and never reused", used.Count == 3 && string.Join("", new List<string>(used).ToArray()).IndexOfAny(new[] { '/', '\\', ':', '"' }) < 0, string.Join(" | ", new List<string>(used).ToArray()));
    }

    static int Main(string[] a)
    {
        if (a.Length > 1)
            Meetings(int.Parse(a[0]), int.Parse(a[1]));
        else
        {
            Trips();
            Answers();
            Saves();
        }
        Console.WriteLine(done - bad + " of " + done + " checks passed");
        return bad == 0 ? 0 : 1;
    }
}
