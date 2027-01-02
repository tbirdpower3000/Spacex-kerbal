// Booster return: the guidance itself. Plain maths, no KSP, so the same code runs in the game and in the test
// simulator (Sim.cs).
// Follows the published Flight 5 sequence: flip, 13-engine boostback, tail-first fall steered by the grid fins,
// 13-engine landing burn, 3 engines to the arms.
// Frame: fixed to the planet, origin at its centre. Metres, seconds, tonnes, kN, kPa.
using System;
using System.Collections.Generic;

namespace StarshipAutopilot
{
    public struct V3
    {
        public double x,
            y,
            z;

        public V3(double a, double b, double c)
        {
            x = a;
            y = b;
            z = c;
        }

        public static V3 operator +(V3 a, V3 b)
        {
            return new V3(a.x + b.x, a.y + b.y, a.z + b.z);
        }

        public static V3 operator -(V3 a, V3 b)
        {
            return new V3(a.x - b.x, a.y - b.y, a.z - b.z);
        }

        public static V3 operator -(V3 a)
        {
            return new V3(-a.x, -a.y, -a.z);
        }

        public static V3 operator *(V3 a, double k)
        {
            return new V3(a.x * k, a.y * k, a.z * k);
        }

        public static V3 operator *(double k, V3 a)
        {
            return a * k;
        }

        public static V3 operator /(V3 a, double k)
        {
            return a * (1 / k);
        }

        public static double Dot(V3 a, V3 b)
        {
            return a.x * b.x + a.y * b.y + a.z * b.z;
        }

        public static V3 Cross(V3 a, V3 b)
        {
            return new V3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        }

        public double Mag
        {
            get { return Math.Sqrt(Dot(this, this)); }
        }
        public V3 Unit
        {
            get
            {
                double m = Mag;
                return m > 1e-12 ? this / m : new V3(0, 0, 0);
            }
        }

        public V3 Off(V3 n)
        {
            return this - n * Dot(this, n);
        } // the part at right angles to n

        public V3 Cap(double m)
        {
            double a = Mag;
            return a > m ? this * (m / a) : this;
        }
    }

    public struct Air
    {
        public double rho; // kg/m3
        public double p; // kPa
        public double sound; // speed of sound, m/s
    }

    public class World
    {
        public double mu; // gravity, m3/s2
        public double radius; // m
        public double top; // height where the air ends, m
        public V3 spin; // turning of the planet, rad/s
        public Func<double, Air> air; // the air at a height in metres
        public double flat; // how much its own spin flattens it: 1.5 J2 mu R2, m5/s2. 0: a ball, as every planet is in plain KSP

        /// What the flattening adds to the pull at r, seen from the planet's center, m/s2.
        public V3 Bulge(V3 r)
        {
            V3 axis = spin.Unit;
            double d2 = V3.Dot(r, r),
                up = V3.Dot(r, axis),
                k = flat / (d2 * d2 * Math.Sqrt(d2));
            return r * (k * (5 * up * up / d2 - 1)) - axis * (2 * k * up);
        }
    }

    public class Booster
    {
        public double dry = 300; // empty mass, t
        public double f1Sl = 1300; // push of one engine at sea level, kN
        public double f1Vac = 1430; // and in space, kN
        public double ispSl = 300; // specific impulse at sea level, s
        public double ispVac = 330; // and in space, s
        public double cda = 48; // drag area, m2; from the parts' own drag cubes
        public double lift = 14900; // sideways push = lift * q * mach curve * sin^2(tilt)

        public double well3 = 1; // share of the three-engine set's push that is really there, 0 to 1
        public double well13 = 1; // the same for the 13-engine set
        public const int Careful = 9; // what the higher landing burn counts on: the most dead engines it copes with is 5
        public int countOn = 13; // landing engines it counts on, of 13, until they are lit

        /// Share of the 13 engines' push to plan the landing burn with. Below 1 it lights them higher up, so that some
        /// may fail to light. Engines already known to be dead are counted once, not twice.
        public double Planned
        {
            get { return Math.Min(1, countOn / (13 * well13)); }
        }

        /// The part of a set of engines that still pushes, .01 to 1; each engine's share of the thrust is given.
        public static double Working(List<float> shares)
        {
            if (shares == null || shares.Count == 0)
                return 1;
            int alive = 0;
            foreach (float x in shares)
                alive += x > 0 ? 1 : 0;
            return Math.Max(.01, alive / (double)shares.Count);
        }

        public Booster Copy()
        {
            return (Booster)MemberwiseClone();
        }

        public double Thrust(int n, double p)
        {
            double all = Math.Max(0, n * (f1Vac + (f1Sl - f1Vac) * p / 101.325));
            return all * (n == 3 ? well3 : n == 13 ? well13 : 1);
        }

        public double Isp(double p)
        {
            return Math.Max(50, ispVac + (ispSl - ispVac) * p / 101.325);
        }

        public const double SideCda = 480;

        public static double DragMach(double m)
        {
            return m < .8 ? .9
                : m < 1.1 ? .9 + (m - .8) * 1.4
                : m < 3 ? 1.32 - (m - 1.1) * .27
                : .81;
        }

        public static double LiftMach(double m)
        {
            return m < .8 ? .167
                : m < 1 ? .167 - (m - .8) * .21
                : m < 5 ? .125 - (m - 1) * .0156
                : .06;
        }
    }

