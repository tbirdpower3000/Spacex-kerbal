// The HUD in flight, and Starship's autopilot. Panel.cs draws it, Ship.cs decides; this file reads KSP and works the controls.
// Each ship has its own Autopilot/Manual switch. Starship starts on Manual: nothing flies it unless its switch is turned on, and touching a flight key turns it off again.
// Super Heavy starts on Autopilot. Its switch only changes when clicked, because one knocked key in the landing burn would lose the catch.
using System; using System.Collections.Generic; using System.IO; using System.Linq; using UnityEngine; using KSP.UI.Screens;
namespace StarshipAutopilot {
/// Everything the guidance needs to know about Starship, read from the game, and the hands on its controls.
class ShipPilot {
    public Vessel v; public Part hull; public ShipGuide guide; public ShipOrder order; public Flight now; public ModuleBoosterReturn booster; public bool on; public string dropped = ""; float set = -1; double cda = 240, size = 1, grip = .259; public int All { get { return sl.Count + vac.Count; } } readonly List<ModuleEnginesFX> sl = new List<ModuleEnginesFX>(), vac = new List<ModuleEnginesFX>(); int parts = -1; CelestialBody body; World world;
    public bool Good { get { return v != null && hull != null && hull.vessel == v; } }
    /// A space station in orbit, even one still joined to the Starship that carried it up: nothing here flies it. On the way up it is just cargo.
    static bool Station(Vessel v) { return (v.situation == Vessel.Situations.ORBITING || v.situation == Vessel.Situations.ESCAPING) && v.ctrlState.mainThrottle < .01f && v.parts.Any(p => p.partInfo.name.StartsWith("WheelStation.") || p.partInfo.name == "StationBuild.hub") && !v.parts.Any(p => U.Plain(p.partInfo.name) == U.Cluster); }
    public static Part Hull(Vessel v)
    {
        if (v == null || !v.loaded || Station(v)) return null;
        return v.parts.FirstOrDefault(p => U.Plain(p.partInfo.name) == U.Ship);
    }
    const double Longer = 1.34; // Starship V4 is 70 m, V3 52 m: more side to the air
    public ShipPilot(Vessel v, Part hull)
    {
        this.v = v;
        this.hull = hull;
        if (hull.partInfo.name.StartsWith("StarshipV4.")) size = Longer;
        cda *= size;
        v.OnPreAutopilotUpdate += Touch;
        v.OnFlyByWire += Fly;
    }
    public void Off() { if (v != null) { v.OnPreAutopilotUpdate -= Touch; v.OnFlyByWire -= Fly; } }
    static double Push(ModuleEnginesFX e, double p, out double isp) { isp = Math.Max(1, e.atmosphereCurve.Evaluate((float)p)); return e.maxThrust * isp / Math.Max(1, e.atmosphereCurve.Evaluate(0)); }
    public int Lit { get { int a = sl.Any(e => e.EngineIgnited) ? 1 : 0, b = vac.Any(e => e.EngineIgnited) ? 2 : 0; return a + b; } }      // 1: centre three, 2: vacuum three
    public void Pick(int n) { foreach (var e in sl) if (n >= 3 != e.EngineIgnited) { if (n >= 3) e.Activate(); else e.Shutdown(); } foreach (var e in vac) if (n >= 6 != e.EngineIgnited) { if (n >= 6) e.Activate(); else e.Shutdown(); } }
    public double Fuel() { double f = 0; foreach (var p in v.parts) foreach (var r in p.Resources) if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer") f += r.amount * r.info.density; return booster != null ? f - booster.Fuel() : f; }
    void Look() {
        if (parts != v.parts.Count) { parts = v.parts.Count; sl.Clear(); vac.Clear(); foreach (var p in v.parts) { if (U.Plain(p.partInfo.name) == "StarshipV3.raptorSl") sl.AddRange(p.FindModulesImplementing<ModuleEnginesFX>()); if (U.Plain(p.partInfo.name) == "StarshipV3.raptorVac") vac.AddRange(p.FindModulesImplementing<ModuleEnginesFX>()); } booster = v.FindPartModuleImplementing<ModuleBoosterReturn>();
            var gimbal = sl.Count > 0 ? sl[0].part.FindModuleImplementing<ModuleGimbal>() : null;
            if (gimbal != null) grip = Math.Sin(gimbal.gimbalRange * Math.PI / 180);
        }
        if (body != v.mainBody) { body = v.mainBody; world = U.Planet(body); guide = null; }
    }
    public void Read() {
        Look(); world.spin = U.V(body.angularVelocity); double p = v.staticPressurekPa / 101.325, isp, F = 0, flow = 0; foreach (var q in v.parts) foreach (var m in q.Modules) { var e = m as ModuleEnginesFX; if (e != null && e.EngineIgnited) { double f = Push(e, p, out isp); F += f; flow += f / isp; } }
        double f3 = 0, f6 = 0, l3 = 0, l6 = 0, air0 = body.atmosphere ? body.atmospherePressureSeaLevel / 101.325 : 0; foreach (var e in sl) { f3 += Push(e, p, out isp); l3 += Push(e, air0, out isp); } f6 = f3; l6 = l3; foreach (var e in vac) l6 += Push(e, air0, out isp); double i3 = sl.Count > 0 ? Math.Max(1, sl[0].atmosphereCurve.Evaluate((float)p)) : 300; foreach (var e in vac) f6 += Push(e, p, out isp); if (F < 1) { if (booster != null) { F = 47000; flow = F / 310; } else { F = f6; flow = F / 340; } }
        Transform t = hull.partTransform; Vector3 com = v.CoM; double arm = sl.Count > 0 ? sl.Max(e => Vector3.Dot(com - e.part.partTransform.position, t.up)) : 18, mass = v.totalMass, air = v.dynamicPressurekPa, thr = v.ctrlState.mainThrottle; Vector3 dir = ((Vector3)v.srf_velocity).normalized;
        if (booster == null && (thr < .01 || Lit == 0) && air > 1 && Mathf.Abs(Vector3.Dot(dir, t.up)) < .5f && !v.packed) { double c = Math.Max(100, Math.Min(900, v.geeForce * 9.81 * mass / air)); cda += (c - cda) * .02; }       // how much the air holds it back lying flat, measured on the way down
        now = new Flight { r = U.V(v.CoMD - body.position), v = U.V(v.srf_velocity), nose = U.V((Vector3d)t.up), belly = U.V((Vector3d)t.right), mass = mass, prop = Fuel(), thrust = F, ve = F / flow * Guide.G0, f3 = Math.Max(1, f3), f6 = Math.Max(1, f6), low3 = l3, low6 = l6, ve3 = i3 * Guide.G0, height = v.radarAltitude - arm - 3, spinUp = (.8 * f3 * grip * arm + 2000) / Math.Max(1, v.MOI.x), throttle = Lit == 0 && booster == null ? 0 : thr, cda = cda, size = size, sets = 1 + vac.Count / 3.0, booster = booster != null, time = Planetarium.GetUniversalTime(), ground = v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH };
        if (guide == null) guide = new ShipGuide(world, now.r); if (hold == null) hold = hull.FindModuleImplementing<ModuleShipCatch>(); guide.push = on ? Climb.Push(world) : 1; guide.plane = Window.Plane(); guide.arms = hold != null && booster == null && body == FlightGlobals.GetHomeBody() && Tower.Find(body) != null; if (hold != null && hold.caught) { order = new ShipOrder { nose = now.nose, step = Step.Down }; guide.ret = null; return; } var h = guide.ret; if (h != null) { if (Spot(body)) { Vector3d g = goal.At(body, goal.alt); h.goal = U.V(g - body.position); h.arms = goal.t != null; if (h.arms) { h.away = U.V(body.GetWorldSurfacePosition(goal.lat2, goal.lon2, goal.alt) - g).Off(h.goal.Unit).Unit; if (h.way >= Way.Coast) now.height = Up(now.height, now.r, h.goal); } } var was = h.way; order = Guarded();
            if (guide.ret != null && h.way == Way.None) { guide.ret = null; if (on) Give(h.why); } else if (h.lost && goal != null && !goal.here) { Vector3d c = body.position + new Vector3d(h.falls.x, h.falls.y, h.falls.z); double la = body.GetLatitude(c), lo = body.GetLongitude(c), al = Math.Max(0, body.TerrainAltitude(la, lo, true)); U.Log(h.why + " " + Told(h)); goal = new Place { lat = la, lon = lo, alt = al, rail = al, lat2 = la, lon2 = lo, here = true }; h.arms = false; U.Log("Starship's way home ends at " + Where + ": " + la.ToString("F5") + ", " + lo.ToString("F5") + ", " + al.ToString("F1") + " m"); } else if (h.way != was) U.Log("way home: " + h.way + " at " + v.altitude.ToString("F0") + " m, " + v.srfSpeed.ToString("F0") + " m/s, " + Told(h)); if (h.way >= Way.Coast && now.time > nextNote) { nextNote = now.time + 10; if (v.altitude < world.top) U.Log("way home: " + v.altitude.ToString("F0") + " m, " + v.srfSpeed.ToString("F0") + " m/s, " + Told(h)); } } else order = Guarded();
    }
    const double AtTower = 5000; // this near the tower its arms count too, m
    // The height left to come down, m: the measured distance to the ground below, wherever that is. Near a tower that
    // will catch it, the way down to the arms, unless the ground is nearer.
    double Up(double ground, V3 r, V3 place)
    {
        if ((r - place).Off(place.Unit).Mag > AtTower) return ground;
        return Math.Min(ground, body.GetAltitude((Vector3d)hold.Pin) - goal.rail);
    }
    readonly Guard guard = new Guard(); string faulty = "";
    // every reading and order goes through the guard; a refused one is written to the log once
    ShipOrder Guarded()
    {
        ShipOrder o = guard.Go(guide, now, TimeWarp.fixedDeltaTime);
        if (guard.fault != faulty)
        {
            faulty = guard.fault;
            U.Log(faulty == "" ? "Starship's readings are good again" : "Starship: refused a bad " + faulty);
        }
        return o;
    }
    double nextNote; string Told(Home h) { return "miss " + h.miss.ToString("F0") + " m, nose " + (h.alpha * 57.3).ToString("F1") + " roll " + (h.bank * 57.3).ToString("F0") + " deg, drag x" + h.kD.ToString("F2") + " lift x" + h.kL.ToString("F2") + ", off the wanted heading " + (Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(now.nose, order.nose)))) * 57.3).ToString("F0") + " deg, fuel " + Fuel().ToString("F0") + " t"; }
    public bool Steers { get { return order != null && order.aim && order.step != Step.InOrbit && order.step != Step.Down && order.step != Step.NoAir; } }
    /// Where Starship can come home to at Starbase: a tower's arms, or bare levelled ground 270 m from the first tower (picked with the Starbase models). Kept as places on the planet, so they're exact however far away the ship is.
    class Place { public bool here; public Tower t; public double lat, lon, alt, rail, lat2, lon2; public Vector3d At(CelestialBody b, double a) { return b.GetWorldSurfacePosition(lat, lon, a); } }
    static readonly List<Place> places = new List<Place>(); static CelestialBody placesOn; Place goal; double nextPick; public ModuleShipCatch hold;
    static Place Make(CelestialBody b, Tower t, Tower first, float pin) { Vector3d p = t != null ? t.root.TransformPoint(0, Tower.Rail - pin, 0) : first.root.TransformPoint(-150, -6, -200), q = (t ?? first).root.TransformPoint(0, 0, -100); return new Place { t = t, lat = b.GetLatitude(p), lon = b.GetLongitude(p), alt = b.GetAltitude(p), rail = b.GetAltitude(p) + (t != null ? pin : 0), lat2 = b.GetLatitude(q), lon2 = b.GetLongitude(q) }; }
    const float Foot = 7.3f;       // the engine section's origin above the ship's foot, metres
    // the first tower if it's free, then the second, then the ground. Asked again on the way down, until the belly flop
    bool Spot(CelestialBody b) {
        double now = Time.realtimeSinceStartup; if (goal != null && placesOn == b && (goal.t == null || goal.t.root != null) && (now < nextPick || guide != null && guide.ret != null && guide.ret.way >= Way.Fall && v.srfSpeed < 480)) return true; nextPick = now + 2;
        var first = Tower.Find(b); if (first == null) return goal != null && placesOn == b; hold = hull.FindModuleImplementing<ModuleShipCatch>(); var ts = Tower.All(b); if (placesOn != b || places.Count == 0 || places.Any(p => p.t != null && p.t.root == null) || places.Count != ts.Count + 1) { placesOn = b; places.Clear(); foreach (var t in ts) places.Add(Make(b, t, first, (hold != null ? hold.pinHeight : 34.7f) + Foot)); places.Add(Make(b, null, first, 0)); }
        var was = goal; goal = places.FirstOrDefault(p => p.t != null && hold != null && p.t.Free(v)) ?? places.Last(); if (goal != was) U.Log("Starship's way home ends at " + Where + ": " + goal.lat.ToString("F5") + ", " + goal.lon.ToString("F5") + ", " + goal.alt.ToString("F1") + " m"); return true;
    }
    public string Where { get { return goal != null && goal.here ? "the ground below" : goal == null || goal.t == null ? "the ground beside the towers" : goal.t.Name; } } public bool ToArms { get { return goal != null && goal.t != null; } }
    public bool GoingHome { get { return guide != null && guide.ret != null && guide.ret.way != Way.None; } }
    public string ComeHome(double keep) {       // empty: on its way. Otherwise the reason it can't
        if (booster != null || guide == null || guide.climb == null || v.mainBody != FlightGlobals.GetHomeBody() || !Spot(v.mainBody)) return "Starship can only fly home to Starbase, and there's none here.";
        double have = Fuel(), safe = keep * 1.2, g = world.mu / world.radius / world.radius, most = now.low6 / (1.3 * g) - (now.mass - have); if (keep > 0 && have < safe) return "Not enough fuel to fly home: it needs " + safe.ToString("F0") + " t and has " + have.ToString("F0") + " t."; if (have > most) return "Too heavy to land: burn or dump fuel until " + Math.Max(0, most).ToString("F0") + " t is left. You have " + have.ToString("F0") + " t.";
        guide.ret = new Home(world); guide.ret.Start(); Read(); if (!GoingHome) { string why = guide.ret == null ? "" : guide.ret.why; guide.ret = null; return why == "" ? "Can't work out a way home from here." : why; }
        U.Log("flying home with " + have.ToString("F0") + " t, needs about " + keep.ToString("F0") + " t: braking in " + guide.ret.wait.ToString("F0") + " s by " + guide.ret.brakeV.ToString("F0") + " m/s, Starbase " + (guide.ret.sideMiss / 1000).ToString("F0") + " km to the side, reach " + (guide.ret.cap / 1000).ToString("F0") + " km"); return "";
    }
    /// The next moment time has to run normally again, if nothing needs doing before it: the relight on the way up, turning to brake, or the top of the air on the way down. -1: no wait now.
    public double Until() {
        if (!on || order == null || v.altitude < world.top || now.throttle > .01) return -1; if (order.step == Step.Coast && order.wait > 0) return now.time + order.wait - 45; if (!GoingHome) return -1; var h = guide.ret; if (h.way == Way.Wait && h.burnAt > 0) return h.burnAt - 95;
        if (h.way == Way.Coast) { double t = v.orbit.GetNextTimeOfRadius(now.time, world.radius + world.top); if (t > now.time && t < now.time + 20000) return t - 60; } return -1;
    }
    public void Take() { if (on || !Steers) return; on = true; set = -1; dropped = ""; v.ActionGroups.SetGroup(KSPActionGroup.SAS, false); U.Log("Starship on autopilot at " + v.altitude.ToString("F0") + " m, " + order.step); }
    public void Give(string why) { if (!on) return; on = false; Hud.ShipAuto = false; dropped = why; if (guide != null && guide.ret != null && guide.ret.way < Way.Coast) guide.ret = null;      // not braked yet: forget it, there will be another pass
        v.ActionGroups.SetGroup(KSPActionGroup.SAS, true); U.Log("Starship back to manual: " + why); }
    // On the way home: fuel pumped down to where the flaps can hold the ship, thrusters only when the nose strays.
    Tanks tanks;
    void Trim()
    {
        if (!GoingHome || guide.ret.way > Way.Fall || now.throttle > .01) return;
        if (guide.ret.way != Way.Brake) Fuels.Pump(TimeWarp.fixedDeltaTime);
        if (guide.ret.way < Way.Coast || v.altitude > world.top) return;
        double off = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(now.nose, order.nose))));
        bool lit = v.ActionGroups[KSPActionGroup.RCS], want = Balance.Thrusters(lit, off);
        if (want != lit) v.ActionGroups.SetGroup(KSPActionGroup.RCS, want);
    }
    Tanks Fuels { get { return tanks = tanks ?? new Tanks(v, hull.partTransform); } }
    /// The flaps' share of travel it takes to hold it flat on the way down. More than 1: they can't.
    public double Effort { get { return Fuels.Effort(); } }
    /// On its way home, but the braking burn hasn't started.
    public bool BeforeBurn { get { return GoingHome && guide.ret.way < Way.Brake; } }
    public bool Turning { get { return GoingHome && guide.ret.way == Way.Turn; } }
    /// The braking burn, m/s, in the game's axes.
    public Vector3d Burn
    {
        get
        {
            V3 b = (now.v + V3.Cross(world.spin, now.r)).Unit * -guide.ret.brakeV;
            return new Vector3d(b.x, b.y, b.z);
        }
    }
    public bool waiting; // lift off by itself when the launch window comes
    const double Ignition = 2; // s from the key to the push
    bool Due()
    {
        double at = Window.Launch;
        if (!waiting || double.IsNaN(at) || now.time < at - Ignition || now.time > at + 15) return false;
        waiting = false;
        U.Log("lifting off for the launch window");
        return true;
    }
    public void LiftOff() { Throttle(null, 1); StageManager.ActivateNextStage(); }
    void Throttle(FlightCtrlState c, double x) { set = (float)x; FlightInputHandler.state.mainThrottle = set; if (c != null) c.mainThrottle = set; }
    void Touch(FlightCtrlState c) {       // before SAS adds its own: this is what the person is pressing
        if (!on || v != FlightGlobals.ActiveVessel) return; if (Math.Abs(c.pitch - c.pitchTrim) > .15 || Math.Abs(c.yaw - c.yawTrim) > .15 || Math.Abs(c.roll - c.rollTrim) > .15 || set >= 0 && Math.Abs(c.mainThrottle - set) > .03) Give("You took over. Starship is yours.");
    }
    void Fly(FlightCtrlState c) {
        if (!on || v != FlightGlobals.ActiveVessel || v.packed || !Good) return; Read(); if (now.ground && now.throttle < .01 && set <= 0) { if (Due()) LiftOff(); return; }       // waiting on the pad
        if (order.step == Step.Down) { Throttle(c, 0); Pick(0); bool held = hold != null && hold.caught; Give(held ? hold.state + "." : "Landed."); if (held) v.ActionGroups.SetGroup(KSPActionGroup.SAS, false); return; } if (order.step == Step.InOrbit || guide.climb != null && guide.climb.leg == Leg.Orbit && !guide.landing && !GoingHome) { Throttle(c, 0); Give("You're in orbit. Starship is yours."); return; } if (!Steers) { Give("The autopilot can't help here. Starship is yours."); return; }
        if (booster == null && order.engines > 0 && !now.ground) Pick(order.engines); Throttle(c, order.throttle);
        Transform r = v.ReferenceTransform; V3 side = now.belly, wantSide = order.belly.Mag > .5 ? order.belly : side; V3 e = Attitude.Error(now.nose, order.nose, side, wantSide); Vector3 le = r.InverseTransformDirection(U.F(e)), T = Vector3.zero, p, n;
        foreach (var q in v.parts) foreach (var m in q.Modules) { var tp = m as ITorqueProvider; if (tp == null || m is ModuleRCS && !v.ActionGroups[KSPActionGroup.RCS]) continue; tp.GetPotentialTorque(out p, out n); T += new Vector3(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(n.x)), Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(n.y)), Mathf.Max(Mathf.Abs(p.z), Mathf.Abs(n.z))); }
        Trim();
        if (order.throttle < .05) T *= .5f;      // engines off: turn gently enough for the wheels to stop it again
        V3 k = Attitude.Command(U.V((Vector3d)le), U.V((Vector3d)v.angularVelocity), U.V((Vector3d)v.MOI), U.V((Vector3d)T)); c.pitch = -(float)k.x; c.roll = -(float)k.y; c.yaw = -(float)k.z;
    }
}
/// Automatic docking lives in another plugin, StarshipRefuel. Looked up by name, so the HUD works the same without it.
static class Dock {
    static bool looked; static Func<string> offer, title, detail; static Func<bool> on; static Action begin, stop;
    // backing away after undocking, since refuel-17: without these four an older plugin still docks
    static Func<bool> away, leaving;
    static Func<string> near;
    static Func<Vector3d, double, double> room;
    static void Fresh(Type t)
    {
        away = Get<Func<bool>>(t, "Away");
        leaving = Get<Func<bool>>(t, "Leaving");
        near = Get<Func<string>>(t, "Near");
        var m = t.GetMethod("Room", new[] { typeof(Vector3d), typeof(double) });
        var kind = typeof(Func<Vector3d, double, double>);
        if (m != null) room = Delegate.CreateDelegate(kind, m, false) as Func<Vector3d, double, double>;
    }
    public static bool CanLeave { get { return Find() && away != null && leaving != null && near != null; } }
    public static bool Leaving { get { return CanLeave && Try(leaving); } }
    public static string Near { get { return CanLeave ? Try(near) : null; } }
    /// Starts backing away from a ship that is too close. False: it can't, or needn't.
    public static bool Away() { return CanLeave && Try(away); }
    /// The smallest gap to any other ship in the next so many seconds, m, after a change of speed now.
    public static double Room(Vector3d dv, double seconds)
    {
        return CanLeave && room != null ? Try(() => room(dv, seconds)) : 1e9;
    }
    static T Get<T>(Type t, string n) where T : class { var m = t.GetMethod(n, Type.EmptyTypes) ?? (t.GetProperty(n) != null ? t.GetProperty(n).GetGetMethod() : null); if (m != null) return Delegate.CreateDelegate(typeof(T), m, false) as T; var f = t.GetField(n); if (f == null) return null; if (typeof(T) == typeof(Func<bool>)) return (T)(object)(Func<bool>)(() => (bool)f.GetValue(null)); if (typeof(T) == typeof(Func<string>)) return (T)(object)(Func<string>)(() => (string)f.GetValue(null)); return null; }
    static bool Find() { if (!looked) { looked = true; foreach (var a in AssemblyLoader.loadedAssemblies) { var t = a.assembly.GetType("StarshipRefuel.Docking", false); if (t == null) continue; offer = Get<Func<string>>(t, "Offer"); title = Get<Func<string>>(t, "Title"); detail = Get<Func<string>>(t, "Detail"); on = Get<Func<bool>>(t, "On"); begin = Get<Action>(t, "Begin"); stop = Get<Action>(t, "Stop"); Fresh(t); U.Log("docking " + (Ready ? "found" : "found, but it doesn't fit this HUD")); break; } } return Ready; }
    static bool Ready { get { return offer != null && title != null && detail != null && on != null && begin != null && stop != null; } }
    static T Try<T>(Func<T> f) { try { return f(); } catch (Exception e) { U.Log("docking: " + e.Message); offer = null; return default(T); } }      // if it breaks, leave it out for the rest of the game
    public static bool On { get { return Find() && Try(on); } } public static string Offer { get { return Find() ? Try(offer) : null; } } public static string Title { get { return Find() ? Try(title) ?? "" : ""; } } public static string Detail { get { return Find() ? Try(detail) ?? "" : ""; } }
    public static void Begin() { if (Find()) Try(() => { begin(); return 0; }); } public static void Stop() { if (Find()) Try(() => { stop(); return 0; }); }
}
/// The launch window to a ship in orbit, also worked out by StarshipRefuel. Nothing shows without it or without a target.
static class Window
{
    static bool looked;
    static Func<string> offer, detail;
    static Func<double> launch;
    static Func<double[]> plane;
    static Action skip;

