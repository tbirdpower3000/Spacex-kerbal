// Starship's way home from orbit to a chosen spot: when to brake, how to steer the belly-first fall, and the landing
// burn onto the spot. Plain maths, no KSP.
// Real burns only: the ship pays for the braking burn and the landing with its own fuel, and nothing is moved by hand.
// Steering is the real idea: the nose stays about 65 degrees off the airflow, so the belly makes lift. Rolling that
// lift left or right moves the landing point sideways, and raising or lowering the nose moves it nearer or further.
using System;

namespace StarshipAutopilot
{
    public enum Way
    {
        None,
        Up, // back to orbit, from a way down that misses
        Fix, // a push that brings the way down to the tower
        Wait,
        Turn,
        Brake,
        Coast,
        Fall,
        Land,
    }

    public class Home
    {
        public World w;
        public Way way = Way.None;
        public V3 goal; // where the ship's foot should end up, from the planet's centre, in the axes of this moment
        public V3 away; // level, away from that tower

        public bool arms; // a tower catches it there
        public bool narrow; // the last stage: from here on it goes for the tower itself
        const double Beside = 250; // until then it aims this far beside the tower, on the open side, m
        public double burnAt = -1; // moment to brake, s of game time; -1: not planned
        public double sideMiss; // how far to the side that pass is, m
        public double miss = -1; // how far off the way down ends now, m
        public double wait; // s until the middle of the burn
        public double lead; // the engines start this long before it, s
        public double brakeV; // size of the burn, m/s
        public double low; // how low the braking burn aims, m from the planet's centre
        public string why = ""; // why it could not go on
        public double kD = 1; // real drag over the figures below, learned on the way down
        public double kL = 1; // the same for lift
        double size = 1; // the ship's length over V3's
        public double alpha; // steering: nose angle on top of the usual, radians
        public double bank; // steering: roll, radians
        public double stopAt = 1500; // height where the flip starts, m
        public double cap; // how far to the side it can steer, m
        double nextLook; // when to work the fall out again, s of game time
        double lastMiss = 1e99; // m
        bool sure; // the moment to brake was worked out again shortly before it
        double clockOld; // time of the last step, s
        V3 vOld; // speed at the last step
        bool hasOld;
        double lookAlpha; // alpha and bank as flown: they follow slowly
        double lookBank;

        public static double Deep = 0;

        public Home(World w)
        {
            this.w = w;
            low = w.radius + Deep * w.top;
        }

        static double Clamp(double x, double a, double b)
        {
            return x < a ? a
                : x > b ? b
                : x;
        }

        public static V3 Turn(V3 v, V3 k, double a)
        {
            return v * Math.Cos(a) + V3.Cross(k, v) * Math.Sin(a) + k * (V3.Dot(k, v) * (1 - Math.Cos(a)));
        }

        /// Drag area and lift area, m2, for this much nose angle and Mach number. Fitted to KSP's log of the return on
        /// 2026-12-31 (326 t, 67 km down to 4 km); kD and kL correct them during the fall.
        public static double Drag(double a, double M)
        {
            double c = Math.Cos(a),
                b = M < .75 ? 225
                : M < .9 ? 225 + (M - .75) * 600
                : M < 1.1 ? 315 + (M - .9) * 650
                : M < 1.4 ? 445 - (M - 1.1) * 170
                : M < 2 ? 394 - (M - 1.4) * 230
                : 256;
            return b * (1 - .95 * c * c);
        }

        /// How much harder the air brakes above Mach 5, from KSP's Physics.cfg (DRAG_MULTIPLIER). A return from the real
        /// Earth's orbit starts at Mach 25; the fit above only saw Kerbin's Mach 7.
        public static double Fast(double M)
        {
            return M < 5 ? 1
                : M < 10 ? 1 + (M - 5) * .0833
                : M < 14 ? 1.417 + (M - 10) * .0208
                : M < 25 ? 1.5 + (M - 14) * .0076
                : 1.583;
        }

        /// How much harder it brakes in very thin air, from the same file (DRAG_PSEUDOREYNOLDS). x: density times speed.
        public static double Thin(double x)
        {
            double l = Math.Log10(Math.Max(1e-4, x));
            return l > 0 ? 1
                : l > -1 ? 1 + .2 * l * l
                : l > -2 ? 1.2 - (l + 1) * .8
                : 2 - (l + 2) * .5;
        }

        public static double Lift(double a, double M)
        {
            double k =
                M < 1.5 ? 45
                : M < 2.4 ? 45 + (M - 1.5) * 20
                : M < 4 ? 63 + (M - 2.4) * 71
                : 176;
            return k * Math.Sin(2 * a);
        }

        /// Nose angle off the airflow at this speed: 65 degrees while it's hot, lying flat by 450 m/s. "more" is the
        /// steering.
        static double Lean(double sp, double more)
        {
            double k = Clamp((sp - 450) / 750, 0, 1);
            return (90 - (25 - more * 57.29578) * k) / 57.29578;
        }

        V3 Pull(V3 r, V3 v, double m, double a, double roll, out double q)
        {
            double R = r.Mag,
                h = R - w.radius;
            V3 acc = r * (-w.mu / (R * R * R)) - 2 * V3.Cross(w.spin, v) - V3.Cross(w.spin, V3.Cross(w.spin, r));
            if (w.flat > 0)
                acc = acc + w.Bulge(r);
            q = 0;
            if (h >= w.top)
                return acc;
            Air A = w.air(h);
            double s = v.Mag,
                M = s / A.sound;
            q = .5 * A.rho * s * s / 1000;
            if (q < 1e-7)
                return acc;
            V3 d = v / s;
            acc = acc - d * (q * kD * Drag(a, M) * Fast(M) * Thin(A.rho * s) / m);
            V3 up = (r / R).Off(d);
            if (up.Mag > .02 && a < 1.5707)
                acc = acc + Turn(up.Unit, d, roll) * (q * kL * Lift(a, M) / m);
            return acc;
        }

