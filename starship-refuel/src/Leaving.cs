// The game's side of leaving another ship (Leave.cs holds the maths). After undocking, the flown ship backs away by itself; any flight key takes over.
// Other plugins, such as the autopilot's Fly home, ask here whether another ship is too close before they turn or burn.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace StarshipRefuel
{
    public static partial class Docking
    {
        /// True while the flown ship is backing away from another one.
        public static bool Leaving { get { return On && me.leaveMode; } }

        /// Back away if another ship is too close. True when it is (backing away has started, or already runs), false when the ship is clear.
        public static bool Away()
        {
            if (me == null) return false;
            if (On) return me.leaveMode;
            Vessel w = me.TooClose();
            if (w != null) me.BeginLeave(FlightGlobals.ActiveVessel, w);
            return w != null;
        }

        /// Null when no other ship is too close to turn or burn, else a line that says which one.
        public static string Near()
        {
            Vessel w = me == null ? null : me.TooClose();
            if (w == null) return null;
            return w.GetDisplayName() + " is " + (w.GetWorldPos3D() - FlightGlobals.ActiveVessel.GetWorldPos3D()).magnitude.ToString("F0") + " m away";
        }

        /// The smallest gap in m to any other loaded ship in the next seconds, if the flown ship changed its speed by dv now. Below 0 they could touch.
        public static double Room(Vector3d dv, double seconds) { return me == null ? 1e9 : me.Least(dv, seconds); }
    }

    public partial class Docker
    {
        internal bool leaveMode; Leave leave; V3 faceWas, noseWas;
        Vessel partedA, partedB; float partedAt = -1, lookedAt = -9, tried = -99; Vessel close, lookedFor;
        class Seen { public double size; public int parts; public float at; }
        readonly Dictionary<Guid, Seen> sizes = new Dictionary<Guid, Seen>();

        public void Start() { GameEvents.onVesselsUndocking.Add(Parting); }
        void Unhook() { GameEvents.onVesselsUndocking.Remove(Parting); }

        // How far a ship reaches from its centre, measured again only when it changed or after 20 s
        double Reaches(Vessel w)
        {
            Seen s;
            if (sizes.TryGetValue(w.id, out s) && s.parts == w.parts.Count && Math.Abs(Time.time - s.at) < 20) return s.size;
            sizes[w.id] = s = new Seen { size = Size(w), parts = w.parts.Count, at = Time.time };
            return s.size;
        }
        static bool Solid(Vessel w, Vessel v)
        {
            return w != null && w != v && w.loaded && w.mainBody == v.mainBody && w.vesselType != VesselType.EVA && w.vesselType != VesselType.Flag;
        }
        // The nearest ship that a turn could hit. Looked up twice a second at most.
        internal Vessel TooClose()
        {
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null || !v.loaded || !Ship.InSpace(v)) return null;
            if (v == lookedFor && Math.Abs(Time.time - lookedAt) < .5f && (close == null || Solid(close, v))) return close;
            lookedAt = Time.time; lookedFor = v; close = null; double least = 1e9;
            foreach (Vessel w in FlightGlobals.VesselsLoaded)
            {
                if (!Solid(w, v)) continue;
                double d = (w.CoMD - v.CoMD).magnitude;
                if (d > 700 || d >= least || d > Reaches(v) + Reaches(w) + Leave.Room / 2) continue;
                least = d; close = w;
            }
            return close;
        }
        internal double Least(Vector3d dv, double seconds)
        {
            Vessel v = FlightGlobals.ActiveVessel; double least = 1e9;
            if (v == null || !v.loaded) return least;
            Vector3d c = v.mainBody.position;
            foreach (Vessel w in FlightGlobals.VesselsLoaded)
            {
                if (!Solid(w, v)) continue;
                V3 r = V(v.CoMD - c), u = V(v.obt_velocity + dv);
                double d = Leave.Least(v.mainBody.gravParameter, r, u, V(w.CoMD - c), V(w.obt_velocity), Math.Min(seconds, 20000));
                least = Math.Min(least, d - Reaches(v) - Reaches(w));
            }
            return least;
        }

        // KSP says that two ships have come apart. Which one is flown is settled a moment later, so wait for that.
        void Parting(Vessel a, Vessel b) { partedA = a; partedB = b; partedAt = Time.time + .3f; }
        void Parted()
        {
            if (partedAt < 0 || Time.time < partedAt) return;
            Vessel v = FlightGlobals.ActiveVessel, w = v == partedA ? partedB : v == partedB ? partedA : null; partedAt = -1; partedA = partedB = null;
            ModuleDockingNode a, b;
            if (v == null || w == null || !v.loaded || !w.loaded || !Clean(v) || Touching(v, w, out a, out b) > 4) return;
            BeginLeave(v, w);
        }
        // The two ports that were joined: our own kinds only, whatever state they are in now. Returns the distance between them.
        static double Touching(Vessel v, Vessel w, out ModuleDockingNode a, out ModuleDockingNode b)
        {
            a = b = null; double least = 1e9;
            foreach (ModuleDockingNode m in v.FindPartModulesImplementing<ModuleDockingNode>())
            foreach (ModuleDockingNode n in w.FindPartModulesImplementing<ModuleDockingNode>())
            {
                if (m.nodeTransform == null || n.nodeTransform == null || !Fits(Sort(m, m.part.partInfo.name), Sort(n, n.part.partInfo.name))) continue;
                double d = (m.nodeTransform.position - n.nodeTransform.position).magnitude;
                if (d < least) { least = d; a = m; b = n; }
            }
            return least;
        }

        internal void BeginLeave(Vessel a, Vessel b)
        {
            if (Time.time - tried < 2 && Time.time >= tried) return;
            tried = Time.time; Begin(a, b); if (!on) return;
            leaveMode = true; Hold(true); sizeIt = Size(it);
            Transform t = v.ReferenceTransform, root = v.rootPart.transform; faceWas = V((Vector3d)root.forward); noseWas = V((Vector3d)root.up);
            ModuleDockingNode m, n; Vector3d c = v.CoMD - it.CoMD; bool ports = Touching(v, it, out m, out n) < 15;
            Vector3d beside = Vector3d.Exclude(t.up, c), way = ports ? (Vector3d)n.nodeTransform.forward : beside.magnitude > 3 ? beside : c;
            leave = new Leave { mu = v.mainBody.gravParameter, reach = sizeMe + sizeIt, way = V(way.normalized) };
            Log("backing away from " + it.GetDisplayName() + (ports ? ", straight out of the port" : ", sideways")
                + ", to " + leave.Safe.ToString("F0") + " m between the centres");
            if (Weakest() < .006) End("Backing away stopped: the thrusters have no power or fuel. Move clear by hand before turning.");
        }

        // One physics step of leaving; false when it isn't leaving
        bool Leaves()
        {
            if (!leaveMode || leave == null) return false;
            slide = new V3(0, 0, 0);
            if (v.packed) { if (TimeWarp.CurrentRateIndex > 0) TimeWarp.SetRate(0, false); return true; }
            Still(); LeaveLeg was = leave.leg; Vector3d c = v.mainBody.position;
            leave.accel = Weakest() * .9;
            slide = leave.Go(V(v.CoMD - c), V(v.obt_velocity), V(it.CoMD - c), V(it.obt_velocity), TimeWarp.fixedDeltaTime);
            if (leave.leg != was) Log(was + " to " + leave.leg + ": " + leave.far.ToString("F0") + " m apart, "
                + (v.obt_velocity - it.obt_velocity).magnitude.ToString("F2") + " m/s");
            if (leave.leg == LeaveLeg.Done) Left();
            else if (Time.time - since > 900) End("Backing away stopped: it takes too long. Move clear by hand before turning.");
            return true;
        }
        void Left()
        {
            Log("clear: nearest in the next orbits " + leave.nearest.ToString("F0") + " m");
            End(leave.nearest > leave.reach ? "Clear of " + it.GetDisplayName() + "." : "Backed away, but the ships may meet again. Move further off by hand.");
        }
        V3 LeaveError()
        {
            Transform t = v.rootPart.transform;          // not the control point: that can change under way
            return Dock.Error(V((Vector3d)t.forward), V((Vector3d)t.up), faceWas, noseWas);
        }
        bool Beside() { return Parks() || Leaves(); }
        string Task { get { return parkMode ? "Parking" : leaveMode ? "Backing away" : "Docking"; } }
    }
}
