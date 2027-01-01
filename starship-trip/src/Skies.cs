// The air of Kerbin and the real Earth for the test flights, outside KSP, and the ship's drag in it with its faults. The same air as
// in moon-return/DipSim.cs and starship-mod/src/autopilot/Sim.cs.
using System;
using StarshipAutopilot;

namespace StarshipTrip
{
    static class Skies
    {
        static readonly double[] zh = { 0, 8, 15, 21, 30, 42, 49.75, 60, 75, 91, 100, 110, 120, 140 };
        static readonly double[] zt = { 293, 250, 213, 213, 230, 258, 268, 247, 206, 191, 206, 256, 375, 560 };
        static readonly double[] eh = { 0, 10, 20, 30, 40, 50, 60, 70, 80, 86, 90, 95, 100, 105, 110, 120, 130, 140 };
        static readonly double[] er =
        {
            1.225, .4135, .0889, .01841, .003996, .001027, 3.097e-4, 8.283e-5, 1.846e-5,
            6.958e-6, 3.416e-6, 1.393e-6, 5.604e-7, 2.325e-7, 9.708e-8, 2.222e-8, 8.152e-9, 3.831e-9,
        };
        static readonly double[] el = Array.ConvertAll(er, x => Math.Log(x));

        static double Line(double[] x, double[] y, double v)
        {
            int i = 1;
            while (i < x.Length - 1 && x[i] < v)
                i++;
            return y[i - 1] + (y[i] - y[i - 1]) * (v - x[i - 1]) / (x[i] - x[i - 1]);
        }

        static Air Earth(double h)
        {
            return new Air { rho = Math.Exp(Line(eh, el, h / 1000)), sound = Math.Sqrt(1.4 * 287 * Line(zh, zt, h / 1000)) };
        }

        static Air Kerbin(double h)
        {
            double t = h < 11000 ? 288 - 6.5e-3 * h : 217, p = 101.325 * Math.Exp(-h / 5600);
            return new Air { p = p, rho = p * 1000 / (287 * t), sound = Math.Sqrt(1.4 * 287 * t) };
        }

        /// The planet's air in axes with north along z.
        public static StarshipAutopilot.World Of(double mu, double radius)
        {
            bool earth = radius > World.Big;
            return new StarshipAutopilot.World
            {
                mu = mu,
                radius = radius,
                top = earth ? 140000 : 70000,
                spin = new V3(0, 0, earth ? 2 * Math.PI / 86164.1 : 2.9157e-4),
                air = earth ? (Func<double, Air>)Earth : Kerbin,
            };
        }

        public class Felt
        {
            public V3 slow; // m/s2
            public double heat; // W/cm2, on the middle of the belly
        }

        /// What the air does to a ship that points its nose this way. extra: real drag over the plan's. day: how thick the air is today.
        public static Felt Meet(StarshipAutopilot.World w, V3 r, V3 v, V3 nose, double mass, double size, double extra, double day)
        {
            Felt f = new Felt { slow = new V3(0, 0, 0) };
            double h = r.Mag - w.radius;
            if (h >= w.top)
                return f;
            Air a = w.air(h);
            V3 wind = v - V3.Cross(w.spin, r);
            double s = wind.Mag, rho = a.rho * day, lean = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(wind.Unit, nose)))), mach = s / a.sound;
            double area = Math.Max(20, Home.Drag(lean, mach)) * Home.Fast(mach) * Home.Thin(rho * s) * extra * size;
            f.slow = wind * (-.5 * rho * s * area / 1000 / mass);
            f.heat = 1.7415e-8 * Math.Sqrt(rho / 4.5) * s * s * s;
            return f;
        }
    }
}