        /// Falls from here with the same steering all the way, to a height above sea level. Where that brings it down,
        /// and when: the flip and the landing burn are flown ahead too.
        public bool Fall(V3 r, V3 v, double m, double more, double roll, double stop, out V3 at, out double t)
        {
            t = 0;
            at = r;
            double q,
                end = w.radius + stop;
            while (t < 6000)
            {
                double h = r.Mag - w.radius,
                    sp = v.Mag,
                    dt = h > w.top ? 5
                    : h > .75 * w.top ? 2
                    : sp > 450 ? 1
                    : .5;
                if (h > w.top && V3.Dot(r, v) < 0)
                    dt = Clamp((h - w.top) / Math.Max(1, -V3.Dot(r, v) / r.Mag) * .5, .5, 5);
                V3 a = Pull(r, v, m, Lean(sp, more), roll, out q),
                    r1 = r + v * dt + a * (.5 * dt * dt),
                    v1 = v + a * dt,
                    b = Pull(r1, v1, m, Lean(v1.Mag, more), roll, out q);
                v = v + (a + b) * (.5 * dt);
                if (r1.Mag <= end)
                {
                    double k = Clamp((r.Mag - end) / Math.Max(1e-6, r.Mag - r1.Mag), 0, 1);
                    at = r + (r1 - r) * k;
                    t += k * dt;
                    V3 u = at.Unit;
                    double vy = Math.Max(40, -V3.Dot(v, u));
                    double took;
                    carry = burn.Carry(
                        u,
                        Math.Max(0, at.Mag - goal.Mag),
                        v.Off(u),
                        vy,
                        m,
                        (flat ? heading : v.Off(u)).Off(v.Unit).Unit,
                        out took
                    );
                    at = at + carry;
                    return true;
                }
                r = r1;
                t += dt;
                if (h > 40 * w.top)
                    return false;
            }
            return false;
        }

        /// The speed change that brings the low point down to "low", backwards along the path. Metres a second.
        public double Need(V3 r, V3 vi)
        {
            double lo = 0,
                hi = vi.Mag * .8;
            for (int i = 0; i < 40; i++)
            {
                double x = (lo + hi) / 2;
                if (Lowest(r, vi * (1 - x / vi.Mag)) > low)
                    lo = x;
                else
                    hi = x;
            }
            return hi;
        }

        double Lowest(V3 r, V3 vi)
        {
            double e = V3.Dot(vi, vi) / 2 - w.mu / r.Mag,
                a = -w.mu / 2 / e,
                hh = V3.Cross(r, vi).Mag;
            return a * (1 - Math.Sqrt(Math.Max(0, 1 - hh * hh / (w.mu * a))));
        }

        static double Angle(V3 a, V3 b, V3 n)
        {
            double x = Math.Atan2(V3.Dot(V3.Cross(a, b), n), V3.Dot(a, b));
            return x < 0 ? x + 2 * Math.PI : x;
        }

        /// Looks ahead through up to a day and a bit of orbits for the first pass that comes near enough to the spot,
        /// and sets the moment to brake. soonest: s from now that the burn can start.
        public bool Plan(V3 r, V3 v, double m, double now, double soonest = 90)
        {
            why = "";
            burnAt = -1;
            V3 vi = v + V3.Cross(w.spin, r),
                n = V3.Cross(r, vi).Unit;
            double e = V3.Dot(vi, vi) / 2 - w.mu / r.Mag;
            if (e >= 0 || -w.mu / 2 / e > 1.6 * w.radius)
            {
                why = "Too high: first brake into a low orbit.";
                return false;
            }
            double year = 2 * Math.PI * Math.Sqrt(Math.Pow(-w.mu / 2 / e, 3) / w.mu),
                theta,
                fly;
            V3 at;
            if (!Try(r, vi, m, out theta, out fly, out at, n, 0))
            {
                why = "Can't work out a way down from this orbit.";
                return false;
            }
            cap = strict * SideReach(r, vi, m);
            double best = FindPass(r, vi, n, theta, fly, year, now, soonest);
            if (burnAt < 0)
            {
                string km = Math.Abs(best / 1000).ToString("F0");
                why = "No pass comes near enough to Starbase: the closest is " + km + " km to the side.";
                return false;
            }
            Sharpen(r, vi, m, n, year, now);
            if (burnAt < now + 5 && soonest < 2 * year)
                return Plan(r, v, m, now, soonest + 200); // that pass turned out to be over: the next one
            V3 p,
                u;
            Coast(r, vi, Math.Max(0, burnAt - now), out p, out u);
            brakeV = Need(p, u);
            return true;
        }

        const double Share = .4; // four fifths of what it can steer to one side, the rest is for errors

        /// How far lift can push the landing point sideways, from a sharp roll all the way down. Metres.
        double SideReach(V3 r, V3 vi, double m)
        {
            V3 left,
                right,
                vb = vi * (1 - Need(r, vi) / vi.Mag) - V3.Cross(w.spin, r);
            double time;
            Fall(r, vb, m, 0, .9, stopAt, out left, out time);
            Fall(r, vb, m, 0, -.9, stopAt, out right, out time);
            return Share * (left - right).Mag;
        }

        /// Follows the orbit until the spot passes under the place the ship would land, near enough to the side. Sets
        /// burnAt and sideMiss. Returns the nearest pass, metres.
        double FindPass(V3 r, V3 vi, V3 n, double theta, double fly, double year, double now, double first)
        {
            V3 k = w.spin.Unit,
                p = r,
                u = vi,
                a = Weight(r);
            double W = w.spin.Mag,
                day = 2 * Math.PI / Math.Max(1e-9, W),
                dt = year / 720,
                best = 1e99,
                last = 9,
                t = 0;
            while (t < Math.Max(day * 1.15, 3 * year))
            {
                Fly(ref p, ref u, ref a, dt);
                t += dt;
                if (t < first)
                    continue;
                if (w.flat > 0)
                    n = V3.Cross(p, u).Unit; // a flattened planet turns the orbit, the real Earth by several degrees a day
                V3 G = Turn(goal, k, W * (t + fly));
                double d = Angle(p, G.Off(n), n) - theta;
                if (d > Math.PI)
                    d -= 2 * Math.PI;
                if (d < -Math.PI)
                    d += 2 * Math.PI;
                double side = Math.Asin(Clamp(V3.Dot(G.Unit, n), -1, 1)) * w.radius;
                if (last > 0 && d <= 0 && last < .5)
                {
                    if (Math.Abs(side) < Math.Abs(best))
                        best = side;
                    if (Math.Abs(side) < cap)
                    {
                        burnAt = now + t + d / (last - d + 1e-12) * dt;
                        sideMiss = side;
                        break;
                    }
                }
                last = d;
            }
            return best;
        }

