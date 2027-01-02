// Coming home from the Moon by many small dips into the air. The engines only do the first part of the braking. Then the
// ship goes round on a long orbit, and each time it passes the planet the air takes a little speed. At the far end of
// every orbit it sets the depth of the next dip with a small burn. Plain maths, no KSP.
// Real burns only: the engines pay for every change of orbit that the air doesn't make.
// The belly faces the air square on, so it brakes as hard as it can and makes no lift.
// The Moon trip's autopilot (starship-trip/src/Down.cs) flies it in the game, and DipSim.cs in the first test flights. The
// burns are steered by where the ship really is, so a late, weak or interrupted one still ends on the right orbit.
using System;

namespace StarshipAutopilot
{
    public enum Dip
    {
        Arrive,
        Brake,
        Out,
        Trim,
        In,
        Raise,
        Done,
        Lost,
    }

    public struct DipOrder
    {
        public V3 nose; // where to point, length 1
        public V3 belly; // where the tiles face, length 1
        public double push; // engine push to give, kN; 0: engines off
    }

    /// What one dip does to the orbit.
    public struct Pass
    {
        public double high; // far end of the orbit afterwards, height in m; below zero: it doesn't come out again
        public double low; // lowest point, height in m
        public double heat; // most heat on the middle of the belly, W/cm2
        public double time; // until it is out of the air again, s
        public double slowed; // speed the air took, m/s
    }

    public class Dips
    {
        const double Nose = 4.5; // radius of the belly, m: a flatter shape gets less heat
        const double Square = Math.PI / 2; // belly square to the air

        readonly World w;
        public Dip phase = Dip.Arrive;
        public double firstHigh = 20e6; // the engines brake until the far end is this high, m
        public double endHigh = 250e3; // the dips stop when it is down to this, m
        public double endLow = 200e3; // and then the near end is raised to this, out of the air, m
        // Most heat on the belly, W/cm2. 20: about 1,170 degrees C on real tiles. In KSP's own sums the skin then reaches some
        // 2,100 of the 3,000 K it can take. At 30 it starts to burn the backup layer, and the rear flaps use up all of theirs.
        public double heatMost = 20;
        public double hot; // the hottest part now, as a share of what it can take; 0: not known
        public double size = 1; // the ship's length over V3's
        public double kD = 1; // real drag over the plan's, learned in each dip
        public double most; // strongest push it may use, kN
        public int count; // dips so far
        public double saved; // speed the air has taken, m/s
        public double spent; // speed the engines have taken, m/s
        public Func<V3, double, V3> more; // what else pulls, m/s2, at a place so many seconds from now. null: only the planet, as in plain KSP
        public Pass plan; // the next dip, or this one
        public string why = "";
        public double left; // speed still to burn, m/s
        public bool climb; // the engines are pushing it out of the air

        const double Early = 120; // s before the far end to plan the next dip, so that the burn sits round the far end
        const double Tiny = .01; // m/s that isn't worth a burn
        const double Warm = .8; // share of a part's limit: above this the next dips are shallower
        double near; // where the burn puts the near end, m from the planet's centre
        int side; // which way it burns: 1 faster, -1 slower
        bool planned;
        double warmest; // the hottest part in this dip, as a share of its limit
        double before; // speed taken from the plan at the start of a dip, m/s
        double felt; // speed the air took in this dip so far, m/s
        double check; // until it looks again whether it comes out, s
        double wanted; // speed it should have taken with kD = 1, m/s

        public Dips(World w)
        {
            this.w = w;
        }

        /// Takes over a ship on any path: on its way in, between two dips or in the middle of one.
        public void Resume(V3 r, V3 v)
        {
            double h = r.Mag - w.radius,
                high = High(r, v, w.mu) - w.radius;
            bool low = Low(r, v, w.mu) < w.radius + w.top * 1.03;
            if (high > firstHigh * 1.05 && !(low && high < 1e11))
                phase = Dip.Arrive;
            else if (h < w.top || V3.Dot(r, v) < 0 && h < w.top + 300 * -V3.Dot(r, v) / r.Mag)
                Enter();
            else
                phase = Dip.Out;
        }

