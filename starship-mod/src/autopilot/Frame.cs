// The tower's own axes, as a rotation tensor: a 3 x 3 matrix that holds the whole orientation, not one compass angle.
// With it the ship's place, speed and lean are worked out as the tower sees them, whatever way the planet has turned
// and wherever on it the tower stands. Plain maths, no KSP.
using System;

namespace StarshipAutopilot
{
    /// A rotation tensor. Its rows are this frame's three axes, seen from the outer frame: each has length 1 and they
    /// are at right angles, so turning it back is only swapping rows and columns.
    public struct Tensor
    {
        public V3 x;
        public V3 y;
        public V3 z;

        public Tensor(V3 x, V3 y, V3 z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        /// The frame whose y axis is "up" and whose z axis is as near to "front" as a right angle allows.
        public static Tensor Of(V3 up, V3 front)
        {
            V3 y = up.Unit,
                z = front.Off(y).Unit;
            return new Tensor(V3.Cross(y, z), y, z);
        }

        /// A direction or a distance of the outer frame, in this frame's axes.
        public V3 Into(V3 a)
        {
            return new V3(V3.Dot(x, a), V3.Dot(y, a), V3.Dot(z, a));
        }

        /// And back out again.
        public V3 Out(V3 a)
        {
            return x * a.x + y * a.y + z * a.z;
        }

        /// Rows and columns swapped: the turn the other way.
        public Tensor Back
        {
            get
            {
                return new Tensor(new V3(x.x, y.x, z.x), new V3(x.y, y.y, z.y), new V3(x.z, y.z, z.z));
            }
        }

        /// This frame as seen from another one: the tensor product of this one and the other turned back.
        public Tensor From(Tensor other)
        {
            return new Tensor(other.Into(x), other.Into(y), other.Into(z));
        }

        /// The angle of the one turn that makes up this rotation, radians: 0 when both frames point the same way.
        public double Angle
        {
            get
            {
                double cos = (x.x + y.y + z.z - 1) / 2;
                V3 twice = new V3(y.z - z.y, z.x - x.z, x.y - y.x);
                return Math.Atan2(twice.Mag / 2, cos);
            }
        }

        /// How far it is from a true rotation: 0 when the axes have length 1 and stand at right angles.
        public double Fault
        {
            get
            {
                double length = Math.Max(Off(V3.Dot(x, x), 1), Math.Max(Off(V3.Dot(y, y), 1), Off(V3.Dot(z, z), 1)));
                double square = Math.Max(Off(V3.Dot(x, y), 0), Math.Max(Off(V3.Dot(y, z), 0), Off(V3.Dot(z, x), 0)));
                return Math.Max(length, square);
            }
        }

        static double Off(double a, double b)
        {
            return Math.Abs(a - b);
        }
    }

    /// How a ship stands to a tower, all in the tower's axes: y up, z level and away from the tower, x across the arms.
    public struct Approach
    {
        public V3 place; // of the ship's foot from where it should end up, m
        public V3 speed; // m/s
        public double lean; // of the nose from the tower's up axis, radians
        public double turn; // whole pointing error, roll included, radians

        /// Distance from the middle line between the arms, m.
        public double Aside
        {
            get { return Math.Sqrt(place.x * place.x + place.z * place.z); }
        }

        /// Speed across that line, m/s.
        public double Drift
        {
            get { return Math.Sqrt(speed.x * speed.x + speed.z * speed.z); }
        }
    }

    /// A tower (or a bare landing spot): where it is and which way it faces.
    public struct TowerFrame
    {
        public V3 at; // where the ship's foot should end up, from the planet's centre, m
        public Tensor axes;

        public TowerFrame(V3 at, V3 away)
        {
            this.at = at;
            axes = Tensor.Of(at, away.Off(at.Unit).Mag > 1e-6 ? away : V3.Cross(at, new V3(at.y, at.z, at.x)));
        }

        /// The ship seen from the tower. It hangs with its belly or its back away from the tower, whichever is nearer.
        public Approach See(V3 r, V3 v, V3 nose, V3 belly)
        {
            double side = V3.Dot(belly, axes.z) < 0 ? -1 : 1;
            Tensor ship = Tensor.Of(nose, belly * side);
            return new Approach
            {
                place = axes.Into(r - at),
                speed = axes.Into(v),
                lean = Math.Atan2(V3.Cross(nose, axes.y).Mag, V3.Dot(nose, axes.y)),
                turn = ship.From(axes).Angle,
            };
        }
    }
}
