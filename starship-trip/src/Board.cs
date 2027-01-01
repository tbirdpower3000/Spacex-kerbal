// The panel: what stands where, and what it says. It draws on a Paper, which is the screen in KSP (Desk.cs) or a web page
// (Preview.cs), so the picture in the README comes from the same code as the panel in the game. Sizes in pixels at normal UI scale.
// Same colours as the flight display (starship-mod/src/autopilot).
using System;
using System.Collections.Generic;
using StarshipRefuel;

namespace StarshipTrip
{
    public struct Ink
    {
        public readonly float r, g, b;

        public Ink(int rgb)
        {
            r = (rgb >> 16 & 255) / 255f;
            g = (rgb >> 8 & 255) / 255f;
            b = (rgb & 255) / 255f;
        }
    }

    public interface IPaper
    {
        void Box(double x, double y, double w, double h, double round, Ink c);
        /// side: -1 left, 0 middle, 1 right. Text over 30 high wraps.
        void Text(double x, double y, double w, double h, string s, int size, bool bold, int side, Ink c);
        bool Click(double x, double y, double w, double h);
    }

    public class Key
    {
        public string text;
        public bool main; // the teal one
        public Action press;
    }

    class Row
    {
        public string name, value;
        public Ink ink;
    }

    public class Board
    {
        public const double W = 310;
        public static readonly Ink Back = new Ink(0x11181f), Dark = new Ink(0x22303d), Line = new Ink(0x2f4050), Grey = new Ink(0x9fb0c0);
        public static readonly Ink White = new Ink(0xf2f5f8), Teal = new Ink(0x5cd9c0), Amber = new Ink(0xffb04f);
        const double Side = 14, In = W - 2 * Side, Tall = 21;
        const int Letters = 41; // that surely fit on a line of the note

        public string title = "", note = "";
        public bool alarm; // title and note in amber
        public string from = "", to = ""; // names at the ends of the line
        public bool home; // the planet is at the right end
        public double along = -1; // share of the way, below zero: not under way
        public double there, back, all; // t: fuel to get there, to come back and in the tanks. all 0: no bar
        public bool skip, small; // the switch for time warp; only the title shows
        public Action turnSkip, fold;
        public readonly List<Key> keys = new List<Key>();
        readonly List<Row> rows = new List<Row>();

        public void Row(string name, string value, Ink ink)
        {
            rows.Add(new Row { name = name, value = value, ink = ink });
        }

        public void Key(string text, bool main, Action press)
        {
            keys.Add(new Key { text = text, main = main, press = press });
        }

        double NoteTall
        {
            get { return note.Length == 0 ? 0 : 17 * Math.Ceiling(note.Length / (double)Letters) + 16; }
        }

        public double H
        {
            get { return small ? 58 : 120 + (all > 0 ? 20 : 0) + rows.Count * Tall + NoteTall + 30 + (keys.Count > 0 ? 44 : 0); }
        }

        public void Draw(IPaper p)
        {
            p.Box(0, 0, W, H, 8, Back);
            p.Text(Side, 8, 200, 16, "MOON TRIP", 12, true, -1, Grey);
            p.Box(W - Side - 9, small ? 15 : 16, 9, 2, 0, Grey);
            if (small)
                p.Box(W - Side - 5.5, 11.5, 2, 9, 0, Grey);
            if (p.Click(W - 40, 0, 40, 28) && fold != null)
                fold();
            p.Text(Side, 28, In, 22, title, 16, true, -1, alarm ? Amber : White);
            if (small)
                return;
            Way(p, 74);
            double y = 110;
            if (all > 0)
            {
                Fuel(p, y + 2);
                y += 20;
            }
            foreach (Row r in rows)
            {
                p.Text(Side, y, In, 18, r.name, 13, false, -1, Grey);
                p.Text(Side, y, In, 18, r.value, 13, true, 1, r.ink);
                y += Tall;
            }
            if (note.Length > 0)
                p.Text(Side, y + 4, In, Math.Max(31, NoteTall - 8), note, 13, false, -1, alarm ? Amber : Grey);
            Switch(p, y + NoteTall + 4);
            Keys(p, y + NoteTall + 40);
        }

        /// The line between the two worlds, with the ship on it.
        void Way(IPaper p, double y)
        {
            const double Big = 12, Little = 7;
            double a = home ? Little : Big, b = home ? Big : Little, x0 = Side + 2 * a, x1 = W - Side - 2 * b;
            double x = x0 + 4 + (x1 - x0 - 8) * Math.Min(1, Math.Max(0, along));
            p.Box(x0, y - 1.5, x1 - x0, 3, 0, Line);
            p.Box(Side, y - a, 2 * a, 2 * a, a, Grey);
            p.Box(x1, y - b, 2 * b, 2 * b, b, Grey);
            if (along >= 0)
            {
                p.Box(x0, y - 1.5, x - x0, 3, 0, Teal);
                p.Box(x - 5, y - 5, 10, 10, 5, White);
            }
            p.Text(Side, y + 14, In / 2, 16, from, 12, false, -1, Grey);
            p.Text(W / 2, y + 14, In / 2, 16, to, 12, false, 1, Grey);
        }

