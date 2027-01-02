// Records every flight of our craft and keeps score: how close to the target it came down (accuracy) and how alike the landings are (precision).
// It only watches. It never touches the controls, the craft or the saved game. Unofficial, fan-made, needs no other mods.
// It learns the target and the catch from the autopilot's own lines in the log, so neither plugin needs the other.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using KSP.UI.Screens;
namespace StarshipMeasure {
[KSPAddon(KSPAddon.Startup.MainMenu, true)]
public class Recorder : MonoBehaviour {
    class Eye {
        public Vessel v;
        public string role;
        public int parts = -1;
        public double high, alt, fromLat = double.NaN, fromLon, ground, vy, side, lean, lat, lon, fuel, t;
        public bool air, done, inAir, whole = true;
        public int had;
        public Landing wait;
        public double until;
    }
    readonly Dictionary<Guid, Eye> eyes = new Dictionary<Guid, Eye>();
    readonly List<Landing> landings = new List<Landing>();
    Dictionary<string, Track> real = new Dictionary<string, Track>();
    List<Group> groups = new List<Group>();
    string root;
    StreamWriter file;
    Guid fileFor;
    readonly Conditions conditions = new Conditions();
    readonly Takes takes = new Takes();
    readonly Reader reader = new Reader();
    Systems seen = new Systems(); // the last reading, for the panel
    float look;
    bool leaving, hidden, open, auto, broken;
    ApplicationLauncherButton button;
    Texture2D icon;
    Rect box = new Rect(60, 220, 380, 10);
    GUIStyle big, text, head;
    double homeLat = double.NaN, homeLon, spotLat = double.NaN, spotLon;
    string spotName = "";
    bool tower, goingHome;
    static void Log(string s) { Debug.Log("[StarshipMeasure] " + s); }
    void Start() {
        DontDestroyOnLoad(gameObject);
        root = KSPUtil.ApplicationRootPath + "GameData/StarshipMeasure/";
        try {
            Directory.CreateDirectory(root + "PluginData/flights");
            Directory.CreateDirectory(root + "PluginData/notes");
            if (File.Exists(root + "PluginData/landings.csv"))
                foreach (var l in File.ReadAllLines(root + "PluginData/landings.csv")) {
                    var x = Landing.Read(l);
                    if (x != null)
                        landings.Add(x);
                }
            if (landings.Count > 0 && File.ReadAllLines(root + "PluginData/landings.csv")[0] != Landing.Head)
                File.WriteAllLines(root + "PluginData/landings.csv", new[] { Landing.Head }.Concat(landings.Select(l => l.ToString())).ToArray());
            if (File.Exists(root + "PluginData/flight16.csv"))
                real = Track.Load(File.ReadAllLines(root + "PluginData/flight16.csv"));
        } catch (Exception e) {
            Log("can't use its folder: " + e.Message);
        }
        Builds();
        groups = Group.All(landings);
        Application.logMessageReceived += Heard;
        GameEvents.onGameSceneLoadRequested.Add(Leaving);
        GameEvents.onLevelWasLoaded.Add(Arrived);
        GameEvents.onVesselWillDestroy.Add(Gone);
        GameEvents.onVesselRecovered.Add(Recovered);
        GameEvents.onHideUI.Add(Hide);
        GameEvents.onShowUI.Add(Unhide);
        GameEvents.onGUIApplicationLauncherReady.Add(Button);
        Button();
        Log("ready, " + landings.Count + " landings on record, Flight 16 " + (real.Count > 0 ? "loaded" : "missing"));
    }
    /// Which build of our plugins flew: a line in builds.csv whenever one changes, so a flight's score can be tied to it.
    void Builds() {
        try {
            string data = KSPUtil.ApplicationRootPath + "GameData/";
            conditions.Look(data, Mark);
            var L = new[] { "StarshipV3/Plugins/StarshipV3.dll", "StarshipV3/Plugins/StarshipAutopilot.dll", "StarshipMeasure/Plugins/StarshipMeasure.dll" };
            string p = root + "PluginData/builds.csv", now = string.Join(",", L.Select(n => Mark(data + n)).ToArray());
            var old = File.Exists(p) ? File.ReadAllLines(p) : new string[0];
            if (old.Length == 0)
                File.WriteAllText(p, "when,ship,autopilot,recorder\n");
            if (old.Length < 2 || !old[old.Length - 1].EndsWith("," + now))
                File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "," + now + "\n");
        } catch (Exception e) {
            Log("can't note the builds: " + e.Message);
        }
    }
    /// The fingerprint of a file: the first 12 characters of its SHA-256.
    static string Mark(string f) {
        if (!File.Exists(f))
            return "";
        using (var h = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(f))).Replace("-", "").Substring(0, 12).ToLowerInvariant();
    }
    void Hide() { hidden = true; }
    void Unhide() { hidden = false; }
    void Leaving(GameScenes s) {
        leaving = true;
        Close();
        takes.Clear();
        reader.Clear();
        seen = new Systems();
        foreach (var e in eyes.Values)
            if (e.wait != null)
                Keep(e);
        eyes.Clear();
        conditions.Leave();
    }
    void Arrived(GameScenes s) {
        leaving = false;
        broken = false; // a fault in one flight must not cost the next one
        auto = false;
        goingHome = false;
    }
    void Recovered(ProtoVessel p, bool quick) { eyes.Remove(p.vesselID); }
    void Button() {
        if (button != null || ApplicationLauncher.Instance == null)
            return;
        if (icon == null) {
            icon = new Texture2D(38, 38, TextureFormat.ARGB32, false);
            for (int x = 0; x < 38; x++)
                for (int y = 0; y < 38; y++) {
                    float r = Mathf.Sqrt((x - 18.5f) * (x - 18.5f) + (y - 18.5f) * (y - 18.5f));
                    bool on = r < 3.5f || r > 8 && r < 10.5f || r > 14.5f && r < 17;
                    icon.SetPixel(x, y, on ? new Color(.36f, .84f, .75f) : new Color(0, 0, 0, 0));
                }
            icon.Apply();
        }
        button = ApplicationLauncher.Instance.AddModApplication(
            () => open = true, () => open = false, null, null, null, null,
            ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW | ApplicationLauncher.AppScenes.SPACECENTER, icon);
    }
    // ---- what the autopilot says
    void Heard(string s, string stack, LogType type) {
        if (s == null || !s.StartsWith("[Starship", StringComparison.Ordinal))
            return;
        try {
            if (s.StartsWith("[StarshipFailures] ", StringComparison.Ordinal))
                conditions.Heard(s.Substring(19), HighLogic.LoadedSceneIsFlight && FlightGlobals.ready ? FlightGlobals.ActiveVessel : null);
            if (!s.StartsWith("[StarshipAutopilot] ", StringComparison.Ordinal))
                return;
            string l = s.Substring(20);
            if (!HeardPlace(l))
                HeardState(l);
        } catch (Exception e) {
            Debug.LogWarning("[StarshipMeasure] " + e.Message);
        }
    }
    /// Lines that say where a craft is going. True if this was one.
    bool HeardPlace(string l) {
        double a, b;
        if (l.StartsWith("will come back to ") && Say.Place(l, ';', out a, out b)) {
            homeLat = a;
            homeLon = b;
            tower = l.Contains("Starbase tower");
            return true;
        }
        if (!Say.Spot(l, out a, out b))
            return false;
        spotLat = a;
        spotLon = b;
        spotName = Say.SpotName(l);
        return true;
    }
    void HeardState(string l) {
        if (l.StartsWith("flying home with "))
            goingHome = true;
        else if (l.StartsWith("not flying home"))
            goingHome = false;
        else if (l.StartsWith("Starship on autopilot"))
            auto = true;
        else if (l.StartsWith("Starship back to manual"))
            auto = auto && l.Contains("Landed.");
        else if (l.StartsWith("CAUGHT"))
            Caught(l.StartsWith("CAUGHT Starship") ? "ship" : "booster");
    }
    void Caught(string role) {
        var e = eyes.Values.Where(x => x.role == role && (!x.done || x.wait != null) && x.v != null)
                    .OrderBy(x => x.high < 1 ? 1 : 0)
                    .ThenBy(x => x.v == FlightGlobals.ActiveVessel ? 0 : 1)
                    .FirstOrDefault();
        if (e == null)
            return;
        Touch(e, "caught");
        Keep(e);
    }
    // ---- watching
    static string Role(Vessel v) {
        bool boost = false, ship = false, moon = false, jet = false;
        foreach (var p in v.parts) {
            string n = Plain(p);
            if (n == "StarshipV3.boostCluster")
                boost = true;
            else if (n == "StarshipV3.shipEngine" || n == "StarshipRefuel.depotEngine")
                ship = true;
            else if (n == "StarshipMoon.landerEngine")
                moon = true;
            else if (n == "F104.body")
                jet = true;
        }
        return boost && (ship || moon) ? "stack" : boost ? "booster" : moon ? "lander" : ship ? "ship" : jet ? "jet" : null;
    }
    /// A big loose piece of one of our craft: a tonne or more
    static bool Ours(Vessel v) { return v.totalMass > 1 && v.parts.Any(p => Own(p)); }
    /// A V4 part does the same job as the V3 part of that name.
    static string Plain(Part p) { return p.partInfo == null ? "" : p.partInfo.name.Replace("StarshipV4.", "StarshipV3."); }
    internal static bool Own(Part p) {
        string n = Plain(p);
        return n.StartsWith("StarshipV3.") || n.StartsWith("StarshipRefuel.") || n.StartsWith("StarshipMoon.") || n.StartsWith("F104.");
    }
    static double Fuel(Vessel v) { return v.parts.Sum(p => Fuel(p)); }
    internal static double Fuel(Part p) {
        double f = 0;
        foreach (var r in p.Resources)
            if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer")
                f += r.amount * r.info.density;
        return f;
    }
    /// Nothing for a craft that is breaking up: its parts can be gone while the game still lists it.
    static double Lean(Vessel v) {
        try {
            return v.rootPart == null ? double.NaN : Vector3d.Angle(Nose(v), v.upAxis);
        } catch (Exception) {
            return double.NaN;
        }
    }
    static Vector3d Nose(Vessel v) { return Hull(v).up; }
    /// The tank of one of our ships points up its nose, with its right side to the heat shield. Any other craft: the way it is flown.
    static Transform Hull(Vessel v) {
        foreach (var p in v.parts)
            if (p.partInfo != null && (Plain(p).StartsWith("StarshipV3.boostTank") || Plain(p).StartsWith("StarshipV3.shipTank") ||
                                       p.partInfo.name == "StarshipRefuel.depotTank" || p.partInfo.name == "StarshipMoon.landerTank"))
                return p.partTransform;
        return v.ReferenceTransform;
    }
    /// A fault here must never disturb a flight.
    void FixedUpdate() {
        if (broken)
            return;
        try {
            Watch();
        } catch (Exception e) {
            broken = true;
            Log("stopped watching: " + e);
        }
    }
    void Watch() {
        if (leaving || !HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready)
            return;
        double now = Planetarium.GetUniversalTime();
        if (!Dead(FlightGlobals.ActiveVessel))
            reader.Step(FlightGlobals.ActiveVessel);
        foreach (var v in FlightGlobals.VesselsLoaded) {
            Eye e;
            if (!eyes.TryGetValue(v.id, out e))
                eyes[v.id] = e = new Eye { v = v };
            if (e.parts != v.parts.Count)
                Changed(e, now);
            if (e.role == null)
                continue;
            if (e.wait != null && now >= e.until)
                Settle(e);
            if (v.packed || v.situation == Vessel.Situations.PRELAUNCH)
                continue;
            if (!v.LandedOrSplashed)
                Flying(e);
            else if (e.air)
                Down(e, now);
        }
    }
    /// Parts came or went. A craft that loses its engines in a crash keeps its name, and a hard touchdown breaks parts off before the game calls it
    /// landed.
    void Changed(Eye e, double now) {
        var v = e.v;
        string was = e.role, r = Role(v);
        bool broke = r == null && was != null && was != "piece" && (e.air || e.wait != null);
        e.whole = !broke;
        if (!broke)
            e.role = r ?? (Ours(v) ? "piece" : null);
        bool lost = e.parts > v.parts.Count && was == e.role && was != "stack" && was != "piece";
        e.parts = v.parts.Count;
        if (!lost || !Arriving(e))
            return;
        Touch(e, "landed");
        e.until = now + 8;
    }
    /// Close to the ground after a real flight, and not counted yet.
    static bool Arriving(Eye e) { return e.air && !e.done && e.wait == null && e.high > 300 && e.ground < 100; }
    /// The 8 s are over. If it lost a part near the ground but flies on, that was no landing.
    void Settle(Eye e) {
        if (e.air && e.whole && !e.v.LandedOrSplashed) {
            e.wait = null;
            e.done = false;
        } else
            Keep(e);
    }
    void Flying(Eye e) {
        var v = e.v;
        if (!e.air) {
            e.air = true;
            e.done = false;
            e.high = 0;
            e.had = v.parts.Count;
        }
        e.high = Math.Max(e.high, v.radarAltitude);
        if (v.radarAltitude > 200)
            e.had = v.parts.Count;
        if (e.wait == null)
            Note(e);
    }
    void Down(Eye e, double now) {
        e.air = false;
        if (e.done || e.wait != null || e.high <= 300)
            return;
        bool piece = e.role == "piece";
        Touch(e, e.v.Splashed ? "splashed" : piece ? "fell" : "landed");
        if (piece)
            Keep(e);
        else
            e.until = now + 8; // to see if it stays in one piece
    }
    void Note(Eye e) {
        var v = e.v;
        if (e.alt > 30000 && v.altitude <= 30000) {
            e.fromLat = v.latitude;
            e.fromLon = v.longitude;
        }
        e.alt = v.altitude;
        e.inAir = v.atmDensity > 0;
        e.vy = -v.verticalSpeed;
        Vector3d s = v.srf_velocity;
        e.side = Vector3d.Exclude(v.upAxis, s).magnitude;
        e.lat = v.latitude;
        e.lon = v.longitude;
        e.ground = v.radarAltitude;
        e.t = v.missionTime;
        if (e.ground < 400 || e.role == "piece") {
            e.lean = Lean(v);
            e.fuel = Fuel(v);
        }
    }
    void Touch(Eye e, string end) {
        var v = e.v;
        e.done = true;
        bool home = v.mainBody == FlightGlobals.GetHomeBody();
        var l = e.wait = new Landing {
            when = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            craft =
                e.role == "piece"
                    ? v.parts.Where(p => p != null && Own(p)).OrderByDescending(p => p.mass).Select(p => p.partInfo.name).FirstOrDefault() ?? "piece"
                    : v.vesselName,
            lat = e.lat,
            lon = e.lon,
            height = e.alt,
            role = e.role,
            world = v.mainBody.bodyName,
            end = end,
            t = e.t,
            down = e.vy,
            side = e.side,
            lean = e.lean,
            fuel = e.fuel
        };
        if (e.role == "booster" && home && !double.IsNaN(homeLat)) {
            l.target = tower ? "tower" : "launch spot";
            Say.Off(e.lat, e.lon, homeLat, homeLon, v.mainBody.Radius, out l.east, out l.north);
            Aim(e, l, homeLat, homeLon);
        } else if (e.role == "ship") {
            l.pilot = auto ? "autopilot" : "hand";
            if (goingHome && home && !double.IsNaN(spotLat)) {
                l.target = spotName;
                Say.Off(e.lat, e.lon, spotLat, spotLon, v.mainBody.Radius, out l.east, out l.north);
                Aim(e, l, spotLat, spotLon);
            }
        }
    }
    static void Aim(Eye e, Landing l, double lat, double lon) {
        if (double.IsNaN(e.fromLat))
            return;
        l.course = Say.Course(e.fromLat, e.fromLon, lat, lon);
        Say.Along(l.east, l.north, l.course, out l.past, out l.right);
    }
    static bool Dead(Vessel v) { return v == null || v.state == Vessel.State.DEAD || v.parts == null; }
    void Keep(Eye e) {
        var l = e.wait;
        e.wait = null;
        if (l == null)
            return;
        if (e.role != "piece") {
            bool dead = Dead(e.v);
            l.partsLost = dead ? e.had : Math.Max(0, e.had - e.v.parts.Count);
            if (dead || !e.whole || l.partsLost > e.had / 2)
                l.end = "lost";
        }
        landings.Add(l);
        groups = Group.All(landings);
        try {
            string p = root + "PluginData/landings.csv";
            if (!File.Exists(p))
                File.WriteAllText(p, Landing.Head + "\n");
            File.AppendAllText(p, l + "\n");
        } catch (Exception x) {
            Log("can't save the landing: " + x.Message);
        }
        Log("landing: " + l);
    }
    void Gone(Vessel v) {
        Eye e;
        if (v == null || leaving || !eyes.TryGetValue(v.id, out e))
            return;
        eyes.Remove(v.id);
        if (takes.Open && fileFor == v.id)
            Close();
        if (e.role == null || e.role == "stack" && !e.air)
            return;
        if (e.wait != null) {
            e.wait.end = "lost";
            Keep(e);
        } else if (v.state == Vessel.State.DEAD && v.loaded && e.air && !e.done && e.high > 300)
            Destroyed(e);
    }
    /// Gone in one blow. High up, the place is where it broke up.
    void Destroyed(Eye e) {
        bool low = e.ground < 400;
        if (!low && !e.inAir)
            return;
        if (!low)
            e.fuel = e.lean = double.NaN;
        Touch(e, e.role != "piece" ? "lost" : low ? "fell" : "broke up");
        Keep(e);
    }
    // ---- the recording: twice a second in the air or under power, every 10 s when coasting in space
    void Update() {
        if (leaving || !HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready)
            return;
        var v = FlightGlobals.ActiveVessel;
        Eye e;
        if (Dead(v) || !eyes.TryGetValue(v.id, out e) || e.role == null || e.role == "piece")
            return;
        double now = Planetarium.GetUniversalTime();
        float real = Time.realtimeSinceStartup;
        if (takes.Ends(v.id, now))
            Close();
        Note(v);
        if (open && real >= look) {
            look = real + .5f;
            seen = reader.Read(v, Hull(v));
        }
        if (Moving(v) && takes.Due(v.id, now, real, v.staticPressurekPa <= 0 && v.ctrlState.mainThrottle <= 0))
            Record(v, e.role, now, real);
    }
    static bool Moving(Vessel v) { return v.situation != Vessel.Situations.PRELAUNCH && (!v.LandedOrSplashed || v.srfSpeed >= .5); }
    void Record(Vessel v, string role, double now, float real) {
        try {
            string row = Row(v, role, now); // first, so that a craft that can't be read gets no file
            if (!takes.Open)
                Open(v, real);
            file.WriteLine(row);
            conditions.Engines(v, engines);
            takes.Wrote(now, real);
        } catch (Exception x) {
            bool over = takes.Failed(now, real);
            if (takes.First)
                Log("no row, trying again: " + What(x));
            if (!over)
                return;
            Log("recording stopped: " + What(x));
            Close();
        }
    }
    /// KSP's own faults can come without a message, so the kind and the place go with it.
    static string What(Exception x) { return x.GetType().Name + " " + x.Message + " " + (x.StackTrace ?? "").Split('\n')[0].Trim(); }
    /// A fault in the notes must not stop the recording.
    void Note(Vessel v) {
        try {
            conditions.Watch(v);
        } catch (Exception x) {
            Log("notes stopped: " + x.Message);
            conditions.Close();
        }
    }
    void Open(Vessel v, float real) {
        string n = new string(v.vesselName.Select(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' ? c : '_').ToArray());
        string when = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture);
        file = new StreamWriter(root + "PluginData/flights/" + when + "_" + n + ".csv") { AutoFlush = true };
        fileFor = v.id;
        takes.Began(real);
        try {
            conditions.Open(root + "PluginData/notes/" + when + "_" + n + ".csv", v);
        } catch (Exception x) {
            Log("can't note the conditions: " + x.Message);
            conditions.Close();
        }
        file.WriteLine("t_s,ut,world,role,pilot,altitude_m,speed_ms,climb_ms,lat,lon,lean_deg,air_kpa,mach,g,mass_t,fuel_t,throttle,hottest_pct,"
                       + "drag_kn,drag_expected_kn,drag_error_pct,path_deg,heading_deg," + Systems.Head);
    }
    string Row(Vessel v, string role, double now) {
        double hot = 0;
        foreach (var p in v.parts)
            hot = Math.Max(hot, Math.Max(p.skinTemperature / p.skinMaxTemp, p.temperature / p.maxTemp));
        air = Drag();
        seen = reader.Read(v, Hull(v));
        engines = seen.Names;
        string pilot = role == "booster" ? "" : auto ? "autopilot" : "hand";
        Func<double, string, string> N = Landing.N;
        var row = new[] { N(v.missionTime, "F2"), N(now, "F2"), v.mainBody.bodyName, role, pilot, N(v.altitude, "F1"), N(v.srfSpeed, "F2"),
                          N(v.verticalSpeed, "F2"), N(v.latitude, "F6"), N(v.longitude, "F6"), N(Lean(v), "F1"), N(v.dynamicPressurekPa, "F3"),
                          N(v.mach, "F2"), N(v.geeForce, "F2"), N(v.totalMass, "F1"), N(Fuel(v), "F1"), N(v.ctrlState.mainThrottle, "F2"),
                          N(hot * 100, "F0"), Air(0), Air(1), Air(2),
                          N(Path(v), "F2"), N(Heading(v), "F2"), seen.Row() };
        return string.Join(",", row);
    }
    // The flight path in spherical coordinates, over the ground: its angle above the horizon, and its heading (0 north, 90 east).
    static double Path(Vessel v) { return v.srfSpeed < .1 ? 0 : Math.Asin(Math.Max(-1, Math.Min(1, v.verticalSpeed / v.srfSpeed))) * 180 / Math.PI; }
    static double Heading(Vessel v) {
        double east = Vector3d.Dot(v.srf_velocity, v.east), north = Vector3d.Dot(v.srf_velocity, v.north);
        return (Math.Atan2(east, north) * 180 / Math.PI + 360) % 360;
    }
    // Drag as measured, as expected (kN) and the difference in percent, worked out by the autopilot's plugin. Looked up by name, so the recorder
    // works without it; the columns are empty then, and where there is too little air.
    static Func<double[]> drag;
    static bool looked;
    double[] air;
    string engines = ""; // their names, in the order of the column engine_pct
    string Air(int i) { return air == null ? "" : Landing.N(air[i], "F1"); }
    static double[] Drag() {
        if (!looked) {
            looked = true;
            foreach (var a in AssemblyLoader.loadedAssemblies) {
                var t = a.assembly.GetType("StarshipAutopilot.Shared", false);
                var m = t == null ? null : t.GetMethod("Drag", Type.EmptyTypes);
                if (m != null)
                    drag = Delegate.CreateDelegate(typeof(Func<double[]>), m, false) as Func<double[]>;
            }
            Log(drag == null ? "no drag figures from the autopilot" : "drag figures from the autopilot found");
        }
        var d = drag == null ? null : drag();
        return d != null && d.Length == 3 ? d : null;
    }
    void Close() {
        conditions.Close();
        takes.Ended();
        if (file == null)
            return;
        try {
            file.Close();
        } catch (Exception x) {
            Log("closing the recording: " + x.Message);
        }
        file = null;
    }
    // ---- the panel
    void OnGUI() {
        if (!open || hidden || leaving || HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.SPACECENTER)
            return;
        GUI.skin = HighLogic.Skin;
        if (big == null) {
            big = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = true };
            text = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
            head = new GUIStyle(text) { fontStyle = FontStyle.Bold };
            head.normal.textColor = new Color(.36f, .84f, .75f);
        }
        box.height = 10;
        box = GUILayout.Window(0x5A7ACC, box, Draw, "Accuracy and precision", GUILayout.Width(380));
        box.x = Mathf.Clamp(box.x, 0, Screen.width - 60);
        box.y = Mathf.Clamp(box.y, 0, Screen.height - 40);
    }
    void Draw(int id) {
        var v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
        Eye e = null;
        if (v != null)
            eyes.TryGetValue(v.id, out e);
        if (e != null && (e.role == "stack" || e.role == "ship" || e.role == "booster"))
            DrawReal(v, e.role);
        if (e != null && e.role != null && e.role != "piece")
            DrawSystems();
        GUILayout.Label("YOUR LANDINGS", head);
        if (landings.Count == 0)
            GUILayout.Label("None yet. Every catch, landing and crash is counted from now on.", text);
        else
            DrawLast(landings[landings.Count - 1]);
        foreach (var g in groups)
            DrawGroup(g);
        GUI.DragWindow();
    }
    void DrawReal(Vessel v, string role) {
        GUILayout.Label("AGAINST THE REAL FLIGHT 16", head);
        double rv, rh;
        Track k;
        int T = (int)v.missionTime;
        if (v.mainBody.Radius < 6e6)
            GUILayout.Label("Only on the real Earth. " + v.mainBody.bodyName + " is much smaller, so the numbers can't match.", text);
        else if (v.situation == Vessel.Situations.PRELAUNCH)
            GUILayout.Label("Starts at liftoff.", text);
        else if (real.TryGetValue(role == "booster" ? "booster" : "ship", out k) && k.At(v.missionTime, out rv, out rh)) {
            double dv = v.srfSpeed * 3.6 - rv, dh = v.altitude / 1000 - rh;
            string speed = Math.Abs(dv).ToString("F0") + " km/h " + (dv < 0 ? "slower" : "faster");
            string height = Math.Abs(dh).ToString("F1") + " km " + (dh < 0 ? "lower" : "higher");
            GUILayout.Label("T+" + T / 60 + ":" + (T % 60).ToString("00") + "   " + speed + ", " + height, big);
            GUILayout.Label("Real: " + rv.ToString("F0") + " km/h at " + rh.ToString("F1") + " km, read off the webcast.", text);
        } else
            GUILayout.Label("No reading from the real flight at this moment.", text);
    }
    void DrawSystems() {
        GUILayout.Label("THIS FLIGHT", head);
        foreach (string line in new[] { seen.Fuel(), seen.Engines(), seen.Pointing(), seen.Crew(), seen.Path() })
            GUILayout.Label(line, text);
    }
    void DrawLast(Landing l) {
        string miss = !l.Aimed ? "" : double.IsNaN(l.past) ? ", " + Say.M(l.Miss) + " off" : ", " + Say.Side(l.past, l.right);
        string lean = l.role == "jet" || double.IsNaN(l.lean) ? "" : ", leaning " + l.lean.ToString("F0") + "°";
        string speed = ", " + l.down.ToString("F1") + " m/s down, " + l.side.ToString("F1") + " m/s sideways";
        GUILayout.Label("Last: " + Say.Name(l.role) + " " + l.end + miss + speed + lean, text);
    }
    void DrawGroup(Group g) {
        string where = (g.target == "" ? ", no target" : ", " + g.target) + " on " + g.world;
        GUILayout.Label(Say.Name(g.role) + where + ": " + g.down + " of " + g.tries + " down safely", big);
        if (g.down == 0)
            return;
        if (g.aimed > 0) {
            string way = g.off > .05 ? " " + Say.Way(g.east, g.north) : "";
            GUILayout.Label("Accuracy: the middle of the landings is " + Say.M(g.off) + way + " of the target. Typical miss " + Say.M(g.typical) + ".",
                            text);
            GUILayout.Label(g.aimed < 3 ? "Precision: needs 3 landings, you have " + g.aimed + "."
                                        : "Precision: they scatter " + Say.M(g.scatter) + " round their own middle.",
                            text);
        }
        string spread = double.IsNaN(g.speedScatter) ? "" : ", give or take " + g.speedScatter.ToString("F1");
        GUILayout.Label("Touchdown: " + g.speed.ToString("F1") + " m/s" + spread, text);
    }
}
}
