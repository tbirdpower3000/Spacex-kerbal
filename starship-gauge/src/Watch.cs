// When to save, and which old saves to clear away. Plain rules, no KSP.
using System;
using System.Collections.Generic;

namespace StarshipGauge
{
    /// What the rules look at, read from the game a few times a second.
    public class Look
    {
        public string ship = ""; // which ship this is
        public double time; // s of real time since the flight scene opened
        public double height; // above sea level, m
        public double ground; // above the ground, m
        public double climb; // m/s, up
        public double low; // lowest point of the path, m
        public double air; // where the air ends, m; 0: none
        public double radius; // of the world, m
        public double gravity; // m/s2
        public double toAir = -1; // s until it meets the air; below 0: it won't
        public bool landed;
        public bool docking; // the docking autopilot is flying
        public bool auto; // Starship's autopilot switch is on
        public bool orbiting;
        public string near = ""; // a ship with a port that fits; empty: none
        public double gap = 1e9; // how far off it is, m
        public double closing; // speed between the two, m/s
    }

    public enum Risk
    {
        None,
        Docking,
        Home,
        Entry,
        Landing,
    }

    public class Watch
    {
        const double Fresh = 6; // s after the scene opens in which nothing is saved: it may have just been loaded from such a save
        string ship;
        bool docking,
            home,
            entry,
            landing,
            close;
        string far = ""; // the other ship that was seen far enough off
        double saved = -1e9;

        public static string Name(Risk k)
        {
            return k == Risk.Docking ? "before docking" : k == Risk.Home ? "before coming home" : k == Risk.Entry ? "before entry" : "before landing";
        }

        /// The risky step that is about to start, once for each. None: nothing new.
        public Risk Go(Look s)
        {
            bool quiet = s.time < Fresh;
            if (s.ship != ship)
            {
                ship = s.ship; // another ship: what it is already doing isn't new
                quiet = true;
                docking = home = entry = landing = close = false;
                far = "";
            }
            Risk k = Risk.None;
            if (Landing(s))
                k = Risk.Landing;
            if (Entry(s))
                k = Risk.Entry;
            // in orbit the switch only goes on when Fly home is pressed; after an automatic launch it is already on
            if (Rise(ref home, s.auto) && s.orbiting)
                k = Risk.Home;
            if (Docking(s))
                k = Risk.Docking;
            if (quiet || k == Risk.None)
                return Risk.None;
            saved = s.time;
            return k;
        }

        static bool Rise(ref bool was, bool now)
        {
            bool up = now && !was;
            was = now;
            return up;
        }

        bool Docking(Look s)
        {
            bool start = Rise(ref docking, s.docking);
            if (s.near == "" || s.gap > 600)
                close = false;
            if (s.near != "" && s.gap > 400)
                far = s.near;
            // the last stretch, by hand or not. Only after it was seen further off, so undocking doesn't count
            if (!close && s.near != "" && far == s.near && s.gap < 300 && s.closing < 20)
            {
                close = true;
                far = "";
                if (s.time - saved > 60)
                    start = true;
            }
            return start;
        }

        bool Entry(Look s)
        {
            if (s.air <= 0 || s.landed || s.climb > 0 && s.height < s.air || s.height > s.air && s.toAir < 0)
            {
                entry = false;
                return false;
            }
            bool now = s.climb < 0 && (s.height > s.air ? s.toAir >= 0 && s.toAir < 55 : s.height > .6 * s.air);
            if (!now || entry)
                return false;
            entry = true;
            return true;
        }

        bool Landing(Look s)
        {
            if (s.landed)
            {
                landing = false;
                return false;
            }
            double top = s.air > 0 ? 12000 : Math.Max(15000, .06 * s.radius);
            if (s.ground > 1.6 * top)
                landing = false;
            if (landing || s.climb > -5 || s.ground < 200 || s.low > (s.air > 0 ? 0 : .8 * top))
                return false;
            // seconds to the ground if nothing is done
            double w = -s.climb,
                g = s.air > 0 && s.height < s.air ? 0 : s.gravity,
                t = g > 0 ? (Math.Sqrt(w * w + 2 * g * s.ground) - w) / g : s.ground / w;
            if (s.air > 0 ? s.ground < top && t < 60 : s.ground < top || t < 90)
            {
                landing = true;
                return true;
            }
            return false;
        }
    }