        /// Flies the whole way down from the chosen moment and moves the moment by what's left over.
        void Sharpen(V3 r, V3 vi, double m, V3 n, double year, double now)
        {
            double was = 0, // the error and the moment before, s: on a long orbit the speed changes, and with it the place
                then = 0;
            for (int i = 0; i < 20; i++)
            {
                V3 p,
                    u,
                    at;
                double theta,
                    fly,
                    T = burnAt - now;
                Coast(r, vi, T, out p, out u);
                if (w.flat > 0)
                    n = V3.Cross(p, u).Unit;
                if (!Try(p, u, m, out theta, out fly, out at, n, 0))
                    break;
                V3 G = Turn(goal, w.spin.Unit, w.spin.Mag * (T + fly));
                double d = Angle(p, G.Off(n), n) - theta;
                if (d > Math.PI)
                    d -= 2 * Math.PI;
                if (w.flat > 0)
                    sideMiss = Math.Asin(Clamp(V3.Dot(G.Unit, n), -1, 1)) * w.radius;
                double dT = d / (2 * Math.PI) * year,
                    slope = i > 0 && burnAt != then ? (dT - was) / (burnAt - then) : -1;
                was = dT;
                then = burnAt;
                dT = dT / -Clamp(slope, -4, -.25);
                burnAt += dT;
                if (Math.Abs(dT) < .05)
                    break;
            }
        }

        /// What the planet pulls at r, m/s2.
        V3 Weight(V3 r)
        {
            V3 g = r * (-w.mu / Math.Pow(r.Mag, 3));
            return w.flat > 0 ? g + w.Bulge(r) : g;
        }

        /// One step along the orbit, gravity only.
        void Fly(ref V3 p, ref V3 u, ref V3 a, double dt)
        {
            V3 p1 = p + u * dt + a * (.5 * dt * dt),
                a1 = Weight(p1);
            u = u + (a + a1) * (.5 * dt);
            p = p1;
            a = a1;
        }

        void Coast(V3 r, V3 vi, double T, out V3 p, out V3 u)
        {
            p = r;
            u = vi;
            int n = Math.Max(1, (int)(T / 4));
            double dt = T / n;
            V3 a = Weight(p);
            for (int i = 0; i < n; i++)
                Fly(ref p, ref u, ref a, dt);
        }

        // braking here all at once: the angle flown from there to the landing, seen from the stars, and the time
        bool Try(V3 p, V3 u, double m, out double theta, out double fly, out V3 at, V3 n, double roll)
        {
            V3 ub = u * (1 - Need(p, u) / u.Mag);
            theta = 0;
            bool ok = Fall(p, ub - V3.Cross(w.spin, p), m, 0, roll, stopAt, out at, out fly);
            if (!ok)
                return false;
            V3 A = Turn(at, w.spin.Unit, w.spin.Mag * fly);
            theta = Angle(p, A.Off(n), n);
            return true;
        }

        // until they are measured, drag is planned a little high and lift a little low: coming down long is easy to lose on
        // the way, coming down short can't be made up. In the simulator it reaches the tower with both 20 % off
        const double Heavy = 1.08,
            Weak = .85;

        public void Start()
        {
            way = Way.Wait;
            lost = narrow = going = sure = false;
            slid = weak = sound = idle = 0;
            burnAt = -1;
            alpha = bank = 0;
            kD = Heavy * size;
            kL = Weak * size;
            nextLook = 0;
            hasOld = flat = false;
            lastMiss = 1e99;
            waited = hung = 0;
            lastTime = -1;
            tower = drift = new V3(0, 0, 0);
        }

        /// The air pushes harder on a longer ship. The figures above are V3's, so what was learned grows with it.
        public void Resize(double by)
        {
            kD *= by / size;
            kL *= by / size;
            size = by;
        }

        /// One step. True while this part of the flight is its business; the flip and landing burn use Aim().
        /// In stages, as real vehicles do it: until it falls flat, slowly and under control, it aims beside the tower.
        /// If the steering fails before that, it comes down there and not on the tower.
        public bool Go(Flight s, ShipOrder o)
        {
            V3 place = goal;
            if (arms && (!narrow || check))
                goal = (goal + away * (narrow ? Clearly : Beside)).Unit * goal.Mag;
            bool mine = Stage(s, o);
            goal = place;
            return mine;
        }

        bool Stage(Flight s, ShipOrder o)
        {
            o.aim = true;
            o.throttle = 0;
            o.engines = -1;
            stopAt = goal.Mag - w.radius + Math.Max(300, o.flipAt);
            double dt = s.time - clockOld;
            clockOld = s.time;
            V3 vi = s.v + V3.Cross(w.spin, s.r);
            if (way >= Way.Coast)
                TurnBack(s, vi);
            if (way == Way.Up)
                return ClimbBack(s, o, vi);
            if (way == Way.Fix)
                return PushOver(s, o);
            if (way >= Way.Coast)
                return Descend(s, o, dt);
            if (way == Way.Wait)
                return WaitForBurn(s, o, vi);
            FaceBackwards(s, o, vi);
            if (way == Way.Turn)
                return TurnForBurn(s, o);
            return Braking(s, o, vi, dt);
        }

        // ---- the way down misses the tower: a push that brings it there, or back to orbit and down on the right pass

        /// Fuel to keep for the way down after that, t. Set afresh by the ship's guidance; below 0: no second try.
        public double spare = -1;
        const double Turnable = .8, // it turns to burn only above this much of the air's height: lower, the air holds it
            Free = 1.1, // the lowest point of the new orbit, in heights of the air
            Skim = .8, // and on the first round after the burn, when it is already lower than that
            Swinging = 25, // s it may take to turn from heat shield first to the burn
            Gently = 20, // it pushes no harder than this, m/s2
            Shove = 400, // and no more than this much to shift the way down, m/s: after that it comes in too fast
            Near = 4000, // m: the steering does the rest
            AirFree = .35, // so much of what the nose can do for a longer or shorter way counts above the air, where a push is
            InAir = .8, // cheap, and so much inside it
            Touchy = .01; // 1 m/s may not move the place it comes down by more than this part of the planet's radius
        const int Tries = 3; // so many burns; then it lands where it can
        double nextDoubt;
        int doubts,
            tries;
        bool round; // out of the deep air, on the way to the highest point

