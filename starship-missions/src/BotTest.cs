// Flies whole missions on a pretend KSP, with faults and take-overs, to check the bot's decisions:  sh check.sh
// The pretend game knows only states and times, no physics. It checks that the bot presses the right button at the right moment, not that the ships fly well.
using System;
using System.Collections.Generic;
using StarshipMissions;

/// One ship of the pretend game.
class Hull
{
    public uint key;
    public string site, craft;
    public Stage at;                // where it is: Ready = on the pad, Climb, Orbit, Meet = docked, Home = on the way down, Done = landed
    public double until, given, room;
    public Hull mate;
    public bool crew, foreign;      // foreign: not launched by this mission
}

class World
{
    public readonly List<Hull> hulls = new List<Hull>();
    public readonly List<string> faults = new List<string>(), log = new List<string>();
    readonly Random dice;
    public Bot bot;
    public double now = 1000, real, load = 120;
    public int launches, recovered, mostUp, grounded, cleared;
    public double seen = 1e9;       // the shortest look at a ship that is home, s
    double rails = -9, landed = -1;
    const string Second = "Starbase2", Ground = "Ground";
    bool flight, armed, docking, sending;
    Hull active;
    double scene = -9, busy, window = double.NaN, booster = -1, calc = -1, leaving = -1;
    string boosterSite = "";
    uint next = 100;

    public World(int seed) { dice = new Random(seed); }

    bool Fault(string name)
    {
        if (!faults.Contains(name)) return false;
        faults.Remove(name);
        return true;
    }
    Hull Get(uint key) { return hulls.Find(h => h.key == key); }
    public Hull Add(string craft, double room)
    {
        var h = new Hull { key = next++, craft = craft, at = Stage.Orbit, room = room, site = "" };
        hulls.Add(h);
        return h;
    }
    void Scene(bool toFlight, Hull h)
    {
        flight = toFlight;
        active = h;
        scene = real;
        docking = sending = armed = false;
        bot = Bot.Read(bot.Write());        // KSP writes the save and reads it again at every change of scene
    }
    static void Must(bool ok, string what) { if (!ok) throw new Exception(what); }

    public Seen Look(bool hands)
    {
        var s = new Seen { now = now, real = real, flightScene = flight, center = !flight, steady = real - scene > 4, hands = hands };
        Flight f = bot.Now;
        if (!s.steady || f == null) return s;
        if (flight && active != null && active.at == Stage.Ready) bot.OnPad(active.key, active.key + 5000);
        uint key = bot.StepOf(f).target;
        Hull w = Get(key), h = Get(f.ship);
        s.target = w != null;
        s.room = w == null ? -1 : w.room;
        s.joined = h != null && w != null && h.mate == w;
        s.coming = Coming(f.site);
        Pads(s, f);
        s.canLeave = active == null || !Moving(active);
        s.booster = flight && booster > now;
        s.alive = h != null;
        if (h == null) return s;
        s.orbit = h.at == Stage.Orbit || h.at == Stage.Meet;
        if (!flight) return s;
        Ship(s, h);
        return s;
    }
    double Coming(string site) { return calc > now && boosterSite == site ? calc : -1; }
    static bool Moving(Hull h) { return h.at == Stage.Climb || h.at == Stage.Home; }
    static bool Theirs(Hull x) { return x.crew || x.foreign; }
    static bool Yard(Hull x) { return x.at == Stage.Done && (x.site == Bot.Starbase || x.site == Second || x.site == Ground); }
    bool Free(string tower) { return !hulls.Exists(x => x.at == Stage.Done && x.site == tower) && Coming(tower) < 0; }
    void Pads(Seen s, Flight f)
    {
        s.due = Coming(Bot.Starbase) > 0;
        s.towers = (Free(Bot.Starbase) ? 1 : 0) + (Free(Second) ? 1 : 0);
        s.yardOurs = hulls.Exists(x => Yard(x) && !Theirs(x));
        foreach (Hull x in hulls)
            if (x.at == Stage.Done && x.site == f.site)
                if (Theirs(x)) s.padOther = true;
                else s.padOurs = true;
    }
    static bool Piloted(Hull h) { return h != null && (h.at == Stage.Ready || h.at == Stage.Climb || h.at == Stage.Home); }
    void Ship(Seen s, Hull h)
    {
        s.active = h == active;
        s.pad = h.at == Stage.Ready;
        s.down = h.at == Stage.Done;
        s.pilot = armed && Piloted(active);
        s.homeward = active != null && active.at == Stage.Home;
        s.docking = docking || leaving > now;
        s.leaving = leaving > now;
        s.packed = real < rails;
        s.window = window;
        s.sending = sending;
        s.moved = h.given;
        s.canSend = h.mate != null && h.given <= 0 ? Math.Min(h.mate.room, 112) : 0;
    }