    public enum Phase
    {
        Wait,
        Flip,
        Boostback,
        Coast,
        Fins,
        Landing13,
        Landing3,
        Hold,
        Caught,
        Lost,
    }

    public struct Craft
    {
        public V3 r; // from the planet's centre, m
        public V3 v; // over the ground, m/s
        public V3 nose; // direction, length 1
        public double mass; // t
        public double prop; // fuel, t
        public double pivot; // turning inertia / (mass * distance from the centre of mass to the engines), m
        public double ground; // height above the real ground below it, m. Counts only when "sees" is set
        public bool sees; // is that height being measured
    }

    public struct Order
    {
        public V3 nose; // where to point
        public int engines; // how many to light
        public double throttle; // 0 to 1
        public bool closeArms; // close the tower's arms now
    }

    public class Guide
    {
        public const double G0 = 9.80665;
        public World w;
        public Booster b;
        public V3 target; // where the centre of mass should end up

        public V3 away; // level, length 1, pointing away from the tower
        public Phase phase = Phase.Wait;
        public double clock; // s since separation
        public double gap = 1e9; // room between the booster and the ship it let go, m; the caller keeps it up to date
        const double Room = 60; // gap it wants before it turns, m
        const double Patience = 15; // it turns anyway after this long: waiting costs fuel, s
        public double inPhase; // s in this phase
        public double miss = -1; // how far off the fall ends, m; -1: not known yet
        public double fall; // s until the end of the fall
        public double height; // above the target, m
        public double need; // fuel needed to get home, t
        public string why = ""; // why it was lost
        public double sideStep = Near; // it aims this far to the side of the tower until the last burn, m
        public double slowFrom = 105; // height where the slow part of the landing burn starts, m
        const double Foot = 3.5; // falling speed 8 m above the arms, m/s
        const double Touch = .5; // and at the arms, m/s
        const double CloseIn = 3; // once the engines burn it aims this far to the side of the tower's middle, m
        const double Near = 15; // m
        public const double Beside = 40; // m, for the safe approach
        public bool check; // the safe approach: it stays lined up beside the tower until the engines have proved themselves
        public string hold = ""; // why the tower can't take it now; empty: it can
        double lower; // how much lower the ground beside the tower is than the place where the arms hold it, m
        bool going; // the checks are passed: in between the arms
        double slid, // s since then
            weak, // s the engines have pushed too little
            waited; // s it has stood ready beside the tower
        const double Level = 8; // so far above the place where the arms hold it it goes in, m
        const double From = 65; // it starts on its way in no higher than this, m
        const double Lead = 1; // the booster leans so much later than it is told to, s
        const double InFor = 15; // and that takes so long, s
        const double Proof = .3; // the engines may take so long to come up to their push, s
        const double Detour = 9; // fuel the way round by the side takes, t
        const double Further = 60; // m
        const double WayIn = 27; // and so many seconds of hovering it still takes from there until the arms have it
        const double Patient = 8; // and it waits so long for a tower that isn't ready, s
        public double tol = 1.6; // how far off the middle the arms accept, m
        double slope = .1; // the boostback burn points this much above level, as a share; below zero: downwards
        bool sloped; // settled for this flight
        double nextLook; // when to work the fall out again, s
        V3 hit; // where the fall ends
        V3 vOld; // speed at the last step
        V3 sum; // steady error while going in between the arms, m s
        bool hasOld;
        bool lined; // over the middle, clear to go down
        bool fine; // the last few m/s of the boostback burn
        V3 aimDir; // direction held for them
        double extra; // drag area added by leaning, m2
        double togo; // speed still to gain in the boostback burn, m/s
        V3 noseOld; // direction at the last step
        V3 turn; // how fast the nose turns, 1/s
        bool hasNose;
        double cda0; // drag area it started with, m2
        double lastMiss = 1e99; // smallest miss so far in this burn, m
        public bool towerCatch = true; // false: land on the ground
        public bool here; // it can't reach its place: it lands on the ground below, whatever its height
        const double TooFar = 1000; // further off than this when the engines are due, it can't get there, m

        public Guide(World w, Booster b)
        {
            this.w = w;
            this.b = b;
            cda0 = b.cda;
        }

        /// The safe approach. SpaceX's booster comes down in the sea unless everything is well. Here the place is clear
        /// ground beside the tower: this far from the arms' middle, and this much lower than where they hold it, m.
        public void Careful(double beside, double drop)
        {
            if (phase >= Phase.Landing13 || here)
                return;
            check = true;
            sideStep = beside;
            lower = drop;
        }

        /// Straight to the tower, as before.
        public void Straight()
        {
            if (phase >= Phase.Landing13 || here)
                return;
            check = false;
            sideStep = Near;
        }

        /// Is it waiting beside the tower, or on its way in?
        public bool Outside
        {
            get { return check && !here && !going; }
        }

        /// Beside the tower, just above the height where the arms hold it: may it go in? All of the push the plan needs
        /// has to be there, the three engines for the last part have to be able to hold it, and the tower has to be free
        /// and working. Too little push while it is still high up: it stays beside the tower for good.
        void GoOrStay(Craft s, Moment m, double dt)
        {
            if (!check || here)
                return;
            bool strong = !late && b.well3 > .6 && Math.Max(m.F3, .5 * m.F13) > 1.05 * m.g * s.mass;
            weak = strong ? 0 : weak + dt;
            V3 off = (s.r - Aim).Off(Up);
            bool still = height < From && off.Mag < 4 && s.v.Off(Up).Mag < 2;
            waited += still && height < Level + 3 ? dt : 0;
            if (!going)
                Decide(s, still);
            slid += going ? dt : 0;
        }

