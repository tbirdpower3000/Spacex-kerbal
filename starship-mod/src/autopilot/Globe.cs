// Spherical coordinates: where the ship is and how it flies, the way entry guidance describes it. Height, latitude and
// longitude, then speed, flight path angle and heading. Both ways, exactly.
// The step by step flight sums stay in x, y and z from the planet's center: the spherical equations divide by zero over
// the poles and in vertical flight. Plain maths, no KSP.
using System;

namespace StarshipAutopilot
{
    /// Place and motion over the turning planet. Angles in radians.
    public struct Spherical
    {
        public double radius; // from the planet's center, m
        public double latitude; // north is plus
        public double longitude; // east is plus, from -pi to pi. Over a pole: 0
        public double speed; // over the turning planet, m/s
        public double climb; // flight path angle: 90 degrees is straight up, minus is falling
        public double heading; // from north over east, 0 to 2 pi. Straight up or down: 0
    }

    /// The planet's own axes, turning with it. All of length 1 and at right angles.
    public class Globe
    {
        const double Tiny = 1e-12; // shorter than this against the whole, a direction means nothing

        readonly V3 north; // out of the north pole
        readonly V3 zero; // out of the equator at longitude 0
        readonly V3 ninety; // out of the equator at 90 degrees east
        readonly double radius; // m

        public Globe(V3 north, V3 zero, V3 ninety, double radius)
        {
            this.north = north.Unit;
            this.zero = zero.Off(this.north).Unit;
            this.ninety = ninety.Off(this.north).Off(this.zero).Unit;
            this.radius = radius;
        }

        public double Height(Spherical s)
        {
            return s.radius - radius;
        }

        /// r: from the planet's center, m. v: over the turning planet, m/s.
        public Spherical From(V3 r, V3 v)
        {
            var s = new Spherical { radius = r.Mag, speed = v.Mag };
            double a = V3.Dot(r, zero),
                b = V3.Dot(r, ninety),
                level = Math.Sqrt(a * a + b * b);
            s.latitude = Math.Atan2(V3.Dot(r, north), level);
            s.longitude = level > Tiny * s.radius ? Math.Atan2(b, a) : 0;
            V3 up,
                n,
                e;
            Axes(s, out up, out n, out e);
            double vn = V3.Dot(v, n),
                ve = V3.Dot(v, e),
                over = Math.Sqrt(vn * vn + ve * ve);
            s.climb = Math.Atan2(V3.Dot(v, up), over);
            s.heading = over > Tiny * s.speed ? Math.Atan2(ve, vn) : 0;
            if (s.heading < 0)
                s.heading += 2 * Math.PI;
            return s;
        }

        /// The other way round.
        public void Back(Spherical s, out V3 r, out V3 v)
        {
            V3 up,
                n,
                e;
            Axes(s, out up, out n, out e);
            r = up * s.radius;
            V3 level = n * Math.Cos(s.heading) + e * Math.Sin(s.heading);
            v = (up * Math.Sin(s.climb) + level * Math.Cos(s.climb)) * s.speed;
        }

        /// The same motion seen from the stars: the planet's own turning added.
        public Spherical Inertial(V3 r, V3 v, V3 spin)
        {
            return From(r, v + V3.Cross(spin, r));
        }

        /// How far a place still is along the way it flies, and how far to the right of it, m over the ground.
        public void Range(Spherical s, V3 place, out double along, out double right)
        {
            V3 up,
                n,
                e;
            Axes(s, out up, out n, out e);
            double c = Math.Cos(s.heading),
                k = Math.Sin(s.heading);
            V3 ahead = n * c + e * k,
                beside = e * c - n * k,
                p = place.Unit;
            right = Math.Asin(Math.Max(-1, Math.Min(1, V3.Dot(p, beside)))) * radius;
            along = Math.Atan2(V3.Dot(p, ahead), V3.Dot(p, up)) * radius;
        }

        // up, north and east there. Over a pole "north" is the way longitude 180 lies, so the axes never fail.
        void Axes(Spherical s, out V3 up, out V3 n, out V3 e)
        {
            double c = Math.Cos(s.latitude),
                k = Math.Sin(s.latitude);
            V3 level = zero * Math.Cos(s.longitude) + ninety * Math.Sin(s.longitude);
            up = level * c + north * k;
            n = north * c - level * k;
            e = ninety * Math.Cos(s.longitude) - zero * Math.Sin(s.longitude);
        }

        /// For the panel and the log.
        public string Say(Spherical s)
        {
            const double Deg = 180 / Math.PI;
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0:F1}° {1}, {2:F1}° {3}, path {4:+0.0;-0.0;0.0}°, heading {5:F0}°",
                Math.Abs(s.latitude * Deg),
                s.latitude < 0 ? "S" : "N",
                Math.Abs(s.longitude * Deg),
                s.longitude < 0 ? "W" : "E",
                s.climb * Deg,
                s.heading * Deg % 360
            );
        }
    }
}
