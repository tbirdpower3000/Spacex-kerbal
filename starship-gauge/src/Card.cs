// What the gauge looks like. Knows nothing about KSP: Gauge.cs fills it in, and Preview.cs draws the same thing to a page.
using System;
using System.Collections.Generic;

namespace StarshipGauge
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
        void Text(double x, double y, double w, double h, string s, int size, bool bold, int align, Ink c); // align: -1 left, 0 middle, 1 right
        bool Click(double x, double y, double w, double h);
    }

    public class Card
    {
        public const double W = 300,
            Top = 28,
            RowH = 74,
            Foot = 42;
        public List<Row> rows = new List<Row>();
        public bool mini,
            saves = true;
        public string last = ""; // the newest autosave
        public Action fold,
            flip; // fold the card away; switch autosaves

        // the same colours as the flight display
        static readonly Ink Back = new Ink(0x0B1118, .86f),
            Line = new Ink(0x2C3A48),
            Soft = new Ink(0x9FB0C0),
            White = new Ink(0xF2F6FA),
            Go = new Ink(0x5BD6C0),
            Hot = new Ink(0xFFB454),
            Stop = new Ink(0xFF7A6B),
            Dark = new Ink(0x0B1118),
            Key = new Ink(0x22303D);

        public double H { get { return mini ? Top : Top + rows.Count * RowH + Foot; } }

        static Ink Colour(Verdict v)
        {
            return v == Verdict.Yes ? Go : v == Verdict.Tight ? Hot : v == Verdict.No ? Stop : Soft;
        }

        public void Draw(IPen p)
        {
            p.Box(0, 0, W, H, 8, Back);
            p.Text(12, 0, 170, Top, "CAN I MAKE IT?", 12, true, -1, White);
            p.Text(W - 30, 0, 24, Top, mini ? "+" : "–", 16, true, 0, Soft);
            if (p.Click(W - 32, 0, 32, Top) && fold != null)
                fold();
            if (mini)
            {
                for (int i = 0; i < rows.Count; i++)
                    p.Box(W - 48 - 16 * (rows.Count - 1 - i), Top / 2 - 5, 10, 10, 5, Colour(rows[i].verdict));
                return;
            }
            double y = Top;
            foreach (Row r in rows)
            {
                Ink c = Colour(r.verdict);
                p.Box(12, y, W - 24, 1, 0, Line);
                p.Box(12, y + 9, 4, RowH - 18, 2, c);
                p.Text(24, y + 5, W - 36, 16, r.name, 12, false, -1, Soft);
                p.Text(24, y + 21, W - 36, 20, r.say, 15, true, -1, r.verdict == Verdict.Unknown ? White : c);
                p.Text(24, y + 41, W - 36, 32, r.note, 11, false, -1, Soft);
                y += RowH;
            }
            p.Box(12, y, W - 24, 1, 0, Line);
            p.Box(12, y + 11, 96, 20, 5, saves ? Go : Key);
            p.Text(12, y + 11, 96, 20, "Autosave: " + (saves ? "on" : "off"), 11, true, 0, saves ? Dark : White);
            if (p.Click(12, y + 11, 96, 20) && flip != null)
                flip();
            p.Text(116, y + 11, W - 126, 20, last, 11, false, -1, Soft);
        }
    }
}
