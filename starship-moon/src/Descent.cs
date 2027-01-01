// Automatic Moon landing: the guidance itself. Plain maths, no KSP, so the same code flies in the game and in the test
// flights (LandSim.cs). For worlds without air: the Mun, Minmus, the real Moon.
// The shape is Apollo's: brake along the path to a point above the spot, come down upright, then a slow last part.
// The braking curve is Apollo's too (Klumpp, "Apollo lunar descent guidance", 1974, by way of the owner's GEO-VR
// project, src/lander.js): the push that carries the ship to a wanted place and speed in the time left, worked out anew
// at every step. SpaceX has not published how its lander will be flown. All limits below are our own choice.
// Frame: axes that don't turn, origin at the world's centre. Metres, seconds, tonnes, kN, radians.
using System;

namespace StarshipMoon
{
    public struct V3
    {
        public double x, y, z;

        public V3(double a, double b, double c)
        {
            x = a;
            y = b;
            z = c;
        }

        public double Mag
        {
            get { return Math.Sqrt(Dot(this, this)); }
        }

        public V3 Unit
        {
            get { return Mag > 1e-12 ? this * (1 / Mag) : new V3(0, 0, 0); }
        }

        public static V3 operator +(V3 a, V3 b)
        {
            return new V3(a.x + b.x, a.y + b.y, a.z + b.z);
        }

        public static V3 operator -(V3 a, V3 b)
        {
            return new V3(a.x - b.x, a.y - b.y, a.z - b.z);
        }

        public static V3 operator *(V3 a, double k)
        {
            return new V3(a.x * k, a.y * k, a.z * k);
        }

        public static double Dot(V3 a, V3 b)
        {
            return a.x * b.x + a.y * b.y + a.z * b.z;
        }

        public static V3 Cross(V3 a, V3 b)
        {
            return new V3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        }

        /// The part at right angles to the unit vector n.
        public V3 Off(V3 n)
        {
            return this - n * Dot(this, n);
        }

        /// The same direction, no longer than most.
        public V3 Cap(double most)
        {
            return Mag > most ? this * (most / Mag) : this;
        }

        /// Turned about the axis w by |w| radians.
        public V3 Turned(V3 w)
        {
            double a = w.Mag;
            if (a < 1e-15)
                return this;
            V3 n = w.Unit;
            return this * Math.Cos(a) + Cross(n, this) * Math.Sin(a) + n * (Dot(n, this) * (1 - Math.Cos(a)));
        }

        public double Angle(V3 b)
        {
            return Math.Atan2(Cross(this, b).Mag, Dot(this, b));
        }
    }

    /// The world landed on. The ground is asked for by its direction from the centre, as it lies at the start of planning.
    public class Moon
    {
        public double mu; // m3/s2
        public double radius; // m
        public V3 spin; // rad/s: ground at r moves at Cross(spin, r)
        public Func<V3, double> ground; // metres above the radius
        public double over; // m more than needed to stay over the highest ground on the way down; only the test flights use it
        public double top; // no ground is higher than this, metres above the radius

        public double G(double r)
        {
            return mu / (r * r);
        }
    }

    /// One set of engines: together, with nothing in the way.
    public struct Engines
    {
        public double thrust; // kN at full throttle
        public double exhaust; // m/s

        public Engines(double thrust, double exhaust)
        {
            this.thrust = thrust;
            this.exhaust = exhaust;
        }
    }

    /// What the ship knows at one moment.
    public struct Ship
    {
        public double time; // s, any clock that runs on
        public V3 r, v; // m and m/s of the centre of mass
        public V3 nose; // unit
        public V3 site; // where the landing spot is now, m
        public double mass, fuel; // t
        public double feet; // m from the centre of mass down to the soles, standing upright
        public double above; // m of air under the soles, or a huge number if not measured
        public double quick; // rad/s2 the controls can turn it at with the engines off
        public bool legsDown, standing;
        public Engines raptors, small;
    }

    public enum Stage
    {
        Wait, // for the burn that lowers the orbit
        Lower, // that burn
        Coast, // down to where braking starts
        Brake, // along the path, on the Raptors
        Descend, // upright, on the Raptors
        Final, // the last hundred metres, on the landing engines
        Down,
        Failed,
    }

    public struct Order
    {
        public V3 nose; // unit, where to point
        public double throttle; // 0 to 1
        public int engines; // 0 none, 1 Raptors, 2 landing engines
        public bool legs; // lower them
        public double wait; // seconds with nothing to do, for time warp; 0 when busy
        public double burn; // seconds until the engines start; 0 when they run or nothing is planned
    }

