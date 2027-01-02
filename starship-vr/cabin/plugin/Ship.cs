// What KSP and our autopilot know about the ship, and the camera outside.
using System; using System.Collections.Generic; using System.Reflection; using UnityEngine;
namespace StarshipCabin
{
    public static class Cabins
    {
        public const string Name = "StarshipV3.shipCabin"; public static bool Is(Part p) { return p != null && p.partInfo != null && p.partInfo.name == Name; }
        public static Part In(Vessel v) { if (v != null && v.loaded) foreach (Part p in v.parts) if (Is(p) && p.protoModuleCrew.Count > 0) return p; return null; }
        public static string Target(Vessel v) { return v.targetObject == null ? "" : v.targetObject.GetName(); }
        public static void Push(Vessel v, out double now, out double most) { now = most = 0; foreach (ModuleEngines e in v.FindPartModulesImplementing<ModuleEngines>()) if (e.EngineIgnited && !e.flameout) { now += e.finalThrust; most += e.maxThrust * e.thrustPercentage / 100; } }
        public static double Speed(Vessel v, out string kind) { var m = FlightGlobals.speedDisplayMode; if (m == FlightGlobals.SpeedDisplayModes.Target && v.targetObject != null) { kind = "the target"; return (v.obt_velocity - (Vector3d)v.targetObject.GetObtVelocity()).magnitude; } if (m == FlightGlobals.SpeedDisplayModes.Surface) { kind = "the ground"; return v.srfSpeed; } kind = "the stars (orbit)"; return v.obt_speed; }
        public struct Kind { public string name, words; public double tons; }
        public static List<Kind> Stores(Vessel v)
        {
            var most = new Dictionary<string, double>(); foreach (Part p in v.parts) foreach (PartResource r in p.Resources) { double a; most.TryGetValue(r.resourceName, out a); most[r.resourceName] = a + r.maxAmount * (r.info.density > 0 ? r.info.density : 0); } var l = new List<Kind>(); foreach (var q in most) if (q.Value > 0) l.Add(new Kind { name = q.Key, words = Words(q.Key), tons = q.Value }); l.Sort((a, b) => b.tons.CompareTo(a.tons)); if (l.Count > 3) l.RemoveRange(3, l.Count - 3); if (most.ContainsKey("ElectricCharge")) l.Add(new Kind { name = "ElectricCharge", words = "Batteries" }); return l;
        }
        static string Words(string n) { var d = PartResourceLibrary.Instance.GetDefinition(n); string s = d == null || string.IsNullOrEmpty(d.displayName) ? n : d.displayName; int i = s.IndexOf('^'); if (i > 0) s = s.Substring(0, i); return s.Length > 18 ? s.Substring(0, 18) : s; }
        public static void Store(Vessel v, string n, out double a, out double m) { a = m = 0; foreach (Part p in v.parts) { PartResource r = p.Resources[n]; if (r != null) { a += r.amount; m += r.maxAmount; } } }
        public static double Weight(string n) { var d = PartResourceLibrary.Instance.GetDefinition(n); return d == null ? 0 : d.density; }
        /// may people walk about now? Felt: push towards the floor, m/s2. Engines push along the ship, so their push holds you to the floor too
        public static string No(Part p, out double felt)
        {
            Vessel v = p.vessel; felt = 0; double g = v.graviticAcceleration.magnitude; if (v.LandedOrSplashed) { float c = Vector3.Dot(p.transform.up, ((Vector3)(v.CoMD - v.mainBody.position)).normalized); if (c < .8f) return "Starship has to stand upright for that"; felt = g * c; return null; }
            if (v.mainBody.atmosphere && v.altitude < v.mainBody.atmosphereDepth) return "Stay in your seat until Starship has landed or is in space"; double now, most; Push(v, out now, out most); felt = v.totalMass > 0 ? now / v.totalMass : 0; return felt > 6 ? "Stay in your seat while the engines push this hard" : null;
        }
    }
    /// our autopilot (StarshipAutopilot), found by name: nothing here breaks when it is missing
    public class Pilot
    {
        readonly Type t; readonly FieldInfo on, panel; readonly MethodInfo set; UnityEngine.Object hud; float looked = -9;
        public Pilot() { foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) if ((t = a.GetType("StarshipAutopilot.Hud", false)) != null) break; if (t == null) return; on = t.GetField("ShipAuto", BindingFlags.Public | BindingFlags.Static); panel = t.GetField("p", BindingFlags.NonPublic | BindingFlags.Instance); set = t.GetMethod("SetShip", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(bool) }, null); Look.Log("autopilot found, switch " + (on != null && set != null) + ", words " + (panel != null)); }
        object Hud { get { if (hud == null && t != null && Time.unscaledTime - looked > 2) { looked = Time.unscaledTime; hud = UnityEngine.Object.FindObjectOfType(t); } return hud == null ? null : hud; } }
        public bool There { get { return on != null && set != null && Hud != null; } } public bool On { get { return on != null && Hud != null && (bool)on.GetValue(null); } }
        public void Flip() { if (There) set.Invoke(Hud, new object[] { !On }); }          // what its own switch does
        static string Get(object p, string n) { FieldInfo f = p.GetType().GetField(n); return f == null ? "" : f.GetValue(p) as string ?? ""; }
        public string Words { get { object h = Hud, p = h == null || panel == null ? null : panel.GetValue(h); if (p == null) return ""; string a = Get(p, "phase").Trim(), b = Get(p, "big").Trim(), s = a == "" || b == "" ? a + b : a + ": " + b; s = s.Replace('\n', ' '); return s.Length > 64 ? s.Substring(0, 61) + "..." : s; } }
    }
    /// a camera on the heat shield side, looking down along the ship: KSP's own cameras, copied, drawn into a picture
    public class Outside
    {
        static readonly string[] Names = { "GalaxyCamera", "Camera ScaledSpace", "Camera 01", "Camera 00" }; readonly Camera c; readonly RenderTexture t; Material m;
        public Outside() { var g = new GameObject("StarshipCabin belly camera"); UnityEngine.Object.DontDestroyOnLoad(g); c = g.AddComponent<Camera>(); c.enabled = false; t = new RenderTexture(1024, 494, 24, RenderTextureFormat.ARGB32) { name = "belly camera" }; t.Create(); }
        public void Destroy() { if (c != null) UnityEngine.Object.Destroy(c.gameObject); t.Release(); UnityEngine.Object.Destroy(t); if (m != null) UnityEngine.Object.Destroy(m); }
        public void Put(Renderer r) { if (m == null) m = Look.Solid(t); r.sharedMaterial = m; }
        public void Shoot(Part p)
        {
            Transform q = p.transform; Vector3 at = q.TransformPoint(new Vector3(5.2f, .5f, 0)); Quaternion way = Quaternion.LookRotation(q.TransformDirection(new Vector3(.25f, -1, 0)), q.TransformDirection(Vector3.right)); bool first = true;
            foreach (string n in Names) foreach (Camera s in Camera.allCameras) { if (s.name != n) continue; c.CopyFrom(s); c.enabled = false; c.stereoTargetEye = StereoTargetEyeMask.None; c.targetTexture = t; c.rect = new Rect(0, 0, 1, 1); c.ResetProjectionMatrix(); c.ResetWorldToCameraMatrix(); c.fieldOfView = 75; c.aspect = 1600f / 772; if (first) { c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.black; first = false; } bool near = n.StartsWith("Camera 0", StringComparison.Ordinal); c.transform.position = near ? at : s.transform.position; c.transform.rotation = way; if (n == "Camera 00") c.nearClipPlane = .3f; c.Render(); break; }
        }
    }
}
