// The settling push while KSP's fast time warp is on. KSP moves ships along a fixed orbit then and switches thrusters off,
// so this does by hand what the thrusters would have done: burns their fuel and changes the orbit by the speed they would have given.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace StarshipRefuel
{
    // What one thruster is set to: kN along the push, and kN out of all its nozzles together (more, since some point partly sideways)
    public struct Jet { public ModuleRCS rcs; public double along, total; }

    public static class RailsPush
    {
        public const int FastestIndex = 4;                      // 100x: at more, the steps get too long for the flow and the orbit

        // One step of dt seconds. Returns the push in g, or 0 when there was not enough fuel for it.
        public static double Step(Vessel v, List<Jet> jets, Vector3d direction, double dt)
        {
            if (v.orbitDriver == null || v.orbitDriver.updateMode != OrbitDriver.UpdateMode.UPDATE) return 0;
            if (!v.ActionGroups[KSPActionGroup.RCS]) return 0;
            double force = 0;
            foreach (Jet j in jets) if (Burn(j, dt)) force += j.along;
            double accel = force / v.totalMass;
            if (accel <= 0) return 0;
            Nudge(v.orbitDriver.orbit, direction.normalized * (accel * dt), Planetarium.GetUniversalTime());
            return accel / Physics.G0;
        }

        public static void Limit()
        {
            if (TimeWarp.WarpMode == TimeWarp.Modes.HIGH && TimeWarp.CurrentRateIndex > FastestIndex) TimeWarp.SetRate(FastestIndex, true, false);
        }

        // Takes the fuel this thruster would burn: force divided by exhaust speed
        static bool Burn(Jet j, double dt)
        {
            double exhaust = j.rcs.atmosphereCurve.Evaluate(0) * Physics.G0, mix = 0;
            foreach (Propellant p in j.rcs.propellants) mix += p.ratio * Density(p);
            if (exhaust <= 0 || mix <= 0) return false;
            double units = j.total / exhaust * dt / mix, least = 1;
            foreach (Propellant p in j.rcs.propellants)
            {
                double want = units * p.ratio;
                if (want <= 0) continue;
                least = Math.Min(least, j.rcs.part.RequestResource(p.id, want, p.GetFlowMode()) / want);
            }
            return least > 0.95;
        }

        static double Density(Propellant p) { return PartResourceLibrary.Instance.GetDefinition(p.id).density; }

        // Same place, new speed. KSP's orbits keep y and z the other way round.
        internal static void Nudge(Orbit o, Vector3d dv, double ut)
        {
            Vector3d pos = o.getRelativePositionAtUT(ut), vel = o.getOrbitalVelocityAtUT(ut) + dv.xzy;
            var n = new Orbit();
            n.UpdateFromStateVectors(pos, vel, o.referenceBody, ut);
            if (double.IsNaN(n.semiMajorAxis) || double.IsNaN(n.eccentricity) || double.IsNaN(n.meanAnomalyAtEpoch)) return;
            o.inclination = n.inclination; o.eccentricity = n.eccentricity; o.semiMajorAxis = n.semiMajorAxis;
            o.LAN = n.LAN; o.argumentOfPeriapsis = n.argumentOfPeriapsis;
            o.meanAnomalyAtEpoch = n.meanAnomalyAtEpoch; o.epoch = n.epoch;
            o.Init();
            o.UpdateFromUT(ut);
        }
    }
}