    /// A wait for a burn. The ship turns first, because it can't turn in time warp, and then time may run fast until shortly before
    /// the engines start. What is left of the turn then is small.
    public class Turned
    {
        public const double Early = 45; // s before the engines start, where the wait ends. The owner's figure, the same in all our systems
        const double Straight = .05; // rad from the wanted direction that counts as turned
        const double Slow = 120; // s it is given to turn
        const double Later = 150; // s before the engines start, where the wait ends for a ship that couldn't turn in that time
        double since = -1;
        bool yes, tired;

        /// The order for the time until the engines start, left s from now. aim: where the nose has to point then.
        public Order Wait(Ship s, V3 aim, double left)
        {
            since = since < 0 ? s.time : since;
            yes |= s.nose.Angle(aim) < Straight;
            tired |= !yes && s.time > since + Slow;
            double end = yes ? Early : Later;
            return new Order { nose = aim, wait = yes || tired ? Math.Max(0, left - end) : 0, burn = Math.Max(0, left) };
        }
    }

    /// Falling round a world: the exact sums of a two-body orbit.
    public static class Orbit
    {
        /// The height of the lowest point, from the centre.
        public static double Lowest(double mu, V3 r, V3 v)
        {
            double a = Axis(mu, r, v);
            return a * (1 - Shape(mu, r, v).Mag);
        }

        /// The height of the highest point, from the centre. Huge if the path never comes back.
        public static double Highest(double mu, V3 r, V3 v)
        {
            double a = Axis(mu, r, v);
            return a > 0 ? a * (1 + Shape(mu, r, v).Mag) : 1e18;
        }

        /// s until the highest point. Only for closed orbits.
        public static double ToHighest(double mu, V3 r, V3 v)
        {
            double a = Axis(mu, r, v), s = V3.Dot(r, v) / Math.Sqrt(mu * a), c = 1 - r.Mag / a;
            double angle = Math.Atan2(s, c), left = Math.PI - (angle - s);
            return left / Math.Sqrt(mu / (a * a * a));
        }

        public static double Axis(double mu, V3 r, V3 v)
        {
            return 1 / (2 / r.Mag - V3.Dot(v, v) / mu);
        }

        /// Points at the lowest point; its length is the eccentricity.
        public static V3 Shape(double mu, V3 r, V3 v)
        {
            return V3.Cross(v, V3.Cross(r, v)) * (1 / mu) - r.Unit;
        }

        public static double Period(double mu, double a)
        {
            return 2 * Math.PI * Math.Sqrt(a * a * a / mu);
        }

        /// Where a falling ship is t seconds later. Only for closed orbits.
        public static void Later(double mu, ref V3 r, ref V3 v, double t)
        {
            double a = Axis(mu, r, v), far = r.Mag, n = Math.Sqrt(mu / (a * a * a));
            double c = 1 - far / a, s = V3.Dot(r, v) / Math.Sqrt(mu * a), e = n * t;
            for (int i = 0; i < 30; i++)
            {
                double miss = e - c * Math.Sin(e) + s * (1 - Math.Cos(e)) - n * t;
                double step = miss / (1 - c * Math.Cos(e) + s * Math.Sin(e));
                e -= step;
                if (Math.Abs(step) < 1e-12)
                    break;
            }
            double f = 1 - a / far * (1 - Math.Cos(e)), g = t - (e - Math.Sin(e)) / n;
            V3 to = r * f + v * g;
            double df = -Math.Sqrt(mu * a) / (to.Mag * far) * Math.Sin(e), dg = 1 - a / to.Mag * (1 - Math.Cos(e));
            v = r * df + v * dg;
            r = to;
        }

        /// The braking (m/s, straight against the motion) that brings the lowest point down to low.
        public static double Braking(double mu, V3 r, V3 v, double low)
        {
            double no = 0, yes = v.Mag;
            if (Lowest(mu, r, v) <= low)
                return 0;
            for (int i = 0; i < 50; i++)
            {
                double mid = (no + yes) / 2;
                if (Lowest(mu, r, v - v.Unit * mid) > low)
                    no = mid;
                else
                    yes = mid;
            }
            return yes;
        }
    }

    /// Turning the ship: how hard to push the controls, -1 to 1, for one axis.
    public static class Steer
    {
        const double Fastest = .25; // rad/s
        const double Share = .5; // of what the controls can do, kept for stopping the turn
        const double Settle = 3; // how sharply small errors are closed, against what the controls can do
        const double React = .4; // s, in which a wrong turning rate is put right