        /// Everything in axes that don't turn. r: from the planet's centre, m. v: m/s. m: mass, t. felt: slowing by the
        /// air that the ship measures, m/s2.
        public DipOrder Step(V3 r, V3 v, double m, double slowing, double dt)
        {
            double h = r.Mag - w.radius;
            bool falling = V3.Dot(r, v) < 0;
            switch (phase)
            {
                case Dip.Arrive:
                    if (Seconds(r, v, m) <= 0)
                        phase = Dip.Brake;
                    return Hold(r, v, 0);
                case Dip.Brake:
                    return BrakeFirst(r, v, m, dt);
                case Dip.Out:
                    if (h > w.top && !falling && !planned || h > w.top && falling)
                        Plan(r, v, m);
                    return Hold(r, v, 0);
                case Dip.Trim:
                    return Burn(r, v, m, dt, Dip.In);
                case Dip.In:
                    return Through(r, v, m, slowing, dt);
                case Dip.Raise:
                    return Burn(r, v, m, dt, Dip.Done);
                default:
                    return Hold(r, v, 0);
            }
        }

        /// How long until the far end, s; minus when it has passed it. Good near the far end.
        static double ToTop(V3 r, V3 v, double mu)
        {
            double up = V3.Dot(r, v) / r.Mag,
                level = v.Off(r.Unit).Mag,
                pull = mu / (r.Mag * r.Mag) - level * level / r.Mag;
            return pull > 0 ? up / pull : 1e9;
        }

        /// The near end with no air counted, m from the centre.
        public static double Low(V3 r, V3 v, double mu)
        {
            double e = V3.Dot(v, v) / 2 - mu / r.Mag,
                l = V3.Cross(r, v).Mag;
            return l * l / mu / (1 + Math.Sqrt(Math.Max(0, 1 + 2 * e * l * l / (mu * mu))));
        }

        public static double High(V3 r, V3 v, double mu)
        {
            double e = V3.Dot(v, v) / 2 - mu / r.Mag,
                l = V3.Cross(r, v).Mag;
            if (e >= 0)
                return 1e12;
            double a = -mu / (2 * e);
            return a * (1 + Math.Sqrt(Math.Max(0, 1 - l * l / (mu * a))));
        }

        /// Until the braking burn round the near end has to start, s.
        double Seconds(V3 r, V3 v, double m)
        {
            if (V3.Dot(r, v) >= 0) // past the near end: brake at once if it is still close or would leave for good, else next time round
                return High(r, v, w.mu) > 1e11 || r.Mag < 1.15 * w.radius ? 0 : 1e9;
            double down = -V3.Dot(r, v) / r.Mag,
                level = v.Off(r.Unit).Mag,
                push = level * level / r.Mag - w.mu / (r.Mag * r.Mag),
                near = push > 0 ? down / push : 1e9,
                dv = v.Mag - Math.Sqrt(Math.Max(0, 2 * w.mu * (1 / r.Mag - 1 / (r.Mag + w.radius + firstHigh))));
            return near - Math.Max(0, dv) * m / most / 2;
        }

        DipOrder BrakeFirst(V3 r, V3 v, double m, double dt)
        {
            double far = w.radius + firstHigh;
            left = v.Mag - Math.Sqrt(Math.Max(0, 2 * w.mu * (1 / r.Mag - 1 / (r.Mag + far))));
            if (High(r, v, w.mu) <= far)
            {
                phase = Dip.Out;
                left = 0;
                return Hold(r, v, 0);
            }
            spent += most / m * dt;
            return Hold(r, v * -1, most);
        }

