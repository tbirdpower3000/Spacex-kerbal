// Tests of Helm.cs, with a second copy of it in another DLL as in the game.   sh check.sh
using System;
using StarshipHelm;
static class Check
{
    static int bad, all;
    static double clock;
    static void Is(string what, bool ok)
    {
        all++;
        if (!ok) { bad++; Console.WriteLine("WRONG: " + what); }
    }
    static void Sharing()
    {
        Guid ship = Guid.NewGuid(), ship2 = Guid.NewGuid();
        string log = "";
        Is("nobody at first", Helm.Who(ship) == null);
        Is("the other plugin takes it", Other.Take("Docking", ship, false, false, false) == null);
        Notice n = Helm.Who(ship);
        Is("seen from here", n != null && n.name == "Docking" && n.burn && n.next == 1000 && n.stop != null);
        Is("not on another ship", Helm.Who(ship2) == null);
        var mine = new Notice { name = "Moon trip", ship = ship, doing = "Waiting", stop = why => { log += why; Helm.Leave("Moon trip"); } };
        Is("taken over", Helm.Take(mine) == null && Helm.Has("Moon trip", ship) && !Helm.Has("Docking", ship));
        Is("the old one let go first, once", Other.log == "Docking<Moon trip has taken over.");
        Is("taking it again stops nobody", Helm.Take(mine) == null && log == "");
        Is("taken back", Other.Take("Moon landing", ship, true, false, false) == null && log == "Moon landing has taken over.");
        Is("a firm one keeps it", Helm.Take(mine) != null && Helm.Has("Moon landing", ship));
        mine.force = true;
        Is("an abort gets it anyway", Helm.Take(mine) == null && Helm.Has("Moon trip", ship));
        clock += 1.5;
        Is("still there after 1.5 s", Helm.Has("Moon trip", ship));
        clock += 1;
        Is("gone when nobody renews it", Helm.Who(ship) == null);
        Helm.Leave("Moon trip");
        Other.Take("Docking", ship, false, false, true);
        string told = "";
        Helm.Log = s => told = s;
        Is("one that breaks is gone all the same", Helm.Take(mine) == null && Helm.Has("Moon trip", ship));
        Is("and it is written down", told.StartsWith("Docking broke"));
    }
    static void Lines()
    {
        var n = new Notice { name = "Moon trip", doing = "Waiting for the burn to the Mun", next = 720, burn = true };
        Is("the owner's line: " + Helm.Line(n, 0), Helm.Line(n, 0) == "Moon trip: waiting to burn, 12 min left");
        n.burn = false; n.doing = "On the way to the Mun"; n.next = 9000;
        Is("coasting: " + Helm.Line(n, 0), Helm.Line(n, 0) == "Moon trip: on the way to the Mun, next step in 2 h"
            || Helm.Line(n, 0) == "Moon trip: on the way to the Mun, next step in 3 h");
        n.next = -1;
        Is("busy: " + Helm.Line(n, 0), Helm.Line(n, 0) == "Moon trip: on the way to the Mun");
    }
    static void Waiting()
    {
        var w = new Waits();
        Is("switch off: nothing by itself", !w.Go(0, 1000, 0, 0, false));
        Is("but the button is there", w.Offer(0, 1000, 0));
        w.Press();
        Is("and starts it", w.Go(0, 1000, 1, 0, false));
        Is("not twice", !w.Go(1, 1000, 1.1, 0, false));
        Is("no button while time runs fast", !w.Offer(500, 1000, 4) && !w.Go(500, 1000, 5, 4, false));
        Is("the short hop after turning is skipped too", w.Go(1000, 1105, 6, 0, false));
        w.Burning();
        Is("until the engines run", !w.Go(1200, 9000, 20, 0, false));
        w.Clear();
        Is("switch on: by itself", w.Go(0, 1000, 30, 0, true));
        Is("KSP wouldn't: not again at once", !w.Go(1, 1000, 32, 0, true));
        Is("but after five seconds", w.Go(6, 1000, 36, 0, true));
        Is("running", !w.Go(200, 1000, 31, 5, true));
        Is("stopped by the player: left alone", !w.Go(300, 1000, 33, 0, true) && !w.Go(310, 1000, 40, 0, true));
        Is("with the button still there", w.Offer(310, 1000, 0));
        w.Press();
        Is("which goes on", w.Go(320, 1000, 45, 0, true));
        w.Go(400, 1000, 46, 5, true);
        w.Go(410, 1000, 60, 0, true);
        Is("stopped again: the button's job is over", !w.pressed);
        Is("the next wait is skipped by the switch", w.Go(1100, 5000, 70, 0, true));
        Is("too short to skip", !w.Go(0, 14, 80, 0, true) && !w.Offer(0, 14, 0));
    }
    static void Saying()
    {
        Other.Say("Docking", 10, "a");
        Helm.Say("Moon trip", 20, "b");
        Helm.Say("Moon trip", 21, "b");
        Helm.Say("Moon trip", 400, "c");
        var l = Helm.Lines();
        Is("lines of both plugins, no repeats", l.Count == 3 && l[0].name == "Docking" && l[0].text == "a" && l[2].time == 400);
        Helm.Say("Moon trip", 100, "loaded an older save");
        l = Helm.Lines();
        Is("the future is forgotten", l.Count == 3 && l[2].time == 100);
        for (int i = 0; i < 500; i++)
            Helm.Say("Moon trip", 200 + i, "line " + i);
        Is("only the newest are kept", Helm.Lines().Count == 200 && Helm.Lines()[199].text == "line 499");
    }
    static int Main()
    {
        Helm.Clock = () => clock;
        Other.Clock(() => clock);
        Sharing(); Lines(); Saying(); Waiting();
        Console.WriteLine((all - bad) + " of " + all + " checks right");
        return bad == 0 ? 0 : 1;
    }
}
