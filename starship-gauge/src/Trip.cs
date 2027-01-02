// "Can I make it?" in plain maths, no KSP: the fuel each trip takes, and whether the ship has it.
// Masses in tonnes, speeds in m/s, lengths in metres, pushes in kN. The fuel to land on the home planet comes from the
// autopilot's own Reserve, and the way to another ship from the docking plugin's own search, so all three agree.
using System;
using System.Collections.Generic;

namespace StarshipGauge
{
    /// A planet or moon.
    public class Body
    {
        public string name = "";
        public double mu; // gravity, m3/s2
        public double radius; // m
        public double air; // height where the air ends, m; 0: none
        public double orbit; // how far it circles its parent, m
        public double soi; // how far its pull counts, m
        public double Gravity { get { return mu / radius / radius; } }
        /// A low orbit to aim for: a tenth of the radius over a moon (at most 100 km), clear of the air over a planet.
        public double Low { get { return air > 0 ? air * 1.4 : Math.Min(1e5, radius / 10); } }
    }

    /// The ship and where it is, read from the game.
    public class Now
    {
        public double mass; // all of it, t
        public double fuel; // methane and oxygen that can be burned together, t
        public double push; // all engines in space, kN
        public double ve; // their exhaust speed, m/s
        public bool flaps; // it has Starship's flaps and heat shield, so it can come down through air
        public bool landed;
        public bool docking; // the docking autopilot is flying
        public Body here;
        public Body home;
        public double low; // lowest point of the path, height in m
        public double high; // highest point; below 0: it is leaving
        public double height; // m
        public double speed; // m/s
        public double climb; // m/s, up
        public bool headedHome; // leaving a moon on a path that already meets the home planet's air

        /// Fuel to brake, flip and land on the home planet from a path with this low and high point, at this empty mass.
        public Func<double, double, double, double> reserve; // (empty mass, low, high) -> t

        /// The least Fly home sets off with: enough to land on the ground beside the tower. Null: the same as reserve.
        public Func<double, double, double, double> least;

        public string other = ""; // the ship to dock with; empty: none
        public double plane; // speed change to match its orbit plane, m/s
        public double reach = -1; // speed change to get there and stop, m/s; below 0: still being worked out, or no way
        public bool searching;
        public double tank; // fuel the docking autopilot may use, t (its port keeps the rest)
        public double dockVe = 3300; // exhaust speed of the engines it uses, m/s
    }

    public enum Verdict
    {
        Unknown,
        No,
        Tight,
        Yes,
    }

    public class Row
    {
        public string name;
        public Verdict verdict;
        public double need = -1; // t
        public double have; // t
        public string say = ""; // the answer in a few words
        public string note = ""; // what it depends on
    }

    public static class Trip
    {
        /// Spare fuel wanted before it says a plain yes: a fifth on top of the autopilot's own figure.
        public const double Margin = 1.2;
        const double Hard = 12; // brake or climb no harder than this, m/s2

        /// Fuel for a speed change.
        public static double Burn(double mass, double dv, double ve)
        {
            return mass * (1 - Math.Exp(-Math.Max(0, dv) / ve));
        }

        /// Speed at distance r on a path whose lowest and highest points are p and a from the middle; a below 0: a path that leaves.
        static double Speed(double mu, double r, double p, double a)
        {
            double half = a > 0 ? (p + a) / 2 : 1e12;
            return Math.Sqrt(Math.Max(0, mu * (2 / r - 1 / half)));
        }

        /// Speed change to land on a world without air. From orbit: drop the low point, brake on the main engines, then come
        /// down slowly. The braking is flown step by step, so a weak or heavy ship pays for hanging against gravity.
        public static double Land(Body b, double mass, double push, double low, double high, double height, double speed, double climb)
        {
            double mu = b.mu,
                R = b.radius,
                g = b.Gravity,
                down = R < 1e6 ? 8e3 : 15e3,
                dv = 0,
                v;
            const double hover = 20; // s of coming down slowly at the end
            if (low < down)
            {
                // already on the way down: stop the speed it will have at the ground
                v = Math.Sqrt(speed * speed + 2 * g * Math.Max(0, height));
                double most = Math.Max(.1, push / mass - g);
                return v * (1 + .5 * g / most) + g * hover;
            }
            double p = R + low;
            if (high < 0)
            {
                dv = Speed(mu, p, p, -1) - Math.Sqrt(mu / p); // caught at the lowest point first
                high = low;
            }
            double a = R + Math.Max(high, low);
            dv += Speed(mu, a, p, a) - Speed(mu, a, R + down, a);
            v = Speed(mu, R + down, R + down, a);
            double acc0 = Math.Min(.9 * push / mass, Hard),
                h = down,
                vx = v,
                vy = 0,
                spent = 0;
            const double dt = .25;
            for (double t = 0; t < 4000 && h > 0 && vx > 2; t += dt)
            {
                double acc = acc0,
                    gg = mu / (R + h) / (R + h) - vx * vx / (R + h),
                    left = vx / acc,
                    want = -2 * (h - 260) / Math.Max(left, 1),
                    ay = Math.Max(0, Math.Max(-gg, Math.Min(.8 * acc, (want - vy) / 8 + gg))),
                    ax = Math.Sqrt(Math.Max(0, acc * acc - ay * ay));
                vx -= ax * dt;
                vy += (ay - gg) * dt;
                h += vy * dt;
                spent += acc * dt;
            }
            double drop = Math.Sqrt(vy * vy + 2 * g * Math.Max(0, h - 60));
            return dv + spent + drop * 1.1 + g * hover;
        }