    static T Get<T>(Type t, string n) where T : class
    {
        var p = t.GetProperty(n);
        var m = p != null ? p.GetGetMethod() : t.GetMethod(n, Type.EmptyTypes);
        return m == null ? null : Delegate.CreateDelegate(typeof(T), m, false) as T;
    }

    static bool Find()
    {
        if (!looked)
        {
            looked = true;
            foreach (var a in AssemblyLoader.loadedAssemblies)
            {
                var t = a.assembly.GetType("StarshipRefuel.LaunchWindow", false);
                if (t == null) continue;
                offer = Get<Func<string>>(t, "Offer");
                detail = Get<Func<string>>(t, "Detail");
                launch = Get<Func<double>>(t, "Launch");
                plane = Get<Func<double[]>>(t, "Plane");
                skip = Get<Action>(t, "Skip");
                U.Log("launch windows " + (Ready ? "found" : "found, but they don't fit this HUD"));
                break;
            }
        }
        return Ready;
    }

    static bool Ready
    {
        get { return offer != null && detail != null && launch != null && plane != null && skip != null; }
    }

    // if it breaks, leave it out for the rest of the game
    static T Try<T>(Func<T> f, T none)
    {
        try { return Find() ? f() : none; }
        catch (Exception e) { U.Log("launch windows: " + e.Message); offer = null; return none; }
    }

