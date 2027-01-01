// What the HUD looks like. Knows nothing about KSP: Hud.cs fills in the numbers, and Preview.cs draws the same thing to a
// picture.
using System;
using System.Collections.Generic;
namespace StarshipAutopilot
{
    public struct Ink
    {
        public float r, g, b, a;
        public Ink(int rgb, float a = 1)
        {
            r = (rgb >> 16 & 255) / 255f;
            g = (rgb >> 8 & 255) / 255f;
            b = (rgb & 255) / 255f;
            this.a = a;
        }
    }
    public interface IPen
    {
        void Box(double x, double y, double w, double h, double round, Ink c);
        void Ring(double x, double y, double rad, double thick, Ink c);
        void Text(double x, double y, double w, double h, string s, int size, bool bold, int align, Ink c);
        bool Click(double x, double y, double w, double h);
    } // align: -1 left, 0 middle, 1 right
    public class Side
    {
        public string name, status = "";
        public bool there, here, auto, lockAuto, big;
        public double speed, height, fuel, full = 1, need = -1;
        public string against = "surface"; // what the speed is measured against, as KSP names it: surface, orbit or target; or ground or air
        public int inner, outer, rim;
        public string path = ""; // weight and flight path
        public string air = "";  // drag, measured against expected
        public bool airOff;      // they differ a lot
        public Action<bool> set;
    }
    public class Press
    {
        public string label;
        public bool on, main;
        public Action act;
        public double w;
        public Press(string l, Action a, bool on = false, bool main = false)
        {
            label = l;
            act = a;
            this.on = on;
            this.main = main;
            w = Math.Max(28, l.Length * 7 + 16);
        }
    }
    public class Panel
    {
        public const double W = 900, H = 232, TabW = 380, TabH = 26;
        public Side boost = new Side { name = "SUPER HEAVY", big = true }, ship = new Side { name = "STARSHIP" };
        public string clock = "", phase = "", big = "", small = "", foot = "";
        public string plan = ""; // what the flight computer expects
        public bool planBad;     // it had to change the plan, or something is wrong
        public bool alert, aim, level, mini;
        public double dx, dy, off, want = -1, have;
        public List<Press> keys = new List<Press>();
        public Action fold;
        public bool warp;
        public Action<bool> setWarp; // warp: the autopilot may speed up time in long waits
        public bool safe = true; // both ships come down beside the tower and go in only when all is well
        public Action<bool> setSafe;
        public bool ears, sounds, voice; // the sounds plugin is there, and its two switches
        public Action<bool> setSounds, setVoice;
        public int speeds; // which speed is shown, an index into Speeds
        public Action<int> setSpeeds;
        public static readonly string[] Speeds = { "As nav ball", "Orbit", "Ground", "Air" };
        public readonly Story story = new Story(); // the tab on top
        public string brief = ""; // one line on who flies it, for the small form; empty: you do
        public bool bare;         // nothing but that line to show: another autopilot flies a ship this panel doesn't know
        public string wind = ""; // Mach number and the air's push on the ship being flown
        static readonly Ink Back = new Ink(0x0B1118, .86f), Line = new Ink(0x2C3A48), Soft = new Ink(0x9FB0C0),
                            White = new Ink(0xF2F6FA), Go = new Ink(0x5BD6C0), Hot = new Ink(0xFFB454), Dark = new Ink(0x0B1118),
                            Key = new Ink(0x22303D);
        static string Fine(double v)
        {
            return v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }
        static string N(double v)
        {
            return v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
        }
        public static string High(double m)
        {
            return Math.Abs(m) < 9950 ? N(m) + " m"
                                      : (m / 1000).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " km";
        }
        public void Draw(IPen p)
        {
            story.Draw(p);
            if (mini || bare)
            {
                p.Box(0, 0, TabW, TabH, 6, Back);
                p.Text(10, 0, TabW - 40, TabH, clock + "  " + (alert ? big : brief != "" ? brief : phase), 13, true, -1, alert ? Hot : White);
                if (bare)
                    return;
                p.Text(TabW - 30, 0, 24, TabH, "+", 18, true, 0, Soft);
                if (p.Click(TabW - 30, 0, 30, TabH))
                    fold();
                return;
            }
            p.Box(0, 0, W, H, 10, Back);
            if (alert)
                p.Box(236, 0, W - 472, 3, 0, Hot);
            p.Box(235, 14, 1, H - 72, 0, Line);
            p.Box(W - 236, 14, 1, H - 72, 0, Line);
            One(p, boost, 14);
            One(p, ship, W - 221);
            Dial(p);
            Hearing(p);
            Handle(p);
            Words(p);
            Buttons(p);
            Bottom(p);
        }
        const double cx = 297, cy = 72, R = 46;     // the dial
        const double x = 392, w = W - 236 - 12 - x; // the middle column
        /// The dot to follow: middle = pointing where it should.
        void Dial(IPen p)
        {
            p.Ring(cx, cy, R, 1.5, Line);
            p.Ring(cx, cy, R * .33, 1, Line);
            p.Box(cx - 9, cy - .75, 18, 1.5, 0, Soft);
            p.Box(cx - .75, cy - 9, 1.5, 18, 0, Soft);
            if (aim)
            {
                bool good = off < 3;
                double m = Math.Sqrt(dx * dx + dy * dy), k = m > 1 ? 1 / m : 1;
                Ink c = good ? Go : Hot;
                p.Box(cx + dx * k * (R - 7) - 6, cy - dy * k * (R - 7) - 6, 12, 12, 6, c);
                p.Text(cx - 50, cy + R + 3, 100, 16, good ? "On the dot" : off.ToString("F0") + "° off", 12, true, 0, c);
            }
            else
                p.Text(cx - 50, cy + R + 3, 100, 16, "No aim now", 12, false, 0, Soft);
        }
        /// Sounds and the spoken voice, each with its own switch, above the dial.
        void Hearing(IPen p)
        {
            if (!ears)
                return;
            if (Flat(p, 242, 70, "Sounds: " + (sounds ? "on" : "off"), sounds, 6) && setSounds != null)
                setSounds(!sounds);
            if (Flat(p, 316, 70, "Voice: " + (voice ? "on" : "off"), voice, 6) && setVoice != null)
                setVoice(!voice);
        }
        /// The throttle, and the mark to aim for.
        void Handle(IPen p)
        {
            double tx = 358, th = 92, ty = cy - R;
            p.Box(tx, ty, 8, th, 2, Key);
            p.Box(tx, ty + th * (1 - have), 8, th * have, 2, Soft);
            if (want >= 0)
            {
                double y = ty + th * (1 - want);
                p.Box(tx - 4, y - 1.5, 16, 3, 1, Math.Abs(want - have) < .07 ? Go : Hot);
            }
            p.Text(tx - 26, cy + R + 3, 60, 16, want >= 0 ? "Aim " + (want * 100).ToString("F0") + "%" : "Throttle", 12, false, 0,
                   Soft);
        }
        void Words(IPen p)
        {
            p.Text(x, 10, 120, 18, clock, 14, true, -1, White);
            p.Text(x + 90, 10, w - 116, 18, phase, 13, false, 1, Soft);
            p.Text(x + w - 18, 8, 20, 18, "–", 16, true, 0, Soft);
            if (p.Click(x + w - 22, 6, 28, 22))
                fold();
            p.Text(x, 31, w, 48, big, big.Length > 52 ? 15 : 18, true, -1, alert ? Hot : White);
            p.Text(x, 80, w, 34, small, 12, false, -1, Soft);
            p.Text(x, 147, w, 34, plan, 12, false, -1, planBad ? Hot : Soft);
        }
        void Buttons(IPen p)
        {
            double kx = x;
            foreach (var k in keys.ToArray())
            {
                if (kx + k.w > x + w + 6)
                    break;
                p.Box(kx, 117, k.w, 23, 5, k.main ? Go : k.on ? White : Key);
                p.Text(kx, 117, k.w, 23, k.label, 12, true, 0, k.main || k.on ? Dark : White);
                if (p.Click(kx, 117, k.w, 23))
                    k.act();
                kx += k.w + 5;
            }
        }
        void Bottom(IPen p)
        {
            p.Box(14, H - 49, W - 28, 1, 0, Line);
            if (Flat(p, 14, 128, "Auto time warp: " + (warp ? "on" : "off"), warp) && setWarp != null)
                setWarp(!warp);
            if (Flat(p, 148, 190, safe ? "Tower: beside first, then in" : "Tower: straight in", safe) && setSafe != null)
                setSafe(!safe);
            p.Text(352, H - 44, 44, 17, "Speed", 12, false, -1, Soft);
            double sx = 394;
            for (int i = 0; i < Speeds.Length; i++)
            {
                double wide = Speeds[i].Length * 6 + 16;
                if (Flat(p, sx, wide, Speeds[i], speeds == i) && setSpeeds != null)
                    setSpeeds(i);
                sx += wide + 3;
            }
            p.Text(sx + 6, H - 44, W - 14 - sx - 6, 17, wind, 12, false, 1, Soft);
            p.Text(14, H - 23, W - 28, 19, foot, 12, false, 0, Soft);
        }
        /// A small switch, in the row under the panel unless y says otherwise. True when it was clicked.
        static bool Flat(IPen p, double x, double w, string s, bool on, double y = H - 44)
        {
            p.Box(x, y, w, 17, 5, on ? Go : Key);
            p.Text(x, y, w, 17, s, 11, true, 0, on ? Dark : White);
            return p.Click(x, y, w, 17);
        }
        void One(IPen p, Side s, double x)
        {
            Switch(p, s, x);
            if (s.there)
                Numbers(p, s, x);
            p.Text(x, 115, Column, 32, s.status, 12, s.here, -1, s.here ? Go : Soft);
        }
        const double Column = 207;
        static void Switch(IPen p, Side s, double x)
        {
            p.Text(x, 9, 96, 20, s.name, 12, true, -1, s.there ? White : Soft);
            double sx = x + 96;
            p.Box(sx, 9, 111, 21, 5, Key);
            p.Box(sx + (s.auto ? 0 : 58), 9, s.auto ? 58 : 53, 21, 5, s.auto ? Go : White);
            p.Text(sx, 9, 58, 21, "Autopilot", 11, true, 0, s.auto ? Dark : s.lockAuto ? new Ink(0x6B7B8A) : White);
            p.Text(sx + 58, 9, 53, 21, "Manual", 11, true, 0, s.auto ? White : Dark);
            if (s.set != null)
            {
                if (p.Click(sx, 9, 58, 21))
                    s.set(true);
                if (p.Click(sx + 58, 9, 53, 21))
                    s.set(false);
            }
        }
        static void Numbers(IPen p, Side s, double x)
        {
            const double w = Column;
            p.Text(x, 37, 130, 26, (s.against == "target" && s.speed < 100 ? Fine(s.speed) : N(s.speed)) + " m/s", 20, true, -1, White);
            p.Text(x + 104, 43, 44, 16, s.against, 11, false, -1, Soft);
            p.Text(x, 62, 130, 22, High(s.height), 16, false, -1, White);
            Engines(p, s, x + w - 32, 65);
            p.Box(x, 104, w, 8, 2, Key);
            double f = Math.Max(0, Math.Min(1, s.fuel / s.full));
            p.Box(x, 104, w * f, 8, 2, s.need > 0 && s.fuel < s.need ? Hot : Soft);
            if (s.need > 0 && s.need < s.full)
                p.Box(x + w * s.need / s.full - 1, 100, 2, 16, 0, Go);
            p.Text(x, 86, w, 16, "Fuel " + N(s.fuel) + " t" + (s.need > 0 && s.need < 5000 ? ", keep " + N(s.need) : ""), 12,
                   false, -1, Soft);
            p.Text(x, 147, w, 16, s.path, 12, false, -1, Soft);
            p.Text(x, 163, w, 16, s.air, 12, false, -1, s.airOff ? Hot : Soft);
        }
        static void Engines(IPen p, Side s, double x, double y)
        {
            Action<int, double, double, int, double> ring = (n, rad, d, lit, o) =>
            {
                for (int i = 0; i < n; i++)
                {
                    double a = 2 * Math.PI * (i + o) / n;
                    p.Box(x + Math.Sin(a) * rad - d / 2, y - Math.Cos(a) * rad - d / 2, d, d, d / 2,
                          lit > 0 ? White : new Ink(0x3A4A59));
                }
            };
            if (s.big)
            {
                ring(20, 26, 6.4, s.rim, .5);
                ring(10, 16, 7, s.outer, .5);
                ring(3, 6, 7.5, s.inner, 0);
            }
            else
            {
                ring(3, 17, 15, s.outer, .5);
                ring(3, 7, 9, s.inner, 0);
            }
        }
    }
}
