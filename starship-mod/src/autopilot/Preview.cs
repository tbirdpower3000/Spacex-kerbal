// Draws the HUD to SVG files, to look at it without KSP: mcs -out:p.exe Panel.cs Preview.cs && mono p.exe <folder>
using System; using System.Text; using System.IO; using StarshipAutopilot;
class Svg : IPen {
    public StringBuilder b = new StringBuilder(); static string C(Ink c) { return string.Format("rgba({0:F0},{1:F0},{2:F0},{3:F2})", c.r * 255, c.g * 255, c.b * 255, c.a); }
    public void Box(double x, double y, double w, double h, double round, Ink c) { if (w <= 0 || h <= 0) return; b.AppendFormat("<div style='position:absolute;left:{0:F1}px;top:{1:F1}px;width:{2:F1}px;height:{3:F1}px;border-radius:{4}px;background:{5}'></div>", x, y, w, h, round, C(c)); }
    public void Ring(double x, double y, double r, double t, Ink c) { b.AppendFormat("<div style='position:absolute;box-sizing:border-box;left:{0}px;top:{1}px;width:{2}px;height:{2}px;border-radius:50%;border:{3}px solid {4}'></div>", x - r, y - r, 2 * r, t, C(c)); }
    public void Text(double x, double y, double w, double h, string s, int size, bool bold, int al, Ink c) { b.AppendFormat("<div style='position:absolute;left:{0}px;top:{1}px;width:{2}px;height:{3}px;font:{4} {5}px Arial,Liberation Sans;line-height:1.15;color:{6};display:flex;align-items:{8};justify-content:{7};overflow:hidden'><span>{9}</span></div>", x, y, w, h, bold ? "bold" : "normal", size, C(c), al < 0 ? "flex-start" : al > 0 ? "flex-end" : "center", h > 30 ? "flex-start" : "center", s.Replace("\n", "<br>")); }
    public bool Click(double x, double y, double w, double h) { return false; }
}
static class P {
    static void Main(string[] a) {
        var s = new Svg(); int n = 0; Action<Panel> put = p => { s.b.Append("<div style='position:absolute;left:20px;top:" + (20 + n++ * 190) + "px'>"); p.Draw(s); s.b.Append("</div>"); }; Action no = () => { };
        var q = new Panel { clock = "T+01:09", phase = "Climbing", big = "Separate in 6 s", small = "Super Heavy needs 419 t to get home. Press Space when the count reaches zero.", foot = "You fly Starship. Super Heavy flies itself to the tower after separation.", aim = true, dx = .3, dy = -.2, off = 9, want = 1, have = 1 };
        q.boost = new Side { name = "SUPER HEAVY", big = true, there = true, auto = true, speed = 1104, height = 30100, fuel = 452, full = 1500, need = 419, inner = 1, outer = 1, rim = 1, status = "Will return to the Starbase tower" }; q.ship = new Side { name = "STARSHIP", there = true, here = true, speed = 1104, height = 30100, fuel = 450, full = 450, status = "You're flying" }; put(q);
        q.boost.speed = 214; q.boost.fuel = 61; q.boost.height = 640; q.boost.need = -1; q.boost.auto = false; q.boost.here = true; q.boost.status = "You're flying"; q.boost.rim = 0; q.boost.outer = 1; q.ship.here = false; q.ship.status = "Waits at separation until you come back"; q.clock = "T+05:12"; q.phase = "Landing burn"; q.big = "Follow the dot down to the arms"; q.small = "Off centre 12 m, drifting 1.5 m/s. 312 m above the arms."; q.off = 1; q.dx = .05; q.dy = 0; q.want = .62; q.have = .6; q.foot = "KSP flies one ship at a time. Go back to Starship and it carries on from the moment of separation.";
        foreach (var k in new[] { "33", "13", "3", "Off" }) q.keys.Add(new Press(k, no, k == "13")); q.keys.Add(new Press("Back to ship", no)); put(q);
        q.keys.Clear(); q.ship.here = true; q.ship.status = "You're flying"; q.ship.speed = 92; q.ship.height = 2310; q.ship.fuel = 61; q.ship.inner = 0; q.boost.there = false; q.boost.here = false; q.boost.auto = true; q.boost.status = "Caught by the tower"; q.alert = true; q.clock = "T+18:40"; q.phase = "Belly flop"; q.big = "FLIP NOW: nose up, 3 engines, 80%"; q.small = "Swing the nose onto the dot and light the 3 centre engines."; q.off = 88; q.dx = 0; q.dy = 1.4; q.want = .8; q.have = 0; q.foot = "You have full control. Turn Starship's autopilot on at any time, and touch any flight key to take over again.";
        foreach (var k in new[] { "6", "3", "Off" }) q.keys.Add(new Press(k, no, k == "Off")); put(q); q.mini = true; put(q);
        File.WriteAllText(a[0], "<body style='margin:0;background:#567'>" + s.b + "</body>");
    }
}
