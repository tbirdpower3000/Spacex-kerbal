// Starship's flight computer: it sits above the guidance and asks about once a second whether the plan still works with the
// mass, speed, flight path and push the ship really has. It flies the rest of the climb ahead with the same guidance
// and compares the fuel left at the end with what the landing needs.
// The choices are the Space Shuttle's, in the same order of liking: the planned orbit, a lower orbit ("abort to
// orbit"), and otherwise down before orbit ("transatlantic abort"), here to wherever that leads, on its own engines.
// Published: the idea and the order. Our own choices: the margins and heights.
// Plain maths, no KSP.
using System;

namespace StarshipAutopilot
{
    public enum Plan
    {
        Orbit, // as planned
        LowOrbit, // lower, to keep enough fuel to land
        Stay, // orbit, but without the fuel to land: a tanker has to come first
        Land, // orbit is out of reach
    }

    /// How a flight ahead ended.
    public class Forecast
    {
        public double height; // of the orbit it aimed for, m
        public bool orbit; // it got there
        public double left; // fuel left then, t
        public double time; // s from now
    }

    public static class Ahead
    {
        const double Longest = 3000; // s it looks ahead
        const double TurnRate = .07; // rad/s the ship turns at, as in our test flights
        const double Side = 40; // m2 of drag, nose first

        /// A copy of the climb that nothing else changes, for flying ahead on another core.
        public static Climb Apart(Climb now)
        {
            Climb c = now.Copy();
            World w = now.w;
            c.w = new World { mu = w.mu, radius = w.radius, top = w.top, spin = w.spin, air = w.air };
            return c;
        }

        /// Flies the climb to its end from this moment. power: share of the push that is really there. loss: fuel that
        /// leaks away, t/s.
        public static Forecast Climb(Climb now, Flight s, double power, double loss, double orbit)
        {
            World w = now.w;
            Climb c = now.Copy();
            c.orbit = orbit;
            var fall = new Guide(w, new Booster());
            V3 r = s.r,
                v = s.v,
                nose = s.nose;
            double prop = s.prop,
                dry = s.mass - s.prop,
                F = Math.Max(1, s.thrust * power),
                t = 0;
            while (t < Longest && prop > 0)
            {
                double m = dry + prop,
                    q,
                    dt = c.leg == Leg.Insert && c.togo < 12 ? .25 : 1;
                Order o = c.Step(r, v, m, F, s.ve, false);
                if (c.leg == Leg.Orbit || c.Rounding)
                { // half a turn with the engines off, and the short burn after it, need no flying ahead
                    double round = c.Rounding ? (dry + prop) * (1 - Math.Exp(-c.RoundOff(r, v) / s.ve)) : 0;
                    return new Forecast { height = orbit, orbit = true, left = Math.Max(0, prop - round), time = t };
                }
                if (r.Mag - w.radius < .3 * w.top && V3.Dot(v, r) < 0)
                    break;
                nose = Toward(nose, o.nose, TurnRate * dt);
                double push = F * o.throttle;
                V3 a = fall.Accel(r, v, m, Side, out q) + nose * (push / m),
                    v1 = v + a * dt;
                r = r + (v + v1) * (.5 * dt);
                v = v1;
                prop -= (push / s.ve + loss) * dt;
                c.Drift(dt);
                t += dt;
            }
            return new Forecast { height = orbit, left = Math.Max(0, prop), time = t };
        }

        internal static V3 Toward(V3 nose, V3 want, double most)
        {
            double angle = Math.Atan2(V3.Cross(nose, want).Mag, V3.Dot(nose, want)),
                step = Math.Min(angle, most);
            V3 side = want.Off(nose);
            return side.Mag < 1e-9 ? nose : (nose * Math.Cos(step) + side.Unit * Math.Sin(step)).Unit;
        }
    }

    public class FlightComputer
    {
        const double Settle = 5; // s after separation before it judges
        const double Every = 1; // s between two looks ahead
        const int Sure = 3; // looks in a row that have to agree before the plan changes
        const double Low = 1.15; // the lowest orbit, times the height of the air
        const int Orbits = 5; // orbits it tries at once: the planned one down to the lowest, evenly spread
        const double Spare = .3; // t of fuel to spare before it calls a lower orbit good; going lower saves about 1.3 t
        const double Upright = 1.5; // push over weight on the ground that it gets rid of fuel for

