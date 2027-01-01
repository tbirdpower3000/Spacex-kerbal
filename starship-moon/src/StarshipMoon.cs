// StarshipMoon: the moving pieces of the Moon lander: legs, lift, solar arrays, nose cap and the switch to the landing engines.
// Our own code, plain KSP 1.12, needs only the StarshipV3 parts. Lines in KSP.log start with [StarshipMoon].
using System;
using System.Collections.Generic;
using UnityEngine;
namespace StarshipMoon
{
    static class U
    {
        public static void Log(string s) { Debug.Log("[StarshipMoon] " + s); }
        public static void Say(string s) { ScreenMessages.PostScreenMessage(s, 5f, ScreenMessageStyle.UPPER_CENTER); }
        public static bool Live(Vessel v) { return HighLogic.LoadedSceneIsFlight && v != null && v.loaded && !v.packed; }
        public static bool Is(Part p, string v3, string v4) { return p.partInfo.name == v3 || p.partInfo.name == v4; }
        public static bool Booster(Part p) { return Is(p, "StarshipV3.boostCluster", "StarshipV4.boostCluster"); }
        public static bool Raptor(Part p) { return p.partInfo.name.StartsWith("StarshipV3.raptor") || p.partInfo.name.StartsWith("StarshipV4.raptor"); }
        public static float Ease(float t) { return t * t * (3 - 2 * t); }
    }

    // A landing leg: beam, foot that stays level, and a three-stage strut that follows. Same sums as leg_pose() in moonshapes.py.
    public class ModuleMoonLeg : PartModule
    {
        [KSPField] public float open = -126f, level = 36f, time = 6f;
        [KSPField(isPersistant = true)] public bool down = false;
        [KSPField(isPersistant = true)] public float at = 0f;
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Leg")] public string state = "";
        Transform leg, foot; Transform[] s = new Transform[3]; Quaternion rl, rf; Quaternion[] rs = new Quaternion[3]; Vector3 h, a, top, low; bool ok;
        public override void OnStart(StartState st)
        {
            leg = part.FindModelTransform("leg"); foot = part.FindModelTransform("foot"); for (int i = 0; i < 3; i++) s[i] = part.FindModelTransform("strut" + i);
            ok = leg != null && foot != null && s[0] != null && s[1] != null && s[2] != null; if (!ok) { Debug.LogError("[StarshipMoon] leg pieces missing on " + part.name); return; }
            rl = leg.localRotation; rf = foot.localRotation; h = leg.localPosition; a = foot.localPosition; for (int i = 0; i < 3; i++) rs[i] = s[i].localRotation; top = s[0].localPosition; low = s[2].localPosition; Pose();
        }
        void Pose()
        {
            float t = U.Ease(at); leg.localRotation = rl * Quaternion.AngleAxis(open * t, Vector3.up); Quaternion b = leg.localRotation * Quaternion.Inverse(rl);
            foot.localPosition = h + b * (a - h); foot.localRotation = b * rf * Quaternion.AngleAxis(level * t, Vector3.up);
            Vector3 l = h + b * (low - h); Quaternion q = Quaternion.FromToRotation(low - top, l - top);
            for (int i = 0; i < 3; i++) s[i].localRotation = q * rs[i]; s[1].localPosition = (top + l) * .5f; s[2].localPosition = l;
            state = at <= 0 ? "Folded" : at >= 1 ? "Down" : "Moving"; Events["Toggle"].guiName = down ? "Fold all legs" : "Lower all legs";
        }
        void Set(bool to)
        {
            if (!to && vessel != null && vessel.Landed) { U.Say("The legs stay down while the ship is standing on them"); return; }
            foreach (var p in HighLogic.LoadedSceneIsEditor ? EditorLogic.fetch.ship.parts : vessel.parts) foreach (var m in p.FindModulesImplementing<ModuleMoonLeg>()) m.down = to;
        }
        [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Lower all legs")] public void Toggle() { Set(!down); }
        // every leg gets the key press, so each one only answers for itself
        [KSPAction("Lower or fold the legs", KSPActionGroup.Gear)] public void GearAction(KSPActionParam p) { if (down && vessel.Landed) return; down = !down; }
        public void FixedUpdate()
        {
            if (!ok) return; float want = down ? 1f : 0f; if (at == want) return; if (HighLogic.LoadedSceneIsFlight && !U.Live(vessel)) return;
            at = Mathf.MoveTowards(at, want, TimeWarp.fixedDeltaTime / time); Pose(); if (at == want) U.Log("leg " + state);
        }
        public override string GetInfo() { return "Press G to lower or fold the legs. Raise the landing legs' speed limit to about 5 m/s."; }
    }