        /// It sets off from a path that already ends in the air: no braking burn, straight to the steering.
        public void StartDown()
        {
            Start();
            way = Way.Coast;
            nextDoubt = 0;
            doubts = tries = 0;
        }

        /// Starbase out of reach for the steering? Then the cheaper of the two ways to get there, if the fuel allows one.
        /// Two looks have to agree.
        void TurnBack(Flight s, V3 vi)
        {
            double h = s.r.Mag - w.radius;
            if (spare < 0 || lost || way == Way.Land || tries >= Tries || h < Turnable * w.top || s.time < nextDoubt)
                return;
            nextDoubt = s.time + 3;
            doubts = Misses(s, vi) ? doubts + 1 : 0;
            if (doubts < 2)
                return;
            double over = FuelOver(s, out left),
                up = FuelUp(s, vi);
            if (Math.Min(over, up) > s.prop - spare)
                return;
            way = over < up ? Way.Fix : Way.Up;
            workedAt = pushedAt = s.time;
            round = false;
            topAt = -1;
            doubts = 0;
            tries++;
        }

        /// The place lies outside all that lift can reach from here.
        public bool Misses(Flight s, V3 vi)
        {
            double longest = -1e99,
                shortest = 1e99,
                right = -1e99,
                left = 1e99,
                straight = 0,
                t;
            V3 n = V3.Cross(s.r, vi).Unit;
            for (int i = 0; i < 5; i++)
            {
                V3 at;
                if (!Fall(s.r, s.v, s.mass, i == 1 ? .26 : i == 2 ? -.14 : 0, i == 3 ? 1 : i == 4 ? -1 : 0, stopAt, out at, out t))
                    return i == 0; // it doesn't come down by itself, in an orbit that only grazes the air: back up, and down on the right pass
                if (i == 0 && V3.Dot(at.Unit, goal.Unit) < .5)
                    return true; // far round the planet
                double over = Along(at, s.r, vi),
                    side = V3.Dot(at - goal.Unit * at.Mag, n);
                if (i == 0)
                    straight = over;
                longest = Math.Max(longest, over);
                shortest = Math.Min(shortest, over);
                right = Math.Max(right, side);
                left = Math.Min(left, side);
            }
            double sure = s.r.Mag > w.radius + .85 * w.top ? AirFree : InAir;
            return straight + sure * (longest - straight) < 0 || straight + sure * (shortest - straight) > 0 || right < 0 || left > 0;
        }

        public double touchy; // how far 1 m/s moves the place it comes down then, m

        /// The change of speed that brings the way down to the tower, in the axes of this moment, found in a few steps.
        bool Over(Flight s, out V3 push)
        {
            push = new V3(0, 0, 0);
            V3 up = s.r.Unit,
                f = s.v.Off(up).Unit,
                l = V3.Cross(up, f),
                hit,
                hf,
                hl;
            double t;
            const double Bit = 4; // m/s
            for (int i = 0; i < 8; i++)
            {
                V3 v = s.v + push;
                if (!Fall(s.r, v, s.mass, 0, 0, stopAt, out hit, out t)
                    || !Fall(s.r, v + f * Bit, s.mass, 0, 0, stopAt, out hf, out t)
                    || !Fall(s.r, v + l * Bit, s.mass, 0, 0, stopAt, out hl, out t))
                    return false;
                V3 u = hit.Unit,
                    e = (goal.Unit * hit.Mag - hit).Off(u),
                    a = (hf - hit) / Bit,
                    b = (hl - hit) / Bit;
                touchy = a.Mag;
                if (e.Mag < Near)
                    return push.Mag < Shove && touchy < Touchy * w.radius;
                double aa = V3.Dot(a, a),
                    bb = V3.Dot(b, b),
                    ab = V3.Dot(a, b),
                    det = aa * bb - ab * ab;
                if (det < 1e-3 * aa * bb)
                    return false;
                V3 more = f * ((bb * V3.Dot(a, e) - ab * V3.Dot(b, e)) / det) + l * ((aa * V3.Dot(b, e) - ab * V3.Dot(a, e)) / det);
                push = push + more * Math.Min(1, 60 / more.Mag);
            }
            return false;
        }

        /// Fuel for that push, with a little for the turn. Endless if there is none.
        public double FuelOver(Flight s, out V3 push)
        {
            return Over(s, out push) ? 1.15 * s.mass * (1 - Math.Exp(-push.Mag / s.ve3)) : 1e99;
        }

        V3 left; // of that push, m/s
        double workedAt, // worked out at, s of game time
            pushedAt; // and brought up to date at

        /// Works the rest of the push out again every second. In between, and where that fails, it counts what it gave.
        bool PushOver(Flight s, ShipOrder o)
        {
            V3 push;
            left = left - s.nose * (s.throttle * s.f6 / s.mass * Clamp(s.time - pushedAt, 0, 1));
            pushedAt = s.time;
            if (s.time >= workedAt + 1 && Over(s, out push) && (push - left).Mag < 30)
                left = push;
            if (s.time >= workedAt + 1)
                workedAt = s.time;
            o.step = Step.Brake;
            o.engines = 6;
            o.nose = left.Unit;
            o.belly = (-s.r.Unit).Off(o.nose).Unit;
            o.throttle = Push(s, o.nose);
            if (left.Mag > 2 && s.prop > spare && s.r.Mag - w.radius > .8 * Turnable * w.top)
                return true;
            way = Way.Coast;
            o.throttle = 0;
            return true;
        }

        /// How far open the engines are once it points the right way.
        static double Push(Flight s, V3 nose)
        {
            return V3.Dot(s.nose, nose) < .95 ? 0 : Clamp(Gently * s.mass / s.f6, .4, 1);
        }

        /// How high the lowest point has to be lifted now: below that height only as far as the thin air, the rest at the top.
        double Cleared(V3 r)
        {
            return w.radius + (round || r.Mag > w.radius + Free * w.top ? Free : Skim) * w.top;
        }

        /// Time to push? At once to get out of the deep air, then only near the highest point.
        bool Pushing(V3 r, V3 u)
        {
            if (Lowest(r, u) > Cleared(r))
                round = true;
            return !round || r.Mag > w.radius + Free * w.top && V3.Dot(u, r.Unit) < .01 * u.Mag;
        }