        void Decide(Craft s, bool still)
        {
            if (weak > Proof)
                StayBeside("the landing engines push too little");
            else if (hold != "" && waited > Patient)
                StayBeside(hold);
            else if (still && s.prop < WayIn * s.mass / b.Isp(100) + 3)
                StayBeside("too little fuel left to go in");
            else
                going = still && weak <= 0 && hold == "";
        }

        /// How fast to go down to the height it waits at beside the tower.
        double Waiting
        {
            get { return height > Level ? Math.Sqrt(2 * SlowRate * (height - Level)) : (height - Level) * .3; }
        }

        /// The way in between the arms: smoothly from rest to rest. Where its aim is, how fast that moves and how the
        /// movement changes, from the arms' middle outward.
        void Slide(out double at, out double speed, out double push)
        {
            double x = Math.Min(1, slid / InFor),
                y = 1 - x;
            at = check && !here ? sideStep * (1 - x * x * x * (10 - 15 * x + 6 * x * x)) : 0;
            speed = check && !here ? -sideStep * 30 * x * x * y * y / InFor : 0;
            x = Math.Min(1, (slid > 0 ? slid + Lead : 0) / InFor);
            y = 1 - x;
            push = check && !here ? -sideStep * 60 * x * y * (1 - 2 * x) / (InFor * InFor) : 0;
        }

        void StayBeside(string reason)
        {
            here = true;
            towerCatch = false;
            V3 clear = height > 500 ? Aim + away * Further : Aim; // it may not stop in time: well away from the tower
            target = clear.Unit * (target.Mag - lower);
            away = new V3(0, 0, 0);
            why = reason + ", landing beside the tower";
        }

        /// Flown by hand for a while, or taken back from it: pick up from where the booster really is, not from where
        /// the plan had got to.
        public void Again(Craft s, double q)
        {
            if (phase == Phase.Lost || phase == Phase.Caught)
                return;
            double vy = V3.Dot(s.v, s.r.Unit),
                h = s.r.Mag - target.Mag;
            if (phase < Phase.Fins && vy < -60 && q > 1.5)
                Go(Phase.Fins);
            else if (phase == Phase.Coast && miss > 400 && miss < 1e8 && s.r.Mag - w.radius > .35 * w.top)
            {
                fine = false;
                lastMiss = 1e99;
                nextLook = 0;
                Go(Phase.Flip);
            }
            else if (phase >= Phase.Landing13 && h > lightAt * 1.5 + 500 && vy < -60)
                Go(Phase.Fins);
        }

        public void EnginesCut()
        {
            if (phase == Phase.Boostback && miss < 400)
            {
                togo = 0;
                Go(Phase.Coast);
            }
        } // close enough: the fins make up the rest

        void Go(Phase p)
        {
            phase = p;
            inPhase = 0;
        }

        V3 Up
        {
            get { return target.Unit; }
        }

        public V3 Accel(V3 r, V3 v, double mass, double cda, out double q)
        {
            double R = r.Mag,
                h = R - w.radius;
            V3 a = r * (-w.mu / (R * R * R)) - 2 * V3.Cross(w.spin, v) - V3.Cross(w.spin, V3.Cross(w.spin, r));
            q = 0;
            if (h < w.top)
            {
                Air A = w.air(h);
                double s = v.Mag;
                q = .5 * A.rho * s * s / 1000;
                a = a - v * (q * .8 * cda * Booster.DragMach(s / A.sound) / mass / Math.Max(1, s));
            }
            return a;
        }

        /// Unpowered fall to a height above the target; false if it never gets there.
        V3 vEnd;

        public bool Fall(V3 r, V3 v, double mass, double above, out V3 at, out double t)
        {
            double q,
                stop = target.Mag + above;
            t = 0;
            at = r;
            if (r.Mag <= stop)
                return true;
            while (t < 1500)
            {
                double h = r.Mag - w.radius,
                    dt = h > w.top ? 1
                    : h > w.top * .45 ? .5
                    : .25;
                V3 a = Accel(r, v, mass, b.cda + extra * .7, out q),
                    r1 = r + v * dt + a * (.5 * dt * dt),
                    v1 = v + a * dt,
                    a1 = Accel(r1, v1, mass, b.cda + extra * .7, out q);
                v = v + (a + a1) * (.5 * dt);
                if (r1.Mag <= stop)
                {
                    double k = (r.Mag - stop) / Math.Max(1e-6, r.Mag - r1.Mag);
                    at = r + (r1 - r) * k;
                    t += dt * k;
                    vEnd = v + (v1 - v) * 0;
                    return true;
                }
                r = r1;
                t += dt;
            }
            return false;
        }

        /// Braking burn straight against the motion with 13 engines at part throttle. Where and when it has slowed to
        /// walking pace, and the fuel it took.
        public V3 Brake(V3 r, V3 v, double mass, double f, out double t, out double used)
        {
            t = 0;
            used = 0;
            double q;
            while (t < 200)
            {
                double sp = v.Mag;
                if (sp <= SlowSpeed || V3.Dot(v, r) >= 0)
                    break;
                Air A = w.air(Math.Max(0, r.Mag - w.radius));
                double F = b.Thrust(13, A.p) * f,
                    dt = Math.Min(sp > 120 ? .25 : .1, Math.Max(.02, (sp - SlowSpeed) / (F / mass)));
                V3 a = Accel(r, v, mass, b.cda, out q) - v * (F / mass / sp);
                r = r + v * dt + a * (.5 * dt * dt);
                v = v + a * dt;
                double k = F / (b.Isp(A.p) * G0) * dt;
                used += k;
                mass = Math.Max(b.dry, mass - k);
                t += dt;
                if (r.Mag < target.Mag - 3000)
                    break;
            }
            return r;
        }

