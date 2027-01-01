// StarshipRefuel: moves propellant between two docked Starships in orbit. Our own code, plain KSP 1.12, needs only the StarshipV3 parts.
// A light push from the steering thrusters makes the liquid sink to the bottom of the tanks (settling), then tank pressure moves it.
// Every step is written to KSP.log on lines starting [StarshipRefuel].
using System;
using System.Collections.Generic;
using UnityEngine;
namespace StarshipRefuel
{
    public static class Ship
    {
        // Every part on this side of a docking, stopping wherever two docking ports meet. Crew ports carry no fuel, so a ship on one is another side.
        public static List<Part> Side(Part start)
        {
            var seen = new HashSet<Part> { start }; var todo = new Queue<Part>(); todo.Enqueue(start); var o = new List<Part>();
            while (todo.Count > 0)
            {
                Part p = todo.Dequeue(); o.Add(p); bool port = p.FindModuleImplementing<ModuleDockingNode>() != null;
                var near = new List<Part>(p.children); if (p.parent != null) near.Add(p.parent);
                foreach (Part q in near) if (!(port && q.FindModuleImplementing<ModuleDockingNode>() != null) && seen.Add(q)) todo.Enqueue(q);
            }
            return o;
        }
        // Main tanks, smallest first, so a tanker's cargo goes before its own landing fuel. The nose tank is for landing and is never drained.
        public static List<Part> Tanks(List<Part> side, bool withNose)
        {
            var o = new List<Part>();
            foreach (Part p in side) if (p.Resources.Contains("LiquidFuel") && p.Resources.Contains("Oxidizer") && (withNose || p.FindModuleImplementing<ModuleCommand>() == null)) o.Add(p);
            o.Sort((a, b) => a.Resources["LiquidFuel"].maxAmount.CompareTo(b.Resources["LiquidFuel"].maxAmount)); return o;
        }
        public static double Sum(List<Part> tanks, string res, bool space)
        {
            double s = 0; foreach (Part p in tanks) { PartResource r = p.Resources[res]; if (r.flowState) s += space ? r.maxAmount - r.amount : r.amount; } return s;
        }
        public static double Tonnes(List<Part> tanks, bool space) { return (Sum(tanks, "LiquidFuel", space) + Sum(tanks, "Oxidizer", space)) * Physics.UnitsToTonnes; }
        public static double Take(List<Part> tanks, string res, double units)
        {
            double left = units; foreach (Part p in tanks) { PartResource r = p.Resources[res]; if (!r.flowState || left <= 0) continue; double d = Math.Min(left, r.amount); r.amount -= d; left -= d; } return units - left;
        }
        public static double Give(List<Part> tanks, string res, double units)
        {
            double left = units; for (int i = tanks.Count - 1; i >= 0; i--) { PartResource r = tanks[i].Resources[res]; if (!r.flowState || left <= 0) continue; double d = Math.Min(left, r.maxAmount - r.amount); r.amount += d; left -= d; } return units - left;
        }
        public static bool InSpace(Vessel v) { return v != null && (v.situation == Vessel.Situations.ORBITING || v.situation == Vessel.Situations.ESCAPING || (v.situation == Vessel.Situations.SUB_ORBITAL && v.atmDensity <= 0)); }
    }

    public class ModuleRefuelPort : PartModule
    {
        [KSPField] public float maxFlow = 30f;                  // units a second through this port's lines, 5 kg a unit
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Keep for own use", guiUnits = " t", guiFormat = "0"), UI_FloatRange(minValue = 0f, maxValue = 200f, stepIncrement = 1f)]
        public float keep = 38f;
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Push", guiUnits = " milli-g", guiFormat = "0.00"), UI_FloatRange(minValue = 0.02f, maxValue = 1f, stepIncrement = 0.02f)]
        public float push = 0.1f;
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Settling rules"), UI_Toggle(enabledText = "Real", disabledText = "Off (quick test)")]
        public bool real = true;
        [KSPField(isPersistant = true)] public bool sending;
        [KSPField(isPersistant = true)] public double settled, moved, spent, warped, leftOut;
        [KSPField(guiActive = true, guiName = "Refueling")] public string status = "Not docked";
        [KSPField(guiActive = false, guiName = "Gap")] public string gap = "";
        [KSPField(guiActive = false, guiName = "Line-up")] public string angles = "";

