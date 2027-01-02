// A way down that misses Starbase (FS-94): a push or another round brings Starship to the tower when the fuel allows it;
// otherwise it lands gently where it comes down. On a good way down neither happens.
using System;
using System.Threading.Tasks;
using StarshipAutopilot;

static partial class Tests
{
    /// One flight: planet, fuel in t, lowest point in km, degrees before the tower, height in km, degrees to the side.
    static ShipFlight Missing(bool earth, double fuel, double low, double before, double high, double tilt)
    {
        var f = new ShipFlight(earth, 0, fuel, new Fault(), 1);
        f.StartFalling(low * 1e3, earth ? 300e3 : 257e3, high * 1e3, before, tilt);
        f.Fly();
        return f;
    }

    static void TurningBack()
    {
        var caught = new[] // it can be brought to the tower
        {
            new double[] { 0, 254, 26, 180, 70, 0 }, new double[] { 0, 254, 26, 90, 70, 0 }, new double[] { 0, 85, 26, 300, 70, 0 },
            new double[] { 0, 150, 26, 50, 70, 0 }, new double[] { 1, 254, 40, 180, 130, 0 }, new double[] { 1, 40, 40, 300, 130, 0 },
            new double[] { 1, 254, 40, 50, 130, 0 }, new double[] { 1, 254, 40, 50, 130, 3 },
        };
        var here = new[] // too little fuel, or too low already
        {
            new double[] { 0, 55, 26, 180, 70, 0 }, new double[] { 0, 254, 26, 120, 57, 0 }, new double[] { 1, 25, 40, 120, 130, 0 },
            new double[] { 1, 254, 40, 120, 112, 0 },
        };
        int n = caught.Length;
        var flown = new ShipFlight[n + here.Length];
        Parallel.For(0, flown.Length, i =>
        {
            double[] a = i < n ? caught[i] : here[i - n];
            flown[i] = Missing(a[0] > 0, a[1], a[2], a[3], a[4], a[5]);
        });
        for (int i = 0; i < flown.Length; i++)
        {
            double[] a = i < n ? caught[i] : here[i - n];
            string what = (a[0] > 0 ? "real Earth, " : "Kerbin, ") + a[1] + " t, " + a[3] + " degrees before, " + a[4] + " km up";
            string was = flown[i].end + ", " + flown[i].ups + " more burns";
            if (i < n)
                Is("FS-94", "missing Starbase, caught all the same: " + what, flown[i].end == "caught" && flown[i].ups > 0, was);
            else
                Is("FS-94", "can't get there, lands gently where it is: " + what, flown[i].good && flown[i].ups == 0, was);
        }
        var usual = new ShipFlight[6];
        Parallel.For(0, usual.Length, i =>
        {
            usual[i] = new ShipFlight(i % 2 > 0, i < 4 ? 0 : 20, i < 2 ? 60 : 150, new Fault(), 1);
            usual[i].Fly();
        });
        for (int i = 0; i < usual.Length; i++)
            Is("FS-94", "a usual way home stays as it was, " + i, usual[i].ups == 0, usual[i].end + ", " + usual[i].ups + " more burns");
    }
}