    // One or more pieces that swing about their hinges together: solar arrays (which also make power) and the nose cap.
    public class ModuleMoonSwing : PartModule
    {
        [KSPField] public string hinges = "", what = "Solar arrays";
        [KSPField] public float angle = 90f, time = 12f, power = 0f;
        [KSPField(isPersistant = true)] public bool wide = false;
        [KSPField(isPersistant = true)] public float at = 0f;
        [KSPField(guiActive = false, guiName = "Solar power", guiFormat = "0.0", guiUnits = " EC/s")] public float making = 0f;
        readonly List<Transform> t = new List<Transform>(); readonly List<Quaternion> rest = new List<Quaternion>(); readonly List<Vector3> face = new List<Vector3>();
        public override void OnStart(StartState st)
        {
            foreach (string n in hinges.Split(',')) { var x = part.FindModelTransform(n.Trim()); if (x == null) { Debug.LogError("[StarshipMoon] no hinge " + n); continue; } t.Add(x); rest.Add(x.localRotation); Vector3 o = x.localPosition; o.y = 0; face.Add(Quaternion.Inverse(x.localRotation) * o.normalized); }
            Fields["making"].guiActive = power > 0; Actions["SwingAction"].guiName = "Open or close: " + what.ToLower(); Pose();
        }
        void Pose() { for (int i = 0; i < t.Count; i++) t[i].localRotation = rest[i] * Quaternion.AngleAxis(angle * U.Ease(at), Vector3.up); Events["Swing"].guiName = (wide ? "Close: " : "Open: ") + what.ToLower(); }
        [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Open")] public void Swing()
        {
            if (!wide && HighLogic.LoadedSceneIsFlight && vessel.dynamicPressurekPa > .1) { U.Say(what + ": wait until the ship is out of the air"); return; }
            wide = !wide; Events["Swing"].guiName = (wide ? "Close: " : "Open: ") + what.ToLower();
        }
        [KSPAction("Open or close")] public void SwingAction(KSPActionParam p) { Swing(); }
        public void FixedUpdate()
        {
            float want = wide ? 1f : 0f; if (at != want && (!HighLogic.LoadedSceneIsFlight || U.Live(vessel))) { at = Mathf.MoveTowards(at, want, TimeWarp.fixedDeltaTime / time); Pose(); }
            if (power <= 0 || !HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded) return; making = 0; if (!vessel.directSunlight) return;
            Vector3 sun = (Planetarium.fetch.Sun.transform.position - part.transform.position).normalized; float near = (float)(vessel.solarFlux / PhysicsGlobals.SolarLuminosityAtHome);
            for (int i = 0; i < t.Count; i++) { float c = Vector3.Dot(t[i].rotation * face[i], sun); if (c < 0 && at < .5f) c = 0; making += power * Mathf.Abs(c) * near; }         // cells on both faces; folded, only the outer one sees light
            part.RequestResource("ElectricCharge", -(double)making * TimeWarp.fixedDeltaTime);
        }
        public override string GetInfo() { return power > 0 ? "Up to " + (power * hinges.Split(',').Length) + " EC/s in full sunlight at Kerbin's distance." : what; }
    }

