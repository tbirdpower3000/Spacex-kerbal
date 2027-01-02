// The tab on top of the panel that opens a list of what the autopilots are doing and why, newest at the bottom, like a command line.
// Knows nothing about KSP: Charge.cs fills it in, Preview.cs draws it to a picture.
using System;
using System.Collections.Generic;
namespace StarshipAutopilot
{
    public class Row
    {
        public string time = "", who = "", text = "";
        public bool now; // what it is doing this moment, at the bottom
    }
    public class Story
    {
        public const double TabW = 150, TabH = 22, High = 196;
        const double Top = 30, Step = 15.5; // where the first line starts, and from line to line
        const int Shown = 10, Wide = 116;   // lines that fit, and letters in one
        // Compiled with PLAIN the panel has no tab, no skip key and doesn't say which autopilot is flying
#if PLAIN
        public static readonly bool On = false;
#else
        public static readonly bool On = true;
#endif
        public bool open;
        public Action flip; // opens or closes it
        public int back;    // lines scrolled up from the newest
        public List<Row> rows = new List<Row>();
        static readonly Ink Back = new Ink(0x0B1118, .92f), Soft = new Ink(0x9FB0C0), White = new Ink(0xF2F6FA), Go = new Ink(0x5BD6C0),
                            Key = new Ink(0x22303D), Dark = new Ink(0x0B1118);
        /// How far it reaches above the panel.
        public double Above
        {
            get {
                return !On ? 0 : TabH + (open ? High + 4 : 0);
            }
        }
        /// Long lines go on in the next row, without repeating the time and name.
        public static List<Row> Cut(List<Row> from, int wide)
        {
            var l = new List<Row>();
            foreach (var r in from)
            {
                string left = r.text, time = r.time, who = r.who;
                do
                {
                    int end = left.Length <= wide ? left.Length : left.LastIndexOf(' ', wide);
                    if (end <= 0)
                        end = wide;
                    l.Add(new Row { time = time, who = who, text = left.Substring(0, end), now = r.now });
                    left = left.Substring(end).TrimStart();
                    time = who = "";
                } while (left != "");
            }
            return l;
        }
        /// The panel's top edge is at 0, so all of this is above it.
        public void Draw(IPen p)
        {
            if (!On)
                return;
            p.Box(14, -TabH, TabW, TabH, 5, open ? Go : Back);
            p.Text(14, -TabH, TabW, TabH, open ? "Close the list" : "What it's doing", 12, true, 0, open ? Dark : White);
            if (p.Click(14, -TabH, TabW, TabH) && flip != null)
                flip();
            if (open)
                Page(p, -TabH - 4 - High);
        }
        void Page(IPen p, double y)
        {
            var l = Cut(rows, Wide);
            back = Math.Max(0, Math.Min(back, l.Count - Shown));
            p.Box(0, y, Panel.W, High, 10, Back);
            p.Text(14, y + 7, 500, 18, "WHAT THE AUTOPILOTS ARE DOING, AND WHY", 12, true, -1, Soft);
            Turn(p, Panel.W - 226, y + 7, 62, "Older", back < l.Count - Shown, back + Shown - 2);
            Turn(p, Panel.W - 160, y + 7, 62, "Newer", back > 0, back - Shown + 2);
            Turn(p, Panel.W - 94, y + 7, 80, "Newest", back > 0, 0);
            if (l.Count == 0)
                p.Text(14, y + Top, 800, Step, "Nothing yet. Every decision of an autopilot shows up here.", 12, false, -1, Soft);
            int from = Math.Max(0, l.Count - Shown - back);
            for (int i = from; i < l.Count && i < from + Shown; i++)
            {
                double ly = y + Top + (i - from) * Step;
                Ink c = l[i].now ? Go : White;
                p.Text(14, ly, 76, Step, l[i].time, 12, false, -1, l[i].now ? Go : Soft);
                p.Text(92, ly, 96, Step, l[i].who, 12, true, -1, l[i].now ? Go : Soft);
                p.Text(190, ly, Panel.W - 204, Step, l[i].text, 12, l[i].now, -1, c);
            }
        }
        void Turn(IPen p, double x, double y, double w, string s, bool can, int to)
        {
            p.Box(x, y, w, 17, 5, Key);
            p.Text(x, y, w, 17, s, 11, true, 0, can ? White : new Ink(0x6B7B8A));
            if (p.Click(x, y, w, 17) && can)
                back = to;
        }
    }
}
