// HeatMath: real re-entry heat at a few points on each part. Our own code. No KSP or Unity in here, so that src/heattest.sh can test it
// outside the game and so that it can run on another processor thread.
// At every point: heating by Sutton and Graves's formula (published), glow back to space, and heat soaking through the tile into the steel.
// The same sums as the web page "Starship heat shield", which works them out for all 17,343 tiles.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace StarshipV3
{
    /// What the air does to the ship now. The direction of motion is in the part's frame: toward the belly, to the nose, to the side.
    public struct HeatAir
    {
        public double speed, density, outside; // m/s, kg/m3, K
        public double belly, along, side;
    }

    /// One point: a stack of tile on steel, or bare steel.
    public sealed class HeatPoint
    {
        // published for the Shuttle's LI-900 tile (NASA TPSX): glow, weight, heat capacity, melting. Starship's own are secret
        public const double Sigma = 5.670e-8, Glow = .88, TileWeight = 144.2, TileHeat = 628, TileMelts = 1978, TileSoft = 1644;
        public const double Sutton = 1.7415e-4; // published: Sutton and Graves's constant for air
        // The formula counts all the heat of split air joining again on the skin. The Shuttle's glassy tile coating let less of it happen:
        // 34 to 40 % less heat near the nose, 25 % further back (computed by NASA for STS-2 to 5, ntrs.nasa.gov/citations/19840002085)
        public const double Coating = .75;
        public const double Thick = .05; // m, estimate
        public const double SteelGlow = .7, SteelThick = .00397, SteelWeight = 7900, SteelHeat = 500, SteelMelts = 1670; // 304 steel; the glow is an estimate
        public const double Lee = .02, Turn = 1.2; // estimates: heat reaching a side that faces away, and how fast it falls as a tile turns
        public const double Link = 10; // W/m2K from the hull's steel to everything behind it, estimate
        const int N = 12; // layers of tile
        const double Steel = SteelThick * SteelWeight * SteelHeat;

        public readonly double along, belly, side; // the way the surface faces
        public readonly double factor; // share of the heating of a ball of 1 m radius when the air meets it head on
        public readonly double weight; // share of the part's surface it speaks for
        public readonly bool tiled;
        public bool gone; // the tile melted: bare steel from here on
        readonly double[] T = new double[N + 1], a = new double[N + 1], b = new double[N + 1], c = new double[N + 1], d = new double[N + 1];
        public double heating, into; // W/m2 now: from the air, and into the part behind the steel

        public HeatPoint(double along, double belly, double side, double factor, double weight, bool tiled)
        {
            this.along = along;
            this.belly = belly;
            this.side = side;
            this.factor = factor;
            this.weight = weight;
            this.tiled = tiled;
            Start(290, 290);
        }

        public double Skin { get { return Tile ? T[0] : T[N]; } }
        public double Wall { get { return T[N]; } }
        public double Limit { get { return Tile ? TileMelts : SteelMelts; } }
        bool Tile { get { return tiled && !gone; } }

        public void Start(double skin, double inside)
        {
            for (int i = 0; i <= N; i++)
                T[i] = Tile ? skin + (inside - skin) * i / N : skin;
        }

        public double Share(HeatAir air)
        {
            double s = Math.Max(0, along * air.along + belly * air.belly + side * air.side);
            return factor * (Lee + (1 - Lee) * Math.Pow(s, Turn));
        }

        static double Conduct(double t) { double k = t / 1000; return .035 + .04 * k * k * k; } // W/mK, estimate through NASA's .048 at room temperature
        static double Capacity(double t) { return t < 294 ? TileHeat : TileHeat + 640 * (1 - Math.Exp(-(t - 294) / 350)); }

        /// Moves the point on by dt seconds. Solved for the end of the step, so a long step stays steady. The glow goes with the fourth power of the
        /// temperature: it is replaced by a straight line at a guess, and solved again with a better guess until the two agree (Newton's method).
        public void Step(HeatAir air, double inside, double dt)
        {
            double V = air.speed, energy = V * V / 2 + 2.2e5; // J/kg over air at 0 K
            heating = (Tile ? Coating : 1) * Sutton * Math.Sqrt(Math.Max(0, air.density)) * V * V * V * Share(air);
            double back = heating * 1100 / energy; // hot skin takes less heat
            // slow in thick air the formula no longer fits: air flowing along a plate of 5 m, a textbook formula
            double slow = Math.Min(1, Math.Max(0, (900 - V) / 300)), h = slow * 120 * Math.Pow(Math.Max(0, air.density) * V / 98, .8);
            double from = air.outside + .9 * V * V / 2010, hot = heating * (1 - slow);
            back *= 1 - slow;
            double glow = (Tile ? Glow : SteelGlow) * Sigma, sky = 250.0 * 250 * 250 * 250, skin = Skin;
            double guess = skin;
            for (int again = 0; again < 20; again++)
            {
                double slope = 4 * glow * guess * guess * guess + back + h, gain = hot + glow * (3 * guess * guess * guess * guess + sky) + h * from;
                double found = Tile ? Soak(slope, gain, inside, dt) : (Steel / dt * T[N] + gain + Link * inside) / (Steel / dt + slope + Link);
                if (!Tile)
                    d[N] = found;
                bool done = Math.Abs(found - guess) < .5;
                guess = found;
                if (done)
                    break;
            }
            if (Tile)
                Array.Copy(d, T, N + 1);
            else
                T[N] = d[N];
            into = Link * (T[N] - inside);
            if (Tile && T[0] > TileMelts)
                gone = true;
        }

        /// The heat equation through the tile and the steel for one step, backward in time. Leaves the new temperatures in d and returns the skin's.
        double Soak(double slope, double gain, double inside, double dt)
        {
            double dx = Thick / N, half = TileWeight * dx / 2 / dt, next = Conduct((T[0] + T[1]) / 2) / dx, last, c0 = half * Capacity(T[0]);
            b[0] = c0 + next + slope;
            c[0] = -next;
            d[0] = c0 * T[0] + gain;
            for (int j = 1; j < N; j++)
            {
                last = next;
                next = Conduct((T[j] + T[j + 1]) / 2) / dx;
                double cj = 2 * half * Capacity(T[j]);
                a[j] = -last;
                c[j] = -next;
                b[j] = cj + last + next;
                d[j] = cj * T[j];
            }
            double cn = Steel / dt + half * Capacity(T[N]);
            a[N] = -next;
            b[N] = cn + next + Link;
            d[N] = cn * T[N] + Link * inside;
            for (int j = 1; j <= N; j++)
            {
                double m = a[j] / b[j - 1];
                b[j] -= m * c[j - 1];
                d[j] -= m * d[j - 1];
            }
            d[N] /= b[N];
            for (int j = N - 1; j >= 0; j--)
                d[j] = (d[j] - c[j] * d[j + 1]) / b[j];
            return d[0];
        }
    }

    /// The answer for one part. Never changed after it is made, so two threads can share it.
    public sealed class HeatResult
    {
        public double skin = 290, limit = HeatPoint.TileMelts; // K, at the point closest to its limit
        public double average = 290, wall = 290; // K, over the whole surface, and the hottest steel under the tiles
        public double into; // W/m2, average, into the part
        public double heating; // W/m2, the most at any point
        public int point, lost; // which point is closest to its limit, and how many tiles are gone
    }

    /// The points of one part.
    public sealed class HeatSkin
    {
        const double Longest = .1; // s, a step
        public readonly HeatPoint[] points;
        public HeatSkin(HeatPoint[] points) { this.points = points; }

        /// Six numbers for a point: the way it faces (along the ship, toward the belly, to the side), factor, weight, and 1 for a tile or 0 for bare steel.
        public static HeatSkin Parse(string text)
        {
            string[] p = (text ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            const int Each = 6;
            if (p.Length == 0 || p.Length % Each != 0)
                return null;
            var v = new double[p.Length];
            for (int i = 0; i < p.Length; i++)
                if (!double.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]))
                    return null;
            var o = new List<HeatPoint>();
            for (int i = 0; i < v.Length; i += Each)
                o.Add(new HeatPoint(v[i], v[i + 1], v[i + 2], v[i + 3], v[i + 4], v[i + 5] > .5));
            return new HeatSkin(o.ToArray());
        }

        public void Start(double skin, double inside)
        {
            foreach (HeatPoint p in points)
                p.Start(skin, inside);
        }

        public HeatResult Step(HeatAir air, double inside, double dt)
        {
            int n = Math.Max(1, (int)Math.Ceiling(dt / Longest));
            var o = new HeatResult { average = 0, wall = 0 };
            double most = -1;
            for (int i = 0; i < points.Length; i++)
            {
                HeatPoint p = points[i];
                double into = 0;
                for (int k = 0; k < n; k++)
                {
                    p.Step(air, inside, dt / n);
                    into += p.into / n;
                }
                double skin = p.Skin, share = skin / p.Limit;
                if (double.IsNaN(skin) || double.IsInfinity(skin))
                    throw new ArithmeticException("no temperature at point " + i);
                o.average += p.weight * skin;
                o.into += p.weight * into;
                o.wall = Math.Max(o.wall, p.Wall);
                o.heating = Math.Max(o.heating, p.heating);
                if (p.gone)
                    o.lost++;
                if (share <= most)
                    continue;
                most = share;
                o.skin = skin;
                o.limit = p.Limit;
                o.point = i;
            }
            return o;
        }
    }

    /// Runs a part's sums on another processor thread. The game's own thread hands over the air and picks up the last answer; it never waits.
    public sealed class HeatWorker
    {
        readonly HeatSkin skin;
        HeatAir air;
        double inside, dt, owed;
        int busy; // 1 while the other thread has the points
        HeatResult last;
        Exception wrong;

        public HeatWorker(HeatSkin skin, double top, double inside)
        {
            this.skin = skin;
            skin.Start(top, inside);
            last = new HeatResult { skin = top, average = top, wall = inside };
        }

        public HeatResult Last { get { return Volatile.Read(ref last); } }
        public Exception Wrong { get { return Volatile.Read(ref wrong); } }
        public bool Busy { get { return Volatile.Read(ref busy) != 0; } }

        /// Time the other thread couldn't take yet is kept and added to its next step.
        public void Next(HeatAir now, double inside, double dt)
        {
            owed += dt;
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0)
                return;
            air = now;
            this.inside = inside;
            this.dt = owed;
            owed = 0;
            ThreadPool.QueueUserWorkItem(Work);
        }

        void Work(object nothing)
        {
            try
            {
                Volatile.Write(ref last, skin.Step(air, inside, dt));
            }
            catch (Exception e)
            {
                Volatile.Write(ref wrong, e);
            }
            finally
            {
                Volatile.Write(ref busy, 0);
            }
        }
    }
}