        /// Braking in the slow part, m/s2: 2.5 where three engines push hard enough, less for a heavy booster or a dead
        /// engine. Every second spent here costs more than a tonne.
        public double SlowRate
        {
            get
            {
                double spare = b.Thrust(3, 100) / (b.dry + 60) - G0;
                return Math.Max(1, Math.Min(2.5, .45 * spare));
            }
        }

        double SlowSpeed
        {
            get { return Math.Sqrt(Foot * Foot + 2 * SlowRate * (slowFrom - 8)); }
        }
        const double Brakes = .85;
        public double lightAt = 2000;
        public double burnFuel = 60;

        /// Fall, then brake: the whole way down. Keeps lightAt, the height to light the engines, up to date.
        bool Down(V3 r, V3 v, double mass, int tries, out V3 at, out double t)
        {
            at = r;
            t = 0;
            double tb = 0;
            for (int i = 0; i < tries; i++)
            {
                V3 g;
                double from = Math.Min(lightAt, r.Mag - target.Mag - .01);
                if (!Fall(r, v, mass, from, out g, out t))
                    return false;
                at = Brake(g, vEnd, mass, Brakes * b.Planned, out tb, out burnFuel);
                double over = at.Mag - target.Mag - slowFrom;
                if (from < lightAt - 1)
                    break;
                lightAt = Math.Max(300, lightAt - over * .8);
                if (Math.Abs(over) < (tries > 8 ? .5 : 5))
                    break;
            }
            t += tb;
            return true;
        }

        /// From where the plan ends to where it should, on the level. The plan ends "slowFrom" above the target: left in,
        /// that height looked like a miss of some 30 m on a slanting path, and the booster steered to keep it.
        V3 Miss
        {
            get { return (Aim - hit).Off(Up); }
        }

        V3 Aim
        {
            get { return target + away * sideStep; }
        }

        void Look(Craft s, bool force)
        {
            if (clock < nextLook && !force)
                return;
            nextLook = clock + .2;
            double t;
            if (
                !Down(
                    s.r,
                    s.v,
                    Math.Max(b.dry + 5, s.mass * Math.Exp(-togo / (b.Isp(0) * G0))),
                    fine ? 9 : 2,
                    out hit,
                    out t
                )
            )
            {
                miss = 1e9;
                return;
            }
            fall = t;
            miss = (Aim - hit).Off(Up).Mag;
        }

        /// Let go in a steep climb, it burns back pointing slightly down: it then doesn't rise as high and comes back
        /// into the air slower, as on Flight 16 (top about 90 km), for the same fuel. In a flat climb that would cost a
        /// lot of fuel or never get home, so there it points slightly up. Our own choice, from simulated flights.
        double Slope(V3 r, V3 v)
        {
            double rise = V3.Dot(v, r.Unit),
                along = v.Off(r.Unit).Mag,
                steep = rise / Math.Max(1, along);
            bool big = w.radius > 3e6; // a flat climb costs less there
            return .1 - .2 * Math.Max(0, Math.Min(1, big ? (steep - .45) / .15 : (steep - .7) / .2));
        }

        /// Fuel the booster must still have to get home from here if it separated now (tonnes). 1e9: it can't.
        public double FuelNeeded(V3 r0, V3 v0)
        {
            slope = Slope(r0, v0);
            double guess = 250,
                ve = b.Isp(0) * G0,
                F = b.Thrust(13, 0);
            for (int pass = 0; pass < 3; pass++)
            {
                double used = BoostbackFuel(r0, v0, guess, F, ve);
                if (used < 0)
                    return need = 1e9;
                need = used + F * .12 / ve * 10 + burnFuel * 1.12 + 65 + 3 * (13 - b.countOn) + (check ? Detour : 0); // 3 t spare for each it may lack
                need *= 1.03;
                if (Math.Abs(need - guess) < 5)
                    break;
                guess = need;
            }
            return need;
        }

        /// Flies the turn and the boostback burn as a calculation. Fuel burnt, or -1 if it never gets home.
        double BoostbackFuel(V3 r, V3 v, double fuel, double F, double ve)
        {
            const double turning = 14.5; // seconds to wait for room and swing round before the burn
            double mass = b.dry + fuel,
                used = 0,
                burn = 0;
            while (burn <= 200)
            {
                V3 at;
                double t,
                    q;
                if (!Down(r, v, b.dry + burnFuel + 25, used > 0 ? 2 : 8, out at, out t) || t < 5)
                    return -1;
                V3 e = (Aim - at).Off(Up);
                double left = e.Mag / Math.Max(20, t);
                if (left < 6 || used > 0 && left < 40 && V3.Dot(e, v) < 0)
                    return used;
                bool lit = burn >= turning;
                double dt =
                    !lit ? 1
                    : left > 200 ? 2
                    : .5;
                V3 d = (e.Unit + r.Unit * slope).Unit;
                v = v + (Accel(r, v, mass, b.cda, out q) + d * (lit ? F / mass : 0)) * dt;
                r = r + v * dt;
                mass = Math.Max(b.dry, mass - F / ve * (lit ? dt : 0));
                used += lit ? F / ve * dt : 0;
                burn += dt;
            }
            return -1;
        }

