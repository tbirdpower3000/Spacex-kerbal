// The settling push while KSP's fast time warp is on. KSP moves ships along a fixed orbit then and switches thrusters off,
// so this counts the push that settles the fuel and burns the thrusters' fuel for it. The orbit is left exactly as it is: a mod shouldn't edit orbits.
// A real push would shift the orbit a little. How much is left out is counted in m/s and written to the log (see README.md).
using System;
using System.Collections.Generic;
using UnityEngine;
namespace StarshipRefuel
{
    // What one thruster is set to: kN along the push, and kN out of all its nozzles together (more, since some point partly sideways)
    public struct Jet { public ModuleRCS rcs; public double along, total; }

    public static class RailsPush
    {
        public const int FastestIndex = 4;                      // 100x: at more, the steps get too long for the flow

        // One step of dt seconds. Returns the push in g, or 0 when there was not enough fuel for it.
        public static double Step(Vessel v, List<Jet> jets, double dt)
        {
            if (v.orbitDriver == null || v.orbitDriver.updateMode != OrbitDriver.UpdateMode.UPDATE) return 0;
            if (!v.ActionGroups[KSPActionGroup.RCS]) return 0;
            double force = 0;
            foreach (Jet j in jets) if (Burn(j, dt)) force += j.along;
            double accel = force / v.totalMass;
            return Math.Max(0, accel / Physics.G0);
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
    }
}