        void Fuel(IPaper p, double y)
        {
            double a = In * Math.Min(1, there / all), b = Math.Min(In - a, In * back / all);
            p.Box(Side, y, In, 8, 4, Dark);
            p.Box(Side, y, a, 8, 4, Grey);
            p.Box(Side + a, y, b, 8, 4, Teal);
        }

        void Switch(IPaper p, double y)
        {
            const double Half = 40, Tip = W - Side - 2 * Half;
            p.Text(Side, y, 160, 24, "Skip the waits", 13, false, -1, Grey);
            p.Box(Tip, y, 2 * Half, 24, 6, Dark);
            p.Box(skip ? Tip : Tip + Half, y, Half, 24, 6, skip ? Teal : White);
            p.Text(Tip, y, Half, 24, "On", 12, true, 0, skip ? Back : White);
            p.Text(Tip + Half, y, Half, 24, "Off", 12, true, 0, skip ? White : Back);
            if (p.Click(Tip, y, 2 * Half, 24) && turnSkip != null)
                turnSkip();
        }

        void Keys(IPaper p, double y)
        {
            double w = (In - 10 * (keys.Count - 1)) / Math.Max(1, keys.Count), x = Side;
            Action press = null;
            foreach (Key k in keys)
            {
                p.Box(x, y, w, 30, 6, k.main ? Teal : Dark);
                p.Text(x, y, w, 30, k.text, 13, true, 0, k.main ? Back : White);
                if (p.Click(x, y, w, 30))
                    press = k.press;
                x += w + 10;
            }
            if (press != null)
                press();
        }

        // ---- what it says
        /// Names at the ends of the line.
        public void Ends(string planet, string moon, bool homeward)
        {
            home = homeward;
            from = Words.Big(homeward ? moon : planet);
            to = Words.Big(homeward ? planet : moon);
        }

        /// A plan that waits for Go. t, t, m/s.
        public bool Planned(Plan q, double now, double mass, double fuel, double exhaust)
        {
            double arrives = mass * Math.Exp(-(q.burn + q.brake) / exhaust), left = fuel - (mass - arrives);
            bool enough = q.Enough(mass, fuel, exhaust);
            title = enough ? "Ready to go" : "Not enough fuel";
            alarm = !enough;
            all = fuel;
            there = mass - arrives;
            Row("Burn in", Words.Long(q.at - now), White);
            Row("In orbit there in", Words.Long(q.arrive - now), White);
            Row("Fuel to get there", Words.Num(there, "F0") + " t of " + Words.Num(fuel, "F0") + " t", enough ? White : Amber);
            if (!enough)
                note = "Refuel first, then plan again.";
            else if (q.home)
                Row("Left at " + to, Words.Num(left, "F0") + " t", White);
            else
                Return(arrives * (1 - Math.Exp(-1.03 * (q.burn + q.brake) / exhaust)), left);
            return enough;
        }

        void Return(double need, double left)
        {
            bool can = left > need;
            back = Math.Min(need, left);
            Row("To come back", Words.Num(need, "F0") + " t", can ? Teal : Amber);
            if (can)
                Row("Left for landing", Words.Num(left - need, "F0") + " t", White);
            else
                Row("Left there", Words.Num(left, "F0") + " t, too little", Amber);
        }

        public void Flying(Guide g, State s)
        {
            along = g.stage == Stage.Wait ? -1 : Along(g.w, s, g.home);
            bool coast = g.stage == Stage.Coast;
            if (coast)
                Row("Arriving in", Words.Long(g.arrive - s.t), White);
            if (coast)
                Row("Lowest point", Words.Num(g.low / 1000, "F0") + " km", White);
            if (g.stage == Stage.Wait || g.stage == Stage.Brake && !g.Steering)
                Row(g.stage == Stage.Wait ? "Burn in" : "Braking in", Words.Long(g.next - s.t), White);
            if (!coast)
                Row("Still to burn", Words.Num(g.left, g.left < 10 ? "F1" : "F0") + " m/s", White);
            Row("Burnt so far", Words.Num(g.spent, "F0") + " m/s", White);
            note = "Any flight key gives you the ship.";
        }

        /// The share of the way flown, by distance.
        public static double Along(World w, State s, bool home)
        {
            double far = w.moon.r0.Mag, d = s.atMoon ? far - s.r.Mag : s.r.Mag, x = Math.Min(1, Math.Max(0, (d - w.radius) / (far - w.radius)));
            return home ? 1 - x : x;
        }

        /// How it ended: the first sentence is the title when it is short enough.
        public void Said(string text, bool fine, bool again)
        {
            int dot = text.IndexOf(". ", StringComparison.Ordinal);
            bool whole = dot > 0 && dot < 30;
            alarm = !fine;
            title = whole ? text.Substring(0, dot) : fine ? "You're there" : "Stopped";
            note = (whole ? text.Substring(dot + 2) : text) + (again ? " Press Carry on when the autopilot may fly again." : "");
        }
    }
}
