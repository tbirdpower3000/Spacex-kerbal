// Keeps GMAT away from the game's own thread. The autopilot leaves a question, flies on with its own plan, and looks now and
// then whether there is an answer. It may always act as if GMAT weren't there.
// Ask, Take and the switches belong to the game's thread; only Work runs on another.
using System.Threading;
using StarshipRefuel;

namespace StarshipCore
{
    public class Desk
    {
        public const int Patience = 3; // answers in a row that couldn't be used before GMAT is left alone
        const double Off = 200; // m and
        const double Fast = .2; // m/s the ship may be off the path it had when it asked
        readonly Gmat gmat;
        Job job;
        int bad;

        /// The worker writes the plan and then sets done. After that it never touches the job again.
        class Job
        {
            public BurnAsk ask;
            public BurnPlan plan;
            public volatile bool done;
        }

        public string Fault { get; private set; } // why the last answer wasn't used; empty while all is well

        public Desk(Gmat gmat)
        {
            this.gmat = gmat;
            Fault = "";
        }

        public bool Busy
        {
            get { return job != null; }
        }

        /// After too many bad answers GMAT isn't asked again until someone calls Again.
        public bool Resting
        {
            get { return bad >= Patience; }
        }

        public void Again()
        {
            bad = 0;
        }

        /// False when the last question is still open, or GMAT isn't to be asked.
        public bool Ask(BurnAsk ask)
        {
            if (job != null || Resting)
                return false;
            var j = new Job { ask = ask };
            job = j;
            var worker = new Thread(() => Work(j)) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "GMAT bridge" };
            worker.Start();
            return true;
        }

        void Work(Job j)
        {
            j.plan = gmat.Ask(j.ask); // never throws
            j.done = true;
        }

        /// The plan, once, if it is there and still about this flight. Null at any other time. r and v: the ship now.
        public BurnPlan Take(double now, V3 r, V3 v)
        {
            if (job == null || !job.done)
                return null;
            BurnPlan plan = job.plan;
            job = null;
            Fault = plan.fault != "" ? plan.fault : Fresh(plan.ask, now, r, v);
            bad = plan.fault != "" ? bad + 1 : 0; // a late answer isn't GMAT's fault
            return Fault == "" ? plan : null;
        }

        /// Coasts the ship to the moment of the burn: is it where the question said it would be?
        static string Fresh(BurnAsk ask, double now, V3 r, V3 v)
        {
            if (now >= ask.at)
                return "the answer came after the burn was due";
            if (!FlightCore.Coast(ask.mu, ref r, ref v, ask.at - now))
                return "the ship's own path can't be worked out";
            return (r - ask.r).Mag <= Off && (v - ask.v).Mag <= Fast ? "" : "the ship is on another path by now";
        }
    }
}
