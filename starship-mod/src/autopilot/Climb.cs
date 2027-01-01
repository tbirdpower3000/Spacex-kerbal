// The climb to orbit: guidance only, no KSP, shared by the game and the test simulator like Core.cs.
// First stage: straight up past the tower, then a slow lean to the east, staying close to the direction of flight
// while the air is thick (a gravity turn).
// Second stage: an explicit law of the kind used on Apollo's lunar module (quadratic guidance): work out the time left
// to reach orbital speed, then the vertical push that arrives at the right height, level, at that moment.
// On a small planet the ship gets there too soon for one long burn, so it raises its path first, coasts up, and uses
// the same law for the last burn.
// On a planet the Earth's size the long burn stays under 4 g and ends lower, 20 km above the air, as SpaceX's flights do
// (3.3 to 4.0 g and 148 to 164 km on Flights 13 to 16). The path then rises by itself to the planned height, half a turn
// round the planet later, where a short burn makes it round. Less time spent holding the ship up saves fuel.
// Published: the law itself. Our own choices: heights, angles and limits.
using System;

namespace StarshipAutopilot
{
    public enum Leg
    {
        Pad,
        Rise,
        Turn,
        Raise,
        Coast,
        Insert,
        Orbit,
        Dry,
    }

    public class Climb
    {
        public World w;
        public double orbit; // target height, m
        public double turnEnd; // height where the lean is complete, m
        public double lowest; // lean at that height, degrees above level
        public double padAlt; // m
        public V3 normal; // at right angles to the plane of the climb
        public Leg leg = Leg.Pad;
        public double togo; // s of burn left
        public double wantV; // speed needed along the path, m/s
        public double haveV; // speed so far, m/s
        public double q; // air pressure from the motion, kPa
        public double untilBurn; // s
        public double wait; // s until the last burn
        public double push = 1; // the first stage's throttle, 0 to 1
        public bool twoBurns; // small planets: coast between two burns
        public double stop; // height where the long burn ends, m; never above the orbit
        public double gentle; // the most the ship's own engines may push, m/s2
        bool parked; // the long burn ended low: rising to the orbit's height
        double peak; // height where the short burn began, m
        const double AboveAir = 20000, // m
            Gentle = 4 * 9.80665; // m/s2
        double lean = 0; // of the last burn, radians above level

        public Climb(World w, V3 r)
        {
            this.w = w;
            bool big = w.radius > 3e6;
            orbit = w.top > 0 ? w.top * (big ? 1.45 : 1.45) : 30000;
            turnEnd = .5 * w.top;
            lowest = Lowest(w, 1);
            twoBurns = !big;
            stop = big ? w.top + AboveAir : 1e9;
            gentle = big ? Gentle : 1e9;
            V3 up = r.Unit;
            normal = V3.Cross(up, V3.Cross(w.spin, up).Unit).Unit;
            padAlt = r.Mag - w.radius;
        }

        /// A copy to fly ahead with; this one stays as it is.
        public Climb Copy()
        {
            return (Climb)MemberwiseClone();
        }

        /// For flying ahead: a plane fixed among the stars moves back over the ground while the planet turns.
        public void Drift(double seconds)
        {
            double turn = w.spin.Mag * seconds;
            if (follows && turn > 0)
                normal = Home.Turn(normal, w.spin.Unit, -turn);
        }

        /// In a safe but uneven orbit, on the way to the short burn that makes it round.
        public bool Rounding
        {
            get { return parked && leg < Leg.Orbit; }
        }

        /// What that burn takes from the path it's on now, m/s.
        public double RoundOff(V3 r, V3 v)
        {
            double low,
                high;
            Ends(r, v, out low, out high);
            double top = w.radius + high;
            return Math.Max(0, Math.Sqrt(w.mu / top) - Math.Sqrt(w.mu * (2 / top - 2 / (2 * w.radius + low + high))));
        }

