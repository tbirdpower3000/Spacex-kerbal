// The fuel dump button (FS-93): it asks twice, stops by itself, keeps the landing fuel, and what is left can be landed.
using System;
using System.Threading.Tasks;
using StarshipAutopilot;

static partial class Tests
{
    static void Dumping()
    {
        var d = new FuelDump();
        d.Press(100, 221);
        Is("FS-93", "one press only asks", !d.On && d.Asking(103), d.On ? "dumping" : "asking");
        d.Press(110, 221);
        Is("FS-93", "a second press after 10 s only asks again", !d.On, d.On ? "dumping" : "asking");
        d.Press(112, 221);
        double fuel = 402,
            t = 0;
        while (d.On && t < 200)
        {
            fuel -= d.Step(fuel, 4, .02);
            t += .02;
        }
        Is("FS-93", "stops by itself at the limit", Math.Abs(fuel - 221) < .01 && t < 50, fuel.ToString("F2") + " t after " + t.ToString("F0") + " s");
        d.Press(200, 221);
        d.Press(201, 221);
        d.Press(202, 221);
        Is("FS-93", "pressing it while it dumps stops it", !d.On && d.Step(300, 4, .02) == 0, d.On ? "dumping" : "stopped");
        Is("FS-93", "no button when it can land", FuelDump.Stop(200, 223, 63) < 0, "none");
        Is("FS-93", "no button when that would take the landing fuel", FuelDump.Stop(200, 60, 63) < 0, "none");
        var all = new[] { new double[] { 0, 0 }, new double[] { 0, 20 }, new double[] { 1, 0 } };
        var left = new double[all.Length];
        var flown = new ShipFlight[all.Length];
        Parallel.For(0, all.Length, i =>
        {
            bool earth = all[i][0] > 0;
            double empty = (earth ? 100 : 180) + all[i][1];
            left[i] = FuelDump.Stop(900, FuelDump.Most(empty, earth ? 9911 : 5169, 9.81), 0);
            flown[i] = new ShipFlight(earth, all[i][1], left[i], new Fault(), 1);
            flown[i].Fly();
        });
        for (int i = 0; i < all.Length; i++)
            Is("FS-93", (all[i][0] > 0 ? "Earth, " : "Kerbin, ") + all[i][1] + " t of cargo: with the " + left[i].ToString("F0") + " t it stops at it lands",
                flown[i].good, flown[i].end + ", " + flown[i].speed.ToString("F1") + " m/s");
    }
}
