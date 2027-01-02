// The planet, its moon and the paths between them. Plain maths, no KSP.
// KSP pulls a ship towards one world at a time: inside a moon's sphere of influence only the moon counts, outside it only the
// planet. These sums do the same, so they say exactly where the game will take a coasting ship. The real Moon's pull doesn't stop
// at an edge like that, so don't use them for a real flight. With Principia in the game every world pulls all the time: then Moon.real is
// set, and the paths come from Heavens.cs.
// Lambert's problem and the vectors come from starship-refuel/src/Meet.cs and Dock.cs, used unchanged.
// Metres, seconds, radians. One set of axes that never turns, with the planet or the moon in the middle.
using System;
using StarshipRefuel;

namespace StarshipTrip
{
    /// A moon on its own fixed orbit round the planet.
    public class Moon
    {
        public double mu; // m3/s2
        public double radius; // m
        public double edge; // m, where its pull takes over
        public double low; // m above the ground, the orbit to end in
        public double pass = 1e5; // m above the ground, how near a flyby comes
        public V3 r0, v0; // m and m/s from the planet, at the time t0
        public double t0; // s
        public Heavens real; // all worlds pull at once (Principia). null: KSP's own gravity

        /// m above the ground for a flyby. Nearer costs more speed and lets errors grow more. 2,000 km at the real Moon, else 100 km.
        public static double Pass(double radius)
        {
            return radius < 1e6 ? 1e5 : 2e6;
        }

        public void At(double planet, double t, out V3 r, out V3 v)
        {
            if (real != null)
            {
                real.Moon(t, out r, out v);
                return;
            }
            r = r0;
            v = v0;
            Conic.Coast(planet, ref r, ref v, t - t0);
        }
    }

    public class World
    {
        public const double Big = 3e6; // m: larger planets are taken for the real Earth
        public double mu; // m3/s2
        public double radius; // m
        public double park; // m above the ground, the orbit to come back to
        public double floor; // m above the ground, lowest a path may pass: the top of the air and a bit
        public V3 axis = new V3(0, 0, 1); // the planet's north
        public double tilt; // rad between the equator and the orbit to come back to
        public Moon moon;
        public Belly belly; // null: no braking in the air, only on the engines

        /// Brakes in the air from now on, or on the engines again when there is no belly.
        public void Use(Belly b, double orbit)
        {
            belly = b;
            park = b != null ? b.park : orbit;
        }

        /// m/s to come home with from the moon on the textbook path: what the engines burn at the planet.
        public double Stop()
        {
            double r = radius + park, fast = Conic.Fast(mu, r, -2 * mu / (r + moon.r0.Mag));
            return belly != null ? belly.Cost(r, fast) : fast - Conic.Round(mu, r);
        }

        /// The tilt there really can be: a path from the moon can't be flatter than the moon's own orbit.
        public double Lean
        {
            get { return Math.Max(tilt, V3.Cross(moon.r0, moon.v0).Angle(axis) + .009); }
        }
    }

    /// Where the ship is. Axes as above, the middle is the moon's when atMoon, else the planet's.
    public struct State
    {
        public bool atMoon;
        public double t; // s
        public V3 r, v; // m, m/s

        public State After(World w, double seconds)
        {
            State s = this;
            if (w.moon.real != null)
                return w.moon.real.After(s, seconds);
            Conic.Coast(atMoon ? w.moon.mu : w.mu, ref s.r, ref s.v, seconds);
            s.t = t + seconds;
            return s;
        }

        public State Push(V3 change)
        {
            State s = this;
            s.v = v + change;
            return s;
        }
    }

    /// One orbit round one world: places, times and heights.
    public static class Conic
    {
        const int Steps = 80;

        static void Stumpff(double z, out double c, out double s)
        {
            double q = Math.Sqrt(Math.Abs(z));
            if (q < 1e-3)
            {
                c = .5 - z / 24;
                s = 1 / 6.0 - z / 120;
                return;
            }
            c = z > 0 ? (1 - Math.Cos(q)) / z : (Math.Cosh(q) - 1) / -z;
            s = z > 0 ? (q - Math.Sin(q)) / (q * z) : (Math.Sinh(q) - q) / (q * -z);
        }