        bool follows; // a plane was given
        const double ClearSpeed = 45; // m/s the ship gains over the booster before it does anything else
        bool joined; // the booster was attached at the last step, or the ship isn't clear of it yet
        V3 letGoNose; // where the ship pointed when it was let go
        double letGoSpeed, // its level speed then, m/s
            letGoAt; // and its height, m

        /// The first stage's lean when it's complete, degrees above level. Starship V4 is so heavy for its booster that
        /// Super Heavy lets go lower and slower; on the Earth it climbs steeper, to have room to turn round and fly
        /// home. Our own choice, from simulated launches (starship-v4/README.md).
        public static double Lowest(World w, double size)
        {
            if (w.radius < 3e6)
                return 35;
            return size > 1.2 ? 40 : 28;
        }

        /// The autopilot's first-stage throttle. 95 % on a planet the Earth's size keeps our climb close to the real
        /// flights, whose engines push a little less than ours (starship-measure/README.md; the project owner's
        /// choice). Flying by hand, the aim stays at full.
        public static double Push(World w)
        {
            return w.radius > 3e6 ? .95 : 1;
        }

        /// r, v: position and speed over the ground. thrust: everything now lit, flat out, kN. ve: exhaust speed, m/s.
        public Order Step(V3 r, V3 v, double mass, double thrust, double ve, bool booster)
        {
            V3 up = r.Unit,
                fwd = V3.Cross(normal, up).Unit,
                vo = v + V3.Cross(w.spin, r);
            double h = r.Mag - w.radius;
            Air A = h < w.top ? w.air(h) : new Air { sound = 300 };
            q = .5 * A.rho * V3.Dot(v, v) / 1000;
            double end = parked ? orbit : Math.Min(stop, orbit); // where this burn ends; the path's other side is the orbit
            wantV = Math.Sqrt(Math.Max(0, w.mu * (2 / r.Mag - 1 / (w.radius + (end + orbit) / 2))));
            haveV = V3.Dot(vo, fwd);
            if (leg == Leg.Orbit || leg == Leg.Dry)
                return new Order { nose = fwd };
            V3 aim = follows ? (fwd + normal * Sideways(r, vo, .3)).Unit : fwd;
            Order o = new Order { nose = up, throttle = 1 };
            if (booster)
            {
                o = FirstStage(up, aim, h);
                joined = true;
                letGoNose = o.nose;
                letGoSpeed = haveV;
                letGoAt = h;
            }
            else if (joined && !Clear(up, h))
                o.nose = letGoNose;
            else
            {
                double a = thrust / Math.Max(1, mass);
                if (parked)
                    return Round(r, vo, a);
                if (twoBurns && leg != Leg.Insert)
                    o = RaiseAndCoast(r, v, vo, aim, a);
                else
                    leg = Leg.Insert;
                if (leg == Leg.Insert)
                    o = Insert(r, vo, fwd, a, end, ve);
                if (leg == Leg.Orbit)
                    return o;
            }
            o.nose = OutOfThickAir(o.nose, v);
            return o;
        }

        /// Climb in this plane from now on: n is at right angles to it. Give it afresh every step, the axes may turn.
        /// Leaving a tilted plane's sideways drift, which comes from the planet's turning, to the last burn is too late
        /// on a small planet.
        public void Follow(V3 n)
        {
            normal = n.Unit;
            follows = true;
        }

        /// How far to lean to the side to get into the plane and stay there, as a share of the push.
        double Sideways(V3 r, V3 vo, double most)
        {
            double side = V3.Dot(vo, normal),
                across = V3.Dot(r, normal) / r.Mag * haveV;
            return Math.Max(-most, Math.Min(most, (-side - across) / 40));
        }

        /// Far enough from the booster? Until then the ship burns flat out, straight ahead, however high its path
        /// already is: coasting right after separation left it in the booster's way.
        /// Counted by the level speed gained, because gravity doesn't change that.
        bool Clear(V3 up, double h)
        {
            double gained = (haveV - letGoSpeed) / Math.Max(.2, letGoNose.Off(up).Mag);
            leg = Leg.Raise;
            if (gained < ClearSpeed && h < letGoAt + 8000)
                return false;
            joined = false;
            return true;
        }