    public void Do(Act a)
    {
        Flight f = bot.Now;
        Look(a);
        if (a == Act.None) return;
        log.Add(now.ToString("F0") + " " + a + " " + f.craft + " " + f.site);
        bool center = a == Act.WarpCenter || a == Act.ClearPad || a == Act.Launch;
        Must(center != flight || a == Act.Focus, a + " in the wrong place");
        if (a == Act.ToCenter) { Must(booster <= now, "left while the booster was flying"); Scene(false, null); }
        else if (a == Act.WarpCenter) now = calc + 5;
        else if (a == Act.ClearPad) Clear(f);
        else if (a == Act.Launch) Launch(f);
        else if (a == Act.Focus) Scene(true, Get(f.ship));
        else InFlight(a, f);
    }
    void Clear(Flight f)
    {
        if (f.stage == Stage.Home) cleared++;
        recovered += hulls.RemoveAll(x => x.at == Stage.Done && (x.site == f.site || Yard(x)) && !Theirs(x));
    }
    void Look(Act a)
    {
        if (landed < 0 || a == Act.None) return;
        seen = Math.Min(seen, real - landed);
        landed = -1;
    }
    void Launch(Flight f)
    {
        Must(!hulls.Exists(x => x.site == f.site && (x.at == Stage.Done || x.at == Stage.Ready)), "launched from a pad that isn't clear");
        Must(calc < now || boosterSite != f.site, "launched while a booster was coming");
        launches++;
        if (Fault("no rocket")) return;
        var h = new Hull { key = next++, site = f.site, craft = f.craft, at = Stage.Ready, room = f.craft == "Ship" ? 1000 : 0, crew = f.craft == "Crew" };
        hulls.Add(h);
        window = double.NaN;
        Scene(true, h);
        mostUp = Math.Max(mostUp, hulls.FindAll(x => x.craft == "Tanker" && x.at != Stage.Done).Count);
    }
    void InFlight(Act a, Flight f)
    {
        Hull h = Get(f.ship), w = Get(bot.StepOf(f).target);
        Must(h == active, a + " for a ship that isn't being flown");
        switch (a)
        {
            case Act.Arm:
                armed = true;
                if (double.IsNaN(window) && w != null && !Fault("no window")) window = now + 200 + dice.Next(3000);
                break;
            case Act.LiftOff: Must(armed, "lift-off without the autopilot"); Up(h); break;
            case Act.Skip: now = Math.Max(now, window - 30); break;
            case Act.Dock: Must(!docking && h.mate == null, "docking twice"); docking = true; busy = now + 900; break;
            case Act.Send: Must(h.mate != null && !sending, "send without a ship"); sending = true; busy = now + 900; break;
            case Act.Undock: Undock(h); break;
            case Act.FlyHome: Home(h); break;
            default: throw new Exception("unknown act " + a);
        }
    }
    void Up(Hull h)
    {
        h.at = Stage.Climb;
        h.until = now + 480;
        booster = now + 520;      // the last ones land after the ship is in orbit
        boosterSite = h.site;
        if (dice.Next(2) == 0) { calc = now + 700; booster = now + 200; }
    }
    void Undock(Hull h)
    {
        Must(!sending, "undocked while fuel was moving");
        Must(real >= rails + 2, "undocked before time warp had ended");
        if (Fault("undock fails")) return;
        if (Fault("lost at undocking")) hulls.Remove(h.mate);
        h.mate = null;
        h.at = Stage.Orbit;
        leaving = now + 150;
    }
    void Home(Hull h)
    {
        Must(leaving <= now && h.mate == null, "flew home too close to the other ship");
        if (Fault("home fails")) return;
        h.at = Stage.Home;
        h.until = now + 2400;
        armed = true;
    }

