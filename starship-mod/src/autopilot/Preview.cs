// Draws the HUD to SVG files, to look at it without KSP: mcs -out:p.exe Panel.cs Story.cs Preview.cs && mono p.exe <folder>
using System;
using System.Text;
using System.IO;
using StarshipAutopilot;
class Svg : IPen
{
    public StringBuilder b = new StringBuilder();
    static string C(Ink c)
    {
        return string.Format("rgba({0:F0},{1:F0},{2:F0},{3:F2})", c.r * 255, c.g * 255, c.b * 255, c.a);
    }
    public void Box(double x, double y, double w, double h, double round, Ink c)
    {
        if (w <= 0 || h <= 0)
            return;
        b.AppendFormat(
            "<div " + "style='position:absolute;left:{0:F1}px;top:{1:F1}px;width:{2:F1}px;height:{3:F1}px;border-radius:{4}px;" +
                "background:{5}'></div>",
            x, y, w, h, round, C(c));
    }
    public void Ring(double x, double y, double r, double t, Ink c)
    {
        b.AppendFormat(
            "<div " + "style='position:absolute;box-sizing:border-box;left:{0}px;top:{1}px;width:{2}px;height:{2}px;border-" +
                "radius:50%;border:{3}px solid {4}'></div>",
            x - r, y - r, 2 * r, t, C(c));
    }
    public void Text(double x, double y, double w, double h, string s, int size, bool bold, int al, Ink c)
    {
        b.AppendFormat(
            "<div style='position:absolute;left:{0}px;top:{1}px;width:{2}px;height:{3}px;font:{4} {5}px Arial,Liberation " +
                "Sans;line-height:1.15;color:{6};display:flex;align-items:{8};justify-content:{7};overflow:hidden'><span>{9}</" +
                "span></div>",
            x, y, w, h, bold ? "bold" : "normal", size, C(c),
            al < 0   ? "flex-start"
            : al > 0 ? "flex-end"
                     : "center",
            h > 30 ? "flex-start" : "center", s.Replace("\n", "<br>"));
    }
    public bool Click(double x, double y, double w, double h)
    {
        return false;
    }
}
static class P
{
    static void Main(string[] a)
    {
        Panel q = Climb();
        Booster(q);
        Flop(q);
        Raise(q);
        Orbit(q);
        Home(q);
        Missed(q);
        Tower(q);
        Waiting(q);
        File.WriteAllText(a[0], "<body style='margin:0;background:#567'>" + s.b + "</body>");
    }
    static readonly Svg s = new Svg();
    static int n;
    static double tall = 40;
    static readonly Action no = () =>
    {};
    static void put(Panel p)
    {
        s.b.Append("<div style='position:absolute;left:20px;top:" + (tall + n++ * 270) + "px'>");
        p.Draw(s);
        s.b.Append("</div>");
    }
    static Panel Climb()
    {
        var q = new Panel { ears = true, sounds = true, voice = false, clock = "T+01:09",
                            wind = "Mach 3.67, air pushes 11.2 kPa, dial 135 m/s",
                            phase = "Climbing",
                            big = "Separate in 6 s",
                            small = "Super Heavy needs 419 t to get home. Press Space when the count reaches zero.",
                            foot = "You fly Starship. Super Heavy flies itself to the tower after separation.",
                            aim = true,
                            dx = .3,
                            dy = -.2,
                            off = 9,
                            want = 1,
                            have = 1 };
        q.boost = new Side { name = "SUPER HEAVY",
                             big = true,
                             there = true,
                             auto = true,
                             speed = 1104,
                             height = 30100,
                             fuel = 452,
                             full = 1500,
                             need = 419,
                             inner = 1,
                             outer = 1,
                             rim = 1,
                             status = "Will return to the Starbase tower",
                             path = "Mass 2,102 t, path +33.0°, hdg 92°",
                             air = "Drag 1.8 MN, expected 1.8 (+3 %)" };
        q.ship = new Side { name = "STARSHIP", there = true, here = true, speed = 1104,
                            height = 30100,    fuel = 450,   full = 450,  status = "You're flying" };
        q.ship.path = "Mass 650 t, path +33.0°, hdg 92°";
        put(q);
        return q;
    }
    static void Booster(Panel q)
    {
        q.boost.speed = 214;
        q.boost.fuel = 61;
        q.boost.height = 640;
        q.boost.need = -1;
        q.boost.auto = false;
        q.boost.here = true;
        q.boost.status = "You're flying";
        q.boost.rim = 0;
        q.boost.outer = 1;
        q.ship.here = false;
        q.ship.status = "Waits at separation until you come back";
        q.clock = "T+05:12";
        q.phase = "Landing burn";
        q.big = "Follow the dot down to the arms";
        q.small = "Off centre 12 m, drifting 1.5 m/s. 312 m above the arms.";
        q.off = 1;
        q.dx = .05;
        q.dy = 0;
        q.want = .62;
        q.have = .6;
        q.foot = "KSP flies one ship at a time. Go back to Starship and it carries on from the moment of separation.";
        foreach (var k in new[] { "33", "13", "3", "Off" })
            q.keys.Add(new Press(k, no, k == "13"));
        q.keys.Add(new Press("Back to ship", no));
        q.boost.path = "Mass 290 t, path -86.0°";
        q.boost.air = "Drag 2.2 MN, expected 2.4 (-6 %)";
        q.plan = "";
        put(q);
    }
    static void Flop(Panel q)
    {
        q.keys.Clear();
        q.ship.here = true;
        q.ship.status = "You're flying";
        q.ship.speed = 92;
        q.ship.height = 2310;
        q.ship.fuel = 61;
        q.ship.inner = 0;
        q.boost.there = false;
        q.boost.here = false;
        q.boost.auto = true;
        q.boost.status = "Caught by the tower";
        q.alert = true;
        q.clock = "T+18:40";
        q.phase = "Belly flop";
        q.big = "FLIP NOW: nose up, 3 engines, 80%";
        q.small = "Swing the nose onto the dot and light the 3 centre engines.";
        q.off = 88;
        q.dx = 0;
        q.dy = 1.4;
        q.want = .8;
        q.have = 0;
        q.foot = "You have full control. Turn Starship's autopilot on at any time, and touch any flight key to take over again.";
        foreach (var k in new[] { "6", "3", "Off" })
            q.keys.Add(new Press(k, no, k == "Off"));
        q.ship.path = "Mass 250 t, path -89.0°, hdg 91°";
        q.ship.air = "Drag 2.4 MN, expected 1.8 (+33 %)";
        q.ship.airOff = true;
        q.plan = "";
        put(q);
        q.mini = true;
        put(q);
        q.mini = false;
    }
    static void Raise(Panel q)
    {
        q.keys.Clear();
        q.alert = false;
        q.ship.speed = 5210;
        q.ship.against = "orbit";
        q.ship.height = 148000;
        q.ship.fuel = 391;
        q.ship.path = "Mass 511 t, path +2.0°, hdg 94°";
        q.ship.air = "";
        q.ship.auto = true;
        q.ship.status = "Autopilot is flying";
        q.ship.inner = q.ship.outer = 1;
        q.off = 1;
        q.dy = 0;
        q.want = q.have = 1;
        q.clock = "T+05:58";
        q.phase = "Into orbit";
        q.big = "Burning for orbit";
        q.small = "Nose 12° up, heading 90°. Low point -310 km, high point 164 km.";
        q.plan = "Lower orbit, to keep the landing fuel: 30 t left in orbit at 161 km.";
        q.planBad = true;
        q.foot = "Touch any flight or throttle key and Starship is yours again.";
        put(q);
        q.plan = "";
        q.planBad = q.ship.auto = false;
        q.ship.inner = q.ship.outer = 0;
        q.have = 0;
        q.ship.status = "You're flying";
    }
    static void Orbit(Panel q)
    {
        q.ship.path = "Mass 583 t, path 0.0°, hdg 95°";
        q.keys.Clear();
        q.alert = false;
        q.ship.speed = 2043;
        q.ship.height = 101000;
        q.ship.fuel = 402;
        q.ship.need = 63;
        q.aim = false;
        q.want = -1;
        q.clock = "T+1:12:40";
        q.phase = "In orbit";
        q.big = "Too heavy to land";
        q.small = "You have 402 t of fuel. It can land with 221 t, so the rest has to go before you fly home.";
        q.foot = "You fly Starship. The dot shows where to point; its Autopilot switch is there if you want it.";
        q.keys.Add(new Press("Dump 181 t", no, false, true));
        foreach (var k in new[] { "6", "3", "Off" })
            q.keys.Add(new Press(k, no, k == "Off"));
        q.keys.Add(new Press("Dock with Depot", no, false, true));
        put(q);
        q.keys[0] = new Press("Sure? Press again", no, false, true);
        put(q);
        q.ship.fuel = 319;
        q.ship.path = "Mass 500 t, path 0.0°, hdg 95°";
        q.phase = "Dumping fuel";
        q.big = "Dumping fuel: 98 t to go";
        q.small = "It stops by itself at the most Starship can land with. Stop dumping keeps the rest.";
        q.foot = "You fly Starship. The dot shows where to point; its Autopilot switch is there if you want it.";
        q.keys[0] = new Press("Stop dumping", no, true);
        put(q);
        q.ship.fuel = 148;
        q.ship.path = "Mass 338 t, path 0.0°, hdg 95°";
        q.keys.Clear();
        q.ship.auto = true;
        q.ship.status = "Autopilot is flying";
        q.wind = "No air to speak of here";
        q.phase = "Going home";
        q.big = "Brake in 23 min";
        q.small = "Starbase will pass 7.6 km to the side, close enough to steer to.";
        q.foot = "Landing beside the tower. Touch any flight or throttle key and Starship is yours again.";
        q.keys.Add(new Press("Skip to the burn", no, false, true));
        q.warp = true;
        q.foot = "Heading for the arms of the second tower. Touch any flight or throttle key and Starship is yours again. Time " +
                 "warp is yours for this wait.";
        put(q);
    }
    static void Home(Panel q)
    {
        q.ship.path = "Mass 330 t, path -3.0°, hdg 97°";
        q.ship.air = "Drag 0.9 MN, expected 0.9 (-2 %)";
        q.plan = "620 km to go, 12.4 km to the right. Aiming beside the tower first.";
        q.ship.airOff = false;
        q.keys.Clear();
        q.aim = true;
        q.off = 2;
        q.dy = .05;
        q.want = 0;
        q.ship.height = 34000;
        q.ship.speed = 1880;
        q.ship.fuel = 140;
        q.phase = "Coming home";
        q.big = "Steering to Starbase";
        q.small = "Heading for 120 m from the landing spot. Down in 4 min.";
        put(q);
    }
    /// The way down misses Starbase: back up to orbit, or a push. Figures from two test flights on Kerbin.
    static void Missed(Panel q)
    {
        q.keys.Clear();
        q.aim = true;
        q.off = 2;
        q.dy = .05;
        q.want = .5;
        q.have = .5;
        q.ship.path = "Mass 428 t, path -3.1°, hdg 90°";
        q.ship.air = "";
        q.plan = "";
        q.ship.against = "orbit";
        q.ship.height = 66000;
        q.ship.speed = 2380;
        q.ship.fuel = 248;
        q.ship.inner = q.ship.outer = 3;
        q.phase = "Going home";
        q.big = "Going back up to orbit";
        q.small = "This way down misses Starbase. It comes down on a later pass.";
        q.foot = "Heading for the arms of the second tower. Touch any flight or throttle key and Starship is yours again.";
        put(q);
        q.big = "Pushing the way down to Starbase";
        q.small = "It would have come down too far away.";
        put(q);
    }
    static void Tower(Panel q)
    {
        q.ship.path = "Mass 212 t, path -86.0°, hdg 271°";
        q.ship.air = "Drag 0.1 MN, expected 0.1 (+1 %)";
        q.ship.against = "air";
        q.speeds = 3;
        q.wind = "Mach 0.06, air pushes 0.2 kPa, dial 20 m/s";
        q.plan = "40 m to go. Aiming beside the tower first.";
        q.off = 1;
        q.want = .52;
        q.have = .52;
        q.ship.height = 160;
        q.ship.speed = 20;
        q.ship.fuel = 46;
        q.ship.inner = 1;
        q.phase = "Landing burn";
        q.big = "Down beside the tower";
        q.small = "70 m above the arms, 38 m off centre, falling 20 m/s, drifting 0 m/s.";
        q.foot = "Heading beside the second tower. Touch any flight or throttle key and Starship is yours again.";
        put(q);
    }
    static Row Line(string t, string who, string text, bool now = false)
    {
        return new Row { time = t, who = who, text = text, now = now };
    }
    /// The Moon trip has the ship: the panel says so, and the list is open. The lines are from one of our test flights to the Mun.
    static void Waiting(Panel q)
    {
        q.keys.Clear();
        q.ship = new Side { name = "STARSHIP", there = true, here = true, auto = true, against = "orbit", speed = 612, height = 268000, fuel = 412,
                            full = 1500, path = "Mass 590 t, path -61.0°, hdg 88°" };
        q.boost.status = "Caught by the tower";
        q.aim = false;
        q.want = -1;
        q.have = 0;
        q.speeds = 0;
        q.wind = "No air to speak of here";
        q.plan = "";
        q.clock = "T+13:59:00";
        q.phase = "Moon trip";
        q.big = "Waiting to burn, 4 min left";
        q.small = "272 m/s to brake into a low orbit around the Mun. It points the right way already.";
        q.brief = q.ship.status = "Moon trip: waiting to burn, 4 min left";
        q.foot = "Moon trip has the controls. Press Stop or Manual and the ship is yours.";
        q.keys.Add(new Press("Skip to the burn", no, false, true));
        q.keys.Add(new Press("Stop", no));
        var l = q.story.rows;
        l.Add(Line("T+1:34:22", "Moon trip", "Pointing the right way. The engines start in 4.2 h."));
        l.Add(Line("T+5:45:12", "Moon trip", "Worked the burn out again from where the ship really is: 858 m/s, the plan said 858 m/s."));
        l.Add(Line("T+5:45:57", "Moon trip", "Engines on. Looking at the path ahead every 2 s, so a weak engine corrects itself."));
        l.Add(Line("T+5:47:34", "Moon trip", "Engines off: on the path. 860 m/s burnt."));
        l.Add(Line("T+12:32:52", "Moon trip", "Course check: lowest point 18.8 km, wanted 20.0 km. Correcting it with 0.2 m/s."));
        l.Add(Line("T+12:33:24", "Moon trip", "Pointing the right way. The engines start in 2 min."));
        l.Add(Line("T+13:57:52", "Moon trip", "Course check: lowest point 20.0 km, wanted 20.0 km. Close enough, so no correction."));
        l.Add(Line("T+13:58:22", "Moon trip", "Turning 47 degrees for a burn of 272 m/s."));
        l.Add(Line("T+13:58:46", "Moon trip", "Pointing the right way. The engines start in 4 min."));
        l.Add(Line("Now", "Moon trip", "Waiting to burn, 4 min left", true));
        q.story.open = true;
        tall += 200;
        put(q);
        q.mini = true;
        q.story.open = false;
        tall += 10;
        put(q);
    }
}
