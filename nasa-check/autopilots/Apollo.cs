// The Apollo lunar module's landing guidance, written by us from NASA's published papers. No NASA code is copied.
//   Law: A. R. Klumpp, "Apollo Lunar Descent Guidance", R-695 (1971): equations 7, 11 and 12.
//   Targets, times and gains: the Luminary 099 pad loads of Apollo 11 (Luminary99PadLoads.pdf).
// P63 brakes, P64 comes in so that the crew can see the place, P66 holds a sinking speed and stops moving sideways.
// Ours, not NASA's: how the crew works the P66 switch, when to start the engine, and how the engine's push is measured.
using System;

namespace StarshipMoon
{
    /// Where the curve ends at time zero, in metres and seconds. x is up, z is ahead; there is no sideways part.
    public struct Target
    {
        public double x, z, vx, vz, ax, az, jz;
        public double end; // s before time zero at which the next program takes over
        public double guess; // s, the first guess of the time left
    }

    public class Apollo
    {
        const double Foot = .3048;
        const double Lead = 2.2; // s, LEADTIME: the order takes effect this much later
        const double Cycle = 2; // s between two sums
        const double Tau = 1.5; // s, TAUROD: how fast P66 corrects the sinking speed
        const double Slide = 5; // s, how fast P66 takes off speed along the ground
        const double LeanMost = 20 * Math.PI / 180; // P66 never leans further
        const double Fixed = .927, Recover = .57, Top = .65, Least = .11; // the descent engine's allowed throttle settings
        public const double Small = 100; // m: a Starship changes to its landing engines here, for both autopilots

        public int program = 62; // 62 waits, then 63, 64, 66
        public double left; // s to the end of the curve, negative
        public double down, along, high, off;
        public bool eagle; // the engine can't run between 65 and 92.7 %
        public double ignite; // m from the spot where braking starts
        public Target brake = Braking(), approach = Approach();
        readonly Moon w;
        double next = -1; // time of the next sum
        double share = 1; // measured push over ordered push
        bool flat = true; // the engine is at its fixed setting
        V3 want; // the wanted push, m/s2
        double sink = 1.5; // m/s, set by the crew's switch

        public Apollo(Moon w, double ignite)
        {
            this.w = w;
            this.ignite = ignite;
        }

        public static Target Braking()
        {
            return new Target
            {
                x = 171.835 * Foot, z = -10678.596 * Foot, vx = -105.876 * Foot, vz = -1.04 * Foot,
                ax = .6241 * Foot, az = -9.1044 * Foot, jz = -.01882677 * Foot, end = 62, guess = -900,
            };
        }

        public static Target Approach()
        {
            return new Target
            {
                x = 111.085 * Foot, z = -26.794 * Foot, vx = -4.993 * Foot, vz = .248 * Foot,
                ax = -.2624 * Foot, az = -.512 * Foot, jz = .00180772 * Foot, end = 12, guess = -200,
            };
        }

        /// The time left: the root of equation 12, by Newton's method from the last answer.
        static double Time(Target g, double z, double vz, double t)
        {
            for (int i = 0; i < 20; i++)
            {
                double b = 18 * g.vz + 6 * vz;
                double f = ((g.jz * t + 6 * g.az) * t + b) * t + 24 * (g.z - z);
                double step = f / ((3 * g.jz * t + 12 * g.az) * t + b);
                t -= step;
                if (Math.Abs(step) < 1e-6)
                    break;
            }
            return t;
        }

        /// The curve of fourth degree from here to the target, and its acceleration a lead time from now (equation 11).
        static double Along(double r, double v, double to, double vTo, double aTo, double t)
        {
            double p = Math.Min(t + Lead, 0);
            double m = (r - to - vTo * t - aTo * t * t / 2) / (t * t * t), n = (v - vTo - aTo * t) / (t * t);
            // m = j/6 + s t/24 and n = j/2 + s t/6
            double st = 24 * (n - 3 * m), j = 2 * (n - st / 6);
            return aTo + j * p + st / t * p * p / 2;
        }

        public Order Step(Ship s, double pushed)
        {
            V3 x = s.site.Unit, soles = s.r - s.r.Unit * s.feet, d = soles - s.site;
            V3 v = s.v - V3.Cross(w.spin, s.r), z = (d * -1).Off(x).Unit, up = s.r.Unit;
            V3 flatV = v.Off(up);
            if (program >= 64 && V3.Dot(flatV, ahead) < 0 || d.Off(x).Mag < 30)
                z = ahead;
            ahead = z;
            V3 y = V3.Cross(z, x);
            down = -V3.Dot(v, up);
            along = flatV.Mag;
            off = s.r.Unit.Angle(x) * s.site.Mag;
            high = s.above < 2000 ? s.above : soles.Mag - s.site.Mag;
            if (program == 62)
            {
                if (off > ignite)
                    return new Order { nose = flatV.Unit * -1, wait = Math.Max(0, (off - ignite) / along - 60) };
                program = 63;
                left = brake.guess;
            }
            if (s.time >= next)
            {
                next = s.time + (program == 66 ? 1 : Cycle);
                double height = s.above < 2000 ? s.above : V3.Dot(d, x);
                Sum(s, height, V3.Dot(d, z), V3.Dot(d, y), new V3(V3.Dot(v, x), V3.Dot(v, y), V3.Dot(v, z)), x, y, z, flatV, up);
            }
            return Push(s, pushed);
        }

        V3 ahead = new V3(0, 1, 0);

        void Sum(Ship s, double rx, double rz, double ry, V3 v, V3 x, V3 y, V3 z, V3 flatV, V3 up)
        {
            V3 g = up * -w.G(s.r.Mag);
            if (program < 66)
            {
                Target t = program == 63 ? brake : approach;
                left = Time(t, rz, v.z, left);
                if (left > -t.end)
                {
                    program = program == 63 ? 64 : 66;
                    left = approach.guess;
                    if (program == 64)
                    {
                        left = Time(approach, rz, v.z, left);
                        t = approach;
                    }
                }
                if (program < 66)
                {
                    V3 a = x * Along(rx, v.x, t.x, t.vx, t.ax, left) + y * Along(ry, v.y, 0, 0, 0, left);
                    want = a + z * Along(rz, v.z, t.z, t.vz, t.az, left) - g;
                    return;
                }
            }
            // P66. The crew's switch: 1.5 m/s, and 0.9 m/s (3 feet a second) for the last 10 m
            sink = high < 10 ? .9 : Math.Max(1.5, Math.Min(down, high / 12));
            V3 side = (flatV * (-1 / Slide));
            double lift = w.G(s.r.Mag) + (down - sink) / Tau;
            want = up * Math.Max(.1, lift) + side.Cap(Math.Max(.1, lift) * Math.Tan(LeanMost));
        }

        Order Push(Ship s, double pushed)
        {
            int set = high < Small && !eagle ? 2 : 1;
            Engines e = set == 1 ? s.raptors : s.small;
            double need = want.Mag * s.mass / e.thrust;
            if (pushed > .05 && pushed < 2)
                share += (pushed - share) * .01;
            double set1 = Steer.Limit(need / share, 0, 1);
            if (eagle)
            {
                if (flat && need < Recover)
                    flat = false;
                else if (!flat && need > Top)
                    flat = true;
                set1 = flat ? Fixed : Math.Max(Least, Math.Min(Top, set1));
            }
            return new Order { nose = want.Unit, engines = set, throttle = set1, legs = program > 63 };
        }
    }
}