        ModuleDockingNode node; Vessel flown; bool saved, rcsWas, sasWas; double shown, clock, now; bool flowing;
        readonly List<Jet> jets = new List<Jet>();
        readonly Dictionary<ModuleRCS, float> limits = new Dictionary<ModuleRCS, float>();
        static void Log(string s) { Debug.Log("[StarshipRefuel] " + s); }

        public override void OnStart(StartState state) { node = part.FindModuleImplementing<ModuleDockingNode>(); if (node == null) Debug.LogError("[StarshipRefuel] no docking node on " + part.name); else { Mend(node); node.undockEjectionForce = 0; } }      // the ports' own push is far from the ship's middle and tips the noses together; Leaving.cs backs away instead
        // KSP reads which ports fit together only when a ship's file lists the port's settings. Ours don't, so a freshly launched ship's port
        // caught nothing until the game was saved and loaded once. Fill in what KSP would have read.
        internal static void Mend(ModuleDockingNode n)
        {
            if (n.nodeTypes.Count > 0) return;
            foreach (string t in n.nodeType.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)) n.nodeTypes.Add(t);
            if (n.referenceNode == null && n.referenceAttachNode != "") n.referenceNode = n.part.FindAttachNode(n.referenceAttachNode);
            Log("port made ready: " + n.part.name);
        }

        // The port we are docked to, or null
        public ModuleRefuelPort Partner()
        {
            if (node == null || node.otherNode == null) return null; Part q = node.otherNode.part;
            return q != null && q.vessel == vessel && (part.parent == q || q.parent == part) ? q.FindModuleImplementing<ModuleRefuelPort>() : null;
        }
        // The name this side had before docking, and the tonnes that would move if it sent now
        public string ShipName { get { return node != null && node.vesselInfo != null ? node.vesselInfo.name : part.partInfo.title; } }
        // KSP offers "Undock" on only one of the two docked ports
        public ModuleDockingNode Undockable()
        {
            ModuleRefuelPort o = Partner(); if (o == null) return null;
            return node.Events["Undock"].active ? node : o.node.Events["Undock"].active ? o.node : null;
        }
        public double CanSend()
        {
            ModuleRefuelPort o = Partner(); if (o == null) return 0;
            return Math.Max(0, Math.Min(Ship.Tonnes(Ship.Tanks(Ship.Side(part), false), false) - keep, Ship.Tonnes(Ship.Tanks(Ship.Side(o.part), true), true)));
        }
        [KSPEvent(guiActive = false, guiName = "Send fuel through this port")]
        public void Send()
        {
            ModuleRefuelPort o = Partner(); if (o == null) return; if (o.sending) o.Finish("the other ship started sending");
            // one transfer at a time in a docked group, because they would share the same thrusters
            foreach (Part p in vessel.parts) { ModuleRefuelPort m = p.FindModuleImplementing<ModuleRefuelPort>(); if (m != null && m != this && m.sending) m.Finish("another transfer started"); }
            sending = true; settled = moved = spent = warped = leftOut = 0; clock = 0; flowing = false; shown = -1;
            Log("start: " + Ship.Tonnes(Ship.Tanks(Ship.Side(part), false), false).ToString("0.0") + " t on the sending side, keep " + keep + " t, push " + push + " milli-g, " + (real ? "real rules" : "quick test"));
        }
        [KSPEvent(guiActive = false, guiName = "Stop sending")] public void Stop() { Finish("stopped by hand"); }
        [KSPEvent(guiActive = false, guiName = "Dock automatically")] public void AutoDock() { Docking.Begin(); }
        [KSPField(isPersistant = true)] public float thrusters = -1;      // the thrusters' own limiter while docking has them turned down; a game saved in mid-docking is put right from this
        [KSPField(isPersistant = true)] public string lit = "";         // the engines that were on before docking changed them, for the same reason (Engines.cs)
        [KSPField(guiActive = false, guiName = "Launch window")] public string window = "";
        [KSPEvent(guiActive = false, guiName = "Skip to the launch window")] public void ToWindow() { LaunchWindow.Skip(); }
        [KSPEvent(guiActive = false, guiName = "Skip the wait")] public void AutoSkip() { Docking.Skip(); }
        [KSPEvent(guiActive = false, guiName = "Stop docking")] public void AutoStop() { Docking.Stop(); }
        [KSPAction("Stop sending fuel")] public void StopAction(KSPActionParam p) { if (sending) Finish("stopped by hand"); }

