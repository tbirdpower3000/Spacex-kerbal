// Decides what is worth a sound or a spoken line. Knows nothing about KSP: Watch.cs fills in a Moment ten times a second,
// and the tests (SoundsTest.cs) fill in whole flights.
using System;
using System.Collections.Generic;

namespace StarshipSounds
{
    /// What the ships and their automatic systems are doing now.
    public class Moment
    {
        public string ship = ""; // which vessel is flown; another one starts afresh
        public double time; // game time, s
        public int parts; // of the vessel: more after docking
        // Starship's autopilot
        public bool on; // it has the controls
        public string step = ""; // its step by name, as in Ship.cs; empty: no Starship
        public double wait = -1; // s until its next step, or the Moon trip's or Moon landing's next burn; -1: none
        public double height = 1e9; // m from the ship's foot to the ground or the tower's arms
        public bool home; // on the way home
        public string way = ""; // its step on the way home, as in Home.cs: Up (back to orbit for a later pass), Fix (a push toward Starbase)
        public bool dumping; // fuel goes overboard
        public bool caught; // held by a tower
        public bool tooHeavy; // the engines could not stop it
        public double fuel, keep = -1; // t aboard, and t the landing needs; -1: not worked out
        public bool warning; // the flight computer found something wrong
        public double push; // of the air, kPa
        // Super Heavy
        public bool joined; // still attached
        public double split = -1; // s until separation; -1: not known
        public bool stranded; // not enough fuel left to get home
        public string phase = ""; // its step by name, as in Core.cs; empty: not flying by itself
        public bool lost;
        public string end = ""; // how its flight ended, as the panel says it
        // the other automatic systems: dock, park, leave (backing away), trip or land; empty when none has the controls
        public string other = "";
        public string title = ""; // what that system says it is doing
    }

    public enum Rank
    {
        Tick, // only a tone, only if nothing else sounds
        Say,
        Warn, // goes first
    }

    public class Cue
    {
        public string tone, voice; // file names without the ending; null: none
        public Rank rank;
        public double good; // s it may wait for its turn
    }

    public class Callouts
    {
        static readonly int[] Heights = { 5000, 2000, 1000, 500, 200, 100, 50 };
        const double Hold = 2; // s a warning has to last before it is given
        const double Arms = 4; // s after landing in which the tower may still report the catch
        const double Landed = 3; // m under the soles when the Moon landing has done its work
        const double Thick = 10, Air = .05; // kPa: when the most push counts, and where the air begins

        readonly List<Cue> cues = new List<Cue>();
        Moment a; // the one before
        double most, faultAt, lowSince = -1, warnSince = -1, downAt = -1;
        bool peaked, lowSaid, warnSaid, heavySaid, strandedSaid, airSaid;
        int lowest, alone; // heights passed; parts before docking

        void Add(string tone, string voice, Rank rank = Rank.Say, double good = 4)
        {
            cues.Add(new Cue { tone = tone, voice = voice, rank = rank, good = good });
        }

        /// The cues for this moment, in order. The first moment of a ship only sets the scene.
        public List<Cue> Hear(Moment m)
        {
            cues.Clear();
            // the vessel may get another name the moment two ships become one
            bool docked = a != null && a.other == "dock" && m.other == "" && m.parts > alone;
            if (a == null || m.time < a.time || m.ship != a.ship && a.other != "dock")
                Begin(m);
            else
            {
                Booster(m);
                Step(m);
                Back(m);
                Counts(m);
                Ground(m);
                Others(m, docked);
                Hands(m);
                Warnings(m);
            }
            if (m.other != "dock" || a == null || a.other != "dock")
                alone = m.parts;
            a = m;
            return cues;
        }

        void Begin(Moment m)
        {
            most = 0;
            peaked = !m.joined || m.push > Air;
            lowSince = warnSince = downAt = -1;
            lowSaid = warnSaid = heavySaid = strandedSaid = false;
            airSaid = m.push > Air;
            lowest = Passed(m.height);
        }

        static int Passed(double height)
        {
            int n = 0;
            while (n < Heights.Length && height <= Heights[n])
                n++;
            return n;
        }

        // ------------------------------------------------ Super Heavy
        void Booster(Moment m)
        {
            if (m.joined)
                Push(m);
            else if (a.joined && a.step != "Pad")
                Add("split", "separation");
            if (m.phase != a.phase && m.phase == "Boostback")
                Add("info", "boostback");
            if (m.phase != a.phase && m.phase == "Landing13")
                Add("info", "booster-burn");
            if (m.lost && !a.lost)
                Add("warn", "booster-lost", Rank.Warn, 10);
            if (m.end == "" || m.end == a.end)
                return;
            bool tower = m.end.StartsWith("Caught") || m.end.StartsWith("Back on the tower");
            Add("done", tower ? "booster-caught" : "booster-landed", Rank.Say, 8);
        }