        /// error: rad still to turn. rate: rad/s now. inertia: t m2. torque: kN m at full control. sure: the part of it that
        /// stays when the engines stop. A turn begun with the engines' swing must be one that can be stopped without it.
        public static double Axis(double error, double rate, double inertia, double torque, double sure)
        {
            if (inertia <= 0 || torque <= 0)
                return 0;
            double quick = torque / inertia;
            double stop = Math.Sqrt(2 * Share * Math.Min(torque, sure) / inertia * Math.Abs(error));
            double linear = Math.Min(.8, Settle * Math.Sqrt(quick)) * Math.Abs(error);
            double want = Math.Sign(error) * Math.Min(Fastest, Math.Min(stop, linear));
            return Limit((want - rate) / (React * quick), -1, 1);
        }

        public static double Limit(double x, double low, double high)
        {
            return Math.Max(low, Math.Min(high, x));
        }
    }

    /// The landing, step by step. Give it the plan, then call Go at every step.
    public class Guide
    {
        public const double Hard = 12; // m/s2, the hardest braking asked for
        const double Brisk = 40; // s, the shortest time to take off a whole orbit's speed
        public const double Start = .8; // share of the push that braking is planned with; the rest is for errors
        public const double SwitchAt = 100; // m under the soles where the landing engines take over (published: within 100 m)
        public const double Touch = 1; // m/s down at the ground
        const double GateHigh = 1000; // m above the spot where braking should end
        const double GateDown = 15; // m/s down there
        const double GateSpeed = 6; // m/s along the ground there
        const double Spared = 500; // m above the spot, kept over when working out the fastest fall
        const double GateShort = 100; // m before the spot
        const double Still = 16; // m under the soles where it stops steering for the spot and only stands still
        const double Hover = 20; // m under the soles where it waits: for the legs, or to get over the spot
        const double TooLate = 5; // m under the soles: lower than that it stays on the engines it has
        const double Near = 35; // m from the spot: close enough for that
        const double Above = 60; // m over the height of that switch where a ship sent to a new spot waits until it is over it
        const double Glide = .25; // m it stays higher for each m still to go
        const double Level = 3; // m/s down: slower than that it counts as staying level
        const double Settle = 10; // s it is given to begin and end that slide
        const double LeanHigh = .5, LeanLow = .14, LeanLast = .03; // rad the ship may lean: high up, from the last braking on, and in the last 8 m
        const double Late = 1; // s the engines and the turning may lag
        const double Ease = .4; // 1/s: the lowering burn fades out over the last few m/s. On the Moon 0.1 m/s is 450 m of height
        const double Ready = .2; // rad from the wanted direction where the engines may push

        public Stage stage = Stage.Wait;
        public string why = ""; // it failed
        public double high, off, down, along; // for the display: soles above the spot, m to it, m/s down and along
        public Meter meter { get; private set; } // what the engines really push
        public bool moved; // the player has moved the spot on the way down
        readonly Moon w;
        readonly double burnAt; // time of the middle of the lowering burn
        readonly double low; // m from the centre: the lowest point to aim for
        readonly Turned first = new Turned(), second = new Turned(); // the waits for the lowering burn and for the braking
        double stood; // s standing still
        public bool weak; // the landing engines can't stop the ship, so the Raptors land it
        double last = -1;

        public Guide(Moon w, double burnAt, double low)
        {
            this.w = w;
            this.burnAt = burnAt;
            meter = new Meter(w);
            this.low = low;
        }

        /// The same guide at the same moment, for flying the rest ahead. Its engines do what they should.
        public Guide Copy()
        {
            Guide g = (Guide)MemberwiseClone();
            g.meter = new Meter(w);
            return g;
        }

        public bool Low
        {
            get { return stage == Stage.Descend || stage == Stage.Final; }
        }

        // ---- readings that cannot be true are not used
        const double Hold = .5; // s the last good order may be held, except near the ground, where it always is
        public int refused; // readings so far
        Order good; // the last one
        double gap; // s without a good reading

        static bool Real(V3 a)
        {
            double sum = a.x + a.y + a.z;
            return !double.IsNaN(sum) && !double.IsInfinity(sum);
        }