        V3 Tilt(V3 axis, V3 side, double sin)
        {
            return (axis * Math.Sqrt(Math.Max(0, 1 - sin * sin)) + side.Unit * sin).Unit;
        }

        bool late; // at full push the 13 engines would stop it only below the arms
        double f13 = .85;

        double Speed(double h)
        {
            return h <= 0 ? 0
                : h < 8 ? (Foot - Touch) / 8 * h + Touch
                : h < slowFrom ? Math.Sqrt(Foot * Foot + 2 * SlowRate * (h - 8))
                : Math.Sqrt(Foot * Foot + 2 * SlowRate * (slowFrom - 8) + 6 * (h - slowFrom));
        }

        /// What every phase needs to know about this moment.
        struct Moment
        {
            public V3 up;
            public double vy, // climbing speed, m/s
                q, // air pressure from the motion, kPa
                mach,
                g,
                F13, // push of 13 and of 3 engines here, kN
                F3;
        }

        public Order Step(Craft s, double dt)
        {
            clock += dt;
            inPhase += dt;
            WatchGround(s);
            Moment m = Read(s);
            CheckLost(s);
            LearnDrag(s, m, dt);
            LearnTurn(s, dt);
            switch (phase)
            {
                case Phase.Wait:
                    return WaitForRoom(s);
                case Phase.Flip:
                case Phase.Boostback:
                    return BurnBack(s, m);
                case Phase.Coast:
                    return CoastBack(s, m);
                case Phase.Fins:
                    return FallOnFins(s, m);
                case Phase.Landing13:
                case Phase.Landing3:
                case Phase.Hold:
                    GoOrStay(s, m, dt);
                    bool slow = height < 50 || -m.vy < SlowSpeed + 4;
                    return phase == Phase.Landing13 && !slow ? AimBurn(s, m) : SetDown(s, m, dt);
                default:
                    return new Order { nose = s.nose };
            }
        }

        Moment Read(Craft s)
        {
            double alt = s.r.Mag - w.radius;
            height = s.r.Mag - target.Mag;
            Air A = alt < w.top ? w.air(alt) : new Air { sound = 300 };
            V3 up = s.r.Unit;
            return new Moment
            {
                up = up,
                vy = V3.Dot(s.v, up),
                q = .5 * A.rho * V3.Dot(s.v, s.v) / 1000,
                mach = s.v.Mag / A.sound,
                g = w.mu / s.r.Mag / s.r.Mag,
                F13 = b.Thrust(13, A.p),
                F3 = b.Thrust(3, A.p),
            };
        }

        /// The real ground counts wherever it comes down. Too far from its place when the engines are due, or already
        /// below the arms: it lands right here, by the measured height, instead of falling on towards a place that is
        /// lower than the ground, or somewhere else.
        void WatchGround(Craft s)
        {
            if (!Sees(s) || phase < Phase.Fins || phase >= Phase.Caught)
                return;
            if (!here && CannotReach(s))
            {
                here = true;
                towerCatch = false;
                away = new V3(0, 0, 0);
                why = "too far from its place, landing on the ground here";
                target = s.r;
            }
            if (!here)
                return;
            V3 below = phase == Phase.Fins && miss < 1e8 ? hit : target;
            target = below.Unit * (s.r.Mag - s.ground);
        }

        bool CannotReach(Craft s)
        {
            double h = s.r.Mag - target.Mag;
            bool due = phase == Phase.Fins && Math.Min(h, s.ground) < lightAt + 1500;
            bool uphill = h - s.ground > 200 && miss > 200; // the land here is higher than its place
            return due && (miss > TooFar || uphill) || h < -40 || h < 150 && CannotCross(s);
        }

        /// Hovering beside its place without the fuel to get across and down: about 7 m/s, and 25 s to line up.
        bool CannotCross(Craft s)
        {
            double off = (s.r - target).Off(Up).Mag,
                time = off / 7 + 25;
            return phase != Phase.Fins && off > 30 && s.prop < time * s.mass / b.Isp(100) + 3;
        }

        /// A measured height that can be true.
        static bool Sees(Craft s)
        {
            return s.sees && Math.Abs(s.ground) < 2e5;
        }

        void CheckLost(Craft s)
        {
            if (phase < Phase.Caught && height < -40)
            {
                Go(Phase.Lost);
                why = "came down below the arms";
            }
            if (phase > Phase.Wait && phase < Phase.Caught && s.prop < .5)
            {
                Go(Phase.Lost);
                why = "ran out of fuel";
            }
        }

        /// Measures the booster's real drag on the way down from how fast the air slows it. Leaning adds drag, which
        /// is counted apart.
        void LearnDrag(Craft s, Moment m, double dt)
        {
            double lean = s.nose.Off(s.v.Unit).Mag;
            bool tailFirst = phase == Phase.Fins && V3.Dot(s.nose, s.v) < 0;
            extra += ((tailFirst ? Booster.SideCda * Math.Min(lean, .15) : 0) - extra) * Math.Min(1, dt);
            if (hasOld && phase == Phase.Fins && m.q > 3 && dt > 0 && lean < .2)
            {
                double unused;
                V3 dv = (s.v - vOld) / dt - Accel(s.r, s.v, s.mass, 0, out unused);
                double c =
                    -V3.Dot(dv, s.v.Unit) * s.mass / (m.q * .8 * Booster.DragMach(m.mach)) - Booster.SideCda * lean;
                c = Math.Max(.4 * cda0, Math.Min(5 * cda0, c));
                b.cda += (c - b.cda) * Math.Min(1, dt / 1.5);
            }
            vOld = s.v;
            hasOld = true;
        }

