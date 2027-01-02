// When to launch so as to arrive close behind a ship in orbit, in its orbit plane. Plain maths, no KSP, shared by the game (LaunchWindow.cs) and the check (LaunchSim.cs).
// Two things must fit at once: the pad has to pass under the other ship's orbit (its plane), and the other ship has to be the right way ahead (its phase).
using System;
namespace StarshipRefuel
{
    public class Launch
    {
        // bulge: the planet's flattening, only in a game with Principia. height: radius of the orbit the climb ends in, m. lag: radians the ship ends up behind the pad's own direction at liftoff, once in orbit. spin: rad/s about axis
        public double mu, height, lag, spin; public V3 axis; public Oblate bulge;
        public double behind = 15000;                             // where to arrive, m behind the other ship
        public double at, miss, phase, cost, burn, wait; public V3 plane; public bool found;      // miss: radians between the two planes. phase: how far ahead the other ship is on arrival, radians
        public const double PerSecond = 1.0 / 1500;               // 1 m/s of fuel is worth 25 minutes, as in Meet.cs
        // all vectors in axes that don't turn. pad: from the planet's middle at time now
        double Cost(double t, V3 pad, Drift other, out V3 n, out double off, out double ph, out double dv)
        {
            V3 p = pad.Turn(axis, spin * t).Unit, P, Q; other.At(t, out P, out Q); V3 H = V3.Cross(P, Q).Unit; n = H.Off(p).Unit; off = n.Angle(H);
            double w = Math.Sqrt(mu / (height * height * height)), T = 2 * Math.PI / w, v = Math.Sqrt(mu / height); V3 q = P.Off(n).Unit, a = p.Turn(n, -lag);      // both ships as if already coasting at liftoff
            // the other ship isn't on the same height: compare the two when the climb ends, about a sixth of a turn later
            double tc = T / 6; V3 P2, Q2; other.At(t + tc, out P2, out Q2); q = P2.Off(n).Unit; a = a.Turn(n, w * tc);
                ph = Math.Atan2(V3.Dot(V3.Cross(a, q), n), V3.Dot(a, q)) - behind / height; if (ph < -Math.PI) ph += 2 * Math.PI;
            double rise = Math.Abs(P2.Mag - height) / height * .5 * v; dv = 2 * v * Math.Sin(off / 2) + rise; double catchUp = 2 * Math.Sqrt(v * Math.Abs(ph) * T / (3 * Math.PI) * PerSecond); if (ph < 0) catchUp *= 1.5; return dv + catchUp + t * PerSecond;
        }
        public bool Find(V3 pad, V3 R, V3 W, double soonest, double days)
        {
            double T = Orbits.Period(mu, R, W), day = 2 * Math.PI / Math.Abs(spin), st = Math.Min(T / 60, day / 300), best = 1e99, x = 0, o, f, d;
                V3 n; found = false; var other = new Drift(mu, bulge, R, W); int N = (int)Math.Min(40000, days * day / st); if (T > 1e90) return false;
            for (int i = 0; i <= N; i++) { double t = soonest + i * st; if (t * PerSecond > best) break;
                double c = Cost(t, pad, other, out n, out o, out f, out d); if (c < best) { best = c; x = t; } }
            for (double s = st / 2; s > .1; s /= 2) for (int k = 0; k < 4; k++) {
                double c1 = x - s >= soonest ? Cost(x - s, pad, other, out n, out o, out f, out d) : 1e99, c2 = Cost(x + s, pad, other, out n, out o,
                out f, out d); if (c1 < best) { best = c1; x -= s; } else if (c2 < best) { best = c2; x += s; } else break; }
            cost = Cost(x, pad, other, out plane, out miss, out phase, out burn); wait = x; found = true; return true;
        }
        // compass heading to fly at liftoff, degrees (over the ground: the planet's own turning taken out)
        public double Heading(V3 pad, V3 pole)
        {
            V3 p = pad.Turn(axis, spin * wait), up = p.Unit, v = V3.Cross(plane, up).Unit * Math.Sqrt(mu / height) - V3.Cross(axis * spin, p), east = V3.Cross(axis * Math.Sign(spin), up).Unit, north = pole.Off(up).Unit;      // pole: towards the north pole. KSP's axes are mirrored, so it can't be worked out from the spin
            double h = Math.Atan2(V3.Dot(v, east), V3.Dot(v, north)) * 57.29578; return (h + 360) % 360;
        }
    }
}