        /// The moment the air pushes hardest: known once it has clearly dropped again.
        void Push(Moment m)
        {
            most = Math.Max(most, m.push);
            if (peaked || most < Thick || m.push > most * .97)
                return;
            peaked = true;
            Add("info", "max-q");
        }

        // ------------------------------------------------ Starship, step by step
        // the step it gets to, the steps it may come from (empty: any), the tone, the line
        static readonly string[][] Story =
        {
            new[] { "Up", "Pad", "info", "liftoff" },
            new[] { "Orbit", "", "info", "orbit-burn" },
            new[] { "InOrbit", "Orbit Coast Raise", "done", "in-orbit" },
            new[] { "Ready", "InOrbit", "info", "going-home" },
            new[] { "Brake", "", "info", "braking-burn" },
            new[] { "Entry", "Brake", "info", "burn-complete" },
            new[] { "Flop", "", "info", "belly-flop" },
            new[] { "Flip", "", "split", "flip" },
            new[] { "Burn", "", "info", "landing-burn" },
        };

        /// The steps named above, for the test that compares them with the autopilot's.
        public static IEnumerable<string> Steps
        {
            get
            {
                foreach (string[] s in Story)
                    foreach (string step in (s[0] + " " + s[1]).Trim().Split(' '))
                        yield return step;
            }
        }

        void Step(Moment m)
        {
            if (m.step == a.step)
                return;
            if (m.step == "Brake" && Detour(m.way))
            {
                if (a.step == "Ready")
                    Add("info", "engine-burn"); // the last burn of the climb back, at the top
                return;
            }
            foreach (string[] s in Story)
                if (s[0] == m.step && (s[1] == "" || Array.IndexOf(s[1].Split(' '), a.step) >= 0))
                    Add(s[2], s[3]);
        }

        static bool Detour(string way)
        {
            return way == "Up" || way == "Fix";
        }

        /// The ways back to the tower, and the fuel dump. Autopilots before hud-32 have neither: then nothing is said.
        void Back(Moment m)
        {
            if (m.way != a.way && m.way == "Up")
            {
                airSaid = false; // it comes into the air once more
                Add("info", "back-up");
            }
            if (m.way != a.way && m.way == "Fix")
                Add("info", "way-fix");
            if (m.dumping != a.dumping)
                Add(m.dumping ? "on" : "off", m.dumping ? "dump-on" : "dump-off");
        }

        // ------------------------------------------------ counts
        static bool Under(double was, double now, double mark, double slack)
        {
            return was > mark && now <= mark && now > mark - slack;
        }

        void Counts(Moment m)
        {
            bool same = m.step == a.step && m.other == a.other, far = m.other == "trip" || m.other == "land";
            if (same && (far || m.step == "Coast" || m.step == "Ready"))
            {
                if (Under(a.wait, m.wait, 60, 15))
                    Add("info", "burn-60");
                if (Under(a.wait, m.wait, 10, 4))
                    Add("info", "burn-10", Rank.Say, 2);
                Ticks(a.wait, m.wait);
            }
            if (same && m.step == "Flop" && Under(a.wait, m.wait, 5, 3))
                Add("info", "flip-ready", Rank.Say, 2);
            if (!m.joined || m.stranded)
                return;
            if (Under(a.split, m.split, 10, 4))
                Add("info", "split-10", Rank.Say, 2);
            Ticks(a.split, m.split);
        }

        void Ticks(double was, double now)
        {
            for (int s = 3; s > 0; s--)
                if (Under(was, now, s, 1))
                    Add("tick", null, Rank.Tick, .3);
        }

        // ------------------------------------------------ near the ground
        void Ground(Moment m)
        {
            if (!airSaid && m.step == "Entry" && m.push > Air)
            {
                airSaid = true;
                Add("info", "entry");
            }
            if (m.step == "Flop" || m.step == "Flip" || m.step == "Burn" || m.other == "land")
                Height(m);
            else
                lowest = Passed(m.height);
            Down(m);
        }

