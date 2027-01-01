// Long calculations on the computer's other cores, so that the game never waits for them. The work gets a copy of
// everything it needs and never touches KSP. Its answer is handed over at a fixed age, not whenever it happens to be
// ready, so a flight goes the same way on a fast and on a slow computer.
// An answer that comes too late, or a calculation that breaks, is dropped: the ship keeps flying its last good plan.
// Plain maths, no KSP.
using System;
using System.Threading;

namespace StarshipAutopilot
{
    public class Background<T>
        where T : class
    {
        public const double HandOver = .5; // s of flight between the question and the use of its answer
        public const double Stale = 3; // s: an older answer is about another flight by now

        public string fault = ""; // why the last answer was dropped; empty while all is well
        public bool atOnce; // for tests: do the work here and now. The answer is still handed over later
        Job job;

        /// One question, split into parts that don't need each other. Only the workers write to it until it's done.
        class Job
        {
            public double asked; // s, ship's time
            public T[] answers;
            public int open; // parts that aren't finished
            public volatile string broke;

            public bool Done
            {
                get { return Thread.VolatileRead(ref open) == 0; }
            }
        }

        public bool Busy
        {
            get { return job != null; }
        }

        /// The workers are done; the answer may still have to wait for its time.
        public bool Finished
        {
            get { return job != null && job.Done; }
        }

        /// Starts the parts, each on a core of its own if there are enough. False if the last question is still open.
        public bool Ask(double now, Func<T>[] parts)
        {
            if (job != null)
                return false;
            var j = new Job { asked = now, answers = new T[parts.Length], open = parts.Length };
            job = j;
            for (int i = 0; i < parts.Length; i++)
            {
                int k = i;
                if (atOnce)
                    Work(j, k, parts[k]);
                else
                    ThreadPool.QueueUserWorkItem(_ => Work(j, k, parts[k]));
            }
            return true;
        }

        static void Work(Job j, int i, Func<T> part)
        {
            try
            {
                j.answers[i] = part();
            }
            catch (Exception e)
            {
                j.broke = e.GetType().Name + ": " + e.Message;
            }
            Interlocked.Decrement(ref j.open); // also makes the answer visible to the other cores
        }

        /// The answers, in the order of the parts, once they are due. Null: nothing yet, or nothing usable.
        public T[] Take(double now)
        {
            if (job == null || now >= job.asked && now < job.asked + HandOver)
                return null;
            Job j = job;
            bool late = now < j.asked || now > j.asked + Stale;
            if (!late && !j.Done)
                return null;
            job = null; // a worker that is still busy writes into a job nobody looks at any more
            fault = late ? "an answer that came too late" : j.broke ?? "";
            return fault == "" ? j.answers : null;
        }

        /// Forgets an open question.
        public void Drop()
        {
            job = null;
            fault = "";
        }
    }
}
