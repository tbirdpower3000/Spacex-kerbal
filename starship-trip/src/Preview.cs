// Draws what the panel says to a page, to look at it without KSP. The numbers come from the real sums: a Mun trip, and a whole
// simulated flight home from the real Moon (TripSim.cs).
//   sh sim.sh preview.exe Preview && mono preview.exe page.html
using System;
using System.IO;
using System.Net;
using System.Text;
using StarshipRefuel;

namespace StarshipTrip
{
    static class Preview
    {
        static readonly StringBuilder page = new StringBuilder();

        /// The screen's stand-in: every box and text becomes a piece of a web page.
        class Sheet : IPaper
        {
            static string Css(Ink c)
            {
                return "rgb(" + (int)Math.Round(c.r * 255) + "," + (int)Math.Round(c.g * 255) + "," + (int)Math.Round(c.b * 255) + ")";
            }

            static string At(double x, double y, double w, double h)
            {
                return string.Format(System.Globalization.CultureInfo.InvariantCulture, "left:{0}px;top:{1}px;width:{2}px;height:{3}px;", x, y, w, h);
            }

            public void Box(double x, double y, double w, double h, double round, Ink c)
            {
                page.Append("<i style='" + At(x, y, w, h) + "border-radius:" + Words.Num(round, "F1") + "px;background:" + Css(c) + "'></i>");
            }

            public void Text(double x, double y, double w, double h, string s, int size, bool bold, int side, Ink c)
            {
                string way = side < 0 ? "left" : side > 0 ? "right" : "center", line = h > 30 ? "1.2" : Words.Num(h, "F0") + "px;white-space:nowrap";
                page.Append("<i style='" + At(x, y, w, h) + "font-size:" + size + "px;font-weight:" + (bold ? "bold" : "normal") + ";text-align:" + way
                    + ";line-height:" + line + ";color:" + Css(c) + "'>" + WebUtility.HtmlEncode(s) + "</i>");
            }

            public bool Click(double x, double y, double w, double h)
            {
                return false;
            }
        }

        static void Panel(Board b)
        {
            page.Append("<div style='height:" + Words.Num(b.H, "F0") + "px'>");
            b.Draw(new Sheet());
            page.Append("</div>");
        }

        static Board New(string planet, string moon, bool home)
        {
            Board b = new Board { skip = true, air = true, turnAir = () => { } };
            b.Ends(planet, moon, home);
            return b;
        }

        static World Kerbin()
        {
            const double Far = 1.2e7, Pull = 3.5316e12;
            Moon m = new Moon { mu = 6.5138398e10, radius = 2e5, edge = 2429559.1, low = 2e4 };
            m.r0 = new V3(Far, 0, 0);
            m.v0 = new V3(0, Math.Sqrt(Pull / Far), 0);
            return new World { mu = Pull, radius = 6e5, park = 101500, floor = 75000, tilt = .096, moon = m };
        }

        const double Lands = 225; // t of fuel Fly home took at most on the first flyby in KSP; in the game it is read from the autopilot
        static double full; // t left after the flyby in the picture

        /// A Mun trip: the offer and the plan.
        static void Out(bool past)
        {
            World w = Kerbin();
            w.Use(new Belly(Skies.Of(w.mu, w.radius), 1), 0);
            double r = w.radius + 101500, mass = 626, fuel = 450, exhaust = 3364;
            State s = new State { t = 1000, r = new V3(r, 0, 0), v = new V3(0, .995, .09).Unit * Conic.Round(w.mu, r) };
            Route route = new Route(w, new Reading { s = s, mass = mass, fuel = fuel, thrust = 8790, exhaust = exhaust }, past);
            while (!route.done)
                route.Work();
            Board b = New("Kerbin", "the Mun", false);
            b.past = past;
            b.turnPast = () => { };
            b.Planned(route.best, s.t, mass, fuel, exhaust);
            full = b.left;
            if (past)
                b.Full(Words.Ahead(full - Lands));
            b.Key("Go", true, null);
            b.Key("Plan again", false, null);
            Panel(b);
        }

