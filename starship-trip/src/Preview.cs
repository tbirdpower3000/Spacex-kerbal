// Draws what the panel says to a page, to look at it without KSP. The plan's numbers come from the real sums, a Mun trip.
//   R=../../starship-refuel/src; mcs -out:preview.exe $R/Dock.cs $R/Meet.cs Sky.cs Route.cs Guide.cs Words.cs Board.cs Preview.cs && mono preview.exe page.html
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

        static Board New()
        {
            Board b = new Board { skip = true };
            b.Ends("Kerbin", "the Mun", false);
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

        static void Main(string[] a)
        {
            World w = Kerbin();
            double r = w.radius + w.park, mass = 626, fuel = 450, exhaust = 3364;
            State s = new State { t = 1000, r = new V3(r, 0, 0), v = new V3(0, .995, .09).Unit * Conic.Round(w.mu, r) };
            Route route = new Route(w, new Reading { s = s, mass = mass, fuel = fuel, thrust = 8790, exhaust = exhaust });
            while (!route.done)
                route.Work();
            Plan p = route.best;
            Board b = New();
            b.title = "Fly to the Mun";
            b.note = "Flies into a low orbit of the Mun. Plan first, then decide.";
            b.Key("Plan the trip", true, null);
            Panel(b);
            b = New();
            b.Planned(p, s.t, mass, fuel, exhaust);
            b.Key("Go", true, null);
            b.Key("Plan again", false, null);
            Panel(b);
            Guide g = new Guide(w, false);
            State on = s.After(w, p.at - s.t).Push(p.change).After(w, 9000);
            g.Step(new Reading { s = on, nose = on.v.Unit, mass = 490, fuel = 314, thrust = 8790, exhaust = exhaust }, .02);
            on = on.After(w, .02);
            g.Step(new Reading { s = on, nose = on.v.Unit, mass = 490, fuel = 314, thrust = 8790, exhaust = exhaust }, .02);
            g.spent = p.burn;
            b = New();
            b.title = Words.Title(g.stage, false, false, "the Mun");
            b.Flying(g, on);
            b.Key("Stop", false, null);
            Panel(b);
            b = New();
            b.Said("You took over. The ship is yours.", false, true);
            b.along = Board.Along(w, on, false);
            b.Key("Carry on", true, null);
            Panel(b);
            const string Css = "body{margin:0;background:#4c5b6b;display:flex;gap:22px;padding:20px;align-items:flex-start;font-family:Arial,Liberation Sans}"
                + "div{position:relative;width:310px}i{position:absolute;font-style:normal;overflow:hidden}";
            File.WriteAllText(a[0], "<meta charset=utf-8><style>" + Css + "</style>" + page);
        }
    }
}
