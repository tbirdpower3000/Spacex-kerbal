// Who has the controls: one small notice that every automatic system of ours reads and writes. Each system is a plugin of its own and
// may be missing, so this file is compiled into each of them, and what they share is kept in the game's memory in plain types.
// Plain C#, no KSP. Used from the game's main thread only.
//
//   Helm.Clock = () => Time.time;             once, in Awake
//   string no = Helm.Take(notice);            before touching a control. The system that had the ship lets go first. null: go ahead
//   Helm.Tell(notice);                        at every physics step while it flies. A notice nobody renews is gone after two seconds
//   Helm.Leave(name);                         after letting go
//   Notice n = Helm.Who(ship);                who flies this ship, or null: then it is the player's
//   Helm.Say(name, gameTime, text);           one line for the player about what it does and why, with the numbers it decided on
//   List<Said> l = Helm.Lines();              the newest lines of all systems, oldest first
using System;
using System.Collections.Generic;

namespace StarshipHelm
{
    class Notice
    {
        public string name = ""; // as the player knows it: "Moon trip"
        public Guid ship;
        public string doing = ""; // "Waiting for the burn to the Mun"
        public string detail = "";
        public double next = -1; // s, game time when its next step begins; for a burn the moment the engines start. -1: nothing to wait for
        public bool burn; // that step is an engine burn
        public bool firm; // letting go now would lose the ship, so only the player may end it
        public bool force = false; // for Take: an abort, which takes the ship from a firm one too
        public Action skip; // jumps to 45 s before the next burn. null: nothing to skip now
        public Action<string> stop; // lets go at once, and says why
    }

    /// One line of what the systems say they are doing.
    struct Said
    {
        public double time; // s, game time
        public string name, text;
    }

    static class Helm
    {
        public const double Early = 45; // s before the engines start, where every skipped wait ends
        const string Key = "StarshipHelm.1", Book = "StarshipHelm.Lines.1";
        const int Most = 200; // lines kept
        const double Lasts = 2; // s a notice counts without being renewed
        public static Func<double> Clock = () => Environment.TickCount / 1000.0; // s that don't run while the game is paused

        public static Action<string> Log = s => { };

        static Dictionary<string, Dictionary<string, object>> All
        {
            get
            {
                var all = AppDomain.CurrentDomain.GetData(Key) as Dictionary<string, Dictionary<string, object>>;
                if (all == null)
                    AppDomain.CurrentDomain.SetData(Key, all = new Dictionary<string, Dictionary<string, object>>());
                return all;
            }
        }

        static Dictionary<string, object> Pack(Notice n)
        {
            return new Dictionary<string, object>
            {
                { "ship", n.ship }, { "doing", n.doing }, { "detail", n.detail }, { "next", n.next }, { "burn", n.burn }, { "firm", n.firm },
                { "skip", n.skip }, { "stop", n.stop }, { "at", Clock() },
            };
        }

        static T Get<T>(Dictionary<string, object> d, string key, T or)
        {
            object x;
            return d.TryGetValue(key, out x) && x is T ? (T)x : or;
        }

        static Notice Read(string name, Dictionary<string, object> d)
        {
            return new Notice
            {
                name = name,
                ship = Get(d, "ship", Guid.Empty),
                doing = Get(d, "doing", ""),
                detail = Get(d, "detail", ""),
                next = Get(d, "next", -1.0),
                burn = Get(d, "burn", false),
                firm = Get(d, "firm", false),
                skip = Get<Action>(d, "skip", null),
                stop = Get<Action<string>>(d, "stop", null),
            };
        }

        /// Takes the ship. Returns why not, or null.
        public static string Take(Notice n)
        {
            Notice was = Who(n.ship);
            if (was != null && was.name != n.name)
            {
                if (was.firm && !n.force)
                    return was.name + " is flying the ship and can't let go now. Stop it first.";
                Let(was, n.name + " has taken over.");
            }
            Tell(n);
            return null;
        }

        /// A system that fails while it lets go must not keep the next one, or an abort, from flying.
        static void Let(Notice was, string why)
        {
            try
            {
                if (was.stop != null)
                    was.stop(why);
            }
            catch (Exception e)
            {
                Log(was.name + " broke while it let go of the ship: " + e);
            }
            Leave(was.name);
        }

        public static void Tell(Notice n)
        {
            All[n.name] = Pack(n);
        }

