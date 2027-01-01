// Leaving another ship after undocking: plain maths, no KSP, shared by the game (Leaving.cs) and the test flights (LeaveSim.cs).
// Two Starships docked back to back have about a metre between their hulls, and turning a 50 m ship there hits the other one.
// So: straight out without turning until no turn of either ship can reach the other, then a small push onto an orbit that takes them apart for good.
using System;
namespace StarshipRefuel
{
    public enum LeaveLeg { Out, Push, Done }
    public class Leave
    {
        public const double Room = 30, Ahead = 3;           // m to spare beyond both ships' reach; orbits looked ahead when choosing the last push
        public LeaveLeg leg = LeaveLeg.Out;
        public double mu, reach, accel = .1;                // the planet's pull; both ships' reach from their centres added up, m; weakest push, m/s2
        public V3 way;                                      // the direction straight out from the other ship's port
        public double far, nearest;                         // m between the centres now, and the least of it over the next orbits
        bool begun; V3 start, push; double steady, pushed;

        public double Safe { get { return reach + Room; } }

        // This ship r, v and the other R, W, measured from the planet. Returns the push wanted, m/s2.
        public V3 Go(V3 r, V3 v, V3 R, V3 W, double dt)
        {
            V3 c = r - R, rel = v - W; far = c.Mag;
            if (!begun) { begun = true; start = c; }
            V3 pull = R * (-mu / Math.Pow(R.Mag, 3)) - r * (-mu / Math.Pow(r.Mag, 3));
            if (leg == LeaveLeg.Out)
            {
                if (far <= Safe) return (Outward(c) - rel) * .8 + pull;
                push = Choose(r, R, W); leg = LeaveLeg.Push;
            }
            V3 e = InFrame(push, R, W) - rel; pushed += dt;
            steady = e.Mag < .03 ? steady + dt : 0;
            if (steady > 1 || pushed > 180) { leg = LeaveLeg.Done; nearest = Least(mu, r, v, R, W, Ahead * Period(R, W)); }
            return e * .5 + pull;
        }

        // Slow while the hulls are side by side, and back onto the straight line if something nudged the ship off it
        V3 Outward(V3 c)
        {
            V3 moved = c - start; double gone = V3.Dot(moved, way), aside = moved.Off(way).Mag;
            double speed = gone < 4 ? .3 : Math.Min(1, .3 + .03 * (gone - 4));
            return way * speed + moved.Off(way).Unit * -Math.Min(.1, .2 * aside);
        }

        // Directions for the push: forward along the orbit, up, and sideways, turning with the other ship's orbit
        static V3 InFrame(V3 a, V3 R, V3 W)
        {
            V3 up = R.Unit, side = V3.Cross(R, W).Unit, fore = V3.Cross(side, up);
            return fore * a.x + up * a.y + side * a.z;
        }

        // The slowest push that keeps the ships apart over the next orbits; of those, the one that takes them furthest.
        // Behind counts a little more than ahead: from there a braking burn leads straight away from the other ship.
        V3 Choose(V3 r, V3 R, V3 W)
        {
            V3 best = new V3(0, 0, 0); double most = -1e9;
            foreach (double speed in new[] { .5, 1, 2 })
            {
                for (int k = 0; k < 8; k++)
                {
                    V3 a = new V3(Math.Cos(k * Math.PI / 4), Math.Sin(k * Math.PI / 4), 0) * speed, v = W + InFrame(a, R, W);
                    V3 P = r, Q = v, S = R, T = W;
                    double t = Ahead * Period(R, W), least = Least(mu, r, v, R, W, t);
                    Orbits.Coast(mu, ref P, ref Q, t); Orbits.Coast(mu, ref S, ref T, t);
                    double end = (P - S).Mag * (V3.Dot(P - S, T) < 0 ? 1.2 : 1), worth = least > Safe - 10 ? end : least - 1e6;
                    if (worth > most) { most = worth; best = a; }
                }
                if (most > 2000) break;
            }
            return best;
        }

        double Period(V3 R, V3 W)
        {
            double al = 2 / R.Mag - V3.Dot(W, W) / mu;
            return al > 0 ? Math.Min(4e5, 2 * Math.PI / (Math.Sqrt(mu) * Math.Pow(al, 1.5))) : 4e4;
        }

        // The least distance between two coasting ships in the next t seconds: short steps at first, while they are close, longer ones later
        public static double Least(double mu, V3 r, V3 v, V3 R, V3 W, double t)
        {
            double least = (r - R).Mag, now = 0;
            while (now < t)
            {
                double step = Math.Min(t - now + 1e-6, Math.Max(2, Math.Min(t / 150, .3 * (r - R).Mag / Math.Max(.5, (v - W).Mag))));
                V3 c = r - R, u = v - W; double near = Math.Max(0, Math.Min(step, -V3.Dot(c, u) / Math.Max(1e-9, V3.Dot(u, u))));
                least = Math.Min(least, (c + u * near).Mag);       // between two steps the path is almost straight
                Orbits.Coast(mu, ref r, ref v, step); Orbits.Coast(mu, ref R, ref W, step); now += step;
            }
            return Math.Min(least, (r - R).Mag);
        }
        public string Title { get { return leg == LeaveLeg.Out ? "Backing away from the other ship" : leg == LeaveLeg.Push ? "Drifting clear" : "Clear"; } }
    }
}
