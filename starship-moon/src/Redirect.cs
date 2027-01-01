// Automatic Moon landing: moving the spot on the way down. Plain maths, no KSP, as in Descent.cs.
// Apollo's crews did this from about 2 km up: each click of the hand controller moved the landing point, and the computer
// worked out a new way there (Luminary 099, landing point redesignation in P64). The idea is Apollo's, the code and all
// limits are our own. A new spot is only taken once the rest of the landing has been flown ahead to it, with the same
// Guide and with the push the engines were measured to have. The way to the old spot is flown ahead too: the difference
// is what the move costs.
// Metres, seconds, tonnes, kN, radians.
using System;

namespace StarshipMoon
{
    public enum Answer
    {
        Working,
        Yes,
        Steep, // the ground there leans too much
        Far, // the ship can't get there, or not safely
        Dry, // it could, but not with the fuel aboard
        Late, // the last part of the landing has begun
    }

    /// The rest of a landing, flown ahead a few steps at a time.
    public class Rest
    {
        const double Near = 3000; // m from the spot: until then the ship must stay high
        const double Fast = 60; // m/s along the ground: until then too, so that an abort clears the hills ahead
        const double Beside = 100; // m from the spot: until then it must stay off the ground
        const double Hardest = 2.5; // m/s, down at the ground
        const double Widest = 40; // m from the spot at the end
        const int Longest = 60000; // steps

        public readonly double began; // s, when it was asked
        public bool done, lands;
        public double fuel, takes; // t burnt and s from now to the ground
        public double closes; // s from now until the last part begins, when it is too late to move the spot
        public double clear = 1e9, low = 1e9; // least m over the ground on the way in, and beside the spot
        readonly Moon w;
        readonly Guide g;
        readonly V3 site;
        readonly double height, had;
        Ship s;
        int steps;

        /// w: with its ground as it lies now. site: unit. height: m above the radius.
        public Rest(Moon w, Ship now, Guide guide, V3 site, double height, bool moved)
        {
            this.w = w;
            this.site = site;
            this.height = height;
            s = guide.meter.True(now);
            g = guide.Copy();
            g.moved |= moved;
            began = s.time;
            had = s.fuel;
        }

        public void Work()
        {
            if (done)
                return;
            double t = s.time - began;
            s.site = site.Turned(w.spin * t) * (w.radius + height);
            double over = s.r.Mag - s.feet - w.radius - w.ground(s.r.Unit.Turned(w.spin * -t));
            bool touches = over <= 0 && !s.standing;
            s.above = over;
            s.standing = over <= 0;
            s.legsDown = g.Low;
            Order o = g.Go(s);
            if (g.off > Near || g.along > Fast)
                clear = Math.Min(clear, over);
            if (g.off > Beside)
                low = Math.Min(low, over);
            if (g.stage != Stage.Final && g.stage != Stage.Down)
                closes = t;
            Judge(touches);
            takes = t;
            if (!done)
                Flight.Move(w, ref s, o, o.wait > 20 ? 10 : g.Low ? .1 : .25);
        }

        void Judge(bool touches)
        {
            bool bad = touches && (g.stage != Stage.Final || g.down > Hardest || g.off > Widest);
            done = bad || g.stage == Stage.Down || g.stage == Stage.Failed || s.fuel <= 0 || ++steps > Longest;
            lands = done && !bad && g.stage == Stage.Down;
            fuel = had - s.fuel;
        }
    }

    /// The question: can the ship land over there instead?
    public class Redirect
    {
        public const double SlopeOk = .1; // rad, as when a spot is looked for
        const double Clear = 500; // m over the ground far from the spot, as when a landing is planned
        const double Low = 50; // m over the ground beside the spot
        const double Spare = 1.1; // times the fuel worked out must be aboard

        public readonly V3 site, was; // unit, as the ground lies when asked
        public readonly double height, slope;
        public readonly Rest old, now;
        public Answer answer = Answer.Working;
        readonly double fuel;

        /// from: the spot it is flying to, a unit vector, and its height above the radius.
        public Redirect(Moon w, Ship s, Guide g, V3 from, double high, V3 to)
        {
            site = to.Unit;
            was = from.Unit;
            height = w.ground(site);
            slope = Planner.Slope(w, site, 3);
            fuel = s.fuel;
            old = new Rest(w, s, g, from.Unit, high, false);
            now = new Rest(w, s, g, site, height, true);
            if (!Open(g.stage))
                answer = Answer.Late;
            else if (slope > SlopeOk)
                answer = Answer.Steep;
        }

        /// Can the spot still be moved?
        public static bool Open(Stage stage)
        {
            return stage < Stage.Final;
        }

        /// t more than landing where it was going. Less than nothing if the new spot is cheaper.
        public double Extra
        {
            get { return old.lands ? now.fuel - old.fuel : 0; }
        }

        /// A little of the work. Call it until there is an answer.
        public void Work()
        {
            if (answer != Answer.Working)
                return;
            if (!now.done)
                now.Work();
            else if (!now.lands || now.clear < Math.Min(Clear, old.done ? old.clear * .9 : 0) || now.low < Low)
                answer = Answer.Far;
            else if (!old.done)
                old.Work();
            else
                answer = now.fuel * Spare > fuel ? Answer.Dry : Answer.Yes;
        }
    }

    /// Where a line of sight meets the ground, for choosing a spot with the mouse.
    public static class Sight
    {
        const double Farthest = 300000; // m

        /// from: m from the centre. ray: unit. True if it meets the ground; then spot is the direction of that place.
        public static bool Hit(Moon w, V3 from, V3 ray, out V3 spot)
        {
            double at = 0, before = 0;
            spot = from.Unit;
            for (int i = 0; i < 2000 && at < Farthest; i++)
            {
                double over = Over(w, from + ray * at);
                if (over <= 0)
                {
                    spot = Between(w, from, ray, before, at).Unit;
                    return true;
                }
                before = at;
                at += Math.Max(5, over * .4);
            }
            return false;
        }

        static double Over(Moon w, V3 p)
        {
            return p.Mag - w.radius - w.ground(p.Unit);
        }

        static V3 Between(Moon w, V3 from, V3 ray, double high, double low)
        {
            for (int i = 0; i < 20; i++)
            {
                double mid = (high + low) / 2;
                if (Over(w, from + ray * mid) > 0)
                    high = mid;
                else
                    low = mid;
            }
            return from + ray * low;
        }
    }
}
