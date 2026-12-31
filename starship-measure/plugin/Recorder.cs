// Records every flight of our craft and keeps score: how close to the target it came down (accuracy) and how alike the landings are (precision).
// It only watches. It never touches the controls, the craft or the saved game. Unofficial, fan-made, needs no other mods.
// It learns the target and the catch from the autopilot's own lines in the log, so neither plugin needs the other.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using UnityEngine; using KSP.UI.Screens;
namespace StarshipMeasure {
[KSPAddon(KSPAddon.Startup.MainMenu, true)]
public class Recorder : MonoBehaviour {
    class Eye { public Vessel v; public string role; public int parts = -1; public double high, alt, fromLat = double.NaN, fromLon, ground, vy, side, lean, lat, lon, fuel, t; public bool air, done, inAir, whole = true; public int had; public Landing wait; public double until; }
    readonly Dictionary<Guid, Eye> eyes = new Dictionary<Guid, Eye>(); readonly List<Landing> landings = new List<Landing>(); Dictionary<string, Track> real = new Dictionary<string, Track>(); List<Group> groups = new List<Group>();
    string root; StreamWriter file; Guid fileFor; double lastRow; float lastReal; bool leaving, hidden, open, auto, broken; ApplicationLauncherButton button; Texture2D icon; Rect box = new Rect(60, 220, 380, 10); GUIStyle big, text, head;
    double homeLat = double.NaN, homeLon, spotLat = double.NaN, spotLon; string spotName = ""; bool tower, goingHome;
    static void Log(string s) { Debug.Log("[StarshipMeasure] " + s); }
    void Start() {
        DontDestroyOnLoad(gameObject); root = KSPUtil.ApplicationRootPath + "GameData/StarshipMeasure/"; try { Directory.CreateDirectory(root + "PluginData/flights"); if (File.Exists(root + "PluginData/landings.csv")) foreach (var l in File.ReadAllLines(root + "PluginData/landings.csv")) { var x = Landing.Read(l); if (x != null) landings.Add(x); } if (landings.Count > 0 && File.ReadAllLines(root + "PluginData/landings.csv")[0] != Landing.Head) File.WriteAllLines(root + "PluginData/landings.csv", new[] { Landing.Head }.Concat(landings.Select(l => l.ToString())).ToArray()); if (File.Exists(root + "PluginData/flight16.csv")) real = Track.Load(File.ReadAllLines(root + "PluginData/flight16.csv")); } catch (Exception e) { Log("can't use its folder: " + e.Message); }
        Builds();
        groups = Group.All(landings); Application.logMessageReceived += Heard; GameEvents.onGameSceneLoadRequested.Add(Leaving); GameEvents.onLevelWasLoaded.Add(Arrived); GameEvents.onVesselWillDestroy.Add(Gone); GameEvents.onVesselRecovered.Add(Recovered); GameEvents.onHideUI.Add(Hide); GameEvents.onShowUI.Add(Unhide); GameEvents.onGUIApplicationLauncherReady.Add(Button); Button(); Log("ready, " + landings.Count + " landings on record, Flight 16 " + (real.Count > 0 ? "loaded" : "missing"));
    }
    /// Which build of our plugins flew: a line in builds.csv whenever one changes, so a flight's score can be tied to it.
    void Builds() {
        try {
            var L = new List<string>(); using (var h = System.Security.Cryptography.SHA256.Create()) foreach (string n in new[] { "StarshipV3/Plugins/StarshipV3.dll", "StarshipV3/Plugins/StarshipAutopilot.dll", "StarshipMeasure/Plugins/StarshipMeasure.dll" }) { string f = KSPUtil.ApplicationRootPath + "GameData/" + n; L.Add(File.Exists(f) ? BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(f))).Replace("-", "").Substring(0, 12).ToLowerInvariant() : ""); }
            string p = root + "PluginData/builds.csv", now = string.Join(",", L.ToArray()); var old = File.Exists(p) ? File.ReadAllLines(p) : new string[0]; if (old.Length == 0) File.WriteAllText(p, "when,ship,autopilot,recorder\n"); if (old.Length < 2 || !old[old.Length - 1].EndsWith("," + now)) File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "," + now + "\n");
        } catch (Exception e) { Log("can't note the builds: " + e.Message); }
    }
    void Hide() { hidden = true; } void Unhide() { hidden = false; }
    void Leaving(GameScenes s) { leaving = true; Close(); foreach (var e in eyes.Values) if (e.wait != null) Keep(e); eyes.Clear(); }
    void Arrived(GameScenes s) { leaving = false; auto = false; goingHome = false; }
    void Recovered(ProtoVessel p, bool quick) { eyes.Remove(p.vesselID); }
    void Button() {
        if (button != null || ApplicationLauncher.Instance == null) return; if (icon == null) { icon = new Texture2D(38, 38, TextureFormat.ARGB32, false); for (int x = 0; x < 38; x++) for (int y = 0; y < 38; y++) { float r = Mathf.Sqrt((x - 18.5f) * (x - 18.5f) + (y - 18.5f) * (y - 18.5f)); bool on = r < 3.5f || r > 8 && r < 10.5f || r > 14.5f && r < 17; icon.SetPixel(x, y, on ? new Color(.36f, .84f, .75f) : new Color(0, 0, 0, 0)); } icon.Apply(); }
        button = ApplicationLauncher.Instance.AddModApplication(() => open = true, () => open = false, null, null, null, null, ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW | ApplicationLauncher.AppScenes.SPACECENTER, icon);
    }
    // ---- what the autopilot says
    void Heard(string s, string stack, LogType type) {
        if (s == null || !s.StartsWith("[StarshipAutopilot] ", StringComparison.Ordinal)) return;
        try {
            string l = s.Substring(20); double a, b;
            if (l.StartsWith("will come back to ") && Say.Place(l, ';', out a, out b)) { homeLat = a; homeLon = b; tower = l.Contains("Starbase tower"); }
            else if (Say.Spot(l, out a, out b)) { spotLat = a; spotLon = b; spotName = Say.SpotName(l); }
            else if (l.StartsWith("flying home with ")) goingHome = true; else if (l.StartsWith("not flying home")) goingHome = false;
            else if (l.StartsWith("Starship on autopilot")) auto = true; else if (l.StartsWith("Starship back to manual")) { if (l.Contains("Landed.")) return; auto = false; }
            else if (l.StartsWith("CAUGHT")) { string who = l.StartsWith("CAUGHT Starship") ? "ship" : "booster"; var e = eyes.Values.Where(x => x.role == who && (!x.done || x.wait != null) && x.v != null).OrderBy(x => x.high < 1 ? 1 : 0).ThenBy(x => x.v == FlightGlobals.ActiveVessel ? 0 : 1).FirstOrDefault(); if (e != null) { Touch(e, "caught"); Keep(e); } }
        } catch (Exception e) { Debug.LogWarning("[StarshipMeasure] " + e.Message); }
    }
    // ---- watching
    static string Role(Vessel v) {
        bool boost = false, ship = false, moon = false, jet = false; foreach (var p in v.parts) { string n = p.partInfo == null ? "" : p.partInfo.name; if (n == "StarshipV3.boostCluster") boost = true; else if (n == "StarshipV3.shipEngine" || n == "StarshipRefuel.depotEngine") ship = true; else if (n == "StarshipMoon.landerEngine") moon = true; else if (n == "F104.body") jet = true; }
        return boost && (ship || moon) ? "stack" : boost ? "booster" : moon ? "lander" : ship ? "ship" : jet ? "jet" : null;
    }
    /// A big loose piece of one of our craft: a tonne or more
    static bool Ours(Vessel v) { return v.totalMass > 1 && v.parts.Any(p => Own(p)); }
    static bool Own(Part p) { string n = p.partInfo == null ? "" : p.partInfo.name; return n.StartsWith("StarshipV3.") || n.StartsWith("StarshipRefuel.") || n.StartsWith("StarshipMoon.") || n.StartsWith("F104."); }
    static double Fuel(Vessel v) { double f = 0; foreach (var p in v.parts) foreach (var r in p.Resources) if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer") f += r.amount * r.info.density; return f; }
    static double Lean(Vessel v) { return v.rootPart == null ? 0 : Vector3d.Angle(Nose(v), v.upAxis); }
    static Vector3d Nose(Vessel v) { foreach (var p in v.parts) if (p.partInfo != null && (p.partInfo.name.StartsWith("StarshipV3.boostTank") || p.partInfo.name.StartsWith("StarshipV3.shipTank") || p.partInfo.name == "StarshipRefuel.depotTank" || p.partInfo.name == "StarshipMoon.landerTank")) return p.partTransform.up; return v.ReferenceTransform.up; }
    void FixedUpdate() { if (broken) return; try { Watch(); } catch (Exception e) { broken = true; Log("stopped watching: " + e); } }      // a fault here must never disturb a flight
    void Watch() {
        if (leaving || !HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready) return; double now = Planetarium.GetUniversalTime();
        foreach (var v in FlightGlobals.VesselsLoaded) {
            Eye e; if (!eyes.TryGetValue(v.id, out e)) eyes[v.id] = e = new Eye { v = v }; if (e.parts != v.parts.Count) { string was = e.role, r = Role(v); bool broke = r == null && was != null && was != "piece" && (e.air || e.wait != null); e.whole = !broke; if (!broke) e.role = r ?? (Ours(v) ? "piece" : null); if (e.parts > v.parts.Count && e.air && !e.done && e.wait == null && was == e.role && was != "stack" && was != "piece" && e.high > 300 && e.ground < 100) { Touch(e, "landed"); e.until = now + 8; } e.parts = v.parts.Count; }      // a hard touchdown breaks parts off before the game calls it landed if (e.role == null) continue;
            if (e.wait != null && now >= e.until) { if (e.air && e.whole && !v.LandedOrSplashed) { e.wait = null; e.done = false; } else Keep(e); } if (v.packed || v.situation == Vessel.Situations.PRELAUNCH) continue;
            if (!v.LandedOrSplashed) { if (!e.air) { e.air = true; e.done = false; e.high = 0; e.had = v.parts.Count; } e.high = Math.Max(e.high, v.radarAltitude); if (v.radarAltitude > 200) e.had = v.parts.Count; if (e.wait == null) Note(e); }
            else if (e.air) { e.air = false; if (!e.done && e.wait == null && e.high > 300) { Touch(e, v.Splashed ? "splashed" : e.role == "piece" ? "fell" : "landed"); if (e.role == "piece") Keep(e); else e.until = now + 8; } }      // 8 s to see if it stays in one piece
        }
    }
    void Note(Eye e) { var v = e.v; if (e.alt > 30000 && v.altitude <= 30000) { e.fromLat = v.latitude; e.fromLon = v.longitude; } e.alt = v.altitude; e.inAir = v.atmDensity > 0; e.vy = -v.verticalSpeed; Vector3d s = v.srf_velocity; e.side = Vector3d.Exclude(v.upAxis, s).magnitude; e.lat = v.latitude; e.lon = v.longitude; e.ground = v.radarAltitude; e.t = v.missionTime; if (e.ground < 400 || e.role == "piece") { e.lean = Lean(v); e.fuel = Fuel(v); } }
    void Touch(Eye e, string end) {
        var v = e.v; e.done = true; bool home = v.mainBody == FlightGlobals.GetHomeBody(); var l = e.wait = new Landing { when = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), craft = e.role == "piece" ? v.parts.Where(p => p != null && Own(p)).OrderByDescending(p => p.mass).Select(p => p.partInfo.name).FirstOrDefault() ?? "piece" : v.vesselName, lat = e.lat, lon = e.lon, height = e.alt, role = e.role, world = v.mainBody.bodyName, end = end, t = e.t, down = e.vy, side = e.side, lean = e.lean, fuel = e.fuel };
        if (e.role == "booster" && home && !double.IsNaN(homeLat)) { l.target = tower ? "tower" : "launch spot"; Say.Off(e.lat, e.lon, homeLat, homeLon, v.mainBody.Radius, out l.east, out l.north); Aim(e, l, homeLat, homeLon); }
        else if (e.role == "ship") { l.pilot = auto ? "autopilot" : "hand"; if (goingHome && home && !double.IsNaN(spotLat)) { l.target = spotName; Say.Off(e.lat, e.lon, spotLat, spotLon, v.mainBody.Radius, out l.east, out l.north); Aim(e, l, spotLat, spotLon); } }
    }
    static void Aim(Eye e, Landing l, double lat, double lon) { if (double.IsNaN(e.fromLat)) return; l.course = Say.Course(e.fromLat, e.fromLon, lat, lon); Say.Along(l.east, l.north, l.course, out l.past, out l.right); }
    void Keep(Eye e) {
        var l = e.wait; e.wait = null; if (l == null) return; if (e.role != "piece") try { l.partsLost = e.v == null || e.v.state == Vessel.State.DEAD ? e.had : Math.Max(0, e.had - e.v.parts.Count); if (e.v == null || e.v.state == Vessel.State.DEAD || !e.whole || l.partsLost > e.had / 2) l.end = "lost"; } catch (Exception) { }
        landings.Add(l); groups = Group.All(landings); try { string p = root + "PluginData/landings.csv"; if (!File.Exists(p)) File.WriteAllText(p, Landing.Head + "\n"); File.AppendAllText(p, l + "\n"); } catch (Exception x) { Log("can't save the landing: " + x.Message); }
        Log("landing: " + l);
    }
    void Gone(Vessel v) {
        Eye e; if (v == null || leaving || !eyes.TryGetValue(v.id, out e)) return; eyes.Remove(v.id); if (e.role == null || e.role == "stack" && !e.air) return;
        if (e.wait != null) { e.wait.end = "lost"; Keep(e); } else if (v.state == Vessel.State.DEAD && v.loaded && e.air && !e.done && e.high > 300 && (e.ground < 400 || e.inAir)) { if (e.ground >= 400) { e.fuel = double.NaN; e.lean = double.NaN; } Touch(e, e.role != "piece" ? "lost" : e.ground < 400 ? "fell" : "broke up"); Keep(e); }      // broken up in the air: the place is where that happened
    }
    // ---- the recording: twice a second in the air or under power, every 10 s when coasting in space
    void Update() {
        if (leaving || !HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready) return; var v = FlightGlobals.ActiveVessel; Eye e; if (v == null || !eyes.TryGetValue(v.id, out e) || e.role == null || e.role == "piece") return; double now = Planetarium.GetUniversalTime();
        if (file != null && (fileFor != v.id || now < lastRow)) Close(); if (v.situation == Vessel.Situations.PRELAUNCH || v.LandedOrSplashed && v.srfSpeed < .5) return;
        bool quiet = v.staticPressurekPa <= 0 && v.ctrlState.mainThrottle <= 0; if (file != null && (now - lastRow < (quiet ? 10 : .5) || Time.realtimeSinceStartup - lastReal < .2f)) return;
        try {
            if (file == null) { string n = new string(v.vesselName.Select(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' ? c : '_').ToArray()); file = new StreamWriter(root + "PluginData/flights/" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + "_" + n + ".csv") { AutoFlush = true }; fileFor = v.id; file.WriteLine("t_s,ut,world,role,pilot,altitude_m,speed_ms,climb_ms,lat,lon,lean_deg,air_kpa,mach,g,mass_t,fuel_t,throttle,hottest_pct"); }
            double hot = 0; foreach (var p in v.parts) hot = Math.Max(hot, Math.Max(p.skinTemperature / p.skinMaxTemp, p.temperature / p.maxTemp)); lastRow = now; lastReal = Time.realtimeSinceStartup; Func<double, string, string> N = Landing.N;
            file.WriteLine(string.Join(",", new[] { N(v.missionTime, "F2"), N(now, "F2"), v.mainBody.bodyName, e.role, e.role == "booster" ? "" : auto ? "autopilot" : "hand", N(v.altitude, "F1"), N(v.srfSpeed, "F2"), N(v.verticalSpeed, "F2"), N(v.latitude, "F6"), N(v.longitude, "F6"), N(Lean(v), "F1"), N(v.dynamicPressurekPa, "F3"), N(v.mach, "F2"), N(v.geeForce, "F2"), N(v.totalMass, "F1"), N(Fuel(v), "F1"), N(v.ctrlState.mainThrottle, "F2"), N(hot * 100, "F0") }));
        } catch (Exception x) { Log("recording stopped: " + x.Message); Close(); lastRow = now; }
    }
    void Close() { if (file == null) return; try { file.Close(); } catch (Exception) { } file = null; }
    // ---- the panel
    void OnGUI() {
        if (!open || hidden || leaving || HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.SPACECENTER) return; GUI.skin = HighLogic.Skin; if (big == null) { big = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = true }; text = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true }; head = new GUIStyle(text) { fontStyle = FontStyle.Bold }; head.normal.textColor = new Color(.36f, .84f, .75f); }
        box.height = 10; box = GUILayout.Window(0x5A7ACC, box, Draw, "Accuracy and precision", GUILayout.Width(380)); box.x = Mathf.Clamp(box.x, 0, Screen.width - 60); box.y = Mathf.Clamp(box.y, 0, Screen.height - 40);
    }
    void Draw(int id) {
        var v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null; Eye e = null; if (v != null) eyes.TryGetValue(v.id, out e);
        if (e != null && (e.role == "stack" || e.role == "ship" || e.role == "booster")) {
            GUILayout.Label("AGAINST THE REAL FLIGHT 16", head); double rv, rh; Track k; string side = e.role == "booster" ? "booster" : "ship"; int T = (int)v.missionTime;
            if (v.mainBody.Radius < 6e6) GUILayout.Label("Only on the real Earth. " + v.mainBody.bodyName + " is much smaller, so the numbers can't match.", text);
            else if (v.situation == Vessel.Situations.PRELAUNCH) GUILayout.Label("Starts at liftoff.", text);
            else if (real.TryGetValue(side, out k) && k.At(v.missionTime, out rv, out rh)) { double dv = v.srfSpeed * 3.6 - rv, dh = v.altitude / 1000 - rh; GUILayout.Label("T+" + T / 60 + ":" + (T % 60).ToString("00") + "   " + Math.Abs(dv).ToString("F0") + " km/h " + (dv < 0 ? "slower" : "faster") + ", " + Math.Abs(dh).ToString("F1") + " km " + (dh < 0 ? "lower" : "higher"), big); GUILayout.Label("Real: " + rv.ToString("F0") + " km/h at " + rh.ToString("F1") + " km, read off the webcast.", text); }
            else GUILayout.Label("No reading from the real flight at this moment.", text);
        }
        GUILayout.Label("YOUR LANDINGS", head); if (landings.Count == 0) GUILayout.Label("None yet. Every catch, landing and crash is counted from now on.", text);
        else { var l = landings[landings.Count - 1]; GUILayout.Label("Last: " + Say.Name(l.role) + " " + l.end + (!l.Aimed ? "" : double.IsNaN(l.past) ? ", " + Say.M(l.Miss) + " off" : ", " + Say.Side(l.past, l.right)) + ", " + l.down.ToString("F1") + " m/s down, " + l.side.ToString("F1") + " m/s sideways" + (l.role == "jet" || double.IsNaN(l.lean) ? "" : ", leaning " + l.lean.ToString("F0") + "°"), text); }
        foreach (var g in groups) {
            GUILayout.Label(Say.Name(g.role) + (g.target == "" ? ", no target" : ", " + g.target) + " on " + g.world + ": " + g.down + " of " + g.tries + " down safely", big); if (g.down == 0) continue;
            if (g.aimed > 0) { GUILayout.Label("Accuracy: the middle of the landings is " + Say.M(g.off) + (g.off > .05 ? " " + Say.Way(g.east, g.north) : "") + " of the target. Typical miss " + Say.M(g.typical) + ".", text); GUILayout.Label(g.aimed < 3 ? "Precision: needs 3 landings, you have " + g.aimed + "." : "Precision: they scatter " + Say.M(g.scatter) + " round their own middle.", text); }
            GUILayout.Label("Touchdown: " + g.speed.ToString("F1") + " m/s" + (double.IsNaN(g.speedScatter) ? "" : ", give or take " + g.speedScatter.ToString("F1")), text);
        }
        GUI.DragWindow();
    }
}
}
