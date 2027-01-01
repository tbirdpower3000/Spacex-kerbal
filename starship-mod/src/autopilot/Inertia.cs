// The ship's mass as a tensor: how its mass is spread around its centre, and so how hard it is to turn about any axis,
// not only the three it was drawn with. It is added up from every part and its fuel, so it changes as fuel burns or
// is moved. Plain maths, no KSP.
using System;

namespace StarshipAutopilot
{
    /// Adds up the parts of a ship: first the mass and its centre, then the inertia tensor about that centre.
    /// Tonnes and metres, so t m2, and kN m turn it in rad/s2.
    public class MassTensor
    {
        public double mass; // t
        V3 moment; // mass times place, t m
        V3 rowX; // the tensor about the origin of the axes the parts were given in, t m2
        V3 rowY;
        V3 rowZ;

        public void Clear()
        {
            mass = 0;
            moment = rowX = rowY = rowZ = new V3(0, 0, 0);
        }

        /// One part: m in tonnes at a place, with its own inertia about its own centre, already in the ship's axes.
        public void Add(double m, V3 at, Tensor own)
        {
            mass += m;
            moment = moment + at * m;
            double square = V3.Dot(at, at) * m;
            rowX = rowX + own.x + new V3(square, 0, 0) - at * (m * at.x);
            rowY = rowY + own.y + new V3(0, square, 0) - at * (m * at.y);
            rowZ = rowZ + own.z + new V3(0, 0, square) - at * (m * at.z);
        }

        /// Three inertias about a part's own axes, turned into the ship's axes. part: the part's axes seen from the ship.
        public static Tensor Turned(V3 own, Tensor part)
        {
            return new Tensor(
                part.Out(new V3(own.x * part.x.x, own.y * part.y.x, own.z * part.z.x)),
                part.Out(new V3(own.x * part.x.y, own.y * part.y.y, own.z * part.z.y)),
                part.Out(new V3(own.x * part.x.z, own.y * part.y.z, own.z * part.z.z))
            );
        }

        public V3 Center
        {
            get { return mass > 0 ? moment / mass : new V3(0, 0, 0); }
        }

        /// The inertia tensor about the centre of mass (Steiner's rule takes the way to the centre off again).
        public Tensor About
        {
            get
            {
                V3 c = Center;
                double square = V3.Dot(c, c) * mass;
                return new Tensor(
                    rowX - new V3(square, 0, 0) + c * (mass * c.x),
                    rowY - new V3(0, square, 0) + c * (mass * c.y),
                    rowZ - new V3(0, 0, square) + c * (mass * c.z)
                );
            }
        }

        /// Only the three main figures, as KSP itself gives them.
        public static Tensor Plain(V3 main)
        {
            return new Tensor(new V3(main.x, 0, 0), new V3(0, main.y, 0), new V3(0, 0, main.z));
        }

        /// Can this be a real body's inertia? Symmetric, and no main figure larger than the other two together.
        public static bool Real(Tensor i)
        {
            if (!Check.Finite(i.x) || !Check.Finite(i.y) || !Check.Finite(i.z))
                return false;
            double a = i.x.x,
                b = i.y.y,
                c = i.z.z,
                room = 1e-6 * (a + b + c);
            bool even = Math.Abs(i.x.y - i.y.x) + Math.Abs(i.y.z - i.z.y) + Math.Abs(i.z.x - i.x.z) < 3 * room;
            return even && a > 0 && b > 0 && c > 0 && a <= b + c + room && b <= c + a + room && c <= a + b + room;
        }
    }

    /// Steering with the whole tensor. Attitude.Command treats the three axes one by one; this also gives the push that
    /// one axis needs to cancel what turning about another does to it.
    public static class TensorSteering
    {
        /// The turning force for a change of turning speed, kN m: I a + w x (I w), Euler's equation.
        public static V3 Torque(Tensor inertia, V3 rate, V3 change)
        {
            return inertia.Into(change) + V3.Cross(rate, inertia.Into(rate));
        }

        /// Controls, -1 to 1 on each axis. err: the turn wanted, radians. rate: turning now, rad/s. torque: the most
        /// there is on each axis, kN m.
        public static V3 Command(V3 err, V3 rate, Tensor inertia, V3 torque)
        {
            V3 main = new V3(inertia.x.x, inertia.y.y, inertia.z.z),
                alone = Attitude.Command(err, rate, main, torque);
            if (!MassTensor.Real(inertia))
                return alone;
            // what each axis alone would do, as a change of turning speed, rad/s2; then the coupling on top
            V3 change = new V3(
                alone.x * torque.x / main.x,
                alone.y * torque.y / main.y,
                alone.z * torque.z / main.z
            );
            V3 need = Torque(inertia, rate, change);
            return new V3(Share(need.x, torque.x), Share(need.y, torque.y), Share(need.z, torque.z));
        }

        static double Share(double need, double most)
        {
            return most <= 1e-6 ? 0 : Math.Max(-1, Math.Min(1, need / most));
        }
    }
}
