// The safe approach (FS-90): both ships come down beside the tower and go in between its arms only when all is well, so
// that engines quitting on the way in don't drop them onto it. The owner's idea, 2027-01-01.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using StarshipAutopilot;

static partial class Tests
{
    const double Out = 40; // m, Super Heavy's place beside the arms

    static void Beside()
    {
        foreach (bool earth in new[] { true, false })
        {
            string where = earth ? "Earth, " : "Kerbin, ";
            double straight = Danger(earth, 0),
                safe = Danger(earth, Out);
            Is("FS-90", where + "Super Heavy is over the tower for at most 14 s", safe <= 14 && safe < straight - 4, safe + " s, straight " + straight + " s");
            foreach (int dead in new[] { 0x7, 0x1F, 0x3FF })
            {
                var f = Weak(earth, 1, dead);
                string how = f.end + ", " + f.off.ToString("F0") + " m from the arms";
                Is("FS-90", where + "engines dead at lighting, "
                    + Convert.ToString(dead, 2) + ": never touches the tower", !f.struck && !f.good || f.end == "on the ground", how);
            }
            var two = Weak(earth, 3, 0);
            Is("FS-90", where + "two center engines dead: lands beside the tower", two.end == "on the ground" && two.off > 30,
                two.end + ", " + two.off.ToString("F0") + " m");
        }
        Starship();
        LastMetres();
        Little();
    }

    static string Left(ShipFlight f)
    {
        return f.end + ", " + f.s.prop.ToString("F1") + " t left";
    }

    /// The least fuel Fly home sets off with (FS-91), and the time warp before the burn (FS-92).
    static void Little()
    {
        var all = new[] { new double[] { 0, 0 }, new double[] { 0, 20 }, new double[] { 0, 50 }, new double[] { 1, 0 } };
        Parallel.ForEach(all, x =>
        {
            bool earth = x[0] > 0;
            string what = (earth ? "Earth, " : "Kerbin, ") + x[1] + " t of cargo, ";
            double least = new ShipFlight(earth, x[1], 60, new Fault()).Needs(false, true);
            var low = new ShipFlight(earth, x[1], least, new Fault(), 1);
            low.Fly();
            Is("FS-91", what + "at the limit of " + least.ToString("F0") + " t it lands in one piece",
                low.good && !low.struck && low.s.prop > 3, Left(low));
            foreach (bool beside in new[] { true, false })
            {
                double enough = new ShipFlight(earth, x[1], 60, new Fault()).Needs(true, beside) * 1.2;
                var f = new ShipFlight(earth, x[1], enough, new Fault(), beside ? 1 : 0);
                f.Fly();
                Is("FS-91", what + "with " + enough.ToString("F0") + " t it is caught" + (beside ? ", beside first" : ""),
                    f.end == "caught" && f.s.prop > 3, Left(f));
                Is("FS-92", what + "time runs normally for the 45 s before the engines start",
                    f.calm >= 44.5 && f.calm < 70 && f.aim < 15,
                    f.calm.ToString("F1") + " s, " + f.aim.ToString("F1") + " degrees off");
            }
        });
    }

    static BoosterFlight Weak(bool earth, int center, int ring)
    {
        var f = new BoosterFlight(earth, new BoosterFault { center = center, middle = ring, at = Phase.Landing13 }, 13, Out);
        f.Fly();
        return f;
    }

    /// Seconds of the landing in which it would hit the tower if all its engines quit, looked at every 2 s.
    static double Danger(bool earth, double beside)
    {
        var all = new BoosterFlight(earth, new BoosterFault(), 13, beside);
        all.Fly();
        Is("FS-90", (earth ? "Earth, " : "Kerbin, ") + "Super Heavy " + beside + " m beside first: caught", all.end == "caught" && all.prop > 15,
            all.prop.ToString("F0") + " t left");
        var struck = new int[18];
        Parallel.For(0, struck.Length, i =>
        {
            var f = new BoosterFlight(earth, new BoosterFault(), 13, beside) { cutAt = all.took - 1 - 2 * i };
            f.Fly();
            struck[i] = f.struck ? 2 : 0;
        });
        return struck.Sum();
    }

    static void Starship()
    {
        double[] danger = new double[2];
        var both = new[] { 0, 1 }.Select(i => new ShipFlight(true, 0, 60, new Fault(), i) { falls = new List<Fallen>() }).ToArray();
        Parallel.ForEach(both, f => f.Fly());
        for (int i = 0; i < 2; i++)
        {
            ShipFlight f = both[i];
            danger[i] = .5 * f.falls.Count(x => x.struck);
            Is("FS-90", "Starship, real Earth, " + (i == 1 ? "beside first" : "straight") + ": caught", f.good && f.s.prop > 15,
                f.s.prop.ToString("F0") + " t left");
        }
        Is("FS-90", "Starship is over the tower for at most 18 s", danger[1] <= 18 && danger[1] < danger[0] - 20,
            danger[1] + " s, straight " + danger[0] + " s");
    }

    static void LastMetres()
    {
        foreach (bool longer in new[] { false, true })
            foreach (double step in new[] { .02, .08 })
                foreach (double fuel in new[] { 40.0, 220 })
                {
                    string what = (longer ? "V4" : "V3") + ", steps of " + step + " s, " + fuel + " t, beside first: ";
                    Hull hull = longer ? Hull.V4 : Hull.V3;
                    var f = new HoverFlight { hull = hull, step = step, fuel = fuel, aside = -100, check = true };
                    string how = f.Fly();
                    Is("FS-90", what + "slides in without touching anything", f.caught && !f.touched, how);
                    var s = new HoverFlight { hull = hull, step = step, fuel = fuel, aside = -100, check = true, stuck = true };
                    how = s.Fly();
                    Is("FS-90", what + "arms that don't close: lands in front", s.left && s.speed < 2.5 && !s.touched, how);
                    var w = new HoverFlight { hull = hull, step = step, fuel = fuel, aside = -100, check = true, weak = true };
                    how = w.Fly();
                    Is("FS-90", what + "engines that push too little: lands beside the tower", w.left && w.speed < 3 && !w.touched, how);
                }
    }
}
