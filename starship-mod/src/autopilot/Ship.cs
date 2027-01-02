// Starship's own guidance: what to do at every moment from launch to landing. Plain maths, no KSP, shared by the game
// and the test flights.
// The same answer is used two ways: the HUD shows it to the person flying (the dot to follow, the throttle, the next
// step), or the autopilot follows it.
// The way down copies the real order: heat shield first, belly flop, engines lit for the flip, tail-first burn. Asked
// to fly home, Home.cs chooses the moment to brake and steers all of it to a spot at Starbase; otherwise it lands
// where the fall takes it.
using System;

namespace StarshipAutopilot
{
    public enum Step
    {
        Pad,
        Up,
        Lean,
        Raise,
        Coast,
        Orbit,
        InOrbit,
        Ready,
        Brake,
        Entry,
        Flop,
        Flip,
        Burn,
        Down,
        NoAir,
    }

    public struct Flight
    {
        public V3 r; // from the planet's centre, m
        public V3 v; // over the ground, m/s
        public V3 nose; // direction, length 1
        public V3 belly; // direction, length 1
        public double mass; // t
        public double prop; // fuel, t
        public double thrust; // push of what's lit now, flat out, kN
        public double ve; // its exhaust speed, m/s
        public double f3; // push of three ship engines here, kN
        public double f6; // and of all of them, six on V3 and nine on V4, kN
        public double ve3; // exhaust speed of the three, m/s
        public double height; // the ship's foot above the ground, m
        public double spinUp; // turning speed gained each second, rad/s2
        public double throttle; // 0 to 1
        public double cda; // drag area lying flat, m2
        public double low3; // push of three engines at the ground, kN
        public double low6; // and of six, kN
        public double sets; // how many times the three's fuel all of them burn: 2 with three vacuum engines, 3 with V4's six; 0 counts as 2
        public double size; // how much longer the ship is than V3, for the air's push on it: 1.34 for V4; 0 counts as 1
        public double pivot; // turning inertia / (mass * distance from the centre of mass to the engines), m
        public double real; // the push the engines really give now, kN; 0: not measured
        public double hang; // how far its foot hangs below the place where a tower's arms hold it, m; 0 counts as V3's 42
        public bool booster; // Super Heavy is still attached
        public bool docked; // another ship hangs on it, and the engines above are those of both
        public bool ground; // standing on something
        public double time; // game time, s

        public double Size
        {
            get { return size > 0 ? size : 1; }
        }
    }

    public class ShipOrder
    {
        public V3 nose; // where to point
        public V3 belly; // where the tiled side should face; zero: no matter
        public bool aim; // show the dot
        public bool tooHeavy; // the engines could not stop this ship
        public bool now; // do it now
        public double throttle; // 0 to 1
        public double wait = -1; // s until the next step; -1: none
        public double flipAt; // height to flip at, m
        public double low; // lowest point of the path, m
        public double high; // highest point, m
        public int engines = -1; // -1: leave them
        public Step step;
    }

    /// The landing burn's figures: thrust at any height, how hard the ship can slow down there, the speed to have at
    /// each height, and where the burn carries it sideways.
    public class Burner
    {
        public World w;
        public double low; // push at the ground, kN
        public double vac; // push in space, kN
        public double m; // mass, t
        public double g; // m/s2
        public double ve = 3200; // exhaust speed, m/s
        public double swing = 4; // s to swing upright
        public double ground; // height of the landing place above sea level, m
        public double off; // height above it where the slow part starts, m
        public double v0 = 1.5; // speed to have there, m/s
        public double share = .95; // share of the braking it plans with
        double size = 1; // the ship's length over V3's, for the air's push
        double sea; // air pressure at sea level, kPa
        double[] sq = new double[1]; // squares of the speeds to have, every dh metres
        const double dh = 20;
        World tableOf; // the planet the air table is for
        Air[] table;
        double setAt = -1e9; // when the figures were made, s of game time
        int setN;
        bool setArms;

        /// The air at a height, from a table every 100 m up to 60 km: the game's own answer is slow to ask thousands
        /// of times a second.
        Air At(double h)
        {
            if (tableOf != w)
            {
                tableOf = w;
                table = new Air[601];
                for (int i = 0; i < 601; i++)
                    table[i] = i * 100 < w.top ? w.air(i * 100) : new Air { sound = 300 };
            }
            double x = h / 100;
            int k = (int)x;
            if (k >= 600)
                return h < w.top ? w.air(h) : table[600];
            Air A = table[k],
                C = table[k + 1];
            x -= k;
            return new Air
            {
                p = A.p + (C.p - A.p) * x,
                rho = A.rho + (C.rho - A.rho) * x,
                sound = A.sound + (C.sound - A.sound) * x,
            };
        }

