// The five things a space agency also watches: fuel margin, engine health, pointing, load on the crew, and drift from the planned path.
// Sums and words only, no game in here. Reader.cs fills in the readings. A reading that isn't there is NaN, and stays empty in the recording.
using System;
using System.Collections.Generic;
using System.Linq;
namespace StarshipMeasure {
/// One engine, or one of Super Heavy's nozzles.
public struct Engine {
    public string name;
    public double push;  // now, kN
    public double ought; // what it should give at this throttle, in this air, kN
    public double Share { get { return ought > 1 ? 100 * push / ought : double.NaN; } }
}
/// How long the ship has been above a load. KSP's reading jumps for single steps, so it is averaged over a quarter of a second first.
public class Load {
    public const double Smooth = .25;
    public static readonly double[] Levels = { 3, 4 };
    public readonly double[] above = new double[Levels.Length]; // s
    public double most, now;
    bool begun;
    public void Step(double g, double dt) {
        if (double.IsNaN(g) || dt <= 0 || dt > 1)
            return;
        now = begun ? now + (g - now) * Math.Min(1, dt / Smooth) : g;
        begun = true;
        most = Math.Max(most, now);
        for (int i = 0; i < Levels.Length; i++)
            if (now > Levels[i])
                above[i] += dt;
    }
}
public class Systems {
    const double No = double.NaN;
    public const string Head = "need_t,left_t,margin_t,margin_ms,engines_on,engines_bad,push_pct,engine_pct,felt_push_pct,leak_ts,off_aim_deg,turn_degs,"
                               + "g_nose,g_belly,over_3g_s,over_4g_s,drift_up_m,drift_right_m,drift_ahead_m,will_miss_m";
    public const double Weak = 90; // %: an engine that gives less than this counts as bad. Our own choice, the same as the autopilot's warning
    // fuel
    public double need = No;    // t, for the way home, or for the booster's while it is attached
    public double left = No;    // t, what will be there when it is needed
    public double weight = No;  // t, of the ship at that moment
    public double exhaust = No; // m/s
    public bool booster;        // the fuel is Super Heavy's
    // engines
    public List<Engine> engines = new List<Engine>();
    public double felt = No; // % of the push that the ship's own motion shows
    public double leak = No; // t/s
    // pointing
    public double off = No, turn = No; // degrees from where the autopilot wants the nose, and degrees a second
    // crew
    public double nose = No, belly = No; // load along the nose, and towards the heat shield's side, g
    public Load load = new Load();
    // path
    public double up = No, right = No, ahead = No; // from the planned place at this second, m
    public double miss = No;                       // where it will come down, from where it should, m

    public double Margin { get { return left - need; } }
    /// The margin as a change of speed: what an agency calls delta-v margin. Below zero: what is missing.
    public double Speed { get { return Change(exhaust, weight, Margin); } }
    public static double Change(double exhaust, double weight, double fuel) {
        if (double.IsNaN(exhaust + weight + fuel) || weight <= 0 || fuel >= weight)
            return No;
        return fuel >= 0 ? exhaust * Math.Log(weight / (weight - fuel)) : -exhaust * Math.Log((weight - fuel) / weight);
    }
    IEnumerable<Engine> Asked { get { return engines.Where(e => e.ought > 1); } }
    public int On { get { return Asked.Count(); } }
    public int Bad { get { return Asked.Count(e => e.Share < Weak); } }
    public double Push {
        get {
            double ought = Asked.Sum(e => e.ought);
            return ought > 1 ? 100 * Asked.Sum(e => e.push) / ought : No;
        }
    }
    /// Every engine's share in one cell, in the order of the note "engines": 100 100 0. A dash is an engine that isn't asked to burn.
    public string Each { get { return string.Join(" ", engines.Select(e => e.ought > 1 ? Landing.N(e.Share, "F0") : "-").ToArray()); } }
    public string Names { get { return string.Join("; ", engines.Select(e => e.name).ToArray()); } }
    public string Row() {
        Func<double, string, string> N = Landing.N;
        return string.Join(",", new[] { N(need, "F1"), N(left, "F1"), N(Margin, "F1"), N(Speed, "F0"), On.ToString(), Bad.ToString(), N(Push, "F1"), Each,
                                        N(felt, "F1"), N(leak, "F2"), N(off, "F2"), N(turn, "F2"), N(nose, "F2"), N(belly, "F2"),
                                        N(load.above[0], "F1"), N(load.above[1], "F1"), N(up, "F0"), N(right, "F0"), N(ahead, "F0"), N(miss, "F0") });
    }
    // ---- in words, for the panel
    static string T(double x) { return Math.Abs(x) < 9.95 ? Math.Abs(x).ToString("F1") : Math.Abs(x).ToString("F0"); }
    static string Side(double x, string plus, string minus) { return Say.M(Math.Abs(x)) + " " + (x < 0 ? minus : plus); }
    public string Fuel() {
        string what = booster ? "Super Heavy's way home" : "the way home";
        if (double.IsNaN(Margin))
            return "Fuel: no figure for the way home now.";
        string speed = double.IsNaN(Speed) ? "" : " (worth " + Math.Abs(Speed).ToString("F0") + " m/s)";
        string amount = "Fuel: " + T(Margin) + " t ";
        return amount + (Margin < 0 ? "short for " + what : "more than " + what + " needs") + speed + ".";
    }
    public string Engines() {
        string drip = leak > 0 ? " Losing " + leak.ToString("F1") + " t a second." : "";
        if (On == 0)
            return "Engines: off." + drip;
        string some = Bad + " of " + On + (Bad == 1 ? " gives less than it should" : " give less than they should");
        string bad = Bad == 0 ? "all " + On + " give their push" : some;
        return "Engines: " + bad + ", " + Push.ToString("F0") + " % together." + drip;
    }
    public string Pointing() {
        string spin = double.IsNaN(turn) ? "" : " Turning " + turn.ToString("F1") + "° a second.";
        return (double.IsNaN(off) ? "Nose: nothing to point at now." : "Nose: " + off.ToString("F1") + "° from where it should point.") + spin;
    }
    public string Crew() {
        string long3 = load.above[0] < .05 ? "never over 3 g" : load.above[0].ToString("F0") + " s over 3 g, " + load.above[1].ToString("F0") + " s over 4 g";
        return "Load: " + load.now.ToString("F1") + " g, most " + load.most.ToString("F1") + " g, " + long3 + ".";
    }
    public string Path() {
        if (!double.IsNaN(miss))
            return "Path: will come down " + Say.M(miss) + " from its aim.";
        if (double.IsNaN(up))
            return "Path: no plan to compare with now.";
        return "Path: " + Side(up, "above", "below") + " the plan, " + Side(right, "right", "left") + ", " + Side(ahead, "ahead", "behind") + ".";
    }
}
}
