// Fly home with another ship close by: it backs away first, and only then turns, warps or burns.
// Why: on 2026-12-31 a Starship began to turn for its way home right after undocking, and swung into the tanker beside it.
// Plain maths, no KSP.
namespace StarshipAutopilot
{
    public enum Act
    {
        Hold, // nothing to do, or wait
        BackAway, // ask for the thrusters to back it away
        Go, // clear: start the way home
        GiveUp, // still too close, and nothing moves it away
    }

    /// Remembers that Fly home was pressed until the way is clear.
    public class Departure
    {
        const int MaxTries = 3; // how often it asks for the thrusters
        const double Pause = 3; // s between them, time for the thrusters to be taken

        public bool waiting; // Fly home was pressed and hasn't started
        bool backed; // the thrusters were at it
        int tries;
        double next; // when to ask again, s

        public void Press()
        {
            waiting = true;
            backed = false;
            tries = 0;
            next = 0;
        }

        public void Cancel()
        {
            waiting = false;
        }

        /// crowded: another ship is too close. backing: the thrusters are moving it away now. time: s.
        public Act Next(bool crowded, bool backing, double time)
        {
            if (!waiting)
                return Act.Hold;
            if (backing)
            {
                backed = true;
                return Act.Hold;
            }
            if (!crowded)
                return End(Act.Go);
            if (backed)
                return End(Act.GiveUp); // stopped halfway by the pilot
            if (time < next)
                return Act.Hold;
            if (tries >= MaxTries)
                return End(Act.GiveUp);
            tries++;
            next = time + Pause;
            return Act.BackAway;
        }

        Act End(Act a)
        {
            waiting = false;
            return a;
        }
    }
}
