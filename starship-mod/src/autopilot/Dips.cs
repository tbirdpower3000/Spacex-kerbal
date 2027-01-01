// Coming home from the Moon by many small dips into the air. The engines only do the first part of the braking. Then the
// ship goes round on a long orbit, and each time it passes the planet the air takes a little speed. At the far end of
// every orbit it sets the depth of the next dip with a small burn. Plain maths, no KSP.
// Real burns only: the engines pay for every change of orbit that the air doesn't make.
// The belly faces the air square on, so it brakes as hard as it can and makes no lift.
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
        public double heatMost = 30; // most heat on the belly, W/cm2: about 1,330 degrees C on the tiles, 14.5: about 1,075
        public double size = 1; // the ship's length over V3's
        public double kD = 1; // real drag over the plan's, learned in each dip
        public double most; // strongest push it may use, kN
        public int count; // dips so far
        public double saved; // speed the air has taken, m/s
        public double spent; // speed the engines have taken, m/s
        public Pass plan; // the next dip, or this one
        public string why = "";

        double aim; // speed to add along the level, m/s; minus slows down
        V3 along; // direction of that burn
        bool planned;
        double before; // speed taken from the plan at the start of a dip, m/s
        double felt; // speed the air took in this dip so far, m/s
        bool climb; // the engines are pushing it out of the air
        double check; // until it looks again whether it comes out, s
        double wanted; // speed it should have taken with kD = 1, m/s

        public Dips(World w)
        {
            this.w = w;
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
            if (V3.Dot(r, v) >= 0)
                return 0;
            double down = -V3.Dot(r, v) / r.Mag,
                level = v.Off(r.Unit).Mag,
                push = level * level / r.Mag - w.mu / (r.Mag * r.Mag),
                near = push > 0 ? down / push : 1e9,
                dv = v.Mag - Math.Sqrt(Math.Max(0, 2 * w.mu * (1 / r.Mag - 1 / (r.Mag + w.radius + firstHigh))));
            return near - Math.Max(0, dv) * m / most / 2;
        }

        DipOrder BrakeFirst(V3 r, V3 v, double m, double dt)
        {
            if (High(r, v, w.mu) <= w.radius + firstHigh)
            {
                phase = Dip.Out;
                return Hold(r, v, 0);
            }
            spent += most / m * dt;
            return Hold(r, v * -1, most);
        }

        /// At the far end: how much to burn so that the next dip is as deep as the heat allows, but not so deep that it
        /// wouldn't come out again.
        void Plan(V3 r, V3 v, double m)
        {
            if (ToTop(r, v, w.mu) > 30)
                return;
            planned = true;
            along = v.Off(r.Unit).Unit;
            if (r.Mag - w.radius <= endHigh * 1.15)
            {
                double near = w.radius + endLow,
                    want = Math.Sqrt(2 * w.mu * near / (r.Mag * (r.Mag + near)));
                aim = want - V3.Dot(v, along);
                phase = Dip.Raise;
                return;
            }
            double shallow = Aimed(r, v, w.top),
                deep = Aimed(r, v, .2 * w.top);
            for (int i = 0; i < 26; i++)
            {
                double mid = (shallow + deep) / 2;
                if (Fits(r, v + along * mid, m))
                    shallow = mid;
                else
                    deep = mid;
            }
            aim = shallow;
            plan = Fly(r, v + along * aim, m, kD);
            phase = Dip.Trim;
        }

        /// Burn that puts the near end at this height, with no air counted, m/s.
        double Aimed(V3 r, V3 v, double height)
        {
            double near = w.radius + height;
            return Math.Sqrt(2 * w.mu * near / (r.Mag * (r.Mag + near))) - V3.Dot(v, along);
        }

        bool Fits(V3 r, V3 v, double m)
        {
            Pass p = Fly(r, v, m, kD),
                worse = Fly(r, v, m, Math.Max(1, kD) * (count == 0 ? 1.7 : 1.5));
            return p.heat <= heatMost && worse.high >= endHigh * .8 && p.high >= endHigh;
        }

        DipOrder Burn(V3 r, V3 v, double m, double dt, Dip next)
        {
            if (Math.Abs(aim) < .01)
            {
                phase = next;
                planned = false;
                felt = wanted = check = 0;
                climb = false;
                before = kD;
                return Hold(r, v, 0);
            }
            double push = Math.Min(most, Math.Abs(aim) * m / Math.Max(2, 2 * dt)),
                dv = Math.Min(Math.Abs(aim), push / m * dt);
            V3 way = along * Math.Sign(aim);
            aim -= Math.Sign(aim) * dv;
            spent += dv;
            return Hold(r, way, push);
        }

        /// The dip itself: belly to the air, and learn how hard the air really brakes. If it would stay in, the engines
        /// push it out again.
        DipOrder Through(V3 r, V3 v, double m, double slowing, double dt)
        {
            double h = r.Mag - w.radius,
                heat;
            if (h < w.top)
            {
                felt += slowing * dt;
                wanted += Slow(r, v, m, 1, out heat).Mag * dt;
                if (wanted > 2)
                    kD = before + (felt / wanted - before) * Math.Min(1, wanted / 10);
                check -= dt;
                if (check <= 0)
                {
                    check = 4;
                    double then = Fly(r, v, m, kD).high;
                    climb = then < endHigh * (climb ? .9 : .6);
                }
                if (climb)
                {
                    spent += most / m * dt;
                    return Hold(r, v, most);
                }
            }
            else if (V3.Dot(r, v) > 0 && felt > 0)
            {
                kD = count == 0 ? kD : (before + kD) / 2; // the air changes from day to day, so don't trust one dip
                count++;
                saved += felt;
                phase = Dip.Out;
            }
            if (h < .15 * w.top)
            {
                phase = Dip.Lost;
                why = "came down too deep to climb out again";
            }
            V3 wind = (v - V3.Cross(w.spin, r)).Unit,
                up = r.Unit.Off(wind).Unit;
            return new DipOrder { nose = up, belly = wind };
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

        V3 Pull(V3 r, V3 v, double m, double k, out double heat)
        {
            double R = r.Mag;
            return r * (-w.mu / (R * R * R)) + Slow(r, v, m, k, out heat);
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
            bool been = false;
            while (p.time < 4e6)
            {
                double heat,
                    h = r.Mag - w.radius,
                    unused,
                    dt = Pace(r.Mag, h);
                if (h < .15 * w.top)
                    return p;
                bool past = p.low < h && V3.Dot(r, v) > 0 && p.time > 100;
                if (h > w.top && (been || past))
                {
                    p.high = High(r, v, w.mu) - w.radius;
                    return p;
                }
                been |= h < w.top;
                p.low = Math.Min(p.low, h);
                p.slowed += Slow(r, v, m, k, out heat).Mag * dt;
                p.heat = Math.Max(p.heat, heat);
                V3 a1 = Pull(r, v, m, k, out unused),
                    r2 = r + v * (dt / 2),
                    v2 = v + a1 * (dt / 2),
                    a2 = Pull(r2, v2, m, k, out unused),
                    v3 = v + a2 * (dt / 2),
                    a3 = Pull(r + v2 * (dt / 2), v3, m, k, out unused),
                    v4 = v + a3 * dt,
                    a4 = Pull(r + v3 * dt, v4, m, k, out unused);
                r = r + (v + 2 * v2 + 2 * v3 + v4) * (dt / 6);
                v = v + (a1 + 2 * a2 + 2 * a3 + a4) * (dt / 6);
                p.time += dt;
            }
            return p;
        }
    }
}
