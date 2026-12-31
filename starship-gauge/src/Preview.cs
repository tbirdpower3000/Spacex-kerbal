// Draws the gauge to a page, to look at it without KSP:  sh check.sh <page.html>
using System;
using System.Globalization;
using System.IO;
using System.Text;
using StarshipGauge;

class Page : IPen
{
    public readonly StringBuilder b = new StringBuilder();

    static string C(Ink c)
    {
        return string.Format(CultureInfo.InvariantCulture, "rgba({0:F0},{1:F0},{2:F0},{3:F2})", c.r * 255, c.g * 255, c.b * 255, c.a);
    }

    public void Box(double x, double y, double w, double h, double round, Ink c)
    {
        b.AppendFormat(CultureInfo.InvariantCulture, "<div style='position:absolute;left:{0}px;top:{1}px;width:{2}px;height:{3}px;border-radius:{4}px;background:{5}'></div>", x, y, w, h, round, C(c));
    }

    public void Text(double x, double y, double w, double h, string s, int size, bool bold, int al, Ink c)
    {
        b.AppendFormat(CultureInfo.InvariantCulture, "<div style='position:absolute;left:{0}px;top:{1}px;width:{2}px;height:{3}px;font:{4} {5}px Arial,Liberation Sans;line-height:1.15;color:{6};display:flex;align-items:{8};justify-content:{7};overflow:hidden'><span>{9}</span></div>", x, y, w, h, bold ? "bold" : "normal", size, C(c), al < 0 ? "flex-start" : al > 0 ? "flex-end" : "center", h > 30 ? "flex-start" : "center", s);
    }

    public bool Click(double x, double y, double w, double h)
    {
        return false;
    }
}

static class Preview
{
    static void Main(string[] a)
    {
        var page = new Page();
        int n = 0;
        Body kerbin = new Body { name = "Kerbin", mu = 3.5316e12, radius = 6e5, air = 7e4 },
            mun = new Body { name = "the Mun", mu = 6.5138398e10, radius = 2e5, orbit = 1.2e7, soi = 2429559.1 };
        Action<Now, string, bool> put = (s, last, mini) =>
        {
            var c = new Card { rows = Trip.Ask(s), last = last, mini = mini };
            page.b.Append("<div style='position:absolute;left:" + (20 + 320 * (n % 3)) + "px;top:" + (n < 3 ? 20 : 310) + "px'>");
            c.Draw(page);
            page.b.Append("</div>");
            n++;
        };
        Func<double, double, double, double> keep = (dry, low, high) => 48;
        Func<Now> ship = () => new Now { mass = 330, fuel = 150, push = 5169, ve = 3450, flaps = true, here = kerbin, home = kerbin, low = 1e5, high = 1e5, height = 1e5, speed = 2246, reserve = keep, tank = 112 };
        Now q = ship();
        q.other = "Starship V3 Depot";
        q.plane = 20;
        q.reach = 90;
        put(q, "Last: before docking, 2 min ago", false);
        q = ship();
        q.mass = 235;
        q.fuel = 55;
        q.tank = 17;
        q.other = "Starship V3 Depot";
        q.reach = 260;
        put(q, "None yet on this flight", false);
        q = ship();
        q.here = mun;
        q.flaps = false;
        q.mass = 280;
        q.fuel = 104;
        q.low = q.high = q.height = 2e4;
        q.speed = 543;
        put(q, "Last: before landing, 40 min ago", false);
        put(ship(), "", true);
        File.WriteAllText(a[0], "<meta charset=utf-8><body style='margin:0;background:#4a5a6a'>" + page.b + "</body>");
    }
}