        void Finish(string why)
        {
            sending = false; flowing = false; Release();
            if (vessel.packed && TimeWarp.CurrentRateIndex > 0) TimeWarp.SetRate(0, false);
            status = "Done: " + moved.ToString("0.0") + " t moved, " + why;
            Log("end: " + why + "; moved " + moved.ToString("0.00") + " t, turned to gas " + spent.ToString("0.00") + " t, " + (clock / 60).ToString("0.0") + " min, of that " + (warped / 60).ToString("0.0") + " in fast warp"
                + (leftOut > 0 ? "; push there left out of the orbit: " + leftOut.ToString("0.00") + " m/s" : ""));
            ScreenMessages.PostScreenMessage("Refueling: " + why + ". " + moved.ToString("0.0") + " t moved.", 6f);
        }

        // ---- the light push
        void Hold()
        {
            if (saved && flown == vessel) return; Release(); flown = vessel; saved = true;
            rcsWas = vessel.ActionGroups[KSPActionGroup.RCS]; sasWas = vessel.ActionGroups[KSPActionGroup.SAS];
            vessel.ActionGroups.SetGroup(KSPActionGroup.RCS, true); vessel.ActionGroups.SetGroup(KSPActionGroup.SAS, true); vessel.OnFlyByWire += Fly;
        }
        void Release()
        {
            if (!saved) return; saved = false; if (flown != null) { flown.OnFlyByWire -= Fly; flown.ActionGroups.SetGroup(KSPActionGroup.RCS, rcsWas); flown.ActionGroups.SetGroup(KSPActionGroup.SAS, sasWas); }
            foreach (var k in limits) if (k.Key != null) k.Key.thrustPercentage = k.Value;
            limits.Clear(); flown = null;
        }
        // KSP ignores small stick inputs, so ask for full push and turn the thrusters down instead.
        void Fly(FlightCtrlState c)
        {
            Vector3 l = Quaternion.Inverse(vessel.ReferenceTransform.rotation) * part.partTransform.up; c.X = -l.x; c.Z = -l.y; c.Y = -l.z;
        }
        static Vector3 Blow(ModuleRCS r, int i) { Transform t = r.thrusterTransforms[i]; return r.useZaxis ? t.forward : t.up; }
        // Sets each thruster's limiter; returns the push actually happening, in g
        double Push()
        {
            Vector3 up = part.partTransform.up, ex = part.partTransform.right, ey = part.partTransform.forward, com = vessel.CurrentCoM; double force = 0;
            var rs = new List<ModuleRCS>(); var cap = new List<double>(); var x = new List<double>(); var y = new List<double>();
            var all = new List<double>();
            foreach (Part p in vessel.parts) foreach (ModuleRCS r in p.FindModulesImplementing<ModuleRCS>())
            {
                double c = 0, flat = 0;
                for (int i = 0; i < r.thrusterTransforms.Count; i++)
                {
                    if (!r.thrusterTransforms[i].gameObject.activeInHierarchy) continue; float d = -Vector3.Dot(Blow(r, i), up); if (d > 0) { c += d * d * r.thrusterPower; flat += d * r.thrusterPower; }
                    if (r.thrustForces != null && i < r.thrustForces.Length) force += r.thrustForces[i] * d;
                }
                if (!r.rcsEnabled || c < 0.01) continue; Vector3 at = p.partTransform.position - com; rs.Add(r); cap.Add(c); all.Add(flat); x.Add(Vector3.Dot(at, ex)); y.Add(Vector3.Dot(at, ey));
            }
            double[] f = Physics.Share(x.ToArray(), y.ToArray(), push * 1e-3 * Physics.G0 * vessel.totalMass);
            jets.Clear();
            for (int i = 0; i < rs.Count; i++)
            {
                if (!limits.ContainsKey(rs[i])) limits[rs[i]] = rs[i].thrustPercentage;
                rs[i].thrustPercentage = Mathf.Clamp((float)(100 * f[i] / cap[i]), 0f, 100f);
                double open = rs[i].thrustPercentage / 100;
                jets.Add(new Jet { rcs = rs[i], along = open * cap[i], total = open * all[i] });
            }
            return Math.Max(0, force / vessel.totalMass / Physics.G0);
        }

