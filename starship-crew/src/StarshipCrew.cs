// StarshipCrew: the crew port that slides out to dock and pulls in out of the way. Our own code, plain KSP 1.12.
// Works like the tanker's probe rods, which slide out when a matching port is near. Lines in KSP.log start with [StarshipCrew].
using System; using UnityEngine;
namespace StarshipCrew
{
    public class ModuleCrewTunnel : PartModule
    {
        [KSPField] public string slideName = "tunnel";
        [KSPField] public float travel = 1f, time = 8f, near = 150f;
        [KSPField(isPersistant = true)] public float reach;
        [KSPField(isPersistant = true)] public bool wanted;
        [KSPField(isPersistant = true, guiActive = true, guiName = "Crew port slides"), UI_Toggle(enabledText = "By itself", disabledText = "By hand")]
        public bool auto = true;
        [KSPField(guiActive = true, guiName = "Crew port")] public string state = "";
        Transform tube; Vector3 rest, dir; ModuleDockingNode node; float catches, pulls, check;

        public override void OnStart(StartState s)
        {
            tube = part.FindModelTransform(slideName); node = part.FindModuleImplementing<ModuleDockingNode>();
            if (tube == null || node == null) { Debug.LogError("[StarshipCrew] no " + slideName + " or docking node on " + part.name); tube = null; return; }
            rest = tube.localPosition; dir = tube.localRotation * Vector3.up; catches = node.captureRange; pulls = node.acquireRange; Pose();
        }
        bool Docked { get { return node.otherNode != null && node.otherNode.vessel == vessel && node.state.StartsWith("Docked", StringComparison.Ordinal); } }
        // The docking point is where the ring ends up when it is out. Until it is there, the port must not catch anything.
        void Pose()
        {
            tube.localPosition = rest + dir * travel * reach; bool ready = reach >= 1f;
            node.captureRange = ready ? catches : 0; node.acquireRange = ready ? pulls : 0;
            state = ready ? "Out" : reach <= 0 ? "In" : wanted ? "Sliding out" : "Pulling in";
            Events["Slide"].guiName = wanted ? "Pull the crew port in" : "Slide the crew port out";
        }
        [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Slide the crew port out")]
        public void Slide()
        {
            if (tube == null) return;
            if (HighLogic.LoadedSceneIsFlight && Docked) { ScreenMessages.PostScreenMessage("Undock first: a ship is on the crew port.", 5f); return; }
            if (!wanted && HighLogic.LoadedSceneIsFlight && InAir) { ScreenMessages.PostScreenMessage("The crew port stays in until the ship is out of the air.", 5f); return; }
            if (HighLogic.LoadedSceneIsFlight) auto = false;
            Want(!wanted, "by hand");
        }
        [KSPAction("Slide the crew port in or out")] public void SlideAction(KSPActionParam p) { Slide(); }
        bool InAir { get { return vessel.dynamicPressurekPa > .1; } }
        void Want(bool to, string why)
        {
            if (wanted == to) return; wanted = to; Pose();
            Debug.Log("[StarshipCrew] crew port " + (to ? "slides out, " : "pulls in, ") + why);
        }
        // A free port of the same kind on another ship, close enough to be coming here
        bool Company()
        {
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                if (v == vessel) continue;
                foreach (PartModule m in v.dockingPorts)
                {
                    var n = m as ModuleDockingNode; if (n == null || n.nodeType != node.nodeType || n.gendered || n.nodeTransform == null) continue;
                    if (!n.state.StartsWith("Docked", StringComparison.Ordinal) && (n.nodeTransform.position - node.nodeTransform.position).magnitude < near) return true;
                }
            }
            return false;
        }
        void Decide()
        {
            if (Docked) { Want(true, "docked"); return; }
            if (InAir) { Want(false, "in the air"); return; }
            if (auto) { bool c = Company(); Want(c, c ? "a ship is near" : "no ship near"); }
        }
        public void Update()
        {
            if (tube == null) return;
            if (HighLogic.LoadedSceneIsFlight)
            {
                if (vessel == null || !vessel.loaded) return;
                if (Time.time > check || Time.time < check - 2f) { check = Time.time + 1f; Decide(); }
                Events["Slide"].guiActive = !Docked;
            }
            float to = wanted ? 1f : 0f; if (reach == to) return;
            reach = Mathf.MoveTowards(reach, to, Time.deltaTime / time); Pose();
        }
        public override string GetInfo() { return "Slides out " + travel.ToString("0.0") + " m when a ship with a matching port is within " + near.ToString("0") + " m, and pulls in when it has gone."; }
    }
}
