// The game's side of parking (Park.cs holds the maths): stop beside another ship on its own orbit, doors towards it, and hand back.
// Other plugins start it with StarshipRefuel.Docking.Park. Getting there is the same rendezvous as for docking, with real burns.
using System;
using UnityEngine;
namespace StarshipRefuel
{
    public static partial class Docking
    {
        /// True once the last parking ended well, false again when a new one starts.
        public static bool Parked { get; internal set; }

        /// Fly the active ship to a spot beside `it` (null: the set target, else the nearest ship with a station hub) and turn `doors` to it.
        /// `doors` is a direction in the frame of the part the ship is controlled from.
        public static bool Park(Vessel it, Vector3d doors)
        {
            if (me == null || On) return false;
            Parked = false;
            Vessel v = FlightGlobals.ActiveVessel;
            string no = Docker.CannotPark(v, ref it);
            if (no != null) { ScreenMessages.PostScreenMessage("Parking: " + no, 6f); return false; }
            me.BeginPark(v, it, doors);
            return true;
        }
    }

    public partial class Docker
    {
        const string Hub = "StationBuild.hub";
        Park park; bool parkMode;
        Vector3 doorsAt;            // the doors' direction in the root part's frame, which stays when the control point changes

        static bool HasHub(Vessel w)
        {
            if (w.loaded) return w.parts.Exists(p => p.partInfo != null && p.partInfo.name == Hub);
            return w.protoVessel != null && w.protoVessel.protoPartSnapshots.Exists(p => p.partName == Hub);
        }
        static Vessel NearestHub(Vessel v)
        {
            Vessel best = null; double d = 1e99;
            foreach (Vessel q in FlightGlobals.Vessels)
            {
                if (q == v || q.mainBody != v.mainBody || !Clean(q) || !HasHub(q)) continue;
                double e = (q.GetWorldPos3D() - v.GetWorldPos3D()).magnitude;
                if (e < d) { d = e; best = q; }
            }
            return best;
        }
        // Why it can't park, or null. Fills in the ship to park beside.
        internal static string CannotPark(Vessel v, ref Vessel it)
        {
            if (v == null || !v.loaded || !Clean(v)) return "this ship has to be in orbit first.";
            if (v.parts.Exists(p => p.partInfo.name.Contains("boost"))) return "drop the booster first.";
            if (it == null && FlightGlobals.fetch.VesselTarget != null) it = FlightGlobals.fetch.VesselTarget.GetVessel();
            if (it == null || it == v) it = NearestHub(v);
            if (it == null) return "no station hub round this world. Set a target first.";
            if (it.mainBody != v.mainBody || !Clean(it)) return it.GetDisplayName() + " is not in orbit round this world.";
            return null;
        }

        internal void BeginPark(Vessel a, Vessel b, Vector3d doors)
        {
            Vector3 way = doors.sqrMagnitude > 1e-6 ? (Vector3)doors.normalized : Vector3.left;
            doorsAt = a.rootPart.transform.InverseTransformDirection(a.ReferenceTransform.TransformDirection(way));
            Begin(a, b); park = null; parkMode = true;
        }

        // Rendezvous is over: from here on thrusters only
        void Arrive()
        {
            set = 0; FlightInputHandler.state.mainThrottle = 0; Quiet(); order = null; Hold(true); sizeIt = Size(it);
            if (!parkMode) { dock = new Dock(); return; }
            park = new Park { mu = v.mainBody.gravParameter, reach = sizeMe + sizeIt, up = V((Vector3d)v.ReferenceTransform.up) };
            Log("parking " + park.Distance.ToString("F0") + " m from it, reach "
                + sizeMe.ToString("F0") + " and " + sizeIt.ToString("F0") + " m, now " + Far().ToString("F0") + " m away");
        }

        // One physics step of parking; false when it isn't parking at the moment
        bool Parks()
        {
            if (park == null) return false;
            slide = new V3(0, 0, 0);
            if (v.packed) { if (TimeWarp.CurrentRateIndex > 0) TimeWarp.SetRate(0, false); return true; }
            if (Far() > 2150 || !it.loaded) { park = null; meet = null; return true; }
            ParkLeg was = park.leg; Transform t = v.ReferenceTransform; Vector3d c = v.mainBody.position;
            park.accel = Weakest() * .9;
            V3 spin = V((Vector3d)t.TransformDirection(v.angularVelocity));
            slide = park.Go(V(v.CoMD - c), V(v.obt_velocity), V(it.CoMD - c), V(it.obt_velocity), ParkError().Mag, spin, TimeWarp.fixedDeltaTime);
            if (park.leg != was) Log(was + " to " + park.leg + ": " + park.left.ToString("F2") + " m from the spot, "
                + Far().ToString("F1") + " m from the ship, off by " + (park.error * 1000).ToString("F2") + " mm/s");
            if (park.leg == ParkLeg.Done) Parked();
            return true;
        }
        V3 ParkError()
        {
            if (park.face.Mag < .5) return new V3(0, 0, 0);
            Vector3 doors = v.rootPart.transform.TransformDirection(doorsAt);
            return Dock.Error(V((Vector3d)doors), V((Vector3d)v.ReferenceTransform.up), park.face, park.up);
        }
        // Thrusters go off: holding attitude with them would push the ship out of the orbit it has just matched
        void Parked()
        {
            string side = park.side > 0 ? " ahead of " : " behind ";
            string drift = Math.Abs(park.Drift).ToString("F0") + " m an hour" + (park.Drift > 0 ? " away from it." : " closer to it.");
            Vessel w = v; string where = "Parked " + Far().ToString("F0") + " m" + side + it.GetDisplayName() + ". It drifts about " + drift;
            End(where); w.ActionGroups.SetGroup(KSPActionGroup.RCS, false); w.ActionGroups.SetGroup(KSPActionGroup.SAS, true);
            Docking.Parked = true;
        }
        string ParkDetail() { return Far().ToString("F0") + " m from " + it.GetDisplayName() + ", "
            + park.left.ToString("F1") + " m to the parking spot. Press any flight key to take over."; }

        // A game saved while a ship without refuelling ports was parking comes back with its thrusters turned down by halves and not turning the ship.
        static void MendParked(Vessel w)
        {
            var all = w.FindPartModulesImplementing<ModuleRCS>();
            if (all.Count == 0) return;
            if (all.Exists(r => r.enablePitch || r.enableYaw || r.enableRoll || !Halved(r.thrustPercentage))) return;
            foreach (var r in all) { r.thrustPercentage = 100; r.enablePitch = r.enableYaw = r.enableRoll = true; }
            Log("thrusters put back to 100 % after loading");
        }
        static bool Halved(float p) { double n = Math.Log(100 / Math.Max(.01, p), 2); return n > .9 && Math.Abs(n - Math.Round(n)) < .001; }
    }
}
