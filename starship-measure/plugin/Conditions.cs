// Notes what each flight was flown with, beside its recording, so that flights can be compared fairly: load, place, builds, settings, time warp,
// failures. One line per fact: seconds since liftoff, game time, what, value. The names are the columns of library/conditions.csv.
// It only reads. Craft names and the titles of saves stay on this computer: library.py keeps only the kind of save.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
namespace StarshipMeasure {
/// The notes of one flight: a line whenever a value is new or has changed, written at once, so that a crash loses nothing.
public class Notes {
    public const string Head = "t_s,ut,what,value";
    readonly string path;
    readonly Dictionary<string, string> last = new Dictionary<string, string>();
    public Notes(string path) {
        this.path = path;
        File.WriteAllText(path, Head + "\n");
    }
    public void Say(Vessel v, string what, string value) {
        string was;
        if (string.IsNullOrEmpty(value) || last.TryGetValue(what, out was) && was == value)
            return;
        last[what] = value;
        File.AppendAllText(path, NoteText.Line(v.missionTime, Planetarium.GetUniversalTime(), what, value) + "\n");
    }
    public void Say(Vessel v, string what, double value, string f) { Say(v, what, Landing.N(value, f)); }
}
public class Conditions {
    static readonly string[] ours = { "Starship", "Starbase", "Starlab", "Station", "WheelStation", "F104" };
    readonly List<KeyValuePair<string, string>> builds = new List<KeyValuePair<string, string>>();
    readonly HashSet<string> broken = new HashSet<string>();
    string mods = "none";
    Notes notes;
    bool orbit, same;
    float next;
    static bool Ours(string folder) { return ours.Any(o => folder.StartsWith(o, StringComparison.Ordinal)); }
    /// Once, when the game has started: the fingerprints of our plugins and the names of the other mods.
    public void Look(string data, Func<string, string> mark) {
        var all = Directory.GetDirectories(data).Select(d => new DirectoryInfo(d)).ToList();
        foreach (var d in all.Where(d => Ours(d.Name)))
            foreach (var f in d.GetFiles("*.dll", SearchOption.AllDirectories))
                builds.Add(new KeyValuePair<string, string>(f.Name, mark(f.FullName)));
        var other = all.Select(d => d.Name).Where(n => !Ours(n) && !n.StartsWith("Squad", StringComparison.Ordinal)).OrderBy(n => n).ToArray();
        if (other.Length > 0)
            mods = string.Join("; ", other);
    }
    /// Another scene: failures are told again when it loads, and the first recording in it says where it came from.
    public void Leave() {
        broken.Clear();
        notes = null;
        same = false;
    }
    public void Open(string path, Vessel v) {
        notes = new Notes(path);
        orbit = false;
        Load(v);
        Game(v);
        foreach (var b in builds)
            notes.Say(v, "build " + b.Key, b.Value);
        foreach (string b in broken)
            notes.Say(v, "broke", b);
        From(v);
        same = true;
    }
    public void Close() { notes = null; }
    // ---- at the start
    void Load(Vessel v) {
        double ship = 0, booster = 0, mass = 0;
        bool four = false;
        float push = 100;
        foreach (var p in v.parts) {
            string n = p.partInfo == null ? "" : p.partInfo.name;
            four |= n.StartsWith("StarshipV4.", StringComparison.Ordinal);
            double fuel = Recorder.Fuel(p);
            if (n.Contains(".boost"))
                booster += fuel;
            else
                ship += fuel;
            mass += p.mass + p.GetResourceMass();
            foreach (var e in p.FindModulesImplementing<ModuleEngines>())
                push = Mathf.Min(push, e.thrustPercentage);
        }
        if (v.parts.Any(Recorder.Own))
            notes.Say(v, "version", four ? "V4" : "V3");
        notes.Say(v, "start_mass_t", mass, "F1");
        notes.Say(v, "booster_fuel_t", booster, "F1");
        notes.Say(v, "ship_fuel_t", ship, "F1");
        notes.Say(v, "engine_limit_pct", push, "F0");
        notes.Say(v, "crew", v.GetCrewCount(), "F0");
        notes.Say(v, "other_ship", FlightGlobals.fetch.VesselTarget == null ? "none" : "yes");
    }
    void Game(Vessel v) {
        var on = new[] { new { name = "infinite fuel", yes = CheatOptions.InfinitePropellant },
                         new { name = "infinite electricity", yes = CheatOptions.InfiniteElectricity },
                         new { name = "no crash damage", yes = CheatOptions.NoCrashDamage },
                         new { name = "unbreakable joints", yes = CheatOptions.UnbreakableJoints },
                         new { name = "no heat limit", yes = CheatOptions.IgnoreMaxTemperature } };
        string cheats = string.Join("; ", on.Where(c => c.yes).Select(c => c.name).ToArray());
        notes.Say(v, "cheats", cheats == "" ? "none" : cheats);
        notes.Say(v, "reentry_heat", HighLogic.CurrentGame.Parameters.Difficulty.ReentryHeatScale, "G3");
        notes.Say(v, "drag_setting", PhysicsGlobals.DragMultiplier, "G3");
        notes.Say(v, "game_mode", HighLogic.CurrentGame.Mode.ToString().ToLowerInvariant());
        notes.Say(v, "ksp_version", Versioning.version_major + "." + Versioning.version_minor + "." + Versioning.Revision);
        notes.Say(v, "other_mods", mods);
    }
    void From(Vessel v) {
        if (v.missionTime < 15)
            notes.Say(v, "started_from", "launch");
        else if (same)
            notes.Say(v, "started_from", "same flight");
        else if (FlightDriver.StartupBehaviour == FlightDriver.StartupBehaviours.RESUME_SAVED_FILE)
            notes.Say(v, "save", FlightDriver.StateFileToLoad);
        notes.Say(v, "site", v.launchedFrom);
    }
    // ---- while it flies
    /// The engines in the order of the column engine_pct, again whenever that changes.
    public void Engines(Vessel v, string names) {
        if (notes != null)
            notes.Say(v, "engines", names);
    }
    public void Watch(Vessel v) {
        var w = TimeWarp.fetch;
        if (notes == null || w == null || Time.unscaledTime < next)
            return;
        next = Time.unscaledTime + .25f;
        bool rails = TimeWarp.WarpMode == TimeWarp.Modes.HIGH;
        var rates = rails ? w.warpRates : w.physicsWarpRates;
        int i = TimeWarp.CurrentRateIndex;
        if (i > 0 && i < rates.Length)
            notes.Say(v, rails ? "warp" : "physics warp", rates[i], "G6");
        notes.Say(v, "situation", v.situation.ToString().ToLowerInvariant());
        if (orbit || v.orbit == null || v.ctrlState.mainThrottle > 0 || v.orbit.PeA < v.mainBody.atmosphereDepth * .9 || v.orbit.eccentricity >= 1)
            return;
        orbit = true;
        notes.Say(v, "orbit_high_km", v.orbit.ApA / 1000, "F1");
        notes.Say(v, "orbit_low_km", v.orbit.PeA / 1000, "F1");
    }
    /// What failure practice says in the log: "broke <engine or flap> on <craft> at ...", "mended <...>", "broken in this save: ...".
    public void Heard(string line, Vessel v) {
        string name = NoteText.Broke(line);
        if (line.StartsWith("mended ", StringComparison.Ordinal))
            broken.Remove(line.Substring(7));
        if (name == null || !broken.Add(name) || notes == null || v == null)
            return;
        notes.Say(v, "broke", name);
    }
}
}
