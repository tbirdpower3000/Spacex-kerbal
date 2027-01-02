// StarshipAutopilot, the KSP side: Super Heavy flies itself back and is caught by the Starbase tower. Unofficial, fan-made, needs
// no other mods. Core.cs decides where to point and how hard to burn. This file holds the tower, the grid fins and what a craft
// does in the arms; BoosterReturn.cs, BoosterFlight.cs and BoosterAway.cs are Super Heavy, ShipCatch.cs is Starship in the arms.
// KSP only simulates craft near the one you're watching, so beyond 55 km the rest of the flight is calculated with the same
// guidance and the booster is put on the tower when it would have arrived.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Globalization;
using UnityEngine;
using KSP.UI.Screens;
namespace StarshipAutopilot
{
    static class U
    {
        public static void Log(string s)
        {
            Debug.Log("[StarshipAutopilot] " + s);
        }
        public static V3 V(Vector3d a)
        {
            return new V3(a.x, a.y, a.z);
        }
        public static Vector3 F(V3 a)
        {
            return new Vector3((float)a.x, (float)a.y, (float)a.z);
        }
        public static readonly CultureInfo C = CultureInfo.InvariantCulture;
        public static string N(double d)
        {
            return d.ToString("R", C);
        }
        public const string Ship = "StarshipV3.shipEngine", Cluster = "StarshipV3.boostCluster",
                            RideSave = "Starship before booster ride";
        /// A V4 part goes by its V3 name: the same job, so the same handling.
        public static string Plain(string part)
        {
            return part.Replace("StarshipV4.", "StarshipV3.");
        }
        /// Engine sections that ride on the booster: Starship, the Moon lander, the depot, of any version.
        public static bool Rider(string part)
        {
            return Plain(part) == Ship || part.StartsWith("Starship") && (part.Contains(".lander") || part.Contains(".depot")) &&
                                              part.Contains("Engine");
        }
        public static World Planet(CelestialBody b)
        { // the air is tabulated once, so the guidance can also run on another thread
            double top = b.atmosphere ? b.atmosphereDepth : 0;
            const int n = 2000;
            var t = new Air[n + 2];
            for (int i = 0; i < n + 2; i++)
            {
                double h = top * i / n, p = b.GetPressure(h), T = b.GetTemperature(h), d = b.GetDensity(p, T);
                t[i] = new Air { p = p, rho = d, sound = Math.Max(150, d > 0 ? b.GetSpeedOfSound(p, d) : 300) };
            }
            return new World { mu = b.gravParameter, radius = b.Radius, top = top, spin = V(b.angularVelocity), flat = StarshipHelm.Shape.Of(b),
                               air = h =>
                               {
                                   double x = Math.Max(0, Math.Min(n, h / Math.Max(1, top) * n));
                                   int i = (int)x;
                                   double k = x - i;
                                   Air a = t[i], c = t[i + 1];
                                   return new Air { p = a.p + (c.p - a.p) * k, rho = a.rho + (c.rho - a.rho) * k,
                                                    sound = a.sound + (c.sound - a.sound) * k };
                               } };
        }
    }
    /// The towers built by StarbaseJSC, if there are any: where they are, and their two arms. Super Heavy always goes back to the
    /// first, where it launched; Starship takes whichever is free.
    class Tower
    {
        public Transform root, east, west;
        public const float Rail = 96.9f, Parked = 17f, Shut = -2f, Rate = 3.8f;
        float open = Parked;
        public string Name
        {
            get {
                return root.name == "Starbase" ? "the tower" : "the second tower";
            }
        }
        static readonly List<Tower> all = new List<Tower>();
        static float look = -99;
        static CelestialBody on;
        public static List<Tower> All(CelestialBody b)
        {
            if (b == null || b.pqsController == null)
                return new List<Tower>();
            bool gone = all.RemoveAll(t => t.root == null) > 0;
            if (on == b && !gone && all.Count > 0 && Time.realtimeSinceStartup < look + (all.Count < 2 ? 5 : 60))
                return all;
            on = b;
            look = Time.realtimeSinceStartup;
            foreach (Transform t in b.pqsController.transform)
                if ((t.name == "Starbase" || t.name == "Starbase2") && !all.Any(o => o.root == t))
                    all.Add(new Tower { root = t, east = t.Find("starbase_arm_e"), west = t.Find("starbase_arm_w") });
            all.RemoveAll(t => t.root.parent != b.pqsController.transform);
            all.Sort((x, y) => string.CompareOrdinal(x.root.name, y.root.name));
            return all;
        }
        public static Tower Find(CelestialBody b)
        {
            return All(b).FirstOrDefault(t => t.root.name == "Starbase");
        }
        /// Whatever stands on this tower's mount or hangs in its arms, or is on its way there. Bits of wreckage don't count.
        public bool Free(Vessel me)
        {
            foreach (var o in FlightGlobals.Vessels)
            {
                if (o == me || o == null)
                    continue;
                if (Size(o) < 4)
                    continue;
                Vector3 d = root.InverseTransformPoint(o.GetWorldPos3D());
                if (new Vector2(d.x, d.z).magnitude < 40 && d.y > -20 && d.y < 260)
                    return false;
                if (o.loaded && root.name == "Starbase")
                {
                    var m = o.FindPartModuleImplementing<ModuleBoosterReturn>();
                    if (m != null && m.flying && m.OnTower)
                        return false;
                }
            }
            return root.name != "Starbase" || !Records.Coming;
        }
        static int Size(Vessel o)
        {
            return o.loaded ? o.parts.Count : o.protoVessel != null ? o.protoVessel.protoPartSnapshots.Count : 0;
        }
        float eastY = float.NaN, westY;
        public void Sag(float d)
        {
            if (east == null || west == null)
                return;
            if (float.IsNaN(eastY))
            {
                eastY = east.localPosition.y;
                westY = west.localPosition.y;
            }
            var a = east.localPosition;
            a.y = eastY + d;
            east.localPosition = a;
            a = west.localPosition;
            a.y = westY + d;
            west.localPosition = a;
        } // the arms dip while they take the weight
        public Vector3 Catch
        {
            get {
                return root.TransformPoint(0, Rail, 0);
            }
        }
        public float claimed = -9; // when a ship last used the arms; otherwise they park open
        public bool Closed
        {
            get {
                return open <= Shut + .1f;
            }
        }
        public void Move(bool close, float dt)
        {
            open = Mathf.MoveTowards(open, close ? Shut : Parked, Rate * dt);
            if (east)
                east.localRotation = Quaternion.Euler(0, -open, 0);
            if (west)
                west.localRotation = Quaternion.Euler(0, open, 0);
        }
        public void Ignore(Vessel v)
        {
            var mine = root.GetComponentsInChildren<Collider>(true)
                           .Where(c =>
                                  {
                                      var t = c.transform;
                                      while (t != null && t != root)
                                      {
                                          if (t.name.StartsWith("starbase_arm"))
                                              return true;
                                          t = t.parent;
                                      }
                                      return false;
                                  })
                           .ToArray();
            foreach (var p in v.parts)
                foreach (var c in p.GetComponentsInChildren<Collider>())
                    foreach (var a in mine)
                        if (c != null && !c.isTrigger && c.enabled && a.enabled && a.gameObject.activeInHierarchy)
                            Physics.IgnoreCollision(a, c, true);
        }
    }
    /// Steers with a grid fin while the booster falls tail first.
    /// The fins stay out for the whole flight, like the real ones (the project owner's choice). They can be folded flat against
    /// the hull by hand; the autopilot opens them again for the way back.
    public class ModuleGridFin : PartModule, ITorqueProvider, IMultipleDragCube
    {
        [KSPField]
        public float hinge = .4f; // hinge line, metres out from this part's origin
        [KSPField]
        public float swing = 22.5f; // degrees a second
        [KSPField(isPersistant = true)]
        public bool open = true;
        float fold = -1;
        Vector3 seat, com; // fold: 0 = out, 90 = flat against the hull
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Grid fins")]
        public string mode = "";
        [KSPEvent(guiActive = true, guiActiveEditor = true, guiName = "Open or fold the grid fins")]
        public void Toggle()
        {
            bool to = !open;
            if (vessel != null)
                All(vessel, to);
            else if (EditorLogic.fetch != null && EditorLogic.fetch.ship != null)
                foreach (var p in EditorLogic.fetch.ship.parts)
                    foreach (var f in p.FindModulesImplementing<ModuleGridFin>())
                        f.open = to;
            open = to;
        }
        [KSPAction("Open or fold grid fins")]
        public void ToggleAction(KSPActionParam p)
        {
            open = !open;
        }
        [KSPAction("Open grid fins")]
        public void OpenAction(KSPActionParam p)
        {
            open = true;
        }
        [KSPAction("Fold grid fins")]
        public void FoldAction(KSPActionParam p)
        {
            open = false;
        }
        public static void All(Vessel v, bool to)
        {
            foreach (var f in v.FindPartModulesImplementing<ModuleGridFin>())
                f.open = to;
        }
        bool Find()
        {
            if (mesh != null)
                return true;
            mesh = part.FindModelTransform("model");
            if (mesh == null)
                return false;
            rest = mesh.localRotation;
            seat = mesh.localPosition;
            com = part.CoMOffset;
            return true;
        }
        void Pose()
        {
            if (!Find())
                return;
            Vector3 pin = new Vector3(hinge, 0, 0);
            Quaternion q = Quaternion.AngleAxis(fold, Vector3.forward);
            mesh.localPosition = pin + q * (seat - pin);
            mesh.localRotation = q * rest * Quaternion.AngleAxis(angle, Vector3.right);
            mode = fold < .1f ? "Open" : fold > 89.9f ? "Folded" : "Moving";
        }
        void Shape()
        {
            float k = Mathf.Cos(fold * Mathf.Deg2Rad);
            part.DragCubes.SetCubeWeight("Open", k);
            part.DragCubes.SetCubeWeight("Folded", 1 - k);
            Vector3 pin = new Vector3(hinge, 0, 0);
            part.CoMOffset = part.CoPOffset = part.CoLOffset = pin + Quaternion.AngleAxis(fold, Vector3.forward) * (com - pin);
        }
        bool Swing(float dt)
        {
            float to = open ? 0 : 90;
            if (fold < 0)
                fold = to;
            else if (fold == to)
                return false;
            else
                fold = Mathf.MoveTowards(fold, to, swing * dt);
            Shape();
            return true;
        }
        public string[] GetDragCubeNames()
        {
            return new[] { "Open", "Folded" };
        }
        public void AssumeDragCubePosition(string name)
        {
            float was = fold;
            fold = name == "Folded" ? 90 : 0;
            Pose();
            fold = was;
        }
        public bool UsesProceduralDragCubes()
        {
            return false;
        }
        public bool IsMultipleCubesActive
        {
            get {
                return true;
            }
        }
        public void Update()
        {
            if (HighLogic.LoadedSceneIsEditor && Find())
            {
                Swing(Time.deltaTime);
                Pose();
            }
        }
        [KSPField]
        public float force = 11.6f; // kN of side force for each kPa of airflow at full deflection. Our estimate
        [KSPField]
        public float maxAngle = 22f;
        [KSPField(guiActive = true, guiName = "Grid fin", guiFormat = "0", guiUnits = " deg")]
        public float angle;
        float u;
        Transform mesh;
        Quaternion rest;
        ModuleBoosterReturn brain;
        int seen = -1;
        public override void OnStart(StartState s)
        {
            if (Find())
            {
                Swing(0);
                Pose();
            }
        }
        bool Working
        {
            get {
                if (vessel == null || fold > .1f)
                    return false;
                if (seen != vessel.parts.Count)
                {
                    seen = vessel.parts.Count;
                    brain = vessel.FindPartModuleImplementing<ModuleBoosterReturn>();
                }
                return brain != null && brain.Alone && !brain.caught &&
                       Vector3.Dot(vessel.srf_velocity.normalized, part.partTransform.up) < -.5f;
            }
        }
        Vector3 Push
        {
            get {
                return Vector3.Cross(part.partTransform.up, part.partTransform.right);
            }
        } // sideways to the fin; its shaft is the part's own x axis
        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || vessel.packed)
                return;
            float want = 0;
            Swing(TimeWarp.fixedDeltaTime);
            if (Working && vessel.dynamicPressurekPa > .05)
            {
                Transform r = vessel.ReferenceTransform;
                var c = vessel.ctrlState;
                Vector3 turn = -(r.right * c.pitch + r.up * c.roll + r.forward * c.yaw),
                        arm = part.partTransform.position - vessel.CoM, up = part.partTransform.up,
                        along = up * Vector3.Dot(arm, up);
                want = Mathf.Clamp(Vector3.Dot(Vector3.Cross(along, Push).normalized, turn) +
                                       Vector3.Dot(Vector3.Cross(arm - along, Push).normalized, turn),
                                   -1, 1);
            }
            u = Mathf.MoveTowards(u, want, 5 * TimeWarp.fixedDeltaTime);
            angle = u * maxAngle;
            Pose();
            if (Mathf.Abs(u) > .001f && Working)
                part.AddForceAtPosition(Push * (u * force * (float)vessel.dynamicPressurekPa), part.partTransform.position);
        }
        public void GetPotentialTorque(out Vector3 pos, out Vector3 neg)
        {
            pos = neg = Vector3.zero;
            if (vessel == null || vessel.ReferenceTransform == null || !Working)
                return;
            Vector3 t = vessel.ReferenceTransform.InverseTransformDirection(
                Vector3.Cross(part.partTransform.position - vessel.CoM, Push * (force * (float)vessel.dynamicPressurekPa)));
            pos = neg = new Vector3(Mathf.Abs(t.x), Mathf.Abs(t.y), Mathf.Abs(t.z));
        }
        public override string GetInfo()
        {
            return "Stays open like the real one, and can be folded by hand. Steers Super Heavy while it falls tail first.";
        }
    }
    /// Hanging in a tower's arms: the same for both ships.
    public class ModuleTowerHeld : PartModule
    {
        [KSPField]
        public float pinHeight = 1.8f; // where the arms take hold, metres above this part's origin
        [KSPField(isPersistant = true)]
        public bool caught;
        internal Tower tower;
        GameObject anchor;
        Joint hold;
        Damper soft;
        Vector3 restP;
        Quaternion restR;
        protected string who = "booster";
        public virtual bool OnTower
        {
            get {
                return caught;
            }
        }
        protected virtual Quaternion Facing
        {
            get {
                return Quaternion.LookRotation(tower.root.forward, tower.root.up);
            }
        }
        internal virtual Tower Whose()
        {
            return Tower.Find(vessel.mainBody);
        }
        protected void Pose(out Vector3 p, out Quaternion r)
        {
            r = Facing;
            p = tower.Catch - tower.root.up * pinHeight;
        }
        protected void LetGo()
        {
            if (hold)
                Destroy(hold);
            if (anchor)
                Destroy(anchor);
        }
        protected void Stay()
        {
            part.PermanentGroundContact = true;
            if (vessel != null)
            {
                vessel.Landed = true;
                vessel.skipGroundPositioning = true;
                if (vessel.mainBody.pqsController != null)
                {
                    vessel.PQSminLevel = vessel.mainBody.pqsController.minLevel;
                    vessel.PQSmaxLevel = vessel.mainBody.pqsController.maxLevel;
                }
            }
        }
        protected void Grab(bool snap)
        {
            tower = Whose();
            if (tower == null)
                return;
            if (hold)
                Destroy(hold);
            if (anchor)
                Destroy(anchor);
            tower.Ignore(vessel);
            Vector3 p;
            Quaternion r;
            Pose(out p, out r);
            if (snap)
            {
                vessel.SetRotation(r, true);
                vessel.SetPosition(p, true);
                vessel.SetWorldVelocity(Vector3d.zero);
            }
            Transform root = tower.root, me = part.partTransform;
            anchor = new GameObject("StarshipCatch");
            anchor.transform.SetParent(root, true);
            anchor.transform.position = me.position;
            anchor.transform.rotation = me.rotation;
            var rb = anchor.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            var j = part.gameObject.AddComponent<FixedJoint>();
            j.connectedBody = rb;
            j.breakForce = float.PositiveInfinity;
            j.breakTorque = float.PositiveInfinity;
            hold = j;
            soft = null;
            if (snap)
                return;
            // the arms take over with the movement the booster has now, then bring it to rest
            Vector3 spin = part.rb.angularVelocity,
                    move = (Vector3)vessel.srf_velocity + Vector3.Cross(spin, me.position - (Vector3)vessel.CoMD);
            float ang;
            Vector3 ax;
            Quaternion dq =
                Quaternion.Inverse(root.rotation) * me.rotation * Quaternion.Inverse(Quaternion.Inverse(root.rotation) * r);
            dq.ToAngleAxis(out ang, out ax);
            if (ang > 180)
                ang -= 360;
            if (Mathf.Abs(ang) < .001f || float.IsInfinity(ax.x))
            {
                ang = 0;
                ax = Vector3.up;
            }
            restP = root.InverseTransformPoint(p);
            restR = Quaternion.Inverse(root.rotation) * r;
            soft = new Damper { p = U.V((Vector3d)(root.InverseTransformPoint(me.position) - restP)),
                                v = U.V((Vector3d)root.InverseTransformDirection(move)),
                                lean = U.V((Vector3d)(ax * ang * Mathf.Deg2Rad)),
                                spin = U.V((Vector3d)root.InverseTransformDirection(spin)) };
            U.Log("the arms took the " + who + " at " + move.magnitude.ToString("F1") + " m/s, " + soft.p.Mag.ToString("F1") +
                  " m from the resting place, turned " + ang.ToString("F1") + " deg");
        }
        protected void Settle()
        {
            if (!OnTower || vessel == null)
                return;
            if (tower == null)
                tower = Whose();
            if (tower == null)
                return;
            tower.claimed = Time.time;
            tower.Move(true, TimeWarp.fixedDeltaTime * (soft == null ? 100 : 1));
            if (soft == null || !anchor || vessel.packed)
                return;
            soft.Step(TimeWarp.fixedDeltaTime);
            Vector3 l = U.F(soft.lean);
            Quaternion q =
                Quaternion.AngleAxis(l.magnitude * Mathf.Rad2Deg, l.sqrMagnitude > 1e-12f ? l.normalized : Vector3.up) * restR;
            var rb = anchor.GetComponent<Rigidbody>();
            rb.MovePosition(tower.root.TransformPoint(restP + U.F(soft.p)));
            rb.MoveRotation(tower.root.rotation * q);
            tower.Sag(Mathf.Clamp((float)soft.p.y, -2, .4f));
            if (soft.Still)
            {
                U.Log(who + " at rest on the arms; they sank " + (-soft.sink).ToString("F1") + " m, hardest pull " +
                      soft.peak.ToString("F1") + " m/s2");
                soft = null;
                tower.Sag(0);
            }
        }
    }
}
