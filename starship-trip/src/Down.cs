// Coming home by dips into the air, as a part of the trip: when to burn, where to point and until when time may run fast. The
// guidance itself is starship-mod/src/autopilot/Dips.cs, used unchanged. Plain maths, no KSP.
// Only for a Starship with tiles and flaps. The Moon lander has neither, so it brakes on its engines.
using System;
using StarshipAutopilot;
using StarshipRefuel;
using Vec = StarshipAutopilot.V3;
using V3 = StarshipRefuel.V3;

namespace StarshipTrip
{
    /// What braking in the air takes: the planet's air, and how hard it may be used.
    public class Belly
    {
        const double Burns = 105; // m/s: the small burns at the far ends and the last one, with some to spare
        public StarshipAutopilot.World sky; // in the trip's axes
        public double size = 1; // the ship's length over V3's
        public double park; // m, the first nearest point: just above the air
        public double far, end, low; // m: far end after the engines' braking, far end that is enough, near end of the last orbit
        public double heat; // W/cm2
        public double takes; // s from the first near end to the low orbit, in the test flights

        public Belly(StarshipAutopilot.World sky, double size)
        {
            bool big = sky.radius > World.Big;
            this.sky = sky;
            this.size = size;
            park = sky.top + (big ? 2e4 : 1e4);
            far = big ? 2e7 : 3e6;
            end = sky.top + (big ? 1.1e5 : 2e4);
            low = sky.top + (big ? 6e4 : 1e4);
            heat = big ? 20 : 14.5;
            takes = big ? 2.5 * 86400 : 6 * 3600;
        }

        /// m/s the engines burn in all, for a ship that is this fast at its nearest point. m, m/s.
        public double Cost(double r, double speed)
        {
            return Math.Max(0, speed - Math.Sqrt(2 * sky.mu * (1 / r - 1 / (r + sky.radius + far)))) + Burns;
        }

        /// Whether an orbit with these ends, heights in m, is one between two dips.
        public bool Amid(double lowest, double highest)
        {
            return highest > 1.5 * end && highest < 1.1 * far && lowest > .3 * sky.top && lowest < 1.1 * park;
        }

        public Dips Start()
        {
            return new Dips(sky) { size = size, firstHigh = far, endHigh = end, endLow = low, heatMost = heat };
        }
    }

    public class Down
    {
        const double Turn = 150; // s to turn the ship before something happens
        const double Level = .1; // rad from where it should point: then time may run up to 4 times as fast in the air
        const double Right = .05; // rad from where it should point that counts as turned
        readonly Belly b;
        readonly Dips d;
        public double next, high, low; // s, game time of what comes next. m, heights of the orbit's ends
        public double hot; // share of its limit, the hottest part
        public double hottest, hardest; // the same, and m/s2, the most so far
        public bool inAir;
        readonly Turned turned = new Turned();
        Dip was;
        bool near; // time has run to shortly before the next step
        double now; // s, game time

        /// real: every world that pulls, in a game where they all do. null: plain KSP.
        public Down(Belly b, Reading a, Heavens real = null)
        {
            this.b = b;
            d = b.Start();
            now = a.s.t;
            if (real != null)
                d.more = (r, seconds) => To(real.Extra(From(r), now + seconds));
            d.most = a.thrust;
            d.Resume(To(a.s.r), To(a.s.v));
        }

        public Dip Phase
        {
            get { return d.phase; }
        }

        public bool Climbing
        {
            get { return d.climb; }
        }

        public int Count
        {
            get { return d.count; }
        }

        public double Taken
        {
            get { return d.saved; }
        }

        /// Real drag over the plan's, as measured.
        public double Drag
        {
            get { return d.kD; }
        }

        public double Left
        {
            get { return d.left; }
        }

        /// The heat it plans with now, W/cm2. It goes down when a part got too hot.
        public double Heat
        {
            get { return d.heatMost; }
        }

        static Vec To(V3 a)
        {
            return new Vec(a.x, a.y, a.z);
        }

        static V3 From(Vec a)
        {
            return new V3(a.x, a.y, a.z);
        }

        public Order Step(Reading a, double dt)
        {
            V3 r = a.s.r, v = a.s.v;
            now = a.s.t;
            inAir = r.Mag < b.sky.radius + b.sky.top;
            d.most = Math.Min(a.thrust, Guide.Hard * a.mass);
            d.hot = hot = a.hot;
            if (inAir)
            {
                hottest = Math.Max(hottest, a.hot);
                hardest = Math.Max(hardest, a.slow);
            }
            DipOrder o = d.Step(To(r), To(v), a.mass, inAir ? a.slow : 0, dt);
            high = Dips.High(To(r), To(v), b.sky.mu) - b.sky.radius;
            low = Dips.Low(To(r), To(v), b.sky.mu) - b.sky.radius;
            Order q = new Order { point = true, aim = From(o.nose), belly = From(o.belly), push = o.push / a.mass };
            next = Next(a);
            q.brisk = inAir && d.phase == Dip.In && !d.climb && a.nose.Angle(q.aim) < Level && a.belly.Angle(q.belly) < Level;
            q.free = d.phase != Dip.Trim && d.phase != Dip.Raise && !inAir ? Free(a, q) : 0;
            return q;
        }

        /// Until when time may run fast. Where the ship has to point changes along the orbit, so it first stops in time to turn, and then,
        /// pointing right, shortly before the next step.
        double Free(Reading a, Order q)
        {
            if (d.phase != was)
            {
                was = d.phase;
                near = false;
                turned.Again();
            }
            near |= a.s.t >= next - Turn;
            if (!near)
                return next - Turn;
            return turned.Free(a, Math.Max(a.nose.Angle(q.aim), q.belly.Mag > .5 ? a.belly.Angle(q.belly) : 0), Right, next);
        }

        /// When the next thing happens: the braking, the far end, the top of the air, or the end of this dip.
        double Next(Reading a)
        {
            V3 r = a.s.r, v = a.s.v;
            double mu = b.sky.mu, low = Conic.ToLow(mu, r, v), half = Conic.Half(mu, r, v);
            if (d.phase == Dip.Arrive)
                return a.s.t + low - Guide.Ahead(a, b.Cost(b.sky.radius + b.park, Conic.Fast(mu, b.sky.radius + b.park, -mu / half)));
            if (half <= 0 || d.phase != Dip.Out && d.phase != Dip.In)
                return a.s.t;
            double turn = 2 * Math.PI * Math.Sqrt(half * half * half / mu);
            bool up = V3.Dot(r, v) > 0;
            if (d.phase == Dip.Out)
                return up ? a.s.t + low - turn / 2 : a.s.t;
            double edge = b.sky.radius + b.sky.top, rise = Conic.ToRise(mu, r, v, edge);
            if (double.IsNaN(rise))
                return a.s.t;
            // the way through the air takes as long down to the lowest point as up from it
            double wide = rise + (up ? turn - low : -low);
            return a.s.t + (inAir ? rise : low - wide);
        }
    }
}