        /// The lean of the first stage, degrees above level: straight up at first, then further over with height.
        double Pitch(double h)
        {
            double k = Math.Min(1, Math.Max(0, (h - padAlt - 200) / turnEnd));
            return 90 - (90 - lowest) * Math.Sqrt(k);
        }

        static V3 Lean(V3 up, V3 fwd, double degrees)
        {
            double p = degrees * Math.PI / 180;
            return up * Math.Sin(p) + fwd * Math.Cos(p);
        }

        Order FirstStage(V3 up, V3 fwd, double h)
        {
            double k = Math.Min(1, Math.Max(0, (h - padAlt - 200) / turnEnd));
            leg = k > 0 ? Leg.Turn : Leg.Rise;
            return new Order { nose = Lean(up, fwd, Pitch(h)), throttle = push };
        }

        /// Small planets: raise the path until its top is at the orbit's height, then coast up to it with the engines
        /// off.
        Order RaiseAndCoast(V3 r, V3 v, V3 vo, V3 fwd, double a)
        {
            double low,
                high,
                h = r.Mag - w.radius,
                rt = w.radius + orbit;
            Ends(r, v, out low, out high);
            double top = ToTop(r, vo),
                vTop = Math.Sqrt(w.mu / rt),
                burn = Math.Max(0, vTop - V3.Dot(vo, vo) / Math.Max(1, vo.Mag) * r.Mag / rt) / Math.Max(.1, a);
            wait = high < orbit ? 0 : Math.Max(0, top - burn * .55);
            untilBurn = wait;
            var o = new Order { nose = r.Unit, throttle = 1 };
            if (leg != Leg.Coast || high < orbit - 3000 && h < w.top)
            {
                leg = high >= orbit + 300 ? Leg.Coast : Leg.Raise;
                if (leg == Leg.Raise)
                {
                    o.nose = Lean(r.Unit, fwd, Math.Max(10, Pitch(h) - Math.Max(0, h - turnEnd) / turnEnd * 25));
                    o.throttle = Math.Max(.1, Math.Min(1, (orbit + 500 - high) / 6000));
                }
            }
            if (leg == Leg.Coast)
            {
                // engines off, only the wheels steer: in thin air even a small lean overpowers them, so stay along the
                // path until it's gone
                o.throttle = 0;
                o.nose = q > .05 && v.Mag > 100 ? v.Unit : fwd;
                if (wait <= 0)
                    leg = Leg.Insert;
            }
            return o;
        }

        /// Up to the orbit's height with the engines off, then a short level burn. Missed it? The orbit it's in is clear
        /// of the air, so it stays there. Along the way it really flies: the plane of the climb was set when the planet
        /// was turned eleven degrees less.
        Order Round(V3 r, V3 vo, double a)
        {
            const double Early = 3, // s before the top: half of the burn
                Missed = 1000; // m below the top: about four minutes after it
            V3 level = vo.Off(r.Unit);
            haveV = level.Mag;
            double dv = wantV - haveV,
                h = r.Mag - w.radius;
            var o = new Order { nose = level.Unit };
            if (leg == Leg.Coast)
            {
                wait = untilBurn = Math.Max(0, ToTop(r, vo) - Early);
                if (wait > 0)
                {
                    o.nose = wait > 60 ? LevelAtTop(r, vo, o.nose) : o.nose;
                    return o;
                }
                leg = Leg.Insert;
                peak = h;
            }
            if (dv < .3 || h < peak - Missed)
            {
                leg = Leg.Orbit;
                return o;
            }
            o.throttle = Math.Max(.04, Math.Min(Math.Min(1, gentle / a), dv / a / 1.5));
            return o;
        }

        /// The way to point at the top of this orbit: along the path there. It turns to that before the long coast, so time
        /// can run fast until shortly before the burn.
        V3 LevelAtTop(V3 r, V3 vo, V3 otherwise)
        {
            V3 n = V3.Cross(r, vo),
                low = V3.Cross(vo, n) / w.mu - r.Unit; // points to the lowest point, as long as the orbit is out of round
            return low.Mag < 1e-4 ? otherwise : V3.Cross(n, -low).Unit;
        }

