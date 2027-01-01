// Automatic Moon landing: a check on every burn, for the log. It compares three figures that should agree:
// the push from the speed gained (Meter.cs), the push KSP reports, and the fuel burned times the specific impulse KSP
// reports (push = fuel per second x specific impulse x 9.80665). It only reads, and steers nothing.
using System;
using System.Collections.Generic;

namespace StarshipMoon
{
    class BurnCheck
    {
        const double G0 = 9.80665; // m/s2
        const double Least = 2; // s of burning worth a line

        double seconds, full, told, due, had; // s; kN s at the full push in the engine files, as KSP reports it; t due by it; t aboard at the start
        double last = -1;

        /// Call at every step. Returns a line when a burn has ended, otherwise null.
        public string Step(double now, double fuel, int engines, double throttle, double most, List<ModuleEnginesFX> lit, double share)
        {
            double dt = last < 0 ? 0 : now - last;
            last = now;
            if (engines == 0 || throttle <= 0 || dt > .1)
                return End(fuel, share);
            if (seconds <= 0)
                had = fuel;
            seconds += dt;
            full += throttle * most * dt;
            foreach (ModuleEnginesFX e in lit)
            {
                if (e == null || !e.EngineIgnited || e.realIsp <= 0)
                    continue;
                told += e.finalThrust * dt;
                due += e.finalThrust / (e.realIsp * G0) * dt;
            }
            return null;
        }

        string End(double fuel, double share)
        {
            string line = null;
            if (seconds > Least && told > 0 && due > 0)
            {
                double isp = told / (due * G0), burned = had - fuel;
                string text = "burn of {0:F0} s: KSP reports {1:F0} kN at {2:F1} s specific impulse, {3:F0} % of the push ordered. "
                    + "Fuel burned {4:F2} t, which makes {5:F0} kN. By the speed gained the engines give {6:F0} % of their full push";
                line = string.Format(text, seconds, told / seconds, isp, told / Math.Max(1, full) * 100, burned, burned * isp * G0 / seconds, share * 100);
            }
            seconds = full = told = due = 0;
            return line;
        }
    }
}