        /// Fuel to get from here into an orbit clear of the air, flown ahead. Endless if it would sink too deep first.
        public double FuelUp(Flight s, V3 vi)
        {
            V3 r = s.r,
                u = vi;
            double m = s.mass,
                q;
            bool was = round;
            round = false;
            double need = 1e99,
                t;
            for (t = 0; t < 6000; t++)
            {
                if (Lowest(r, u) > w.radius + Free * w.top)
                {
                    need = s.mass - m;
                    break;
                }
                bool push = Pushing(r, u) && t > Swinging;
                V3 a = Weight(r);
                if (r.Mag < w.radius + w.top)
                {
                    V3 v = u - V3.Cross(w.spin, r);
                    a = Pull(r, v, m, Math.PI / 2, 0, out q) + 2 * V3.Cross(w.spin, v) + V3.Cross(w.spin, V3.Cross(w.spin, r));
                }
                if (push)
                {
                    double most = Math.Min(Gently, s.f6 / m);
                    a = a + Upwards(r, u) * most;
                    m -= most * m / s.ve3;
                }
                u = u + a;
                r = r + u - a * .5;
                if (r.Mag - w.radius < .9 * Turnable * w.top || m < s.mass - s.prop)
                    break;
            }
            round = was;
            return need < 1e98 && Passes(r, u, m, t) ? need : 1e99;
        }

        double strict = 1; // share of the side reach that counts while planning

        /// The new orbit passes near enough to the tower within a day or so? So many seconds from now it is on it.
        bool Passes(V3 r, V3 u, double m, double later)
        {
            V3 now = goal;
            goal = Turn(goal, w.spin.Unit, w.spin.Mag * later);
            strict = .8; // the real orbit turns out a little different
            bool ok = Plan(r, u - V3.Cross(w.spin, r), m, 0);
            strict = 1;
            goal = now;
            return ok;
        }

        /// Where a push lifts the lowest point of the orbit most.
        V3 Upwards(V3 r, V3 u)
        {
            V3 up = r.Unit,
                fwd = u.Off(up).Unit;
            double was = Lowest(r, u),
                a = Lowest(r, u + up) - was,
                b = Lowest(r, u + fwd) - was;
            return a * a + b * b < 1 ? fwd : (up * a + fwd * b).Unit;
        }

        bool ClimbBack(Flight s, ShipOrder o, V3 vi)
        {
            bool push = Pushing(s.r, vi);
            o.step = Step.Brake;
            o.engines = 6;
            o.nose = Upwards(s.r, vi);
            o.belly = (-s.r.Unit).Off(o.nose).Unit;
            o.throttle = push ? Push(s, o.nose) : 0;
            if (!push)
                Rising(s, o, vi);
            if (Lowest(s.r, vi) > w.radius + Free * w.top)
            {
                Start(); // in orbit: now it waits for a pass over the tower
                o.throttle = 0;
            }
            return true;
        }

        /// Between the two burns: heat shield first through the thin air, then pointing where the next burn will.
        void Rising(Flight s, ShipOrder o, V3 vi)
        {
            if (s.r.Mag < w.radius + w.top)
            {
                Glide(s, o, .1);
                topAt = -1;
                return;
            }
            if (topAt < 0)
            {
                V3 p = s.r,
                    u = vi,
                    a = Weight(p);
                double t = 0;
                for (; t < 20000 && V3.Dot(u, p) > 0; t += 2)
                    Fly(ref p, ref u, ref a, 2);
                topAt = s.time + t;
                topNose = u.Unit;
            }
            o.step = Step.Ready;
            o.nose = topNose;
            o.belly = (-s.r.Unit).Off(topNose).Unit;
            o.wait = wait = topAt - s.time - 10;
        }

        double topAt = -1; // at the highest point then, s of game time
        V3 topNose; // which way it flies there

        static void FaceBackwards(Flight s, ShipOrder o, V3 vi)
        {
            o.nose = -vi.Unit;
            o.belly = -s.r.Unit;
        }

        /// Coasts round until the moment to brake. Works the moment out again shortly before it comes.
        bool WaitForBurn(Flight s, ShipOrder o, V3 vi)
        {
            double now = s.time;
            if (burnAt < 0 && !Plan(s.r, s.v, s.mass, now))
            {
                way = Way.None;
                return false;
            }
            FaceBackwards(s, o, vi);
            FaceTheBurn(s, o, vi);
            wait = burnAt - now;
            lead = HalfBurn(s);
            o.step = Step.Ready;
            o.wait = wait - lead;
            if (wait >= 100)
                return true;
            if (wait > 25 && !sure && wait < 95)
            {
                Plan(s.r, s.v, s.mass, now, Math.Min(40, wait - 12)); // sooner than the first time, or it would skip the pass it is waiting for
                if (burnAt < 0)
                {
                    way = Way.None;
                    return false;
                }
                sure = burnAt - now < 95; // it can turn out to be a pass a day later: then it looks again before that one
            }
            way = wait < lead + 40 ? Way.Turn : way;
            return true;
        }

        /// Half of the burn, so that its middle falls on the planned moment.
        double HalfBurn(Flight s)
        {
            return s.mass * brakeV / Math.Max(1, s.f3 * .7) / 2;
        }

        V3 burnNose; // the way to point when the burn starts
        double aimed = -1; // when that was worked out, s of game time

        /// A ship holds its direction in space while it goes round, so it turns to where the burn will point first. Then
        /// time can run fast until shortly before the engines start.
        void FaceTheBurn(Flight s, ShipOrder o, V3 vi)
        {
            if (Math.Abs(s.time - aimed) > 5)
            {
                V3 p,
                    u;
                Coast(s.r, vi, Math.Max(0, burnAt - s.time), out p, out u);
                burnNose = -u.Unit;
                aimed = s.time;
            }
            o.nose = burnNose;
            o.belly = o.belly.Off(burnNose).Mag > .2 ? o.belly.Off(burnNose).Unit : s.belly;
        }

        bool TurnForBurn(Flight s, ShipOrder o)
        {
            wait = burnAt - s.time;
            lead = HalfBurn(s);
            o.step = Step.Ready;
            o.wait = wait - lead;
            o.now = true;
            if (wait <= lead && V3.Dot(s.nose, o.nose) > .995)
            {
                way = Way.Brake;
                lastMiss = 1e99;
                nextLook = 0;
            }
            else if (wait < -40)
            {
                why = "Missed the moment to brake: looking for the next one.";
                Start();
            }
            return true;
        }