        /// Seconds to gain dv: flat out at first, later held to the limit. a: push flat out now, m/s2.
        double Burn(double dv, double a, double ve)
        {
            double free = a < gentle ? ve * Math.Log(gentle / a) : 0; // speed gained before the limit
            return dv < free
                ? ve / a * (1 - Math.Exp(-dv / ve))
                : (a < gentle ? ve / a * (1 - a / gentle) : 0) + (dv - free) / gentle;
        }

        /// The long burn: quadratic guidance to the height where it ends, level, at the speed the path needs there.
        Order Insert(V3 r, V3 vo, V3 fwd, double a, double end, double ve)
        {
            V3 up = r.Unit;
            double dv = wantV - haveV,
                h = r.Mag - w.radius,
                vh = haveV,
                vy = V3.Dot(vo, up);
            if (dv < .3)
            {
                parked = !twoBurns && orbit - h > 3000;
                leg = parked ? Leg.Coast : Leg.Orbit;
                wait = parked ? ToTop(r, vo) : wait;
                return new Order { nose = fwd };
            }
            togo = Burn(dv, a, ve) / Math.Max(.5, Math.Cos(lean));
            double most = Math.Min(1, gentle / Math.Max(.1, a));
            a *= most;
            double T = Math.Max(8, togo),
                g = w.mu / r.Mag / r.Mag - vh * vh / r.Mag,
                ay = 6 * (end - h) / (T * T) - 4 * vy / T + g,
                sin = Math.Max(-.35, Math.Min(.85, ay / Math.Max(.1, a)));
            lean = Math.Asin(sin);
            double sideways = Sideways(r, vo, .15);
            return new Order
            {
                nose = (up * sin + fwd * Math.Cos(lean) + normal * sideways).Unit,
                throttle = Math.Max(.04, most * Math.Min(1, dv / a / 1.5)),
            };
        }

        /// Doesn't put its side to thick air: the harder the air, the closer to the direction of flight.
        V3 OutOfThickAir(V3 nose, V3 v)
        {
            if (q <= 2 || v.Mag <= 40)
                return nose;
            V3 d = v.Unit;
            double most = Math.Min(15, 60 / q) * Math.PI / 180;
            return V3.Dot(nose, d) < Math.Cos(most)
                ? (d * Math.Cos(most) + nose.Off(d).Unit * Math.Sin(most)).Unit
                : nose;
        }

        /// Seconds until the highest point of the path.
        public double ToTop(V3 r, V3 vo)
        {
            double e = V3.Dot(vo, vo) / 2 - w.mu / r.Mag;
            if (e >= 0)
                return 1e9;
            double a = -w.mu / 2 / e,
                hh = V3.Cross(r, vo).Mag,
                ecc = Math.Sqrt(Math.Max(1e-9, 1 - hh * hh / (w.mu * a))),
                E = Math.Acos(Math.Max(-1, Math.Min(1, (1 - r.Mag / a) / ecc)));
            if (V3.Dot(r, vo) < 0)
                E = 2 * Math.PI - E;
            double M = E - ecc * Math.Sin(E);
            return ((Math.PI - M + 2 * Math.PI) % (2 * Math.PI)) / Math.Sqrt(w.mu / (a * a * a));
        }

        /// Lowest and highest points of the path it's on now, metres above the surface.
        public void Ends(V3 r, V3 v, out double low, out double high)
        {
            V3 vo = v + V3.Cross(w.spin, r);
            double e = V3.Dot(vo, vo) / 2 - w.mu / r.Mag,
                a = -w.mu / 2 / e,
                hh = V3.Cross(r, vo).Mag,
                ecc = Math.Sqrt(Math.Max(0, 1 - hh * hh / (w.mu * a)));
            low = a * (1 - ecc) - w.radius;
            high = a * (1 + ecc) - w.radius;
        }
    }
}