        /// At the far end: how much to burn so that the next dip is as deep as the heat allows, but not so deep that it
        /// wouldn't come out again.
        void Plan(V3 r, V3 v, double m)
        {
            if (ToTop(r, v, w.mu) > Early)
                return;
            planned = true;
            if (High(r, v, w.mu) - w.radius <= endHigh * 1.15)
            {
                Start(r, v, w.radius + endLow, Dip.Raise);
                return;
            }
            V3 along = v.Off(r.Unit).Unit;
            double shallow = more == null ? w.top : 1.3 * w.top, // other worlds and a flat planet can take the near end down by kilometres
                deep = .2 * w.top;
            for (int i = 0; i < 26; i++)
            {
                double mid = (shallow + deep) / 2;
                if (Fits(r, v + along * Aimed(r, v, w.radius + mid), m))
                    shallow = mid;
                else
                    deep = mid;
            }
            plan = Fly(r, v + along * Aimed(r, v, w.radius + shallow), m, kD);
            Start(r, v, w.radius + shallow, Dip.Trim);
        }

        void Start(V3 r, V3 v, double end, Dip burn)
        {
            near = end;
            side = Math.Sign(Aimed(r, v, near));
            phase = burn;
        }

        /// The change of level speed that puts the near end at this distance, from anywhere on the orbit, with no air counted, m/s.
        /// A ship that is hardly above it or lower can't have its near end there: then a round orbit at its own height.
        double Aimed(V3 r, V3 v, double end)
        {
            if (r.Mag < 1.005 * end)
                return Math.Sqrt(w.mu / r.Mag) - v.Off(r.Unit).Mag;
            double up = V3.Dot(r, v) / r.Mag,
                share = r.Mag * r.Mag / (end * end) - 1,
                level2 = (up * up + 2 * w.mu * (1 / end - 1 / r.Mag)) / share;
            return Math.Sqrt(Math.Max(0, level2)) - v.Off(r.Unit).Mag;
        }

        bool Fits(V3 r, V3 v, double m)
        {
            Pass p = Fly(r, v, m, kD),
                worse = Fly(r, v, m, Math.Max(1, kD) * (count == 0 ? 1.7 : 1.5));
            return p.heat <= heatMost && worse.high >= endHigh * .8 && p.high >= endHigh;
        }

        DipOrder Burn(V3 r, V3 v, double m, double dt, Dip next)
        {
            double aim = Aimed(r, v, near);
            left = Math.Abs(aim);
            V3 along = v.Off(r.Unit).Unit;
            if (left < Tiny || aim * side < 0)
            {
                left = 0;
                Enter();
                // the last dip can leave the far end so low that lifting one end isn't enough: then the other end is lifted too
                double end = Low(r, v, w.mu);
                bool again = next == Dip.Done && end < w.radius + .97 * endLow && High(r, v, w.mu) - end > .02 * endLow;
                phase = again ? Dip.Out : next;
                return Hold(r, v, 0);
            }
            double push = Math.Min(most, left * m / Math.Max(2, 2 * dt) + .002 * m);
            spent += push / m * dt;
            return Hold(r, along * side, push);
        }

        /// Ready for the next dip.
        void Enter()
        {
            phase = Dip.In;
            planned = climb = false;
            felt = wanted = check = warmest = 0;
            before = kD;
        }

        /// The dip itself: belly to the air, and learn how hard the air really brakes. If it would stay in, the engines
        /// push it out again.
        DipOrder Through(V3 r, V3 v, double m, double slowing, double dt)
        {
            double h = r.Mag - w.radius,
                heat;
            if (h < w.top)
            {
                Learn(Slow(r, v, m, 1, out heat).Mag, slowing, dt);
                check -= dt;
                if (check <= 0)
                {
                    check = 4;
                    double then = Fly(r, v, m, kD).high;
                    climb = then < Math.Max(endHigh * (climb ? .9 : .6), w.top * (climb ? 1.12 : 1.05));
                }
                if (climb)
                {
                    spent += most / m * dt;
                    return Hold(r, v, most);
                }
            }
            else if (V3.Dot(r, v) > 0 && felt > 0)
                Leave();
            if (h < .15 * w.top)
            {
                phase = Dip.Lost;
                why = "came down too deep to climb out again";
            }
            V3 wind = (v - V3.Cross(w.spin, r)).Unit,
                up = r.Unit.Off(wind).Unit;
            return new DipOrder { nose = up, belly = wind };
        }

