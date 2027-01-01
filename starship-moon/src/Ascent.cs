// Automatic Moon landing: the way back up when a landing is stopped. Plain maths, no KSP, as in Descent.cs.
// The order of events is Apollo's (programs P70 and P71 of Luminary 099): engines to full at once, straight up while the
// ground is near, then over into orbit. The code and all limits are our own.
// It leaves the ground behind on the Raptors, coasts to the top of the path and makes the orbit round there.
// Metres, seconds, tonnes, kN, radians.
using System;

namespace StarshipMoon
{
    public enum Way
    {
        Up, // straight up, away from the ground
        Over, // leaning over, until the path reaches high enough
        Coast, // to the top of the path
        Round, // the burn there that keeps the ship up
        Orbit, // done
        Failed,
    }

    public class Ascent
    {
        const double Clear = 2000; // m over the highest ground of this world: the lowest point of the orbit to reach
        const double Above = 2000; // m higher than that, the least height of the top of the path
        const double Near = 150; // m under the soles: below this it only goes up
        const double Slow = 60; // m/s along the ground: faster than this it is braking, not coming down
        const double Swap = 30; // m under the soles where the Raptors may take over from the landing engines
        const double Lift = 1.3; // times the weight: landing engines weaker than this leave it to the Raptors at any height
        const double Most = 20; // m/s2, about 2 g
        const double Rising = 2; // m/s, the least climb when the engines stop
        const double Ease = .4; // 1/s: burns fade out over the last few m/s
        const double Early = 60; // s before a burn to be pointing the right way
        const double Ready = .2; // rad from the wanted direction where the engines push fully
        const double Safe = 150; // m of air the path worked out ahead must keep
        const double Aside = 50, Sideways = .1; // m/s out of the plane wanted that lean it back into it by 1 rad, and the most it does
        const double Every = 3; // s between looks at the way chosen
        const double Plenty = 1000; // m of air under a climbing ship: no need to look again
        internal const double Never = 1e9; // t: the cost of a way that fails
        static readonly double[] Leans = { .1, .25, .45, .7, 1, 1.35 }; // rad above level, tried ahead

        public Way way = Way.Up;
        public string why = ""; // it failed
        public double low, high; // m above the world's radius: the ends of the orbit now
        readonly Meter meter;
        readonly Moon w;
        readonly double goal; // m from the centre, the lowest point wanted
        readonly bool trial; // this one is itself flown ahead
        V3 plane; // unit, across the orbit
        readonly V3 aim; // unit, across the orbit wanted after a liftoff, or zero to keep going the way it was going
        V3 up, ahead;
        double lean = 1;
        double best = Never;
        double again; // s, when the way chosen is looked at again
        int tried;
        bool raptors;

        /// plane: across the orbit the ship came from, so that it goes back the way it was going.
        /// meter: what the landing has learned about the engines.
        /// raptors: the landing engines turned out too weak, and the Raptors are burning already.
        public Ascent(Moon w, V3 plane, Meter meter, bool raptors)
        {
            this.raptors = raptors;
            this.meter = meter;
            this.w = w;
            this.plane = plane.Unit;
            goal = w.radius + w.top + Clear;
        }

        /// A liftoff from the ground. aim: across the orbit to get into; it turns that way round.
        public Ascent(Moon w, V3 aim, Meter meter) : this(w, aim, meter, false)
        {
            this.aim = aim.Unit;
        }

        Ascent(Ascent from, double lean)
        {
            w = from.w;
            plane = from.plane;
            aim = from.aim;
            goal = from.goal;
            raptors = from.raptors;
            way = from.way;
            this.lean = lean;
            trial = true;
        }

        /// t of fuel to get back to orbit from here, a little on the high side.
        public static double Need(Moon w, Ship s)
        {
            V3 n = s.r.Unit;
            double around = Math.Sqrt(w.mu / w.radius), rest = Math.Max(0, around - s.v.Off(n).Mag);
            double fall = Math.Max(0, -V3.Dot(s.v, n)), rise = Math.Sqrt(2 * w.G(w.radius) * (w.top + Clear + Above));
            double speed = Math.Sqrt(rest * rest + (fall + rise * .5) * (fall + rise * .5)) + .06 * around + 60;
            return s.mass * (1 - Math.Exp(-speed / s.raptors.exhaust));
        }

        Order good; // the last one
        public int refused; // readings that could not be true

        /// As Guide.Step: a reading that cannot be true holds the last good order and stops time warp.
        public Order Step(Ship s)
        {
            if (Guide.Usable(w, s))
            {
                meter.Read(s, good);
                good = Go(meter.True(s));
            }
            else
            {
                refused++;
                good.wait = 0;
            }
            return good;
        }

