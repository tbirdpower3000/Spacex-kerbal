// Draws what the panel says to a page, to look at it without KSP. The plan's numbers come from the real sums, a Mun trip.
//   R=../../starship-refuel/src; mcs -out:preview.exe $R/Dock.cs $R/Meet.cs Sky.cs Route.cs Guide.cs Words.cs Preview.cs && mono preview.exe page.html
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

        static void Panel(string title, string detail, params string[] keys)
        {
            page.Append("<div class=w><div class=t>Moon trip</div><b>" + WebUtility.HtmlEncode(title) + "</b><p>" + WebUtility.HtmlEncode(detail));
            page.Append("</p><label><i>&#10003;</i> Skip the waits with time warp</label>");
            foreach (string k in keys)
                page.Append("<div class=k>" + k + "</div>");
            page.Append("</div>");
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
            Panel("", Words.Help, "Plan: fly to the Mun");
            Panel("Trip to the Mun", Words.Offer(p, s.t, mass, fuel, exhaust, "the Mun", "Kerbin"), "Go", "Plan again");
            Guide g = new Guide(w, false);
            State on = s.After(w, p.at - s.t).Push(p.change).After(w, 9000);
            g.Step(new Reading { s = on, nose = on.v.Unit, mass = 490, fuel = 314, thrust = 8790, exhaust = exhaust }, .02);
            on = on.After(w, .02);
            g.Step(new Reading { s = on, nose = on.v.Unit, mass = 490, fuel = 314, thrust = 8790, exhaust = exhaust }, .02);
            g.spent = p.burn;
            Panel(Words.Title(g.stage, false, false, "the Mun"), Words.Detail(g, on.t), "Stop");
            const string Css = "body{margin:0;background:#1b2430;display:flex;gap:18px;padding:22px;align-items:flex-start;color:#e6e6e6}"
                + "body{font:15px Arial,Liberation Sans}.w{width:330px;box-sizing:border-box;background:#3a4047;border:2px solid #6b737c}"
                + ".w{border-radius:8px;padding:10px 12px}.t{text-align:center;color:#b6ff5a;margin-bottom:8px}p{margin:6px 0 10px;line-height:1.3}"
                + ".k{background:#565e67;border:1px solid #8a929b;border-radius:5px;text-align:center;padding:6px;margin-top:6px}"
                + "label{display:block;margin:8px 0}i{display:inline-block;width:16px;height:16px;border:1px solid #9aa;border-radius:3px}"
                + "i{text-align:center;font-style:normal;color:#b6ff5a;line-height:16px}";
            File.WriteAllText(a[0], "<meta charset=utf-8><style>" + Css + "</style>" + page);
        }
    }
}
