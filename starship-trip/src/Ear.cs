// Lets the flight sums in Rust and NASA's GMAT listen along (flight-core): each finished plan goes to them once, and their answers only
// go to the log. Nothing comes back to the trip, and any trouble here is a line in the log, so a flight is the same with or without it.
// Plain maths, no KSP. Pilot.cs says where the files are.
using System;
using StarshipCore;

namespace StarshipTrip
{
    public class Ear
    {
        readonly Listener listener;
        string trouble; // waiting to be logged

        /// library: the Rust sums. gmat: GMAT's console program, empty when GMAT isn't to be asked. folder: for GMAT's small files.
        public Ear(string library, string gmat, string folder)
        {
            try
            {
                listener = new Listener(library, string.IsNullOrEmpty(gmat) ? null : new Gmat(gmat, folder, 30));
            }
            catch (Exception e)
            {
                Trouble(e);
            }
        }

        void Trouble(Exception e)
        {
            trouble = Listener.Tag + "not listening, " + e.GetType().Name + ": " + e.Message;
        }

        /// Call it once for each new plan, made for a ship at now. Takes less than a few milliseconds and never throws.
        public void Hear(World w, State now, Plan plan, string name)
        {
            try
            {
                Heard h = Of(w, now, plan, name);
                if (listener != null && (h == null || !listener.Hear(h)))
                    trouble = Listener.Tag + name + (h == null ? ": nothing to compare" : ": left out, still busy with the last plan");
            }
            catch (Exception e)
            {
                Trouble(e);
            }
        }

        /// The next line for the log, null when there is none.
        public string Say()
        {
            string said = trouble;
            trouble = null;
            return said ?? (listener != null ? listener.Say() : null);
        }

        public bool Busy
        {
            get { return listener != null && listener.Busy; }
        }

        /// The plan for the world the ship goes round at the burn, up to where the next one takes over. null: it never does.
        public static Heard Of(World w, State now, Plan plan, string name)
        {
            State s = now.After(w, plan.at - now.t).Push(plan.change), other;
            if (!Route.Arrival(w, s, plan.home, plan.arrive, out other) || other.t <= s.t)
                return null;
            return new Heard
            {
                name = name,
                mu = now.atMoon ? w.moon.mu : w.mu,
                radius = now.atMoon ? w.moon.radius : w.radius,
                now = now.t,
                r = now.r,
                v = now.v,
                at = plan.at,
                change = plan.change,
                flight = other.t - s.t
            };
        }
    }
}