        public Order Go(Ship s)
        {
            up = s.r.Unit;
            // at walking pace the ground's own turning would point the way, so then the old orbit's plane is kept
            if (aim.Mag > .5)
                plane = aim.Off(up).Unit;
            else if (s.v.Off(up).Mag > Slow * 2)
                plane = V3.Cross(s.r, s.v).Unit;
            ahead = V3.Cross(plane, up).Unit;
            low = Orbit.Lowest(w.mu, s.r, s.v) - w.radius;
            high = Orbit.Highest(w.mu, s.r, s.v) - w.radius;
            raptors |= s.above > Swap || s.small.thrust < Lift * s.mass * w.G(s.r.Mag);
            Look(s);
            switch (way)
            {
                case Way.Up:
                    return Upward(s);
                case Way.Over:
                    return Leaning(s);
                case Way.Coast:
                    return Coasting(s);
                case Way.Round:
                    return Rounding(s);
                default:
                    return new Order { nose = ahead };
            }
        }

        // ---- how far to lean: each step one more way is flown ahead, and the cheapest that clears the hills is kept
        void Look(Ship s)
        {
            if (trial || way > Way.Over)
                return;
            if (tried >= Leans.Length)
            {
                // a ship that turns or pushes worse than believed comes lower than worked out: look again in time
                if (s.time < again || s.above > Plenty && V3.Dot(s.v, up) > 0)
                    return;
                again = s.time + Every;
                if (Trip.Up(w, s, new Ascent(this, lean), Safe) < Never)
                    return;
                best = Never;
                lean = 1;
                tried = 0;
            }
            double cost = Trip.Up(w, s, new Ascent(this, Leans[tried]), Safe);
            if (cost < best)
            {
                best = cost;
                lean = Leans[tried];
            }
            tried++;
        }

        internal static int Ways
        {
            get { return Leans.Length; }
        }

        /// t for a liftoff with one of the leans.
        internal static double Try(Moon w, Ship s, V3 aim, int k)
        {
            return Trip.Up(w, s, new Ascent(new Ascent(w, aim, new Meter(w)), Leans[k]), Safe, true);
        }

        // ---- burns
        double Full(Ship s, Engines e)
        {
            return Math.Min(Most, e.thrust / s.mass);
        }

        Order Push(Ship s, V3 way, double size, bool falling)
        {
            Engines e = raptors ? s.raptors : s.small;
            double share = Steer.Limit(2 - s.nose.Angle(way) / Ready, 0, 1);
            // while it is still falling any push upward helps, even before the turn is over
            if (falling && V3.Dot(s.nose, up) > .4)
                share = 1;
            double throttle = Steer.Limit(size * s.mass / e.thrust, 0, 1) * share;
            return new Order { nose = way.Unit, engines = raptors ? 1 : 2, throttle = throttle };
        }

        Order Upward(Ship s)
        {
            double fall = -V3.Dot(s.v, up);
            V3 flat = (s.v - V3.Cross(w.spin, s.r)).Off(up);
            if (s.above > Near && fall < 0 || flat.Mag > Slow)
                way = Way.Over;
            return Push(s, up, Full(s, raptors ? s.raptors : s.small), true);
        }

        /// The push still wanted this way before the path is high enough, m/s.
        double Missing(Ship s, V3 way)
        {
            double no = 0, yes = Math.Sqrt(2 * w.mu / w.radius) * 2;
            if (Enough(s, way * 0))
                return 0;
            for (int i = 0; i < 40; i++)
            {
                double mid = (no + yes) / 2;
                if (Enough(s, way * mid))
                    yes = mid;
                else
                    no = mid;
            }
            return yes;
        }

        bool Enough(Ship s, V3 more)
        {
            V3 v = s.v + more;
            return V3.Dot(v, up) > Rising && Orbit.Highest(w.mu, s.r, v) > goal + Above;
        }

        Order Leaning(Ship s)
        {
            V3 to = ahead * Math.Cos(lean) + up * Math.Sin(lean);
            if (aim.Mag > .5)
                to = (to - plane * Steer.Limit(V3.Dot(s.v, plane) / Aside, -Sideways, Sideways)).Unit;
            double more = Missing(s, to);
            if (more <= .05)
            {
                way = Way.Coast;
                return new Order { nose = ahead };
            }
            return Push(s, to, Math.Min(Full(s, s.raptors), Math.Max(.05, more * Ease)), V3.Dot(s.v, up) < 0);
        }

        // ---- at the top
        /// The push along the ground wanted here to keep the lowest point up, m/s.
        double Rest(V3 r, V3 v)
        {
            V3 n = r.Unit, along = V3.Cross(plane, n).Unit;
            double no = 0, yes = Math.Max(0, Math.Sqrt(w.mu / r.Mag) - V3.Dot(v, along));
            if (Orbit.Lowest(w.mu, r, v) >= goal)
                return 0;
            for (int i = 0; i < 40; i++)
            {
                double mid = (no + yes) / 2;
                if (Orbit.Lowest(w.mu, r, v + along * mid) >= goal)
                    yes = mid;
                else
                    no = mid;
            }
            return yes;
        }