        /// How hard the air really brakes. With the engines on, the ship can't feel that, so then the plan's figure counts.
        void Learn(double due, double slowing, double dt)
        {
            warmest = Math.Max(warmest, hot);
            felt += (climb ? due * kD : slowing) * dt;
            wanted += due * dt;
            if (wanted > 2 && !climb)
                kD = before + (Math.Max(.3, Math.Min(3, felt / wanted)) - before) * Math.Min(1, wanted / 10);
        }

        void Leave()
        {
            kD = count == 0 ? kD : (before + kD) / 2; // the air changes from day to day, so don't trust one dip
            if (warmest > Warm) // a part's heat goes with the fourth power of its temperature
                heatMost *= Math.Max(.5, Math.Pow((Warm - .05) / warmest, 4));
            count++;
            saved += felt;
            climb = false;
            phase = Dip.Out;
        }

        DipOrder Hold(V3 r, V3 way, double push)
        {
            V3 nose = way.Unit;
            return new DipOrder
            {
                nose = nose,
                belly = (r * -1).Off(nose).Unit,
                push = push,
            };
        }

        /// The air's braking here, m/s2, with the belly square to it.
        V3 Slow(V3 r, V3 v, double m, double k, out double heat)
        {
            heat = 0;
            double h = r.Mag - w.radius;
            if (h >= w.top)
                return new V3(0, 0, 0);
            Air a = w.air(h);
            V3 wind = v - V3.Cross(w.spin, r);
            double s = wind.Mag,
                M = s / a.sound,
                area = Home.Drag(Square, M) * Home.Fast(M) * Home.Thin(a.rho * s) * k * size;
            heat = 1.7415e-8 * Math.Sqrt(a.rho / Nose) * s * s * s;
            return wind * (-.5 * a.rho * s * area / 1000 / m);
        }

        V3 Pull(V3 r, V3 v, double t, double m, double k, out double heat)
        {
            double R = r.Mag;
            V3 g = r * (-w.mu / (R * R * R)) + Slow(r, v, m, k, out heat);
            return more == null ? g : g + more(r, t);
        }

        /// Step of the calculation, s: small in the air and close to it.
        double Pace(double far, double h)
        {
            if (h <= w.top * 1.02)
                return 2;
            return Math.Min(.02 * Math.Sqrt(far * far * far / w.mu), Math.Max(1, (h - w.top) / 9000));
        }

        /// Flies one dip ahead as a calculation, from anywhere above the air until it's out again.
        public Pass Fly(V3 r, V3 v, double m, double k)
        {
            var p = new Pass { high = -1, low = 1e99 };
            bool been = false,
                fell = false;
            while (p.time < 4e6)
            {
                double heat,
                    h = r.Mag - w.radius,
                    unused,
                    dt = Pace(r.Mag, h);
                if (h < .15 * w.top)
                    return p;
                bool up = V3.Dot(r, v) > 0,
                    past = fell && up;
                fell |= !up;
                if (h > w.top && (been || past))
                {
                    p.high = High(r, v, w.mu) - w.radius;
                    return p;
                }
                been |= h < w.top;
                p.low = Math.Min(p.low, h);
                p.slowed += Slow(r, v, m, k, out heat).Mag * dt;
                p.heat = Math.Max(p.heat, heat);
                V3 a1 = Pull(r, v, p.time, m, k, out unused),
                    r2 = r + v * (dt / 2),
                    v2 = v + a1 * (dt / 2),
                    a2 = Pull(r2, v2, p.time + dt / 2, m, k, out unused),
                    v3 = v + a2 * (dt / 2),
                    a3 = Pull(r + v2 * (dt / 2), v3, p.time + dt / 2, m, k, out unused),
                    v4 = v + a3 * dt,
                    a4 = Pull(r + v3 * dt, v4, p.time + dt, m, k, out unused);
                r = r + (v + 2 * v2 + 2 * v3 + v4) * (dt / 6);
                v = v + (a1 + 2 * a2 + 2 * a3 + a4) * (dt / 6);
                p.time += dt;
            }
            return p;
        }
    }
}