    // The lift. The platform folds up as the outer door, opens, then rides two cables down to the ground, carrying whoever stands on it.
    public class ModuleMoonLift : PartModule
    {
        [KSPField] public float openAngle = -90f, maxDrop = 38f, speed = 2f, foldTime = 5f, floor = 0f, thick = .14f, x0 = 4.7f, x1 = 6.8f, half = 1.15f;
        [KSPField(isPersistant = true)] public float fold = 0f, drop = 0f;       // fold: 0 shut, 1 open
        [KSPField(isPersistant = true)] public int order = 0;                    // 0 shut, 1 at the door, 2 down
        [KSPField(guiActive = true, guiActiveUnfocused = true, unfocusedRange = 60f, guiName = "Lift")] public string state = "";
        Transform lift; Transform[] cable = new Transform[2]; Quaternion rest; Vector3 home; float pace; bool ok; int was = -1;
        public override void OnStart(StartState st)
        {
            lift = part.FindModelTransform("lift"); cable[0] = part.FindModelTransform("cable0"); cable[1] = part.FindModelTransform("cable1"); ok = lift != null && cable[0] != null && cable[1] != null;
            if (!ok) { Debug.LogError("[StarshipMoon] lift pieces missing"); return; } rest = lift.localRotation; home = lift.localPosition; Pose(); if (HighLogic.LoadedSceneIsFlight) GameEvents.onAttemptEva.Add(Hatch);
        }
        public void OnDestroy() { GameEvents.onAttemptEva.Remove(Hatch); }
        void Pose()
        {
            lift.localRotation = rest * Quaternion.AngleAxis(openAngle * U.Ease(fold), Vector3.up); lift.localPosition = home + Vector3.down * drop;
            foreach (var c in cable) { c.localScale = new Vector3(1, Mathf.Max(.02f, drop), 1); }
            state = fold <= 0 ? "Shut" : fold < 1 ? "Moving" : drop <= 0 ? "At the door" : pace > 0 ? "Moving, " + drop.ToString("0") + " m down" : "Stopped, " + drop.ToString("0") + " m down";
        }
        void Hatch(ProtoCrewMember who, Part p, Transform t)
        {
            if (p != part || (fold >= 1 && drop < .05f)) return; FlightEVA.fetch.overrideEVA = true; U.Say(fold >= 1 ? "Bring the lift up to the door first" : "Open the lift door first: right-click the crew cabin");
        }
        [KSPEvent(guiActive = true, guiActiveUnfocused = true, unfocusedRange = 60f, externalToEVAOnly = false, guiName = "Lift: down to the ground")] public void Down() { order = 2; }
        [KSPEvent(guiActive = true, guiActiveUnfocused = true, unfocusedRange = 60f, externalToEVAOnly = false, guiName = "Lift: open, or up to the door")] public void Up() { order = 1; }
        [KSPEvent(guiActive = true, guiName = "Lift: shut the door")] public void Shut() { order = 0; }
        [KSPAction("Lift: down")] public void DownAction(KSPActionParam p) { Down(); }
        [KSPAction("Lift: up")] public void UpAction(KSPActionParam p) { Up(); }
        [KSPAction("Lift: shut")] public void ShutAction(KSPActionParam p) { Shut(); }
        List<Part> Riders()
        {
            var o = new List<Part>(); foreach (var v in FlightGlobals.VesselsLoaded)
            {
                if (!v.isEVA || v.packed || v.rootPart == null || v.rootPart.rb == null) continue; Vector3 p = part.transform.InverseTransformPoint(v.rootPart.transform.position);
                if (p.x > x0 - .1f && p.x < x1 + .1f && Mathf.Abs(p.z) < half + .1f && p.y > floor - drop - .2f && p.y < floor - drop + 1.6f) o.Add(v.rootPart);
            }
            return o;
        }
        // metres between the platform and the ground (or anything standing there)
        float Below()
        {
            float d = 999f; Vector3 dir = -part.transform.up; float y = floor - drop - thick;
            foreach (float x in new[] { x0 + .2f, x1 - .1f }) foreach (float z in new[] { -half + .1f, half - .1f })
                { RaycastHit hit; if (Physics.Raycast(part.transform.TransformPoint(new Vector3(x, y, z)), dir, out hit, 60f, 1 << 15 | 1 << 28)) d = Mathf.Min(d, hit.distance); }
            return d;
        }
        public void FixedUpdate()
        {
            if (!ok || !U.Live(vessel)) return; float dt = TimeWarp.fixedDeltaTime, f0 = fold, d0 = drop;
            if (order == 2 && !vessel.LandedOrSplashed) { order = 1; U.Say("The lift only goes down when the ship has landed"); }
            if (order == 0 && drop <= 0 && fold > 0 && fold >= 1 && Riders().Count > 0) { order = 1; U.Say("Someone is still on the lift"); }
            bool open = order > 0 || drop > 0;
            fold = Mathf.MoveTowards(fold, open ? 1f : 0f, dt / foldTime);
            if (fold >= 1)
            {
                float gap = order == 2 ? Mathf.Min(maxDrop - drop, Below() - .03f) : drop, v = Mathf.Min(speed, Mathf.Sqrt(Mathf.Max(0, 2 * .6f * gap)) + .02f);
                if (gap <= .02f) { v = 0; if (order != 2) drop = 0; }
                pace = Mathf.MoveTowards(pace, v, .6f * dt); if (pace > v) pace = v; float step = Mathf.Min(pace * dt, Mathf.Max(0, gap)); drop = Mathf.Max(0, drop + (order == 2 ? step : -step));
            }
            else pace = 0;
            if (drop != d0) { Vector3 move = -part.transform.up * (drop - d0); foreach (var r in Riders()) r.rb.position += move; }
            if (drop != d0 || fold != f0 || was != order) Pose();
            if (was != order) { was = order; U.Log("lift order " + order + ", now " + drop.ToString("0.0") + " m down, ground " + Below().ToString("0.0") + " m below"); }
        }
        public override string GetInfo() { return "Carries Kerbals between the crew cabin and the ground, about 36 m."; }
    }

