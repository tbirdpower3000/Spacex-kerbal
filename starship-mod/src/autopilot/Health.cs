// Engine and fuel monitoring. It weighs the ship's real push against what the lit engines should give, and the fuel that
// disappears against what they should burn. SpaceX describes the same idea for Falcon 9: each engine is watched all the
// way up (Falcon User's Guide, 2025). Theirs shuts a bad engine down; ours can only tell the flight computer how much
// push is really there.
// Plain maths, no KSP.
using System;

namespace StarshipAutopilot
{
    public class Health
    {
        const double Thin = .05; // kPa: in harder air the drag spoils the measurement of the push
        const double Steady = 1.5; // s the throttle has to stand still first: engines take a moment to follow
        const double Tau = 1.5; // s over which readings are averaged
        const double Window = 2; // s over which the fuel is watched
        const double Leaking = .15; // share of extra fuel use that counts as a leak
        const double Drip = .05; // t/s: smaller losses are not called a leak
        const int Sure = 3; // windows in a row before it says so

        public double power = 1; // share of the engines' push that is really there, 0 to 1.2
        public double loss; // fuel that disappears without being burnt, t/s
        public bool leak;
        public double thrownOut; // fuel being dumped on purpose, t/s
        readonly World w;
        bool have;
        V3 vOld; // speed at the last step, m/s
        double throttleOld;
        double still; // s the throttle has stood still
        double since; // s in this window
        double fuelAt; // t of fuel when the window started
        double burnt; // t the engines should have used in it
        int windows; // bad ones in a row

        public Health(World w)
        {
            this.w = w;
        }

        /// One step. s.thrust and s.ve belong to the engines that are lit; s.throttle is how far they are opened.
        public void Watch(Flight s, double dt)
        {
            if (!have || dt <= 0 || dt > .5)
            {
                Restart(s);
                return;
            }
            still = Math.Abs(s.throttle - throttleOld) < .05 * dt + .001 ? still + dt : 0;
            throttleOld = s.throttle;
            Weigh(s, dt);
            Fuel(s, dt);
            vOld = s.v;
        }

        /// The booster let go or time jumped: nothing before this moment can be compared.
        public void Restart(Flight s)
        {
            have = true;
            vOld = s.v;
            throttleOld = s.throttle;
            still = 0;
            fuelAt = s.prop;
            since = burnt = 0;
        }

        void Weigh(Flight s, double dt)
        {
            double h = s.r.Mag - w.radius,
                q = h < w.top ? .5 * w.air(h).rho * V3.Dot(s.v, s.v) / 1000 : 0,
                full = s.thrust * s.throttle / s.mass;
            if (q > Thin || still < Steady || full < .5)
                return;
            V3 free = s.r * (-w.mu / Math.Pow(s.r.Mag, 3)) - 2 * V3.Cross(w.spin, s.v),
                felt = (s.v - vOld) / dt - free;
            double share = Math.Max(0, Math.Min(1.2, V3.Dot(felt, s.nose) / full));
            power += (share - power) * Math.Min(1, dt / Tau);
        }

        void Fuel(Flight s, double dt)
        {
            since += dt;
            burnt += (thrownOut + (s.ve > 100 ? s.thrust * s.throttle / s.ve : 0)) * dt;
            if (since < Window)
                return;
            double gone = (fuelAt - s.prop - burnt) / since,
                allowed = Math.Max(Drip, Leaking * burnt / since);
            windows = gone > allowed ? windows + 1 : 0;
            leak = windows >= Sure;
            loss = leak ? gone : 0;
            fuelAt = s.prop;
            since = burnt = 0;
        }
    }
}
