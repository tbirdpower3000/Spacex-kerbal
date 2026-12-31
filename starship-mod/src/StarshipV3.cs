// StarshipV3: moves Starship's four flaps. Our own code, plain KSP 1.12, no other mods needed.
// In a belly flop (air hitting the side of the ship) each flap folds or opens to change its drag, which is
// what turns the real ship. Going up the flaps stay open; falling tail first they fold away. Falling nose first they still steer,
// so the pilot can bring the belly round.
// Turning is worked out from where the flap sits and where the wind comes from, so it doesn't matter
// which part the ship is controlled from. KSP's own drag cubes do the physics: "Out" and "In" are blended.
using System;
using UnityEngine;

namespace StarshipV3
{
    public class ModuleStarshipFlap : PartModule, IMultipleDragCube, ITorqueProvider
    {
        [KSPField] public string hingeName = "hinge";
        [KSPField] public Vector3 outward = Vector3.forward;   // which way the open flap reaches, in the part's frame
        [KSPField] public float maxFold = 70f;                 // degrees
        [KSPField] public float speed = 45f;                   // degrees a second
        [KSPField] public float area = 10f;                    // open drag area, m2, for the autopilot's estimate

        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Flap steering"), UI_Toggle(enabledText = "Automatic", disabledText = "Off")]
        public bool steering = true;
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Fold when off", guiFormat = "0"), UI_FloatRange(minValue = 0f, maxValue = 70f, stepIncrement = 5f)]
        public float manualFold = 0f;
        [KSPField(guiActive = true, guiName = "Flap angle", guiFormat = "0", guiUnits = " deg")] public float fold = 0f;
        [KSPField(guiActive = true, guiName = "Flap mode")] public string mode = "";

        const float Side = 0.77f;                              // within 40 to 140 degrees of the airflow counts as a belly flop
        Transform hinge; Quaternion rest; float sign = -1f, cosMax; bool side;

        [KSPAction("Toggle flap steering")] public void ToggleSteering(KSPActionParam p) { steering = !steering; }

        bool Find()
        {
            if (hinge != null) return true;
            hinge = part.FindModelTransform(hingeName); if (hinge == null) return false;
            rest = hinge.localRotation; cosMax = Mathf.Cos(maxFold * Mathf.Deg2Rad); return true;
        }

        public override void OnStart(StartState state)
        {
            if (!Find()) { Debug.LogError("[StarshipV3] no hinge on " + part.name); return; }
            SetSign(); if (!steering) fold = manualFold; Apply();
        }

        // A direction as the flap would see it if it were open (for the heat shield).
        public Vector3 Unfold(Vector3 v) { return hinge == null ? v : Quaternion.Inverse(hinge.rotation * Quaternion.Inverse(hinge.parent.rotation * rest)) * v; }

        // Fold away from the heat shield. The hull section a flap sits on has its tiles on its own +X side.
        void SetSign()
        {
            Transform hull = part.parent != null ? part.parent.partTransform : part.partTransform;
            Vector3 opening = Vector3.Cross(hinge.up, part.partTransform.TransformDirection(outward));
            sign = Vector3.Dot(opening, hull.right) > 0f ? -1f : 1f;
        }

        void Apply()
        {
            if (hinge == null) return;
            hinge.localRotation = rest * Quaternion.AngleAxis(sign * fold, Vector3.up);
            float open = Mathf.Clamp01((Mathf.Cos(fold * Mathf.Deg2Rad) - cosMax) / (1f - cosMax));
            part.DragCubes.SetCubeWeight("Out", open); part.DragCubes.SetCubeWeight("In", 1f - open);
        }

        public void FixedUpdate()
        {
            if (hinge == null) return;
            if (HighLogic.LoadedSceneIsEditor) { SetSign(); fold = steering ? 0f : manualFold; Apply(); return; }
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded || vessel.packed) return;
            float want = Target(); Record(); if (Mathf.Abs(want - fold) < .01f) return;
            fold = Mathf.MoveTowards(fold, want, speed * TimeWarp.fixedDeltaTime); Apply();
        }