        // ---- every physics step
        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded) return;
            if (!sending) { if (saved) Release(); return; }
            double dt = TimeWarp.fixedDeltaTime; ModuleRefuelPort o = Partner();
            if (o == null) { if (vessel.packed || Time.timeSinceLevelLoad < 5f) return; Finish("the ships came apart"); return; }     // KSP needs a moment to find the other port after loading
            if (!Ship.InSpace(vessel)) { Finish("the ships aren't in space"); return; }
            clock += dt; List<Part> from = Ship.Tanks(Ship.Side(part), false), to = Ship.Tanks(Ship.Side(o.part), true);
            double have = Ship.Tonnes(from, false) - keep, room = Ship.Tonnes(to, true);
            if (have <= 0.01) { Finish("down to the fuel kept back"); return; }
            if (room <= 0.01) { Finish("the other ship is full"); return; }
            double g = 0, flow = Math.Min(maxFlow, o.maxFlow) * Physics.UnitsToTonnes;                         // t/s
            if (real)
            {
                Hold(); double measured = Push();
                // fast warp: the same push, worked out instead of measured
                if (vessel.packed) { RailsPush.Limit(); now = RailsPush.Step(vessel, jets, dt); warped += dt; leftOut += now * Physics.G0 * dt; }
                else now = now * 0.9 + measured * 0.1;
                g = now;
                bool ok = g >= Physics.Floor * 0.95; settled = ok ? Math.Min(1, settled + dt / Physics.SettleTime(g)) : Math.Max(0, settled - dt / 60);
                if (settled >= 1 && !flowing) { flowing = true; Log("settled after " + (clock / 60).ToString("0.0") + " min at " + (g * 1000).ToString("0.000") + " milli-g; flow starts"); }
                if (flowing && settled < 0.5) { flowing = false; Log("push lost, flow paused"); }
                if (!flowing) { Say("Settling " + (settled * 100).ToString("0") + "%, " + (ok ? Time3((1 - settled) * Physics.SettleTime(g)) + " left" : "push too weak: check RCS fuel"), o); return; }
                double f = 0, ox = 0; foreach (Part p in from) if (p.Resources["LiquidFuel"].amount > 1) { f = p.Resources["LiquidFuel"].amount; ox = p.Resources["Oxidizer"].amount; break; }
                flow = Math.Min(flow, Math.Max(0.002, Physics.SafeFlow(f * Physics.UnitsToTonnes, ox * Physics.UnitsToTonnes, Math.Max(g, Physics.Floor))));
            }
            else { if (saved) Release(); flow *= 20; }
            double t = Math.Min(flow * dt, Math.Min(have / (1 + Physics.GasLoss), room)), went = 0; double[] share = { Physics.FuelShare, 1 - Physics.FuelShare }; string[] res = { "LiquidFuel", "Oxidizer" };
            for (int i = 0; i < 2; i++)
            {   // never take more than fits, so nothing disappears
                double u = Math.Min(t * share[i] / Physics.UnitsToTonnes, Math.Min(Ship.Sum(to, res[i], true), Ship.Sum(from, res[i], false) / (1 + Physics.GasLoss)));
                if (u <= 0) continue; u = Ship.Give(to, res[i], Ship.Take(from, res[i], u)); double gas = Ship.Take(from, res[i], u * Physics.GasLoss); went += u * Physics.UnitsToTonnes; spent += gas * Physics.UnitsToTonnes;
            }
            if (went <= 1e-9) { Finish("one of the two liquids is full or empty"); return; }
            moved += went; double rest = Math.Min(have, room);
            if (Math.Floor(moved / 25) > shown) { shown = Math.Floor(moved / 25); Log(moved.ToString("0.0") + " t moved, " + (flow * 1000).ToString("0") + " kg/s, push " + (g * 1000).ToString("0.000") + " milli-g"); }
            Say(moved.ToString("0.0") + " t moved, " + Time3(rest / flow) + " left", o);
        }
        void Say(string s, ModuleRefuelPort o) { status = s; o.status = "Receiving. " + s; }
        static string Time3(double s) { return s > 90 ? (s / 60).ToString("0") + " min" : s.ToString("0") + " s"; }

        // ---- the menu and the docking helper
        public void Update()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded || node == null) return;
            ModuleRefuelPort o = Partner(); Events["Send"].guiActive = o != null && !sending && !o.sending; Events["Stop"].guiActive = sending; bool here = vessel == FlightGlobals.ActiveVessel; Events["AutoDock"].guiActive = here && o == null && !Docking.On && node.state == "Ready" && Docking.Offer() != null; Events["AutoStop"].guiActive = here && Docking.On; Events["AutoSkip"].guiActive = here && Docking.Waiting; string lw = here ? LaunchWindow.Offer() : null; bool has = !string.IsNullOrEmpty(lw); Fields["window"].guiActive = has; Events["ToWindow"].guiActive = has && LaunchWindow.Launch > Planetarium.GetUniversalTime() + 60; if (has) window = lw; gap = angles = "";
            if (o != null) { if (!sending && !o.sending && (status == "Not docked" || status == "")) { status = "Docked, ready"; Log("docked: " + part.name + " to " + o.part.name); } }
            else if (!sending) { status = "Not docked"; Aim(); }
            Fields["gap"].guiActive = gap != ""; Fields["angles"].guiActive = angles != "";
        }
        // Nearest port that fits, within 200 m
        public ModuleDockingNode Nearest()
        {
            ModuleDockingNode best = null; float d = 200f;
            foreach (Vessel v in FlightGlobals.VesselsLoaded) if (v != vessel) foreach (PartModule m in v.dockingPorts)
            {
                var n = m as ModuleDockingNode; if (n == null || n.nodeType != node.nodeType || n.genderFemale == node.genderFemale || n.nodeTransform == null) continue;
                float e = Vector3.Distance(n.nodeTransform.position, node.nodeTransform.position); if (e < d) { d = e; best = n; }
            }
            return best;
        }
        void Aim()
        {
            if (vessel.packed || node.nodeTransform == null || part.rb == null) return; ModuleDockingNode n = Nearest(); if (n == null || n.part.rb == null) return;
            Transform a = node.nodeTransform, b = n.nodeTransform; Vector3 r = a.position - b.position; float along = Vector3.Dot(r, b.forward); float side = (r - along * b.forward).magnitude;
            float close = -Vector3.Dot(part.rb.velocity - n.part.rb.velocity, r.normalized);
            gap = along.ToString("0.0") + " m out, " + side.ToString("0.0") + " m aside, " + close.ToString("0.00") + " m/s";
            angles = "tilt " + Vector3.Angle(a.forward, -b.forward).ToString("0") + ", noses " + Vector3.Angle(a.up, b.up).ToString("0") + " deg apart";
        }
        public void OnDestroy() { Release(); }
    }

    // Probe rods that slide out when a matching port is near or docked. For looks: the fuel plate does the docking.
    // Starship's crew cabin has windows where cargo and tanker sections have the upper sockets, so the upper rods stay in beside it.
    public class ModuleRefuelProbe : PartModule
    {
        [KSPField] public string slideName = "probes"; [KSPField] public float travel = 1.4f; [KSPField] public float azimuth = 180f;
        [KSPField(isPersistant = true)] public float reach; Transform rod;
        Vector3 rest, dir; float check; bool wanted;
        bool Meets(Part other)
        {
            if (part.FindModuleImplementing<ModuleRefuelPort>() != null) return true;
            return !Ship.Side(other).Exists(p => p.partInfo.name.EndsWith("shipCabin", StringComparison.Ordinal));
        }
        public override void OnStart(StartState s) { rod = part.FindModelTransform(slideName); if (rod == null) { Debug.LogError("[StarshipRefuel] no " + slideName + " on " + part.name); return; } rest = rod.localPosition; dir = rod.localRotation * Vector3.up; rod.localPosition = rest + dir * travel * reach; }
        public void Update()
        {
            if (rod == null || !HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded) return;
            if (Time.time > check)
            {
                check = Time.time + 1f; wanted = false; Vector3 side = rod.TransformDirection(Vector3.up);
                if (Ship.InSpace(vessel)) foreach (Part p in Ship.Side(part))
                {
                    var m = p.FindModuleImplementing<ModuleRefuelPort>(); var n = p.FindModuleImplementing<ModuleDockingNode>(); if (m == null || n == null || n.genderFemale || n.nodeTransform == null || Vector3.Dot(n.nodeTransform.forward, side) < 0.9f) continue;
                    ModuleRefuelPort o = m.Partner(); Part mate = o != null ? o.part : null;
                    if (mate == null) { var q = m.Nearest(); if (q != null && Vector3.Distance(q.nodeTransform.position, n.nodeTransform.position) < 60f) mate = q.part; }
                    if (mate != null && Meets(mate)) wanted = true;
                }
            }
            float to = wanted ? 1f : 0f; if (reach == to) return; reach = Mathf.MoveTowards(reach, to, Time.deltaTime / 6f); rod.localPosition = rest + dir * travel * reach;
        }
    }

    // Cold propellant slowly boils away in sunlight. Also counts the time a ship was away from the player.
    public class ModuleBoilOff : PartModule
    {
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Boil-off rate", guiUnits = " t/day", guiFormat = "0.00")] public float perDay = 0.62f;
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Boil-off"), UI_Toggle(enabledText = "On", disabledText = "Off")] public bool on = true;
        [KSPField(isPersistant = true)] public double last = -1; [KSPField(isPersistant = true, guiActive = true, guiName = "Boiled away", guiUnits = " t", guiFormat = "0.00")] public double lost;
        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded) return; double ut = Planetarium.GetUniversalTime();
            if (last < 0 || !on || !Ship.InSpace(vessel)) { last = ut; return; }
            double dt = ut - last; if (dt < 1) return; last = ut; var t = Ship.Tanks(Ship.Side(part), false); double u = perDay * dt / 86400 / Physics.UnitsToTonnes;
            double d = (Ship.Take(t, "LiquidFuel", u * Physics.FuelShare) + Ship.Take(t, "Oxidizer", u * (1 - Physics.FuelShare))) * Physics.UnitsToTonnes; lost += d;
            if (dt > 3600) Debug.Log("[StarshipRefuel] " + d.ToString("0.00") + " t boiled away in " + (dt / 86400).ToString("0.0") + " days");
        }
    }
}