        /// Forces on the ship tail first with engines lit, m2 of area (times air pressure in kPa gives kN). b: angle
        /// between the tail and the way it flies. Side: pushes the nose's lean back, thrust included in steering
        /// against it. From the recording of 2026-12-31, second flight, 5 km down to 200 m, 389 to 300 t.
        public static double Side(double b, double q)
        {
            return (330 * (b > .8 ? Math.Max(.2, Math.Sin(2 * b)) : Math.Sin(2 * b)) + 80 * Math.Sin(b))
                * (1 + Math.Exp(-q / 2));
        }

        public static double Drag(double b, double q)
        {
            double s = Math.Sin(b);
            return (70 + 170 * s * s) * (1 + .4 * Math.Exp(-q / 2));
        }

        public void Set(World w, Flight s, int n, double g, double floor, bool arms)
        {
            bool sameJob = this.w == w && setN == n && setArms == arms && Math.Abs(ground - floor) < 1;
            if (sameJob && s.time - setAt < .25 && s.time >= setAt)
                return;
            this.w = w;
            setAt = s.time;
            setN = n;
            setArms = arms;
            m = s.mass;
            size = s.Size;
            this.g = g;
            ve = Exhaust(s.ve3 > 100 ? s.ve3 : 3200, s.f3, n == 3 ? s.f3 : s.f6, s.sets);
            ground = floor;
            SetThrust(s, n);
            SetSpeeds(arms);
        }

        /// Exhaust speed of all the engines, from that of the three and both pushes. A vacuum engine burns about as
        /// much as a sea-level one, but near the ground it pushes only a third as hard.
        public static double Exhaust(double ve3, double three, double all, double sets)
        {
            return all < 1.02 * three || three < 1 ? ve3 : ve3 * all / ((sets > 1 ? sets : 2) * three);
        }

        /// The engines' push at the ground and in space, worked out from the push here.
        void SetThrust(Flight s, int n)
        {
            double now = n == 3 ? s.f3 : s.f6,
                l = n == 3 ? s.low3 : s.low6,
                h = s.r.Mag - w.radius;
            if (w.top <= 0 || l < 1)
            {
                low = vac = now;
                sea = 0;
            }
            else
            {
                sea = At(0).p;
                double x = h < w.top ? At(h).p / sea : 0;
                low = l;
                if (x < .9 || vac < low)
                    vac = x < .99 ? Math.Max(l, l + (now - l) / (1 - x)) : l;
            }
        }

        /// The falling speed to have at each height, from the ground up.
        void SetSpeeds(bool arms)
        {
            off = arms ? 50 : 0;
            v0 = arms ? Math.Sqrt(80) : 1.5;
            share = arms ? .9 : .95;
            int c = 600;
            if (sq.Length != c)
                sq = new double[c];
            double y = v0 * v0;
            for (int i = 0; i < c; i++)
            {
                sq[i] = y;
                y += 2 * share * dh * Brake(Math.Sqrt(y), ground + off + i * dh);
            }
        }

        public double Thrust(double h)
        {
            return sea <= 0 ? low : low + (vac - low) * (1 - Math.Max(0, Math.Min(1, At(Math.Max(0, h)).p / sea)));
        }

        double Held(double v, double h)
        {
            return w.top <= 0 || h > w.top ? 0 : .5 * At(Math.Max(0, h)).rho * v * v / 1000 * 60 * size / m;
        } // what the air alone takes off, m/s2, a little low

        public double Engines(double h)
        {
            return Math.Max(.5, Math.Min(7, .75 * (Thrust(h) / m - g)));
        }

        public double Brake(double v, double h)
        {
            return Math.Min(7, Engines(h) + Held(v, h));
        }

        /// The part of that braking the engines have to do.
        public double Push(double v, double h)
        {
            return Math.Max(0, Brake(v, h) - Held(v, h));
        }

        /// The downward speed to have at this height over the landing place.
        public double Want(double H)
        {
            double x = Math.Max(0, H - off) / dh;
            int i = (int)x;
            if (i >= sq.Length - 1)
                return Math.Sqrt(sq[sq.Length - 1]);
            return Math.Sqrt(sq[i] + (sq[i + 1] - sq[i]) * (x - i));
        }

