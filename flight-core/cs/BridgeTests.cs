// The bridge to GMAT, with make-believe GMATs that hang, crash or talk nonsense, and with the real one if it is there.
//   mono bridge.exe <library> <work folder> [GMAT's console program]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using StarshipRefuel;
using StarshipCore;

public static class BridgeTests
{
    const double Kerbin = 3.5316e12, Earth = 3.986004418e14; // m3/s2
    static int failed;
    static string work;

    static void Check(string what, bool ok, string detail = "")
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + what + (detail == "" ? "" : ": " + detail));
        if (!ok)
            failed++;
    }

    /// A burn from a low round orbit to a place as far away as a moon, and our own answer to it.
    static BurnAsk Question(Random q, bool earth, out V3 ours)
    {
        double mu = earth ? Earth : Kerbin, radius = earth ? 6.371e6 : 6e5, r = radius + (earth ? 2e5 : 1e5), far = earth ? 3.85e8 : 1.2e7;
        double turn = 2 * Math.PI * q.NextDouble(), tilt = .5 * q.NextDouble(), ahead = Math.PI * (.9 + .08 * q.NextDouble());
        V3 x = new V3(Math.Cos(turn), Math.Sin(turn), 0), axis = new V3(0, -Math.Sin(tilt), Math.Cos(tilt)), y;
        x = (x - axis * V3.Dot(x, axis)).Unit;
        y = V3.Cross(axis, x);
        var ask = new BurnAsk { mu = mu, radius = radius, r = x * r, v = y * Math.Sqrt(mu / r), at = 1000 };
        ask.goal = (x * Math.Cos(ahead) + y * Math.Sin(ahead)) * far + axis * (far * .02 * (q.NextDouble() - .5));
        double half = (r + far) / 2;
        ask.flight = Math.PI * Math.Sqrt(half * half * half / mu) * (.8 + .3 * q.NextDouble());
        V3 a, b;
        bool found = FlightCore.Lambert(mu, ask.r, ask.goal, ask.flight, V3.Cross(ask.r, ask.v), 0, false, out a, out b);
        ours = a - ask.v;
        // GMAT starts 1 % away from our answer, so it has to find the burn by itself
        ask.guess = ours * 1.01;
        Check("our sums find a burn", found);
        return ask;
    }

    /// A copy of this very program stands in for GMAT. What it does is in its name, see Pretend.
    static Gmat Fake(string name, double patience = 20)
    {
        string me = typeof(BridgeTests).Assembly.Location, copy = Path.Combine(work, name + ".exe"), program = copy;
        File.Copy(me, copy, true);
        if (Environment.OSVersion.Platform != PlatformID.Win32NT)
        {
            program = Path.Combine(work, name);
            File.WriteAllText(program, "#!/bin/sh\nexec mono \"$0.exe\" \"$@\"\n");
            using (Process p = Process.Start("chmod", "+x \"" + program + "\""))
                p.WaitForExit();
        }
        return new Gmat(program, Path.Combine(work, "fake"), patience);
    }

    /// The make-believe GMAT. Its last argument is the script; the answer goes beside it.
    static int Pretend(string name, string script)
    {
        string answer = Path.Combine(Path.GetDirectoryName(script), "answer.txt"), right = Path.Combine(work, "right.txt");
        var says = new Dictionary<string, string> { { "nonsense", "banana 1 2" }, { "nan", "NaN 0 0" }, { "wrong", "0.1 0.2 0.3" } };
        if (name == "hangs")
            Thread.Sleep(30000);
        if (name == "crashes")
            Process.GetCurrentProcess().Kill();
        if (name == "slow")
            Thread.Sleep(300);
        if (name == "chatty")
            Console.WriteLine(new string('x', 1000000)); // more than fits in the pipe between two programs
        if (name != "silent")
            File.WriteAllText(answer, says.ContainsKey(name) ? says[name] : File.ReadAllText(right));
        return name == "late" ? 1 : 0;
    }

    static void Troubles(BurnAsk ask, V3 ours)
    {
        V3 km = ours * .001;
        File.WriteAllText(Path.Combine(work, "right.txt"), string.Format(CultureInfo.InvariantCulture, "{0:R} {1:R} {2:R}", km.x, km.y, km.z));
        var cases = new Dictionary<string, Gmat>
        {
            { "not installed", new Gmat(Path.Combine(work, "nowhere"), Path.Combine(work, "fake"), 20) },
            { "hangs", Fake("hangs", .5) },
            { "crashes", Fake("crashes") },
            { "says nothing", Fake("silent") },
            { "talks nonsense", Fake("nonsense") },
            { "gives no number", Fake("nan") },
            { "gives a wrong burn", Fake("wrong") },
            { "answers, then fails", Fake("late") }
        };
        foreach (var c in cases)
        {
            BurnPlan plan = c.Value.Ask(ask);
            Check("GMAT " + c.Key + ": its answer isn't used", plan.fault != "", plan.fault);
        }
        foreach (string name in new[] { "good", "chatty" })
        {
            BurnPlan plan = Fake(name).Ask(ask);
            Check("a right answer is used (" + name + ")", plan.fault == "", plan.fault);
        }
        ask.mu = double.NaN;
        Check("an impossible question isn't asked", Fake("good").Ask(ask).fault != "");
        ask.mu = Kerbin;
    }

    static BurnPlan Wait(Desk desk, double now, V3 r, V3 v, out double longest)
    {
        longest = 0;
        for (int i = 0; i < 6000 && desk.Busy; i++)
        {
            Stopwatch clock = Stopwatch.StartNew();
            BurnPlan plan = desk.Take(now, r, v);
            longest = Math.Max(longest, clock.Elapsed.TotalMilliseconds);
            if (plan != null)
                return plan;
            Thread.Sleep(5);
        }
        return null;
    }

    /// What the game's own thread sees: it never waits, and only a plan about this very flight gets through.
    static void OnTime(BurnAsk ask)
    {
        var desk = new Desk(Fake("slow"));
        V3 r = ask.r, v = ask.v;
        FlightCore.Coast(ask.mu, ref r, ref v, -600); // the ship, 10 minutes before the burn
        Stopwatch clock = Stopwatch.StartNew();
        bool asked = desk.Ask(ask), twice = desk.Ask(ask);
        double asking = clock.Elapsed.TotalMilliseconds, longest;
        BurnPlan plan = Wait(desk, ask.at - 600, r, v, out longest);
        Check("one question at a time", asked && !twice);
        Check("the game never waits for GMAT", plan != null && asking < 50 && longest < 50,
            string.Format("asking {0:F2} ms, longest look {1:F2} ms, GMAT {2:F0} ms", asking, longest, plan == null ? 0 : plan.took * 1000));
        desk.Ask(ask);
        Check("an answer after the burn is dropped", Wait(desk, ask.at + 1, ask.r, ask.v, out longest) == null && desk.Fault != "", desk.Fault);
        desk.Ask(ask);
        Check("an answer for another path is dropped", Wait(desk, ask.at - 600, r, v * 1.001, out longest) == null && desk.Fault != "", desk.Fault);
        desk = new Desk(Fake("silent"));
        for (int i = 0; i < Desk.Patience; i++)
        {
            desk.Ask(ask);
            Wait(desk, ask.at - 600, r, v, out longest);
        }
        bool rests = desk.Resting && !desk.Ask(ask);
        desk.Again();
        Check("after three bad answers GMAT is left alone until asked back", rests && desk.Ask(ask));
    }

    static List<string> Listen(Listener listener, Heard plan, out double hearing)
    {
        Stopwatch clock = Stopwatch.StartNew();
        listener.Hear(plan);
        hearing = clock.Elapsed.TotalMilliseconds;
        for (int i = 0; i < 6000 && listener.Busy; i++)
            Thread.Sleep(5);
        var lines = new List<string>();
        for (string line = listener.Say(); line != null; line = listener.Say())
            lines.Add(line);
        return lines;
    }

    /// Listening only: the differences are written down, and nothing that goes wrong gets out.
    static void Listening(string library, string program, BurnAsk ask, V3 ours)
    {
        V3 r = ask.r, v = ask.v;
        FlightCore.Coast(ask.mu, ref r, ref v, -600);
        var plan = new Heard { name = "test", mu = ask.mu, radius = ask.radius, now = ask.at - 600, r = r, v = v };
        plan.at = ask.at;
        plan.change = ours;
        plan.flight = ask.flight;
        double hearing;
        Gmat gmat = program == null ? Fake("good") : new Gmat(program, Path.Combine(work, "listen"), 30);
        List<string> lines = Listen(new Listener(library, gmat), plan, out hearing);
        foreach (string line in lines)
            Console.WriteLine("     " + line);
        Check("listening writes down Rust's and GMAT's answers", lines.Count == 4 && lines.Count(l => l.Contains("from the plan's")) == 2);
        Check("and the game doesn't wait for it", hearing < 50, hearing.ToString("F2") + " ms");
        lines = Listen(new Listener("no/such/file", new Gmat("nowhere", Path.Combine(work, "listen"), 1)), plan, out hearing);
        Check("without Rust and GMAT it only says so", lines.Count == 2 && lines[0].Contains("no such file") && lines[1].Contains("not installed"));
        plan.r = new V3(double.NaN, 0, 0);
        lines = Listen(new Listener(library, null), plan, out hearing);
        Check("an impossible plan gets no answer", lines.Count == 3 && lines[1].Contains("no answer") && lines[2].Contains("no burn"));
    }

    /// How much the burn's size may differ because GMAT stops looking once it is within 1 cm of the goal along each axis.
    static double Propagated(BurnAsk ask)
    {
        double sum = 0;
        foreach (V3 off in new[] { new V3(.01, 0, 0), new V3(0, .01, 0), new V3(0, 0, .01) })
        {
            V3 more, less, end, h = V3.Cross(ask.r, ask.v);
            FlightCore.Lambert(ask.mu, ask.r, ask.goal + off, ask.flight, h, 0, false, out more, out end);
            FlightCore.Lambert(ask.mu, ask.r, ask.goal - off, ask.flight, h, 0, false, out less, out end);
            double share = ((more - ask.v).Mag - (less - ask.v).Mag) / 2;
            sum += share * share;
        }
        return Math.Sqrt(sum);
    }

    /// The three measures of starship-measure/MEASURES.md, for the size of the burn: ours minus GMAT's.
    static void Measures(List<double> errors, double propagated)
    {
        double mean = errors.Average(), spread = Math.Sqrt(errors.Sum(e => (e - mean) * (e - mean)) / (errors.Count - 1));
        Console.WriteLine("     size of the burn, ours minus GMAT: accuracy {0:E1} m/s, precision {1:E1} m/s (n = {2}), propagated error up to {3:E1} m/s",
            mean, spread, errors.Count, propagated);
    }

    static void Real(string program)
    {
        const int Each = 20;
        var q = new Random(3);
        foreach (bool earth in new[] { false, true })
        {
            double apart = 0, miss = 0, took = 0, propagated = 0;
            int good = 0;
            var errors = new List<double>();
            for (int i = 0; i < Each; i++)
            {
                V3 ours;
                BurnAsk ask = Question(q, earth, out ours);
                BurnPlan plan = new Gmat(program, Path.Combine(work, "real"), 30).Ask(ask);
                if (plan.fault != "")
                {
                    Console.WriteLine("     " + plan.fault);
                    continue;
                }
                good++;
                errors.Add(ours.Mag - plan.burn.Mag);
                propagated = Math.Max(propagated, Propagated(ask));
                apart = Math.Max(apart, (plan.burn - ours).Mag);
                miss = Math.Max(miss, plan.miss);
                took += plan.took / Each;
            }
            Check("GMAT and the Rust sums agree, " + (earth ? "Earth" : "Kerbin"), good == Each && apart < .01,
                string.Format("{0} of {1} burns, at most {2:E1} m/s apart, {3:F2} m from the goal, {4:F2} s each", good, Each, apart, miss, took));
            if (good > 1)
                Measures(errors, propagated);
        }
    }

    public static int Main(string[] args)
    {
        string name = Path.GetFileNameWithoutExtension(typeof(BridgeTests).Assembly.Location);
        work = Path.GetDirectoryName(typeof(BridgeTests).Assembly.Location);
        if (name != "bridge")
            return Pretend(name, args[args.Length - 1]);
        work = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(work);
        Check("the library loads", FlightCore.Open(args[0]), FlightCore.Why);
        V3 ours;
        BurnAsk ask = Question(new Random(1), false, out ours);
        Troubles(ask, ours);
        OnTime(ask);
        Listening(args[0], args.Length > 2 ? args[2] : null, ask, ours);
        FlightCore.Open(args[0]);
        if (args.Length > 2)
            Real(args[2]);
        else
            Console.WriteLine("     the real GMAT was not tried");
        return failed == 0 ? 0 : 1;
    }
}
