// Automatic rendezvous and docking in KSP. Meet.cs and Dock.cs decide; this file reads the game and works the controls.
// It moves the ship only with its engines and steering thrusters, which burn fuel as usual, and turns it with the reaction wheels.
// The Starship HUD looks up the static members of Docking by name: Offer, Begin, Stop, On, Title, Detail.
using System; using System.Collections.Generic; using UnityEngine;
namespace StarshipRefuel
{
    public static partial class Docking
    {
        internal static Docker me; static string offer; static float asked = -9; static Vessel found;
        public static bool On { get { return me != null && me.on; } }
        public static string Title { get { return On ? me.Title() : ""; } }
        public static string Detail { get { return On ? me.Detail() : ""; } }
        public static string Offer() { if (On || me == null) return null; if (Time.realtimeSinceStartup - asked > 1f || Time.realtimeSinceStartup < asked) { asked = Time.realtimeSinceStartup; found = null; try { found = Docker.Find(FlightGlobals.ActiveVessel); } catch (Exception e) { Debug.LogWarning("[StarshipRefuel] docking: looking for ships failed: " + e.Message); } offer = found == null ? null : "Dock with " + found.GetDisplayName(); } return offer; }
        public static void Begin() { if (On || me == null) return; asked = -9; Offer(); if (found != null) me.Begin(FlightGlobals.ActiveVessel, found); else ScreenMessages.PostScreenMessage("Docking: no other ship with a matching free port here.", 5f); }
        internal static bool Waiting { get { return On && me.Waiting; } } internal static void Skip() { if (On) me.skip = true; }
        // The HUD's "Auto time warp" switch. Without the HUD, docking skips its waits by itself.
        static System.Reflection.MemberInfo sw; static bool looked;
        internal static bool AutoWarp { get { try { if (!looked) { looked = true; foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType("StarshipAutopilot.Hud"); if (t == null) continue; const System.Reflection.BindingFlags f = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static; sw = (System.Reflection.MemberInfo)t.GetField("AutoWarp", f) ?? t.GetProperty("AutoWarp", f); break; } }
            var x = sw as System.Reflection.FieldInfo; if (x != null) return (bool)x.GetValue(null); var y = sw as System.Reflection.PropertyInfo; if (y != null) return (bool)y.GetValue(null, null); } catch (Exception) { } return true; } }
        public static void Stop() { if (On) me.End("Docking stopped. The ship is yours."); }
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public partial class Docker : MonoBehaviour
    {
        const string Kind = "StarshipRefuel"; internal bool on, skip; Vessel v, it; Meet meet; Dock dock; ModuleDockingNode mine, theirs; Order order; V3 slide; float since; string said = ""; float set = 0, sasAt = 0; double warped = -1; double sizeMe, sizeIt, spent, allow; int plans; bool rcsWas;
        struct Kept { public float limit; public bool p, y, r; } readonly Dictionary<ModuleRCS, Kept> kept = new Dictionary<ModuleRCS, Kept>(); readonly Dictionary<ModuleDockingNode, Vector2> pull = new Dictionary<ModuleDockingNode, Vector2>();
        static void Log(string s) { Debug.Log("[StarshipRefuel] docking: " + s); }
        static V3 V(Vector3d a) { return new V3(a.x, a.y, a.z); } static Vector3 F(V3 a) { return new Vector3((float)a.x, (float)a.y, (float)a.z); }
        public void Awake() { Docking.me = this; }
        public void OnDestroy() { Unhook(); if (on) Release(); if (Docking.me == this) Docking.me = null; }

        // ---- who can dock with whom
        // Fuel ports fit only the other sex. Crew ports (KSP's standard size: the Moon lander's nose, the crewed Starship's nose cone) all fit each other.
        // Only our own crew ports count, because this guidance hasn't been tried on other ships' shapes.
        const string Crew = "size1"; const int Probe = 1, Socket = 2, Hatch = 4;
        static int Sort(ModuleDockingNode n, string part)
        {
            if (n.nodeType == Kind) return n.genderFemale ? Socket : Probe;
            return n.nodeType == Crew && part.StartsWith("Starship", StringComparison.Ordinal) ? Hatch : 0;
        }
        static bool Fits(int a, int b) { return (a & Probe) != 0 && (b & Socket) != 0 || (a & Socket) != 0 && (b & Probe) != 0 || (a & b & Hatch) != 0; }
        static int Free(ModuleDockingNode n) { return n.state == "Ready" ? Sort(n, n.part.partInfo.name) : 0; }
        static int Ports(Vessel w)
        {
            int f = 0;
            if (w.loaded)
            {
                foreach (Part p in w.parts) { var n = p.FindModuleImplementing<ModuleDockingNode>(); if (n != null) f |= Free(n); }
                return f;
            }
            if (w.protoVessel != null) foreach (var s in w.protoVessel.protoPartSnapshots)
            {
                if (s.partInfo == null || s.partInfo.partPrefab == null) continue;
                var n = s.partInfo.partPrefab.FindModuleImplementing<ModuleDockingNode>(); if (n == null) continue;
                var m = s.modules.Find(q => q.moduleName == "ModuleDockingNode"); string st = m == null ? null : m.moduleValues.GetValue("state");
                if (st == null || !st.StartsWith("Docked")) f |= Sort(n, s.partInfo.name);
            }
            return f;
        }
        // The lander's port sits under its nose cap. The cap belongs to StarshipMoon.dll, so it is looked up by name.
        static void Uncap(ModuleDockingNode n)
        {
            foreach (PartModule m in n.part.Modules)
            {
                if (m.moduleName != "ModuleMoonSwing" || m.Fields["wide"] == null || (bool)m.Fields.GetValue("wide")) continue;
                m.Events["Swing"].Invoke(); Log("opening the nose cap of " + n.vessel.GetDisplayName());
            }
        }
        static bool Clean(Vessel w) { return Ship.InSpace(w) && w.situation == Vessel.Situations.ORBITING && w.orbit.PeR > w.mainBody.Radius + (w.mainBody.atmosphere ? w.mainBody.atmosphereDepth : 5000); }
        // The chosen target if there is one, else the nearest ship round the same world with a free port that fits
        internal static Vessel Find(Vessel v, bool pad = false)
        {
            if (v == null || !v.loaded || !pad && !Clean(v)) return null; if (!pad && v.parts.Exists(x => x.partInfo.name.Contains("boost"))) return null; int own = Ports(v); if (own == 0) return null;
            var t = FlightGlobals.fetch.VesselTarget; Vessel w = t == null ? null : t.GetVessel(); if (w != null && w != v) { if (w.mainBody != v.mainBody || !Clean(w)) return null; return Fits(own, Ports(w)) ? w : null; }
            Vessel best = null; double d = 1e99; foreach (Vessel q in FlightGlobals.Vessels)
            {
                if (q == v || q.mainBody != v.mainBody || q.vesselType == VesselType.Debris || q.vesselType == VesselType.SpaceObject || q.vesselType == VesselType.EVA || q.vesselType == VesselType.Flag || !Clean(q)) continue;
                double e = (q.GetWorldPos3D() - v.GetWorldPos3D()).magnitude; if (e >= d) continue; if (Fits(own, Ports(q))) { d = e; best = q; }
            }
            return best;
        }

        // ---- start and end
        internal void Begin(Vessel a, Vessel b)
        {
            v = a; it = b; on = true; since = Time.time; meet = null; dock = null; mine = theirs = null; order = null; slide = new V3(0, 0, 0); said = ""; warped = -1; skip = false; spent = allow = 0; plans = 0; set = 0; FlightInputHandler.state.mainThrottle = 0; rcsWas = v.ActionGroups[KSPActionGroup.RCS];
            FlightGlobals.fetch.SetVesselTarget(it); v.ActionGroups.SetGroup(KSPActionGroup.RCS, true); v.ActionGroups.SetGroup(KSPActionGroup.SAS, false); sizeMe = Size(v); sizeIt = 0;
            foreach (var r in v.FindPartModulesImplementing<ModuleRCS>()) { kept[r] = new Kept { limit = r.thrustPercentage, p = r.enablePitch, y = r.enableYaw, r = r.enableRoll }; r.enablePitch = r.enableYaw = r.enableRoll = false; }      // thrusters slide, wheels turn
            float own = 100; foreach (var k in kept) own = k.Value.limit; foreach (var q in v.FindPartModulesImplementing<ModuleRefuelPort>()) q.thrusters = own;
            v.OnPreAutopilotUpdate += Touch; v.OnFlyByWire += Fly; Log("start with " + it.GetDisplayName() + ", " + Far().ToString("F0") + " m away, mass " + v.totalMass.ToString("F0") + " t");
        }
        void Release()
        {
            on = parkMode = leaveMode = false; park = null; leave = null; Hold(false); if (v != null) { v.OnPreAutopilotUpdate -= Touch; v.OnFlyByWire -= Fly; } foreach (var k in kept) if (k.Key != null) { k.Key.thrustPercentage = k.Value.limit; k.Key.enablePitch = k.Value.p; k.Key.enableYaw = k.Value.y; k.Key.enableRoll = k.Value.r; }
            if (v != null) foreach (var q in v.FindPartModulesImplementing<ModuleRefuelPort>()) q.thrusters = -1;
            foreach (var k in pull) if (k.Key != null) { k.Key.acquireForce = k.Value.x; k.Key.acquireTorque = k.Value.y; } kept.Clear(); pull.Clear(); FlightInputHandler.state.mainThrottle = 0; if (v != null) v.ctrlState.mainThrottle = 0; Relight();
            var w = FlightGlobals.ActiveVessel; if (w != null) { w.ActionGroups.SetGroup(KSPActionGroup.SAS, true); w.ActionGroups.SetGroup(KSPActionGroup.RCS, rcsWas); }
        }
        internal void End(string why) { why = why.Replace("Docking", Task); Release(); if (TimeWarp.CurrentRateIndex > 0) TimeWarp.SetRate(0, false); Log("end: " + why); ScreenMessages.PostScreenMessage(why, 6f); }
        double Far() { return (it.GetWorldPos3D() - v.GetWorldPos3D()).magnitude; }
        static double Size(Vessel w) { double m = 5; Vector3 c = w.CoM; foreach (Part p in w.parts) foreach (Collider k in p.GetComponentsInChildren<Collider>()) if (!k.isTrigger) m = Math.Max(m, (k.bounds.center - c).magnitude + k.bounds.extents.magnitude); return Math.Min(m, 300); }      // the wheel station reaches 223 m
        // How far both ships reach from their centres, added up; 0 until KSP has loaded the other ship
        double Reach()
        {
            if (sizeIt <= 0 && it.loaded) sizeIt = Size(it);
            return sizeIt > 0 ? sizeMe + sizeIt : 0;
        }
        // before SAS adds its own: this is what the person is pressing
        void Touch(FlightCtrlState c)
        {
            if (!on || Time.time - since < .7f || v != FlightGlobals.ActiveVessel) return;
            if (Math.Abs(c.pitch - c.pitchTrim) > .15f || Math.Abs(c.yaw - c.yawTrim) > .15f || Math.Abs(c.roll - c.rollTrim) > .15f || Math.Abs(c.X) > .15f || Math.Abs(c.Y) > .15f || Math.Abs(c.Z) > .15f || Math.Abs(c.mainThrottle - set) > .03f) End("You took over. The ship is yours.");
        }

        // a game saved while docking was on comes back with the thrusters turned down: put them right
        // crew ports have no refueling module to make them ready after launch (see ModuleRefuelPort.Mend)
        static void Prepare()
        {
            foreach (Vessel x in FlightGlobals.VesselsLoaded) foreach (Part p in x.parts)
            {
                var n = p.FindModuleImplementing<ModuleDockingNode>();
                if (n != null && n.nodeTypes.Count == 0 && Sort(n, p.partInfo.name) == Hatch) ModuleRefuelPort.Mend(n);
            }
        }
        float mended; public void Update()
        {
            if (Time.time - mended < 1 && Time.time >= mended) return; mended = Time.time; Prepare();
            if (on) return; var w = FlightGlobals.ActiveVessel; if (w == null || !w.loaded) return; float own = -1; var ports = w.FindPartModulesImplementing<ModuleRefuelPort>(); foreach (var q in ports) if (q.thrusters >= 0) { own = q.thrusters; q.thrusters = -1; } Relight(w, ports); if (own < 0) { MendParked(w); return; }
            foreach (var r in w.FindPartModulesImplementing<ModuleRCS>()) { r.thrustPercentage = own; r.enablePitch = r.enableYaw = r.enableRoll = true; } Log("thrusters put back to " + own.ToString("F0") + " % after loading");
        }

        // ---- thinking, every physics step
        public void FixedUpdate()
        {
            if (!on) { Parted(); return; } if (mine != null && theirs != null && mine.vessel != null && mine.vessel == theirs.vessel) { End("Docked."); return; }
            if (v == null || it == null || v != FlightGlobals.ActiveVessel || !v.loaded) { End("Docking stopped."); return; } if (it.mainBody != v.mainBody) { End("Docking stopped: the ships are at different worlds."); return; }
            double now = Planetarium.GetUniversalTime(); V3 zero = new V3(0, 0, 0);
            if (Beside()) { }
            else if (dock == null)
            {
                if (meet == null) { meet = new Meet { mu = v.mainBody.gravParameter, floor = v.mainBody.Radius + (v.mainBody.atmosphere ? v.mainBody.atmosphereDepth + 5000 : 15000) }; Pick(); }
                V3 r = V(v.CoMD - v.mainBody.position), u = V(v.obt_velocity), R = V(it.orbit.getRelativePositionAtUT(now).xzy), W = V(it.orbit.getOrbitalVelocityAtUT(now).xzy); if (it.loaded) { R = V(it.CoMD - v.mainBody.position); W = V(it.obt_velocity); }
                meet.main = Math.Min(10, Math.Max(.2, thrust / v.totalMass)); meet.small = Weakest() * .8; meet.budget = Budget(); meet.size = Reach(); Way was = meet.way; order = meet.Go(now, r, u, R, W, order != null && order.aim.Mag > .5 ? V(Nose()).Angle(order.aim) : 3, TimeWarp.fixedDeltaTime); if (order.aim.Mag > .5 && order.push > 0 && V(Nose()).Angle(order.aim) > .06) order.push = 0;
                // a brake of our own: never burn much more than planned, whatever went wrong
                if (meet.way != was && (meet.way == Way.Plane || meet.way == Way.Plan)) { spent = allow = 0; if (++plans > 12) { End("Docking stopped: it keeps missing the other ship. The ship is yours."); return; } } allow = Math.Max(allow, meet.need * 1.5 + 60); if (set > 0 && !v.packed) spent += Math.Min(meet.main, set * thrust / v.totalMass) * TimeWarp.fixedDeltaTime;
                if (spent > allow) { End("Docking stopped to save fuel: it used more than planned. The ship is yours."); return; }
                if (meet.way != was) Log(meet.way + ", " + (Far() / 1000).ToString("F2") + " km, " + (W - u).Mag.ToString("F1") + " m/s apart, plan " + meet.need.ToString("F1") + " m/s");
                if (meet.way == Way.Cannot) { End("Docking: " + meet.why); return; } slide = order.slide; Warp(now);
                if (meet.way == Way.There && it.loaded) Arrive();
            }
            else
            {
                if (v.packed) { if (TimeWarp.CurrentRateIndex > 0) TimeWarp.SetRate(0, false); slide = zero; return; } if (Far() > 2150 || !it.loaded) { dock = null; meet = null; mine = theirs = null; return; }
                if (mine == null || theirs == null || !(mine.state == "Ready" || mine.state.StartsWith("Acq")) || !(theirs.state == "Ready" || theirs.state.StartsWith("Acq"))) if (!Choose()) { if (Time.time - since > 20) End("Docking: no free ports that fit."); return; }
                Still();
                bool close = !it.packed && mine.part.rb != null && theirs.part.rb != null; Port a = P(mine, v, sizeMe, close), b = P(theirs, it, sizeIt, close); Leg was = dock.leg; dock.accel = Weakest() * .9; V3 g = V(FlightGlobals.getGeeForceAtPosition(it.CoMD) - FlightGlobals.getGeeForceAtPosition(v.CoMD));
                slide = dock.Go(a, b, TimeWarp.fixedDeltaTime) + g; if (dock.leg != was) Log(was + " to " + dock.leg + ": gap " + dock.gap.ToString("F2") + " m, aside " + dock.aside.ToString("F2") + ", tilt " + dock.tilt.ToString("F1") + ", roll " + dock.roll.ToString("F1") + ", closing " + dock.closing.ToString("F2") + " m/s");
                if (dock.failed) { End("Docking: " + dock.why + " The ship is yours."); return; }
            }
            if (on) Announce();
        }
        // the other ship holds still
        void Still()
        {
            if (it.packed || Time.time <= sasAt) return;
            sasAt = Time.time + 3; if (!it.ActionGroups[KSPActionGroup.SAS]) it.ActionGroups.SetGroup(KSPActionGroup.SAS, true);
        }
        void Announce()
        {
            string s = Title(); if (s == said) return; said = s;
            ScreenMessages.PostScreenMessage((leaveMode ? "" : Task + ": ") + s, 5f, ScreenMessageStyle.UPPER_LEFT);
        }
        // Time warp jumps the ship along its orbit without thrust, so it stays locked while the ship is steering or burning.
        const string Lock = "StarshipRefuelDocking"; bool held; void Hold(bool to) { if (to == held) return; held = to; if (to) InputLockManager.SetControlLock(ControlTypes.TIMEWARP, Lock); else InputLockManager.RemoveControlLock(Lock); }
        void Warp(double now)
        {
            Hold(order.push > 0 || order.slide.Mag > 0 || order.point && order.warpTo < 0 || meet.way == Way.Brake || meet.way == Way.Fix);
            if (order.push > 0 || order.slide.Mag > 0 || order.point && order.warpTo < 0) { if (v.packed) TimeWarp.SetRate(0, false); return; }
            if (order.warpTo > now && v.packed && TimeWarp.CurrentRateIndex > 0 && order.warpTo - now < TimeWarp.CurrentRate * .25) { TimeWarp.SetRate(TimeWarp.CurrentRateIndex - 1, true, false); return; }      // slow down before a burn, also when the person warps
            if (order.warpTo < now + 12 || TimeWarp.CurrentRateIndex > 0) return; if (!skip && (!Docking.AutoWarp || Math.Abs(order.warpTo - warped) < 60)) return; skip = false; warped = order.warpTo; TimeWarp.fetch.WarpTo(order.warpTo);      // once for each wait, so the person can stop it
        }
        static Port P(ModuleDockingNode n, Vessel w, double size, bool close)
        {
            Vector3 p = n.nodeTransform.position; Vector3 spin = !w.packed && n.part.rb != null ? n.part.rb.angularVelocity : Vector3.zero; V3 vel = close ? V((Vector3d)n.part.rb.GetPointVelocity(p)) : V(w.obt_velocity) + V3.Cross(V((Vector3d)spin), V((Vector3d)p - w.CoMD));
            return new Port { pos = V((Vector3d)p), vel = vel, face = V((Vector3d)n.nodeTransform.forward), up = V((Vector3d)n.nodeTransform.up), centre = V(w.CoMD), spin = V((Vector3d)spin), size = size };
        }
        // the pair of free ports that needs the shortest trip
        bool Choose()
        {
            mine = theirs = null; double best = 1e99; foreach (Part p in v.parts) { var a = p.FindModuleImplementing<ModuleDockingNode>(); if (a == null || Free(a) == 0 || a.nodeTransform == null) continue; foreach (Part q in it.parts) { var b = q.FindModuleImplementing<ModuleDockingNode>(); if (b == null || b.nodeTransform == null || !Fits(Free(a), Free(b))) continue; double d = (b.nodeTransform.position + b.nodeTransform.forward * 75 - v.CoM).magnitude; if (d < best) { best = d; mine = a; theirs = b; } } }
            if (mine == null) return false; Uncap(mine); Uncap(theirs); foreach (var n in new[] { mine, theirs }) if (!pull.ContainsKey(n)) { pull[n] = new Vector2(n.acquireForce, n.acquireTorque); n.acquireForce = 2; n.acquireTorque = 5; }      // so the thrusters, not the ports' magnets, bring the ships together
            Log("ports " + mine.part.partInfo.name + " and " + theirs.part.partInfo.name); return true;
        }

        // ---- engines and thrusters
        readonly List<ModuleEngines> main = new List<ModuleEngines>(); double thrust, exhaust = 3300;
        void Pick()
        {   // the most efficient engines that can still burn
            main.Clear(); double isp = 0; string kind = ""; var all = v.FindPartModulesImplementing<ModuleEngines>(); foreach (var e in all) { double i = e.atmosphereCurve.Evaluate(0); if (!e.flameout && e.isEnabled && e.maxThrust > 0 && i > isp) { isp = i; kind = e.part.partInfo.name; } }
            thrust = 0; foreach (var e in all) if (e.part.partInfo.name == kind && Math.Abs(e.atmosphereCurve.Evaluate(0) - isp) < .1) { main.Add(e); thrust += e.maxThrust * e.thrustPercentage / 100; } if (isp > 0) exhaust = isp * 9.80665;
            Remember(all); foreach (var e in all) if (main.Contains(e)) { if (!e.EngineIgnited) e.Activate(); } else if (e.EngineIgnited) e.Shutdown();
        }
        void Quiet() { foreach (var e in main) if (e != null && e.EngineIgnited) e.Shutdown(); }
        Vector3d Nose() { Vector3 d = Vector3.zero; foreach (var e in main) if (e != null) foreach (var t in e.thrustTransforms) d -= t.forward; return d.sqrMagnitude > 0 ? (Vector3d)d.normalized : (Vector3d)v.ReferenceTransform.up; }
        double Budget() { double f = 0, keep = 0; foreach (Part p in v.parts) { var q = p.FindModuleImplementing<ModuleRefuelPort>(); if (q != null) keep = Math.Max(keep, q.keep); } f = Ship.Tonnes(Ship.Tanks(v.parts, false), false); return exhaust * Math.Log(v.totalMass / Math.Max(1, v.totalMass - Math.Max(0, f - keep))); }
        static Vector3 Blow(ModuleRCS r, int i) { Transform t = r.thrusterTransforms[i]; return r.useZaxis ? t.forward : t.up; }
        double Cap(Vector3 push) { double c = 0; foreach (var k in kept) { var r = k.Key; if (r == null || !r.rcsEnabled) continue; for (int i = 0; i < r.thrusterTransforms.Count; i++) { float d = -Vector3.Dot(Blow(r, i), push); if (d > 0 && r.thrusterTransforms[i].gameObject.activeInHierarchy) c += d * d * r.thrusterPower * k.Value.limit / 100; } } return c; }
        double weak; float weakAt = -9; double Weakest() { if (Time.time - weakAt < 1 && Time.time >= weakAt) return weak; weakAt = Time.time; Transform t = v.ReferenceTransform; double m = 1e9; foreach (var d in new[] { t.right, -t.right, t.up, -t.up, t.forward, -t.forward }) m = Math.Min(m, Cap(d)); return weak = Math.Max(.005, m / v.totalMass); }

        void Fly(FlightCtrlState c)
        {
            if (!on || v == null || v.packed || v != FlightGlobals.ActiveVessel) return; Transform t = v.ReferenceTransform; c.X = c.Y = c.Z = 0; c.pitch = c.yaw = c.roll = 0;
            // turning
            V3 err = Turn(t); Vector3 T = Vector3.zero, p, q; foreach (Part a in v.parts) foreach (PartModule m in a.Modules) { var k = m as ITorqueProvider; if (k == null || m is ModuleRCS) continue; k.GetPotentialTorque(out p, out q); T += new Vector3(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(q.x)), Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(q.y)), Mathf.Max(Mathf.Abs(p.z), Mathf.Abs(q.z))); }
            V3 w = Dock.Steer(V((Vector3d)t.InverseTransformDirection(F(err))), V((Vector3d)v.angularVelocity), V((Vector3d)v.MOI), V((Vector3d)T)); c.pitch = -(float)w.x; c.roll = -(float)w.y; c.yaw = -(float)w.z;
            // main engines
            set = dock == null && order != null && order.push > 0 && thrust > 0 ? Mathf.Clamp01((float)(order.push * v.totalMass / thrust)) : 0; c.mainThrottle = set; FlightInputHandler.state.mainThrottle = set;
            // thrusters: KSP drops inputs under 5 %, so turn the thrusters themselves down and keep the input large
            Vector3 l = t.InverseTransformDirection(F(slide)); Vector3 u = new Vector3(Need(l.x, t.right), Need(l.y, t.up), Need(l.z, t.forward)); if (u.magnitude > 1) u = u.normalized; double lim = Dock.Limiter(Math.Max(Math.Abs(u.x), Math.Max(Math.Abs(u.y), Math.Abs(u.z))));
            foreach (var k in kept) if (k.Key != null) k.Key.thrustPercentage = (float)(k.Value.limit * lim); u /= (float)lim; c.X = -u.x; c.Z = -u.y; c.Y = -u.z; if (!v.ActionGroups[KSPActionGroup.RCS]) v.ActionGroups.SetGroup(KSPActionGroup.RCS, true);
        }
        // how far the ship still has to turn, as an axis times an angle
        V3 Turn(Transform t)
        {
            V3 err = new V3(0, 0, 0);
            if (park != null) return ParkError();
            if (leave != null) return LeaveError();
            if (dock != null) return mine == null || dock.up.Mag < .5 ? err : Dock.Error(V((Vector3d)mine.nodeTransform.forward), V((Vector3d)mine.nodeTransform.up), dock.face, dock.up);
            if (order == null || !order.point || order.aim.Mag <= .5) return err;
            V3 n = V(Nose()), x = V3.Cross(n, order.aim); double s = x.Mag;
            if (s > 1e-6) return x * (Math.Atan2(s, V3.Dot(n, order.aim)) / s);
            return V3.Dot(n, order.aim) < 0 ? V((Vector3d)t.right) * Math.PI : err;
        }
        float Need(float a, Vector3 axis) { return a == 0 ? 0 : (float)(a * v.totalMass / Math.Max(.01, Cap(a > 0 ? axis : -axis))); }

        // ---- words for the HUD
        static string Long(double s) { return s < 90 ? s.ToString("F0") + " s" : s < 5400 ? (s / 60).ToString("F0") + " min" : (s / 3600).ToString("F1") + " h"; }
        internal bool Waiting { get { return dock == null && order != null && order.push <= 0 && order.warpTo > Planetarium.GetUniversalTime() + 12 && TimeWarp.CurrentRateIndex == 0; } }
        internal string Title() { return leave != null ? leave.Title : park != null ? park.Title : dock != null ? dock.Title : meet != null ? meet.Title : "Planning"; }
        internal string Detail()
        {
            const string yours = " Press any flight key to take over."; if (it == null) return ""; if (leave != null) return Far().ToString("F0") + " m from " + it.GetDisplayName() + ", clear at " + leave.Safe.ToString("F0") + " m." + yours; if (park != null) return ParkDetail();
            if (dock != null) return dock.leg == Leg.Around || dock.leg == Leg.Clear ? Far().ToString("F0") + " m from " + it.GetDisplayName() + "." + yours : (dock.why != "" ? dock.why + ". " : "") + Math.Max(0, dock.gap).ToString("F1") + " m to go, " + dock.aside.ToString("F1") + " m off centre, " + dock.closing.ToString("F2") + " m/s." + yours;
            string s = (Far() / 1000).ToString("F1") + " km away"; if (meet != null && (meet.way == Way.Coast || meet.way == Way.Wait || meet.way == Way.Fix)) s += ", arriving in " + Long(meet.t2 - Planetarium.GetUniversalTime()); if (meet != null && meet.need > 0) s += ". Plan: " + meet.need.ToString("F0") + " m/s"; return s + "." + (Waiting ? " Warp time to skip the wait; it slows down before the burn." : held ? " Time warp is held until this is done." + yours : yours);
        }
    }
}