        /// Where a coasting ship is t seconds on (universal variables). The same sums as Orbits.Coast in Meet.cs, which is meant for
        /// nearly round orbits and can run away on long thin ones. Here each step stays between two bounds, so it can't.
        public static void Coast(double mu, ref V3 r, ref V3 v, double t)
        {
            double r0 = r.Mag, root = Math.Sqrt(mu), slope = V3.Dot(r, v) / root, al = 2 / r0 - V3.Dot(v, v) / mu, c, s;
            if (al > 0)
            {
                double turn = 2 * Math.PI / (root * Math.Pow(al, 1.5));
                t -= turn * Math.Round(t / turn);
            }
            double side = t < 0 ? -1 : 1, from = 0, to = al > 0 ? 2.1 * Math.PI / Math.Sqrt(al) : 0;
            if (al <= 0)
                to = Bound(side, r0, slope, al, root * Math.Abs(t));
            double x = al > 0 ? root * Math.Abs(t) * al : to / 2;
            for (int i = 0; i < Steps; i++)
            {
                double off = Reach(side * x, r0, slope, al, out c, out s) * side - root * Math.Abs(t), now = Away(side * x, r0, slope, al, c, s);
                if (off > 0)
                    to = x;
                else
                    from = x;
                double next = x - off / now;
                if (!(next >= from && next <= to))
                    next = (from + to) / 2;
                double step = Math.Abs(next - x);
                x = next;
                if (step <= 1e-13 * Math.Abs(x) + 1e-12)
                    break;
            }
            x *= side;
            Stumpff(al * x * x, out c, out s);
            double f = 1 - x * x / r0 * c, g = t - x * x * x * s / root;
            V3 q = r * f + v * g;
            double far = q.Mag, fd = root / (far * r0) * (al * x * x * x * s - x), gd = 1 - x * x / far * c;
            v = r * fd + v * gd;
            r = q;
        }

        /// An x that is surely far enough on an open path.
        static double Bound(double side, double r0, double slope, double al, double want)
        {
            double to = Math.Sqrt(r0) / 8, c, s;
            for (int i = 0; i < Steps && Reach(side * to, r0, slope, al, out c, out s) * side < want; i++)
                to *= 2;
            return to;
        }

        /// root(mu) times the time that belongs to x.
        static double Reach(double x, double r0, double slope, double al, out double c, out double s)
        {
            Stumpff(al * x * x, out c, out s);
            return slope * x * x * c + (1 - al * r0) * x * x * x * s + r0 * x;
        }

        /// The distance from the middle at x, which is how fast Reach grows.
        static double Away(double x, double r0, double slope, double al, double c, double s)
        {
            double z = al * x * x;
            return Math.Max(1, slope * x * (1 - z * s) + (1 - al * r0) * x * x * c + r0);
        }

        /// Half the length of the orbit, m. Below zero when the ship is leaving for good.
        public static double Half(double mu, V3 r, V3 v)
        {
            return 1 / (2 / r.Mag - V3.Dot(v, v) / mu);
        }

        static double Stretch(double mu, V3 r, V3 v)
        {
            return (V3.Cross(v, V3.Cross(r, v)) * (1 / mu) - r.Unit).Mag;
        }

        /// s since the lowest point (Kepler's equation); below zero on the way down. side: +1 rising, -1 falling.
        static double Since(double mu, double half, double stretch, double r, double side)
        {
            double n = Math.Sqrt(mu / Math.Abs(half * half * half));
            double c = (1 - r / half) / Math.Max(1e-12, stretch);
            if (half > 0)
            {
                double e = Math.Acos(Math.Max(-1, Math.Min(1, c)));
                return side * (e - stretch * Math.Sin(e)) / n;
            }
            double s = Math.Sqrt(Math.Max(0, c * c - 1));
            return side * (stretch * s - Math.Log(s + Math.Max(1, c))) / n;
        }

        /// s until the lowest point: the next one of a closed orbit, the only one of an open one (below zero when it has passed).
        public static double ToLow(double mu, V3 r, V3 v)
        {
            double half = Half(mu, r, v);
            double since = Since(mu, half, Stretch(mu, r, v), r.Mag, V3.Dot(r, v) < 0 ? -1 : 1);
            return since > 0 && half > 0 ? 2 * Math.PI * Math.Sqrt(half * half * half / mu) - since : -since;
        }

        /// s until the ship rises through this distance, NaN when it never does.
        public static double ToRise(double mu, V3 r, V3 v, double distance)
        {
            double half = Half(mu, r, v), stretch = Stretch(mu, r, v);
            if (half > 0 && half * (1 + stretch) < distance)
                return double.NaN;
            return Since(mu, half, stretch, distance, 1) - Since(mu, half, stretch, r.Mag, V3.Dot(r, v) < 0 ? -1 : 1);
        }

        public static double Round(double mu, double r)
        {
            return Math.Sqrt(mu / r);
        }

        /// m/s at distance r on a path that is still this fast (squared) when it has left for good.
        public static double Fast(double mu, double r, double left2)
        {
            return Math.Sqrt(Math.Max(0, left2 + 2 * mu / r));
        }
    }