        /// Flies the flip and the burn ahead, engines straight against the motion, and says how far that carries the
        /// ship sideways. H: height to go, side: level speed, dn: falling speed, nose: now. t: how long.
        public V3 Carry(V3 u, double H, V3 side, double dn, double mass, V3 nose, out double t)
        {
            V3 at = new V3(0, 0, 0),
                n0 = nose;
            const double dt = .25;
            double end = Math.Max(off, 15),
                first = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, (u * dn - side).Unit)))),
                sw = first < .1 ? 0 : swing * Math.Min(1, first / 1.4);
            bool ease = first > 1.2;
            t = 0;
            while (t < 150 && H > end && dn > 3)
            {
                V3 v = side - u * dn;
                double V = v.Mag,
                    h = ground + H,
                    th;
                V3 back = v * (-1 / V),
                    n = back;
                Air A = At(Math.Max(0, h));
                double q = .5 * A.rho * V * V / 1000,
                    F = Thrust(h);
                if (t < sw)
                {
                    double k = t / sw;
                    if (ease)
                        k = k * k * (3 - 2 * k);
                    V3 c = back.Off(n0);
                    double all = Math.Atan2(c.Mag, V3.Dot(back, n0));
                    n = n0 * Math.Cos(all * k) + c.Unit * Math.Sin(all * k);
                }
                double up = V3.Dot(n, u),
                    brake = Push(V, h);
                if (up < .85)
                    th = Math.Min(.8, (Engines(h) + g) * mass / F);
                else
                    th = Math.Max(
                        0,
                        Math.Min(1, (g + share * brake + 1.2 * (dn - Want(H))) * mass / F / Math.Max(.5, up))
                    );
                V3 lean = n.Off(back);
                double b = Math.Atan2(lean.Mag, V3.Dot(n, back));
                V3 a = n * (th * F / mass) + back * (q * size * Drag(b, q) / mass) - u * g;
                if (lean.Mag > .01)
                    a = a - lean.Unit * (q * size * Side(b, q) / mass);
                side = side + a.Off(u) * dt;
                dn -= V3.Dot(a, u) * dt;
                at = at + side * dt;
                H -= dn * dt;
                mass -= th * F / ve * dt;
                t += dt;
            }
            return at + side * 2;
        }
    }

    public class ShipGuide
    {
        public World w;
        public Climb climb;
        public double orbit; // target height, m
        public double push = 1; // the first stage's throttle, 0 to 1
        public V3 plane; // at right angles to the plane to climb in, given afresh every step; zero: straight east
        public Burner burn = new Burner();
        Burner rest = new Burner(); // the same burn on three engines
        public bool home; // has been in orbit
        public bool landing; // on the way down
        public bool burning; // landing burn started
        public bool quit; // orbit is out of reach: stay on the way down, whatever the engines are still doing
        public bool loft; // straight up, for time to get rid of fuel before coming down
        public bool stays; // no flaps or heat shield: it goes to orbit and never comes down through the air
        public bool arms; // count the slow last stretch into a tower's arms in the fuel to keep
        int set; // engines chosen for the landing burn
        public Home ret; // the flight back to Starbase, when it's asked for

        public ShipGuide(World w, V3 r)
        {
            this.w = w;
            if (w.top > 0)
            {
                climb = new Climb(w, r);
                orbit = climb.orbit;
            }
        }

        public ShipOrder Go(Flight s)
        {
            var o = new ShipOrder { nose = s.nose, step = Step.NoAir };
            V3 up = s.r.Unit;
            double vy = V3.Dot(s.v, up),
                g = w.mu / s.r.Mag / s.r.Mag;
            if (climb == null)
            { // no air here
                if (s.ground)
                    o.step = Step.Down;
                else if (vy < -5)
                    Land(s, o, g, true);
                return o;
            }
            Turning(s);
            PrepareReturn(s, g);
            climb.Ends(s.r, s.v, out o.low, out o.high);
            // clear of the air, and the last burn finished: at 97 % KSP still called it sub-orbital
            bool round = o.low > w.top * 1.02 && !(climb.leg == Leg.Insert && s.throttle > .03 && !home) &&
                         !(climb.Rounding && !home && s.prop > 0); // the short burn that makes it round is still to come
            if (s.ground)
            {
                OnGround(s, o, up);
                return o;
            }
            ChooseWay(s, vy, round);
            if (FlyHome(s, o, ref round))
                return o;
            if (round && !s.booster)
                o.step = Step.InOrbit;
            else if (landing)
                Land(s, o, g, false);
            else
                Rise(s, o);
            return o;
        }

        V3 turn; // how the nose's direction changes, 1/s
        V3 noseOld;
        double noseAt = -1; // when that was, s of game time

        void Turning(Flight s)
        {
            double dt = s.time - noseAt;
            if (dt <= 0)
                return; // asked twice in the same moment
            turn = dt < .5 ? (s.nose - noseOld) / dt : new V3(0, 0, 0);
            noseOld = s.nose;
            noseAt = s.time;
        }

        /// On the way back to Starbase, Home.cs decides until the braking burn is done. True if it gave the order.
        bool FlyHome(Flight s, ShipOrder o, ref bool round)
        {
            if (ret == null || ret.way == Way.None || s.booster)
                return false;
            if (ret.way < Way.Coast)
                return ret.Go(s, o);
            landing = true;
            round = false;
            return false;
        }

        /// The way home flies the landing burn ahead, so it needs that burn's figures.
        void PrepareReturn(Flight s, double g)
        {
            if (ret == null)
                return;
            ret.Resize(s.Size);
            ret.spare = ret.way < Way.Coast || stays || quit ? -1 : Least(s, 1.1 * w.top, 1.3 * w.top);
            burn.swing = SwingTime(s.spinUp);
            if (ret.burn != burn || ret.way < Way.Coast)
                burn.Set(w, s, Three(s.f3, s.mass, Surface) ? 3 : 6, g, ret.goal.Mag - w.radius, ret.arms);
            ret.burn = burn;
        }

        void OnGround(Flight s, ShipOrder o, V3 up)
        {
            if (ret != null && ret.way == Way.Land)
                ret = null;
            if (!s.booster && landing)
            {
                quit = loft = false;
                o.step = Step.Down;
                return;
            }
            set = 0;
            quit = loft = false;
            o.step = Step.Pad;
            o.nose = up;
            o.aim = true;
            o.throttle = 1;
            home = false;
            if (!s.booster)
                climb = new Climb(w, s.r);
        }

        /// On the way home, above the air: burns there are no take-off.
        bool Leaving
        {
            get { return ret != null && ret.way > Way.None && ret.way < Way.Fall; }
        }

        bool TakesOff(Flight s, double vy)
        {
            return landing && !quit && vy > 15 && s.throttle > .5 && FuelForOrbit(s);
        }

        /// Going up or coming down? Sets landing, burning and home.
        void ChooseWay(Flight s, double vy, bool round)
        {
            if (Leaving && ret.way < Way.Coast)
                landing = burning = false;
            else if (!Leaving && TakesOff(s, vy))
            { // if there's fuel for orbit; if not it stays on the way down
                landing = burning = home = false;
                ret = null;
                climb = new Climb(w, s.r);
            }
            if (LitLate(s))
                landing = false;
            if (s.booster)
                return;
            landing |= quit;
            if (round)
            {
                home = true;
                landing = burning = false;
                set = 0;
            }
            else if (!stays && (home || vy < -30 && s.throttle < .02 && !climb.Rounding))
                landing = true;
        }

        /// The engines lit late, but it's still going for orbit.
        bool LitLate(Flight s)
        {
            return landing && !quit && !home && !burning && s.throttle > .3 && s.r.Mag - w.radius > .6 * w.top;
        }

        bool FuelForOrbit(Flight s)
        {
            return s.ve * Math.Log(s.mass / Math.Max(1, s.mass - s.prop)) > Math.Sqrt(w.mu / s.r.Mag) - s.v.Mag;
        }

        void Rise(Flight s, ShipOrder o)
        {
            climb.push = push;
            climb.lowest = Climb.Lowest(w, s.Size);
            if (plane.Mag > .5)
                climb.Follow(plane);
            Order c = climb.Step(s.r, s.v, s.mass, s.thrust, s.ve, s.booster);
            o.nose = c.nose;
            o.throttle = climb.leg == Leg.Orbit ? 0 : c.throttle;
            o.aim = true;
            if (!s.booster)
                o.engines = 6;
            if (climb.leg == Leg.Coast)
            {
                o.wait = climb.wait;
                o.engines = -1;
            }
            if (loft && !s.booster)
            {
                o.nose = s.r.Unit;
                o.throttle = 1;
                o.engines = 6;
            }
            o.step = StepOf(climb.leg);
        }

        static Step StepOf(Leg leg)
        {
            switch (leg)
            {
                case Leg.Pad:
                case Leg.Rise:
                    return Step.Up;
                case Leg.Turn:
                    return Step.Lean;
                case Leg.Raise:
                    return Step.Raise;
                case Leg.Coast:
                    return Step.Coast;
                default:
                    return Step.Orbit;
            }
        }

        public bool safe; // it comes in beside the tower first
        const double Detour = 12; // s of hovering that takes more
        const double Settles = 30; // s of hovering above a tower's arms to keep fuel for. The first catch on the real Earth took 26.5 t, not 19

        /// Fuel to keep for coming home, tonnes: the braking burn out of orbit, then the flip and landing burn from
        /// the speed the belly flop settles to, with half as much again to spare.
        public double Reserve(Flight s, double low, double high)
        {
            return Reserve(s, low, high, arms);
        }

        /// The least to set off for home with, tonnes: enough to come down on the ground beside the tower, with a fifth
        /// and 5 t to spare. Being caught takes more, and it goes in between the arms only when it has that.
        public double Least(Flight s, double low, double high)
        {
            double down = Reserve(s, low, high, false);
            return down <= 0 ? down : 1.2 * down + 5;
        }

        double Reserve(Flight s, double low, double high, bool caught)
        {
            if (w.top <= 0)
                return -1;
            if (stays)
                return 0;
            double dry = s.mass - s.prop,
                g = w.mu / w.radius / w.radius,
                cda = s.cda > 50 ? s.cda : 240 * s.Size,
                keep = 40;
            Air A = w.air(1000);
            for (int i = 0; i < 4; i++)
            {
                double m = dry + keep * .4,
                    F = Three(s.low3, m, g) ? s.low3 : Math.Max(s.low6, 1.3 * g * m),
                    // a heavy ship starts on six engines and finishes on three
                    ve = s.ve3 + .6 * (Burner.Exhaust(s.ve3, s.low3, F, s.sets) - s.ve3),
                    brake = Math.Min(7, .75 * (F / m - g)),
                    v = Math.Sqrt(2 * m * 1000 * g / (A.rho * cda)),
                    t = v / Math.Max(.5, brake) + SwingTime(s.spinUp);
                double land = dry * (Math.Exp((v + g * t) * 1.5 / ve) - 1),
                    down = 0;
                if (!landing || low > .3 * w.top)
                {
                    double top = Math.Max(w.top * 1.2, high < 1e8 ? high : 1e8),
                        hi = w.radius + top,
                        now = w.radius + Math.Max(low, w.top * 1.1),
                        aim = w.radius + .3 * w.top;
                    down = Math.Sqrt(w.mu * 2 * now / hi / (hi + now)) - Math.Sqrt(w.mu * 2 * aim / hi / (hi + aim));
                    down = (dry + land) * (Math.Exp(1.2 * down / s.ve3) - 1);
                }
                keep = land + down + (caught ? dry * (Math.Exp(g * (Settles + (safe ? Detour : 0)) / s.ve3) - 1) : 0);
            }
            return keep;
        }

        // Height needed to flip and stop: the swing first, then braking as hard as the engines and the air allow at
        // each height. It starts at the speed the fall will have settled to by then, so it asks again until height and
        // speed agree.
        public double Room(double v0, double ground, double m, double g, double spinUp, double cda)
        {
            double H = 500;
            const double dt = .2;
            for (int i = 0; i < 8; i++)
            {
                Air A = w.air(Math.Max(0, ground + H));
                double v = Math.Min(v0, 1.08 * Math.Sqrt(2 * m * 1000 * g / Math.Max(1e-6, A.rho * cda))),
                    t = 0,
                    y = 0,
                    T = SwingTime(spinUp);
                while (t < 150 && v > 1.5)
                {
                    double h = ground + H - y,
                        k = Math.Min(1, t / T),
                        th = Math.PI / 2 * (1 - k * k * (3 - 2 * k)),
                        a = k < 1
                            ? Math.Min(.8 * burn.Thrust(h) / m, burn.Engines(h) + g) * Math.Cos(th)
                                - g * (1 - .6 * Math.Sin(th))
                            : burn.Brake(v, h);
                    v -= a * dt;
                    y += v * dt;
                    t += dt;
                }
                H = .5 * H + .5 * y;
            }
            return H;
        }

        static double SwingTime(double spinUp)
        {
            return Math.Max(3.5, 2.4 * Math.Sqrt(Math.PI / 2 / Math.Max(.02, spinUp)));
        }

        /// What the landing burn needs to know about this moment.
        struct Descent
        {
            public V3 up;
            public int n; // engines to use
            public double F, // their push, kN
                g,
                vy,
                h, // above sea level
                brake, // how hard the engines can slow it, m/s2
                upright;
            public bool there, // on its way to a chosen spot
                arm; // and that spot is between a tower's arms
        }

        void Land(Flight s, ShipOrder o, double g, bool noAir)
        {
            o.aim = true;
            var f = new Descent
            {
                up = s.r.Unit,
                g = g,
                h = s.r.Mag - w.radius,
            };
            f.vy = V3.Dot(s.v, f.up);
            f.upright = V3.Dot(s.nose, f.up);
            f.n = set = PickEngines(s, g);
            f.F = f.n == 3 ? s.f3 : s.f6;
            o.tooHeavy = f.F / s.mass < 1.2 * g;
            if (o.tooHeavy)
                f.F = Math.Max(f.F, 1.2 * g * s.mass);
            f.there = ret != null && ret.way >= Way.Coast;
            f.arm = f.there && ret.arms;
            burn.swing = SwingTime(s.spinUp);
            burn.Set(w, s, f.n, g, f.there ? ret.goal.Mag - w.radius : f.h - s.height, f.arm);
            f.brake = burn.Engines(f.h);
            TimeToLight(s, o, f, noAir);
            if (burning)
                TailFirst(s, o, f);
            else
                BellyFirst(s, o, f.up);
        }

        /// Is it down? KSP says "landed" as soon as anything touches anything, also a flap against a tower's arm high up in
        /// the air, and shutting the engines down there is a crash. So it has to be low, or still with its engines off.
        public static bool Down(bool touching, double height, double speed, double throttle)
        {
            return touching && (height < 8 || speed < .5 && throttle < .01);
        }

        /// Gravity on the ground, m/s2: the engines are chosen for the landing, not for where the ship is now.
        double Surface
        {
            get { return w.mu / w.radius / w.radius; }
        }

        /// Are the three sea-level engines strong enough to land on? All six burn twice as much for a third more push.
        static bool Three(double push, double mass, double g)
        {
            return push / mass > 1.5 * g;
        }

        /// The engines to land on. While falling: three stay chosen unless they really are too weak, because thicker
        /// air takes some of their push, and changing its mind halfway moves the place it aims for by hundreds of
        /// metres. Once lit: up to six if the three grow too weak, down to three when they can finish.
        int PickEngines(Flight s, double g)
        {
            if (!burning || set == 0)
                return Three(s.f3, s.mass, Surface) || set == 3 && s.f3 / s.mass > 1.35 * Surface ? 3 : 6;
            if (set == 3)
                return s.f3 / s.mass > 1.2 * g ? 3 : 6;
            return ThreeCanFinish(s, g) ? 3 : 6;
        }

        /// Upright, and no faster than the three engines could still stop from this height.
        bool ThreeCanFinish(Flight s, double g)
        {
            V3 up = s.r.Unit;
            if (s.f3 / s.mass < 1.3 * g || V3.Dot(s.nose, up) < .95)
                return false;
            bool there = ret != null && ret.way >= Way.Coast,
                arm = there && ret.arms;
            rest.Set(w, s, 3, g, there ? ret.goal.Mag - w.radius : s.r.Mag - w.radius - s.height, arm);
            return -V3.Dot(s.v, up) < .97 * rest.Want(Math.Max(0, s.height - (arm ? .3 : 2)));
        }

        /// The height to flip at, and whether that moment has come.
        void TimeToLight(Flight s, ShipOrder o, Descent f, bool noAir)
        {
            double cda = s.cda > 50 ? s.cda : 240 * s.Size;
            o.flipAt = noAir ? 0 : Room(-f.vy, f.h - s.height, s.mass, f.g, s.spinUp, cda) * 1.1 + (f.arm ? 80 : 40);
            if (!burning && f.vy < -20 && s.v.Mag < 400)
            {
                o.wait = (s.height - o.flipAt) / -f.vy;
                if (o.wait <= 0)
                    burning = true;
            }
            if (noAir)
                burning = true;
        }

        /// Heat shield first, then lying flat. A chosen spot is steered to by Home.cs.
        void BellyFirst(Flight s, ShipOrder o, V3 up)
        {
            double sp = s.v.Mag,
                degrees = sp > 1200 ? 65
                : sp > 450 ? 65 + 25 * (1200 - sp) / 750
                // nose this far off the direction of travel. 60 to 70 degrees is the range usually given for the real
                // ship
                : 90,
                a = degrees * Math.PI / 180;
            V3 d = s.v.Unit,
                side = up.Off(d);
            o.step = sp > 450 ? Step.Entry : Step.Flop;
            o.throttle = 0;
            if (side.Mag < .35)
                side = s.nose.Off(d);
            if (side.Mag < .05)
                side = V3.Cross(d, new V3(d.y, -d.x, .3));
            o.nose = (d * Math.Cos(a) + side.Unit * Math.Sin(a)).Unit;
            o.belly = d.Off(o.nose).Unit;
            if (ret != null && ret.way >= Way.Coast)
                ret.Go(s, o);
        }

        /// The flip and the landing burn: lean against the drift, and slow down on a steady line.
        void TailFirst(Flight s, ShipOrder o, Descent f)
        {
            if (f.there)
                ret.Tick(s.time);
            V3 spot = f.there ? ret.Toward(ret.goal, s) : f.up;
            double H = Math.Max(0, s.height - (f.arm ? .3 : 2));
            aside = f.arm ? ret.Aside(s, H, f.F, f.g, f.upright > .85) : 0;
            double ay = f.arm ? SlowIntoArms(s, o, f, H, spot) : SlowToGround(s, f, H);
            o.engines = f.n;
            o.now = f.upright < .85;
            o.step = o.now ? Step.Flip : Step.Burn;
            bool fast = f.there && H > 100 && f.vy < -12;
            o.nose = fast ? AimAhead(s, f, H, ay, spot) : LeanToSpot(s, f, H, ay, spot);
            double steady = ay * s.mass / f.F / Math.Max(.5, f.upright);
            o.throttle = o.now
                ? Math.Min(.8, (f.brake + f.g) * s.mass / f.F)
                : Math.Max(fast ? .15 : 0, Math.Min(1, steady));
            if (f.vy > 3)
                o.throttle = 0;
        }

        double aside; // the safe approach: so far beside the arms it should be now, m

        /// Upward push to ask for, m/s2, to reach the ground at 1.5 m/s.
        double SlowToGround(Flight s, Descent f, double H)
        {
            double want = burn.Want(H),
                slow = burn.Push(s.v.Mag, f.h);
            if (f.there && H < 90 && ret.Early(s))
                want = Math.Min(want, H > 25 ? Math.Sqrt(2 * 3 * (H - 25)) : (H - 25) * .3);
            if (f.there && ret.Level(s))
                return f.g - 1.2 * f.vy; // stay level
            return f.g + (H > 1 && want > 1 ? .95 * slow : 0) + 1.2 * (-f.vy - want);
        }

        // a ship that comes in on the tower's own side stays above its top until it is past it. The truss starts 21 m from
        // the middle and reaches 91 m above the foot's resting place
        const double TowerSide = 8, // m from the middle, towards the tower
            OverTop = 110; // m above the foot's resting place, the height it waits at
        const double Enough = 42; // m: waiting above the arms it needn't climb back to 50 m from here
        const double V3Hang = 42; // from the arms' hold down to V3's foot, m. The heights here are V3's

        /// How much further this ship's tail hangs below the arms' hold than V3's. It waits that much higher: at V3's
        /// heights the tail of a V4 would already be between the arms.
        static double Longer(Flight s)
        {
            return s.hang > 0 ? s.hang - V3Hang : 0;
        }

        /// The same for a tower's arms: slower, from a little way off the tower, and over the middle before the foot
        /// goes between them. Then down to rest where they close.
        double SlowIntoArms(Flight s, ShipOrder o, Descent f, double H, V3 spot)
        {
            double more = Longer(s),
                clear = H - more; // for its tail to clear the arms, what the same height is to a V3
            ret.goal = spot + ret.away * (ret.check ? aside : 12 * Math.Max(0, Math.Min(1, (clear - 60) / 70)));
            double want = H > 50 ? burn.Want(H) : Math.Sqrt(1.6 * H) + .05,
                slowing =
                    H > 50 && want > 5 ? .9 * burn.Push(s.v.Mag, f.h)
                    : H > .5 && want > .5 ? .8
                    : 0;
            Hold(ref want, ref slowing, Waits(s, H, clear), .4 * -f.vy);
            if (H < 3)
                ret.Hang(s);
            if (V3.Dot((s.r - spot).Off(f.up), ret.away) < -TowerSide)
            {
                double over = clear - OverTop;
                if (over > 0)
                    want = Math.Min(want, Math.Sqrt(2 * 5 * over));
                else
                    Hold(ref want, ref slowing, over * .4, .4 * -f.vy);
            }
            if (f.upright > .95 && H < 600)
                o.belly = ret.away * (V3.Dot(s.belly, ret.away) < 0 ? -1 : 1); // flaps out to the sides, over the arms
            return f.g + 1.2 * (-f.vy - want) + slowing;
        }

        /// How fast it may go down while it still has to wait: beside the arms until it is let in, or above them until it is
        /// still. Nothing to wait for: as fast as it likes.
        double Waits(Flight s, double H, double clear)
        {
            if (ret.check)
            {
                double over = H - Home.DoorStep;
                return H < 100 && ret.Above(s) ? over > 0 ? Math.Sqrt(2 * .8 * over) : over * .4 : 1e9;
            }
            return clear > 35 && clear < 100 && ret.Early(s) ? Settling(clear) : 1e9;
        }

        /// How fast to go down to the height it waits at above the arms. Already a little lower, it stays there.
        static double Settling(double clear)
        {
            double most = (clear - 50) * .4;
            return clear > Enough ? Math.Max(0, most) : most;
        }

        /// Waiting at a height: no faster than "most" towards it. The push that slows the fall goes with that speed too.
        static void Hold(ref double want, ref double slowing, double most, double push)
        {
            if (want <= most)
                return;
            want = most;
            slowing = Math.Max(0, Math.Min(slowing, push));
        }

        /// Fast: look where the burn would end with the engines straight against the motion, and lean from there. In
        /// thick air the air pushes harder on a leaning ship than the engines do, so it leans the other way; in
        /// between, neither wins and it doesn't lean at all.
        V3 AimAhead(Flight s, Descent f, double H, double ay, V3 spot)
        {
            double T,
                sp = s.v.Mag,
                q = w.top > 0 && f.h < w.top ? .5 * w.air(Math.Max(0, f.h)).rho * sp * sp / 1000 : 0,
                power = Math.Max(.3, Math.Min(1, ay * s.mass / f.F)) * f.F,
                wins = power - 640 * s.Size * q;
            V3 high = s.nose.Off(f.up) * s.pivot, // the steered point, see LeanToSpot
                v = s.v + turn.Off(f.up) * s.pivot,
                e = (ret.goal - s.r - high).Off(f.up) - burn.Carry(f.up, H, v.Off(f.up), -f.vy, s.mass, s.nose, out T);
            ret.way = Way.Land;
            ret.goal = spot;
            ret.miss = e.Mag;
            T = Math.Max(8, T);
            V3 d = v.Unit,
                a = (e * (12 / (T * T))).Off(d),
                back = -d;
            double lean = Math.Abs(wins) < .3 * power ? 0 : Math.Max(-.3, Math.Min(.3, a.Mag * s.mass / wins));
            V3 nose = a.Mag < 1e-6 ? back : (back * Math.Cos(lean) + a.Unit * Math.Sin(lean)).Unit;
            return V3.Dot(nose, f.up) < .9 ? (f.up * .9 + nose.Off(f.up).Unit * .436).Unit : nose;
        }

        /// Slow: lean towards the spot, or just stop drifting if there is none.
        V3 LeanToSpot(Flight s, Descent f, double H, double ay, V3 spot)
        {
            V3 level = s.v.Off(f.up),
                push = level * -.45;
            if (f.there)
            {
                ret.way = Way.Land;
                // swinging the engines to turn also shoves the ship sideways, the wrong way. The point "pivot" metres above
                // the centre of mass doesn't feel that, so steer that point instead
                if (H > 3 || f.arm)
                    push = ret.Settle(s.r, s.v, s.nose.Off(f.up) * s.pivot, turn.Off(f.up) * s.pivot);
                ret.goal = spot;
                ret.Reach(s, f.g, burn.ve);
            }
            double least = Math.Max(f.g * .6, ay);
            return (f.up * least + push.Cap(MostLean(f, H, level.Mag) * least) + (f.arm ? ret.shift : f.up * 0)).Unit;
        }

        /// How far it may lean, as sideways push over upward push.
        static double MostLean(Descent f, double H, double drift)
        {
            if (f.arm && H > 44 && H < 100 && drift > 4)
                return .3;
            if (f.there && H < 100)
                return H < 12 ? .05 : .14;
            return f.there && H > 200 ? .4 : .28;
        }
    }
}