        Order Coasting(Ship s)
        {
            double wait = Orbit.ToHighest(w.mu, s.r, s.v);
            V3 r = s.r, v = s.v;
            Orbit.Later(w.mu, ref r, ref v, wait);
            raptors = true;
            double left = wait - Rest(r, v) / Full(s, s.raptors) / 2;
            // past the top already: don't wait a whole orbit for the next one
            if (left <= 0 || low >= goal - w.radius || V3.Dot(s.v, up) < 0)
                way = Way.Round;
            V3 there = V3.Cross(plane, r.Unit).Unit;
            return new Order { nose = there, wait = Math.Max(0, left - Early) };
        }

        Order Rounding(Ship s)
        {
            double more = Rest(s.r, s.v), climb = V3.Dot(s.v, up);
            if (more < .05)
            {
                way = low >= goal - w.radius - Clear / 4 ? Way.Orbit : Way.Failed;
                why = way == Way.Failed ? "the orbit is too low" : "";
                return new Order { nose = ahead };
            }
            // hold the height while the speed is still short of an orbit
            V3 around = s.v.Off(up);
            double weight = w.G(s.r.Mag) - V3.Dot(around, around) / s.r.Mag, full = Full(s, s.raptors);
            double rise = Steer.Limit(weight - climb * .3, 0, full * .7);
            V3 a = ahead * Math.Min(full, Math.Max(.05, more * Ease)) + up * (climb < 0 ? rise : 0);
            return Push(s, a, Math.Min(full, a.Mag), false);
        }
    }

    /// A liftoff worked out before it begins: one lean at a time, as the flight itself does.
    public class Liftoff
    {
        public bool done;
        public double fuel = Ascent.Never; // t to get to orbit
        readonly Moon w;
        readonly Ship s;
        readonly V3 aim;
        int tried;

        /// w: with its ground as it lies now.
        public Liftoff(Moon w, Ship s, V3 aim)
        {
            this.w = w;
            this.s = s;
            this.aim = aim;
        }

        public void Work()
        {
            if (!done)
                fuel = Math.Min(fuel, Ascent.Try(w, s, aim, tried++));
            done = tried >= Ascent.Ways;
        }

        /// Across the orbit that runs against the world's turning, as the trip to the Moon arrives.
        public static V3 Against(Moon w, V3 up)
        {
            V3 n = (w.spin * -1).Unit.Off(up);
            return n.Mag > .01 ? n.Unit : V3.Cross(up, new V3(.3, .5, .8)).Unit;
        }

        /// s until this place turns through the plane of an orbit, or -1 if it never does. across: unit.
        public static double Pass(Moon w, V3 up, V3 across)
        {
            const int Steps = 720;
            double turn = 2 * Math.PI / w.spin.Mag, before = V3.Dot(up, across);
            for (int i = 1; i <= Steps; i++)
            {
                double now = V3.Dot(up.Turned(w.spin * (turn * i / Steps)), across);
                if (now * before <= 0)
                    return turn * (i - 1 + before / (before - now + 1e-15)) / Steps;
                before = now;
            }
            return -1;
        }
    }

    /// The whole way up flown ahead.
    static class Trip
    {
        const int Longest = 20000; // steps
        const double Sink = 2; // m the soles may seem to be under the ground at the start

        /// t of fuel it takes, or a huge number if it hits the ground, runs dry or never gets there.
        /// whole: also fly the last burn, at the top of the path, instead of adding a little more than it takes.
        public static double Up(Moon w, Ship s, Ascent a, double safe, bool whole = false)
        {
            double began = s.time, had = s.fuel, least = Math.Min(safe, s.above * .5);
            bool off = false; // it has been clear of the ground
            s.standing = false;
            for (int i = 0; i < Longest; i++)
            {
                s.above = s.r.Mag - s.feet - w.radius - w.ground(s.r.Unit.Turned(w.spin * (began - s.time)));
                off |= s.above > safe;
                if (s.above < (off ? least : -Sink) || s.fuel <= 0 || a.way == Way.Failed)
                    return Ascent.Never;
                Order o = a.Go(s);
                if (a.way == Way.Orbit || a.way == Way.Round && !whole)
                    return had - s.fuel + (a.way == Way.Round ? Ascent.Need(w, s) : 0);
                Flight.Move(w, ref s, o, a.way == Way.Coast ? 4 : .25);
            }
            return Ascent.Never;
        }
    }
}
