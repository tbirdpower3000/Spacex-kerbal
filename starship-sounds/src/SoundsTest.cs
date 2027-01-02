// Flies pretend flights past the callouts, and looks the names up in the real plugins. See check.sh.
//   t.exe words <file with the lines' names>     the callouts on whole flights
//   t.exe names <plugin.dll> ...                 every name in Wires.cs is there
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using StarshipSounds;

static class SoundsTest
{
    static int bad;
    static readonly HashSet<string> said = new HashSet<string>();

    static void Ok(bool it, string what)
    {
        Console.WriteLine((it ? "ok    " : "WRONG ") + what);
        if (!it)
            bad++;
    }

    /// One flight: change the moment, and let time pass.
    class Flight
    {
        readonly Callouts c = new Callouts();
        public readonly Moment m = new Moment { ship = "a", parts = 20, step = "Pad", joined = true, fuel = 1000 };
        public readonly List<string> heard = new List<string>();
        public int ticks;

        public void Go(double seconds, Action<double> each = null, double dt = .1)
        {
            int n = (int)Math.Round(seconds / dt);
            for (int i = 1; i <= n; i++)
            {
                m.time += dt;
                if (each != null)
                    each(i * dt);
                foreach (Cue q in c.Hear(Copy()))
                {
                    if (q.tone == "tick")
                        ticks++;
                    if (q.voice == null)
                        continue;
                    heard.Add(q.voice);
                    said.Add(q.voice);
                }
            }
        }

        public void To(string step, double seconds = 1)
        {
            m.step = step;
            Go(seconds);
        }

        Moment Copy()
        {
            var n = new Moment();
            foreach (FieldInfo f in typeof(Moment).GetFields())
                f.SetValue(n, f.GetValue(m));
            return n;
        }

        public void Was(string what, string want)
        {
            string got = string.Join(" ", heard.ToArray());
            Ok(got == want, what + (got == want ? "" : "\n      heard  " + got + "\n      wanted " + want));
            heard.Clear();
        }
    }

    static Flight Climb()
    {
        var f = new Flight();
        f.Go(5);
        f.m.on = true;
        f.Go(1);
        f.Was("switching the autopilot on", "autopilot-on");
        f.To("Up", 5);
        f.m.step = "Lean";
        f.Go(100, t => f.m.push = 35 * Math.Sin(Math.PI * t / 101));
        f.m.push = 0;
        f.Go(20, t => f.m.split = 20 - t);
        f.Was("lift-off to separation", "liftoff max-q split-10");
        Ok(f.ticks == 3, "three ticks before separation");
        f.ticks = 0;
        f.m.joined = false;
        f.m.split = -1;
        f.To("Raise", 5);
        f.m.phase = "Boostback";
        f.Go(30);
        f.m.step = "Coast";
        f.Go(100, t => f.m.wait = 100 - t);
        f.m.phase = "Landing13";
        f.m.wait = -1;
        f.To("Orbit", 10);
        f.m.phase = "";
        f.m.end = "Caught by the tower";
        f.To("Orbit", 10);
        f.m.step = "InOrbit";
        f.Go(.2);
        f.m.on = false;
        f.Go(5);
        f.Was("separation to orbit, and the booster's way home",
              "separation boostback burn-60 burn-10 booster-burn orbit-burn booster-caught in-orbit");
        Ok(f.ticks == 3, "three ticks before the burn");
        return f;
    }

    static void Home(bool tower)
    {
        Flight f = Climb();
        f.m.on = f.m.home = true;
        f.Go(.3);
        f.m.step = "Ready";
        f.Go(30, t => f.m.wait = 30 - t);
        f.m.wait = -1;
        f.To("Brake", 20);
        f.To("Entry", 100);
        f.m.push = 1;
        f.Go(100);
        f.Was("the way out of orbit", "going-home burn-10 braking-burn burn-complete entry");
        f.m.step = "Flop";
        f.m.height = 9000;
        f.Go(85, t => { f.m.height = 9000 - 95 * t; f.m.wait = 85 - t; });
        f.To("Flip", 3);
        f.m.step = "Burn";
        f.Go(18, t => f.m.height = 900 - 50 * t);
        f.m.step = "Down";
        f.Go(tower ? 1 : 6);
        if (tower)
        {
            f.m.caught = true;
            f.Go(6);
        }
        f.m.on = false;
        f.Go(5);
        f.Was(tower ? "down into the arms" : "down on the ground", "belly-flop height-5000 height-2000 flip-ready height-1000 flip "
              + "landing-burn height-500 height-200 height-100 height-50 " + (tower ? "ship-caught" : "touchdown"));
    }