        /// How fast the nose is turning, smoothed.
        void LearnTurn(Craft s, double dt)
        {
            if (hasNose && dt > 0)
                turn = turn + ((s.nose - noseOld) / dt - turn) * Math.Min(1, dt * 8);
            noseOld = s.nose;
            hasNose = true;
        }

        /// How steeply it was climbing settles the boostback burn, once a flight.
        void Settle(Craft s)
        {
            if (!sloped)
                slope = Slope(s.r, s.v);
            sloped = true;
        }

        /// Just let go: keeps still until Starship is clear.
        Order WaitForRoom(Craft s)
        {
            Settle(s);
            if (inPhase > 2 && gap > Room || inPhase > Patience)
                Go(Phase.Flip);
            return new Order { nose = s.nose };
        }

        /// The flip and the boostback burn: turn towards the tower and burn until the fall ends there.
        Order BurnBack(Craft s, Moment m)
        {
            Settle(s);
            Look(s, false);
            V3 e = (Aim - hit).Off(Up),
                nose = (e.Unit + m.up * slope).Unit;
            double dv = e.Mag / Math.Max(20, fall),
                on = V3.Dot(s.nose, nose);
            if (phase == Phase.Flip)
            { // three engines swing the booster round, as on the real one
                togo = Math.Min(3000, dv);
                if (on > .94)
                {
                    Go(Phase.Boostback);
                    lastMiss = 1e99;
                }
                return new Order
                {
                    nose = nose,
                    engines = 3,
                    throttle = .5,
                };
            }
            togo = dv;
            Order o =
                fine || dv < 9
                    ? FinishBurnBack(s, m, nose, dv)
                    : new Order
                    {
                        nose = nose,
                        engines = 13,
                        throttle = on < .8 ? .1 : Math.Min(1, Math.Max(.06, dv * s.mass / m.F13 / 1.2)),
                    };
            lastMiss = Math.Min(lastMiss, miss);
            return o;
        }

        /// The last few m/s on three engines, for a precise cut-off. If it went a little past, stop: the fins can fly
        /// that, chasing it burns the landing fuel.
        Order FinishBurnBack(Craft s, Moment m, V3 nose, double dv)
        {
            if (!fine)
            {
                fine = true;
                lastMiss = 1e99;
                aimDir = nose;
            }
            if (dv > 1.5)
                aimDir = nose;
            nextLook = 0;
            double rest = V3.Dot(s.nose, nose);
            if (dv < .06 || dv < 1.5 && miss > lastMiss + 6 || dv < 12 && rest < .2)
            {
                togo = 0;
                Go(Phase.Coast);
                return new Order { nose = aimDir };
            }
            double throttle = Math.Min(.8, Math.Max(.02, dv * s.mass / m.F3 / 1.2));
            return new Order
            {
                nose = aimDir,
                engines = 3,
                throttle = rest < .8 && dv > 1.5 ? 0 : throttle,
            };
        }

        /// Engines off, above the air: upright, then tail first as it starts to fall.
        Order CoastBack(Craft s, Moment m)
        {
            Look(s, false);
            if (m.vy < 0 && m.q > 1.5)
                Go(Phase.Fins);
            return new Order { nose = m.vy > -60 ? m.up : -s.v.Unit };
        }

        /// Tail first through the air, steered by the grid fins, until it's time to light the engines.
        Order FallOnFins(Craft s, Moment m)
        {
            Look(s, false);
            V3 back = -s.v.Unit,
                e = Miss.Off(back);
            double go = Math.Max(4, fall - 18),
                want = 5 * e.Mag / (go * go),
                sin = Math.Sqrt(want * s.mass / Math.Max(1, m.q * b.lift * Booster.LiftMach(m.mach)));
            if (height < lightAt + 1500)
            {
                double time,
                    used;
                V3 stop = Brake(s.r + s.v * .3, s.v, s.mass, Brakes * b.Planned, out time, out used);
                if (stop.Mag - target.Mag <= slowFrom)
                {
                    f13 = Brakes * b.Planned;
                    Go(Phase.Landing13);
                }
            }
            // lean away from where it should go: the air pushes the other way
            return new Order { nose = Tilt(back, -e, Math.Min(sin, .12)) };
        }