        public static void Leave(string name)
        {
            All.Remove(name);
        }

        /// Whether this system still has the ship it took.
        public static bool Has(string name, Guid ship)
        {
            Notice n = Who(ship);
            return n != null && n.name == name;
        }

        public static Notice Who(Guid ship)
        {
            Notice best = null;
            double newest = -1e99, now = Clock();
            foreach (KeyValuePair<string, Dictionary<string, object>> e in All)
            {
                double at = Get(e.Value, "at", -1e99);
                if (Get(e.Value, "ship", Guid.Empty) != ship || now - at > Lasts || at > now + Lasts || at <= newest)
                    continue;
                newest = at;
                best = Read(e.Key, e.Value);
            }
            return best;
        }

        // ---- what they say
        static List<object[]> Pages
        {
            get
            {
                var l = AppDomain.CurrentDomain.GetData(Book) as List<object[]>;
                if (l == null)
                    AppDomain.CurrentDomain.SetData(Book, l = new List<object[]>());
                return l;
            }
        }

        /// The same line twice in a row from one system is kept once. Going back in time, as in loading an older save, drops what hasn't
        /// happened yet.
        public static void Say(string name, double time, string text)
        {
            List<object[]> l = Pages;
            l.RemoveAll(x => (double)x[0] > time + 1);
            int last = l.FindLastIndex(x => (string)x[1] == name);
            if (last >= 0 && (string)l[last][2] == text)
                return;
            l.Add(new object[] { time, name, text });
            if (l.Count > Most)
                l.RemoveAt(0);
        }

        public static List<Said> Lines()
        {
            return Pages.ConvertAll(x => new Said { time = (double)x[0], name = (string)x[1], text = (string)x[2] });
        }

        /// One line for a display: "Moon trip: waiting to burn, 12 min left".
        public static string Line(Notice n, double now)
        {
            if (n.next <= now)
                return n.doing.Length == 0 ? n.name : n.name + ": " + Low(n.doing);
            return n.name + ": " + (n.burn ? "waiting to burn, " + Long(n.next - now) + " left" : Low(n.doing) + ", next step in " + Long(n.next - now));
        }

        static string Low(string s)
        {
            return s.Length < 2 || char.IsUpper(s[1]) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        public static string Long(double s)
        {
            if (s < 90)
                return Math.Max(0, s).ToString("F0") + " s";
            if (s < 5400)
                return (s / 60).ToString("F0") + " min";
            return s < 172800 ? (s / 3600).ToString("F0") + " h" : (s / 86400).ToString("F0") + " days";
        }

        /// The words for the button.
        public static string SkipWord(Notice n)
        {
            return n.burn ? "Skip to the burn" : "Skip ahead";
        }
    }

    /// One system's waits: when to run time fast and when to leave it alone. Time runs fast once for each wait, so the player can stop it
    /// and look around. The button then skips the rest, through every check on the way, until the engines run.
    class Waits
    {
        const double Short = 15; // s, too short to skip
        const double Same = 50; // s the end of a wait may move and still be the same wait
        const double Calm = 3; // s of normal time that mean the player stopped it: KSP's own slowing down is shorter
        const double Retry = 5; // s: KSP wouldn't run time fast then, as just after a burn, so ask again
        double to = -1, ran = -1e9, asked;
        bool went; // it ran fast in this wait
        public bool pressed;

        public void Clear()
        {
            to = -1;
            pressed = false;
        }

        /// The button, or the switch turned on again in the middle of a wait.
        public void Press()
        {
            pressed = true;
            to = -1;
        }

        public void Burning()
        {
            pressed = false;
        }

        /// Whether there is something for the button to do.
        public bool Offer(double now, double until, int rate)
        {
            return until - now > Short && rate == 0;
        }

        /// Whether to start running time fast now. real: s of the player's own time.
        public bool Go(double now, double until, double real, int rate, bool auto)
        {
            if (rate > 0)
            {
                ran = real;
                went = true;
            }
            if (rate > 0 || until - now <= Short)
                return false;
            bool done = to > 0 && Math.Abs(until - to) < Same && (went || real < asked + Retry);
            if (done && pressed && real > ran + Calm && until - now > 2 * Short)
                pressed = false;
            if (done || !auto && !pressed)
                return false;
            to = until;
            ran = asked = real;
            went = false;
            return true;
        }
    }
}
