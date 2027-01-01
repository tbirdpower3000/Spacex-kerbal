// Automatic Moon landing in KSP: the way back up from the ground. Ascent.cs flies it, as after an abort.
// With a ship in orbit as the target it goes into that ship's orbit plane. Otherwise it goes against the world's turning,
// the way the trip to the Moon arrives, and where that trip's panel then offers the way home. That choice is our own.
using System;
using UnityEngine;

namespace StarshipMoon
{
    public partial class Pilot
    {
        const double Spare = 1.1; // times the fuel worked out must be aboard
        const float Fresh = 20; // s after which the fuel is worked out again
        const double Lead = StarshipHelm.Helm.Early; // s before the place passes under the target's orbit where the wait ends
        const double Good = .01; // rad from that plane that isn't worth a wait

        Liftoff lift; // being worked out, or done
        Vessel lifter, goal; // whose sums those are, and the ship to go to
        float worked = -99;
        double passes, tilt; // game time when this place passes under the target's orbit, or -1; rad from its plane now

        /// The lander standing on a world with ground and no air.
        internal static bool Stands(Vessel v)
        {
            return v != null && v.loaded && v.Landed && Lander(v);
        }

        static Vessel Target(Vessel v)
        {
            ITargetable t = FlightGlobals.fetch.VesselTarget;
            Vessel w = t == null ? null : t.GetVessel();
            return w != null && w != v && w.mainBody == v.mainBody && w.situation == Vessel.Situations.ORBITING ? w : null;
        }

        /// Across the orbit to get into, as it lies now.
        V3 Across(Moon m, V3 up)
        {
            if (goal == null)
                return Liftoff.Against(m, up);
            double now = Planetarium.GetUniversalTime();
            return V3.Cross(V(goal.orbit.getRelativePositionAtUT(now).xzy), V(goal.orbit.getOrbitalVelocityAtUT(now).xzy)).Unit;
        }

        /// Keeps the figures beside the button true. A little in each picture.
        void Weighing()
        {
            Vessel v = FlightGlobals.ActiveVessel;
            if (on || planner != null || !Stands(v) || v.packed)
                return;
            Vessel to = Target(v);
            if (lift != null && !lift.done)
            {
                lift.Work();
                return;
            }
            if (lift != null && lifter == v && goal == to && Time.time - worked < Fresh)
                return;
            goal = to;
            lifter = v;
            worked = Time.time;
            rig = new Rig(v);
            if (!rig.Whole)
            {
                lift = null;
                return;
            }
            plan = null;
            Moon m = Mapped(v.mainBody);
            V3 up = V(v.CoMD - v.mainBody.position).Unit, across = Across(m, up);
            tilt = Math.Asin(Steer.Limit(Math.Abs(V3.Dot(up, across)), 0, 1));
            double wait = goal == null ? -1 : Liftoff.Pass(m, up, across);
            passes = wait < 0 ? -1 : Planetarium.GetUniversalTime() + wait;
            lift = new Liftoff(m, Read(), across);
        }

        bool Ready
        {
            get { return lift != null && lift.done && lifter == FlightGlobals.ActiveVessel && lift.fuel * Spare < rig.Fuel(); }
        }

        internal void Rise()
        {
            if (on || !Ready || !rig.Whole || !Stands(rig.v) || rig.v.packed)
                return;
            if (!Mine())
                return;
            Moon m = Mapped(rig.v.mainBody);
            V3 across = Across(m, V(rig.v.CoMD - rig.v.mainBody.position).Unit);
            guide = new Guide(m, 0, 0);
            plan = null;
            Take();
            climb = new Ascent(m, across, guide.meter);
            string text = "liftoff from {0:F4}, {1:F4} on {2}, mass {3:F0} t, fuel {4:F0} t, said {5:F0} t, {6:F1} deg from the plane of {7}";
            Log(string.Format(text, rig.v.latitude, rig.v.longitude, rig.v.mainBody.name, rig.v.totalMass, rig.Fuel(), lift.fuel, tilt * 57.3,
                goal == null ? "no target" : "the target"));
            lift = null;
        }

        string Standing()
        {
            if (lift == null)
                return "Something is missing on the lander.";
            if (!lift.done)
                return "Working out the way back to orbit.";
            if (lift.fuel >= Ascent.Never)
                return "No way back to orbit was found with the fuel aboard.";
            double have = rig.Fuel();
            string text = "Back to a low orbit takes about " + lift.fuel.ToString("F0") + " t of your " + have.ToString("F0") + " t of fuel. ";
            if (!Ready)
                return text + "That is too little to be safe.";
            text += "About " + (have - lift.fuel).ToString("F0") + " t is left then. ";
            if (goal == null)
                return text + "Set a ship in orbit as your target to go into its orbit's plane.";
            string off = tilt < Good ? "This place is under the orbit of " : "This place is " + (tilt * 57.3).ToString("F1") + " degrees off the orbit of ";
            string when = tilt < Good ? "." : passes < 0 ? ", and never passes under it." : ", and under it in " + Hours(passes) + ".";
            return text + off + goal.vesselName + when;
        }

        static string Hours(double at)
        {
            double s = at - Planetarium.GetUniversalTime();
            return s < 7200 ? Long(s) : (s / 3600).ToString("F0") + " h";
        }

        void Buttons()
        {
            GUI.enabled = Ready && !rig.v.packed;
            if (GUILayout.Button("Back to orbit"))
                Rise();
            GUI.enabled = true;
            bool early = goal != null && lift != null && lift.done && tilt > Good && passes - Planetarium.GetUniversalTime() > 2 * Lead;
            if (early && TimeWarp.CurrentRateIndex == 0 && GUILayout.Button("Wait for its orbit with time warp"))
                TimeWarp.fetch.WarpTo(passes - Lead);
        }
    }
}
