// The Space Shuttle's climb guidance, Powered Explicit Guidance, for one stage at full push and then held to a limit in g,
// as the Shuttle held 3 g. Written by us from published papers. No NASA code is copied.
//   Brand, Brown, Higgins, "Unified Powered Flight Guidance", NASA CR-134149 (1973): the order of the sums
//   Mahajan, Condon, AAS 25-844 (2025): the sums of the push, the predictor and the corrector (algorithm 1)
// Each round it works out the whole rest of the burn: what the engines will give, what gravity will take, where that
// ends, and how much speed is still to be gained ("go") to end in the wanted orbit.
using System;

namespace StarshipAutopilot
{
    public class Shuttle
    {
        const double Cycle = 1.94; // s between two rounds, the Shuttle's own
        const double Freeze = 8; // s before the end: the steering is no longer changed. Our choice
        readonly World w;
        readonly double orbit; // m from the centre
        readonly double speed; // m/s wanted there, level
        readonly double limit; // the most the engines may push, m/s2
        public double left; // s of burn left
        public int rounds; // in the last call
        public bool done;
        V3 go, grav, bias, end; // speed to gain, m/s; fall during the burn, m; correction, m; aimed end, m
        V3 point, turn; // steering: the direction at the middle of the burn, and its change per second
        double middle; // s from the last round to the middle of the burn
        double since; // s from the last round
        bool begun;
        double lastLeft;

        /// height: where the burn ends. other: the height on the far side of the path it leaves, m.
        public Shuttle(World w, double height, double other, double limit)
        {
            this.w = w;
            orbit = w.radius + height;
            this.limit = limit;
            speed = Math.Sqrt(w.mu * (2 / orbit - 2 / (2 * w.radius + height + other)));
        }

        /// r, v: among the stars. normal: at right angles to the wanted plane. a: push now, m/s2. ve: exhaust, m/s.
        public Order Step(V3 r, V3 v, V3 normal, double a, double ve, V3 gained, double dt)
        {
            if (begun)
            {
                go = go - gained;
                left -= dt;
                since += dt;
            }
            if (!begun || since >= Cycle && left > Freeze)
                Plan(r, v, normal, a, ve);
            V3 nose = (point + turn * (since - middle)).Unit;
            double need = V3.Dot(go, nose);
            if (need <= .02)
            {
                done = true;
                return new Order { nose = nose };
            }
            return new Order { nose = nose, throttle = Math.Min(Math.Min(1, limit / a), need / (a * dt)) };
        }

        void Plan(V3 r, V3 v, V3 normal, double a, double ve)
        {
            V3 level = V3.Cross(normal, r.Unit).Unit;
            bool first = !begun;
            if (first)
            {
                // the first guess: an end 20 degrees further on, falling as gravity pulls now
                end = (r.Unit * Math.Cos(.35) + level * Math.Sin(.35)) * orbit;
                go = V3.Cross(normal, end.Unit) * speed - v;
                begun = true;
            }
            rounds = 0;
            V3 before = go;
            do
            {
                before = go;
                Round(r, v, normal, a, ve, first && rounds == 0);
                rounds++;
            } while ((go - before).Mag > .5 && rounds < (first ? 60 : 10));
            since = 0;
        }

        void Round(V3 r, V3 v, V3 normal, double a, double ve, bool first)
        {
            double tau = ve / a, l = go.Mag, l1 = a < limit ? Math.Min(l, ve * Math.Log(limit / a)) : 0, t1 = tau * (1 - Math.Exp(-l1 / ve));
            // the sums of the push over the burn: first at full push,
            double j = tau * l1 - ve * t1, s = l1 * t1 - j, q = s * tau - ve * t1 * t1 / 2, h = j * t1 - q, p = q * tau - ve * t1 * t1 * t1 / 6;
            // then held to the limit
            double l2 = l - l1, d = l2 / limit, t = t1 + d;
            if (d > 0)
            {
                p += limit * d * d * (d * d / 12 + d * t1 / 3 + t1 * t1 / 2) + h * d;
                q += limit * d * d * (d / 6 + t1 / 2) + j * d;
                s += l1 * d + limit * d * d / 2;
                j += l2 * (t1 + d / 2);
                h = j * t - q;
            }
            V3 to = go.Unit;
            grav = first ? r.Unit * (-w.mu / r.Mag / r.Mag * t * t / 2 * .5) : grav * (t / lastLeft * (t / lastLeft));
            lastLeft = t;
            // where the engines must still carry the ship; how far along the path is left free
            V3 far = end - (r + v * t + grav), along = V3.Cross(normal, end.Unit).Unit;
            V3 side = far.Off(along);
            far = side + along * ((s - V3.Dot(to, side)) / V3.Dot(to, along)) + bias;
            double mid = j / l;
            V3 rate = (far - to * s) / (q - s * mid);
            V3 nose = (to - rate * mid).Unit;
            double angle = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, to)))), slow = -angle * l / j;
            V3 across = rate.Mag > 1e-12 ? rate.Unit : new V3(0, 0, 0);
            V3 vPush = to * (l - l * angle * angle / 2 - j * angle * slow - h * slow * slow / 2) - across * (l * angle + j * slow);
            V3 rPush = to * (s - s * angle * angle / 2 - q * angle * slow - p * slow * slow / 2) - across * (s * angle + q * slow);
            bias = far - rPush;
            V3 over = go - vPush;
            // what gravity takes: a free fall close to the powered path
            V3 r1 = r - rPush * .1 - vPush * (t / 30), v1 = v + rPush * (1.2 / t) - vPush * .1, r2 = r1, v2 = v1;
            Fall(ref r2, ref v2, t);
            grav = r2 - r1 - v1 * t;
            // where that ends, and what is missing there
            V3 stop = (r + v * t + grav + rPush).Off(normal);
            end = stop.Unit * orbit;
            go = V3.Cross(normal, end.Unit).Unit * speed - v - (v2 - v1) + over;
            left = t;
            point = to;
            turn = rate;
            middle = mid;
        }

        void Fall(ref V3 r, ref V3 v, double t)
        {
            int n = 1 + (int)(t / 8);
            double d = t / n;
            for (int i = 0; i < n; i++)
            {
                V3 a1 = Pull(r), a2 = Pull(r + v * (d / 2)), v2 = v + a1 * (d / 2);
                V3 a3 = Pull(r + v2 * (d / 2)), v3 = v + a2 * (d / 2), a4 = Pull(r + v3 * d), v4 = v + a3 * d;
                r = r + (v + v2 * 2 + v3 * 2 + v4) * (d / 6);
                v = v + (a1 + a2 * 2 + a3 * 2 + a4) * (d / 6);
            }
        }

        V3 Pull(V3 r)
        {
            return r * (-w.mu / (r.Mag * r.Mag * r.Mag));
        }
    }
}