        // ---- coming home from the real Moon, from a whole simulated flight
        static int seen;

        static Board Home()
        {
            return New("Earth", "the Moon", true);
        }

        /// On the long way round before the fourth dip, and then deep in it.
        static bool Fourth(Down d, State s)
        {
            if (d == null || d.Count != 3)
                return false;
            return seen == 1 ? d.Phase == StarshipAutopilot.Dip.Out && s.r.Mag > 1e7 : seen == 2 && d.inAir && d.next - s.t < 200;
        }

        static void Watch(Guide g, State s, double fuel)
        {
            const double Dry = 135, Exhaust = 3579;
            if (!g.home)
                return;
            Board b = Home();
            b.turnAir = null;
            Down d = g.down;
            if (seen == 0 && g.stage == Stage.Wait)
            {
                b.turnAir = () => { };
                b.Planned(g.plan, s.t, Dry + fuel, fuel, Exhaust);
                b.Key("Go", true, null);
                b.Key("Plan again", false, null);
            }
            else if (Fourth(d, s))
            {
                d.hot = .69; // KSP's own heat sums for this depth (starship-mod/src/heatcheck.py), because the test flight doesn't heat parts
                b.title = Words.Title(g, "Earth");
                b.Flying(g, s, 2070);
                b.Key("Stop", false, null);
            }
            else if (seen == 3 && g.stage == Stage.There)
            {
                b.turnAir = () => { };
                b.Said(string.Format("In orbit round Earth, {0:F0} by {1:F0} km, with {2:F0} t of fuel left. Fly home can take it from here.",
                    d.low / 1000, d.high / 1000, fuel), true, false);
                b.Key("Fly home", true, null);
                b.Key("Plan the trip", false, null);
            }
            else
                return;
            seen++;
            Panel(b);
        }

        /// Home from the flyby with more fuel than it can land with.
        static void Full()
        {
            Board b = New("Kerbin", "the Mun", true);
            b.turnAir = () => { };
            b.Said(string.Format("In orbit round Kerbin, 80 by 96 km, with {0:F0} t of fuel left.", full), true, false);
            b.note += " " + Words.Burn(full - Lands);
            b.Key("Plan the trip", false, null);
            Panel(b);
        }

        /// A Mun flyby: on the way out, near the Mun and on the way back.
        static void Pass(Guide g, State s, double fuel)
        {
            if (g.stage != Stage.Coast || g.swing && g.pass < s.t || (seen == 1) != s.atMoon || (seen == 2) != g.home || seen > 2)
                return;
            // the test flight jumps over the waits, so this looks a bit further along the same path
            double[] later = { .35 * (g.pass - s.t), g.pass - s.t - 600, .3 * (g.arrive - s.t) };
            s = s.After(g.w, later[seen++]);
            Board b = New("Kerbin", "the Mun", g.home);
            b.turnAir = null;
            b.title = Words.Title(g, g.home ? "Kerbin" : "the Mun");
            b.Flying(g, s);
            b.Key("Stop", false, null);
            Panel(b);
        }

        static void Main(string[] a)
        {
            bool past = a.Length > 1; // mono preview.exe page.html flyby
            Out(past);
            TripSim.Watch = past ? (Action<Guide, State, double>)Pass : Watch;
            TripSim.One(past ? "MunDipsPast" : "MoonDips", 4);
            if (past)
                Full();
            const string Css = "body{margin:0;background:#4c5b6b;display:flex;gap:22px;padding:20px;align-items:flex-start;font-family:Arial,Liberation Sans}"
                + "div{position:relative;width:310px}i{position:absolute;font-style:normal;overflow:hidden}";
            File.WriteAllText(a[0], "<meta charset=utf-8><style>" + Css + "</style>" + page);
        }
    }
}