    /// Half a second of the player's time; the game's clock runs on faster.
    public void Pass()
    {
        real += .5;
        now += real - scene > 4 ? 10 : 0;
        foreach (Hull h in hulls.ToArray()) Move(h);
        if (calc > 0 && now > calc)
        {
            calc = -1;
            hulls.Add(new Hull { key = next++, craft = "Booster", site = boosterSite, at = Stage.Done });
        }
        if (active == null || !hulls.Contains(active)) return;
        if (active.at == Stage.Ready && armed && now >= window) { window = double.NaN; Up(active); }
        if (docking && now > busy) Dock();
        if (sending && now > busy) Sent();
    }
    void Move(Hull h)
    {
        if (h != active || now < h.until) return;
        if (h.at == Stage.Climb)
        {
            if (Fault("explodes")) { hulls.Remove(h); return; }
            armed = false;
            h.at = Stage.Orbit;
            if (Fault("target gone")) hulls.RemoveAll(x => x.site == "");
        }
        else if (h.at == Stage.Home)
        {
            armed = false;
            h.at = Stage.Ready;
            h.site = Free(Bot.Starbase) ? Bot.Starbase : Free(Second) ? Second : Ground;
            h.at = Stage.Done;
            if (h.site == Ground) grounded++;
            landed = real;
        }
    }
    void Dock()
    {
        docking = false;
        if (Fault("docking fails")) return;
        active.mate = Get(bot.StepOf(bot.Now).target);
        active.at = Stage.Meet;
    }
    void Sent()
    {
        sending = false;
        rails = real + 4;       // KSP needs a moment to slow down from 100x
        active.given = Math.Min(active.mate.room, load);
        active.mate.room -= active.given;
        if (active.given <= 0) active.given = .01;
    }
}

static class BotTest
{
    static int bad;

    static void Say(string name, bool ok, string more)
    {
        if (!ok) bad++;
        Console.WriteLine((ok ? "ok    " : "WRONG ") + name + (more == "" ? "" : ": " + more));
    }
    /// Runs until the bot stops, or for too long.
    static World Run(World w, double handsAt = -1)
    {
        w.bot.Start();
        for (int i = 0; i < 400000 && w.bot.on; i++)
        {
            w.Pass();
            Act a = w.bot.Next(w.Look(handsAt > 0 && w.real > handsAt));
            w.Do(a);
        }
        return w;
    }
    static World Fill(int seed, Sites sites, double room, params string[] faults)
    {
        var w = new World(seed) { bot = new Bot() };
        Hull h = w.Add("Ship", room);
        w.faults.AddRange(faults);
        w.bot.steps.Add(new Step { kind = Kind.Fill, sites = sites, craft = "Tanker", targetName = "Ship", target = h.key });
        return w;
    }
    static double Room(World w) { return w.hulls.Find(h => h.craft == "Ship").room; }

