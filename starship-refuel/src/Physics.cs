// The numbers behind the transfer, kept free of KSP so they can be checked outside the game (check.py).
// Same formulas as orbital-refueling/refuel.py. Masses in tonnes, lengths in metres, pushes in g.
using System;
namespace StarshipRefuel
{
    public static class Physics
    {
        public const double G0 = 9.80665, R = 4.5, RhoOx = 1133.0, RhoFuel = 419.3;   // tank radius; cold liquid oxygen and methane
        public const double Floor = 2e-5;               // below this push the liquid can't be trusted to stay at the bottom
        public const double GasLoss = 0.0111;           // propellant turned to gas to push the rest through the lines
        public const double UnitsToTonnes = 0.005, FuelShare = 0.45;

        public static double SloshPeriod(double g, double depth) { return 2 * Math.PI / Math.Sqrt(1.841 * g * G0 / R * Math.Tanh(1.841 * depth / R)); }
        public static double SettleTime(double g) { return 3 * SloshPeriod(g, 6); }          // about three waves
        static double Volume(double h) { return h < R ? Math.PI * h * h * (R - h / 3) : 2.0 / 3 * Math.PI * R * R * R + Math.PI * R * R * (h - R); }
        public static double Level(double volume)       // depth of liquid in a round-bottomed tank
        {
            double lo = 0, hi = R + volume / (Math.PI * R * R) + 1;
            for (int i = 0; i < 50; i++) { double m = (lo + hi) / 2; if (Volume(m) < volume) lo = m; else hi = m; }
            return (lo + hi) / 2;
        }
        // Fastest flow, m3/s, before gas is sucked down the outlet; vanes halve the depth needed (Lubin and Springer 1967)
        static double DipFlow(double depth, double g) { return Math.Sqrt(g * G0 * Math.Pow(depth / 0.5 / 0.69, 5)); }
        // Safe flow in t/s out of a tank holding this many tonnes of both liquids
        public static double SafeFlow(double fuelT, double oxT, double g)
        {
            double a = DipFlow(Level(fuelT * 1000 / RhoFuel), g) * RhoFuel / 1000 / FuelShare, b = DipFlow(Level(oxT * 1000 / RhoOx), g) * RhoOx / 1000 / (1 - FuelShare);
            return Math.Min(a, b);
        }
        // Share the push between thrusters so that it goes through the centre of mass and the docked ships don't turn.
        // x, y: each thruster's place across the ship measured from the centre of mass. Returns the push for each, adding up to total.
        public static double[] Share(double[] x, double[] y, double total)
        {
            int n = x.Length; var f = new double[n]; var use = new bool[n]; for (int i = 0; i < n; i++) use[i] = true;
            // a thruster that would have to pull is left out, and the others are worked out again
            for (int round = 0; round < n && Fit(x, y, use, f); round++) { }
            double sum = 0; for (int i = 0; i < n; i++) sum += f[i];
            if (sum <= 0) { for (int i = 0; i < n; i++) f[i] = 1; sum = n; }
            for (int i = 0; i < n; i++) f[i] *= total / sum;
            return f;
        }
        // The most even push of the thrusters in use that doesn't turn the ships. True if some came out negative and were dropped.
        static bool Fit(double[] x, double[] y, bool[] use, double[] f)
        {
            double n = 0, sx = 0, sy = 0, xx = 0, yy = 0, xy = 0;
            for (int i = 0; i < x.Length; i++) if (use[i]) { n++; sx += x[i]; sy += y[i]; xx += x[i] * x[i]; yy += y[i] * y[i]; xy += x[i] * y[i]; }
            double e = 1e-6 * (xx + yy + 1); xx += e; yy += e;
            double p = xx * yy - xy * xy, q = -(sx * yy - xy * sy), r = sx * xy - xx * sy, d = n * p + sx * q + sy * r; bool again = false;
            for (int i = 0; i < x.Length; i++)
            {
                f[i] = !use[i] ? 0 : Math.Abs(d) < 1e-12 ? 1 : (p + q * x[i] + r * y[i]) / d;
                if (f[i] < 0) { f[i] = 0; use[i] = false; again = true; }
            }
            return again;
        }
    }
}
