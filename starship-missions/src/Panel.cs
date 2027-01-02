// What the mission window looks like and what its buttons change. Knows nothing about KSP:
// Mission.cs fills it in, and Preview.cs draws the same thing to a page.
using System;
using System.Collections.Generic;
namespace StarshipMissions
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
        void Text(double x, double y, double w, double h, string s, int size, bool bold, int align, Ink c);      // align: -1 left, 0 middle, 1 right
        bool Click(double x, double y, double w, double h);
    }

    /// A ship in orbit that can take fuel.
    public class Goal
    {
        public string name = "";
        public uint key;
        public double room;
    }

    public class Panel
    {
        public const double W = 340;
        const double Row = 30, Top = 30, Edge = 14;
        static readonly Ink Back = new Ink(0x0B1118, .9f), Line = new Ink(0x2C3A48), Soft = new Ink(0x9FB0C0), White = new Ink(0xF2F6FA);
        static readonly Ink Go = new Ink(0x5BD6C0), Hot = new Ink(0xFFB454), Dark = new Ink(0x0B1118), Key = new Ink(0x22303D);
        static readonly string[] Pads = { "Starbase", "Johnson", "Take turns" };
        static readonly int[] PumpRates = { 1, 5, 10, 50, 100 };

        // the choices
        public readonly List<Goal> goals = new List<Goal>();
        public readonly List<string> firsts = new List<string>(), tankers = new List<string>(), lasts = new List<string>();
        public int goal, tanker, last, pads = 2, speed = 2, pump = 4;      // goal: first the ships in orbit, then the rockets that can be launched for it
        public double keep = 80;                                              // t each tanker keeps to fly home
        public bool film = true, mini;
        public Bot bot = new Bot();
        public double room = -1;                                               // t that still fit in the ship being filled
        public string problem = "";
        public Action start, pause, carry, drop;

        double y;
        public double H { get; private set; }
        public int PumpRate { get { return PumpRates[pump]; } }
        bool Planned { get { return bot.steps.Count > 0; } }

        public void Draw(IPen p)
        {
            if (H > 0) p.Box(0, 0, W, H, 8, Back);
            p.Text(Edge, 0, 200, Top, "MISSION", 13, true, -1, Soft);
            p.Text(W - 40, 0, 26, Top, mini ? "+" : "–", 18, true, 1, Soft);
            if (p.Click(W - 44, 0, 44, Top)) mini = !mini;
            y = Top;
            if (mini) Small(p);
            else if (problem != "") Words(p, problem, Hot, 48);
            else if (Planned) Running(p);
            else Setup(p);
            H = y + 8;
        }
        void Words(IPen p, string s, Ink c, double h)
        {
            p.Text(Edge, y, W - 2 * Edge, h, s, 13, false, -1, c);
            y += h + 2;
        }
        void Small(IPen p) { Words(p, !Planned ? "No mission" : bot.on ? bot.say : "Paused", White, 20); }

        // ---------------------------------------------------------------- before the start
        void Setup(IPen p)
        {
            goal = Pick(p, "Fill", Goals(), goal);
            tanker = Pick(p, "Tanker", tankers, tanker);
            pads = Pick(p, "Launch from", Pads, pads);
            keep = Number(p, "Each keeps to fly home", keep, 10, 60, 150, " t");
            var ends = new List<string> { "Nothing" };
            ends.AddRange(lasts);
            last = Pick(p, "Then dock", ends, last);
            Speeds(p);
            Words(p, Guess(), Soft, 48);
            bool ready = goals.Count + firsts.Count > 0 && tankers.Count > 0;
            if (Button(p, Edge, W - 2 * Edge, "Start mission", ready) && start != null) start();
            y += Row + 6;
        }
        List<string> Goals()
        {
            var o = new List<string>();
            foreach (Goal g in goals) o.Add(g.name);
            foreach (string f in firsts) o.Add("New: " + f);
            return o;
        }
        string Guess()
        {
            if (goals.Count + firsts.Count == 0) return "No ship in orbit to fill, and no rocket in this save that can be filled.";
            if (tankers.Count == 0) return "There is no tanker rocket in this save.";
            if (goal >= goals.Count) return "The bot launches this ship first and then counts how many tankers it needs.";
            return goals[goal].room.ToString("N0") + " t fit in it: about " + Count(goals[goal].room) + ". The count is made again after the first one.";
        }
        string Count(double t)
        {
            double n = Math.Max(0, Math.Ceiling((t - Bot.Enough) / bot.expect));
            return n + (n == 1 ? " tanker" : " tankers") + " of " + bot.expect.ToString("F0") + " t";
        }
        void Speeds(IPen p)
        {
            speed = (int)Number(p, "Burns and flying", speed, 1, 1, 4, "x");
            pump = Pick(p, "Refueling", Array.ConvertAll(PumpRates, r => r + "x"), pump);
            film = Pick(p, "Camera", new[] { "You move it", "Moves by itself" }, film ? 1 : 0) == 1;
        }
        /// The steps that the choices ask for.
        public List<Step> Plan()
        {
            var o = new List<Step>();
            var fill = new Step { kind = Kind.Fill, sites = (Sites)pads, craft = tankers[tanker] };
            bool fresh = goal >= goals.Count;
            Sites one = pads == 1 ? Sites.Johnson : Sites.Starbase;
            fill.targetName = fresh ? firsts[goal - goals.Count] : goals[goal].name;
            if (fresh)
            {
                o.Add(new Step { kind = Kind.First, sites = one, craft = fill.targetName, targetName = fill.targetName });
                fill.after = 0;
            }
            else fill.target = goals[goal].key;
            o.Add(fill);
            if (last > 0)
            {
                var visit = new Step { kind = Kind.Visit, sites = one, craft = lasts[last - 1], targetName = fill.targetName };
                visit.after = fill.after;
                visit.target = fill.target;
                o.Add(visit);
            }
            return o;
        }

        // ---------------------------------------------------------------- while it runs
        void Running(IPen p)
        {
            bool done = bot.Finished;
            p.Text(Edge, y, W - 2 * Edge, 22, done ? "Mission done" : bot.on ? bot.say : "Paused", 16, true, -1, done || bot.on ? White : Hot);
            y += 24;
            if (!bot.on && bot.why != "") Words(p, bot.why, Hot, 50);
            foreach (Step s in bot.steps) Line1(p, s);
            Fuel(p);
            if (!done) Speeds(p);
            Keys(p, done);
            y += Row + 6;
        }
        void Keys(IPen p, bool done)
        {
            double half = (W - 3 * Edge) / 2;
            y += 4;
            if (!done && Button(p, Edge, half, bot.on ? "Pause" : "Carry on", true)) (bot.on ? pause : carry)();
            if (Button(p, done ? Edge : 2 * Edge + half, done ? W - 2 * Edge : half, done ? "New mission" : "End mission", true, done)) drop();
        }
        void Line1(IPen p, Step s)
        {
            string what = s.kind == Kind.Fill ? "Fill " + s.targetName : s.kind == Kind.First ? "Launch " + s.craft : "Dock " + s.craft;
            Step now = bot.Now == null ? null : bot.StepOf(bot.Now);
            string right = s.done ? "done" : s.kind == Kind.Fill && s.flown > 0 ? s.flown + " flown" : s == now ? "now" : "next";
            p.Text(Edge, y, W - 2 * Edge - 64, 22, what, 13, s == now, -1, s.done ? Soft : White);
            p.Text(W - Edge - 64, y, 64, 22, right, 13, false, 1, s.done ? Go : s == now ? White : Soft);
            y += 22;
        }
        void Fuel(IPen p)
        {
            if (room < 0) return;
            double all = bot.delivered + room, part = all > 0 ? bot.delivered / all : 1;
            y += 4;
            p.Box(Edge, y, W - 2 * Edge, 8, 4, Line);
            if (part > .02) p.Box(Edge, y, (W - 2 * Edge) * Math.Min(1, part), 8, 4, Go);
            y += 11;
            string left = room <= Bot.Enough ? "full" : room.ToString("N0") + " t to go, about " + Count(room);
            p.Text(Edge, y, W - 2 * Edge, 18, bot.delivered.ToString("N0") + " t brought, " + left, 12, false, -1, Soft);
            y += 22;
        }

        // ---------------------------------------------------------------- the pieces
        int Pick(IPen p, string name, IList<string> all, int at)
        {
            at = all.Count == 0 ? 0 : Math.Max(0, Math.Min(at, all.Count - 1));
            int by = Arrows(p, name, all.Count == 0 ? "none" : all[at], all.Count > 1);
            return all.Count == 0 ? 0 : (at + by + all.Count) % all.Count;
        }
        double Number(IPen p, string name, double v, double by, double low, double high, string unit)
        {
            return Math.Max(low, Math.Min(high, v + by * Arrows(p, name, v.ToString("F0") + unit, true)));
        }
        int Arrows(IPen p, string name, string value, bool on)
        {
            const double Left = 100, K = 24;
            bool wide = name.Length > 14;
            double x = wide ? 190 : Left, w = W - Edge - x;
            p.Text(Edge, y, x - Edge, Row - 4, name, 13, false, -1, Soft);
            p.Box(x, y, w, Row - 4, 5, Key);
            if (value.Length > 22) value = value.Replace("Starship ", "");      // V3 and V4 say enough where the room is short
            p.Text(x + K, y, w - 2 * K, Row - 4, value, value.Length > 24 ? 11 : 13, true, 0, White);
            int by = 0;
            if (on)
            {
                p.Text(x, y, K, Row - 4, "‹", 18, true, 0, Go);
                p.Text(x + w - K, y, K, Row - 4, "›", 18, true, 0, Go);
                if (p.Click(x, y, w / 3, Row - 4)) by = -1;
                if (p.Click(x + w * 2 / 3, y, w / 3, Row - 4)) by = 1;
            }
            y += Row;
            return by;
        }
        bool Button(IPen p, double x, double w, string s, bool on, bool strong = true)
        {
            bool main = strong && on && s != "Pause" && s != "End mission";
            p.Box(x, y, w, Row, 6, main ? Go : Key);
            p.Text(x, y, w, Row, s, 14, true, 0, main ? Dark : on ? White : Soft);
            return on && p.Click(x, y, w, Row);
        }
    }
}