        /// The fast part of the landing burn: throttle for the right height, lean for the right place.
        Order AimBurn(Craft s, Moment m)
        {
            if (clock >= nextLook)
            {
                nextLook = clock + .1;
                double time,
                    used,
                    unused;
                hit = Brake(s.r, s.v, s.mass, f13, out time, out used);
                V3 harder = Brake(s.r, s.v, s.mass, f13 * 1.04, out unused, out used);
                double over = hit.Mag - target.Mag - slowFrom,
                    slope = (harder.Mag - hit.Mag) / (f13 * .04);
                if (slope > 1)
                    f13 = Math.Max(.15, Math.Min(1, f13 - Math.Max(-.1, Math.Min(.1, over / slope))));
                late = f13 > .97 && hit.Mag < target.Mag;
                fall = Math.Max(2.5, time);
                miss = (Aim - hit).Off(Up).Mag;
            }
            V3 back = -s.v.Unit,
                e = Miss.Off(back);
            if (!check && inPhase > 1)
                sideStep = Math.Min(sideStep, CloseIn); // the engines burn, so it may come in towards the tower
            double go = Math.Max(5, fall),
                sin = 5 * e.Mag / (go * go) * s.mass / Math.Max(1, f13 * m.F13),
                most = Math.Min(.17, .5 * f13 * m.F13 / Math.Max(1, m.q * b.lift * Booster.LiftMach(m.mach)));
            if (-m.vy < 0)
                Go(Phase.Landing3);
            V3 nose = Tilt(back, e, Math.Min(sin, most)),
                over12 = nose.Off(m.up);
            if (-m.vy < SlowSpeed + 60 && over12.Mag > .208)
                nose = Tilt(m.up, over12, .208); // near the end of the burn, never more than 12 degrees from upright
            return new Order
            {
                nose = nose,
                engines = 13,
                throttle = f13,
            };
        }

        /// The slow part: line up beside the arms, go in between them and hold there.
        Order SetDown(Craft s, Moment m, double dt)
        {
            // swinging the engines to turn also shoves the booster sideways, the wrong way. The point "pivot" metres
            // above the centre of mass doesn't feel that, so steer that point instead
            V3 up = m.up,
                off = (s.r - target).Off(up),
                po = off + s.nose.Off(up) * s.pivot,
                pv = s.v.Off(up) + turn.Off(up) * s.pivot;
            lastDt = dt;
            double aside,
                moving,
                shift;
            Slide(out aside, out moving, out shift);
            V3 wide = off; // from the arms' middle; from here on "off" counts from where it should be now
            off = off - away * aside;
            po = po - away * aside;
            pv = pv - away * moving;
            double want = LineUp(off, s.v.Off(up) - away * moving, s.nose.Off(up), dt),
                ay = Upward(s, m, Math.Min(want, aside > .5 ? Waiting : want));
            V3 a = up * ay + Across(off, po, pv, ay) + away * shift;
            double thrust = a.Mag * s.mass;
            if (phase == Phase.Landing13 && thrust < .97 * m.F3)
                Go(Phase.Landing3);
            else if (phase != Phase.Landing13 && thrust > 1.05 * m.F3 && -m.vy > want + 2.5)
                Go(Phase.Landing13);
            int engines = phase == Phase.Landing13 ? 13 : 3;
            if (phase == Phase.Landing3 && height < 1.5)
                Go(Phase.Hold);
            if (phase == Phase.Hold && height > 6)
                Go(Phase.Landing3);
            return new Order
            {
                nose = a.Unit,
                engines = engines,
                throttle = Math.Max(0, Math.Min(1, thrust / (engines == 13 ? m.F13 : m.F3))),
                closeArms = height < 14 && wide.Mag < 2.5,
            };
        }

        /// The sideways push to ask for, m/s2, to come to rest where it should be.
        V3 Across(V3 off, V3 po, V3 pv, double ay)
        {
            V3 want = (po * -.16 - sum * .006).Cap(Math.Min(off.Mag > 40 ? 9 : 7, Math.Sqrt(1.6 * po.Mag)));
            return ((want - pv) * .5).Cap((off.Mag > 15 ? .2 : .12) * ay);
        }

        double sink; // builds up while it sinks faster or slower than asked, because the push or the weight is a few % off

        /// The falling speed to have now. It doesn't go in between the arms until it's lined up.
        double lastDt;

        double LineUp(V3 off, V3 drift, V3 lean, double dt)
        {
            double h = height,
                want = Speed(h);
            if (off.Mag < 3 && (h < 66 || drift.Mag < 1 && lean.Mag < .05 && turn.Off(Up).Mag < .02))
                lined = true;
            else if (off.Mag > (h > 66 ? 3.5 : 5) && h > 58)
                lined = false;
            if (lined || off.Mag < 15 && drift.Mag < 1)
                sum = (sum + off * dt).Cap(60); // also while waiting, against a steady wind, but not while still crossing
            if (lined)
                return want;
            return Math.Min(want, h > 74 ? Math.Sqrt(2 * SlowRate * (h - 74)) : Math.Max(-4, (h - 74) * .3));
        }

        /// The upward push to ask for, m/s2, to reach the wanted falling speed.
        double Upward(Craft s, Moment m, double want)
        {
            double h = height,
                drag = m.q * .8 * b.cda * Booster.DragMach(m.mach) / s.mass,
                slowing = h < 8 || want < 1 ? 0
                : h < slowFrom ? SlowRate
                : 3;
            double ay = m.g + slowing + 1.2 * (-m.vy - want) - (m.vy < 0 ? drag : 0);
            if (h < slowFrom)
                sink = Math.Max(-4, Math.Min(4, sink + (-m.vy - want) * lastDt));
            ay += .25 * sink;
            if (h <= 0)
                ay = m.g - .8 * m.vy - .5 * h + .25 * sink;
            return Math.Max((phase == Phase.Landing13 ? .3 : .7) * m.g, ay);
        }

        public Guide Copy()
        {
            var g = (Guide)MemberwiseClone();
            g.b = b.Copy();
            return g;
        }