        public static bool Usable(Moon w, Ship s)
        {
            bool numbers = Real(s.r) && Real(s.v) && Real(s.site) && Real(s.nose) && Real(new V3(s.mass, s.feet, s.above));
            return numbers && s.mass > 0 && s.raptors.thrust > 0 && s.small.thrust > 0 && s.r.Mag > w.radius * .9 && s.nose.Mag > .9;
        }

        /// dt: s since the last call.
        public Order Step(Ship s, double dt)
        {
            if (Usable(w, s))
            {
                gap = 0;
                meter.Read(s, good);
                good = Go(meter.True(s));
                return good;
            }
            refused++;
            gap += dt;
            good.wait = 0; // an old wait must not carry the ship past a burn
            if (gap > Hold && !Low)
                good.engines = 0;
            return good;
        }

        public Order Go(Ship s)
        {
            double dt = last < 0 ? 0 : s.time - last;
            last = s.time;
            Measure(s);
            Sound(s.above, dt);
            switch (stage)
            {
                case Stage.Wait:
                    return Waiting(s);
                case Stage.Lower:
                    return Lowering(s);
                case Stage.Coast:
                    return Coasting(s);
                case Stage.Brake:
                    return Braking(s);
                case Stage.Descend:
                    return Descending(s);
                case Stage.Final:
                    return Finishing(s, dt);
                default:
                    return new Order { nose = s.r.Unit };
            }
        }

        // ---- what is known
        V3 up, flat, toward; // away from the centre, velocity along the ground, and the ground way to the spot (m)

        void Measure(Ship s)
        {
            up = s.r.Unit;
            V3 v = s.v - V3.Cross(w.spin, s.r);
            down = -V3.Dot(v, up);
            flat = v.Off(up);
            along = flat.Mag;
            off = up.Angle(s.site.Unit) * s.site.Mag;
            toward = s.site.Off(up).Unit * off;
            high = s.r.Mag - s.site.Mag - s.feet;
        }

        /// The pull that is left while flying round the world at this speed, m/s2.
        double Weight(Ship s)
        {
            double r = s.r.Mag;
            V3 around = s.v.Off(up);
            return w.G(r) - V3.Dot(around, around) / r;
        }

        /// The hardest braking to use here, m/s2. Slow orbits get gentler braking, so there is time to turn.
        public static double Pull(Moon w, Ship s)
        {
            double brisk = Math.Sqrt(w.mu / w.radius) / Brisk;
            return Math.Min(Math.Min(Hard, brisk), s.raptors.thrust / s.mass);
        }

        Order Push(Ship s, V3 a, int engines)
        {
            Engines e = engines == 1 ? s.raptors : s.small;
            double turn = s.nose.Angle(a);
            // near the ground holding the ship up matters more than pointing just right
            double ready = Low ? 2 * Ready : Ready;
            double share = Steer.Limit(2 - turn / ready, 0, 1);
            return new Order { nose = a.Unit, engines = engines, throttle = Steer.Limit(a.Mag * s.mass / e.thrust, 0, 1) * share };
        }

        // ---- the burn that lowers the orbit
        Order Waiting(Ship s)
        {
            double left = burnAt - s.time, need = Orbit.Braking(w.mu, s.r, s.v, low);
            left -= need / Pull(w, s) / 2;
            if (left <= 0)
                stage = Stage.Lower;
            return first.Wait(s, Backwards(s, left), left);
        }

        /// Against the way the ship flies so many seconds from now, when it will be time to burn.
        V3 Backwards(Ship s, double left)
        {
            V3 r = s.r, v = s.v;
            if (left > 0)
                Orbit.Later(w.mu, ref r, ref v, left);
            return v.Unit * -1;
        }

        Order Lowering(Ship s)
        {
            double need = Orbit.Braking(w.mu, s.r, s.v, low);
            if (need < .03)
            {
                stage = Stage.Coast;
                return new Order { nose = s.v.Unit * -1 };
            }
            return Push(s, s.v.Unit * -Math.Min(Pull(w, s), Math.Max(.03, need * Ease)), 1);
        }

        // ---- coasting and braking
        double Left()
        {
            return Math.Max(.5, 2 * (off - GateShort) / (along + GateSpeed));
        }

        /// The fastest fall, m/s, that can still be stopped after the ship has turned from level to upright.
        double Fastest(Ship s)
        {
            double brake = Steer.Limit(.6 * (Pull(w, s) - w.G(s.r.Mag)), .3, 5);
            double turning = brake * (2 + 2.5 * Math.Sqrt(Math.PI / 2 / Math.Max(.005, s.quick)));
            return Math.Sqrt(turning * turning + 2 * brake * Math.Max(0, high - Spared)) - turning;
        }