    /// Too heavy, then short of Starbase: hud-32's fuel dump and its two ways back to the tower.
    static void Detour()
    {
        var f = new Flight();
        f.m.joined = false;
        f.m.step = "InOrbit";
        f.Go(1);
        f.m.dumping = true;
        f.Go(30);
        f.m.dumping = false;
        f.Go(5);
        f.Was("dumping fuel", "dump-on dump-off");
        f.m.on = f.m.home = true;
        f.m.step = "Entry";
        f.m.way = "Coast";
        f.Go(20);
        f.m.push = 1;
        f.Go(5);
        f.m.push = 0;
        f.m.way = "Up";
        f.To("Brake", 30);
        f.m.step = "Ready";
        f.Go(100, t => f.m.wait = 100 - t);
        f.m.wait = -1;
        f.To("Brake", 20);
        f.Was("climbing back to orbit", "autopilot-on entry back-up burn-60 burn-10 engine-burn");
        f.m.way = "Wait";
        f.To("Ready", 20);
        f.m.way = "Brake";
        f.To("Brake", 20);
        f.m.way = "Coast";
        f.To("Entry", 20);
        f.m.way = "Fix";
        f.To("Brake", 9);
        f.m.way = "Coast";
        f.To("Entry", 20);
        f.m.push = 1;
        f.Go(5);
        f.Was("the next pass, with a push toward Starbase", "braking-burn burn-complete way-fix burn-complete entry");
    }

    static void Trouble()
    {
        var f = new Flight();
        f.Go(1);
        f.To("Up", 2);
        f.m.stranded = true;
        f.Go(30);
        f.m.joined = false;
        f.To("Entry", 5);
        f.m.on = true;
        f.Go(1);
        f.m.keep = 60;
        f.m.fuel = 50;
        f.Go(30);
        f.m.tooHeavy = true;
        f.Go(30);
        f.m.warning = true;
        f.Go(1);
        f.m.warning = false;
        f.Go(1);
        f.Was("each warning once, and none for a hiccup", "liftoff booster-stranded separation autopilot-on low-fuel too-heavy");
        f.m.warning = true;
        f.Go(5);
        f.m.on = false;
        f.m.lost = true;
        f.Go(5);
        f.m.end = "Landed away from the tower";
        f.Go(1);
        f.Was("a fault that lasts, and a flight key", "booster-lost your-control check-display booster-landed".Replace(
            "booster-lost your-control check-display", "check-display booster-lost your-control"));
        f.m.ship = "b";
        f.m.tooHeavy = f.m.warning = false;
        f.m.keep = -1;
        f.m.step = "InOrbit";
        f.Go(5);
        f.m.time -= 500;
        f.m.step = "Burn";
        f.Go(.1);
        f.Was("another ship, and a loaded save, start silently", "");
    }

    static void Others()
    {
        var f = new Flight();
        f.m.step = "InOrbit";
        f.m.joined = false;
        f.Go(1);
        f.m.other = "dock";
        f.Go(60);
        f.m.parts = 40;
        f.m.ship = "both";
        f.Go(.1);
        f.m.other = "";
        f.Go(5);
        f.Was("docking, with the ships becoming one just before it ends", "dock-on docked");
        f.m.other = "leave";
        f.Go(9);
        f.m.other = "";
        f.Go(2);
        f.m.other = "dock";
        f.Go(9);
        f.m.other = "";
        f.Go(2);
        f.Was("backing away, and docking that was stopped", "leave-on dock-on your-control");
        f.m.other = "park";
        f.Go(9);
        f.m.other = "";
        f.Go(2);
        f.Was("parking", "park-on your-control");
        f.m.other = "trip";
        foreach (string t in new[] { "Waiting for the burn to the Mun", "Burning for the Mun", "On the way to the Mun", "Correcting the course",
                                     "On the way to the Mun", "Turning round to brake", "Braking into orbit round the Mun", "In orbit round the Mun" })
        {
            f.m.title = t;
            if (t.StartsWith("Waiting"))
                f.Go(100, s => f.m.wait = 100 - s);
            f.m.wait = -1;
            f.Go(20);
        }
        Ok(f.ticks == 3, "three ticks before the Moon trip's burn");
        f.m.other = f.m.title = "";
        f.Go(2);
        f.Was("a trip to the Mun", "trip-on burn-60 burn-10 engine-burn burn-complete course-burn burn-complete braking-burn in-orbit-there your-control");
        f.m.step = "";
        f.m.other = "land";
        foreach (string t in new[] { "Waiting for the first burn", "Lowering the orbit", "Coasting down", "Braking", "Coming down" })
        {
            f.m.title = t;
            f.Go(20);
        }
        f.m.title = "On the landing engines";
        f.m.height = 990;
        f.Go(60, t => f.m.height = 990 - 16.48 * t);
        f.m.other = "";
        f.m.height = 1e9;
        f.Go(2);
        f.Was("a Mun landing", "land-on engine-burn burn-complete braking-burn height-1000 landing-engines height-500 "
              + "height-200 height-100 height-50 touchdown");
    }