        /// Brakes until the way down ends at the spot, so that no second burn is needed.
        bool Braking(Flight s, ShipOrder o, V3 vi, double dt)
        {
            o.step = Step.Brake;
            V3 at;
            double t,
                l = Lowest(s.r, vi),
                over = 1e9;
            if (l < low + .25 * w.top && Fall(s.r, s.v, s.mass, 0, 0, stopAt, out at, out t))
            {
                over = Along(at, s.r, vi);
                fallFor = t;
            }
            miss = Math.Abs(over);
            if (over <= 0 || l < low - .15 * w.top)
            {
                way = Way.Coast;
                return true;
            }
            double rate = lastMiss < 1e8 && dt > 0 && lastMiss > over ? over / ((lastMiss - over) / dt) : 99;
            lastMiss = over;
            o.engines = 3;
            o.throttle = V3.Dot(s.nose, o.nose) < .97 ? 0 : Clamp(rate / 2.5 * Math.Max(.05, s.throttle), .03, .7);
            return true;
        }

        /// From the end of the braking burn down to the flip.
        bool Descend(Flight s, ShipOrder o, double dt)
        {
            double h = s.r.Mag - w.radius,
                sp = s.v.Mag;
            if (h < w.top)
                Measure(s, dt);
            vOld = s.v;
            hasOld = h < w.top;
            if (way == Way.Coast && h < w.top * .98 && V3.Dot(s.v, s.r.Unit) < 0)
                way = Way.Fall;
            if (s.time >= nextLook)
            {
                V3 hit;
                double t;
                nextLook = s.time + (h > w.top ? 5 : sp < 700 ? .5 : 1); // above the air there is nothing to steer with
                if (Fall(s.r, s.v, s.mass, alpha, bank, stopAt, out hit, out t))
                {
                    fallFor = t;
                    miss = (goal.Unit * hit.Mag - hit).Off(goal.Unit).Mag;
                    if (sp > 480)
                        Steer(s, hit, t);
                }
            }
            if (sp > 480 || way == Way.Coast)
                Glide(s, o, dt);
            else
                FallFlat(s, o, dt);
            asked = o.nose;
            return true;
        }

        /// Heat shield first: holds the nose angle and roll that Steer asked for, changing them slowly.
        void Glide(Flight s, ShipOrder o, double dt)
        {
            V3 d = s.v.Unit,
                side = s.r.Unit.Off(d);
            double step = Math.Max(0, Math.Min(dt, 1));
            lookAlpha += Clamp(alpha - lookAlpha, -.02 * step, .02 * step);
            lookBank += Clamp(bank - lookBank, -.09 * step, .09 * step);
            o.step = Step.Entry;
            double a = Lean(s.v.Mag, lookAlpha);
            if (side.Mag < .05)
                side = s.nose.Off(d);
            side = Turn(side.Unit, d, lookBank);
            o.nose = (d * Math.Cos(a) + side * Math.Sin(a)).Unit;
            o.belly = d.Off(o.nose).Unit;
        }

        /// Lying flat, falling nearly straight down: dips the nose towards where it should go, or lifts it to go
        /// backwards.
        void FallFlat(Flight s, ShipOrder o, double dt)
        {
            V3 up = s.r.Unit,
                d = s.v.Unit,
                hit;
            double time,
                h = s.r.Mag - w.radius,
                sp = s.v.Mag;
            o.step = Step.Flop;
            way = Way.Fall;
            flat = narrow = true;
            heading = s.nose;
            Fall(s.r, s.v, s.mass, 0, 0, stopAt, out hit, out time);
            V3 aim = goal.Unit * hit.Mag,
                e = (aim - hit).Off(up),
                side = s.nose.Off(d).Unit;
            double T = Math.Max(6, time);
            V3 want = e * (3 / (T * T));
            Air A = w.air(Math.Max(0, h));
            double q = .5 * A.rho * sp * sp / 1000,
                M = sp / A.sound,
                most = q * kL * Lift(Math.PI / 4, M) / s.mass,
                along = V3.Dot(want, side);
            miss = e.Mag;
            falls = hit;
            if (!lost && miss > TooFar(h - (goal.Mag - w.radius)))
            {
                lost = true;
                why = "Too far from Starbase to reach it: landing on the ground here.";
            }
            double tilt = .5 * Math.Asin(Clamp(along / Math.Max(1e-3, most), -.5, .5));
            V3 there = (aim - hit + carry).Off(d);
            if (there.Mag > 60)
            {
                V3 c = V3.Cross(side, there.Unit);
                double ang = Math.Atan2(V3.Dot(c, d), V3.Dot(side, there.Unit));
                side = Turn(side, d, Clamp(ang, -.35, .35)).Unit;
            }
            o.nose = Towards(asked, (d * Math.Sin(tilt) + side * Math.Cos(tilt)).Unit, Swing * Clamp(dt, 0, 1));
            o.belly = d.Off(o.nose).Unit;
        }

        /// Falling flat it can still glide about a third of its height. Further off than this, m, it can't get there.
        static double TooFar(double high)
        {
            return 3000 + .5 * Math.Max(0, high);
        }

        const double Swing = .09; // how fast the wanted direction may turn while falling flat, radians a second
        V3 asked; // the direction asked for a step ago

        /// From one direction towards another, by at most so many radians. A sudden change can tip the ship over.
        static V3 Towards(V3 from, V3 to, double most)
        {
            V3 n = V3.Cross(from, to);
            double ang = Math.Atan2(n.Mag, V3.Dot(from, to));
            return from.Mag < .5 || ang <= most || n.Mag < 1e-9 ? to : Turn(from, n.Unit, most).Unit;
        }

        public double fallFor;
        public Burner burn;
        bool flat;
        V3 heading;
        V3 carry;

        double Along(V3 at, V3 r, V3 vi)
        {
            V3 fwd = V3.Cross(V3.Cross(r, vi).Unit, at.Unit).Unit;
            return V3.Dot(at - goal.Unit * at.Mag, fwd);
        } // plus: past the spot