        /// Fuel thrown out through the engines when the ship is too heavy to land, t/s: about what all six burn. The
        /// Space Shuttle dumped its fuel through its engines too. The rate is our estimate.
        public const double Dumping = 4;

        public readonly Navigator nav;
        public readonly Health health;
        public readonly DragWatch air;
        public Plan plan = Plan.Orbit;
        public Forecast ahead = new Forecast(); // the last look ahead, on the plan that's flown now
        public double keep; // fuel the landing needs, t
        public bool dump; // throw fuel out now
        public bool button; // fuel is being thrown out because the player asked
        public string say = ""; // the plan in words, for the panel and the log
        public string warning = ""; // what is wrong; empty while all is well
        public readonly Background<Forecast> work = new Background<Forecast>();
        Flight asked; // the ship when the last look ahead started
        double sound; // push of the three landing engines at the ground when they all worked, kN
        readonly World w;
        double clock = -1; // time of the last step, s
        double alone; // s since separation
        double next; // s until the next look
        Plan wish; // what the last look would do
        int votes;

        public FlightComputer(World w)
        {
            this.w = w;
            nav = new Navigator(w);
            health = new Health(w);
            air = new DragWatch(w);
        }

        /// One step, before the guidance: checks the readings, then the plan.
        public void Step(ShipGuide g, ref Flight s)
        {
            double dt = clock < 0 ? 0 : s.time - clock; // the game may ask more than once in the same moment
            clock = s.time;
            nav.Check(ref s.r, ref s.v, ref s.nose, dt);
            if (Check.Reading(s, w) != null)
                return; // Guard.cs deals with it
            if (!s.docked) // with the other ship's engines counted in, its own would look broken once it has undocked
                sound = Math.Max(sound, s.low3);
            double area = DragWatch.ShipArea(s.nose, s.v, air.Mach(s.r, s.v), air.Pressure(s.r, s.v), s.Size);
            air.Watch(s.r, s.v, s.mass, s.nose * (s.thrust * s.throttle), area, dt);
            if (s.booster || s.ground)
                Reset(s);
            else
                Watch(g, s, dt);
            warning = Warn(s);
        }

        /// Go or no-go for the tower: why the ship shouldn't come to the arms, or empty. SpaceX's booster goes to the
        /// water unless ship and tower are healthy; ours goes to the bare ground beside the towers.
        public string NoCatch(Flight s)
        {
            if (s.low3 < .95 * sound)
                return "a landing engine is out";
            if (nav.Astray)
                return "its readings can't be trusted";
            return health.leak ? "it is losing fuel" : "";
        }

        void Reset(Flight s)
        {
            health.Restart(s);
            health.power = 1;
            plan = wish = Plan.Orbit;
            alone = next = 0;
            dump = false;
            work.Drop();
            votes = 0;
            say = "";
        }

        void Watch(ShipGuide g, Flight s, double dt)
        {
            health.thrownOut = dump || button ? Dumping : 0;
            health.Watch(s, dt);
            alone += dt;
            if (plan == Plan.Land && !g.home && s.prop > 0)
            {
                Lighten(g, s);
                return;
            }
            if (!Climbing(g) || s.prop <= 0)
                return;
            Forecast[] looks = work.Take(s.time);
            if (looks != null)
                Judge(g, looks);
            next -= dt;
            if (alone < Settle || next > 0 || work.Busy)
                return;
            next = Every;
            Look(g, s);
        }

        static bool Climbing(ShipGuide g)
        {
            return g.climb != null && !g.home && !g.landing && g.ret == null && g.climb.leg < Leg.Orbit;
        }

        /// Starts a look ahead for every orbit it could still choose, each on its own core.
        void Look(ShipGuide g, Flight s)
        {
            asked = s;
            double now = g.climb.orbit,
                least = Math.Min(now, Low * w.top),
                power = health.power,
                loss = health.loss;
            var parts = new Func<Forecast>[Orbits];
            for (int i = 0; i < Orbits; i++)
            {
                double orbit = now + (least - now) * i / (Orbits - 1);
                Climb c = Ahead.Apart(g.climb);
                parts[i] = () => Ahead.Climb(c, s, power, loss, orbit);
            }
            work.Ask(s.time, parts);
        }