    static void Turns()
    {
        var l = new Line();
        l.Add(new Cue { voice = "a", rank = Rank.Say, good = 4 }, 0);
        l.Add(new Cue { voice = "b", rank = Rank.Say, good = 1 }, 0);
        l.Add(new Cue { voice = "w", rank = Rank.Warn, good = 9 }, 0);
        Ok(l.Urgent && l.Next(0).voice == "w" && !l.Urgent, "a warning goes first");
        Ok(l.Next(2).voice == "a" && l.Next(2) == null, "a height that is out of date is dropped");
    }

    static int Words(string file)
    {
        Home(true);
        Home(false);
        Detour();
        Trouble();
        Others();
        Turns();
        var made = new HashSet<string>(File.ReadAllLines(file).Where(s => s != ""));
        Ok(said.IsSubsetOf(made), "every line said was recorded " + string.Join(" ", said.Except(made).ToArray()));
        Ok(made.IsSubsetOf(said), "every line recorded was said in these flights " + string.Join(" ", made.Except(said).ToArray()));
        return bad;
    }

    /// What one name gives is what the next one reads from, in the order of Watch.cs. The game loads the fuel gauge first, and it
    /// has the autopilot's classes built in: with those nothing could be read (first flight, 2 January 2027).
    static void Fits(Wires w, Assembly[] all)
    {
        string[] twice = { "StarshipAutopilot.ShipOrder" };
        Ok(twice.All(n => all.Count(a => a.GetType(n, false) != null) > 1), "a second plugin with the autopilot's classes is in this test");
        string[] own = { "StarshipAutopilot.Hud", "StarshipRefuel.Docking", "StarshipTrip.Trip", "StarshipMoon.Landing" };
        Ok(own.All(n => all.Count(a => a.GetType(n, false) != null) == 1), "only one plugin has each of the classes that tell them apart");
        var bad = new List<string>();
        foreach (string s in new[] { "Hud.pilot ShipPilot", "Hud.b ModuleBoosterReturn", "ShipPilot.order ShipOrder", "ShipPilot.now Flight",
                                     "ShipPilot.hold ModuleShipCatch", "ShipPilot.computer FlightComputer", "ModuleBoosterReturn.g Guide",
                                     "ShipPilot.guide ShipGuide", "ShipGuide.ret Home", "Docking.me Docker", "Landing.me MoonPilot",
                                     "MoonPilot.rig Rig" })
        {
            string[] a = s.Split(' ');
            Type gives = w.Gives(a[0]), reads = w.Kind(a[1]);
            if (reads != null && (gives == null || !reads.IsAssignableFrom(gives)))
                bad.Add(s);
        }
        Ok(bad.Count == 0, "every name is read from the plugin that it belongs to " + string.Join(", ", bad.ToArray()));
    }

    static int Names(IEnumerable<string> files)
    {
        Assembly[] all = files.Select(f => Assembly.LoadFrom(f)).ToArray();
        var w = new Wires(n => Wires.In(all, n));
        Ok(w.missing.Count == 0, "the autopilot has every name " + string.Join(" ", w.missing.ToArray()));
        Ok(w.without.Count == 0, "docking, the Moon trip and the landing have every name " + string.Join(" ", w.without.ToArray()));
        Console.WriteLine("not in this autopilot yet: " + string.Join(" ", w.older.ToArray()));
        Fits(w, all);
        string code = File.ReadAllText("Callouts.cs");
        foreach (string kind in new[] { "Step", "Phase" })
        {
            Type t = all.Select(x => x.GetType("StarshipAutopilot." + kind, false)).First(x => x != null);
            Console.WriteLine("not used from " + kind + ": " + string.Join(" ", Enum.GetNames(t).Where(n => !code.Contains("\"" + n + "\"")).ToArray()));
        }
        var steps = Enum.GetNames(all.Select(x => x.GetType("StarshipAutopilot.Step", false)).First(x => x != null));
        string[] gone = Callouts.Steps.Where(n => !steps.Contains(n)).ToArray();
        Ok(gone.Length == 0, "every step in the story is one of the autopilot's " + string.Join(" ", gone));
        return bad;
    }

    static int Main(string[] a)
    {
        return a[0] == "names" ? Names(a.Skip(1)) : Words(a[1]);
    }
}