    /// Where a coasting ship goes next.
    public static class Path
    {
        const int Most = 600; // steps, so that the search always ends
        const double Near = 1; // m from the edge that is near enough
        const double Leaving = 40 * 86400; // s, the longest way out of the moon's pull

        /// The ship just before its lowest point round this world. In KSP's gravity any point of the path tells the same, so there it stays.
        public static State Lowest(World w, State s)
        {
            return w.moon.real != null ? w.moon.real.Lowest(s) : s;
        }

        /// The state at the moment a ship round the planet reaches the moon's pull. false: it doesn't within that many seconds.
        public static bool Enter(World w, State s, double within, out State at)
        {
            at = s;
            if (w.moon.real != null)
                return w.moon.real.Cross(s, within, w.moon.edge, out at);
            double t = 0;
            for (int i = 0; i < Most && t < within; i++)
            {
                V3 m, u;
                State p = s.After(w, t);
                w.moon.At(w.mu, p.t, out m, out u);
                V3 r = p.r - m, v = p.v - u;
                double gap = r.Mag - w.moon.edge, closing = -V3.Dot(r.Unit, v);
                if (gap < Near)
                {
                    at = new State { atMoon = true, t = p.t, r = r, v = v };
                    return closing > 0;
                }
                // the last stretch goes by the closing speed; before it, never further than the two could come together
                double most = p.v.Mag + u.Mag + 1;
                t += closing > 1 && gap < .01 * w.moon.edge ? gap / closing : Math.Max(.01, gap / most);
            }
            return false;
        }

        /// The state at the moment a ship round the moon leaves its pull. false: it never does.
        public static bool Leave(World w, State s, out State at)
        {
            at = s;
            if (w.moon.real != null)
                return w.moon.real.Cross(s, Leaving, w.moon.edge, out at);
            double wait = Conic.ToRise(w.moon.mu, s.r, s.v, w.moon.edge);
            if (double.IsNaN(wait))
                return false;
            State p = s.After(w, wait);
            V3 m, u;
            w.moon.At(w.mu, p.t, out m, out u);
            at = new State { atMoon = false, t = p.t, r = p.r + m, v = p.v + u };
            return true;
        }

        /// How far off a path to the moon is, m, in the plane across its arrival (real missions aim the same way, at the "B-plane").
        /// first: too near (-) or too far (+) from the moon's centre. second: to the side. null: it misses the moon's pull.
        /// The target is a low point at the right height, passing ahead of the moon, where its pull slows the ship down and doesn't fling it away.
        /// by: s, game time. Meeting the moon later than that, after another round, doesn't count.
        public static double[] MoonMiss(World w, State s, double by)
        {
            State m;
            return MoonMiss(w, s, by, w.moon.low, out m);
        }

        /// The same for any height. at: the ship as the moon's pull takes over.
        public static double[] MoonMiss(World w, State s, double by, double height, out State at)
        {
            State m = s;
            bool meets = s.atMoon || Enter(w, s, by - s.t, out m);
            at = m;
            if (!meets)
                return null;
            m = Lowest(w, m);
            double left2 = V3.Dot(m.v, m.v) - 2 * w.moon.mu / m.r.Mag;
            if (left2 <= 0)
                return null;
            // the direction it came from, from the shape of the path
            V3 h = V3.Cross(m.r, m.v), e = V3.Cross(m.v, h) * (1 / w.moon.mu) - m.r.Unit;
            double k = e.Mag;
            V3 along = e.Unit, side = V3.Cross(h, e).Unit;
            V3 go = (along * (1 / k) + side * Math.Sqrt(Math.Max(0, 1 - 1 / (k * k)))).Unit;
            V3 b = V3.Cross(go, h) * (1 / Math.Sqrt(left2));
            double low = w.moon.radius + height, want = low * Math.Sqrt(1 + 2 * w.moon.mu / (low * left2));
            V3 north = V3.Cross(w.moon.r0, w.moon.v0).Unit;
            V3 ahead = -V3.Cross(go, north).Unit, over = V3.Cross(go, ahead);
            return new[] { V3.Dot(b, ahead) - want, V3.Dot(b, over) };
        }

        /// How far off a flyby is, m: the path that swings past the moon and then falls home by itself. first: too low (-) or too high (+)
        /// at the planet. second and third: where it passes the moon, as above.
        /// The first goes by the turning force of the path, which changes evenly and tells falling home eastwards from westwards.
        public static double[] SwingMiss(World w, State s, double by)
        {
            State m, p;
            double[] past = MoonMiss(w, s, by, w.moon.pass, out m);
            if (past == null || !Leave(w, m, out p))
                return null;
            p = Lowest(w, p);
            double want = w.radius + w.park, side = V3.Dot(V3.Cross(p.r, p.v), V3.Cross(w.moon.r0, w.moon.v0)) < 0 ? -1 : 1;
            return new[] { side * Math.Sqrt(Orbits.Low(w.mu, p.r, p.v) * want) - want, past[0], past[1] };
        }

