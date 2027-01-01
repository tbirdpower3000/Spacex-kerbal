// Checks Rules.cs.   sh check.sh runs it.
using System;
using System.Collections.Generic;
using StarshipFailures;

static class Test
{
    static int bad;

    static void Is(string what, bool ok)
    {
        if (!ok)
            bad++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what);
    }

    static int Main()
    {
        Saved();
        Shares();
        Surprises();
        WontLight();
        Endings();
        Console.WriteLine(bad == 0 ? "ALL PASS" : bad + " FAILED");
        return bad;
    }

    static void Saved()
    {
        var b = new Break { part = 4000000001, kind = Kind.Flap, index = 0, name = "left rear flap", steered = true, was = 35, stuck = 12.345f };
        Break c = Break.Read(b.Write());
        bool same = c != null && c.Same(b.part, b.kind, b.index) && c.name == b.name && c.was == b.was;
        Is("a break survives being saved and loaded", same && c.stuck == b.stuck && c.steered);
        Is("nonsense in a saved game is ignored", Break.Read("") == null && Break.Read(null) == null && Break.Read("1|9|0|1|0|0|x") == null);
    }

    static void Shares()
    {
        var was = new float[13];
        for (int i = 0; i < 13; i++)
            was[i] = 1f / 13;
        var dead = new bool[13];
        dead[4] = true;
        float left;
        float[] now = Nozzles.Shares(was, dead, out left);
        double sum = 0;
        for (int i = 0; i < 13; i++)
            sum += now[i];
        Is("a dead nozzle pushes nothing", now[4] == 0);
        Is("the others push exactly as before", Math.Abs(now[0] * left - was[0]) < 1e-6);
        Is("12 of 13 are left", Math.Abs(left - 12.0 / 13) < 1e-6 && Math.Abs(sum - 1) < 1e-5);
        for (int i = 0; i < 13; i++)
            dead[i] = true;
        now = Nozzles.Shares(was, dead, out left);
        Is("all dead: no push and no nonsense numbers", left == 0 && now[0] == 0);
        Is("the next one to break skips dead ones", Nozzles.Next(0, 3, i => i < 2) == 2 && Nozzles.Next(0, 3, i => true) == -1);
    }

    static void WontLight()
    {
        Is("the burn back is left alone", !NoLight.Now(true, 60000, 300) && !NoLight.Now(true, 60000, -100) && !NoLight.Now(true, 5000, 200));
        Is("they fail when the landing burn lights, not before", NoLight.Now(true, 2000, -330) && !NoLight.Now(false, 2000, -330));
        var dice = new Random(3);
        var hits = new int[13];
        bool right = true;
        for (int i = 0; i < 1300; i++)
        {
            List<int> p = NoLight.Pick(5, dice, x => x == 4);
            right &= p.Count == 5 && !p.Contains(4) && new HashSet<int>(p).Count == 5;
            foreach (int x in p)
                hits[x]++;
        }
        int least = int.MaxValue;
        for (int i = 0; i < 13; i++)
            least = i == 4 ? least : Math.Min(least, hits[i]);
        Is("5 different ones by chance, never one already dead", right && least > 400);
        Is("no more than there are, and none when none is asked", NoLight.Pick(8, dice, x => x < 9).Count == 4 && NoLight.Pick(0, dice, x => false).Count == 0);
        Is("nonsense in a saved game counts as none", NoLight.Read("5") == 5 && NoLight.Read(null) == 0 && NoLight.Read("99") == 0 && NoLight.Read("-1") == 0 && NoLight.Read("x") == 0);
    }

    static void Surprises()
    {
        var dice = new Random(1);
        double least = 1e9,
            most = 0;
        bool idle = false;
        for (int n = 0; n < 2000; n++)
        {
            var s = new Surprise();
            s.Arm(dice);
            for (int i = 0; i < 1000; i++)
                idle |= s.Tick(1, false);
            double t = 0;
            while (!s.Tick(.02, true) && t < 100)
                t += .02;
            least = Math.Min(least, t);
            most = Math.Max(most, t);
            idle |= s.Tick(1000, true);
        }
        Is("never while the part is idle, and only once", !idle);
        Is("a surprise comes after 5 to 60 s of use: " + least.ToString("F1") + " to " + most.ToString("F1"), least > 4.9 && most < 60.1);
        Is("not armed, nothing happens", !new Surprise().Tick(1000, true));
    }

    static string Run(Func<int, object[]> at)
    {
        var o = new Outcome();
        for (int i = 0; i < 100; i++)
        {
            object[] a = at(i);
            o.Look(.5, (bool)a[0], (int)a[1], (bool)a[2], (double)a[3], (double)a[4], (bool)a[5]);
        }
        return o.said;
    }

    static void Endings()
    {
        Is("still flying: no verdict", Run(i => new object[] { true, 40, false, 200.0, 5000.0, false }) == "");
        Is("coasting in orbit: no verdict", Run(i => new object[] { true, 40, false, 2200.0, 100000.0, false }) == "");
        Is("landed", Run(i => new object[] { true, 40, false, i < 20 ? 9.0 : 0, 20.0, i > 20 }) == "is down and in one piece");
        Is("caught", Run(i => new object[] { true, 40, false, i < 20 ? 9.0 : 0, 60.0, false }) == "was caught by the tower");
        Is("destroyed", Run(i => new object[] { i < 20, 40, false, 90.0, 60.0, false }) == "was destroyed");
        Is("broke up", Run(i => new object[] { true, i < 20 ? 40 : 9, false, 90.0, 60.0, false }) == "broke up");
        Is("staging isn't breaking up", Run(i => new object[] { true, i < 20 ? 60 : 30, i == 20, 90.0, 60000.0, false }) == "");
        Is("hanging still for a moment isn't the end", Run(i => new object[] { true, 40, false, i % 8 == 0 ? 2.0 : 0, 60.0, false }) == "");
        var two = new List<Break> { new Break { name = "a" }, new Break { name = "b" } };
        Is("words", Words.List(new List<Break>()) == "nothing broken" && Words.List(two) == "a, b");
    }
}