        // how the real drag and lift compare with the figures above
        void Measure(Flight s, double dt)
        {
            if (!hasOld || dt <= 0 || dt > .5)
                return;
            double q;
            V3 free = Pull(s.r, s.v, s.mass, Math.PI / 2, 0, out q);
            Air A = w.air(s.r.Mag - w.radius);
            double sp = s.v.Mag,
                M = sp / A.sound,
                a = Math.Acos(Clamp(V3.Dot(s.nose, s.v / sp), -1, 1));
            if (q < .15 || a < .7 || a > 2)
                return;
            V3 d = s.v / sp;
            double more = Fast(M) * Thin(A.rho * sp),
                full = q * kD * Drag(Math.PI / 2, M) * more / s.mass;
            free = free + d * full;
            V3 dv = (s.v - vOld) / dt - free,
                side = s.nose.Off(d).Unit;
            double D = -V3.Dot(dv, d) * s.mass / q / (Drag(a, M) * more),
                k = Math.Min(1, dt / (q < 1 ? 8 : 3));
            kD += (Clamp(D, .4, 2.5) - kD) * k;
            double li = Lift(a, M);
            if (li > 40)
            {
                double L = V3.Dot(dv, side) * s.mass / q / li;
                kL += (Clamp(L, .3, 3) - kL) * k;
            }
        }

        // three falls: as steered now, with the nose a little different, with the roll a little different; then solve
        // for no miss
        void Steer(Flight s, V3 hit, double t)
        {
            V3 u = goal.Unit,
                n = V3.Cross(s.r, s.v).Unit,
                f = V3.Cross(n, u).Unit,
                l = V3.Cross(u, f),
                h1,
                h2;
            double t1,
                da = alpha > .1 ? -.05 : .05,
                db = bank > .4 ? -.15 : .15;
            if (
                !Fall(s.r, s.v, s.mass, alpha + da, bank, stopAt, out h1, out t1)
                || !Fall(s.r, s.v, s.mass, alpha, bank + db, stopAt, out h2, out t1)
            )
                return;
            V3 e = goal.Unit * hit.Mag - hit;
            double ex = V3.Dot(e, f),
                ey = V3.Dot(e, l),
                a = V3.Dot(h1 - hit, f) / da,
                b = V3.Dot(h2 - hit, f) / db,
                c = V3.Dot(h1 - hit, l) / da,
                g = V3.Dot(h2 - hit, l) / db,
                soft = 2e6 / Math.Max(1, t);
            double aa = a * a + c * c + soft,
                bb = b * b + g * g + soft,
                ab = a * b + c * g,
                x = a * ex + c * ey,
                y = b * ex + g * ey,
                det = aa * bb - ab * ab;
            if (Math.Abs(det) < 1e-3)
                return;
            double dA = Clamp((bb * x - ab * y) / det, -.12, .12),
                dB = Clamp((aa * y - ab * x) / det, -.35, .35);
            alpha = Clamp(alpha + .7 * dA, -.14, .26);
            bank = Clamp(bank + .7 * dB, -1.05, 1.05);
        }

        // Near the ground but not over the spot yet: wait at 25 m, or just above a tower's arms, while there's fuel for it.
        // All our own choices, in seconds and metres
        const double Fussy = 20, // after this it takes a little more drift into the arms with it
            Kept = 2.5, // m: once on its way down it only stops again when it is further off than this
            Patience = 60, // and after this it stops waiting above them
            Hanging = 9, // so long between arms that don't take it
            Opening = 4, // for the arms to open again before it moves
            Out = 80, // so far in front of the tower it lands then
            Little = 14, // t: too little to choose where it lands
            Clear = 35; // and from here on nothing of the tower is under it
        double waited,
            hung,
            step = .02,
            lastTime = -1,
            leftAt;
        bool goingIn; // on its way down between the arms
        V3 tower; // the arms it gave up on

        /// Once every moment of the landing burn. Game time may run up to four times as fast, in steps that much longer.
        public void Tick(double time)
        {
            step = lastTime < 0 ? .02 : Clamp(time - lastTime, 0, .2);
            lastTime = time;
        }

        public bool Early(Flight s)
        {
            V3 u = goal.Unit;
            double off = (s.r - goal).Off(u).Mag,
                speed = s.v.Off(u).Mag;
            if (s.prop < (arms ? 6 : 12) && off < 150 || (arms ? InReach(s, off, speed) : waited > 30 || off > 150 || off < 5 && speed < 2))
                return false;
            waited += step;
            return true;
        }

        /// Still enough to go down between the arms.
        bool InReach(Flight s, double off, double speed)
        {
            bool fussy = waited < Fussy && !goingIn;
            goingIn = off < (goingIn ? Kept : fussy ? 1.2 : 2) && speed < (fussy ? 1 : 1.5) &&
                      FootOff(s) < (goingIn ? Kept + 1 : !fussy ? 3 : s.hang > 50 ? .7 : 1.5);
            if (goingIn)
                return true;
            // no fuel for another place: into the arms as it is
            return waited > Patience && off < 60 && !Leave(s) && off < 3;
        }

        /// How far its foot is from the middle between the arms, m. A little lean swings a long tail a long way.
        double FootOff(Flight s)
        {
            return (s.r - goal - s.nose * (s.hang / 2)).Off(goal.Unit).Mag;
        }

        /// It hangs where the arms should have it by now.
        public void Hang(Flight s)
        {
            hung += step;
            if (hung > Hanging)
                Leave(s);
        }

        /// Hovering until the tanks are dry ends in a crash. So with enough fuel it goes straight out between the arms and
        /// lands on the ground in front of the tower. False: not enough for that.
        bool Leave(Flight s)
        {
            const double Needs = 26; // seconds of hovering it takes, simulated
            if (lost || s.prop < 1.5 + Needs * s.mass * G(s) / Math.Max(1, s.ve3))
                return false;
            lost = true;
            tower = goal;
            leftAt = s.time;
            waited = 0;
            falls = goal + away * Out;
            why = "The arms couldn't take it: landing on the ground in front of the tower.";
            return true;
        }

        double G(Flight s)
        {
            return w.mu / V3.Dot(s.r, s.r);
        }

        /// Where to steer now. Leaving the arms: first stay, until they are open again. With little fuel left it only
        /// gets clear of them and comes down there, without drifting.
        public V3 Toward(V3 spot, Flight s)
        {
            if (tower.Mag < 1)
                return spot;
            return s.time - leftAt < Opening ? tower
                : s.prop < Little && !OverArms(s.r) ? s.r
                : spot;
        }

