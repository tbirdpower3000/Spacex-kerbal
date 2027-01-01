// Tests Stats.cs without KSP: mcs -out:check.exe Stats.cs Check.cs && mono check.exe [flight16.csv]
using System;
using System.Collections.Generic;
using System.IO;
using StarshipMeasure;
static class Check {
    static int bad;
    static void Near(string what, double got, double want, double tol) {
        bool ok = double.IsNaN(want) ? double.IsNaN(got) : Math.Abs(got - want) <= tol;
        if (!ok)
            bad++;
        Console.WriteLine((ok ? "ok    " : "WRONG ") + what + ": " + got + (ok ? "" : ", expected " + want));
    }
    static void Is(string what, string got, string want) {
        bool ok = got == want;
        if (!ok)
            bad++;
        Console.WriteLine((ok ? "ok    " : "WRONG ") + what + ": " + got + (ok ? "" : ", expected " + want));
    }
    static int Main(string[] a) {
        Places();
        Landings();
        NoteLines();
        Courses();
        Breakup();
        Margins();
        Engines();
        Crew();
        InWords();
        Flight16(a);
        Console.WriteLine(bad == 0 ? "ALL AS EXPECTED" : bad + " WRONG");
        return bad;
    }
    static void Places() {
        double e, n, lat, lon;
        Say.Off(1, 90.001, 1, 90, 600000, out e, out n);
        Near("0.001 deg east on Kerbin", e, 10.4704, .001);
        Near("no north", n, 0, 1e-9);
        Say.Off(-5.2, -179.9999, -5.2001, 179.9999, 600000, out e, out n);
        Near("across the date line", e, 2.0858, .001);
        Near("north", n, 1.0472, .001);
        // the two lines the game really wrote
        Say.Place("will come back to the Starbase tower: -5.2325441146320477;-79.541021822495765;148.15659088012762;0.73;0.06;0.06;-0.67;1", ';',
                  out lat, out lon);
        Near("tower latitude", lat, -5.2325441146, 1e-9);
        Near("tower longitude", lon, -79.5410218225, 1e-9);
        string way = "Starship's way home ends at the second tower: -5.22653, -79.57525, 108.0 m";
        if (!Say.Spot(way, out lat, out lon))
            bad++;
        Near("second tower", lon, -79.57525, 1e-9);
        Is("aims for a", Say.SpotName(way), "tower");
        Is("or for the", Say.SpotName("Starship's way home ends at the ground beside the towers: -5.2, -79.5, 70.0 m"), "landing spot");
        if (Say.Spot("Starship back to manual: Landed.", out lat, out lon))
            bad++;
        if (!Say.Place("Starship's landing spot: 25.99480, -97.15570, -2.0 m", ',', out lat, out lon))
            bad++;
        Near("spot latitude", lat, 25.9948, 1e-9);
        Near("spot longitude", lon, -97.1557, 1e-9);
        if (Say.Place("nothing here", ',', out lat, out lon))
            bad++;
        Is("way", Say.Way(4, 3) + " " + Say.Way(-1, 0) + " " + Say.Way(0, 5) + " " + Say.Way(-.1, 5), "northeast west north north");
    }
    static List<Landing> Three() {
        var L = new List<Landing>();
        foreach (var p in new[] { new[] { 3.0, 4, .6 }, new[] { 5.0, 4, .8 }, new[] { 4.0, 1, 1.0 } })
            L.Add(new Landing { when = "x", craft = "A, b", role = "booster", world = "Kerbin", end = "caught", target = "tower", east = p[0],
                                north = p[1], down = p[2] });
        return L;
    }
    static void NoteLines() {
        Is("a note", NoteText.Line(1.5, 20, "cargo", "a, \"b\"\nc"), "1.50,20.00,cargo,\"a, 'b' c\"");
        Is("what broke", NoteText.Broke("broke sea-level Raptor 2 on Somebody's ship at T+12 s"), "sea-level Raptor 2");
        Is("broken in a save", NoteText.Broke("broken in this save: left front flap"), "left front flap");
        Is("another line", NoteText.Broke("failure practice is on") ?? "nothing", "nothing");
    }
    static void Landings() {
        var L = Three();
        var g = Group.All(L)[0];
        Near("accuracy, middle at (4,3)", g.off, 5, 1e-9);
        Near("precision", g.scatter, 2, 1e-9);
        Near("typical miss", g.typical, (5 + Math.Sqrt(41) + Math.Sqrt(17)) / 3, 1e-9);
        Near("touchdown spread", g.speedScatter, .2, 1e-9);
        Near("two landings give no precision", Group.All(L.GetRange(0, 2))[0].scatter, double.NaN, 0);
        L.Add(new Landing { role = "booster", world = "Kerbin", end = "lost", target = "tower", east = 900, north = 0 });
        g = Group.All(L)[0];
        Near("a crash is counted", g.tries - g.down, 1, 0);
        Near("but not averaged", g.off, 5, 1e-9);
    }
    static void Courses() {
        var L = Three();
        double c = Say.Course(-5.251486, -101.994799, -5.22653, -79.57525), past, right;
        Near("Starship flew east", c, 88.9, .1); // a great circle south of the equator arrives heading slightly north
        Say.Along(-308.77, -107.60, 90, out past, out right);
        Near("short", past, -308.77, 1e-9);
        Near("right", right, 107.60, 1e-9);
        Is("in words", Say.Side(past, right), "309 m short, 108 m right");
        Near("Super Heavy flew west", Say.Course(-5.242202, -79.343482, -5.232544, -79.541024), 272.8, .1);
        var o = Landing.Read("2026-12-31 11:58:31,A,booster,Kerbin,caught,tower,,349.7,-0.33,0.32,0.60,0.06,0.2,42.3,0");
        Near("an old line still reads", o.north, .32, 1e-9);
        Near("without a place", o.lat, double.NaN, 0);
        L[0].lat = -5.5;
        L[0].past = -3;
        L.Add(new Landing { role = "piece", world = "Kerbin", end = "fell" });
        Near("pieces aren't landings", Group.All(L).Count, 1, 0);
        L.RemoveAt(L.Count - 1);
        Near("place kept", Landing.Read(L[0].ToString()).past, -3, 1e-9);
        var r = Landing.Read(L[0].ToString());
        Is("saved and read back", r.ToString(), L[0].ToString());
        Is("comma in a name", r.craft, "A  b");
        L[0].east = double.NaN;
        if (Landing.Read(L[0].ToString()).Aimed)
            bad++;
        if (Landing.Read(Landing.Head) != null)
            bad++;
    }
    /// 30 s at 70 frames a second. from and to: when a row can't be read; flip: two craft take turns at every frame.
    static int[] Fly(double from, double to, bool flip) {
        var t = new Takes();
        var craft = new[] { Guid.NewGuid(), Guid.NewGuid() };
        int files = 0, rows = 0, tries = 0;
        for (int i = 0; i < 2100; i++) {
            double now = i / 70.0;
            var v = craft[flip ? i % 2 : 0];
            if (t.Ends(v, now))
                t.Ended();
            if (!t.Due(v, now, (float)now, false))
                continue;
            tries++;
            if (now >= from && now < to) {
                if (t.Failed(now, (float)now))
                    t.Ended();
                continue;
            }
            if (!t.Open) {
                files++;
                t.Began((float)now);
            }
            t.Wrote(now, (float)now);
            rows++;
        }
        return new[] { files, rows, tries };
    }
    static void Breakup() {
        var all = Fly(99, 99, false);
        Near("a whole flight, files", all[0], 1, 0);
        Near("a row every half second", all[1], 59, 2);
        var gone = Fly(10, 99, false);
        Near("a breakup for good, files", gone[0], 1, 0);
        Near("rows until then", gone[1], 20, 1);
        Near("tries after it", gone[2] - gone[1], Takes.Limit, 0);
        var back = Fly(10, 13, false);
        Near("a breakup that can be read again, files", back[0], 1, 0);
        Near("its rows", back[1], 53, 2);
        Near("nothing to read from the start, files", Fly(0, 99, false)[0], 0, 0);
        Near("two pieces taking turns at every frame, files at most", Fly(99, 99, true)[0], 12, 2);
        var t = new Takes();
        var v = Guid.NewGuid();
        t.Due(v, 100, 100, false);
        t.Began(100);
        t.Wrote(100, 100);
        Is("another craft ends the file", t.Ends(Guid.NewGuid(), 101) + " " + t.Ends(v, 101) + " " + t.Ends(v, 99), "True False True");
        t.Clear();
        Is("a reverted flight starts at once", t.Due(v, 50, 101, false).ToString(), "True");
    }
    // By hand: 380 s of exhaust is 3,726.5 m/s. 150 t with 10 t to spare: 3726.5 * ln(150/140) = 257.1 m/s. 10 t short: to end up 10 t
    // heavier, 3726.5 * ln(160/150) = 240.5 m/s is missing.
    static void Margins() {
        var s = new Systems { need = 30, left = 40, weight = 150, exhaust = 380 * 9.80665 };
        Near("fuel margin", s.Margin, 10, 1e-9);
        Near("margin as speed", s.Speed, 257.1, .05);
        s.left = 20;
        Near("short, as speed", s.Speed, -240.5, .05);
        s.need = double.NaN;
        Is("no need known", double.IsNaN(s.Margin) + " " + double.IsNaN(s.Speed), "True True");
        Is("no more fuel than ship", double.IsNaN(Systems.Change(3000, 100, 100)).ToString(), "True");
    }
    static Systems Six() {
        var s = new Systems();
        for (int i = 0; i < 6; i++)
            s.engines.Add(new Engine { name = "Raptor " + (i + 1), push = i == 1 ? 0 : i == 4 ? 1600 : 2000, ought = i == 5 ? 0 : 2000 });
        return s;
    }
    static void Engines() {
        var s = Six();
        Near("engines that should burn", s.On, 5, 0);
        Near("dead or weak ones", s.Bad, 2, 0);
        Near("push of what it should be", s.Push, 76, 1e-9);
        Is("each engine", s.Each, "100 0 100 100 80 -");
        Is("their names", s.Names.Split(';').Length + s.Names.Substring(0, 9), "6Raptor 1;");
        Is("all off", double.IsNaN(new Systems().Push) + " " + new Systems().Each, "True ");
        int cells = Systems.Head.Split(',').Length;
        Near("as many cells as names", s.Row().Split(',').Length, cells, 0);
        Is("nothing known leaves cells empty", new Systems().Row(), ",,,,0,0,,,,,,,,,0.0,0.0,,,,");
    }
    // 100 s at 2 g, 20 s at 3.5 g, 10 s at 4.5 g, back to 1 g, and one false reading of 30 g for a single step
    static void Crew() {
        var l = new Load();
        for (int i = 0; i < 150 * 50; i++) {
            double t = i / 50.0;
            l.Step(t < 100 ? 2 : t < 120 ? 3.5 : t < 130 ? 4.5 : 1, .02);
        }
        Near("seconds over 3 g", l.above[0], 30, .2);
        Near("seconds over 4 g", l.above[1], 10, .2);
        Near("the most", l.most, 4.5, .01);
        l = new Load();
        l.Step(1, .02);
        l.Step(30, .02);
        Near("a false reading is flattened", l.most, 3.32, .01);
        l.Step(5, 30);
        Near("a jump in time doesn't count", l.now, 3.32, .01);
    }
    static void InWords() {
        var s = Six();
        s.need = 30;
        s.left = 42.5;
        s.weight = 150;
        s.exhaust = 3726.5;
        s.up = -850;
        s.right = 40;
        s.ahead = -12300;
        Is("fuel", s.Fuel(), "Fuel: 13 t more than the way home needs (worth 324 m/s).");
        Is("engines", s.Engines(), "Engines: 2 of 5 give less than they should, 76 % together.");
        Is("path", s.Path(), "Path: 850 m below the plan, 40 m right, 12.3 km behind.");
        s.booster = true;
        s.left = 29;
        Is("short", s.Fuel(), "Fuel: 1.0 t short for Super Heavy's way home (worth 25 m/s).");
        s.miss = 12;
        Is("coming down", s.Path(), "Path: will come down 12 m from its aim.");
        Is("nothing known", new Systems().Fuel() + new Systems().Pointing(), "Fuel: no figure for the way home now.Nose: nothing to point at now.");
    }
    static void Flight16(string[] a) {
        if (a.Length > 0) {
            var T = Track.Load(File.ReadAllLines(a[0]));
            double v, h;
            if (!T["booster"].At(60.5, out v, out h))
                bad++;
            Near("Flight 16 at T+60.5", v, 1417, 25);
            if (T["booster"].At(160, out v, out h)) {
                bad++;
                Console.WriteLine("WRONG  answered inside the gap");
            }
            if (T["ship"].At(9999, out v, out h))
                bad++;
        }
    }
}
