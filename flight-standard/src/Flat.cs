// The real Earth is flattened by its own spin, and in a game with the mod Principia it pulls that way (FS-102). And two things the first
// flight home there showed (FS-103): every burn to come home is checked again just before it, and an orbit that only grazes the air is left.
using System;
using System.Threading.Tasks;
using StarshipAutopilot;

static partial class Tests
{
    const double EarthJ2 = 1.08262668e-3,
        EarthEquator = 6378136.3;

    static World Flattened()
    {
        World w = Worlds.Get(true);
        w.flat = 1.5 * EarthJ2 * w.mu * EarthEquator * EarthEquator;
        return w;
    }

    static void Flat()
    {
        Nodes();
        FlatHome();
        LookAgain();
        Grazing();
    }

    /// Ten hours round the flattened Earth. The textbook: its orbit turns about the axis by -3/2 J2 (R/p)^2 n cos i.
    static void Nodes()
    {
        World w = Flattened();
        const double tilt = .6;
        double R = w.radius + 250e3,
            n = Math.Sqrt(w.mu / (R * R * R));
        V3 r = new V3(R, 0, 0),
            v = new V3(0, Math.Cos(tilt), Math.Sin(tilt)) * (n * R),
            a = r * (-w.mu / (R * R * R)) + w.Bulge(r);
        for (int i = 0; i < 36000; i++)
        {
            r = r + v + a * .5;
            V3 b = r * (-w.mu / Math.Pow(r.Mag, 3)) + w.Bulge(r);
            v = v + (a + b) * .5;
            a = b;
        }
        V3 up = V3.Cross(r, v).Unit;
        double turned = Math.Atan2(up.x, -up.y),
            book = -1.5 * EarthJ2 * Math.Pow(EarthEquator / R, 2) * n * Math.Cos(tilt) * 36000;
        Near("FS-102", "how far the flattened Earth turns an orbit in ten hours, radians", turned, book, .004 * Math.Abs(book));
        World ball = Worlds.Get(true);
        Is("FS-102", "a ball adds nothing", ball.flat == 0 && ball.Bulge(new V3(R, 2, 3)).Mag == 0, "");
    }

    static void FlatHome()
    {
        var on = new[] { .5, 3, 4.5 }; // one at once, one late in the turn, one after a wait of a day
        var flown = new ShipFlight[on.Length];
        Parallel.For(0, on.Length, i =>
        {
            flown[i] = new ShipFlight(true, 0, 60 + 30 * i, new Fault(), 1);
            flown[i].Flatten(Flattened(), on[i]);
            flown[i].told = 0;
            flown[i].Fly();
        });
        for (int i = 0; i < on.Length; i++)
            Is("FS-102", "home round the flattened Earth, flight " + i, flown[i].end == "caught" && flown[i].ups == 0, Said(flown[i]));
    }

    /// It sets off not knowing that the Earth is flattened, so the pass it waited a day for is out of reach and it waits for the next. Then it is told.
    /// That second burn has to be worked out again too, or it comes down hundreds of kilometres off, as in the flight of 2027-01-01.
    static void LookAgain()
    {
        var f = new ShipFlight(true, 0, 140, new Fault(), 1) { told = 30 * 3600 };
        f.Flatten(Flattened(), 4);
        f.Fly();
        Is("FS-103", "a burn put off by a day is checked again before it", f.end == "caught" && f.ups == 0 && f.took > f.told, Said(f));
    }

    static void Grazing()
    {
        ShipFlight earth = null,
            kerbin = null;
        Parallel.Invoke(
            () => earth = Missing(true, 174, 109, 90, 130, 0),
            () => kerbin = Missing(false, 150, 57, 90, 68, 0)
        );
        Is("FS-103", "switched on in an orbit that grazes the air, real Earth", earth.end == "caught" && earth.ups > 0, Said(earth));
        Is("FS-103", "switched on in an orbit that grazes the air, Kerbin", kerbin.end == "caught" && kerbin.ups > 0, Said(kerbin));
    }

    static string Said(ShipFlight f)
    {
        return f.end + ", " + f.ups + " more burns, " + (f.took / 3600).ToString("F1") + " h";
    }
}