        // Flight recorder: one line in KSP.log every 2 seconds while there is air, and at every change of mode.
        float nextLine; string lastMode = "";
        void Record()
        {
            if (mode == lastMode && (Time.fixedTime < nextLine || mode == "Waiting for air")) return;
            var all = vessel.FindPartModulesImplementing<ModuleStarshipFlap>(); if (all.Count == 0 || all[0] != this) return;
            nextLine = Time.fixedTime + 2f; lastMode = mode;
            Vector3 v = ((Vector3)vessel.srf_velocity).normalized; Transform hull = part.parent != null ? part.parent.partTransform : part.partTransform;
            FlightCtrlState c = vessel.ctrlState; string folds = ""; Part hot = part;
            foreach (var p in vessel.parts) if (p.skinTemperature / p.skinMaxTemp > hot.skinTemperature / hot.skinMaxTemp) hot = p;
            foreach (var f in all) folds += " " + f.part.partInfo.name.Replace("StarshipV3.ship", "") + "=" + f.fold.ToString("0");
            Debug.Log(string.Format("[StarshipV3] {0}: alt {1:0} m, speed {2:0} m/s, falling {3:0} m/s, nose to motion {4:0} deg, heat shield to motion {5:0} deg, air {6:0.00} kPa, mass {7:0} t, throttle {8:0.00}, pitch {9:0.00} roll {10:0.00} yaw {11:0.00}, SAS {12}, folds{13}, hottest {14} skin {15:0} of {16:0} K inside {17:0} K, shock {18:0} K",
                mode, vessel.altitude, vessel.srfSpeed, -vessel.verticalSpeed, Vector3.Angle(part.partTransform.up, v), Vector3.Angle(hull.right, v), vessel.dynamicPressurekPa, vessel.totalMass, c.mainThrottle, c.pitch, c.roll, c.yaw, vessel.ActionGroups[KSPActionGroup.SAS] ? "on" : "off", folds,
                hot.partInfo.name.Replace("StarshipV3.", ""), hot.skinTemperature, hot.skinMaxTemp, hot.temperature, vessel.externalTemperature));
        }

        float Target()
        {
            side = false;
            if (!steering) { mode = "Off"; return manualFold; }
            if (vessel.LandedOrSplashed || vessel.dynamicPressurekPa < .005) { mode = "Waiting for air"; return fold; }
            Vector3 v = vessel.srf_velocity; float along = Vector3.Dot(v.normalized, part.partTransform.up);
            bool falling = vessel.verticalSpeed < -5;
            if (along > Side && !falling) { mode = "Climbing"; return 0f; }
            if (along < -Side) { mode = "Tail first"; return maxFold; }
            mode = "Belly flop"; side = true;
            // only the sideways part of the airflow pushes on the flaps; falling almost nose first, help the belly come round
            Vector3 across = v.normalized - part.partTransform.up * along;
            if (across.magnitude < .25f) across = (part.parent != null ? part.parent.partTransform : part.partTransform).right;
            float u = Mathf.Clamp(Command(-across.normalized), -1f, 1f);
            // drag goes with the cosine of the fold, so share the command out evenly in drag
            float open = Mathf.Lerp(cosMax, 1f, .5f + .5f * u); return Mathf.Acos(open) * Mathf.Rad2Deg;
        }

        // +1 = more drag on this flap helps the turn being asked for, -1 = less does
        float Command(Vector3 push)
        {
            Transform r = vessel.ReferenceTransform; FlightCtrlState c = vessel.ctrlState; Vector3 axis = part.partTransform.up;
            Vector3 turn = -(r.right * c.pitch + r.up * c.roll + r.forward * c.yaw);
            Vector3 arm = part.transform.TransformPoint(part.CoMOffset) - vessel.CoM, lengthwise = axis * Vector3.Dot(arm, axis), sideways = arm - lengthwise;
            return Vector3.Dot(Vector3.Cross(lengthwise, push).normalized, turn) + Vector3.Dot(Vector3.Cross(sideways, push).normalized, turn);
        }

        public void GetPotentialTorque(out Vector3 pos, out Vector3 neg)
        {
            pos = neg = Vector3.zero; if (!side || vessel == null || vessel.ReferenceTransform == null) return;
            Vector3 push = -((Vector3)vessel.srf_velocity).normalized * (area * (1f - cosMax) * .5f * .8f * (float)vessel.dynamicPressurekPa);
            Vector3 t = vessel.ReferenceTransform.InverseTransformDirection(Vector3.Cross(part.transform.TransformPoint(part.CoMOffset) - vessel.CoM, push));
            pos = neg = new Vector3(Mathf.Abs(t.x), Mathf.Abs(t.y), Mathf.Abs(t.z));
        }

        public string[] GetDragCubeNames() { return new[] { "Out", "In" }; }
        public void AssumeDragCubePosition(string name) { if (Find()) hinge.localRotation = rest * Quaternion.AngleAxis(sign * (name == "In" ? maxFold : 0f), Vector3.up); }
        public bool UsesProceduralDragCubes() { return false; }
        public bool IsMultipleCubesActive { get { return true; } }
        public override string GetInfo() { return "Folds up to " + maxFold + " degrees. Steers the ship while it falls belly first."; }
    }
}