        /// Flies the rest of the way as a calculation, for when the booster is too far away for KSP to simulate it.
        /// Same guidance, simpler booster: it can lean at 6 degrees a second.
        public bool Finish(Craft s, out double time, out double left)
        {
            s.sees = false; // only the real booster measures its height
            s.pivot = 0;
            const double dt = .05;
            double arms = 0;
            time = 0;
            while (time < 1200)
            {
                Order o = Step(s, dt);
                time += dt;
                if (phase == Phase.Lost)
                    break;
                arms = Math.Max(0, Math.Min(1, arms + (o.closeArms ? dt : -dt) / 5));
                if ((arms >= 1 || !towerCatch) && InReach(s))
                {
                    phase = Phase.Caught;
                    break;
                }
                s.nose = Swing(s, o.nose, .105 * dt);
                Move(ref s, o, dt);
            }
            left = s.prop;
            return phase == Phase.Caught;
        }

        /// The nose after turning towards an aim by at most so many radians.
        static V3 Swing(Craft s, V3 aim, double most)
        {
            V3 nose = s.nose;
            double ang = Math.Atan2(V3.Cross(nose, aim).Mag, V3.Dot(nose, aim)),
                step = Math.Min(ang, most);
            if (ang <= 1e-6)
                return nose;
            V3 side = aim.Off(nose);
            if (side.Mag < 1e-6)
                side = V3.Cross(nose, s.r).Mag > 1e-6 ? V3.Cross(nose, s.r) : new V3(nose.y, -nose.x, 0);
            return (nose * Math.Cos(step) + side.Unit * Math.Sin(step)).Unit;
        }

        /// Gravity, air and engines for one step.
        void Move(ref Craft s, Order o, double dt)
        {
            double q,
                h = s.r.Mag - w.radius;
            Air A = h < w.top ? w.air(h) : new Air { sound = 300 };
            V3 a = Accel(s.r, s.v, s.mass, 0, out q);
            if (q > 0)
            {
                V3 vu = s.v.Unit,
                    vp = vu.Off(s.nose);
                double sn = vp.Mag,
                    M = s.v.Mag / A.sound,
                    drag = q * .8 * (b.cda + Booster.SideCda * sn) * Booster.DragMach(M) / s.mass,
                    lift = sn < .7 ? q * b.lift * Booster.LiftMach(M) * sn * sn / s.mass : 0;
                a = a - vu * drag - vp.Unit * lift;
            }
            double F = o.engines == 0 ? 0 : b.Thrust(o.engines, A.p) * o.throttle,
                use = Math.Min(s.prop, F / (b.Isp(A.p) * G0) * dt);
            a = a + s.nose * (F / s.mass);
            s.prop -= use;
            s.mass -= use;
            s.v = s.v + a * dt;
            s.r = s.r + s.v * dt;
        }

        public double still = 1.5;
        public double upright = .996;

        public bool InReach(Craft s)
        {
            V3 up = Up;
            return height < .4
                && height > -1.6
                && (s.r - target).Off(up).Mag < tol
                && s.v.Mag < still
                && V3.Dot(s.nose, up) > upright;
        }
    }

    /// The arms' shock absorber: starts with the booster's own movement and brings it to rest without a jolt or a
    /// bounce. Three for position, three for lean.
    public class Damper
    {
        public V3 p,
            v,
            lean,
            spin;
        public double rate = 1.2;
        public double peak,
            sink; // peak: hardest pull, m/s2. sink: furthest drop, m

        public void Step(double dt)
        {
            V3 a = p * (-rate * rate) - v * (2 * rate),
                b = lean * (-rate * rate) - spin * (2 * rate);
            peak = Math.Max(peak, a.Mag);
            v = v + a * dt;
            p = p + v * dt;
            spin = spin + b * dt;
            lean = lean + spin * dt;
            sink = Math.Min(sink, p.y);
        }

        public bool Still
        {
            get { return p.Mag < .01 && v.Mag < .01 && lean.Mag < .001 && spin.Mag < .001; }
        }
    }

    /// Points the booster: works out pitch, yaw and roll commands (-1..1) from the turn still to make, the spin and
    /// the turning force available.
    public static class Attitude
    {
        public static V3 Command(V3 err, V3 rate, V3 inertia, V3 torque)
        {
            return new V3(
                One(err.x, rate.x, inertia.x, torque.x),
                One(err.y, rate.y, inertia.y, torque.y),
                One(err.z, rate.z, inertia.z, torque.z)
            );
        }

        static double One(double e, double w, double I, double T)
        {
            if (T <= 1e-6 || I <= 1e-6)
                return 0;
            double a = T / I,
                s = Math.Abs(e),
                k = Math.Min(1.5, Math.Sqrt(a) * 2.6 + .15),
                want = Math.Sign(e) * Math.Min(k * s, Math.Min(.35, Math.Sqrt(a * s)));
            return Math.Max(-1, Math.Min(1, (want - w) * 2.5 * k * I / T));
        }

        /// Turn (axis times angle) that brings nose onto want, plus roll that brings side onto wantSide.
        public static V3 Error(V3 nose, V3 want, V3 side, V3 wantSide)
        {
            V3 c = V3.Cross(nose, want);
            double s = c.Mag,
                k = V3.Dot(nose, want),
                ang = Math.Atan2(s, k);
            V3 e =
                s > 1e-6 ? c * (ang / s)
                : k < 0 ? side * Math.PI
                : new V3(0, 0, 0);
            if (k > .8)
            {
                V3 a = side.Off(nose).Unit,
                    b = wantSide.Off(nose).Unit;
                e = e + nose * Math.Atan2(V3.Dot(V3.Cross(a, b), nose), V3.Dot(a, b));
            }
            return e;
        }
    }
}