    public static string Offer { get { return Try(() => offer(), null) ?? ""; } }
    public static string Detail { get { return Try(() => detail(), null) ?? ""; } }
    public static double Launch { get { return Try(() => launch(), double.NaN); } }
    public static void Skip() { Try(() => { skip(); return 0; }, 0); }

    public static V3 Plane()
    {
        double[] n = Try(() => plane(), null);
        if (n == null || n.Length != 3) return new V3(0, 0, 0);
        var p = new V3(n[0], n[1], n[2]);
        return p.Mag > .9 && p.Mag < 1.1 ? p : new V3(0, 0, 0);
    }
}
[KSPAddon(KSPAddon.Startup.Flight, false)]
public class Hud : MonoBehaviour, IPen {
    static ModuleBoosterReturn b; static string note = "", home = ""; static double due = -1; static bool dueTower; static Guid rideShip; static bool riding; static ConfigNode result; static double resultAt; public static bool ShipAuto;       // Starship's switch: off unless the person turns it on
    public static void Pending(double at) { due = at; dueTower = true; } public static void NoRide() { riding = false; result = null; ShipAuto = false; } public static void Show(ModuleBoosterReturn m) { b = m; note = home = ""; } public static void Later(double at, bool tower) { due = at; dueTower = tower; note = ""; }
    public static void Home() { due = -1; home = "Back on the tower"; ScreenMessages.PostScreenMessage("Super Heavy is home.", 6); }
    public static void Done(ModuleBoosterReturn m) { home = m.OnTower ? "Caught by the tower" : m.Moved ? "Landed away from the tower" : "Landed where it took off"; ScreenMessages.PostScreenMessage("Super Heavy: " + home + "!", 6); if (riding) { result = m.Store(); resultAt = Planetarium.GetUniversalTime(); } }
    readonly Panel p = new Panel(); ShipPilot pilot; bool first = true, hidden; float next, slow; Vector2 at = new Vector2(-1, -1), grab; bool drag; double keep = -1, boostFull = 1, shipFull = 1; bool blocked;
    static string Notes { get { return KSPUtil.ApplicationRootPath + "GameData/StarshipV3/PluginData/hud.txt"; } }
    // Why did a part blow up? KSP only says that it did, so write down the reason.
    void Why(EventReport r) { if (r != null && r.origin != null && r.origin.partInfo != null && r.origin.partInfo.name.StartsWith("Starship")) U.Log("part lost: " + r.origin.partInfo.name + ", " + r.eventType + ", other: " + r.other + ", " + r.msg + ", craft " + (r.origin.vessel != null ? r.origin.vessel.vesselName + " " + r.origin.vessel.geeForce.ToString("F1") + " g" : "?") + ", skin " + r.origin.skinTemperature.ToString("F0") + " K"); }
    void Reasons(bool add) { foreach (var e in new[] { GameEvents.onCrash, GameEvents.onCollision, GameEvents.onOverheat, GameEvents.onOverG, GameEvents.onOverPressure }) if (add) e.Add(Why); else e.Remove(Why); }
    void Awake() {
        Reasons(true);
        GameEvents.onHideUI.Add(Hide); GameEvents.onShowUI.Add(Unhide); if (!riding && !Returning) { b = null; note = home = ""; due = -1; ShipAuto = false; } Returning = false; p.fold = () => { p.mini = !p.mini; Keep(); }; p.boost.set = SetBoost; p.ship.set = SetShip; p.setWarp = SetWarp;
        try { var a = File.ReadAllText(Notes).Split(' '); at = new Vector2(float.Parse(a[0], U.C), float.Parse(a[1], U.C)); p.mini = a[2] == "1"; p.warp = a.Length > 3 && a[3] == "1"; } catch (Exception) { }
    }
    static bool Returning;
    void Keep() { try { Directory.CreateDirectory(Path.GetDirectoryName(Notes)); File.WriteAllText(Notes, at.x.ToString("F4", U.C) + " " + at.y.ToString("F4", U.C) + " " + (p.mini ? "1" : "0") + " " + (p.warp ? "1" : "0")); } catch (Exception) { } }
    void OnDestroy() { Reasons(false); GameEvents.onHideUI.Remove(Hide); GameEvents.onShowUI.Remove(Unhide); if (pilot != null) pilot.Off(); } void Hide() { hidden = true; } void Unhide() { hidden = false; }
    void FixedUpdate() {
        if (!FlightGlobals.ready || FlightGlobals.ActiveVessel == null) return; foreach (var t in Tower.All(FlightGlobals.GetHomeBody())) if (Time.time - t.claimed > 1) t.Move(false, first ? 100 : Time.fixedDeltaTime); first = false;
        var v = FlightGlobals.ActiveVessel; if (pilot != null && (!pilot.Good || pilot.v != v || ShipPilot.Hull(v) == null)) { if (pilot.v == v && pilot.on) pilot.Give("You're in orbit. The autopilot leaves a space station alone."); pilot.Off(); pilot = null; } if (pilot == null) { var h = ShipPilot.Hull(v); if (h != null) pilot = new ShipPilot(v, h); }
        if (pilot == null) { leave.Cancel(); return; } if (!pilot.on || v.packed) pilot.Read();
        Leave(v); if (ShipAuto && !pilot.on && !Dock.On) { pilot.Take(); }
        if (pilot.on && v.packed && pilot.order.wait >= 0 && pilot.order.wait < (pilot.order.step == Step.Ready ? 95 + TimeWarp.CurrentRate * .1 : 40) && TimeWarp.CurrentRateIndex > 0) TimeWarp.SetRate(0, false);       // out of time warp in time for the next burn
        Warp(v);
    }
    // ------------------------------------------------ another ship close by
    readonly Departure leave = new Departure();
    Vessel leaver;
    static string Taken
    {
        get
        {
            return Dock.Leaving ? "Backing away from the other ship first. Let it finish."
                : "Docking has the controls. Stop docking first.";
        }
    }
    static string DockWord { get { return Dock.Leaving ? "Backing away" : "Docking"; } }
    static string StopWord { get { return Dock.Leaving ? "Stop" : "Stop docking"; } }
    void StopDock() { leave.Cancel(); Dock.Stop(); }
    // Fly home starts only when no other ship is near, and steps back if one comes near before the braking burn.
    void Leave(Vessel v)
    {
        if (pilot.on) { Interrupt(v); return; }
        if (!leave.waiting) return;
        if (v != leaver) { leave.Cancel(); return; }
        if (v.packed) { TimeWarp.SetRate(0, false); return; }
        string near = Neighbors.Near(v);
        Act act = leave.Next(near != null, Dock.Leaving, Time.time);
        if (act == Act.Go) StartHome();
        else if (act == Act.GiveUp)
            note = "Fly home didn't start: " + near + ". Back away on the thrusters, then press it again.";
        else if (act == Act.BackAway)
        {
            note = "Backing away first: " + near + ". Then Fly home starts by itself.";
            U.Log("Fly home waits: " + near + (Dock.Away() ? ", backing away" : ", no thruster control for it"));
        }
    }
    void Interrupt(Vessel v)
    {
        if (!pilot.BeforeBurn) return;
        string near = Neighbors.Near(v);
        double room = near == null && pilot.Turning ? Neighbors.Room(pilot.Burn) : 1e9;
        if (near == null && room >= Neighbors.BurnRoom) return;
        string why = near ?? "the braking burn would pass " + room.ToString("F0") + " m from another ship";
        TimeWarp.SetRate(0, false);
        U.Log("Fly home stops: " + why);
        pilot.Give("Fly home waits: " + why + ".");
        leaver = v;
        leave.Press();
    }
    // ------------------------------------------------ time warp
    // The autopilot asks KSP to warp once for each wait and stops in good time. Slow it down or stop it with KSP's own keys and that wait is yours. Never while Super Heavy is flying: KSP would stop simulating it
    public static bool AutoWarp;       // the switch, for the docking plugin to read
    double warpTo = -1, calm, asked; bool warpMine;
    float ran;       // when it last ran fast. KSP sets its rate to 0 while it is still slowing down for the target, and that isn't the person stopping it
    void Warp(Vessel v) {
        AutoWarp = p.warp;
        double until = pilot != null && p.warp && !Dock.On && !(b != null && b.flying && b.Alone && b.vessel != null && b.vessel.loaded) ? pilot.Until() : -1, t = Planetarium.GetUniversalTime(); int rate = TimeWarp.CurrentRateIndex;
        if (until < 0) { calm = Time.realtimeSinceStartup; if (warpTo > 0 && rate > 0 && t > warpTo - 5) TimeWarp.SetRate(0, false); warpTo = -1; warpMine = false; return; }
        if (warpTo > 0 && Math.Abs(until - warpTo) < 90) { if (rate > 0 || TimeWarp.CurrentRate > 1.01f || v.packed) ran = Time.realtimeSinceStartup; if (rate == 0 && !warpMine && Time.realtimeSinceStartup > Math.Max(asked + 4, ran + 3) && t < warpTo - 20) { warpMine = true; U.Log("time warp stopped early: left to the person for this wait"); } else if (rate > 0 && t > until) TimeWarp.SetRate(0, false); return; }
        if (rate > 0 || v.packed || until < t + 20 || Time.realtimeSinceStartup < calm + 3) return; warpTo = until; warpMine = false; asked = Time.realtimeSinceStartup; U.Log("time warp for " + (until - t).ToString("F0") + " s"); TimeWarp.fetch.WarpTo(until);
    }
    void SetWarp(bool to) { p.warp = to; if (!to && warpTo > 0 && TimeWarp.CurrentRateIndex > 0) { TimeWarp.fetch.CancelAutoWarp(0); TimeWarp.SetRate(0, false); } warpTo = -1; warpMine = false; Keep(); }
    // ------------------------------------------------ the switches
    void SetBoost(bool auto) { if (b == null) return; b.armed = auto; note = auto ? "" : b.Alone && b.vessel != FlightGlobals.ActiveVessel ? "Press Fly Super Heavy to take its controls. Until then the autopilot keeps flying it." : ""; }
    void SetShip(bool auto) {
        if (!auto) leave.Cancel();
        if (!auto) { if (pilot != null && pilot.on) pilot.Give("Starship is yours."); ShipAuto = false; return; }
        if (pilot == null && !riding) { note = "There's no autopilot for this ship: it has none of Starship's flaps. Super Heavy's works as usual."; return; }
        if (pilot == null) { note = "You're at Super Heavy's controls. Starship's autopilot takes over when you go back to it."; ShipAuto = true; return; }
        if (Dock.On) { note = Taken; return; }
        if (!pilot.Steers) { note = pilot.order != null && pilot.order.step == Step.InOrbit ? "In orbit, press Fly home and the autopilot brings Starship back to Starbase." : "The autopilot can't help here."; return; } note = ""; pilot.dropped = ""; ShipAuto = true;
    }
    // ------------------------------------------------ what it says
    void Update() {
        if (!FlightGlobals.ready || FlightGlobals.ActiveVessel == null) return; var v = FlightGlobals.ActiveVessel; if (Time.realtimeSinceStartup > slow) { slow = Time.realtimeSinceStartup + 1; if (b == null) b = v.FindPartModuleImplementing<ModuleBoosterReturn>(); Tanks(v); }
        Aim(v); if (Time.realtimeSinceStartup < next) return; next = Time.realtimeSinceStartup + .15f; Fill(v);
    }
    void Tanks(Vessel v) {
        if (b != null && b.vessel != null) boostFull = Math.Max(1, Cap(b.vessel, "StarshipV3.boost")); if (pilot != null) shipFull = Math.Max(1, Cap(v, "StarshipV3.ship") + Cap(v, "StationBuild.cargo"));
        blocked = false; if (v.situation == Vessel.Situations.PRELAUNCH) { var t = Tower.Find(v.mainBody); if (t != null) foreach (var o in FlightGlobals.Vessels) if (o != v && o.vesselType != VesselType.Debris && (o.GetWorldPos3D() - (Vector3d)t.Catch).magnitude < 60 && o.vesselType != VesselType.EVA && o.vesselType != VesselType.Flag) blocked = true; if (t != null) foreach (var o in FlightGlobals.Vessels) if (o != v && o.loaded && o.FindPartModulesImplementing<ModuleBoosterReturn>().Any(m => m.caught) && (o.GetWorldPos3D() - (Vector3d)t.Catch).magnitude < 150) blocked = true; }
    }
    static double Room(Part q) { double f = 0; foreach (var r in q.Resources) if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer") f += r.maxAmount * r.info.density; return f; } static double Cap(Vessel v, string kind) { double f = 0; foreach (var q in v.parts) if (U.Plain(q.partInfo.name).StartsWith(kind)) f += Room(q); return f; }
    bool AtBooster(Vessel v) { return b != null && b.Alone && b.vessel == v; }
    void Aim(Vessel v) {
        p.aim = false; if (v == null || v.ReferenceTransform == null) return; p.want = -1; p.have = v.ctrlState.mainThrottle; V3 nose; Transform hull; if (AtBooster(v) && b.flying && b.g != null) { nose = b.last.nose; p.want = b.last.engines > 0 ? b.last.throttle : 0; hull = b.part.partTransform; } else if (pilot != null && pilot.order != null && pilot.order.aim && !Dock.On) { nose = pilot.order.nose; p.want = pilot.order.throttle; hull = pilot.hull != null ? pilot.hull.partTransform : null; } else return; if (hull == null) return;       // it broke up
        Transform t = v.ReferenceTransform; Vector3 d = U.F(nose); float off = Vector3.Angle(hull.up, d), x = Vector3.Dot(d, t.right), y = -Vector3.Dot(d, t.forward), m = Mathf.Sqrt(x * x + y * y); if (m < 1e-5f) { x = 0; y = 1; m = 1; } p.aim = true; p.off = off; double k = Math.Min(1.2, off / 40) / m; p.dx = x * k; p.dy = y * k;       // the middle is where the nose points now; pull the nose towards the dot
    }
    string Where(Vessel v, V3 nose) { Vector3 d = U.F(nose), up = v.upAxis; float pitch = 90 - Vector3.Angle(up, d); if (pitch > 86) return "Nose straight up."; Vector3 flat = Vector3.ProjectOnPlane(d, up); double hd = Math.Atan2(Vector3.Dot(flat, (Vector3)v.east), Vector3.Dot(flat, (Vector3)v.north)) * 57.29578; if (hd < 0) hd += 360; return "Nose " + Math.Abs(pitch).ToString("F0") + "° " + (pitch < 0 ? "down" : "up") + ", heading " + hd.ToString("F0") + "°."; }
    static string S(double t) { return t < 90 ? Math.Max(0, t).ToString("F0") + " s" : (t / 60).ToString("F0") + " min"; }
    static string Pct(double x) { return (x * 100).ToString("F0") + "%"; }
    void Say(string phase, string big, string small, bool alert = false) { p.phase = phase; p.big = big; p.small = small; p.alert = alert; }
    void Fill(Vessel v) {
        bool atB = AtBooster(v), joined = b != null && !b.Alone; double mt = v.missionTime; p.clock = v.situation == Vessel.Situations.PRELAUNCH ? "Ready" : "T+" + (mt >= 3600 ? ((int)(mt / 3600)).ToString() + ":" : "") + ((int)(mt / 60) % 60).ToString("00") + ":" + ((int)mt % 60).ToString("00"); p.keys = new List<Press>();
        // Super Heavy
        var B = p.boost; B.there = b != null && b.vessel != null; B.here = atB; B.auto = b == null || b.armed; if (B.there) { B.speed = b.vessel.srfSpeed; B.height = b.vessel.altitude; B.fuel = b.Fuel(); B.full = boostFull; B.need = joined && b.need > 0 && b.need < 5000 ? b.need : -1; int n = b.Lit; B.inner = n >= 3 ? 1 : 0; B.outer = n >= 13 ? 1 : 0; B.rim = n >= 33 ? 1 : 0; }
        B.status = B.there ? joined ? (v.situation == Vessel.Situations.PRELAUNCH ? b.OnTower ? "Will return to the Starbase tower" : "Will land back here: the tower is at Starbase" : b.armed ? "Flies home after separation" : "You can fly it home after separation") : b.caught ? b.state : atB && !b.armed ? "You're flying" : b.state : due > 0 ? "On its way " + (dueTower ? "to the tower" : "to the pad") + ", home in " + S(due - Planetarium.GetUniversalTime()) : home != "" ? home : "Not in this flight";
        // Starship
        var A = p.ship; var sv = pilot != null ? pilot.v : riding ? FlightGlobals.VesselsLoaded.FirstOrDefault(o => o.id == rideShip) : null; A.there = sv != null; A.here = pilot != null; A.auto = ShipAuto; A.lockAuto = pilot != null && !pilot.Steers; if (A.there) { A.speed = sv.srfSpeed; A.height = sv.altitude; A.full = shipFull; if (pilot != null) { A.fuel = pilot.Fuel(); var o = pilot.order; keep = -1; if (!joined && o != null && pilot.guide != null && o.step != Step.Pad && o.step != Step.Down && o.step != Step.Flip && o.step != Step.Burn && sv.parts.Count(q => U.Plain(q.partInfo.name) == U.Ship) == 1) { var f = pilot.now; f.prop = A.fuel; keep = pilot.guide.Reserve(f, o.low, o.high > 0 ? o.high : 1e8); } A.need = keep; int n = pilot.Lit; A.inner = n & 1; A.outer = n >> 1; } }
        A.status = pilot != null ? pilot.on ? "Autopilot is flying" : "You're flying" : riding ? "Waits at separation until you come back" : "Not in this flight"; if (pilot == null && !atB && !riding) { A.name = "YOUR SHIP"; A.there = A.here = true; A.auto = false; A.lockAuto = true; A.speed = v.srfSpeed; A.height = v.altitude; A.fuel = 0; A.full = 1; A.need = -1; A.inner = A.outer = 0; A.status = "You're flying. No autopilot for this one"; } else A.name = "STARSHIP";
        if (atB) FillBooster(v); else if (pilot != null && pilot.order != null) FillShip(v, joined); else if (!(joined && FillSplit(v, true))) Say("", joined ? "Fly it by hand" : "", joined ? "Super Heavy tells you here when to separate." : "");
        // changing seats
        if (b != null && b.flying && !riding && !atB && b.vessel.loaded && !b.vessel.packed) p.keys.Add(new Press(b.armed ? "Ride Super Heavy" : "Fly Super Heavy", Ride, false, !b.armed)); if (riding) p.keys.Add(new Press("Back to ship", Back, false, b == null || !b.flying));
        bool low = keep > 0 && A.there && A.fuel < keep; string kept = "Keep " + keep.ToString("F0") + " t to brake, flip and land. You have " + A.fuel.ToString("F0") + " t."; if (low && pilot != null && pilot.order.step == Step.InOrbit) Say("In orbit", A.fuel < keep * .67 ? "Not enough fuel left to land" : "Down to your landing fuel: come home now", kept, true);
        if (pilot != null && !joined && Dock.On) { Say(DockWord, Dock.Title, Dock.Detail); p.keys.Clear(); p.keys.Add(new Press(StopWord, StopDock, false, true)); A.status = "Docking by itself"; p.aim = false; }
        else if (pilot != null && pilot.order != null && pilot.order.step == Step.InOrbit && !joined && !pilot.on) { string offer = Dock.Offer; if (!string.IsNullOrEmpty(offer)) p.keys.Add(new Press(offer.Length > 21 ? "Dock" : offer, Dock.Begin, false, true)); if (!string.IsNullOrEmpty(offer) && offer.Length > 21 && !low) p.small = offer + ". " + p.small; }
        p.foot = low ? "Low on landing fuel. " + kept : note != "" ? note : riding ? "KSP flies one ship at a time. Go back and Starship carries on from the moment of separation; Super Heavy's flight home still counts." : pilot != null && pilot.dropped != "" ? pilot.dropped : pilot != null && pilot.on ? (pilot.GoingHome ? (pilot.ToArms ? "Heading for the arms of " + pilot.Where + ". " : "Landing on " + pilot.Where + ". ") : "") + "Touch any flight or throttle key and Starship is yours again." + (warpMine ? " Time warp is yours for this wait." : "") : blocked ? "Something is standing on the tower's arms. Recover it before you launch." : joined && b != null && !b.armed ? "At separation, press Fly Super Heavy to take it home yourself. Starship waits for you at that moment." : b != null && b.flying && !atB ? "The autopilot flies Super Heavy home while you fly Starship." : "You fly Starship. The dot shows where to point; its Autopilot switch is there if you want it.";
    }
    void FillBooster(Vessel v) {
        var g = b.g; if (b.caught || g == null || !b.flying) { Say("Super Heavy", b.state, riding ? "Go back to Starship when you're ready." : ""); return; } bool me = b.Hands; int n = b.last.engines; string pw = n == 0 ? "engines off" : n + " engines, " + Pct(b.last.throttle); double drift = v.horizontalSrfSpeed;
        if (me) foreach (int k in new[] { 33, 13, 3, 0 }) { int kk = k; p.keys.Add(new Press(k == 0 ? "Off" : k.ToString(), () => b.Pick(kk), b.Lit == k, b.Lit != k && n == k && k > 0)); }
        double light = (g.height - g.lightAt) / Math.Max(1, -v.verticalSpeed); bool wrong = me && b.Lit != n; string miss = g.miss < 0 || g.miss > 1e8 ? "" : "It would come down " + Panel.High(g.miss) + " from the tower. ";
        if (!me) { Say("Super Heavy", ModuleBoosterReturn.Words(g), g.phase == Phase.Fins ? "Engines light in " + S(light) + ". " + miss : g.phase >= Phase.Landing13 ? Panel.High(g.height) + " above " + (b.OnTower ? "the arms." : b.Moved ? "the ground." : "the pad.") : miss); return; }
        switch (g.phase) {
            case Phase.Wait: Say("Separated", "Get ready to flip", "Let Starship pull clear first: light its engines."); break;
            case Phase.Flip: Say("Flip", "Swing round to the dot", "Light 3 engines at " + Pct(b.last.throttle) + ": they turn it.", wrong); break;
            case Phase.Boostback: Say("Boostback", "Burn: " + pw, miss + "Cut the engines when that is under 400 m.", wrong); break;
            case Phase.Coast: Say("Coasting", "Engines off, stay on the dot", miss + "The grid fins steer once there's air.", b.Lit != 0 && v.ctrlState.mainThrottle > .01); break;
            case Phase.Fins: Say("Falling", light < 15 ? "Light 13 engines in " + S(light) : "Tail first, stay on the dot", miss + "Landing burn in " + S(light) + ".", light < 6); break;
            default: Say("Landing burn", wrong ? "Switch to " + n + " engines" : "Stay on the dot: " + pw, Panel.High(g.height) + " above " + (b.OnTower ? "the arms" : b.Moved ? "the ground" : "the pad") + ", " + (V3Off(g, v)).ToString("F0") + " m off centre, drifting " + drift.ToString("F1") + " m/s, falling " + (-v.verticalSpeed).ToString("F0") + " m/s.", wrong); break;
        }
    }
    static double V3Off(Guide g, Vessel v) { return (U.V(v.CoMD - v.mainBody.position) - g.target).Off(g.target.Unit).Mag; }
    /// The count to separation. True if it has something to say that can't wait.
    bool FillSplit(Vessel v, bool me) {
        double sep = b.SepIn;
        if (b.need > 0 && b.need < 5000 && v.situation != Vessel.Situations.PRELAUNCH && !v.LandedOrSplashed) {
            string keep = "Super Heavy has " + b.fuel.ToString("F0") + " t and needs " + b.need.ToString("F0") + " t to get home."; double left = b.fuel - b.need;
            if (left < -45) { Say("Climbing", "Super Heavy can't get home now", keep + " Separate whenever you like.", true); return true; }
            if (left <= 0 || sep >= 0 && sep < .5) { Say("Separation", me ? "SEPARATE NOW: press Space" : "Separating", keep, true); return true; } if (sep >= 0 && sep < 20) { Say("Climbing", "Separate in " + sep.ToString("F0") + " s", keep + (me ? " Press Space at zero." : " The autopilot does it."), sep < 6); return true; }
        }
        return false;
    }
    /// On the pad with a ship in orbit to fly to: when to go.
    void FillWindow(string offer)
    {
        double left = Window.Launch - Planetarium.GetUniversalTime();
        if (!pilot.on) pilot.waiting = false;
        if (pilot.on)
        {
            p.keys.Add(new Press("Wait for the window", () => pilot.waiting = !pilot.waiting, pilot.waiting));
            p.keys.Add(new Press("Lift off now", pilot.LiftOff, false, !pilot.waiting));
        }
        if (left > 45) p.keys.Add(new Press("Skip ahead", Window.Skip));
        string how = pilot.on
            ? pilot.waiting ? " It lifts off by itself." : ""
            : " Full throttle, then Space.";
        Say("Launch window", offer, Window.Detail + how);
    }
    void FillShip(Vessel v, bool joined) {
        var o = pilot.order; bool me = !pilot.on; string where = o.aim ? Where(v, o.nose) + " " : ""; string path = "Low point " + Panel.High(o.low) + ", high point " + (o.high > 0 && o.high < 1e9 ? Panel.High(o.high) : "away from here") + "."; double sep = joined ? b.SepIn : -1;
        if (!joined && me && o.step != Step.Pad) { int l = pilot.Lit; foreach (int k in new[] { 6, 3, 0 }) { int kk = k; p.keys.Add(new Press(k == 0 ? "Off" : k == 6 ? pilot.All.ToString() : k.ToString(), () => pilot.Pick(kk), l == (k == 6 ? 3 : k == 3 ? 1 : 0))); } }
        if (joined && FillSplit(v, me)) return;
        string sepNote = sep > 0 && sep < 600 ? " Separation in " + S(sep) + "." : ""; Leg leg = pilot.guide.climb != null ? pilot.guide.climb.leg : Leg.Pad;
        switch (o.step) {
            case Step.Pad: string window = Window.Offer; if (joined && window != "") FillWindow(window); else if (joined && pilot.on) { p.keys.Add(new Press("Lift off", pilot.LiftOff, false, true)); Say("On the pad", "Ready: press Lift off", "The autopilot flies to a " + Panel.High(pilot.guide.orbit) + " orbit and separates when it's time."); } else Say("On the pad", "Full throttle, then Space", "Go straight up first. The dot shows when to start leaning."); break;
            case Step.Up: Say("Lift-off", me ? "Straight up" : "Climbing straight up", "Stay on the dot until you're clear of the tower." + sepNote); break;
            case Step.Lean: Say("Climbing", me ? "Lean over with the dot" : "Leaning over", where + sepNote); break;
            case Step.Raise: Say("Climbing", me ? "Burn along the dot" : "Raising the high point", where + "Until the high point reaches " + Panel.High(pilot.guide.orbit) + ". Now " + Panel.High(o.high) + "."); break;
            case Step.Coast: Say("Coasting", "Relight in " + S(o.wait), (me ? "Engines off. " : "") + "One last burn makes it an orbit. " + path, me && o.wait < 10); break;
            case Step.Orbit: Say("Into orbit", leg == Leg.Orbit ? "Nearly there: a little more, level" : me ? "Burn along the dot" : "Burning for orbit", where + path); break;
            case Step.InOrbit: Say("In orbit", "You're in orbit", path + " Fly home takes Starship back to Starbase."); if (!joined && me) p.keys.Insert(0, new Press("Fly home", FlyHome, false, true)); break;
            case Step.Ready: { var h = pilot.guide.ret; Say("Going home", o.wait < 1 ? "Turning to brake" : "Brake in " + S2(o.wait), "Starbase will pass " + Panel.High(Math.Abs(h.sideMiss)) + " to the side, close enough to steer to."); if (o.wait > 130 && TimeWarp.CurrentRateIndex == 0) p.keys.Add(new Press("Skip ahead", Skip, false, true)); break; }
            case Step.Brake: Say("Going home", "Braking out of orbit", "Until the way down ends at Starbase." + (pilot.guide.ret.miss < 1e7 ? " Now " + Panel.High(pilot.guide.ret.miss) + " too far." : "")); break;
            case Step.Entry: if (pilot.GoingHome) { var h = pilot.guide.ret; Say("Coming home", h.way == Way.Coast ? "Falling towards Starbase" : me ? "Heat shield first, follow the dot" : "Steering to Starbase", (me ? where + Roll(o) : "") + (h.miss >= 0 && h.miss < 1e7 ? "Heading for " + Panel.High(h.miss) + " from " + (pilot.ToArms ? "the arms. " : "the landing spot. ") : "") + "Down in " + S2(h.fallFor) + "."); break; } Say("Coming down", me ? "Heat shield first" : "Holding heat shield first", where + Roll(o) + (o.tooHeavy ? Heavy(v) : "Don't let the nose drop: in thick air it's hard to lift again.")); break;
            case Step.Flop: Say("Belly flop", o.tooHeavy ? "Too heavy to land" : o.wait >= 0 && o.wait < 60 ? "Flip in " + S(o.wait) : me ? "Stay flat, belly down" : "Holding flat", o.tooHeavy ? Heavy(v) : where + Roll(o) + "Flip at " + Panel.High(o.flipAt) + " above the ground.", o.tooHeavy || o.wait < 6); break;
            case Step.Flip: Say("Flip", me ? "FLIP NOW: " + o.engines + " engines, " + Pct(o.throttle) : "Flipping", "Swing the nose up onto the dot; the engines turn it.", true); break;
            case Step.Burn: Say("Landing burn", (me ? "Stay on the dot: " + Pct(o.throttle) : pilot.GoingHome && pilot.ToArms ? "Down into the arms" : "Landing burn"), Panel.High(Math.Max(0, pilot.now.height)) + (pilot.GoingHome && pilot.ToArms ? " above the arms, falling " : " up, falling ") + (-v.verticalSpeed).ToString("F0") + " m/s, drifting " + v.horizontalSrfSpeed.ToString("F0") + " m/s." + (o.engines == 3 && pilot.Lit == 3 && me ? " Use only the 3 centre engines." : ""), me && pilot.Lit == 0); break;
            case Step.Down: { bool held = pilot.hold != null && pilot.hold.caught; Say("Home", held ? pilot.hold.state : "Landed", held ? "Recover Starship before you use this tower again." : ""); break; }
            default: Say("", "", "The flying help works on worlds with air."); break;
        }
    }
    static string S2(double t) { return t < 90 ? S(t) : t < 5400 ? (t / 60).ToString("F0") + " min" : (t / 3600).ToString("F1") + " hours"; }
    void Skip() { if (pilot != null && pilot.GoingHome && pilot.guide.ret.wait > 130) TimeWarp.fetch.WarpTo(pilot.guide.ret.burnAt - 95); }
    void FlyHome() { if (pilot == null || pilot.on) return; if (Dock.On && !Dock.Leaving) { note = Taken; return; } if (pilot.v.packed) { note = "Stop time warp first."; return; } leaver = pilot.v; leave.Press(); }
    void StartHome()
    {
        string why = pilot.ComeHome(keep);
        double effort = pilot.Effort;
        U.Log("flaps for the fall: " + (effort * 100).ToString("F0") + " % of their travel");
        note = why == "" && effort > Balance.Most
            ? "Careful: with this cargo the nose is too heavy for the flaps. Starship may tip over on the way down." : why;
        if (why == "") { pilot.dropped = ""; ShipAuto = true; }
        else U.Log("not flying home: " + why);
    }
    string Heavy(Vessel v) { double g = 9.81, most = pilot.now.f6 / (1.25 * g) - (v.totalMass - pilot.Fuel()); return " Burn or dump fuel until " + Math.Max(0, most).ToString("F0") + " t is left; you have " + pilot.Fuel().ToString("F0") + " t."; }
    string Roll(ShipOrder o) { if (o.belly.Mag < .5) return ""; V3 n = pilot.now.nose, a = pilot.now.belly.Off(n).Unit, c = o.belly.Off(n).Unit; double r = Math.Atan2(V3.Dot(V3.Cross(a, c), n), V3.Dot(a, c)) * 57.3; return Math.Abs(r) < 12 ? "" : "Roll " + (r > 0 ? "left " : "right ") + Math.Abs(r).ToString("F0") + "° to put the heat shield first. "; }
    // ------------------------------------------------ riding, and coming back
    void Ride() { var v = FlightGlobals.ActiveVessel; rideShip = v.id; result = null; GamePersistence.SaveGame(U.RideSave, HighLogic.SaveFolder, SaveMode.OVERWRITE); riding = true; note = ""; U.Log("riding the booster; the ship is kept in the save \"" + U.RideSave + "\""); FlightGlobals.ForceSetActiveVessel(b.vessel); }
    void Back() {
        var game = GamePersistence.LoadGame(U.RideSave, HighLogic.SaveFolder, true, false); if (game == null || game.flightState == null) { note = "Couldn't open the save \"" + U.RideSave + "\"."; return; } var l = game.flightState.protoVessels; l.RemoveAll(q => q.protoPartSnapshots.Any(s => U.Plain(s.partName) == U.Cluster) && q.protoPartSnapshots.All(s => !U.Rider(s.partName)) && q.protoPartSnapshots.Any(s => s.modules.Any(m => m.moduleName == "ModuleBoosterReturn" && m.moduleValues.GetValue("flying") == "True")));
        int i = l.FindIndex(q => q.vesselID == rideShip); if (i < 0) { note = "Starship isn't in that save."; return; } if (result == null && b != null && b.vessel == FlightGlobals.ActiveVessel) result = b.Rest(out resultAt); if (result != null) Records.Carry(result, resultAt); riding = false; Returning = true; result = null; b = null; note = ""; FlightDriver.StartAndFocusVessel(game, i);
    }
    // ------------------------------------------------ drawing
    float K { get { return Mathf.Min(Mathf.Clamp(GameSettings.UI_SCALE, .6f, 2.5f), Screen.width / (float)(Panel.W + 20)); } } Vector2 down; bool moved; readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();
    void OnGUI() {
        if (hidden || !FlightGlobals.ready || FlightGlobals.ActiveVessel == null || !(pilot != null || b != null && b.vessel != null || riding)) return; float k = K; double w = p.mini ? Panel.TabW : Panel.W, h = p.mini ? Panel.TabH : Panel.H;
        if (at.x < 0) at = new Vector2((float)(.5 - w * k / 2 / Screen.width), 1 - (float)(h * k + 235 * GameSettings.UI_SCALE * GameSettings.UI_SCALE_NAVBALL) / Screen.height); Vector2 o = new Vector2(Mathf.Clamp(at.x * Screen.width, 0, Mathf.Max(0, Screen.width - (float)w * k)), Mathf.Clamp(at.y * Screen.height, 0, Mathf.Max(0, Screen.height - (float)h * k)));
        var was = GUI.matrix; GUI.matrix = Matrix4x4.TRS(new Vector3(o.x, o.y, 0), Quaternion.identity, new Vector3(k, k, 1)); var e = Event.current; bool inside = new Rect(0, 0, (float)w, (float)h).Contains(e.mousePosition); if (e.type == EventType.MouseDown && inside) { down = e.mousePosition; grab = GUIUtility.GUIToScreenPoint(e.mousePosition) - o; drag = true; moved = false; }
        p.Draw(this); GUI.matrix = was; if (e.type == EventType.MouseDrag && drag) { Vector2 m = e.mousePosition - grab; if ((m - o).magnitude > 4) moved = true; if (moved) at = new Vector2(m.x / Screen.width, m.y / Screen.height); e.Use(); } if (e.type == EventType.MouseUp && drag) { drag = false; Keep(); e.Use(); } else if (e.type == EventType.MouseDown && inside) e.Use();
    }
    static Color C(Ink c) { return new Color(c.r, c.g, c.b, c.a); }
    public void Box(double x, double y, double w, double h, double round, Ink c) { if (Event.current.type != EventType.Repaint || w <= 0 || h <= 0) return; GUI.DrawTexture(new Rect((float)x, (float)y, (float)w, (float)h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, C(c), 0, (float)Math.Min(round, Math.Min(w, h) / 2)); }
    public void Ring(double x, double y, double r, double t, Ink c) { if (Event.current.type != EventType.Repaint) return; GUI.DrawTexture(new Rect((float)(x - r), (float)(y - r), (float)(2 * r), (float)(2 * r)), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, C(c), (float)t, (float)r); }
    public void Text(double x, double y, double w, double h, string s, int size, bool bold, int align, Ink c) {
        if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return; int id = size * 100 + (bold ? 10 : 0) + (align + 1) + (h > 30 ? 20 : 0); GUIStyle g; if (!styles.TryGetValue(id, out g)) { GUI.skin = null; g = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, wordWrap = h > 30, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0), alignment = h > 30 ? TextAnchor.UpperLeft : align < 0 ? TextAnchor.MiddleLeft : align > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter }; styles[id] = g; } g.normal.textColor = C(c); g.Draw(new Rect((float)x, (float)y, (float)w, (float)h), s, false, false, false, false);
    }
    public bool Click(double x, double y, double w, double h) { var r = new Rect((float)x, (float)y, (float)w, (float)h); if (Event.current.type != EventType.MouseUp || !drag || moved || !r.Contains(Event.current.mousePosition) || !r.Contains(down)) return false; GUIUtility.keyboardControl = 0; return true; }
}
}
