// Practice flights with something broken, outside the game.   sh check.sh
using System;
using System.Collections.Generic;
using StarshipAutopilot;

static class Flights
{
    static readonly List<Fault> ship = Ship();

    static List<Fault> Ship()
    {
        const StarshipAutopilot.Step brake = StarshipAutopilot.Step.Brake,
            entry = StarshipAutopilot.Step.Entry,
            flop = StarshipAutopilot.Step.Flop,
            flip = StarshipAutopilot.Step.Flip,
            burn = StarshipAutopilot.Step.Burn;
        var l = new List<Fault> { new Fault() };
        l.Add(new Fault { name = "1 center engine, before braking", sl = 1, at = StarshipAutopilot.Step.Ready });
        l.Add(new Fault { name = "1 center engine, braking in orbit", sl = 2, at = brake });
        l.Add(new Fault { name = "1 center engine, at the flip", sl = 1, at = flip });
        l.Add(new Fault { name = "another center engine, at the flip", sl = 2, at = flip });
        l.Add(new Fault { name = "1 center engine, in the landing burn", sl = 1, at = burn });
        l.Add(new Fault { name = "1 center engine, 100 m up", sl = 2, at = burn, below = 100 });
        l.Add(new Fault { name = "2 center engines, before the flip", sl = 3, at = flop });
        l.Add(new Fault { name = "2 center engines, in the landing burn", sl = 3, at = burn });
        l.Add(new Fault { name = "1 vacuum engine, before the flip", vac = 1, at = flop });
        foreach (double fold in new[] { 0.0, double.NaN, 70 })
        {
            string how = double.IsNaN(fold) ? "where it is" : fold > 0 ? "folded" : "open";
            l.Add(new Fault { name = "forward flap stuck " + how + ", at entry", flaps = 1, jam = fold, at = entry, below = 50000 });
            l.Add(new Fault { name = "rear flap stuck " + how + ", at entry", flaps = 4, jam = fold, at = entry, below = 50000 });
            l.Add(new Fault { name = "forward flap stuck " + how + ", belly flop", flaps = 1, jam = fold, at = flop });
            l.Add(new Fault { name = "rear flap stuck " + how + ", belly flop", flaps = 4, jam = fold, at = flop });
        }
        l.Add(new Fault { name = "rear flap stuck open, at the flip", flaps = 4, jam = 0, at = flip });
        return l;
    }

    static readonly List<BoosterFault> booster = new List<BoosterFault>
    {
        new BoosterFault(),
        new BoosterFault { name = "1 of the center 3, from separation", center = 2 },
        new BoosterFault { name = "1 of the ring of 10, from separation", middle = 1 },
        new BoosterFault { name = "3 side by side in the ring of 10, from separation", middle = 7 },
        new BoosterFault { name = "1 of the center 3, in the burn back", center = 1, at = Phase.Boostback },
        new BoosterFault { name = "1 of the center 3, at the landing burn", center = 1, at = Phase.Landing13 },
        new BoosterFault { name = "3 of the ring of 10, at the landing burn", middle = 7, at = Phase.Landing13 },
        new BoosterFault { name = "1 of the center 3, 60 m up", center = 2, at = Phase.Landing13, below = 60 },
        new BoosterFault { name = "2 of the center 3, from separation", center = 3 },
        new BoosterFault { name = "2 of the center 3, at the landing burn", center = 5, at = Phase.Landing13 },
        new BoosterFault { name = "2 of the center 3, 60 m up", center = 3, at = Phase.Landing13, below = 60 },
        new BoosterFault { name = "all 3 center engines, 60 m up", center = 7, at = Phase.Landing13, below = 60 },
    };

    // engines out on the booster from T+20 s, then on Starship from separation
    static readonly int[] climbBooster = { 0, 1, 3, 6, 0, 0, 0, 0 };
    static readonly Fault[] climbShip =
    {
        new Fault(),
        new Fault(),
        new Fault(),
        new Fault(),
        new Fault { name = "1 center engine", sl = 2 },
        new Fault { name = "1 vacuum engine", vac = 2 },
        new Fault { name = "2 vacuum engines", vac = 3 },
        new Fault { name = "1 center and 1 vacuum engine", sl = 1, vac = 1 },
    };

    static string World(bool earth)
    {
        return earth ? "Earth" : "Kerbin";
    }

    static bool FlyShip(bool earth, double fuel, int i, bool trace)
    {
        var f = new ShipFlight(earth, 0, fuel, ship[i]) { trace = trace };
        f.Fly();
        Console.WriteLine(
            "ship {0,2} {1,-6} {2,3:F0} t | {3,-46} | {4,-20} | {5,5:F1} m/s, lean {6,3:F0} deg, {7,6:F0} m off, {8,3:F0} t left "
                + "| flip at {9:F0} m, off aim {10:F0} falling, {11:F0} burning{12}",
            i, World(earth), fuel, ship[i].name, (f.good ? "OK " : "LOST ") + f.end, f.speed, f.lean, f.off, f.s.prop, f.flipAt,
            f.s.worst, f.s.cost, f.s.fault.on || i == 0 ? "" : "  (never broke)"
        );
        return f.good;
    }

    static bool FlyBooster(bool earth, int i)
    {
        var f = new BoosterFlight(earth, booster[i]);
        f.Fly();
        Console.WriteLine(
            "booster {0,2} {1,-6} | {2,-50} | {3} | started with {4:F0} t, {5:F0} t left",
            i, World(earth), booster[i].name, (f.good ? "OK " : "LOST ") + f.end, f.start, f.prop
        );
        return f.good;
    }

    static bool FlyClimb(bool earth, int i)
    {
        var f = new ClimbFlight(earth, climbBooster[i], climbShip[i]);
        f.Fly();
        Console.WriteLine(
            "climb {0} {1,-6} | {2} of 33 out on the booster, Starship: {3,-30} | {4} "
                + "| apart at T+{5:F0} s with {6:F0} t, orbit {7:F0} x {8:F0} km, {9:F0} t left, off aim {10:F0} deg",
            i, World(earth), climbBooster[i], climbShip[i].name, (f.good ? "OK " : "LOST ") + f.end, f.separated, f.boosterLeft,
            f.low / 1000, f.high / 1000, f.s.prop, f.worst
        );
        return f.good;
    }

    static int Main(string[] a)
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        if (a.Length < 3)
        {
            Console.WriteLine("{0} {1} {2}", ship.Count, booster.Count, climbShip.Length);
            return 0;
        }
        ShipBody.trim = Environment.GetEnvironmentVariable("TRIM") == "1";
        bool earth = a[1] == "e";
        int i = int.Parse(a[2]);
        if (a[0] == "ship")
            FlyShip(earth, double.Parse(a[3]), i, a.Length > 4);
        else if (a[0] == "booster")
            FlyBooster(earth, i);
        else
            FlyClimb(earth, i);
        return 0;
    }
}