    // Hands the flying from the Raptors to the 18 landing engines and back.
    public class ModuleMoonThrust : PartModule
    {
        [KSPField(isPersistant = true)] public bool on = false;
        [KSPField(guiActive = true, guiName = "Throttle to hover", guiFormat = "0", guiUnits = " %")] public float hover = 0f;
        [KSPField(guiActive = true, guiName = "Feet above ground", guiFormat = "0", guiUnits = " m")] public float height = 0f;
        [KSPField] public float feet = 35f;                                     // from this part down to the soles
        ModuleEnginesFX mine; float next; readonly List<ModuleEnginesFX> resting = new List<ModuleEnginesFX>();
        public override void OnStart(StartState st) { mine = part.FindModuleImplementing<ModuleEnginesFX>(); Name(); }
        void Name() { Events["Swap"].guiName = on ? "Switch to Raptors" : "Switch to landing engines"; }
        [KSPEvent(guiActive = true, guiName = "Switch to landing engines")] public void Swap()
        {
            if (mine == null) return; if (!on && vessel.parts.Exists(U.Booster)) { U.Say("Separate from Super Heavy first"); return; }
            on = !on; FlightInputHandler.state.mainThrottle = 0f;               // start each set from zero, so the ship never jumps
            var all = new List<ModuleEnginesFX>(); foreach (var p in vessel.parts) if (U.Raptor(p)) all.AddRange(p.FindModulesImplementing<ModuleEnginesFX>());
            if (on) { resting.Clear(); foreach (var e in all) if (e.EngineIgnited) { resting.Add(e); e.Shutdown(); } }
            else { var back = resting.Exists(e => e != null && all.Contains(e)) ? resting : all; foreach (var e in back) if (e != null) e.Activate(); }      // the ones that were lit before, or all after a reload
            if (on) mine.Activate(); else mine.Shutdown(); Name(); U.Say(on ? "Landing engines ready. Hover at about " + Hover().ToString("0") + "% throttle" : "Raptors ready"); U.Log((on ? "landing engines" : "Raptors") + ", mass " + vessel.totalMass.ToString("0") + " t, height " + Height().ToString("0") + " m, falling " + (-vessel.verticalSpeed).ToString("0.0") + " m/s");
        }
        [KSPAction("Switch between Raptors and landing engines", KSPActionGroup.Custom01)] public void SwapAction(KSPActionParam p) { Swap(); }
        float Hover() { double g = vessel.mainBody.gravParameter / Math.Pow(vessel.mainBody.Radius + vessel.altitude, 2); return (float)(100 * vessel.totalMass * g / Math.Max(1, mine.maxThrust)); }
        float Height() { return (float)(vessel.radarAltitude - Vector3d.Dot(vessel.CoMD - (Vector3d)part.transform.position, vessel.upAxis)) - feet * Mathf.Max(0, Vector3.Dot(part.transform.up, vessel.upAxis)); }
        public void Update()
        {
            if (!U.Live(vessel) || mine == null) return; hover = Hover(); height = Height();
            if (vessel.radarAltitude > 5000 || vessel.LandedOrSplashed || Time.time < next || vessel.mainBody.atmosphere) return; next = Time.time + 2; U.Log(string.Format("descent: feet {0:0} m up, falling {1:0.0} m/s, sideways {2:0.0} m/s, mass {3:0} t, throttle {4:0.00}, {5}", height, -vessel.verticalSpeed, vessel.horizontalSrfSpeed, vessel.totalMass, vessel.ctrlState.mainThrottle, on ? "landing engines" : "Raptors"));
        }
    }
}