        /// The push wanted now to be at the point above the spot, at the wanted speed, when the time is up.
        V3 Curve(Ship s)
        {
            double t = Left();
            V3 ahead = toward.Unit;
            V3 side = flat.Off(ahead);
            double slow = (V3.Dot(flat, ahead) - GateSpeed) / t;
            double rise = 1.0 / 2 - 6 * (-GateDown - down) / t + 12 * (GateHigh - high) / (t * t) + Weight(s);
            rise = Math.Max(rise, Weight(s) + .3 * (down - Fastest(s)));
            return ahead * -slow - side * (4 / t) + up * Steer.Limit(rise, .1, Pull(w, s));
        }

        Order Coasting(Ship s)
        {
            V3 a = Curve(s);
            double full = Pull(w, s);
            if (V3.Dot(flat, toward) <= 0 && off < w.radius)
                return Fail("it has passed the landing spot");
            // the distance that braking needs, and the time until only that is left
            double need = (along * along - GateSpeed * GateSpeed) / (2 * Start * full) + GateShort;
            double left = (off - need) / Math.Max(1, along);
            if (a.Mag >= Start * full)
                stage = Stage.Brake;
            return left > Turned.Early ? second.Wait(s, Ahead(s, left), left) : new Order { nose = (flat * -1).Unit, burn = Math.Max(0, left) };
        }

        /// Against the way the ship will fly along the ground so many seconds from now.
        V3 Ahead(Ship s, double left)
        {
            V3 r = s.r, v = s.v;
            Orbit.Later(w.mu, ref r, ref v, left);
            return ((v - V3.Cross(w.spin, r)).Off(r.Unit) * -1).Unit;
        }

        Order Braking(Ship s)
        {
            if (along < GateSpeed + 4)
                stage = Stage.Descend;
            V3 a = Curve(s);
            V3 level = a.Off(up);
            // past the spot, or so near it that the sum is no use: just stop
            if (V3.Dot(flat, toward) <= 0 || off < GateShort)
                level = flat.Unit * -Pull(w, s);
            // when short of push, holding the ship up comes first
            double rise = Math.Min(V3.Dot(a, up), Pull(w, s) * .9);
            double most = Math.Sqrt(Math.Max(0, s.raptors.thrust * s.raptors.thrust / s.mass / s.mass - rise * rise));
            return Push(s, level.Cap(Math.Min(most, 1.25 * Hard)) + up * rise, 1);
        }

        // ---- coming down upright
        /// 1/s. A ship that turns slowly must also be steered slowly, or it swings from side to side.
        static double Gain(double quick)
        {
            return Steer.Limit(1.1 * Math.Sqrt(quick), .06, .25);
        }

        /// Push along the ground, m/s2: slide to over the spot, then stand still.
        V3 Sideways(double most, bool stay, double quick)
        {
            double gain = Gain(quick);
            double fast = Math.Min(Math.Min(20, off * gain * .35), Math.Sqrt(2 * .3 * most * off));
            V3 want = stay ? new V3(0, 0, 0) : toward.Unit * fast;
            return ((want - flat) * gain).Cap(most);
        }

        Order Upright(Ship s, double fall, double brake, double lean, bool stay, int engines)
        {
            double g = Weight(s);
            Engines e = engines == 1 ? s.raptors : s.small;
            double rise = Steer.Limit(g + brake + (down - fall) * .8, 0, e.thrust / s.mass * .95);
            // high up the push may be raised a little just to slide over the spot; low down it may not
            double least = engines == 1 ? .3 * g : Math.Max(rise, .3 * g);
            // on the long way to a new spot it may not climb, so it doesn't lean on more push than holds it up
            bool level = moved && off > Near && (fall < Level || down < fall - 1);
            double most = engines == 1 && !level ? Math.Max(g * lean, .6) : g * lean;
            V3 side = Sideways(most, stay, s.quick);
            if (level && down < fall - 1)
                side = side.Cap(Math.Max(rise, least) * Math.Tan(lean));
            double lift = Math.Max(Math.Max(rise, least), engines == 1 ? side.Mag / Math.Tan(lean) : 0);
            side = side.Cap(lift * Math.Tan(lean));
            Order o = Push(s, side + up * lift, engines);
            if (rise <= 0 && side.Mag < .08)
            {
                o.throttle = 0;
                o.nose = up;
            }
            o.legs = true;
            return o;
        }

