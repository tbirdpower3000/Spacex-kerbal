// Starbase launch site, and the Space Center as Johnson Space Center. Unofficial, fan-made. Our own code; needs no other mods.
using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using UnityEngine; using KSP.Localization;
namespace StarbaseJSC {
public static class Info {
    public const string Site = "Starbase"; public static bool Ready; public static string Chosen = Site; public static Transform Place; public static CelestialBody Body; public static double Lat, Lon;   // set once Starbase stands
    public static readonly string Root = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/StarbaseJSC/");
    /// Says in words where the rocket will go, with one button for the other pad. True when the choice changed.
    public static bool Switch() {
        bool sb = Chosen == Site; var big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold }; big.normal.textColor = sb ? Color.green : Color.yellow;
        GUILayout.Label(sb ? "STARBASE" : "JOHNSON (KSP's pad)", big); if (!GUILayout.Button(sb ? "Use Johnson instead" : "Use Starbase instead")) return false;
        Chosen = sb ? "LaunchPad" : Site; Log("player chose " + Chosen); return true;
    }
    public static void Log(string s) { Debug.Log("[StarbaseJSC] " + s); }
    public const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    public static double D(ConfigNode n, string k, double d) { double v; return n != null && n.HasValue(k) && double.TryParse(n.GetValue(k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : d; }
}
/// Levels a round patch of ground and blends it into the land around it.
public class LevelGround : PQSMod {
    public Vector3d dir; public double inner, outer, altitude;
    public override void OnSetup() { requirements = PQS.ModiferRequirements.Default; }
    public override void OnVertexBuildHeight(PQS.VertexBuildData d) {
        double far = (d.directionFromCenter - dir).magnitude * sphere.radius; if (far >= outer) return;
        double t = far <= inner ? 1 : 1 - (far - inner) / (outer - inner); t = t * t * (3 - 2 * t); d.vertHeight += (sphere.radius + altitude - d.vertHeight) * t;
    }
}
/// Shows the buildings only where they can be seen.
public class Visibility : MonoBehaviour {
    public List<GameObject> sites = new List<GameObject>(); float next;
    void Awake() { GameEvents.onGameSceneLoadRequested.Add(Loading); }
    void OnDestroy() { GameEvents.onGameSceneLoadRequested.Remove(Loading); }
    void Loading(GameScenes to) { if (to != GameScenes.FLIGHT) return; next = Time.realtimeSinceStartup + 1; foreach (var s in sites) if (s != null) s.SetActive(true); Info.Log("flight starting, launch site " + FlightDriver.LaunchSiteName); }   // the pad must be solid before the rocket is placed
    void Update() {
        if (Time.realtimeSinceStartup < next) return; next = Time.realtimeSinceStartup + 1;
        foreach (var s in sites) { if (s == null) continue; bool on = HighLogic.LoadedScene == GameScenes.SPACECENTER;
            if (HighLogic.LoadedSceneIsFlight) { var v = FlightGlobals.ActiveVessel; on = v == null || (v.mainBody == FlightGlobals.GetHomeBody() && (v.GetWorldPos3D() - (Vector3d)s.transform.position).magnitude < (v.mainBody.Radius > 6e6 ? 250000 : 120000)); }
            if (s.activeSelf != on) s.SetActive(on); }
    }
}
[KSPAddon(KSPAddon.Startup.MainMenu, true)]
public class Builder : MonoBehaviour {
    CelestialBody body; PQS pqs; ConfigNode cfg;
    static Vector3d Dir(double lat, double lon) { lat *= Math.PI / 180; lon *= Math.PI / 180; return new Vector3d(Math.Cos(lat) * Math.Cos(lon), Math.Sin(lat), Math.Cos(lat) * Math.Sin(lon)); }
    static Vector3d North(double lat, double lon) { lat *= Math.PI / 180; lon *= Math.PI / 180; return new Vector3d(-Math.Sin(lat) * Math.Cos(lon), Math.Cos(lat), -Math.Sin(lat) * Math.Sin(lon)); }
    double Ground(double lat, double lon) { return pqs.GetSurfaceHeight(Dir(lat, lon)) - pqs.radius; }
    void Shift(ref double lat, ref double lon, double east, double north) { double k = 180 / Math.PI / pqs.radius; lon += east * k / Math.Cos(lat * Math.PI / 180); lat += north * k; }
    void Start() { DontDestroyOnLoad(gameObject); StartCoroutine(Run()); }
    IEnumerator Run() {
        for (int i = 0; i < 5; i++) yield return null;
        body = FlightGlobals.GetHomeBody(); pqs = body == null ? null : body.pqsController; if (pqs == null) { Info.Log("no home planet surface, stopping"); yield break; }
        cfg = GameDatabase.Instance.GetConfigNodes("STARBASEJSC").FirstOrDefault() ?? new ConfigNode(); bool earth = pqs.radius > 6e6 || Localizer.Format(body.displayName).Contains("Earth");
        var ksc = pqs.GetComponentsInChildren<PQSCity>(true).FirstOrDefault(c => c.name == "KSC"); if (ksc == null) { Info.Log("space center not found, stopping"); yield break; }
        Vector3d k = ((Vector3d)ksc.repositionRadial).normalized; double klat = Math.Asin(k.y) * 180 / Math.PI, klon = Math.Atan2(k.z, k.x) * 180 / Math.PI;
        Info.Log("home " + body.name + " radius " + pqs.radius + (earth ? " (real Earth)" : " (Kerbin)") + ", space center at " + klat.ToString("F4") + ", " + klon.ToString("F4"));
        // where Starbase goes
        double lat = 0, lon = 0, alt = 4; bool ok = false;
        if (earth) { var n = cfg.GetNode("EARTH"); lat = Info.D(n, "latitude", 25.996613); lon = Info.D(n, "longitude", -97.154206); alt = Info.D(n, "groundAltitude", 4); ok = true; }
        else {
            var n = cfg.GetNode("KERBIN"); string file = Info.Root + "PluginData/found-site-" + Math.Round(pqs.radius / 1000) + "km.cfg"; if (n == null || !n.HasValue("latitude")) n = File.Exists(file) ? ConfigNode.Load(file) : null;
            if (n != null && n.HasValue("latitude")) { lat = Info.D(n, "latitude", 0); lon = Info.D(n, "longitude", 0); alt = Info.D(n, "groundAltitude", 10); ok = true; }
            else {   // same bearing and angle as Johnson to Starbase on Earth, then the best flat coast near there
                double tlat = klat - 3.56, tlon = klon - 2.07, best = 1e9, stepM = 500, clock = Time.realtimeSinceStartup; int tried = 0;
                for (int i = -90; i <= 90; i++) { if (i % 6 == 0) yield return null;
                    for (int j = -90; j <= 90; j++) {
                        double la = tlat, lo = tlon; Shift(ref la, ref lo, j * stepM, i * stepM); double h = Ground(la, lo); if (h < 4 || h > 60) continue;
                        if ((Dir(la, lo) - k).magnitude * pqs.radius < 15000) continue; tried++;
                        double lo_ = h, hi_ = h; for (int q = 0; q < 12; q++) { double a = la, b = lo, r = q < 6 ? 350 : 750; Shift(ref a, ref b, -200 + r * Math.Cos(q * Math.PI / 3), r * Math.Sin(q * Math.PI / 3)); double g = Ground(a, b); lo_ = Math.Min(lo_, g); hi_ = Math.Max(hi_, g); }
                        if (lo_ < 1.5) continue; double sea = 0; for (double e = 800; e <= 4000; e += 400) { double a = la, b = lo; Shift(ref a, ref b, e, 0); if (Ground(a, b) < -1) { sea = e; break; } }
                        if (sea == 0) continue; double score = (hi_ - lo_) + Math.Sqrt(i * i + j * j) * .25 + sea / 400; if (score < best) { best = score; lat = la; lon = lo; alt = Math.Max(4, (lo_ + hi_) / 2); ok = true; } } }
                Info.Log("searched the coast: " + tried + " candidates, best score " + best.ToString("F1") + ", " + (Time.realtimeSinceStartup - clock).ToString("F1") + " s");
                if (ok) try { Directory.CreateDirectory(Info.Root + "PluginData"); var o = new ConfigNode(); var c = System.Globalization.CultureInfo.InvariantCulture; o.AddValue("latitude", lat.ToString("F6", c)); o.AddValue("longitude", lon.ToString("F6", c)); o.AddValue("groundAltitude", alt.ToString("F2", c)); o.Save(file); } catch (Exception e) { Info.Log("could not save the site: " + e.Message); }
            } }
        var vis = gameObject.AddComponent<Visibility>();
        if (!ok) Info.Log("no suitable coast found, Starbase was not built. Set KERBIN latitude and longitude in sites.cfg");
        else try {
            double cl = lat, co = lon; Shift(ref cl, ref co, -200, 50); var g = new GameObject("StarbaseGround"); g.transform.SetParent(pqs.transform, false); var m = g.AddComponent<LevelGround>(); m.sphere = pqs; m.modEnabled = true; m.order = 999990; m.dir = Dir(cl, co); var z = cfg.GetNode(earth ? "EARTH" : "KERBIN"); m.inner = Info.D(z, "flatRadius", earth ? 1500 : 420); m.outer = Info.D(z, "blendRadius", earth ? 4000 : 900);   // the real Earth's ground has a point only every 330 m, so the flat patch must be wider there
             m.altitude = alt;
            Call(pqs, "SetupMods"); Call(pqs, "SetupBuildDelegates", false); if (pqs.isStarted) pqs.RebuildSphere();
            Info.Log("Starbase at " + lat.ToString("F5") + ", " + lon.ToString("F5") + ", ground wanted " + alt.ToString("F2") + " m, terrain now gives " + Ground(lat, lon).ToString("F2") + " m");
            var s = Pad(Info.Site, lat, lon, alt + 6, 0); Add(s, "starbase_farm", Vector3.zero); Add(s, "starbase_bay", new Vector3(-180, -4, 300));
            var sp = new GameObject("spawn"); sp.transform.SetParent(s.transform, false); sp.transform.localPosition = new Vector3(0, (float)Info.D(cfg, "restHeight", 17.412), 0); Register(s, lat, lon); vis.sites.Add(s);
            try {   // the second pad: same layout, placed and turned like the real one. A place to catch, not a launch site
                var n = cfg.GetNode("SECONDPAD"); double a = lat, b = lon, turn = Info.D(n, "turn", -10); Shift(ref a, ref b, Info.D(n, "east", -357), Info.D(n, "north", 63)); var two = Pad(Info.Site + "2", a, b, alt + 6, (float)turn); vis.sites.Add(two);
                Vector3 at = s.transform.InverseTransformPoint(two.transform.position); Info.Log("second pad at " + a.ToString("F5") + ", " + b.ToString("F5") + ", " + at.ToString("F1") + " m from the first, turned " + turn + ", ground " + Ground(a, b).ToString("F2") + " m");
            } catch (Exception e) { Info.Log("second pad failed: " + e); }
        } catch (Exception e) { Info.Log("Starbase failed: " + e); }
        try {   // Mission Control and Rocket Park, on the grass south-west of KSP's own launch pad
            var j = cfg.GetNode("JOHNSON"); double a = klat, b = klon; Shift(ref a, ref b, Info.D(j, "east", -650), Info.D(j, "north", -550)); var s = Holder("JohnsonSpaceCenter", a, b, Ground(a, b) + 1); Add(s, "jsc_mission", Vector3.zero);
            double c = a, d = b; Shift(ref c, ref d, 0, -140); Add(s, "jsc_saturn", new Vector3(0, (float)(Ground(c, d) - Ground(a, b)), -140)); vis.sites.Add(s); Info.Log("Mission Control at " + a.ToString("F5") + ", " + b.ToString("F5") + ", ground " + Ground(a, b).ToString("F1") + " m");
        } catch (Exception e) { Info.Log("Mission Control failed: " + e); }
        try { Rename(); } catch (Exception e) { Info.Log("rename failed: " + e); }
    }
    static void Call(object o, string n, params object[] a) { var m = o.GetType().GetMethod(n, Info.Any); if (m == null) Info.Log("missing method " + n); else m.Invoke(o, a); }
    GameObject Holder(string name, double lat, double lon, double alt) {
        var g = new GameObject(name); g.transform.SetParent(pqs.transform, false); Vector3d up = Dir(lat, lon); g.transform.localPosition = up * (pqs.radius + alt); g.transform.localRotation = Quaternion.LookRotation(North(lat, lon), up); return g;
    }
    /// One launch pad with its tower. The catch arms are parked open; the booster catch plugin finds them by name and turns them.
    GameObject Pad(string name, double lat, double lon, double alt, float turn) {
        var s = Holder(name, lat, lon, alt); s.transform.localRotation *= Quaternion.Euler(0, turn, 0); foreach (var p in new[] { "pad", "tower", "arms" }) Add(s, "starbase_" + p, Vector3.zero);
        Add(s, "starbase_arm_e", new Vector3(6.9f, 96, 18.4f), -17); Add(s, "starbase_arm_w", new Vector3(-6.9f, 96, 18.4f), 17); return s;
    }
    static void Add(GameObject parent, string model, Vector3 at, float turn = 0) {
        var g = GameDatabase.Instance.GetModel("StarbaseJSC/Models/" + model); if (g == null) { Info.Log("model missing: " + model); return; }
        g.name = model; g.transform.SetParent(parent.transform, false); g.transform.localPosition = at; g.transform.localRotation = Quaternion.Euler(0, turn, 0); g.SetActive(true); foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 15;
    }
    void Register(GameObject s, double lat, double lon) {
        var p = new PSystemSetup.SpaceCenterFacility.SpawnPoint { name = Info.Site, spawnTransformURL = "spawn" };
        var f = new PSystemSetup.SpaceCenterFacility { name = "LaunchPad" /* KSP turns this into its own facility type at launch and stops on any other name; it looks sites up by facilityName */, facilityName = Info.Site, facilityDisplayName = Info.Site, pqsName = pqs.gameObject.name, facilityTransformName = Info.Site, facilityPQS = pqs, hostBody = body, facilityTransform = s.transform, editorFacility = EditorFacility.VAB, spawnPoints = new[] { p } };
        p.Setup(f); var all = PSystemSetup.Instance.SpaceCenterFacilities.ToList(); all.Add(f); PSystemSetup.Instance.SpaceCenterFacilities = all.ToArray(); var found = PSystemSetup.Instance.GetSpaceCenterFacility(Info.Site); var own = PSystemSetup.Instance.GetSpaceCenterFacility("LaunchPad");
        Info.Place = s.transform; Info.Body = body; Info.Lat = lat; Info.Lon = lon; Info.Ready = found == f && own != null && own != f && f.GetSpawnPoint(Info.Site) != null && EditorEnumExtensions.GetFacility(f) == SpaceCenterFacility.LaunchPad; Info.Log("launch site registered: " + Info.Ready);
    }
    static void Rename() {
        var t = Localizer.Tags; int n = 0; foreach (var key in t.Keys.ToList()) { string v = t[key]; if (v == null) continue; string w = v == "KSC" ? "JSC" : v.Replace("Kerbal Space Center", "Johnson Space Center"); if (w != v) { t[key] = w; n++; } } Info.Log("renamed " + n + " texts");
    }
}
/// Mission control's radio name, and the same pad switch when you click KSP's own launch pad.
[KSPAddon(KSPAddon.Startup.SpaceCentre, false)]
public class Station : MonoBehaviour {
    Rect w = new Rect(-1, 60, 250, 50); LaunchSiteFacility pad; float next;
    void Start() { foreach (var h in FindObjectsOfType<CommNet.CommNetHome>()) if (h.isKSC) h.displaynodeName = "Johnson Space Center"; }
    void Update() { if (!Info.Ready || Time.realtimeSinceStartup < next) return; next = Time.realtimeSinceStartup + .5f; if (pad == null) pad = FindObjectsOfType<LaunchSiteFacility>().FirstOrDefault(p => p.facilityType == EditorFacility.VAB); if (pad != null && pad.launchSiteName != Info.Chosen) Apply(); }
    void Apply() {
        if (pad != null) pad.launchSiteName = Info.Chosen; var d = KSP.UI.Screens.VesselSpawnDialog.Instance; if (d == null || !d.Visible) return;
        var f = d.GetType().GetField("launchSiteFacility", Info.Any); var o = f == null ? null : f.GetValue(d) as LaunchSiteFacility; if (o == null || o == pad) { var n = d.GetType().GetField("siteName", Info.Any); if (n != null) n.SetValue(d, Info.Chosen); }
    }
    void OnGUI() {
        var d = KSP.UI.Screens.VesselSpawnDialog.Instance; if (!Info.Ready || pad == null || d == null || !d.Visible) return; var f = d.GetType().GetField("launchSiteFacility", Info.Any); var o = f == null ? null : f.GetValue(d) as LaunchSiteFacility; if (o != null && o != pad) return;   // the runway has its own list
        GUI.skin = HighLogic.Skin; if (w.x < 0) w.x = Screen.width - 270; w = GUILayout.Window(774412, w, Draw, "This rocket launches from");
    }
    void Draw(int id) { if (Info.Switch()) { Apply(); } GUI.DragWindow(); }
}
/// A small switch in the assembly building: launch from Starbase or from the space center's own pad.
[KSPAddon(KSPAddon.Startup.EditorAny, false)]
public class Chooser : MonoBehaviour {
    Rect w = new Rect(-1, 60, 250, 50); float next; bool told;
    void Update() { if (!Info.Ready || EditorDriver.editorFacility != EditorFacility.VAB || EditorLogic.fetch == null || Time.realtimeSinceStartup < next) return; next = Time.realtimeSinceStartup + 1; if (EditorLogic.fetch.launchSiteName != Info.Chosen) Apply(); }
    void Apply() {
        EditorLogic.fetch.launchSiteName = Info.Chosen;
        try { var T = typeof(EditorDriver); var l = EditorDriver.ValidLaunchSites; if (l != null && !l.Contains(Info.Chosen)) l.Add(Info.Chosen); var m = T.GetMethod("setLaunchSite", Info.Any); object r = m == null ? null : m.Invoke(m.IsStatic ? null : FindObjectOfType<EditorDriver>(), new object[] { Info.Chosen }); if (!told) { told = true; Info.Log("editor launch site " + Info.Chosen + ", accepted: " + r); } }
        catch (Exception e) { if (!told) { told = true; Info.Log("editor launch site: " + e); } }
    }
    void OnGUI() { if (!Info.Ready || EditorDriver.editorFacility != EditorFacility.VAB) return; GUI.skin = HighLogic.Skin; if (w.x < 0) w.x = Screen.width - 270; w = GUILayout.Window(774411, w, Draw, "This rocket launches from"); }
    void Draw(int id) { if (Info.Switch()) { told = false; Apply(); } GUI.DragWindow(); }
}
/// Starbase's marker in map view and the tracking station: KSP's own launch site marker, the kind the space center has. Clicking it in flight offers "Activate Navigation", which puts Starbase on the navball.
public class Marker : MonoBehaviour {
    IEnumerator Start() {
        var F = typeof(MapView).GetField("siteNodes", Info.Any); List<SiteNode> all = null;
        for (int i = 0; i < 600; i++) { all = MapView.fetch == null || F == null ? null : F.GetValue(MapView.fetch) as List<SiteNode>; if (all != null && all.Count > 0 && PSystemSetup.Instance != null && Info.Place != null) break; yield return null; }   // KSP adds the space center's marker first
        if (all == null || Info.Place == null || !Info.Ready) { Info.Log("map marker not added: " + (Info.Ready ? "map not ready" : "Starbase is not there")); yield break; }
        try {
            var point = new LaunchSite.SpawnPoint { name = Info.Site, spawnTransformURL = "spawn", latitude = Info.Lat, longitude = Info.Lon, latlonaltSet = true };
            var site = new LaunchSite(Info.Site, Info.Body.pqsController.gameObject.name, Info.Site, new[] { point }, Info.Site, EditorFacility.VAB) { launchSiteTransform = Info.Place, launchsitePQS = Info.Body.pqsController, nodeType = KSP.UI.Screens.Mapview.MapNode.SiteType.LaunchSite };
            typeof(LaunchSite).GetField("body", Info.Any).SetValue(site, Info.Body);   // KSP reads this from a DLC-style site; ours has none. The site is only for the marker and is not registered anywhere
            var node = SiteNode.Spawn(site); typeof(SiteNode).GetField("showNode", Info.Any).SetValue(node, MapView.MapIsEnabled); all.Add(node);
            Info.Log("map marker added in " + HighLogic.LoadedScene + " at " + node.wayPoint.latitude.ToString("F5") + ", " + node.wayPoint.longitude.ToString("F5") + ", name " + node.wayPoint.name + ", can navigate " + node.wayPoint.isNavigatable);
        } catch (Exception e) { Info.Log("map marker failed: " + e); }
    }
}
[KSPAddon(KSPAddon.Startup.Flight, false)] public class FlightMarker : Marker { }
[KSPAddon(KSPAddon.Startup.TrackingStation, false)] public class TrackingMarker : Marker { }
}
