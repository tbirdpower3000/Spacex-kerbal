// Navigation check, after the residual editing real spacecraft use: every reading is compared with where the ship's own
// motion says it should be. One that doesn't fit is thrown out and the ship flies on dead reckoning, as Orion does
// between good measurements (NASA AAS 23-053).
// KSP gives one perfect reading, not three units to vote between, so this compares the reading with the last ones.
// Plain maths, no KSP.
using System;

namespace StarshipAutopilot
{
    public class Navigator
    {
        public const double Longest = 1.5; // s it may fly on its own reckoning. Our own choice
        const double Hardest = 150; // m/s2: no push, air or bump the ship survives is harder. Our own choice
        const double Hiccup = .25; // s: when the game moves its axes a single step may not fit. Our own choice
        const double Slack = 2; // m of room for rounding
        const double Gap = .5; // s: after a longer pause, such as time warp, it starts afresh
        const int Agree = 5; // readings in a row that fit each other, though not the reckoning, that make it start afresh

        public string fault = ""; // what didn't fit last time; empty while all is well
        public int refused; // readings thrown out so far
        public double residual; // how far the last reading was from the reckoning, m
        readonly World w;
        bool have;
        V3 r; // best knowledge of place, m; speed, m/s; push and pull together, m/s2; direction
        V3 v;
        V3 a;
        V3 nose;
        bool turning; // the axes stand still among the stars, so the ground turns under them
        double blind; // s since the last good reading
        V3 oddR; // the last reading that was thrown out
        V3 oddV;
        int odd; // such readings in a row that fit each other

        public Navigator(World w)
        {
            this.w = w;
        }

        /// Its readings have been bad for longer than a hiccup of the game: worth a warning.
        public bool Astray
        {
            get { return blind > Hiccup; }
        }

        /// Checks one reading and puts the reckoning in its place if it can't be true. dt: s since the last one.
        public void Check(ref V3 at, ref V3 speed, ref V3 points, double dt)
        {
            if (have && dt <= 0)
                return; // the same moment, asked for twice
            if (!have || dt > Gap)
            {
                if (Whole(at, speed, points))
                    Restart(at, speed, points);
                return;
            }
            string bad = Judge(at, speed, points, dt);
            if (bad == null)
            {
                Accept(at, speed, points, dt);
                return;
            }
            refused++;
            fault = bad;
            blind += dt;
            if (Whole(at, speed, points) && Settled(at, speed, dt))
            {
                Restart(at, speed, points);
                return;
            }
            if (blind > Longest)
                return; // too long: the reading goes on as it is, and Guard.cs decides
            Reckon(dt);
            at = r;
            speed = v;
            points = nose;
        }

        static bool Whole(V3 at, V3 speed, V3 points)
        {
            return StarshipAutopilot.Check.Finite(at)
                && StarshipAutopilot.Check.Finite(speed)
                && StarshipAutopilot.Check.Finite(points)
                && at.Mag > 1
                && points.Mag > .5;
        }

        void Restart(V3 at, V3 speed, V3 points)
        {
            have = true;
            r = at;
            v = speed;
            nose = points;
            a = new V3(0, 0, 0);
            blind = residual = 0;
            odd = 0;
            fault = "";
        }

        /// The place dt later. KSP's axes turn with the planet low down and stand still higher up, so both are tried.
        V3 Next(V3 from, V3 speed, double dt, bool still)
        {
            V3 go = still ? speed + V3.Cross(w.spin, from) : speed;
            return from + go * dt;
        }

        string Judge(V3 at, V3 speed, V3 points, double dt)
        {
            if (!Whole(at, speed, points))
                return "a reading that is not a number";
            double jump = (speed - v).Mag,
                most = Hardest * (dt + blind) + 1;
            if (jump > most)
                return "speed that jumped by " + jump.ToString("F0") + " m/s";
            double withGround = (at - Next(r, (v + speed) * .5, dt, false)).Mag,
                withStars = (at - Next(r, (v + speed) * .5, dt, true)).Mag;
            residual = Math.Min(withGround, withStars);
            turning = withStars < withGround;
            double room = Slack + .5 * Hardest * (dt + blind) * (dt + blind);
            return residual > room ? "place that jumped by " + residual.ToString("F0") + " m" : null;
        }

        void Accept(V3 at, V3 speed, V3 points, double dt)
        {
            if (blind <= 0)
                a = (speed - v) / dt;
            r = at;
            v = speed;
            nose = points;
            blind = 0;
            odd = 0;
            fault = "";
        }

        /// Readings that disagree with the reckoning but agree with each other: the ship really was moved, for example
        /// by loading a save.
        bool Settled(V3 at, V3 speed, double dt)
        {
            double step = Math.Min((at - Next(oddR, speed, dt, false)).Mag, (at - Next(oddR, speed, dt, true)).Mag);
            bool fits = odd > 0 && step < Slack + Hardest * dt * dt && (speed - oddV).Mag < Hardest * dt + 1;
            odd = fits ? odd + 1 : 1;
            oddR = at;
            oddV = speed;
            return odd >= Agree;
        }

        void Reckon(double dt)
        {
            r = Next(r, v + a * (dt / 2), dt, turning);
            v = v + a * dt;
        }
    }
}