        /// How gently the landing engines can stop the ship, m/s2, with room to spare.
        static double Soft(Ship s, double g)
        {
            return Steer.Limit(.5 * (s.small.thrust / s.mass - g), .05, .8);
        }

        double Height(Ship s)
        {
            return Math.Min(high, ground);
        }

        // ---- a height that jumps is not believed at once. Apollo's lander did the same with its landing radar: it
        // refused a height more than 50 feet and an eighth of the height away from its own (Luminary 099, SERVICER)
        const double Jump = 15; // m
        const double Doubt = 2; // s after which the new height is taken for real: a cliff, or a rock
        public int jumps; // heights refused so far
        double ground = 1e9; // m of air under the soles, as believed
        double odd; // s that the readings have been refused

        void Sound(double above, double dt)
        {
            double guess = ground - down * dt;
            bool near = Math.Abs(above - guess) < Jump + Math.Max(0, guess) / 8;
            odd = near ? 0 : odd + dt;
            if (!Low || near || odd > Doubt || dt <= 0)
            {
                ground = above;
                odd = 0;
                return;
            }
            jumps++;
            ground = guess;
        }

        Order Descending(Ship s)
        {
            double g = Weight(s), h = Height(s);
            double hand = Math.Min(12, Math.Sqrt(2 * Soft(s, g) * SwitchAt * .8));
            double brake = Steer.Limit(.6 * (Pull(w, s) - g), .3, 5);
            double fall = Math.Min(Falling(h, down, hand, brake), Crossing(s, h));
            if (h < SwitchAt + 15 && down < hand * 1.1)
                stage = Stage.Final;
            // free fall until the curve is met, then brake along it. Be upright before that
            double turn = 2 + 2.5 * Math.Sqrt(s.nose.Angle(up) / Math.Max(.005, s.quick));
            double then = down + g * turn;
            bool soon = then > Falling(h - (down + then) / 2 * turn, then, hand, brake);
            bool room = h > SwitchAt + 10;
            return Upright(s, fall, down > fall * .97 && room ? brake : 0, soon ? LeanLow : LeanHigh, false, 1);
        }

        /// After a move: no faster down than leaves the time to get over the new spot while still high.
        double Crossing(Ship s, double h)
        {
            if (!moved || off < Near)
                return 1e9;
            double gain = Gain(s.quick), fast = Math.Min(20, Math.Max(along, off * gain * .2));
            return Math.Max(0, h - SwitchAt - Above - Math.Min(600, off * Glide)) / (off / fast + Settle);
        }

        /// The speed to be coming down at, at this height, to reach the switch to the landing engines slowly enough.
        static double Falling(double h, double down, double hand, double brake)
        {
            double room = Math.Max(0, h - SwitchAt - Math.Max(0, down) * Late);
            return Math.Min(200, Math.Sqrt(hand * hand + 2 * brake * room));
        }

        /// Is there something to wait for: the legs, or getting over the spot and standing still there?
        bool Waits(Ship s, double h, bool still)
        {
            if (h < 40 && !s.legsDown)
                return true;
            return h < 25 && h > 8 && (along > .6 || off > 25 && !still);
        }

        Order Finishing(Ship s, double dt)
        {
            double g = Weight(s), soft = Soft(s, g), h = Height(s);
            stood = s.standing ? stood + dt : 0;
            if (stood > .5)
            {
                stage = Stage.Down;
                return new Order { nose = up };
            }
            double room = Math.Max(0, h - 4 - Math.Max(0, down) * Late);
            double fall = Math.Sqrt(Touch * Touch + 2 * soft * .8 * room);
            // near the ground standing still comes before standing on the exact spot
            bool still = h < Still && off < Near, waiting = Waits(s, h, still);
            // hold a height, not only a speed: engines a little weaker than believed would let it sink all the way
            if (waiting)
                fall = Steer.Limit((h - Hover) * .2, -1, 0);
            // landing engines that turn out too weak to stop it in the height left: back to the Raptors, for good
            weak |= h > TooLate && s.small.thrust / s.mass < 1.05 * g + down * Math.Abs(down) / (2 * (h - 3));
            Order o = Upright(s, fall, waiting ? 0 : room > 0 ? soft * .8 : 0, h < 8 ? LeanLast : LeanLow, still, weak ? 1 : 2);
            if (s.standing)
                o.throttle = 0;
            return o;
        }

        Order Fail(string reason)
        {
            stage = Stage.Failed;
            why = reason;
            return new Order { nose = up };
        }
    }
}