    static void Whole()
    {
        foreach (Sites p in new[] { Sites.Starbase, Sites.Johnson, Sites.Turns })
            for (int seed = 0; seed < 50; seed++)
            {
                World w = Run(Fill(seed, p, 1000));
                bool ok = w.bot.Finished && Room(w) <= Bot.Enough && w.launches == 9 && w.mostUp == (p == Sites.Turns ? 2 : 1)
                    && w.grounded == 0 && w.seen >= Bot.Look - 1;
                if (!ok || seed == 0) Say("fill 1,000 t, " + p, ok,
                    w.launches + " tankers, " + w.mostUp + " in the air at once, " + w.grounded + " on the ground, "
                    + w.cleared + " times made room first, room left " + Room(w) + " " + w.bot.why);
            }
        World one = Run(Fill(1, Sites.Turns, 90));
        Say("one tanker is enough", one.bot.Finished && one.launches == 1, one.launches + " launched");
        World full = Run(Fill(1, Sites.Turns, 2));
        Say("already full", full.bot.Finished && full.launches == 0, "");
        World many = Run(Fill(1, Sites.Turns, 1e6));
        Say("stops at 60 launches", many.launches == 60 && many.bot.why.Contains("60"), many.bot.why);
    }
    static void Three()
    {
        var w = new World(3) { bot = new Bot() };
        w.bot.steps.Add(new Step { kind = Kind.First, sites = Sites.Starbase, craft = "Ship", targetName = "Ship" });
        w.bot.steps.Add(new Step { kind = Kind.Fill, sites = Sites.Turns, craft = "Tanker", targetName = "Ship", after = 0 });
        w.bot.steps.Add(new Step { kind = Kind.Visit, sites = Sites.Starbase, craft = "Crew", targetName = "Ship", after = 0 });
        Run(w);
        Hull crew = w.hulls.Find(h => h.craft == "Crew");
        Say("launch a ship, fill it, dock the crew",
            w.bot.Finished && w.launches == 11 && Room(w) <= 5 && crew != null && crew.mate != null, w.launches + " launches " + w.bot.why);
    }
    static void Faults()
    {
        foreach (string f in new[] { "undock fails", "home fails", "docking fails" })
        {
            World w = Run(Fill(5, Sites.Turns, 400, f));
            Say("once: " + f, w.bot.Finished && Room(w) <= 5, "tried again and finished");
            World t = Run(Fill(5, Sites.Turns, 400, f, f, f));
            Say("always: " + f, !t.bot.Finished && t.bot.why != "", t.bot.why);
        }
        foreach (string f in new[] { "no rocket", "explodes", "target gone" })
        {
            World w = Run(Fill(5, Sites.Starbase, 400, f));
            Say(f, !w.bot.Finished && w.bot.why != "" && w.launches == 1, w.bot.why);
        }
        World z = Fill(5, Sites.Starbase, 400);
        for (int i = 0; i < 99; i++) z.faults.Add("no window");
        Run(z);
        Say("no window", z.launches == 1 && z.bot.why.Contains("window"), z.bot.why);
        World p = Fill(5, Sites.Starbase, 400);
        p.hulls.Add(new Hull { key = 7, craft = "Wreck", site = Bot.Starbase, at = Stage.Done, foreign = true });
        Run(p);
        World v = Run(Fill(5, Sites.Starbase, 400, "lost at undocking"));
        Say("the other ship vanishes at undocking", v.launches == 1 && v.bot.why.Contains("autosave"), v.bot.why);
        World both = Fill(5, Sites.Johnson, 400);
        both.hulls.Add(new Hull { key = 7, craft = "Booster", site = Bot.Starbase, at = Stage.Done, foreign = true });
        both.hulls.Add(new Hull { key = 8, craft = "Crew", site = "Starbase2", at = Stage.Done, crew = true });
        Run(both);
        Say("both towers taken by others' ships", both.recovered == 0 && both.grounded == 0 && both.hulls.Exists(h => h.key == 7)
            && both.hulls.Exists(h => h.key == 8) && both.bot.why.Contains("towers"), both.bot.why);
        Say("something on the pad", p.launches == 0 && p.hulls.Exists(h => h.key == 7), p.bot.why);
    }
    static void Hands()
    {
        int finished = 0, n = 0;
        for (double at = 20; at < 900; at += 7)
        {
            World w = Run(Fill(9, Sites.Turns, 400), at);
            n++;
            if (w.bot.Finished || !w.bot.why.StartsWith("You took over", StringComparison.Ordinal))
            {
                Say("take-over at " + at + " s", w.bot.Finished, w.bot.why);
                continue;
            }
            Run(w);      // the player lets go and presses Carry on
            if (w.bot.Finished && Room(w) <= 5) finished++;
            else Say("carry on after a take-over at " + at + " s", false, w.bot.why);
        }
        Say("take-over at any moment, then carry on", finished > 50, finished + " of " + n + " take-overs paused it and were finished afterwards");
    }
    static void Lapses()
    {
        bool ok = Lapse.Burns(Stage.Climb, true, true, 100, false, 4) == 1 && Lapse.Burns(Stage.Climb, true, true, 9000, false, 3) == 3
            && Lapse.Burns(Stage.Climb, false, false, 1e5, false, 4) == 1 && Lapse.Burns(Stage.Home, true, false, 30000, false, 2) == 2
            && Lapse.Burns(Stage.Home, true, true, 4000, false, 4) == 1 && Lapse.Burns(Stage.Meet, false, true, 1e5, true, 4) == 1;
        Say("time lapse: normal speed at lift-off, landing, docking and in coasts", ok, "");
    }
    static string File(params string[] parts) { return "\tpart = " + string.Join("_4294600000\n\tpart = ", parts) + "_4294600000\n"; }
    static void Sorts()
    {
        const string Socket = "StarshipRefuel.portDrogue", Probe = "StarshipRefuel.portProbe", Big = "StarshipRefuel.portProbeBig";
        bool ok = true;
        foreach (string v in new[] { "3", "4" })
        {
            string moon = v == "3" ? "StarshipMoon" : "StarshipV4", depot = v == "3" ? "StarshipRefuel" : "StarshipV4", ship = "StarshipV" + v + ".shipEngine";
            ok &= Rocket.Of(File(ship, Probe)) == Sort.Tanker && Rocket.Of(File(ship, Socket)) == Sort.Starship && Rocket.Of(File(ship)) == Sort.Other;
            ok &= Rocket.Of(File(moon + ".landerEngine", Socket)) == Sort.Lander && Rocket.Of(File(depot + ".depotEngine", Socket, Big)) == Sort.Depot;
        }
        ok &= Rocket.First(Sort.Depot, true) && !Rocket.First(Sort.Depot, false) && !Rocket.First(Sort.Lander, false) && Rocket.First(Sort.Starship, false);
        ok &= !Rocket.First(Sort.Tanker, true) && Rocket.Crewed(File("StarshipV3.shipEngine", Socket, "StarshipCrew.portCrew"));
        Say("knows tankers, Starships, landers and depots, V3 and V4; no lander or depot without an autopilot for it", ok, "");

        var b = new Bot();
        b.steps.Add(new Step { kind = Kind.First });
        b.steps.Add(new Step { kind = Kind.Fill, after = 0 });
        Flight first = new Flight { step = 0 }, tanker = new Flight { step = 1 }, crew = new Flight { step = 2 };
        bool alone = !b.Empty(first, Sort.Lander) && b.Empty(tanker, Sort.Tanker);
        b.steps.Add(new Step { kind = Kind.Visit, after = 0 });
        Say("a lander flies empty only when a crewed ship follows",
            alone && b.Empty(first, Sort.Lander) && !b.Empty(first, Sort.Starship) && !b.Empty(crew, Sort.Starship), "");
    }
    static int Main(string[] a)
    {
        Whole();
        Three();
        Faults();
        Hands();
        Lapses();
        Sorts();
        Console.WriteLine(bad == 0 ? "ALL AS EXPECTED" : bad + " NOT AS EXPECTED");
        return bad == 0 ? 0 : 1;
    }
}