        /// How far off a path home is, m. first: too low (-) or too high (+) at the planet. second: the tilt of the orbit, as metres
        /// along the way. null: it never leaves the moon.
        public static double[] HomeMiss(World w, State s)
        {
            State p = s;
            if (s.atMoon && !Leave(w, s, out p))
                return null;
            p = Lowest(w, p);
            double low = w.radius + w.park;
            V3 h = V3.Cross(p.r, p.v);
            return new[] { Orbits.Low(w.mu, p.r, p.v) - low, (h.Angle(w.axis) - w.Lean) * low };
        }
    }

    /// The smallest change of speed that puts a path right.
    public static class Aim
    {
        const double Nudge = .02; // m/s, to see which way the path moves
        public const double Fine = .0005; // m/s, the same for a flyby, where a little moves it a lot
        const double Good = 30; // m
        const int Tries = 14;

        /// miss: one, two or three numbers that should be zero, or null. The answer is in change, m/s. only: how many of the numbers count.
        public static bool Fix(Func<State, double[]> miss, State s, int only, out V3 change, double nudge = Nudge)
        {
            change = new V3(0, 0, 0);
            double[] now = miss(s);
            for (int i = 0; i < Tries && now != null; i++)
            {
                double off = Size(now, only);
                if (off < Good)
                    return true;
                V3 step;
                if (!Step(miss, s.Push(change), now, only, nudge, out step))
                    return false;
                // a step that makes it worse is halved
                double share = 1;
                double[] next = null;
                for (int j = 0; j < 8; j++)
                {
                    next = miss(s.Push(change + step * share));
                    if (next != null && Size(next, only) < off)
                        break;
                    share /= 2;
                }
                if (next == null || Size(next, only) >= off)
                    return off < 50 * Good;
                change = change + step * share;
                now = next;
            }
            return now != null && Size(now, only) < 50 * Good;
        }

        static double Size(double[] m, int only)
        {
            return only == 1 ? Math.Abs(m[0]) : Math.Sqrt(m[0] * m[0] + m[1] * m[1] + (only == 3 ? m[2] * m[2] : 0));
        }

        /// The step for three numbers: one answer, or none when they don't depend on the speed in three different ways.
        static bool Whole(Func<State, double[]> miss, State s, double[] now, out V3 step)
        {
            step = new V3(0, 0, 0);
            double[] x = miss(s.Push(new V3(Fine, 0, 0))), y = miss(s.Push(new V3(0, Fine, 0))), z = miss(s.Push(new V3(0, 0, Fine)));
            if (x == null || y == null || z == null)
                return false;
            V3[] a = new V3[3];
            for (int i = 0; i < 3; i++)
                a[i] = new V3(x[i] - now[i], y[i] - now[i], z[i] - now[i]) * (1 / Fine);
            V3 bc = V3.Cross(a[1], a[2]), ca = V3.Cross(a[2], a[0]), ab = V3.Cross(a[0], a[1]);
            double d = V3.Dot(a[0], bc);
            if (Math.Abs(d) <= 1e-7 * a[0].Mag * a[1].Mag * a[2].Mag)
                return false;
            step = (bc * now[0] + ca * now[1] + ab * now[2]) * (-1 / d);
            return true;
        }

        static bool Step(Func<State, double[]> miss, State s, double[] now, int only, double nudge, out V3 step)
        {
            if (only == 3)
                return Whole(miss, s, now, out step);
            step = new V3(0, 0, 0);
            double[] x = miss(s.Push(new V3(nudge, 0, 0))), y = miss(s.Push(new V3(0, nudge, 0))), z = miss(s.Push(new V3(0, 0, nudge)));
            if (x == null || y == null || z == null)
                return false;
            V3 a = new V3(x[0] - now[0], y[0] - now[0], z[0] - now[0]) * (1 / nudge);
            double aa = V3.Dot(a, a);
            if (only == 1)
            {
                step = a * (-now[0] / Math.Max(1e-9, aa));
                return aa > 1e-9;
            }
            V3 b = new V3(x[1] - now[1], y[1] - now[1], z[1] - now[1]) * (1 / nudge);
            double bb = V3.Dot(b, b), ab = V3.Dot(a, b), d = aa * bb - ab * ab;
            if (d <= 1e-12 * aa * bb)
                return false;
            step = a * ((-now[0] * bb + now[1] * ab) / d) + b * ((-now[1] * aa + now[0] * ab) / d);
            return true;
        }
    }
}
