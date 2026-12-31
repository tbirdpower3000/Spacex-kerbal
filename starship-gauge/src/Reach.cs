// What it takes to get to another ship, with the docking plugin's own search (starship-refuel/src/Meet.cs, compiled in unchanged).
using System;
using StarshipRefuel;

namespace StarshipGauge
{
    public static class Reach
    {
        const double SamePlane = .004; // radians: below this the docking autopilot makes no plane change of its own

        /// Speed change to match the other ship's orbit plane, and then to get there and stop beside it. False: no safe way.
        /// Takes about a tenth of a second, so the game runs it beside the flight.
        public static bool Find(double mu, double floor, V3 r, V3 v, V3 R, V3 W, out double plane, out double reach)
        {
            plane = 0;
            reach = -1;
            double dist = (r - R).Mag,
                apart = (v - W).Mag;
            if (dist < 15000 && apart < 60)
            {
                // beside it already: stop, cross the gap at walking pace, stop again
                reach = apart + Math.Min(40, 4 + dist / 300);
                return true;
            }
            V3 N = V3.Cross(R, W).Unit;
            if (V3.Cross(r, v).Unit.Angle(N) > SamePlane)
            {
                // The docking autopilot turns first, where the two orbits cross. By then both ships have moved on, and that
                // can change the rest of the trip a lot, so go there before looking for the way.
                double wait = Crossing(mu, r, v, N);
                if (wait < 0)
                    return false;
                Orbits.Coast(mu, ref r, ref v, wait);
                Orbits.Coast(mu, ref R, ref W, wait);
                V3 up = r.Unit,
                    level = v.Off(up),
                    turned = V3.Cross(N, up).Unit * level.Mag;
                plane = (turned - level).Mag;
                v = v + (turned - level);
            }
            var m = new Meet { mu = mu, floor = floor };
            if (!m.Search(0, r, v, R, W))
                return false;
            reach = m.need;
            return true;
        }

        /// Seconds until the ship next passes through the plane N, looking the same way ahead as Meet.cs does. Below 0: not found.
        static double Crossing(double mu, V3 r, V3 v, V3 N)
        {
            double T = Orbits.Period(mu, r, v),
                step = T / 400,
                t = 130;
            if (double.IsNaN(T) || double.IsInfinity(T))
                return -1;
            Orbits.Coast(mu, ref r, ref v, t);
            double was = V3.Dot(r, N);
            for (; t < 1.2 * T; t += step)
            {
                Orbits.Coast(mu, ref r, ref v, step);
                double now = V3.Dot(r, N);
                if (now * was <= 0)
                    return t + step * was / (was - now + 1e-12);
                was = now;
            }
            return -1;
        }
    }
}
