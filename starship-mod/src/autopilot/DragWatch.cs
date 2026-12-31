// Drag: what the air should do to the ship at this speed, height and attitude, against what it really does.
// Expected: air pressure from the motion times the drag area of our figures, the ones the guidance plans with.
// Actual: the ship's real change of speed, less gravity and the engines' push, along the way it flies. The Space
// Shuttle's entry guidance steered on measured drag in the same way (NASA JSC-11542).
// Plain maths, no KSP.
using System;

namespace StarshipAutopilot
{
    public class DragWatch
    {
        const double Thin = .01; // kPa: below this the air's push is too small to weigh
        const double Tau = 1; // s over which the readings are averaged
        const double NoseFirst = 45; // m2, the drag area of a climbing ship; our estimate

        public double expected; // kN
        public double actual; // kN
        public double ratio = 1; // actual over expected, averaged
        public double q; // air pressure from the motion, kPa
        public double worst = 1; // the ratio furthest from 1 so far
        public bool live; // there is enough air to compare them now
        readonly World w;
        bool have;
        V3 vOld; // m/s
        double seconds; // s compared so far
        double squares; // sum of the squared error times time

        public DragWatch(World w)
        {
            this.w = w;
        }

        /// How far off the figures are, in percent: plus means the air brakes harder than expected.
        public double Error
        {
            get { return (ratio - 1) * 100; }
        }

        /// The typical error over the whole flight so far (root mean square), percent.
        public double Typical
        {
            get { return seconds > 0 ? Math.Sqrt(squares / seconds) * 100 : 0; }
        }

        /// Starship's drag area for its attitude, m2: nose first, belly first or tail first. size: its length over V3's.
        /// It counts how much harder the game's air brakes at orbital speed and in very thin air (Home.Fast, Home.Thin).
        public static double ShipArea(V3 nose, V3 v, double mach, double q, double size)
        {
            double angle = Math.Atan2(V3.Cross(nose, v).Mag, V3.Dot(nose, v));
            if (angle > 2.36)
                return size * Burner.Drag(Math.PI - angle, q);
            double thin = 2000 * q / Math.Max(1, v.Mag); // density times speed, kg/m2 s
            return Math.Max(NoseFirst, size * Home.Drag(angle, mach) * Home.Fast(mach) * Home.Thin(thin));
        }

        /// Super Heavy's, m2.
        public static double BoosterArea(Booster b, V3 nose, V3 v, double mach)
        {
            double lean = v.Unit.Off(nose).Mag;
            return .8 * (b.cda + Booster.SideCda * lean) * Booster.DragMach(mach);
        }

        public double Mach(V3 r, V3 v)
        {
            double h = r.Mag - w.radius;
            return h < w.top ? v.Mag / Math.Max(1, w.air(h).sound) : 0;
        }

        /// Air pressure from the motion, kPa.
        public double Pressure(V3 r, V3 v)
        {
            double h = r.Mag - w.radius;
            return h < w.top ? .5 * w.air(h).rho * V3.Dot(v, v) / 1000 : 0;
        }

        /// One step. area: the drag area to expect, m2. push: the engines' push now, with its direction, kN.
        public void Watch(V3 r, V3 v, double mass, V3 push, double area, double dt)
        {
            q = Pressure(r, v);
            expected = q * area;
            bool fits = have && dt > 0 && dt <= .5;
            V3 change = v - vOld;
            have = true;
            vOld = v;
            live = fits && q > Thin && v.Mag > 30;
            if (!live)
                return;
            V3 free = r * (-w.mu / Math.Pow(r.Mag, 3))
                - 2 * V3.Cross(w.spin, v)
                - V3.Cross(w.spin, V3.Cross(w.spin, r));
            actual = -V3.Dot((change / dt - free) * mass - push, v.Unit);
            double now = Math.Max(0, Math.Min(5, actual / Math.Max(1e-6, expected)));
            ratio += (now - ratio) * Math.Min(1, dt / Tau);
            if (Math.Abs(ratio - 1) > Math.Abs(worst - 1))
                worst = ratio;
            seconds += dt;
            squares += (ratio - 1) * (ratio - 1) * dt;
        }

        /// For the panel and the log.
        public string Say()
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            bool big = Math.Max(actual, expected) >= 1000;
            double unit = big ? 1000 : 1;
            string form = big ? "Drag {0:F1} MN, expected {1:F1} ({2:+0;-0;0} %)" : "Drag {0:F0} kN, expected {1:F0} ({2:+0;-0;0} %)";
            return live
                ? string.Format(c, form, actual / unit, expected / unit, Error)
                : "";
        }
    }
}