        /// On the ground, or in the arms: the tower reports the catch a moment after the landing.
        void Down(Moment m)
        {
            if (m.caught && !a.caught)
            {
                downAt = -1;
                Add("done", "ship-caught", Rank.Say, 8);
            }
            else if (m.step == "Down" && a.step != "Down" && !m.caught)
                downAt = m.time;
            if (downAt < 0 || m.time < downAt + Arms)
                return;
            downAt = -1;
            if (m.step == "Down")
                Add("done", "touchdown", Rank.Say, 8);
        }

        /// Each height once. A fall past several at a time gives only the last.
        void Height(Moment m)
        {
            int n = Passed(m.height);
            if (n <= lowest)
                return;
            lowest = n;
            Add(null, "height-" + Heights[n - 1], Rank.Say, 1.5);
        }

        // ------------------------------------------------ docking, the Moon trip and the Moon landing
        void Others(Moment m, bool docked)
        {
            if (docked)
            {
                Add("done", "docked", Rank.Say, 8);
                return;
            }
            if (m.other != a.other)
            {
                if (m.other != "")
                    Add("on", m.other + "-on");
                else if (a.other == "land" && a.height < Landed)
                    Add("done", "touchdown", Rank.Say, 8);
                return;
            }
            if (m.other != "trip" && m.other != "land" || m.title == a.title)
                return;
            string say = Word(m.title);
            if (say != null && say != Word(a.title))
                Add(say == "in-orbit-there" ? "done" : "info", say);
        }

        static string Word(string title)
        {
            if (title.StartsWith("Burning for") || title == "Lowering the orbit")
                return "engine-burn";
            if (title.StartsWith("Braking into") || title == "Braking" || title.StartsWith("First braking"))
                return "braking-burn";
            if (title == "Correcting the course")
                return "course-burn";
            if (title.StartsWith("On the way") || title == "Coasting down")
                return "burn-complete";
            if (title == "On the landing engines")
                return "landing-engines";
            return title.StartsWith("In orbit round") ? "in-orbit-there" : null;
        }

        // ------------------------------------------------ who flies
        /// A ship that is down, in orbit, or taken over by another system needs no "you have control".
        void Hands(Moment m)
        {
            bool was = a.on || a.other != "", now = m.on || m.other != "";
            if (m.on && !a.on && m.step != "InOrbit")
                Add("on", m.step == "Ready" && a.step == "InOrbit" ? null : "autopilot-on");
            if (!was || now || cues.Exists(c => c.tone == "done") || m.step == "Down" || a.other == "leave" || m.step == "InOrbit" && a.on)
                return;
            Add("off", "your-control", Rank.Warn, 6);
        }

        // ------------------------------------------------ warnings
        void Warnings(Moment m)
        {
            bool flies = m.step != "" && m.step != "Pad" && m.step != "Down";
            Once(flies && m.joined && m.stranded, "booster-stranded", ref strandedSaid);
            Once(flies && m.tooHeavy, "too-heavy", ref heavySaid);
            Once(Lasts(flies && m.keep > 0 && m.fuel < m.keep, m.time, ref lowSince), "low-fuel", ref lowSaid);
            Once(Lasts(flies && m.warning, m.time, ref warnSince), "check-display", ref warnSaid);
            if (m.keep > 0 && m.fuel > m.keep * 1.2)
                lowSaid = false; // refueled: it may warn again
            if (m.warning)
                faultAt = m.time;
            else if (m.time > faultAt + 60)
                warnSaid = false;
        }

        void Once(bool it, string voice, ref bool said)
        {
            if (!it || said)
                return;
            said = true;
            Add("warn", voice, Rank.Warn, 10);
        }

        static bool Lasts(bool it, double time, ref double since)
        {
            if (it && since < 0)
                since = time;
            if (!it)
                since = -1;
            return it && time >= since + Hold;
        }
    }

    /// One thing at a time: warnings first, then in the order they came. What has waited too long is dropped.
    public class Line
    {
        class Item
        {
            public Cue cue;
            public double until;
        }

        readonly List<Item> items = new List<Item>();

        public void Add(Cue c, double now)
        {
            items.Add(new Item { cue = c, until = now + c.good });
        }

        public void Clear()
        {
            items.Clear();
        }

        /// A warning is waiting: it may cut off anything that isn't one.
        public bool Urgent
        {
            get { return items.Exists(i => i.cue.rank == Rank.Warn); }
        }

        public Cue Next(double now)
        {
            items.RemoveAll(i => i.until < now);
            if (items.Count == 0)
                return null;
            Item best = items[0];
            foreach (Item i in items)
                if (i.cue.rank > best.cue.rank)
                    best = i;
            items.Remove(best);
            return best.cue;
        }
    }
}
