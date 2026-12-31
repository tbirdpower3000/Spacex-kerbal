// Tests Stats.cs without KSP: mcs -out:check.exe Stats.cs Check.cs && mono check.exe [flight16.csv]
using System; using System.Collections.Generic; using System.IO; using StarshipMeasure;
static class Check {
    static int bad; static void Near(string what, double got, double want, double tol) { bool ok = double.IsNaN(want) ? double.IsNaN(got) : Math.Abs(got - want) <= tol; if (!ok) bad++; Console.WriteLine((ok ? "ok    " : "WRONG ") + what + ": " + got + (ok ? "" : ", expected " + want)); }
    static void Is(string what, string got, string want) { bool ok = got == want; if (!ok) bad++; Console.WriteLine((ok ? "ok    " : "WRONG ") + what + ": " + got + (ok ? "" : ", expected " + want)); }
    static int Main(string[] a) {
        double e, n, lat, lon; Say.Off(1, 90.001, 1, 90, 600000, out e, out n); Near("0.001 deg east on Kerbin", e, 10.4704, .001); Near("no north", n, 0, 1e-9); Say.Off(-5.2, -179.9999, -5.2001, 179.9999, 600000, out e, out n); Near("across the date line", e, 2.0858, .001); Near("north", n, 1.0472, .001);
        // the two lines the game really wrote
        Say.Place("will come back to the Starbase tower: -5.2325441146320477;-79.541021822495765;148.15659088012762;0.73;0.06;0.06;-0.67;1", ';', out lat, out lon); Near("tower latitude", lat, -5.2325441146, 1e-9); Near("tower longitude", lon, -79.5410218225, 1e-9);
        string way = "Starship's way home ends at the second tower: -5.22653, -79.57525, 108.0 m"; if (!Say.Spot(way, out lat, out lon)) bad++; Near("second tower", lon, -79.57525, 1e-9); Is("aims for a", Say.SpotName(way), "tower"); Is("or for the", Say.SpotName("Starship's way home ends at the ground beside the towers: -5.2, -79.5, 70.0 m"), "landing spot"); if (Say.Spot("Starship back to manual: Landed.", out lat, out lon)) bad++;
        if (!Say.Place("Starship's landing spot: 25.99480, -97.15570, -2.0 m", ',', out lat, out lon)) bad++; Near("spot latitude", lat, 25.9948, 1e-9); Near("spot longitude", lon, -97.1557, 1e-9); if (Say.Place("nothing here", ',', out lat, out lon)) bad++;
        var L = new List<Landing>(); foreach (var p in new[] { new[] { 3.0, 4, .6 }, new[] { 5.0, 4, .8 }, new[] { 4.0, 1, 1.0 } }) L.Add(new Landing { when = "x", craft = "A, b", role = "booster", world = "Kerbin", end = "caught", target = "tower", east = p[0], north = p[1], down = p[2] });
        var g = Group.All(L)[0]; Near("accuracy, middle at (4,3)", g.off, 5, 1e-9); Near("precision", g.scatter, 2, 1e-9); Near("typical miss", g.typical, (5 + Math.Sqrt(41) + Math.Sqrt(17)) / 3, 1e-9); Near("touchdown spread", g.speedScatter, .2, 1e-9);
        Near("two landings give no precision", Group.All(L.GetRange(0, 2))[0].scatter, double.NaN, 0); L.Add(new Landing { role = "booster", world = "Kerbin", end = "lost", target = "tower", east = 900, north = 0 }); g = Group.All(L)[0]; Near("a crash is counted", g.tries - g.down, 1, 0); Near("but not averaged", g.off, 5, 1e-9);
        var r = Landing.Read(L[0].ToString()); Is("saved and read back", r.ToString(), L[0].ToString()); Is("comma in a name", r.craft, "A  b"); L[0].east = double.NaN; if (Landing.Read(L[0].ToString()).Aimed) bad++; if (Landing.Read(Landing.Head) != null) bad++;
        Is("way", Say.Way(4, 3) + " " + Say.Way(-1, 0) + " " + Say.Way(0, 5) + " " + Say.Way(-.1, 5), "northeast west north north");
        if (a.Length > 0) { var T = Track.Load(File.ReadAllLines(a[0])); double v, h; if (!T["booster"].At(60.5, out v, out h)) bad++; Near("Flight 16 at T+60.5", v, 1417, 25); if (T["booster"].At(160, out v, out h)) { bad++; Console.WriteLine("WRONG  answered inside the gap"); } if (T["ship"].At(9999, out v, out h)) bad++; }
        Console.WriteLine(bad == 0 ? "ALL AS EXPECTED" : bad + " WRONG"); return bad;
    }
}