        /// Speed change from the ground of a world without air to its low orbit.
        public static double Climb(Body b, double mass, double push)
        {
            double mu = b.mu,
                R = b.radius,
                acc = Math.Min(push / mass, Hard),
                top = b.Low,
                h = 0,
                vx = 0,
                vy = 0,
                spent = 0;
            const double dt = .1;
            if (acc < 1.05 * b.Gravity)
                return -1; // too heavy to lift off
            for (double t = 0; t < 4000; t += dt)
            {
                double r = R + h,
                    e = (vx * vx + vy * vy) / 2 - mu / r,
                    L = r * vx,
                    a = -mu / 2 / e,
                    ecc = Math.Sqrt(Math.Max(0, 1 + 2 * e * L * L / mu / mu));
                if (e < 0 && a * (1 + ecc) - R >= top)
                    return spent + Math.Sqrt(mu / (R + top)) - Math.Sqrt(Math.Max(0, mu * (2 / (R + top) - 1 / a)));
                double gg = mu / r / r - vx * vx / r,
                    ay = h < 100 ? acc : Math.Min(.7 * acc, Math.Max(0, Math.Max(0, 25 - vy) / 10 + gg)),
                    ax = Math.Sqrt(Math.Max(0, acc * acc - ay * ay));
                vx += ax * dt;
                vy += (ay - gg) * dt;
                h += vy * dt;
                spent += acc * dt;
            }
            return -1;
        }

        /// Speed change to leave a moon's orbit for the home planet, burning at the low point. "to": how high to pass there, m.
        public static double Leave(Body moon, Body home, double low, double high, double to)
        {
            double q = home.radius + to,
                a = (q + moon.orbit) / 2,
                away = Math.Sqrt(home.mu / moon.orbit) - Math.Sqrt(home.mu * (2 / moon.orbit - 1 / a)),
                p = moon.radius + low;
            return Math.Sqrt(away * away + 2 * moon.mu / p - 2 * moon.mu / moon.soi) - Speed(moon.mu, p, p, high < 0 ? -1 : moon.radius + Math.Max(high, low));
        }

        /// Speed change to stop in a low orbit round the home planet when coming from the moon, on engines alone.
        public static double Arrive(Body moon, Body home)
        {
            double q = home.radius + home.Low,
                a = (q + moon.orbit) / 2;
            return Math.Sqrt(home.mu * (2 / q - 1 / a)) - Math.Sqrt(home.mu / q);
        }

        /// Fuel to get home from a moon's orbit with this much mass, landing included for a ship that can. Below 0: can't be said.
        static double FromMoon(Now s, double mass, double dry, double low, double high)
        {
            double leave = Leave(s.here, s.home, low, high, s.flaps ? .3 * s.home.air : s.home.Low);
            if (s.flaps)
            {
                double land = s.reserve == null ? -1 : s.reserve(dry, .3 * s.home.air, 1e8);
                if (land < 0)
                    return -1;
                return Math.Max(Burn(mass, leave, s.ve), (dry + land) * (Math.Exp(leave / s.ve) - 1)) + land;
            }
            return Burn(mass, leave + Arrive(s.here, s.home), s.ve);
        }

        /// Fuel to get home from here, with "used" tonnes burned first. "up": it stands on the ground there and climbs first.
        static double Home(Now s, double used, bool up, double low, double high)
        {
            double mass = s.mass - used,
                dry = s.mass - s.fuel;
            if (mass <= dry)
                return -1;
            if (s.here == s.home)
                return s.flaps && s.reserve != null ? s.reserve(dry, low, high < 0 ? 1e8 : high) : -1;
            if (!up)
                return FromMoon(s, mass, dry, low, high);
            double climb = Climb(s.here, mass, s.push);
            if (climb < 0)
                return -1;
            double c = Burn(mass, climb, s.ve),
                rest = FromMoon(s, mass - c, dry, s.here.Low, s.here.Low);
            return rest < 0 ? -1 : c + rest;
        }

        /// Fly home's own limit, for a ship over the home planet.
        static double Least(Now s, double need, double low, double high)
        {
            double least = s.here == s.home && s.flaps && s.least != null ? s.least(s.mass - s.fuel, low, high < 0 ? 1e8 : high) : -1;
            return least < 0 ? need : Math.Min(need, least);
        }

        static string T(double t)
        {
            return Math.Round(t).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " t";
        }

