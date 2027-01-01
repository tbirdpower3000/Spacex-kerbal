// Automatic Moon landing: what the engines really push. Plain maths, no KSP, as in Descent.cs.
// Apollo's lander worked with the push it measured, not the push it had ordered: its throttle routine took the speed
// gained from the accelerometers (Luminary 099, THROTTLE_CONTROL_ROUTINES and SERVICER). The idea is Apollo's, the code
// and the limits are our own. Metres, seconds, tonnes, kN.
using System;

namespace StarshipMoon
{
    public class Meter
    {
        const double Lag = .4; // s an engine is taken to need to follow its throttle
        const double Memory = .8; // s over which ordered and measured push are compared
        const double Warm = 1.2; // s on the same engines before anything is learned
        const double Steady = .15; // the push may have changed by this share of itself in that time, or nothing is learned
        const double Least = .3, Most = 1.1; // shares of the full push that are believed
        const double Longest = .1; // s between readings: longer ones come from time warp
        const double Clear = 2; // m under the soles: lower than that the ground may be pushing too

        readonly double[] share = { 1, 1, 1 }; // of the push given in the ship's data: none, Raptors, landing engines
        readonly Moon w;
        V3 before;
        double time = -1;
        int lit;
        double quick, slow, gained, run; // m/s2 ordered with the lag, the same over the memory, measured over it; s on these engines

        public Meter(Moon w)
        {
            this.w = w;
        }

        /// The share of their full push that these engines really give. 1 Raptors, 2 landing engines.
        public double Share(int engines)
        {
            return share[engines];
        }

        /// The ship with the push its engines really have.
        public Ship True(Ship s)
        {
            s.raptors.thrust *= share[1];
            s.small.thrust *= share[2];
            return s;
        }

        /// s: the ship as its data says. last: the order given one step ago.
        public void Read(Ship s, Order last)
        {
            double dt = s.time - time;
            V3 change = s.v - before;
            before = s.v;
            time = s.time;
            bool burning = last.engines != 0 && last.throttle > 0;
            if (dt <= 0 || dt > Longest || !burning || s.standing || s.above < Clear || last.engines != lit)
            {
                lit = burning ? last.engines : 0;
                quick = slow = gained = run = 0;
                return;
            }
            Engines e = lit == 1 ? s.raptors : s.small;
            double ordered = last.throttle * e.thrust / s.mass;
            double felt = V3.Dot(change * (1 / dt) + s.r.Unit * w.G(s.r.Mag), s.nose);
            run += dt;
            quick += (ordered - quick) * Math.Min(1, dt / Lag);
            double part = Math.Min(1, dt / Memory);
            slow += (quick - slow) * part;
            gained += (felt - gained) * part;
            if (run < Warm || slow <= 0 || Math.Abs(quick - slow) > Steady * slow)
                return;
            share[lit] += (Steer.Limit(gained / slow, Least, Most) - share[lit]) * part;
        }
    }
}
