// The ship as KSP has it, for the onboard systems: its inertia tensor added up from every part and its fuel, the tower's
// frame, and fuel thrown out to get light enough to land. This file reads and works the game; the sums are in
// Inertia.cs and Frame.cs.
using System;
using UnityEngine;

namespace StarshipAutopilot
{
    /// What other plugins may read. The flight recorder finds it by name.
    public static partial class Shared
    {
        static DragWatch air;

        /// The drag comparison of the ship being flown now; null when there is none.
        internal static void Set(DragWatch now)
        {
            air = now;
        }

        /// Drag measured and expected, kN, and the difference in percent. Null where there is too little air.
        public static double[] Drag()
        {
            return air != null && air.live ? new[] { air.actual, air.expected, air.Error } : null;
        }
    }

    static class Vehicle
    {
        /// The inertia tensor of the whole ship about its centre of mass, in the axes KSP steers it in, t m2. A part's
        /// body already holds its fuel, and the small parts KSP hangs on it.
        public static Tensor Inertia(Vessel v)
        {
            Transform axes = v.ReferenceTransform;
            Vector3 middle = v.CoM;
            var sum = new MassTensor();
            foreach (Part p in v.parts)
            {
                Rigidbody b = p.rb;
                if (b == null)
                    continue; // its mass is counted with the part it hangs on
                Quaternion q = b.rotation * b.inertiaTensorRotation;
                var turned = new Tensor(In(axes, q * Vector3.right), In(axes, q * Vector3.up), In(axes, q * Vector3.forward));
                sum.Add(b.mass, In(axes, b.worldCenterOfMass - middle), MassTensor.Turned(U.V((Vector3d)b.inertiaTensor), turned));
            }
            Tensor all = sum.About;
            return MassTensor.Real(all) ? all : MassTensor.Plain(U.V((Vector3d)v.MOI));
        }

        static V3 In(Transform axes, Vector3 a)
        {
            return U.V((Vector3d)axes.InverseTransformDirection(a));
        }

        /// How hard it is to turn about one axis of the world, t m2.
        public static double About(Vessel v, Tensor inertia, Vector3 axis)
        {
            V3 a = In(v.ReferenceTransform, axis.normalized);
            return Math.Max(1, V3.Dot(a, inertia.Into(a)));
        }

        /// The controls that turn the ship by "error". most: the turning force there is on each steering axis, kN m.
        public static void Steer(Vessel v, FlightCtrlState c, Tensor inertia, V3 error, Vector3 most)
        {
            V3 e = In(v.ReferenceTransform, U.F(error)),
                k = TensorSteering.Command(e, U.V((Vector3d)v.angularVelocity), inertia, U.V((Vector3d)most));
            c.pitch = -(float)k.x;
            c.roll = -(float)k.y;
            c.yaw = -(float)k.z;
        }

        /// The tensor in words, once at the start of a flight, next to KSP's own three figures: a check on ours.
        public static string Tell(Vessel v)
        {
            Tensor i = Inertia(v);
            return "inertia tensor, thousand t m2: " + Row(i.x) + " | " + Row(i.y) + " | " + Row(i.z)
                + "; KSP's own three: " + Row(U.V((Vector3d)v.MOI));
        }

        static string Row(V3 a)
        {
            return string.Format(U.C, "{0:F1} {1:F1} {2:F1}", a.x / 1000, a.y / 1000, a.z / 1000);
        }

        /// Throws out this much fuel, in tonnes, from all tanks evenly. It is gone, as in a real fuel dump.
        public static void Dump(Vessel v, double tonnes)
        {
            double have = 0;
            Fuel(v, r => have += r.amount * r.info.density);
            if (have <= 0 || tonnes <= 0)
                return;
            double keep = Math.Max(0, 1 - tonnes / have);
            Fuel(v, r => r.amount *= keep);
        }

        static void Fuel(Vessel v, Action<PartResource> each)
        {
            foreach (Part p in v.parts)
                foreach (PartResource r in p.Resources)
                    if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer")
                        each(r);
        }
    }
}
