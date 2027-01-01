// Walking in Starship's cabin: two flat decks joined by a ladder through a square opening. No KSP or Unity code, so StrollTest.cs can run it.
// x towards the heat shield, y to the side, z up; feet at z = 0 on the crew deck and z = Deck on the flight deck. Metres, seconds.
using System;
namespace StarshipCabin
{
    public interface IDecks { bool Free(int deck, double x, double y); }                     // may the middle of a person be here?
    public class Stroll
    {
        public const double Deck = 2.35, Low = 2.17, High = 2.11, Tall = 1.75, Eye = 1.63, Slow = 1.4, Fast = 2.8, Drift = .8, Climb = .7, Hop = 2.2, HoleX = 2.75, Across = .36, Side = .34, Weightless = .5;          // opening: middle and how far your middle may go from it
        public double x = -2.9, y, z, vx, vy, vz, yaw, pitch; public bool floor = true, ladder; public double g;          // g: pull towards the floor, m/s2; yaw 0 looks at +x, + turns left
        public bool Floating { get { return g < Weightless; } } public int On { get { return z > Deck - .6 ? 1 : 0; } }
        double Base { get { return On * Deck; } }
        static bool Hole(double x, double y) { return Math.Abs(x - HoleX) < Across && Math.Abs(y) < Side; }
        bool Between { get { return z > Low - Tall + .001 && z < Deck - .001; } }            // partly in the opening: only up and down
        bool Ok(IDecks m, double a, double b) { return Between ? Hole(a, b) : m.Free(On, a, b) || Hole(a, b); }
        void Go(IDecks m, double dx, double dy) { if (Ok(m, x + dx, y + dy)) { x += dx; y += dy; } else if (Ok(m, x + dx, y)) { x += dx; vy = 0; } else if (Ok(m, x, y + dy)) { y += dy; vx = 0; } else vx = vy = 0; }
        /// ahead, right, up: -1 to 1
        public void Step(double dt, double ahead, double right, double up, bool fast, bool jump, IDecks m)
        {
            dt = Math.Min(dt, .1); int n = Math.Max(1, (int)Math.Ceiling(dt / .005)); double d = dt / n, l = Math.Sqrt(ahead * ahead + right * right); if (l > 1) { ahead /= l; right /= l; } double c = Math.Cos(yaw), s = Math.Sin(yaw), ax = ahead * c + right * s, ay = ahead * s - right * c;
            for (int i = 0; i < n; i++)
            {
                bool hole = Hole(x, y);
                if (Floating) { floor = ladder = false; double v = fast ? 2 * Drift : Drift, k = 1 - Math.Exp(-d / .5); vx += (v * ax - vx) * k; vy += (v * ay - vy) * k; vz += (v * up - vz) * k; }
                else if (ladder)
                {
                    bool ends = z <= .001 || z >= Deck - .001; double k = 1 - Math.Exp(-d / .08); vx = ends ? vx + (Slow * ax - vx) * k : 0; vy = ends ? vy + (Slow * ay - vy) * k : 0; vz = Climb * up;
                    if (z + vz * d >= Deck) { z = Deck; vz = 0; } if (!hole) { ladder = false; floor = true; z = Base; vz = 0; } else if (z <= .001 && up <= 0) { ladder = false; floor = true; z = 0; }
                }
                else if (floor)
                {
                    double v = fast ? Fast : Slow, k = 1 - Math.Exp(-d / .08); vx += (v * ax - vx) * k; vy += (v * ay - vy) * k; vz = 0;
                    if (hole && (On == 1 || up > .3)) { ladder = true; floor = false; continue; } if (jump) { floor = false; vz = Hop; jump = false; }
                }
                else vz -= g * d;
                Go(m, vx * d, vy * d); if (floor) continue; z += vz * d; hole = Hole(x, y);
                double lo = On == 1 && !hole ? Deck : 0, hi = On == 1 ? Deck + High - Tall : hole ? 99 : Low - Tall; if (z <= lo) { z = lo; vz = Math.Max(0, vz); if (!Floating && !ladder) floor = true; } if (z > hi) { z = hi; vz = Math.Min(0, vz); }
            }
        }
    }
}
