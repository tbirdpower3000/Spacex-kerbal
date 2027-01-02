// "Listen only": works a finished burn plan out again with the Rust sums and with GMAT, and writes down how far apart they are.
// It never gives anything back to the autopilot, so it can't change a flight. Plain maths, no KSP.
// Hear and Say belong to the game's thread and return at once. The sums and GMAT run on another.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using StarshipRefuel;
using Conic = StarshipTrip.Conic;

namespace StarshipCore
{
    /// One burn, as the autopilot planned it. Axes that don't turn, with the world that pulls in the middle.
    public class Heard
    {
        public string name = ""; // for the log, such as "out to the Mun"
        public double mu, radius; // m3/s2, m: the world the ship goes round at the burn
        public double now; // s, game time
        public V3 r, v; // m, m/s: the ship now
        public double at; // s, game time of the burn
        public V3 change; // m/s
        public double flight; // s from the burn to where another world takes over
    }

    public class Listener
    {
        public const string Tag = "[FlightCore] ";
        const int Most = 200; // lines kept for the log if nobody fetches them
        readonly string library;
        readonly Gmat gmat;
        readonly List<string> lines = new List<string>(); // shared by both threads, only used inside a lock
        volatile bool busy;
        bool opened; // only the worker uses it

        /// library: the Rust sums. gmat: null when GMAT isn't to be asked.
        public Listener(string library, Gmat gmat)
        {
            this.library = library;
            this.gmat = gmat;
        }

        public bool Busy
        {
            get { return busy; }
        }

        /// Call it once for each new plan. False when it is still at work on the last one; that plan is then left out.
        public bool Hear(Heard plan)
        {
            return plan != null && Start(plan.name, () => Compare(plan));
        }

        /// The same in a game where every world pulls: only GMAT is asked, because the Rust sums know one world at a time.
        public bool Hear(SkyAsk plan)
        {
            return plan != null && Start(plan.name, () => Compare(plan));
        }

        bool Start(string name, Action work)
        {
            if (busy)
                return false;
            busy = true;
            new Thread(() => Work(name, work)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Flight core, listening" }.Start();
            return true;
        }

        /// The next line for KSP.log, null when there is none.
        public string Say()
        {
            lock (lines)
            {
                if (lines.Count == 0)
                    return null;
                string first = lines[0];
                lines.RemoveAt(0);
                return first;
            }
        }

        void Work(string name, Action work)
        {
            try
            {
                work();
            }
            catch (Exception e)
            {
                Write("{0}: could not compare, {1}: {2}", name, e.GetType().Name, e.Message);
            }
            busy = false;
        }

        void Write(string format, params object[] with)
        {
            lock (lines)
                if (lines.Count < Most)
                    lines.Add(Tag + string.Format(CultureInfo.InvariantCulture, format, with));
        }

        void Compare(Heard p)
        {
            if (!opened)
                Write(FlightCore.Open(library) ? "the Rust sums are loaded, listening only" : "no Rust sums: " + FlightCore.Why);
            opened = true;
            V3 r = p.r, v = p.v;
            Conic.Coast(p.mu, ref r, ref v, p.at - p.now); // the ship at the burn, by the C# sums that fly
            V3 end = r, fast = v + p.change;
            Conic.Coast(p.mu, ref end, ref fast, p.flight);
            if (FlightCore.On)
                Rust(p, r, v, end);
            if (gmat != null)
                Ask(p, r, v, end);
        }

        void Compare(SkyAsk p)
        {
            if (gmat == null)
                return;
            SkyAnswer g = gmat.Ask(p);
            double ground = p.home ? RealSky.Ground : RealSky.Radius;
            if (g.fault != "")
                Write("{0}: no answer from GMAT after {1:F1} s: {2}", p.name, g.took, g.fault);
            else
                Write("{0}: with every world pulling and no corrections, GMAT has the lowest point {1:F1} km up, the plan {2:F1} km. Burn in {3:F0} s. "
                    + "GMAT's Moon is {4:F1} km from the game's. It took {5:F1} s", p.name, (g.low - ground) / 1000, (p.low - ground) / 1000, p.at - p.now,
                    g.moonOff / 1000, g.took);
        }

        void Rust(Heard p, V3 r, V3 v, V3 end)
        {
            V3 a = p.r, b = p.v, c = r, d = v + p.change, leave, arrive;
            bool coasts = FlightCore.Coast(p.mu, ref a, ref b, p.at - p.now) && FlightCore.Coast(p.mu, ref c, ref d, p.flight);
            if (!coasts)
                Write("{0}: Rust gives no answer for the coast", p.name);
            else
                Write("{0}: Rust against C#, {1:E1} m apart at the burn, {2:E1} m after {3:F0} s", p.name, (a - r).Mag, (c - end).Mag, p.flight);
            if (!FlightCore.Lambert(p.mu, r, end, p.flight, V3.Cross(r, v + p.change), 0, false, out leave, out arrive))
                Write("{0}: Rust finds no burn", p.name);
            else
                Write("{0}: Rust's burn is {1:E1} m/s from the plan's {2:F2} m/s", p.name, (leave - v - p.change).Mag, p.change.Mag);
        }

        void Ask(Heard p, V3 r, V3 v, V3 end)
        {
            // GMAT starts 1 % off, so that it has to find the burn by itself
            var ask = new BurnAsk { mu = p.mu, radius = p.radius, r = r, v = v, at = p.at, goal = end, flight = p.flight };
            ask.guess = p.change * 1.01;
            BurnPlan g = gmat.Ask(ask);
            if (g.fault != "")
                Write("{0}: no answer from GMAT after {1:F1} s: {2}", p.name, g.took, g.fault);
            else
                Write("{0}: GMAT's burn is {1:E1} m/s from the plan's {2:F2} m/s, after {3:F1} s", p.name, (g.burn - p.change).Mag, p.change.Mag, g.took);
        }
    }
}