    /// The list of saves this plugin made, so that it only ever deletes its own.
    public class Shelf
    {
        public const int Keep = 3; // of each kind for each ship, in each saved game
        const double Again = 300; // s of game time

        public class Item
        {
            public string folder, file;
            public Risk kind;
            public double at; // game time, s
            public long stamp; // when the file was last written: if that changed, someone saved over it and it isn't ours any more
        }

        public readonly List<Item> items = new List<Item>();

        /// A file name nobody uses yet.
        public static string Name(Risk kind, string ship, string when, Func<string, bool> taken)
        {
            string s = "";
            foreach (char c in ship)
                s += char.IsLetterOrDigit(c) || c == ' ' || c == '-' ? c : ' ';
            s = System.Text.RegularExpressions.Regex.Replace(s, " +", " ").Trim();
            if (s.Length > 40)
                s = s.Substring(0, 40).Trim();
            string name = Plain("Auto " + Watch.Name(kind) + ", " + (s == "" ? "ship" : s) + ", " + when.Replace(",", "")),
                a = name;
            for (int i = 2; taken(a); i++)
                a = name + " (" + i + ")";
            return a;
        }

        /// A file name KSP can load again. Its load window cuts a name at the last dot, twice, and then looks for a file that
        /// isn't there. It also bans the signs its own save window turns down. So only these signs are let through.
        public static string Plain(string name)
        {
            string s = "";
            foreach (char c in System.Text.RegularExpressions.Regex.Replace(name, @"(\d)[.:](\d)", "$1h$2"))
                s += char.IsLetterOrDigit(c) || " -,()".IndexOf(c) >= 0 ? c : ' ';
            return System.Text.RegularExpressions.Regex.Replace(s, " +", " ").Trim();
        }

        /// The part of the name that says what for and which ship. Ship names have no comma: see Name.
        static string Of(string file)
        {
            int k = file.LastIndexOf(", ");
            return k < 0 ? file : file.Substring(0, k);
        }

        /// Fly home pressed again a moment after such a save, or after loading it: a second one would be the same,
        /// and would push out an older one that may still be needed.
        public bool Same(string folder, Risk kind, string file, double at)
        {
            return kind == Risk.Home && items.Exists(x => x.folder == folder && x.kind == kind && Of(x.file) == Of(file) && x.at > 0 && at >= x.at - 1 && at - x.at < Again);
        }

        /// Takes saves with a name KSP can't load off the list, for renaming. They are never cleared away after that.
        public List<Item> Broken()
        {
            var bad = items.FindAll(x => Plain(x.file) != x.file);
            items.RemoveAll(x => bad.Contains(x));
            return bad;
        }

        /// Adds a save and returns the old ones to delete.
        public List<Item> Add(Item it)
        {
            items.Add(it);
            var mine = items.FindAll(x => x.folder == it.folder && x.kind == it.kind && Of(x.file) == Of(it.file));
            var old = mine.GetRange(0, Math.Max(0, mine.Count - Keep));
            items.RemoveAll(x => old.Contains(x));
            return old;
        }

        public string Write()
        {
            var b = new System.Text.StringBuilder();
            foreach (Item i in items)
                b.Append((int)i.kind).Append('|').Append(i.stamp).Append('|').Append(i.folder).Append('|').Append(i.file).Append('|').Append(i.at.ToString("F0", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            return b.ToString();
        }

        public void Read(string text)
        {
            items.Clear();
            foreach (string line in text.Split('\n'))
            {
                string[] a = line.TrimEnd('\r').Split('|');
                int k;
                long t;
                double at = 0;
                if ((a.Length == 4 || a.Length == 5 && double.TryParse(a[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out at)) && int.TryParse(a[0], out k) && k > 0 && k < 5 && long.TryParse(a[1], out t) && a[3].StartsWith("Auto before ") && a[3].IndexOfAny(new[] { '/', '\\' }) < 0 && a[2].IndexOfAny(new[] { '/', '\\' }) < 0 && a[2] != "" && a[2] != "..")
                    items.Add(new Item { kind = (Risk)k, stamp = t, folder = a[2], file = a[3], at = at });
            }
        }
    }
}
