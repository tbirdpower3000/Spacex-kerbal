// The rules of failure practice: what is broken, when a surprise comes, and how the flight ended. No KSP in here, so
// Test.cs can check it.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace StarshipFailures
{
    public enum Kind
    {
        Engine, // one of Starship's six
        Nozzle, // one of Super Heavy's 33, all in one part
        Flap,
    }

    /// Something that is broken now. Kept in the saved game, so loading a save puts back what was broken in it.
    public class Break
    {
        public uint part; // KSP's number for the part
        public Kind kind;
        public int index; // which of the 33 nozzles
        public string name = ""; // as shown to the person
        public bool steered = true; // the flap was steering before it stuck
        public float was; // the flap's "Fold when off" before it stuck, degrees
        public float stuck; // where it is stuck, degrees

        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        public bool Same(uint p, Kind k, int i)
        {
            return part == p && kind == k && index == i;
        }

        public string Write()
        {
            return string.Join(
                "|",
                new[]
                {
                    part.ToString(C),
                    ((int)kind).ToString(C),
                    index.ToString(C),
                    steered ? "1" : "0",
                    was.ToString("R", C),
                    stuck.ToString("R", C),
                    name.Replace("|", " "),
                }
            );
        }

        /// Null if the text isn't one of ours.
        public static Break Read(string text)
        {
            string[] a = (text ?? "").Split('|');
            var b = new Break();
            int k;
            if (a.Length != 7 || !uint.TryParse(a[0], NumberStyles.Integer, C, out b.part))
                return null;
            if (!int.TryParse(a[1], NumberStyles.Integer, C, out k) || k < 0 || k > 2)
                return null;
            if (!int.TryParse(a[2], NumberStyles.Integer, C, out b.index))
                return null;
            if (!float.TryParse(a[4], NumberStyles.Float, C, out b.was) || !float.TryParse(a[5], NumberStyles.Float, C, out b.stuck))
                return null;
            b.kind = (Kind)k;
            b.steered = a[3] == "1";
            b.name = a[6];
            return b;
        }
    }

    public static class Nozzles
    {
        /// Each nozzle's share of a set's thrust once some are dead. The others keep exactly the push they had, so the
        /// set's fuel flow has to go down to "left" times what it was.
        public static float[] Shares(float[] was, bool[] dead, out float left)
        {
            float all = 0,
                alive = 0;
            for (int i = 0; i < was.Length; i++)
            {
                all += was[i];
                alive += dead[i] ? 0 : was[i];
            }
            left = all > 0 ? alive / all : 0;
            var now = new float[was.Length];
            for (int i = 0; i < was.Length; i++)
                now[i] = dead[i] || left <= 0 ? 0 : was[i] / left;
            return now;
        }

        /// The ring a nozzle is in: 3 in the center, then 10, then 20.
        public static string Ring(int i)
        {
            return i < 3 ? "center engine"
                : i < 13 ? "middle-ring engine"
                : "outer-ring engine";
        }

        /// The first nozzle of that ring that still works, or -1.
        public static int Next(int from, int to, Func<int, bool> dead)
        {
            for (int i = from; i < to; i++)
                if (!dead(i))
                    return i;
            return -1;
        }
    }

    /// Landing engines that won't light: chosen beforehand, they fail when Super Heavy lights its landing burn. The burn
    /// back uses the same 13 engines, high up and not falling, so that one is left alone.
    public static class NoLight
    {
        public const int Most = 8; // of the 13
        public const double Under = 35000; // m above the ground
        public const double Falling = 60; // m/s

        public static bool Now(bool lit, double height, double up)
        {
            return lit && height < Under && up < -Falling;
        }

        /// Which of the 13 fail: n different ones, by chance, that still worked.
        public static List<int> Pick(int n, Random dice, Func<int, bool> dead)
        {
            var can = new List<int>();
            for (int i = 0; i < 13; i++)
                if (!dead(i))
                    can.Add(i);
            while (can.Count > Math.Max(0, n))
                can.RemoveAt(dice.Next(can.Count));
            return can;
        }

        /// From a saved game: 0 if it makes no sense.
        public static int Read(string text)
        {
            int n;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 0 && n <= Most ? n : 0;
        }
    }

    /// One failure at a moment nobody knows. The clock only runs while the chosen part is in use, so an engine fails in a
    /// burn and a flap in the air.
    public class Surprise
    {
        public const double Soonest = 5; // s of use
        public const double Latest = 60; // s of use
        public bool armed;
        double left; // s of use still to go

        public void Arm(Random dice)
        {
            armed = true;
            left = Soonest + (Latest - Soonest) * dice.NextDouble();
        }

        /// True once, when it breaks.
        public bool Tick(double dt, bool inUse)
        {
            if (!armed || !inUse || dt <= 0)
                return false;
            left -= dt;
            if (left > 0)
                return false;
            armed = false;
            return true;
        }
    }

    /// Watches a ship after something broke and says how it ended.
    public class Outcome
    {
        const double Rest = 5; // s it has to keep still
        double still; // s it has kept still
        int parts = -1;
        public string said = ""; // the verdict; empty: still flying

        /// speed over the ground in m/s, height above the ground in m. Returns true when there is a new verdict.
        /// "parts" may go down by staging, so only a big loss without staging counts as a crash.
        public bool Look(double dt, bool exists, int count, bool staged, double speed, double height, bool landed)
        {
            if (said != "")
                return false;
            if (!exists)
                return Say("was destroyed");
            if (parts > 0 && !staged && count < .7 * parts)
                return Say("broke up");
            parts = count;
            still = speed < .3 && height < 300 ? still + dt : 0;
            if (still < Rest)
                return false;
            return Say(landed ? "is down and in one piece" : "was caught by the tower");
        }

        bool Say(string s)
        {
            said = s;
            return true;
        }
    }

    public static class Words
    {
        public static string Waiting(int n)
        {
            return n > 0 ? " " + n + " landing engines won't light." : "";
        }

        public static string List(List<Break> all)
        {
            var names = new List<string>();
            foreach (Break b in all)
                names.Add(b.name);
            return names.Count == 0 ? "nothing broken" : string.Join(", ", names.ToArray());
        }
    }
}