        static Row Judge(string name, double need, double safe, double have)
        {
            var r = new Row { name = name, need = need, have = have };
            r.verdict = have < need ? Verdict.No : have < safe ? Verdict.Tight : Verdict.Yes;
            r.say = r.verdict == Verdict.No ? "No, " + T(Math.Max(1, need - have)) + " short" : r.verdict == Verdict.Tight ? "Only just" : "Yes, " + T(have - need) + " to spare";
            r.note = "Takes " + T(need) + " of " + T(have) + ".";
            return r;
        }

        static Row Cant(string name, string say, string note)
        {
            return new Row { name = name, verdict = Verdict.Unknown, say = say, note = note };
        }

        /// What is left for the way home after a trip that uses this much.
        static void Then(Row r, Now s, double used, bool up, double low, double high)
        {
            if (r.verdict == Verdict.No)
                return;
            double need = Home(s, used, up, low, high),
                have = s.fuel - used;
            if (need < 0)
                return;
            double least = Least(s, need, low, high);
            if (have < least)
            {
                r.note += " Then " + T(Math.Max(1, least - have)) + " short of getting home.";
                r.verdict = Verdict.Tight;
                r.say = "Yes, but not home after";
            }
            else
                r.note += " Then home: " + (have < need * Margin ? "only just." : "yes.");
        }

        static Row DockRow(Now s)
        {
            string name = "Dock with " + s.other;
            if (s.docking)
                return Cant(name, "Docking now", "The docking autopilot watches its own fuel.");
            if (s.reach < 0)
                return Cant(name, s.searching ? "Working it out" : "No way found", s.searching ? "" : "Try again from a higher or rounder orbit.");
            // the docking autopilot wants a tenth and 10 m/s on top to start, and stops a leg at one and a half times its plan and 60 m/s
            double least = (s.plane > 0 ? s.plane + 5 : 0) + s.reach * 1.1 + 10,
                safe = (s.plane > 0 ? s.plane * 1.5 + 60 : 0) + s.reach * 1.5 + 60,
                need = Burn(s.mass, least, s.dockVe);
            Row r = Judge(name, need, Burn(s.mass, safe, s.dockVe), s.tank);
            if (s.tank < s.fuel - 1)
                r.note = "Takes " + T(need) + ". " + T(s.tank) + " free, " + T(s.fuel - s.tank) + " kept back.";
            Then(r, s, need, false, s.low, s.high);
            return r;
        }

        static Row LandRow(Now s)
        {
            string name = "Land on " + s.here.name;
            double g = s.here.Gravity;
            if (s.push / s.mass < 1.2 * g)
                return Cant(name, "Too heavy to land", "The engines can't hold it up.");
            double dv = Land(s.here, s.mass, s.push, s.low, s.high, s.height, s.speed, s.climb),
                need = Burn(s.mass, dv, s.ve);
            Row r = Judge(name, need, need * Margin, s.fuel);
            Then(r, s, need, true, 0, 0);
            return r;
        }

        static Row HomeRow(Now s)
        {
            bool there = s.here == s.home;
            string name = s.flaps ? there ? "Come home and land" : "Fly home and land" : "Fly back to " + s.home.name;
            if (there && !s.flaps)
                return Cant("Land on " + s.home.name, "Not with this ship", "It has no flaps or heat shield.");
            if (!there && s.high < 0 && !s.landed)
            {
                if (!s.headedHome)
                    return Cant(name, "Not worked out here", "It can tell in orbit, or once you're clear of " + s.here.name + ".");
                double land = s.flaps && s.reserve != null ? s.reserve(s.mass - s.fuel, .3 * s.home.air, 1e8) : -1;
                if (land < 0)
                    return Cant(name, "Not worked out here", "");
                return Judge(name, land, land * Margin, s.fuel);
            }
            double need = Home(s, 0, s.landed, s.low, s.high);
            if (need < 0)
                return Cant(name, "Can't tell", "");
            double least = Least(s, need, s.low, s.high);
            Row r = Judge(name, least, need * Margin, s.fuel);
            if (least < need && r.verdict == Verdict.Tight)
                r.note += " The tower takes " + T(need) + ": with less it lands beside it.";
            if (!s.flaps)
                r.note += " Into orbit there: it can't land.";
            return r;
        }

        /// Everything worth asking from here, most pressing first. Empty: nothing to say.
        public static List<Row> Ask(Now s)
        {
            var rows = new List<Row>();
            bool there = s.here == s.home,
                moon = !there && s.here.air <= 0 && s.here.orbit > 0 && s.here.soi > 0;
            if (s.other != "" && !s.landed)
                rows.Add(DockRow(s));
            if (moon && !s.landed)
                rows.Add(LandRow(s));
            if (there ? !s.landed : moon)
                rows.Add(HomeRow(s));
            else if (!there)
                rows.Add(Cant("Fly home", "Not worked out from " + s.here.name, "Only from " + s.home.name + " and its moons."));
            return rows;
        }
    }
}
