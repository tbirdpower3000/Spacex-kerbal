// Draws the mission window to a page, to look at it without KSP:  sh check.sh <page.html>
using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using StarshipMissions;

class Page : IPen
{
    public readonly StringBuilder b = new StringBuilder();

    static string C(Ink c)
    {
        return string.Format(CultureInfo.InvariantCulture, "rgba({0:F0},{1:F0},{2:F0},{3:F2})", c.r * 255, c.g * 255, c.b * 255, c.a);
    }
    static string At(double x, double y, double w, double h)
    {
        return string.Format(CultureInfo.InvariantCulture, "position:absolute;left:{0}px;top:{1}px;width:{2}px;height:{3}px;", x, y, w, h);
    }
    public void Box(double x, double y, double w, double h, double round, Ink c)
    {
        b.Append("<div style='" + At(x, y, w, h) + "border-radius:" + round + "px;background:" + C(c) + "'></div>");
    }
    public void Text(double x, double y, double w, double h, string s, int size, bool bold, int al, Ink c)
    {
        string side = al < 0 ? "flex-start" : al > 0 ? "flex-end" : "center", top = h > 30 ? "flex-start" : "center";
        b.Append("<div style='" + At(x, y, w, h) + "font:" + (bold ? "bold " : "") + size + "px Arial,Liberation Sans;line-height:1.15;color:" + C(c));
        b.Append(";display:flex;align-items:" + top + ";justify-content:" + side + ";overflow:hidden'><span>" + WebUtility.HtmlEncode(s) + "</span></div>");
    }
    public bool Click(double x, double y, double w, double h) { return false; }
}

static class Preview
{
    static Panel New()
    {
        var p = new Panel();
        p.goals.Add(new Goal { name = "Starship V3 Refuelable", key = 1, room = 1150 });
        p.firsts.Add("Starship V3 Refuelable");
        p.firsts.Add("Starship V4 Moon Lander Earth");
        p.tankers.Add("Starship V3 Tanker");
        p.lasts.Add("Starship V3 Crewed Refuelable");
        return p;
    }
    static Panel Lander()
    {
        Panel p = New();
        p.goal = 2;
        p.last = 1;
        p.tankers[0] = "Starship V4 Tanker Earth";
        p.lasts[0] = "Starship V3 Crewed Refuelable Earth";
        return p;
    }
    static Panel Running(string say, string why)
    {
        Panel p = New();
        p.goal = 1;
        p.last = 1;
        Bot b = p.bot;
        b.steps.AddRange(p.Plan());
        b.steps[0].done = true;
        b.steps[1].flown = 5;
        b.flights.Add(new Flight { step = 1, craft = "Starship V3 Tanker", site = Bot.Johnson, stage = Stage.Pump });
        b.busy = 0;
        b.on = why == "";
        b.say = say;
        b.why = why;
        b.expect = 112;
        b.delivered = 448;
        p.room = 702;
        return p;
    }
    static void Main(string[] a)
    {
        var page = new Page();
        Panel[] all = { New(), Lander(), Running("Refueling, 64 t so far", ""),
            Running("Home. The next ship goes on in 12 s", ""), Running("Making room at the towers first", ""),
            Running("", "You took over. The ship is yours; press Carry on when the bot may go on.") };
        for (int i = 0; i < all.Length; i++)
        {
            page.b.Append("<div style='position:absolute;top:20px;left:" + (20 + 365 * i) + "px'>");
            all[i].Draw(new Page());      // the first drawing finds the height
            all[i].Draw(page);
            page.b.Append("</div>");
        }
        File.WriteAllText(a[0], "<meta charset=utf-8><body style='margin:0;background:#4a5a6a'>" + page.b + "</body>");
    }
}