        /// Votes on the answers. A plan only ever gets more careful, and only after three looks that agree.
        void Judge(ShipGuide g, Forecast[] looks)
        {
            ahead = looks[0];
            keep = Keep(g, ahead);
            Forecast pick;
            Plan best = Choose(g, looks, out pick);
            votes = best == wish ? votes + 1 : 1;
            wish = best;
            bool lower = best == Plan.LowOrbit && pick.height < g.climb.orbit - 500;
            if ((best > plan || best == plan && lower) && votes >= Sure)
            {
                plan = best;
                g.climb.orbit = pick.height;
                ahead = pick;
                keep = Keep(g, pick);
            }
            say = Tell(g);
        }

        /// The best plan that still works: the highest orbit that leaves the fuel to land.
        Plan Choose(ShipGuide g, Forecast[] looks, out Forecast pick)
        {
            pick = looks[0];
            if (pick.orbit && pick.left >= keep)
                return plan;
            for (int i = 1; i < looks.Length; i++)
                if (looks[i].orbit && looks[i].left >= Keep(g, looks[i]) + Spare)
                {
                    pick = looks[i];
                    return Plan.LowOrbit;
                }
            if (pick.orbit || g.stays)
                return Plan.Stay; // going lower wouldn't help
            pick = looks[looks.Length - 1];
            return pick.orbit ? Plan.Stay : Plan.Land;
        }

        double Keep(ShipGuide g, Forecast f)
        {
            Flight then = asked;
            then.mass = asked.mass - asked.prop + f.left;
            then.prop = f.left;
            return g.Reserve(then, f.height, f.height);
        }

        /// Orbit is out of reach. It climbs straight up, burning and dumping fuel, until it is light enough to land. Then
        /// it stops the engines while there is fuel for the landing burn.
        void Lighten(ShipGuide g, Flight s)
        {
            double dry = s.mass - s.prop,
                gravity = w.mu / w.radius / w.radius,
                most = .95 * (s.low6 * Math.Min(1, health.power) / (Upright * gravity) - dry);
            var down = new ShipGuide(w, s.r) { landing = true };
            keep = down.Reserve(s, 0, w.top);
            bool light = s.prop <= Math.Max(keep, most),
                falling = V3.Dot(s.v, s.r.Unit) < -50 && s.r.Mag - w.radius < .6 * w.top;
            dump = !light && !g.burning;
            g.loft = !light;
            g.quit |= light || falling;
            string why = "Orbit is out of reach. ";
            say = why + (dump ? "Dumping fuel to land: " : "Coming down here: ") + T(s.prop) + " t left, needs " + T(keep) + " t.";
        }

        string Tell(ShipGuide g)
        {
            string at = " in orbit at " + T(g.climb.orbit / 1000) + " km";
            if (g.stays) // nothing to keep for a landing
                return plan == Plan.Stay ? "Not enough fuel to reach orbit."
                    : (plan == Plan.LowOrbit ? "Lower orbit, to reach it at all: " : "On course: ") + T(ahead.left) + " t left" + at + ".";
            switch (plan)
            {
                case Plan.LowOrbit:
                    return "Lower orbit, to keep the landing fuel: " + T(ahead.left) + " t left" + at + ".";
                case Plan.Stay:
                    return "Reaches orbit, but not with the " + T(keep) + " t it needs to land at this weight.";
                case Plan.Land:
                    return "Orbit is out of reach. Burning down to landing weight.";
                default:
                    return "On course: " + T(ahead.left) + " t left" + at + ", landing needs " + T(keep) + " t.";
            }
        }

        string Warn(Flight s)
        {
            if (nav.Astray)
                return "Flying on its own reckoning: " + nav.fault + ".";
            if (s.prop <= 0 && s.throttle > .1 && !s.ground && !s.booster)
                return "No fuel reading.";
            if (health.leak)
                return "Fuel is disappearing: " + health.loss.ToString("F1") + " t a second more than the engines use.";
            if (health.power < .9)
                return "The engines give " + T(health.power * 100) + " % of their push.";
            if (work.fault != "")
                return "Planning ahead failed: " + work.fault + ". Keeping the last plan.";
            return "";
        }

        static string T(double x)
        {
            return Math.Max(0, x).ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
