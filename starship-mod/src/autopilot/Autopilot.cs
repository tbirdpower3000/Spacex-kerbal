// StarshipAutopilot, the KSP side: Super Heavy flies itself back and is caught by the Starbase tower. Unofficial, fan-made, needs no other mods.
// Core.cs decides where to point and how hard to burn; this file reads the game, works the engines, fins and arms, and holds the booster once caught.
// KSP only simulates craft near the one you're watching, so beyond 55 km the rest of the flight is calculated with the same guidance and the booster is put on the tower when it would have arrived.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Threading; using System.Globalization; using UnityEngine; using KSP.UI.Screens;
namespace StarshipAutopilot {
static class U {
    public static void Log(string s) { Debug.Log("[StarshipAutopilot] " + s); }
    public static V3 V(Vector3d a) { return new V3(a.x, a.y, a.z); } public static Vector3 F(V3 a) { return new Vector3((float)a.x, (float)a.y, (float)a.z); }
    public static readonly CultureInfo C = CultureInfo.InvariantCulture; public static string N(double d) { return d.ToString("R", C); }
    public const string Ship = "StarshipV3.shipEngine", Cluster = "StarshipV3.boostCluster", RideSave = "Starship before booster ride";
    /// A V4 part goes by its V3 name: the same job, so the same handling.
    public static string Plain(string part) { return part.Replace("StarshipV4.", "StarshipV3."); }
    static readonly HashSet<string> Riders = new HashSet<string> { Ship, "StarshipMoon.landerEngine", "StarshipRefuel.depotEngine" }; public static bool Rider(string part) { return Riders.Contains(Plain(part)); }      // engine sections that ride on the booster: Starship, the Moon lander, the depot
    public static World Planet(CelestialBody b) {       // the air is tabulated once, so the guidance can also run on another thread
        double top = b.atmosphere ? b.atmosphereDepth : 0; const int n = 2000; var t = new Air[n + 2]; for (int i = 0; i < n + 2; i++) { double h = top * i / n, p = b.GetPressure(h), T = b.GetTemperature(h), d = b.GetDensity(p, T); t[i] = new Air { p = p, rho = d, sound = Math.Max(150, d > 0 ? b.GetSpeedOfSound(p, d) : 300) }; }
        return new World { mu = b.gravParameter, radius = b.Radius, top = top, spin = V(b.angularVelocity), air = h => { double x = Math.Max(0, Math.Min(n, h / Math.Max(1, top) * n)); int i = (int)x; double k = x - i; Air a = t[i], c = t[i + 1]; return new Air { p = a.p + (c.p - a.p) * k, rho = a.rho + (c.rho - a.rho) * k, sound = a.sound + (c.sound - a.sound) * k }; } };
    }
}
/// The towers built by StarbaseJSC, if there are any: where they are, and their two arms. Super Heavy always goes back to the first, where it launched; Starship takes whichever is free.
class Tower {
    public Transform root, east, west; public const float Rail = 96.9f, Parked = 17f, Shut = -2f, Rate = 3.8f; float open = Parked; public string Name { get { return root.name == "Starbase" ? "the tower" : "the second tower"; } }
    static readonly List<Tower> all = new List<Tower>(); static float look = -99; static CelestialBody on;
    public static List<Tower> All(CelestialBody b) {
        if (b == null || b.pqsController == null) return new List<Tower>(); bool gone = all.RemoveAll(t => t.root == null) > 0; if (on == b && !gone && all.Count > 0 && Time.realtimeSinceStartup < look + (all.Count < 2 ? 5 : 60)) return all;
        on = b; look = Time.realtimeSinceStartup; foreach (Transform t in b.pqsController.transform) if ((t.name == "Starbase" || t.name == "Starbase2") && !all.Any(o => o.root == t)) all.Add(new Tower { root = t, east = t.Find("starbase_arm_e"), west = t.Find("starbase_arm_w") }); all.RemoveAll(t => t.root.parent != b.pqsController.transform); all.Sort((x, y) => string.CompareOrdinal(x.root.name, y.root.name)); return all;
    }
    public static Tower Find(CelestialBody b) { return All(b).FirstOrDefault(t => t.root.name == "Starbase"); }
    /// Whatever stands on this tower's mount or hangs in its arms, or is on its way there. Bits of wreckage don't count.
    public bool Free(Vessel me) {
        foreach (var o in FlightGlobals.Vessels) { if (o == me || o == null) continue; if ((o.loaded ? o.parts.Count : o.protoVessel != null ? o.protoVessel.protoPartSnapshots.Count : 0) < 4) continue; Vector3 d = root.InverseTransformPoint(o.GetWorldPos3D()); if (new Vector2(d.x, d.z).magnitude < 40 && d.y > -20 && d.y < 260) return false; if (o.loaded && root.name == "Starbase") { var m = o.FindPartModuleImplementing<ModuleBoosterReturn>(); if (m != null && m.flying && m.OnTower) return false; } }
        return root.name != "Starbase" || !Records.Coming;
    }
    float eastY = float.NaN, westY; public void Sag(float d) { if (east == null || west == null) return; if (float.IsNaN(eastY)) { eastY = east.localPosition.y; westY = west.localPosition.y; } var a = east.localPosition; a.y = eastY + d; east.localPosition = a; a = west.localPosition; a.y = westY + d; west.localPosition = a; }      // the arms dip while they take the weight
    public Vector3 Catch { get { return root.TransformPoint(0, Rail, 0); } }
    public float claimed = -9;                       // when a ship last used the arms; otherwise they park open
    public bool Closed { get { return open <= Shut + .1f; } }
    public void Move(bool close, float dt) { open = Mathf.MoveTowards(open, close ? Shut : Parked, Rate * dt); if (east) east.localRotation = Quaternion.Euler(0, -open, 0); if (west) west.localRotation = Quaternion.Euler(0, open, 0); }
    public void Ignore(Vessel v) { var mine = root.GetComponentsInChildren<Collider>(true).Where(c => { var t = c.transform; while (t != null && t != root) { if (t.name.StartsWith("starbase_arm")) return true; t = t.parent; } return false; }).ToArray(); foreach (var p in v.parts) foreach (var c in p.GetComponentsInChildren<Collider>()) foreach (var a in mine) if (c != null && !c.isTrigger && c.enabled && a.enabled && a.gameObject.activeInHierarchy) Physics.IgnoreCollision(a, c, true); }
}
/// Steers with a grid fin while the booster falls tail first.
/// The fins stay out for the whole flight, like the real ones (the project owner's choice). They can be folded flat against the hull by hand; the autopilot opens them again for the way back.
public class ModuleGridFin : PartModule, ITorqueProvider, IMultipleDragCube {
    [KSPField] public float hinge = .4f;              // hinge line, metres out from this part's origin
    [KSPField] public float swing = 22.5f;            // degrees a second
    [KSPField(isPersistant = true)] public bool open = true; float fold = -1; Vector3 seat, com;      // fold: 0 = out, 90 = flat against the hull
    [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Grid fins")] public string mode = "";
    [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Open or fold the grid fins")] public void Toggle() { bool to = !open; if (vessel != null) All(vessel, to); else if (EditorLogic.fetch != null && EditorLogic.fetch.ship != null) foreach (var p in EditorLogic.fetch.ship.parts) foreach (var f in p.FindModulesImplementing<ModuleGridFin>()) f.open = to; open = to; }
    [KSPAction("Open or fold grid fins")] public void ToggleAction(KSPActionParam p) { open = !open; }
    [KSPAction("Open grid fins")] public void OpenAction(KSPActionParam p) { open = true; }
    [KSPAction("Fold grid fins")] public void FoldAction(KSPActionParam p) { open = false; }
    public static void All(Vessel v, bool to) { foreach (var f in v.FindPartModulesImplementing<ModuleGridFin>()) f.open = to; }
    bool Find() { if (mesh != null) return true; mesh = part.FindModelTransform("model"); if (mesh == null) return false; rest = mesh.localRotation; seat = mesh.localPosition; com = part.CoMOffset; return true; }
    void Pose() {
        if (!Find()) return; Vector3 pin = new Vector3(hinge, 0, 0); Quaternion q = Quaternion.AngleAxis(fold, Vector3.forward); mesh.localPosition = pin + q * (seat - pin); mesh.localRotation = q * rest * Quaternion.AngleAxis(angle, Vector3.right);
        mode = fold < .1f ? "Open" : fold > 89.9f ? "Folded" : "Moving";
    }
    void Shape() { float k = Mathf.Cos(fold * Mathf.Deg2Rad); part.DragCubes.SetCubeWeight("Open", k); part.DragCubes.SetCubeWeight("Folded", 1 - k); Vector3 pin = new Vector3(hinge, 0, 0); part.CoMOffset = part.CoPOffset = part.CoLOffset = pin + Quaternion.AngleAxis(fold, Vector3.forward) * (com - pin); }
    bool Swing(float dt) { float to = open ? 0 : 90; if (fold < 0) fold = to; else if (fold == to) return false; else fold = Mathf.MoveTowards(fold, to, swing * dt); Shape(); return true; }
    public string[] GetDragCubeNames() { return new[] { "Open", "Folded" }; }
    public void AssumeDragCubePosition(string name) { float was = fold; fold = name == "Folded" ? 90 : 0; Pose(); fold = was; }
    public bool UsesProceduralDragCubes() { return false; }
    public bool IsMultipleCubesActive { get { return true; } }
    public void Update() { if (HighLogic.LoadedSceneIsEditor && Find()) { Swing(Time.deltaTime); Pose(); } }
    [KSPField] public float force = 11.6f;            // kN of side force for each kPa of airflow at full deflection. Our estimate
    [KSPField] public float maxAngle = 22f;
    [KSPField(guiActive = true, guiName = "Grid fin", guiFormat = "0", guiUnits = " deg")] public float angle;
    float u; Transform mesh; Quaternion rest; ModuleBoosterReturn brain; int seen = -1;
    public override void OnStart(StartState s) { if (Find()) { Swing(0); Pose(); } }
    bool Working { get { if (vessel == null || fold > .1f) return false; if (seen != vessel.parts.Count) { seen = vessel.parts.Count; brain = vessel.FindPartModuleImplementing<ModuleBoosterReturn>(); } return brain != null && brain.Alone && !brain.caught && Vector3.Dot(vessel.srf_velocity.normalized, part.partTransform.up) < -.5f; } }
    Vector3 Push { get { return Vector3.Cross(part.partTransform.up, part.partTransform.right); } }          // sideways to the fin; its shaft is the part's own x axis
    public void FixedUpdate() {
        if (!HighLogic.LoadedSceneIsFlight || vessel == null || vessel.packed) return; float want = 0; Swing(TimeWarp.fixedDeltaTime);
        if (Working && vessel.dynamicPressurekPa > .05) { Transform r = vessel.ReferenceTransform; var c = vessel.ctrlState; Vector3 turn = -(r.right * c.pitch + r.up * c.roll + r.forward * c.yaw), arm = part.partTransform.position - vessel.CoM, up = part.partTransform.up, along = up * Vector3.Dot(arm, up); want = Mathf.Clamp(Vector3.Dot(Vector3.Cross(along, Push).normalized, turn) + Vector3.Dot(Vector3.Cross(arm - along, Push).normalized, turn), -1, 1); }
        u = Mathf.MoveTowards(u, want, 5 * TimeWarp.fixedDeltaTime); angle = u * maxAngle; Pose();
        if (Mathf.Abs(u) > .001f && Working) part.AddForceAtPosition(Push * (u * force * (float)vessel.dynamicPressurekPa), part.partTransform.position);
    }
    public void GetPotentialTorque(out Vector3 pos, out Vector3 neg) { pos = neg = Vector3.zero; if (vessel == null || vessel.ReferenceTransform == null || !Working) return; Vector3 t = vessel.ReferenceTransform.InverseTransformDirection(Vector3.Cross(part.partTransform.position - vessel.CoM, Push * (force * (float)vessel.dynamicPressurekPa))); pos = neg = new Vector3(Mathf.Abs(t.x), Mathf.Abs(t.y), Mathf.Abs(t.z)); }
    public override string GetInfo() { return "Stays open like the real one, and can be folded by hand. Steers Super Heavy while it falls tail first."; }
}
/// Hanging in a tower's arms: the same for both ships.
public class ModuleTowerHeld : PartModule {
    [KSPField] public float pinHeight = 1.8f;         // where the arms take hold, metres above this part's origin
    [KSPField(isPersistant = true)] public bool caught; internal Tower tower; GameObject anchor; Joint hold; Damper soft; Vector3 restP; Quaternion restR; protected string who = "booster";
    public virtual bool OnTower { get { return caught; } }
    protected virtual Quaternion Facing { get { return Quaternion.LookRotation(tower.root.forward, tower.root.up); } }
    internal virtual Tower Whose() { return Tower.Find(vessel.mainBody); }
    protected void Pose(out Vector3 p, out Quaternion r) { r = Facing; p = tower.Catch - tower.root.up * pinHeight; }
    protected void LetGo() { if (hold) Destroy(hold); if (anchor) Destroy(anchor); }
    protected void Stay() { part.PermanentGroundContact = true; if (vessel != null) { vessel.Landed = true; vessel.skipGroundPositioning = true; if (vessel.mainBody.pqsController != null) { vessel.PQSminLevel = vessel.mainBody.pqsController.minLevel; vessel.PQSmaxLevel = vessel.mainBody.pqsController.maxLevel; } } }
    protected void Grab(bool snap) {
        tower = Whose(); if (tower == null) return; if (hold) Destroy(hold); if (anchor) Destroy(anchor); tower.Ignore(vessel); Vector3 p; Quaternion r; Pose(out p, out r); if (snap) { vessel.SetRotation(r, true); vessel.SetPosition(p, true); vessel.SetWorldVelocity(Vector3d.zero); }
        Transform root = tower.root, me = part.partTransform; anchor = new GameObject("StarshipCatch"); anchor.transform.SetParent(root, true); anchor.transform.position = me.position; anchor.transform.rotation = me.rotation; var rb = anchor.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false; rb.interpolation = RigidbodyInterpolation.None;
        var j = part.gameObject.AddComponent<FixedJoint>(); j.connectedBody = rb; j.breakForce = float.PositiveInfinity; j.breakTorque = float.PositiveInfinity; hold = j; soft = null; if (snap) return;
        // the arms take over with the movement the booster has now, then bring it to rest
        Vector3 spin = part.rb.angularVelocity, move = (Vector3)vessel.srf_velocity + Vector3.Cross(spin, me.position - (Vector3)vessel.CoMD); float ang; Vector3 ax; Quaternion dq = Quaternion.Inverse(root.rotation) * me.rotation * Quaternion.Inverse(Quaternion.Inverse(root.rotation) * r); dq.ToAngleAxis(out ang, out ax); if (ang > 180) ang -= 360; if (Mathf.Abs(ang) < .001f || float.IsInfinity(ax.x)) { ang = 0; ax = Vector3.up; }
        restP = root.InverseTransformPoint(p); restR = Quaternion.Inverse(root.rotation) * r; soft = new Damper { p = U.V((Vector3d)(root.InverseTransformPoint(me.position) - restP)), v = U.V((Vector3d)root.InverseTransformDirection(move)), lean = U.V((Vector3d)(ax * ang * Mathf.Deg2Rad)), spin = U.V((Vector3d)root.InverseTransformDirection(spin)) };
        U.Log("the arms took the " + who + " at " + move.magnitude.ToString("F1") + " m/s, " + soft.p.Mag.ToString("F1") + " m from the resting place, turned " + ang.ToString("F1") + " deg");
    }
    protected void Settle() {
        if (!OnTower || vessel == null) return; if (tower == null) tower = Whose(); if (tower == null) return; tower.claimed = Time.time; tower.Move(true, TimeWarp.fixedDeltaTime * (soft == null ? 100 : 1)); if (soft == null || !anchor || vessel.packed) return;
        soft.Step(TimeWarp.fixedDeltaTime); Vector3 l = U.F(soft.lean); Quaternion q = Quaternion.AngleAxis(l.magnitude * Mathf.Rad2Deg, l.sqrMagnitude > 1e-12f ? l.normalized : Vector3.up) * restR; var rb = anchor.GetComponent<Rigidbody>(); rb.MovePosition(tower.root.TransformPoint(restP + U.F(soft.p))); rb.MoveRotation(tower.root.rotation * q); tower.Sag(Mathf.Clamp((float)soft.p.y, -2, .4f));
        if (soft.Still) { U.Log(who + " at rest on the arms; they sank " + (-soft.sink).ToString("F1") + " m, hardest pull " + soft.peak.ToString("F1") + " m/s2"); soft = null; tower.Sag(0); }
    }
}
/// The booster's flight computer.
public class ModuleBoosterReturn : ModuleTowerHeld {
    Guard guard; Guide guarded; string faulty = "";
    // every reading and order goes through the guard; a refused one is written to the log once
    Order Guarded(Craft s)
    {
        if (guard == null || guarded != g) { guard = new Guard(); guarded = g; }
        Order o = guard.Step(g, s, TimeWarp.fixedDeltaTime);
        if (guard.fault != faulty)
        {
            faulty = guard.fault;
            U.Log(faulty == "" ? "booster readings are good again" : "booster: refused a bad " + faulty);
        }
        if (g.here && !moved) Elsewhere();
        return o;
    }
    [KSPField] public float engineArm = 60f;          // how far the engines' pivots sit below this part's origin, metres
    [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Super Heavy flown by"), UI_Toggle(enabledText = "Autopilot", disabledText = "You")] public bool armed = true;      // the HUD's switch. By hand only counts while you are at its controls: left alone, the autopilot flies it
    [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Separate when it's time"), UI_Toggle(enabledText = "By itself", disabledText = "By hand")] public bool letGo = false;
    [KSPField(isPersistant = true)] public bool flying, hadShip; public bool Hands { get { return !armed && vessel == FlightGlobals.ActiveVessel; } } bool handsWas; public double margin, rate; double marginAt; double lastNeed; bool sent; [KSPField(isPersistant = true)] public string home = "";      // lat, lon, alt, rotation of this part when it's back, and whether that's on the tower
    [KSPField(guiActive = true, guiName = "Booster")] public string state = "Ready";
    // how far the ship it let go has pulled away since then, m; plenty when there's none near
    Part rider; double beside;
    double Gap()
    {
        if (rider == null || rider.vessel == null || rider.vessel == vessel) return 1e9;
        double d = (rider.partTransform.position - part.partTransform.position).magnitude;
        if (beside <= 0) beside = d;
        return d - beside;
    }
    void FindRider()
    {
        beside = 0;
        rider = FlightGlobals.VesselsLoaded.Where(v => v != vessel).SelectMany(v => v.parts)
            .Where(p => U.Rider(p.partInfo.name))
            .OrderBy(p => (p.partTransform.position - part.partTransform.position).sqrMagnitude).FirstOrDefault();
        if (rider != null && (rider.partTransform.position - part.partTransform.position).magnitude > 200) rider = null;
    }
    public Guide g; public Order last; public double fuel, need = -1; public bool Alone; public bool lost; int parts = -1; World world; Booster own; bool hooked; Vessel on; float closeSoon; bool finsOut; float nextIgnore, nextAgain; double nextNeed, nextLog; bool busy; int staging; StreamWriter csv;
    ModuleEnginesFX[] sets; MultiModeEngine modes; volatile Answer answer; class Answer { public bool ok; public double time, left, ut; public string why; }

    [KSPAction("Fly the booster home now")] public void HomeAction(KSPActionParam p) { if (Alone && !flying && !caught) Begin(); }
    [KSPEvent(guiActive = true, guiName = "Fly home now")] public void HomeNow() { if (Alone && !flying && !caught) Begin(); }

    public override void OnStart(StartState s) { if (!HighLogic.LoadedSceneIsFlight) return; GameEvents.onVesselGoOffRails.Add(OffRails); GameEvents.onVesselChange.Add(Changed); if (caught) Keep(); }
    public void OnDestroy() { GameEvents.onVesselGoOffRails.Remove(OffRails); GameEvents.onVesselChange.Remove(Changed); Unhook(); LetGo(); if (csv != null) csv.Close(); }
    void Changed(Vessel v) { if (hooked && vessel != null) vessel.vesselRanges = Far(); }
    static VesselRanges Far() { var r = new VesselRanges(); foreach (var s in new[] { r.flying, r.subOrbital, r.orbit, r.escaping }) { s.load = 70000; s.unload = 75000; s.unpack = 60000; s.pack = 66000; } return r; }

    IEnumerable<Part> Mine() { var q = new Stack<Part>(); q.Push(part); while (q.Count > 0) { var p = q.Pop(); yield return p; foreach (var c in p.children) q.Push(c); } }      // this section and everything below it
    void Weigh(out double mass, out double prop) { mass = prop = 0; foreach (var p in Mine()) { mass += p.mass; foreach (var r in p.Resources) { double m = r.amount * r.info.density; mass += m; if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer") prop += m; } } }
    public double Fuel() { double m, f; Weigh(out m, out f); return f; } public double SepIn { get { return marginAt <= 0 || rate <= .1 ? -1 : (margin - rate * (Planetarium.GetUniversalTime() - marginAt)) / rate; } }      // seconds until it has only the fuel it needs to get home
    bool FindEngines() {
        if (sets != null) return sets[1] != null; sets = new ModuleEnginesFX[3]; foreach (var p in Mine()) if (U.Plain(p.partInfo.name) == U.Cluster) { modes = p.FindModuleImplementing<MultiModeEngine>(); foreach (var e in p.FindModulesImplementing<ModuleEnginesFX>()) { if (e.engineID == "All33") sets[0] = e; if (e.engineID == "Mid13") sets[1] = e; if (e.engineID == "Center3") sets[2] = e; } }
        if (sets[1] != null) { var c = sets[2]; own = new Booster { f1Vac = c.maxThrust / 3, ispVac = c.atmosphereCurve.Evaluate(0), ispSl = c.atmosphereCurve.Evaluate(1) }; own.f1Sl = own.f1Vac * own.ispSl / own.ispVac; CheckEngines(); } return sets[1] != null;
    }
    public int Lit { get { return lit >= 0 ? lit : sets != null && sets[0] != null && sets[0].EngineIgnited ? 33 : 0; } } public void Pick(int n) { if (FindEngines()) Light(n); }
    int lit = -1; void Light(int n) { if (n == lit) return; lit = n; int k = n == 33 ? 0 : n == 13 ? 1 : n == 3 ? 2 : -1; if (modes != null) modes.autoSwitch = false; for (int i = 0; i < 3; i++) { var e = sets[i]; if (e == null) continue; if (i == k) { e.isEnabled = true; e.manuallyOverridden = false; e.Activate(); } else { if (e.EngineIgnited) e.Shutdown(); e.isEnabled = i == 0 && k < 0; e.manuallyOverridden = !e.isEnabled; } } }

    void Plan() {       // where to come back to: the tower if it launched from there, otherwise the spot it launched from
        tower = Tower.Find(vessel.mainBody); Transform t = part.partTransform; bool onTower = tower != null && (tower.root.position - t.position).magnitude < 3000; Vector3 p = t.position; Quaternion r = t.rotation;
        if (onTower) Pose(out p, out r); var b = vessel.mainBody; Quaternion q = Quaternion.Inverse(b.bodyTransform.rotation) * r; home = string.Join(";", new[] { U.N(b.GetLatitude(p)), U.N(b.GetLongitude(p)), U.N(b.GetAltitude(p)), U.N(q.x), U.N(q.y), U.N(q.z), U.N(q.w), onTower ? "1" : "0" });
        U.Log("will come back to " + (onTower ? "the Starbase tower" : "its launch spot") + ": " + home);
    }
    public override bool OnTower { get { return home.EndsWith(";1"); } }
    double[] Home() { return home.Split(';').Select(x => double.Parse(x, U.C)).ToArray(); }
    void HomePose(out Vector3d p, out Quaternion r) { var h = Home(); var b = vessel.mainBody; p = b.GetWorldSurfacePosition(h[0], h[1], h[2]); r = b.bodyTransform.rotation * new Quaternion((float)h[3], (float)h[4], (float)h[5], (float)h[6]); }
    Guide Make() { if (world == null) world = U.Planet(vessel.mainBody); var b = own.Copy(); return new Guide(world, b) { towerCatch = OnTower, still = 4, tol = 2.2, upright = .988 }; }
    void Aim(Guide q, double comAbove) {       // the target moves with the planet, so it's worked out afresh every step
        q.w.spin = U.V(vessel.mainBody.angularVelocity); if (q.here) return;
        Vector3d p; Quaternion r; HomePose(out p, out r); Vector3 up = r * Vector3.up; q.target = U.V(p + (Vector3d)up * (comAbove - (OnTower ? 0 : .7)) - vessel.mainBody.position); q.away = OnTower && tower != null ? U.V(-tower.root.forward) : U.V(r * Vector3.right);
    }

    void FixedUpdate() {
        if (!HighLogic.LoadedSceneIsFlight || vessel == null || !FlightGlobals.ready) return;
        if (parts != vessel.parts.Count || on != vessel) { parts = vessel.parts.Count; bool ship = vessel.parts.Any(p => U.Rider(p.partInfo.name)); bool was = Alone; Alone = !ship; if (on != vessel) Unhook(); on = vessel; if (ship) hadShip = true; if (!was && Alone && hadShip && !flying && !caught && !vessel.LandedOrSplashed) Begin(); else if (Alone && flying && !caught && !hooked) Begin(); }
        if (vessel.situation == Vessel.Situations.PRELAUNCH && home == "" && !vessel.packed) Plan();
        if (!Alone && lit < 0 && FindEngines()) { sets[1].isEnabled = false; sets[1].manuallyOverridden = true; }        // the 13-engine set is only for the way back
        if (caught) { Settle(); return; } Events["HomeNow"].active = Alone && !flying; if (!Alone) { Watch(); return; }
        if (!hooked) return; var a = answer; if (a != null) { answer = null; busy = false; Arrive(a); return; }
        bool away = vessel != FlightGlobals.ActiveVessel && (vessel.packed || (vessel.GetWorldPos3D() - FlightGlobals.ActiveVessel.GetWorldPos3D()).magnitude > 55000); if (away && !busy && g != null) HandOver();
        if (OnTower && tower != null && g != null && g.phase >= Phase.Landing13) { if (last.closeArms) closeSoon = 1; tower.claimed = Time.time; tower.Move(closeSoon > 0, TimeWarp.fixedDeltaTime); closeSoon -= TimeWarp.fixedDeltaTime; }
    }
    // ------------------------------------------------ on the way up: is it time to separate?
    void Watch() {
        if (vessel != FlightGlobals.ActiveVessel || home == "" || vessel.situation == Vessel.Situations.PRELAUNCH || vessel.packed || !FindEngines()) return; double m; Weigh(out m, out fuel);
        { double t0 = Planetarium.GetUniversalTime(); if (need > 0 && need < 1e4) { double d = fuel - need; if (marginAt > 0 && need != lastNeed && t0 > marginAt + .3) { double k = (margin - d) / (t0 - marginAt); rate = rate <= 0 ? k : rate + (k - rate) * .4; margin = d; marginAt = t0; lastNeed = need; } else if (marginAt <= 0) { margin = d; marginAt = t0; lastNeed = need; } } } if (staging > 0) { if (--staging == 0) StageManager.ActivateNextStage(); return; }
        double now = Planetarium.GetUniversalTime(); if (!busy && now > nextNeed) { nextNeed = now + .7; busy = true; tower = Tower.Find(vessel.mainBody); CheckEngines(); var q = Make(); q.b.dry = m - fuel; Aim(q, -28); V3 r = U.V(vessel.CoMD - vessel.mainBody.position), v = U.V(vessel.srf_velocity); ThreadPool.QueueUserWorkItem(_ => { try { need = q.FuelNeeded(r, v); } catch (Exception e) { need = 1e9; U.Log("fuel check: " + e.Message); } busy = false; }); }
        var dec = part.FindModuleImplementing<ModuleDecouple>(); if ((letGo || Hud.ShipAuto) && !sent && need > 0 && need < 900 && fuel <= need && vessel.altitude > .25 * vessel.mainBody.atmosphereDepth && vessel.verticalSpeed > 0 && sets[0].EngineIgnited && dec != null && !dec.isDecoupled && part.inverseStage == StageManager.CurrentStage - 1) { U.Log("separating with " + fuel.ToString("F0") + " t in the booster, needs " + need.ToString("F0") + " t"); Light(3); staging = 25; sent = true; }
    }
    // ------------------------------------------------ on its own
    void Begin() {
        if (!FindEngines() || home == "") { state = "Can't fly home: " + (home == "" ? "it doesn't know where it launched from" : "no engines"); U.Log(state); return; }
        flying = true; FindRider(); double m; Weigh(out m, out fuel); tower = Tower.Find(vessel.mainBody); own.dry = m - fuel; moved = false; g = Make(); Aim(g, Vector3.Dot(vessel.CoM - part.partTransform.position, part.partTransform.up)); if (vessel.verticalSpeed < -50) g.phase = vessel.dynamicPressurekPa > 1.5 ? Phase.Fins : Phase.Flip;
        lit = -1; Light(0); vessel.ActionGroups.SetGroup(KSPActionGroup.SAS, false); vessel.ActionGroups.SetGroup(KSPActionGroup.RCS, false); finsOut = false; vessel.vesselRanges = Far(); vessel.OnFlyByWire += Fly; hooked = true; busy = false; answer = null; Hud.Show(this); if (OnTower && tower != null) tower.Ignore(vessel);
        try { Directory.CreateDirectory(KSPUtil.ApplicationRootPath + "GameData/StarshipV3/PluginData"); csv = new StreamWriter(KSPUtil.ApplicationRootPath + "GameData/StarshipV3/PluginData/booster-flight.csv") { AutoFlush = true }; csv.WriteLine("ut,phase,altitude_m,speed_ms,vertical_ms,above_target_m,miss_m,fuel_t,engines,throttle,q_kpa,drag_area_m2,tilt_deg,off_centre_m,sideways_ms,pivot_m"); } catch (Exception e) { U.Log("no flight log: " + e.Message); }
        U.Log("booster on its own at " + vessel.altitude.ToString("F0") + " m, " + vessel.srfSpeed.ToString("F0") + " m/s, " + fuel.ToString("F0") + " t of fuel, " + own.dry.ToString("F0") + " t empty");
    }
    void Unhook() { if (hooked && on != null) on.OnFlyByWire -= Fly; hooked = false; }
    // The booster's height above the real ground below it, measured from the ends of its engines, m
    double Above()
    {
        Transform t = part.partTransform;
        return vessel.radarAltitude - engineArm - Vector3.Dot(vessel.CoM - t.position, t.up) - 3;
    }
    bool Watching { get { return vessel.loaded && !vessel.packed && vessel.mainBody.pqsController != null; } }
    // It can't reach its place and lands on the ground below: from now on that is where it's going, for the display,
    // the saved game and the log.
    void Elsewhere()
    {
        moved = true;
        var b = vessel.mainBody;
        Vector3d p = b.position + new Vector3d(g.target.x, g.target.y, g.target.z);
        Quaternion q = Quaternion.Inverse(b.bodyTransform.rotation) * part.partTransform.rotation;
        home = string.Join(";", new[] { U.N(b.GetLatitude(p)), U.N(b.GetLongitude(p)), U.N(b.GetAltitude(p)),
            U.N(q.x), U.N(q.y), U.N(q.z), U.N(q.w), "0" });
        U.Log("lands on the ground below, " + Above().ToString("F0") + " m down: " + g.why);
        ScreenMessages.PostScreenMessage("Super Heavy can't reach its place: landing on the ground below it", 8);
    }
    bool moved;
    public bool Moved { get { return moved; } }
    Craft Now() { double m; Weigh(out m, out fuel); return new Craft { sees = Watching, ground = Above(), r = U.V(vessel.CoMD - vessel.mainBody.position), v = U.V(vessel.srf_velocity), nose = U.V((Vector3d)part.partTransform.up), mass = m, prop = fuel, pivot = Math.Min(40, vessel.MOI.x / m / Math.Max(5, engineArm + Vector3.Dot(vessel.CoM - part.partTransform.position, part.partTransform.up))) }; }
    void Tell(Phase was)
    {
        if (was == Phase.Wait && rider != null)
            U.Log("room to Starship when it turns: " + g.gap.ToString("F0") + " m");
        U.Log(g.phase + " at " + vessel.altitude.ToString("F0") + " m, " + vessel.srfSpeed.ToString("F0") + " m/s, miss "
            + g.miss.ToString("F0") + " m, fuel " + fuel.ToString("F0") + " t, drag area " + g.b.cda.ToString("F0") + " m2 "
            + g.why);
    }
    // How much of an engine set's push is still there: the share of its nozzles that still get any. They all push
    // equally. Not the sum of their shares, which stays the same when the working ones are raised to make up for it.
    double Well(int set)
    {
        var e = sets[set];
        return e == null ? 1 : Booster.Working(e.thrustTransformMultipliers);
    }
    void CheckEngines()
    {
        double w3 = Well(2), w13 = Well(1);
        if (Math.Abs(w3 - own.well3) > .01 || Math.Abs(w13 - own.well13) > .01)
            U.Log("Super Heavy's push now: center 3 " + w3.ToString("P0") + ", middle 13 " + w13.ToString("P0"));
        own.well3 = w3;
        own.well13 = w13;
        if (g == null) return;
        g.b.well3 = w3;
        g.b.well13 = w13;
    }
    void Fly(FlightCtrlState c) {
        if (g == null || vessel == null || vessel.packed || caught || lost) return; var s = Now(); Transform t = part.partTransform; Aim(g, Vector3.Dot(vessel.CoM - t.position, t.up)); g.gap = Gap(); CheckEngines(); var was = g.phase; bool mine = Hands; double air = vessel.dynamicPressurekPa; if (mine != handsWas) { handsWas = mine; g.Again(s, air); U.Log(mine ? "you have the booster" : "the autopilot has the booster"); vessel.ActionGroups.SetGroup(KSPActionGroup.SAS, mine); if (mine) FlightInputHandler.state.mainThrottle = c.mainThrottle = (float)(lit > 0 ? last.throttle : 0); }
        if (mine) { if (c.mainThrottle < .01f || lit <= 0) g.EnginesCut(); if (Time.time > nextAgain) { nextAgain = Time.time + 2; if (g.phase == Phase.Coast || g.phase >= Phase.Landing13 || air > 1.5) g.Again(s, air); } } last = Guarded(s); state = mine ? "You're flying" : Words(g);
        if (OnTower && tower != null && g.height < 3000 && Time.time > nextIgnore) { nextIgnore = Time.time + 1; tower.Ignore(vessel); }       // again and again: KSP forgets it when Starbase is switched off for being far away
        if (g.phase != was) Tell(was);
        if (!finsOut && g.phase >= Phase.Coast && g.phase < Phase.Caught) { finsOut = true; ModuleGridFin.All(vessel, true); U.Log("opening the grid fins at " + vessel.altitude.ToString("F0") + " m"); }       // once, so folding them by hand afterwards still works
        if (g.phase == Phase.Lost) { lost = true; flying = false; if (!mine) { Light(0); c.mainThrottle = 0; } return; } if (!mine) { if (last.engines > 0) Light(last.engines); c.mainThrottle = last.engines > 0 ? (float)last.throttle : 0;
        // steering
        Transform r = vessel.ReferenceTransform; Vector3 roll = OnTower && tower != null ? tower.root.right : t.right; V3 e = Attitude.Error(U.V((Vector3d)t.up), last.nose, U.V((Vector3d)t.right), U.V((Vector3d)roll)); Vector3 le = r.InverseTransformDirection(U.F(e));
        double F = sets.Where(x => x != null && x.EngineIgnited).Sum(x => (double)x.finalThrust), arm = engineArm + Vector3.Dot(vessel.CoM - t.position, t.up), gim = F * .139 * arm; Vector3 T = new Vector3((float)gim, (float)(F * .139 * 1.4), (float)gim), p, n;
        foreach (var q in vessel.parts) foreach (var md in q.Modules) if (md is ModuleReactionWheel || md is ModuleGridFin) { ((ITorqueProvider)md).GetPotentialTorque(out p, out n); T += new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)); }
        V3 k = Attitude.Command(U.V((Vector3d)le), U.V((Vector3d)vessel.angularVelocity), U.V((Vector3d)vessel.MOI), U.V((Vector3d)T)); c.pitch = -(float)k.x; c.roll = -(float)k.y; c.yaw = -(float)k.z; }
        double ut = Planetarium.GetUniversalTime(); if (csv != null && ut >= nextLog) { nextLog = ut + .5; csv.WriteLine(string.Join(",", new[] { ut.ToString("F2", U.C), g.phase.ToString(), vessel.altitude.ToString("F1", U.C), vessel.srfSpeed.ToString("F1", U.C), vessel.verticalSpeed.ToString("F1", U.C), g.height.ToString("F1", U.C), g.miss.ToString("F1", U.C), fuel.ToString("F1", U.C), last.engines.ToString(), last.throttle.ToString("F2", U.C), vessel.dynamicPressurekPa.ToString("F2", U.C), g.b.cda.ToString("F0", U.C), Vector3.Angle(t.up, vessel.upAxis).ToString("F1", U.C), (s.r - g.target).Off(g.target.Unit).Mag.ToString("F2", U.C), s.v.Off(g.target.Unit).Mag.ToString("F2", U.C), s.pivot.ToString("F1", U.C) })); }
        if (OnTower ? tower != null && tower.Closed && g.InReach(s) : vessel.Landed && g.height < 3) { Light(0); c.mainThrottle = 0; if (vessel == FlightGlobals.ActiveVessel) FlightInputHandler.state.mainThrottle = 0; Caught(); }
    }
    public static string Words(Guide g) { switch (g.phase) { case Phase.Wait: return "Waiting for Starship to pull clear"; case Phase.Flip: return "Turning round"; case Phase.Boostback: return "Burning back towards the tower"; case Phase.Coast: return "Coasting back"; case Phase.Fins: return "Falling, steering with the grid fins"; case Phase.Landing13: return "Landing burn, 13 engines"; case Phase.Landing3: return "Landing burn, 3 engines"; case Phase.Hold: return "Between the arms"; case Phase.Lost: return "Lost: " + g.why; default: return "Home"; } }
    // ------------------------------------------------ caught
    void Caught() { caught = true; flying = false; g.phase = Phase.Caught; Unhook(); U.Log((OnTower ? "CAUGHT" : "LANDED") + " with " + fuel.ToString("F0") + " t of fuel left"); if (csv != null) { csv.Close(); csv = null; } Keep(); if (OnTower) Grab(false); Hud.Done(this); }
    void Keep() { state = OnTower ? "Caught by the tower" : "Landed"; if (OnTower) Stay(); }
    void OffRails(Vessel v) { if (v == vessel && caught && OnTower) { Keep(); Grab(true); } }
    // ------------------------------------------------ too far away for KSP: calculate the rest
    void HandOver() {
        busy = true; var q = g.Copy(); var s = Now(); Aim(q, Vector3.Dot(vessel.CoM - part.partTransform.position, part.partTransform.up)); double ut = Planetarium.GetUniversalTime(); U.Log("handing over to calculation in phase " + g.phase + ", " + s.prop.ToString("F0") + " t left");
        ThreadPool.QueueUserWorkItem(_ => { var a = new Answer { ut = ut }; try { a.ok = q.Finish(s, out a.time, out a.left); a.why = q.why; } catch (Exception e) { a.why = e.Message; } answer = a; });
    }
    void Arrive(Answer a) {
        if (!a.ok) { lost = true; flying = false; state = "Lost: " + a.why; U.Log("the calculated flight failed: " + a.why); ScreenMessages.PostScreenMessage("Super Heavy won't make it back: " + a.why, 8); return; }
        Park(a.left);
        var n = Store(); Records.Add(n, a.ut + a.time); U.Log("calculated: back in " + a.time.ToString("F0") + " s with " + a.left.ToString("F0") + " t"); Hud.Later(a.ut + a.time, OnTower); vessel.Die();
    }
    /// Leaving the booster before it's home: work out the rest of its flight now. Null if it wouldn't make it.
    public ConfigNode Rest(out double at) {
        at = 0; if (!flying || g == null || vessel == null || vessel.packed) return null; var q = g.Copy(); var s = Now(); Aim(q, Vector3.Dot(vessel.CoM - part.partTransform.position, part.partTransform.up)); double t, left; bool ok = q.Finish(s, out t, out left);
        U.Log("left the booster in phase " + g.phase + "; the calculated rest of its flight " + (ok ? "gets it home in " + t.ToString("F0") + " s with " + left.ToString("F0") + " t" : "fails: " + q.why)); if (!ok) return null; at = Planetarium.GetUniversalTime() + t; Park(left); return Store();
    }
    void Park(double left) {
        caught = true; flying = false; Unhook(); ModuleGridFin.All(vessel, true); double have = 0; foreach (var p in Mine()) foreach (var r in p.Resources) if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer") have += r.amount * r.info.density; double k = have > 0 ? Math.Min(1, left / have) : 0; foreach (var p in Mine()) foreach (var r in p.Resources) if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer") r.amount *= k; Light(0);
    }
    /// This booster as a saved craft standing where it comes home.
    public ConfigNode Store() {
        var pv = vessel.BackupVessel(); var n = new ConfigNode("VESSEL"); pv.Save(n); var h = Home(); Action<string, string> set = (a, b) => n.SetValue(a, b, true); var q = vessel.mainBody.pqsController;
        set("sit", "LANDED"); set("landed", "True"); set("splashed", "False"); set("landedAt", OnTower ? "Starbase" : "KSC"); set("displaylandedAt", OnTower ? "Starbase" : "KSC"); set("skipGroundPositioning", "True"); set("vesselSpawning", "False"); set("lat", U.N(h[0])); set("lon", U.N(h[1])); set("alt", U.N(h[2])); set("hgt", "-1"); set("rot", string.Join(",", h.Skip(3).Take(4).Select(U.N).ToArray())); set("nrm", "0,1,0"); set("prst", "True");
        if (q != null) { set("PQSMin", q.minLevel.ToString()); set("PQSMax", q.maxLevel.ToString()); } var o = n.GetNode("ORBIT"); if (o != null) o.SetValue("REF", vessel.mainBody.flightGlobalsIndex.ToString(), true); return n;
    }
    public override string GetInfo() { return "Flies Super Heavy back after separation. Launched from Starbase, the tower catches it; launched from elsewhere, it lands where it took off."; }
}
/// Lets a tower's arms catch Starship under its forward flaps, on autopilot or by hand. It sits on the engine section and only watches: whoever flies brings the ship down between the arms.
public class ModuleShipCatch : ModuleTowerHeld {
    [KSPField(isPersistant = true)] public string site = "Starbase"; [KSPField(isPersistant = true)] public bool turned; [KSPField(guiActive = true, guiName = "Tower catch")] public string state = "Ready"; float closeSoon, nextIgnore, nextLook, saidWhy; Tower near; ModuleBoosterReturn below; int parts = -1;
    // flaps out to the sides, over the arms, and the heat shield away from the tower, or towards it if it came in that way round
    protected override Quaternion Facing { get { return Quaternion.LookRotation(tower.root.right * (turned ? -1 : 1), tower.root.up); } }
    internal override Tower Whose() { return Tower.All(vessel.mainBody).FirstOrDefault(t => t.root.name == site); }
    public override void OnStart(StartState s) { who = "ship"; if (!HighLogic.LoadedSceneIsFlight) return; GameEvents.onVesselGoOffRails.Add(OffRails); if (caught) Hold(); }
    public void OnDestroy() { GameEvents.onVesselGoOffRails.Remove(OffRails); LetGo(); }
    void Hold() { state = "Caught by " + (site == "Starbase" ? "the tower" : "the second tower"); Stay(); }
    void OffRails(Vessel v) { if (v == vessel && caught) { Hold(); Grab(true); } }
    public Vector3 Pin { get { return part.partTransform.position + part.partTransform.up * pinHeight; } }
    void FixedUpdate() {
        if (!HighLogic.LoadedSceneIsFlight || vessel == null || !FlightGlobals.ready) return; if (caught) { Settle(); return; } if (vessel.packed || vessel.LandedOrSplashed || vessel.altitude > 6000) { near = null; return; }
        if (parts != vessel.parts.Count) { parts = vessel.parts.Count; below = vessel.FindPartModuleImplementing<ModuleBoosterReturn>(); } if (below != null) return;
        if (Time.time > nextLook) { nextLook = Time.time + .5f; near = null; foreach (var t in Tower.All(vessel.mainBody)) { Vector3 q = t.root.InverseTransformPoint(Pin); if (new Vector2(q.x, q.z).magnitude < 120 && q.y > 60 && q.y < 3000 && t.root.gameObject.activeInHierarchy && t.Free(vessel)) near = t; } } if (near == null || near.root == null) return;
        if (Time.time > nextIgnore) { nextIgnore = Time.time + 1; near.Ignore(vessel); } Vector3 d = near.root.InverseTransformPoint(Pin); float up = d.y - Tower.Rail, off = new Vector2(d.x, d.z).magnitude, down = -(float)vessel.verticalSpeed, lean = Vector3.Angle(part.partTransform.up, near.root.up), sp = (float)vessel.srfSpeed, dt = TimeWarp.fixedDeltaTime;
        if (up < Mathf.Min(25, Mathf.Max(3, 5.5f * down + 1)) && up > -3 && off < 3 && down > -1.5f) closeSoon = 1; near.claimed = Time.time; near.Move(closeSoon > 0, dt); closeSoon -= dt;
        if (!near.Closed || Mathf.Abs(up) > 1.5f) return; if (off < 2.2f && sp < 4 && lean < 9) { tower = near; site = near.root.name; turned = Vector3.Dot(part.partTransform.right, near.root.forward) > 0; caught = true; foreach (var p in vessel.parts) foreach (var e in p.FindModulesImplementing<ModuleEnginesFX>()) if (e.EngineIgnited) e.Shutdown(); if (vessel == FlightGlobals.ActiveVessel) FlightInputHandler.state.mainThrottle = 0; vessel.ctrlState.mainThrottle = 0;
            U.Log("CAUGHT Starship at " + site + ", " + sp.ToString("F1") + " m/s, " + off.ToString("F1") + " m off centre, leaning " + lean.ToString("F1") + " deg"); Hold(); Grab(false); ScreenMessages.PostScreenMessage("Starship: " + state + "!", 6); }
        else if (Time.time > saidWhy) { saidWhy = Time.time + 2; U.Log("the arms can't take Starship yet: " + sp.ToString("F1") + " m/s, " + off.ToString("F1") + " m off centre, leaning " + lean.ToString("F1") + " deg"); }
    }
    public override string GetInfo() { return "Starbase's catch arms can take Starship under its forward flaps."; }
}
/// Boosters whose flight home is being calculated. Kept in the saved game until they arrive.
[KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT, GameScenes.TRACKSTATION, GameScenes.SPACECENTER)]
public class Records : ScenarioModule {
    static Records me; static ConfigNode carry; static double carryAt; readonly List<ConfigNode> list = new List<ConfigNode>(); float next;
    public override void OnAwake() { base.OnAwake(); me = this; if (!HighLogic.LoadedSceneIsFlight) Hud.NoRide(); }
    public static void Add(ConfigNode v, double at) { if (me == null) return; var n = new ConfigNode("BOOSTER"); n.AddValue("arrives", U.N(at)); n.AddNode(v); me.list.Add(n); }
    public static bool Coming { get { return me != null && me.list.Any(b => { var v = b.GetNode("VESSEL"); return v != null && v.GetNodes("PART").Any(p => p.GetNodes("MODULE").Any(m => m.GetValue("name") == "ModuleBoosterReturn" && (m.GetValue("home") ?? "").EndsWith(";1"))); }); } }      // a booster due at the first tower
    public static void Carry(ConfigNode v, double at) { carry = v; carryAt = at; }
    public override void OnLoad(ConfigNode n) { list.Clear(); foreach (var b in n.GetNodes("BOOSTER")) list.Add(b.CreateCopy()); if (carry != null) { Add(carry, carryAt); carry = null; } }
    public override void OnSave(ConfigNode n) { foreach (var b in list) n.AddNode(b.CreateCopy()); }
    void Update() {
        if (list.Count == 0 || Time.realtimeSinceStartup < next || HighLogic.CurrentGame == null || HighLogic.CurrentGame.flightState == null || (HighLogic.LoadedSceneIsFlight && !FlightGlobals.ready)) return; next = Time.realtimeSinceStartup + 1; double now = Planetarium.GetUniversalTime();
        foreach (var b in list.ToArray()) { double at; if (!double.TryParse(b.GetValue("arrives"), NumberStyles.Float, U.C, out at) ) continue; if (at > now) { Hud.Pending(at); continue; } list.Remove(b); try { var pv = new ProtoVessel(b.GetNode("VESSEL"), HighLogic.CurrentGame); pv.Load(HighLogic.CurrentGame.flightState); U.Log("booster is home: " + pv.vesselName); Hud.Home(); } catch (Exception e) { U.Log("could not put the booster on the tower: " + e); } }
    }
}
}