        /// No lower yet: still over the arms it is leaving, or stopping just past them with little fuel.
        public bool Level(Flight s)
        {
            return OverArms(s.r) || tower.Mag > 1 && s.prop < Little && s.prop > 3 && s.v.Off(s.r.Unit).Mag > 1.5;
        }

        bool OverArms(V3 r)
        {
            return tower.Mag > 1 && (r - tower).Off(r.Unit).Mag < Clear;
        }

        // the last 100 m: gently, so it ends upright. Further off it crosses faster, up to 25 m/s, because hovering
        // costs more than a tonne a second.
        // high and turning: from the centre of mass to the point that is steered, and how fast that swings round it
        public V3 Settle(V3 r, V3 v, V3 high, V3 turning)
        {
            const double Near = .22, // speed towards the spot for each metre it is off, 1/s
                Calm = .55; // sideways push for each m/s the speed is off, 1/s
            V3 u = goal.Unit,
                off = (r - goal).Off(u);
            miss = off.Mag;
            if (off.Mag < 6)
                drift = (drift + off * step).Cap(60);
            return (((off + high) * -Near - drift * .04).Cap(Cross(off.Mag)) - v.Off(u) - turning + moving) * Calm;
        }

        // ---- the safe approach: beside the tower until everything is well, then in between its arms

        public bool check; // on: it comes down beside the tower and goes in only when its engines and the tower are well
        public string hold = ""; // why the tower can't take it now; empty: it can
        const double Clearly = 100; // where a ship that falls flat can't reach the arms or the tower, m from the arms' middle
        const double Close = 38; // and standing on its engines, m
        public const double DoorStep = 8; // so far above the height where the arms hold it it goes in, m
        const double From = 65; // it starts on its way in no higher than this, m
        const double InFor = 12; // and the way in takes so long, s
        const double Lead = .8; // it leans so much later than it is told to, s
        const double Proof = .6; // the engines may take so long to come up to their push, s
        const double Ready = 8; // it waits so long for a tower that can't take it, s
        const double WayIn = 22; // and so many seconds of hovering it still takes from there until the arms have it
        bool going; // the checks are passed
        double slid, // s since then
            weak, // s the engines have pushed too little
            sound, // the push of the three landing engines at the ground with nothing broken, kN
            idle; // s it has stood ready beside the tower
        public V3 moving, // how fast its aim moves, m/s
            shift; // and how that changes, m/s2

        bool Safe
        {
            get { return check && arms && !lost; }
        }

        /// Is it still beside the tower?
        public bool Outside
        {
            get { return Safe && !going; }
        }

        /// The engines push as they should: all three are there, and what they are asked for arrives.
        void Feel(Flight s, double push, bool upright)
        {
            sound = Math.Max(sound, s.low3);
            bool less = upright && s.throttle > .1 && s.real > 0 && s.real < .75 * s.throttle * push;
            weak = less || s.low3 < .95 * sound ? weak + step : 0;
        }

        /// Once every moment of the landing burn: how far beside the arms' middle to be now, m. Too little push: it stays
        /// beside the tower for good, and lands there.
        public double Aside(Flight s, double H, double push, double g, bool upright)
        {
            moving = shift = new V3(0, 0, 0);
            if (!Safe)
                return 0;
            Feel(s, push, upright);
            double wide = H > 400 ? Clearly : Close;
            if (!going)
                Decide(s, H, wide, g);
            if (!going)
                return wide;
            slid += step;
            double x = Math.Min(1, slid / InFor),
                y = 1 - x;
            moving = away * (-Close * 30 * x * x * y * y / InFor);
            double at = Close * (1 - x * x * x * (10 - 15 * x + 6 * x * x));
            x = Math.Min(1, (slid + Lead) / InFor);
            y = 1 - x;
            shift = away * (-Close * 60 * x * y * (1 - 2 * x) / (InFor * InFor));
            return at;
        }

        void Decide(Flight s, double H, double wide, double g)
        {
            V3 u = goal.Unit;
            double off = (s.r - goal - away * wide).Off(u).Mag;
            bool still = H < From && off < 3 && s.v.Off(u).Mag < 1.5;
            idle += still && H < DoorStep + 4 ? step : 0;
            string why = weak > Proof ? "The landing engines push too little"
                : still && s.prop < WayIn * s.mass * g / Math.Max(1, s.ve3) + 2 ? "Too little fuel left to go in between the arms"
                : idle > Ready ? hold == "" ? "It wouldn't come to rest" : hold
                : "";
            if (why != "")
                StayBeside(wide, why);
            else
                going = still && hold == "" && weak <= 0;
        }

        void StayBeside(double wide, string reason)
        {
            lost = true;
            falls = goal + away * wide;
            why = reason + ": landing on the ground beside the tower.";
        }

        /// Not lower than this yet: it isn't between the arms, or not still enough there.
        public bool Above(Flight s)
        {
            if (!Safe)
                return false;
            V3 u = goal.Unit;
            return !going || slid < InFor - 1 || !InReach(s, (s.r - goal).Off(u).Mag, s.v.Off(u).Mag);
        }

        V3 drift; // steady error while settling, m s: a dead engine pushes the ship off to one side

        static double Cross(double off)
        {
            return Clamp(Math.Sqrt(1.1 * off), 6, 25);
        }

        /// Too far off, or not enough fuel to hover across to the tower: "lost" asks for a landing on the ground right
        /// here, whatever its height.
        public bool lost;
        public V3 falls; // where it comes down, when lost

        public void Reach(Flight s, double g, double ve)
        {
            if (!arms || lost)
                return;
            V3 to = (s.r - goal).Off(goal.Unit);
            if (Outside) // it means to be beside the tower now: only what it is off from there counts
                to = to - away * Clamp(V3.Dot(to, away), 0, Clearly);
            double off = to.Mag;
            if (off < 60)
                return;
            double t = off / (.75 * Cross(off)) + 20;
            if (s.prop < t * s.mass * g / ve * 1.05 + 4)
            {
                lost = true;
                falls = s.r;
                why = "Not enough fuel to reach the tower: landing on the ground here.";
            }
        }
    }
}
