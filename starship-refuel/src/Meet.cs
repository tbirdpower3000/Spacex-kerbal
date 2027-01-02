// Rendezvous guidance: brings the ship next to another one in a different orbit, the way real missions do it. Plain maths, no KSP.
// Burns are worked out from the real two-body orbits (Lambert's problem, solved with Izzo's 2015 method): match the planes, burn onto a path
// that meets the other ship, correct on the way, brake beside it. Only engines and thrusters move the ship, and coasting is free.
// Nothing here keeps a direction from one step to the next, because KSP turns its axes with the planet in low orbits.
using System;
namespace StarshipRefuel
{
    /// A world flattened by its own spin.
    public struct Oblate
    {
        public double much; // m5/s2: 1.5 J2 mu R2. 0: a ball
        public V3 axis;

        /// much: as in the field above.
        public Oblate(double much, V3 axis) { this.much = much; this.axis = axis.Mag > 0 ? axis.Unit : axis; }

        public Oblate(double j2, double mu, double radius, V3 axis)
        {
            much = 1.5 * j2 * mu * radius * radius;
            this.axis = axis.Unit;
        }

        /// What the flattening adds to the pull at r, seen from its centre.
        public V3 Pull(V3 r)
        {
            double d2 = V3.Dot(r, r), up = V3.Dot(r, axis), k = much / (d2 * d2 * Math.Sqrt(d2));
            return r * (k * (5 * up * up / d2 - 1)) - axis * (2 * k * up);
        }
    }

    /// A coasting ship some time later. Round a flattened planet, which only a game with Principia has, it is pulled off its ellipse in steps:
    /// half of the extra pull, the ellipse, the other half. In plain KSP flat.much is 0 and this is the ellipse alone.
    public class Drift
    {
        const int Steps = 48;                               // to a turn: 5 m off after a day round the real Earth
        readonly double mu, step; readonly Oblate flat;
            readonly System.Collections.Generic.List<V3> rs = new System.Collections.Generic.List<V3>(), vs = new
            System.Collections.Generic.List<V3>();
        public Drift(double mu, Oblate flat, V3 r, V3 v) { this.mu = mu; this.flat = flat; step = Step(mu, r, v); rs.Add(r); vs.Add(v); }
        static double Step(double mu, V3 r, V3 v) { return Math.Min(Orbits.Period(mu, r, v), 1e5) / Steps; }
        static void One(double mu, Oblate flat, ref V3 r, ref V3 v, double t) { v = v + flat.Pull(r) * (t / 2); Orbits.Coast(mu, ref r, ref v, t);
            v = v + flat.Pull(r) * (t / 2); }
        /// Once. For many moments of one coast make a Drift: it keeps the places on the way.
        public static void Ahead(double mu, Oblate flat, ref V3 r, ref V3 v, double t)
        {
            if (flat.much <= 0) { Orbits.Coast(mu, ref r, ref v, t); return; }
            int n = (int)Math.Min(20000, Math.Ceiling(Math.Abs(t) / Step(mu, r, v))); for (int i = 0; i < n; i++) One(mu, flat, ref r, ref v, t / n);
        }
        public void At(double t, out V3 r, out V3 v)
        {
            r = rs[0]; v = vs[0]; if (flat.much <= 0 || t <= 0) { Orbits.Coast(mu, ref r, ref v, t); return; }
            int n = (int)Math.Min(20000, t / step);
            while (rs.Count <= n) { V3 a = rs[rs.Count - 1], b = vs[vs.Count - 1]; One(mu, flat, ref a, ref b, step); rs.Add(a); vs.Add(b); }
            r = rs[n]; v = vs[n]; One(mu, flat, ref r, ref v, t - n * step);
        }
    }
    public static class Orbits
    {
        // Where a coasting ship will be after t seconds (universal variables)
        public static void Coast(double mu, ref V3 r, ref V3 v, double t)
        {
            double r0 = r.Mag, vr = V3.Dot(r, v) / r0, al = 2 / r0 - V3.Dot(v, v) / mu, sq = Math.Sqrt(mu); if (al > 0) { double T = 2 * Math.PI / (sq * Math.Pow(al, 1.5)); t -= T * Math.Round(t / T); }
            double x = al > 0 ? sq * t * al : sq * t / r0, C = .5, S = 1 / 6.0; for (int i = 0; i < 60; i++)
            {
                double z = al * x * x; Stumpff(z, out C, out S); double F = r0 * vr / sq * x * x * C + (1 - al * r0) * x * x * x * S + r0 * x - sq * t, D = r0 * vr / sq * x * (1 - al * x * x * S) + (1 - al * r0) * x * x * C + r0, d = F / D; x -= d; if (Math.Abs(d) < 1e-7) break;
            }
            double zz = al * x * x; Stumpff(zz, out C, out S); double f = 1 - x * x / r0 * C, g = t - x * x * x * S / sq; V3 q = r * f + v * g; double rm = q.Mag, fd = sq / (rm * r0) * (al * x * x * x * S - x), gd = 1 - x * x / rm * C; v = r * fd + v * gd; r = q;
        }
        static void Stumpff(double z, out double C, out double S)
        {
            if (z > 1e-6) { double q = Math.Sqrt(z); C = (1 - Math.Cos(q)) / z; S = (q - Math.Sin(q)) / (q * z); } else if (z < -1e-6) { double q = Math.Sqrt(-z); C = (Math.Cosh(q) - 1) / -z; S = (Math.Sinh(q) - q) / (q * -z); } else { C = .5 - z / 24; S = 1 / 6.0 - z / 120; }
        }
        // Speeds needed at both ends to go from r1 to r2 in t seconds, turning the same way as h, with n full turns. big picks the slower or faster of the two answers when n > 0
        public static bool Lambert(double mu, V3 r1, V3 r2, double t, V3 h, int n, bool big, out V3 v1, out V3 v2)
        {
            v1 = v2 = new V3(0, 0, 0); double a1 = r1.Mag, a2 = r2.Mag, c = (r2 - r1).Mag, s = (a1 + a2 + c) / 2; if (t <= 0 || c < 1) return false; V3 i1 = r1.Unit, i2 = r2.Unit, ih = V3.Cross(i1, i2); if (ih.Mag < 1e-9) return false; ih = ih.Unit;
            double l = Math.Sqrt(Math.Max(0, 1 - c / s)); if (V3.Dot(ih, h) < 0) { l = -l; ih = -ih; } V3 t1 = V3.Cross(ih, i1), t2 = V3.Cross(ih, i2); double T = Math.Sqrt(2 * mu / (s * s * s)) * t, x;
            if (n == 0) { double T0 = Math.Acos(l) + l * Math.Sqrt(1 - l * l), T1 = 2 / 3.0 * (1 - l * l * l); x = T >= T0 ? Math.Pow(T0 / T, 2 / 3.0) - 1 : T < T1 ? 2.5 * T1 * (T1 - T) / (T * (1 - Math.Pow(l, 5))) + 1 : Math.Pow(T / T0, .6931471805599453 / Math.Log(T1 / T0)) - 1; }
            else { double q = big ? Math.Pow(8 * T / (n * Math.PI), 2 / 3.0) : Math.Pow((n * Math.PI + Math.PI) / (8 * T), 2 / 3.0); x = (q - 1) / (q + 1); if (T < n * Math.PI) return false; }
            double e = 1; for (int i = 0; i < 20 && Math.Abs(e) > 1e-11; i++)
            {
                if (Math.Abs(x - 1) < 1e-4) x = x < 1 ? 1 - 1e-4 : 1 + 1e-4; if (x <= -1) return false; double tt = Time(x, l, n), u = 1 - x * x, y = Math.Sqrt(1 - l * l * u), l3 = l * l * l, k = 1 - l * l, d1 = (3 * tt * x - 2 + 2 * l3 * x / y) / u, d2 = (3 * tt + 5 * x * d1 + 2 * k * l3 / (y * y * y)) / u, d3 = (7 * x * d2 + 8 * d1 - 6 * k * l3 * l * l * x / Math.Pow(y, 5)) / u;
                double d = tt - T; e = d * (d1 * d1 - d * d2 / 2) / (d1 * (d1 * d1 - d * d2) + d3 * d * d / 6); x -= e; if (double.IsNaN(x)) return false;
            }
            if (x <= -1 || Math.Abs(Time(x, l, n) - T) > 1e-6 * T) return false; double Y = Math.Sqrt(1 - l * l * (1 - x * x)), g = Math.Sqrt(mu * s / 2), p = (a1 - a2) / c, sg = Math.Sqrt(Math.Max(0, 1 - p * p)), vt = g * sg * (Y + l * x);
            v1 = i1 * (g * ((l * Y - x) - p * (l * Y + x)) / a1) + t1 * (vt / a1); v2 = i2 * (-g * ((l * Y - x) + p * (l * Y + x)) / a2) + t2 * (vt / a2); return true;
        }
        static double Time(double x, double l, int n)
        {
            double a = 1 / (1 - x * x); if (a > 0) { double al = 2 * Math.Acos(Math.Max(-1, Math.Min(1, x))), b = 2 * Math.Asin(Math.Min(1, Math.Sqrt(l * l / a))); if (l < 0) b = -b; return a * Math.Sqrt(a) * ((al - Math.Sin(al)) - (b - Math.Sin(b)) + 2 * Math.PI * n) / 2; }
            double q = x + Math.Sqrt(x * x - 1); double A = 2 * Math.Log(q), w = Math.Sqrt(-l * l / a), B = 2 * Math.Log(w + Math.Sqrt(w * w + 1)); if (l < 0) B = -B; return -a * Math.Sqrt(-a) * ((B - Math.Sinh(B)) - (A - Math.Sinh(A))) / 2;
        }
        public static double Period(double mu, V3 r, V3 v) { double a = 1 / (2 / r.Mag - V3.Dot(v, v) / mu); return a > 0 ? 2 * Math.PI * Math.Sqrt(a * a * a / mu) : 1e99; }
        public static double Low(double mu, V3 r, V3 v) { V3 h = V3.Cross(r, v), e = V3.Cross(v, h) * (1 / mu) - r.Unit; return V3.Dot(h, h) / mu / (1 + e.Mag); }
    }
    public enum Way { Start, Plane, Plan, Wait, Burn, Coast, Fix, Brake, There, Cannot }
    public class Order { public V3 aim, slide; public bool point; public double push; public double warpTo = -1, burn = -1; }        // aim: which way to point the nose; push: main engines, m/s2; slide: thrusters, m/s2; burn: when the engines start, s
    public class Meet
    {
        /// A flattened planet makes an orbit rise and fall by some kilometres within a turn, so its ellipse doesn't tell how low the ship really comes. The
        /// plan is flown ahead, and when it comes too low the search starts again with its ellipses kept that much higher.
        double Lowest { get { return floor + higher; } }
        double higher;
        /// Half a turn or a whole one from the start, a kilometre to the side can only be had by turning the whole orbit, for 100 m/s and more, and the quick sums of the
        /// search are a kilometre off. When the burn flown ahead costs more than the search says, it looks again this much (the sine) away from there.
        double aside;
        double Bottom(V3 r, V3 v, double t) { double low = 1e99; int n = (int)(Math.Min(t, Orbits.Period(mu, r, v)) / 60) + 1;
            for (int i = 0; i < n; i++) { low = Math.Min(low, r.Mag); Drift.Ahead(mu, bulge, ref r, ref v, 60); } return low; }
        public Way way = Way.Start; public double mu, floor, t1, t2, dv1, dv2, main = 10, small = .1; public int turns; public bool big; public string why = ""; public double next, spent, need, budget = 1e9, planeAngle; double planeAt; bool fired;
        public double size;      // the two ships' reach from their centres, added up, m: a big station's wheels must stay well clear
        double Trail { get { return Math.Max(500, size * 1.3 + 150); } }
        double Clear { get { return Math.Max(150, size + 30); } }
        public V3 left;
        public Oblate bulge;      // the planet's flattening, only in a game with Principia
        // Where to stop: half a kilometre short of the other ship, on the side this ship comes from, so that the path never leads past or through it.
        // side is measured along the other ship's path, across it and up, so it turns with the ship on its orbit
        V3 side = new V3(-1, 0, 0);
        V3 Spot(V3 R, V3 W)
        {
            V3 along = W.Unit, across = V3.Cross(R, W).Unit, up = V3.Cross(across, along) * -1;
            return R + (along * side.x + across * side.y + up * side.z) * Trail;
        }
        void ComeFrom(V3 way, V3 R, V3 W)
        {
            V3 d = way.Unit, along = W.Unit, across = V3.Cross(R, W).Unit, up = V3.Cross(across, along) * -1;
            if (d.Mag > .5) side = new V3(V3.Dot(d, along), V3.Dot(d, across), V3.Dot(d, up));
        }
        // What the flattening does to a coast, compared with its ellipse: it turns the orbit's plane about the planet's axis and moves the ship along the
        // orbit. Both are taken from the orbit before the burn and scaled to the one after it, and the ellipse's sums aim that much beside. Ships that wait
        // in different orbits are turned by different amounts: bringing the planes together again costs fuel, and the search has to know it
        struct Bend
        {
            V3 axis, plane; double node, along;
            static double Round(V3 a, V3 b, V3 k) { return Math.Atan2(V3.Dot(V3.Cross(a, b), k), V3.Dot(a, b)); }
            // e, f: where the ellipse ends; r, v: where the ship really is then; slow: how far the plane turns by the book, for orbits along the equator, whose plane hardly shows a direction
            public Bend(V3 axis, V3 e, V3 f, V3 r, V3 v, double slow)
            {
                this.axis = axis; plane = V3.Cross(e, f).Unit; V3 now = V3.Cross(r, v).Unit, a = plane.Off(axis), b = now.Off(axis);
                node = a.Mag < .1 || b.Mag < .1 ? slow : Round(a, b, axis); along = Round(e.Turn(axis, node), r, now);
            }
            public V3 Aim(V3 r) { return r.Turn(axis, -node).Turn(plane, -along); }
            public V3 Real(V3 v) { return v.Turn(plane, along).Turn(axis, node); }
            /// The same for a ship that leaves r with speed x instead of v. A low, fast orbit is turned more.
            /// Limited, because a first guess can be a wild orbit that no burn here leads to.
            public Bend After(double mu, V3 r, V3 v, V3 x)
            {
                V3 h = V3.Cross(r, v), k = V3.Cross(r, x);
                    double a = Orbits.Period(mu, r, v) * Sq(V3.Dot(h, h)), b = Orbits.Period(mu, r, x) * Sq(V3.Dot(k, k)), f = Math.Max(.6,
                    Math.Min(1.6, a / b)), tilt = V3.Dot(h.Unit, axis);
                Bend o = this; o.along *= f; if (Math.Abs(tilt) > .01) o.node *= f * V3.Dot(k.Unit, axis) / tilt; return o;
            }
        }
        double Slow(V3 r, V3 v, double t) { V3 h = V3.Cross(r, v); double p = V3.Dot(h, h) / mu;
            return -bulge.much / mu * 2 * Math.PI / Orbits.Period(mu, r, v) / (p * p) * V3.Dot(h.Unit, bulge.axis) * t; }
        Bend Bent(V3 r, V3 v, double t) { double slow = Slow(r, v, t); V3 e = r, f = v; Orbits.Coast(mu, ref e, ref f, t);
            Drift.Ahead(mu, bulge, ref r, ref v, t); return new Bend(bulge.axis, e, f, r, v, slow); }
        double enough = 1e99;      // the search has found a much cheaper way: no need to work a dear one out to the end
        // The burn at r that leads to aim, and the speed there
        bool Shot(Bend bend, V3 r, V3 v, V3 aim, double t, int n, bool b, out V3 x, out V3 y)
        {
            V3 h = V3.Cross(r, v); if (!(bulge.much > 0)) return Orbits.Lambert(mu, r, aim, t, h, n, b, out x, out y);
            Bend k = bend; x = y = v; for (int i = 0; i < 3; i++) { if (!Orbits.Lambert(mu, r, k.Aim(aim), t, h, n, b, out x, out y)) return false;
                if ((x - v).Mag > enough) return false; if (i < 2) k = bend.After(mu, r, v, x); }
            y = k.Real(y); return true;
        }
        // The same burn, flown ahead: what it misses by goes into the aim. The best try counts, and the first one that is
        // no better ends it
        bool Exactly(V3 r, V3 h, V3 aim, double t, int n, bool b, ref V3 x, ref V3 y)
        {
            double best = 1e99; V3 tx = x;
            for (int i = 0; i < 6; i++)
            {
                V3 e = r, f = tx, p = r, q = tx, x1, y1; Orbits.Coast(mu, ref e, ref f, t); Drift.Ahead(mu, bulge, ref p, ref q, t);
                double off = (p - aim).Mag;
                if (!(off < best)) break;
                best = off; x = tx; y = q; if (off < 5 || !Orbits.Lambert(mu, r, aim - (p - e), t, h, n, b, out x1, out y1)) break; tx = x1;
            }
            return best < 1e98;
        }
        bool Burn(V3 r, V3 v, V3 R, V3 W, double t, int n, bool b, out V3 x, out V3 y)
        {
            V3 h = V3.Cross(r, v), aim = Spot(R, W);
                return Shot(Bent(r, v, t), r, v, aim, t, n, b, out x, out y) && Exactly(r, h, aim, t, n, b, ref x, ref y);
        }
        // After the search: the side the planned path arrives from
        void ComeAlong(double now, V3 r, V3 v, V3 R, V3 W)
        {
            V3 x, y; Drift.Ahead(mu, bulge, ref r, ref v, t1 - now); Drift.Ahead(mu, bulge, ref R, ref W, t2 - now); if (bulge.much > 0) {
                if (Burn(r, v, R, W, t2 - t1, turns, big, out x, out y)) ComeFrom(W - y, R, W); return; }
            if (Orbits.Lambert(mu, r, Spot(R, W), t2 - t1, V3.Cross(r, v), turns, big, out x, out y)) ComeFrom(W - y, R, W);
        }
        // ---- the search: when to leave, how long to fly
        double Cost(Drift ours, Drift other, double go, double fly, int n, bool b, out double a, out double c)
        {
            a = c = 0; V3 p, q, P, Q, x, y; ours.At(go, out p, out q); other.At(go + fly, out P, out Q);
            bool flat = bulge.much > 0; var bend = new Bend(); V3 aim = Spot(P, Q); if (flat) { V3 e = p, f = q, s, u;
                Orbits.Coast(mu, ref e, ref f, fly); ours.At(go + fly, out s, out u); bend = new Bend(bulge.axis, e, f, s, u, Slow(p, q, fly)); }
            if (flat && V3.Cross(p.Unit, aim.Unit).Mag < aside) return 1e99; if (!Shot(bend, p, q, aim, fly, n, b, out x, out y)) return 1e99;
            double T = Orbits.Period(mu, p, x), ang = Math.Atan2(V3.Dot(V3.Cross(p, P), V3.Cross(p, q).Unit), V3.Dot(p, P));
            bool passesLow = fly > .5 * T || V3.Dot(p, x) < 0 && V3.Dot(P, y) > 0; if (passesLow && Orbits.Low(mu, p, x) < Lowest) return 1e99;
            if (T > 1e90) return 1e99;
            a = (x - q).Mag; c = (y - Q).Mag; return a + c + (go + fly) / 1500;                                             // 1 m/s of fuel is worth about 25 minutes of waiting
        }
        // So many turns need at least so much time. A plan close to that limit jumps with every small correction, and there are always some round a
        // flattened planet: two minutes less must still give nearly the same burns
        bool Firm(Drift ours, Drift other, double go, double fly, int n, bool b, double cost)
        {
            double a, c; return !(bulge.much > 0) || n == 0 || Cost(ours, other, go, fly - 120, n, b, out a, out c) < cost + 40;
        }
        // Round a flattened planet the search takes seconds. In the game it runs on another core, on a copy, so that the picture doesn't stop
        public bool later;
        public bool Thinking { get { return work != null; } }
        Meet work;
        bool found;
        volatile bool finished;

        /// False while the search is still going.
        bool Ready(double now, V3 r, V3 v, V3 R, V3 W)
        {
            if (!later || !(bulge.much > 0))
            {
                found = Search(now, r, v, R, W);
                return true;
            }
            if (work == null)
            {
                Meet m = work = (Meet)MemberwiseClone();
                m.finished = false;
                System.Threading.ThreadPool.QueueUserWorkItem(x => m.Work(now, r, v, R, W));
            }
            if (!work.finished)
                return false;
            Take(work);
            work = null;
            // the first burn is at least 150 s away when the search starts; if it took too long, search again
            return !found || now < t1 - dv1 / main / 2 - 45;
        }

        void Decide()
        {
            way = Way.Cannot;
            if (!found)
                why = "No safe way between these two orbits.";
            else if (need * 1.1 + 10 > budget)
                why = "Not enough fuel: it takes about " + need.ToString("F0") + " m/s.";
            else
                way = Way.Wait;
        }

        void Work(double now, V3 r, V3 v, V3 R, V3 W)
        {
            try
            {
                found = Search(now, r, v, R, W);
            }
            catch (Exception)
            {
                found = false; // then it says that there is no way, and the ship stays where it is
            }
            finished = true;
        }

        void Take(Meet m)
        {
            found = m.found;
            t1 = m.t1;
            t2 = m.t2;
            dv1 = m.dv1;
            dv2 = m.dv2;
            need = m.need;
            turns = m.turns;
            big = m.big;
            side = m.side;
            higher = m.higher;
            aside = m.aside;
            fired = m.fired;
        }

        public bool Search(double now, V3 r, V3 v, V3 R, V3 W)
        {
            if (!(bulge.much > 0)) { higher = aside = 0; return Seek(now, r, v, R, W); }
            double best = 1e99, b1 = 0, b2 = 0, d1 = 0, d2 = 0, up = 0; int bn = 0; bool bb = false; V3 bs = side; higher = aside = 0;
            for (int i = 0; i < 7 && Seek(now, r, v, R, W); i++)
            {
                V3 p = r, q = v, P = R, Q = W, x, y; Drift.Ahead(mu, bulge, ref p, ref q, t1 - now); Drift.Ahead(mu, bulge, ref P, ref Q, t2 - now);
                bool can = Burn(p, q, P, Q, t2 - t1, turns, big, out x, out y); double a = (x - q).Mag, c = (y - Q).Mag;
                // an orbit that is that low already is no reason to refuse
                double under = can ? Math.Min(floor, Bottom(p, q, 1e9)) - Bottom(p, x, t2 - t1) : 0;
                if (can && under < 1 && a + c < best) { best = a + c; b1 = t1; b2 = t2; d1 = a; d2 = c; bn = turns; bb = big; bs = side; up = higher;
                    }
                if ((!can || a + c > need + 30) && aside < .5) aside += .17; else if (under < 1) break; else higher += under + 1000;
            }
            if (best > 1e98) return false; t1 = b1; t2 = b2; dv1 = d1; dv2 = d2; need = best; turns = bn; big = bb; side = bs; higher = up;
            fired = false; return true;
        }
        bool Seek(double now, V3 r, V3 v, V3 R, V3 W)
        {
            double T = Math.Min(Orbits.Period(mu, r, v), Orbits.Period(mu, R, W)), best = 1e99, bg = 0, bf = 0, a, c; int bn = 0; bool bb = false;
            double first = 150; Drift ours = new Drift(mu, bulge, r, v), other = new Drift(mu, bulge, R, W);
            for (int i = 0; i < 40; i++) for (int j = 0; j < 130; j++)
            {
                double go = first + 1.6 * T * i / 40, fly = T * (.25 + j * .075); int most = (int)(fly / T * 1.3) + 1;
                for (int n = 0; n <= most; n++) for (int k = 0; k < (n == 0 ? 1 : 2); k++) {
                    enough = best + 100; double q = Cost(ours, other, go, fly, n, k == 1, out a, out c); if (q < best && Firm(ours, other, go, fly, n, k == 1, q)) {
                        best = q; bg = go; bf = fly; bn = n; bb = k == 1; } }
            }
            enough = 1e99; if (best > 1e98) return false; double sg = T / 40, sf = T * .04; while (sg > .5) { bool ok = false;
                for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) {
                    double go = Math.Max(first, bg + i * sg), fly = bf + j * sf, q = Cost(ours, other, go, fly, bn, bb, out a, out c);
                    if (q < best - 1e-9 && Firm(ours, other, go, fly, bn, bb, q)) { best = q; bg = go; bf = fly; ok = true; } } if (!ok) { sg /= 2;
                    sf /= 2; } }
            Cost(ours, other, bg, bf, bn, bb, out dv1, out dv2); t1 = now + bg; t2 = t1 + bf; turns = bn; big = bb; need = dv1 + dv2; fired = false;
            ComeAlong(now, r, v, R, W); return true;
        }
        // speed still to gain now to arrive at t2
        bool ToGo(double now, V3 r, V3 v, V3 R, V3 W, bool any, out V3 d)
        {
            V3 P = R, Q = W, x, y = R; Drift.Ahead(mu, bulge, ref P, ref Q, t2 - now); bool flat = bulge.much > 0;
            Bend bend = flat ? Bent(r, v, t2 - now) : new Bend(); V3 aim = Spot(P, Q); int bn = 0; bool bb = false; V3 h = V3.Cross(r, v);
            d = new V3(0, 0, 0); double best = 1e99; int a = any ? 0 : Math.Max(0, turns - 1), b = turns + 1;
            // the braking at the end counts too: the cheapest burn now can arrive far too fast
            for (int n = a; n <= b; n++) for (int k = 0; k < (n == 0 ? 1 : 2); k++) {
                if (Shot(bend, r, v, aim, t2 - now, n, k == 1, out x, out y) && (x - v).Mag + (y - Q).Mag < best && (n == 0 && t2 - now < .5 *
                Orbits.Period(mu, r, x) || Orbits.Low(mu, r, x) > Lowest - 2000)) { best = (x - v).Mag + (y - Q).Mag; d = x - v; bn = n; bb = k == 1;
                }
                }
            if (flat && best < 1e98) { x = v + d; if (Exactly(r, h, aim, t2 - now, bn, bb, ref x, ref y)) d = x - v; }
            return best < 1e98;
        }
        public Order Go(double now, V3 r, V3 v, V3 R, V3 W, double error, double dt)                                       // error: angle between the nose and the last aim, radians
        {
            var o = new Order(); V3 p = r - R, q = v - W, h = V3.Cross(r, v).Unit, H = V3.Cross(R, W).Unit; planeAngle = h.Angle(H); double dist = p.Mag;
            switch (way)
            {
                case Way.Start: if (dist < 1800 && q.Mag < 12) { way = Way.There; return o; } if (dist < 6000 && q.Mag < 30) { ComeFrom(p, R, W); way = Way.Brake; return o; } way = planeAngle > .004 ? Way.Plane : Way.Plan; planeAt = -1; return o;
                case Way.Plane:
                    {   // where the two orbits cross, turn the speed into the other ship's plane
                        V3 cross = V3.Cross(H, h).Unit; if (planeAt < 0) { V3 a = r, b = v;
                            double T = Orbits.Period(mu, r, v), st = T / 400, was = V3.Dot(r, H), rate = 0; double t = 130;
                            Drift.Ahead(mu, bulge, ref a, ref b, t); was = V3.Dot(a, H); for (; t < T * 1.2; t += st) {
                            Drift.Ahead(mu, bulge, ref a, ref b, st); double k = V3.Dot(a, H); if (k * was <= 0) { rate = k / (k - was); break; }
                            was = k; } planeAt = now + t + st * (1 - rate); }
                        V3 s = r, u = v; Drift.Ahead(mu, bulge, ref s, ref u, Math.Max(0, planeAt - now));
                        V3 flat = u.Off(H), d = (now < planeAt - 5 ? flat.Unit * Math.Sqrt(Math.Max(0, V3.Dot(u, u) - Sq(V3.Dot(u, s.Unit)))) +
                            new V3(0, 0, 0) : v.Off(H).Unit * v.Off(r.Unit).Mag) - (now < planeAt - 5 ? u : v); d = Level(now < planeAt - 5 ? s : r,
                            now < planeAt - 5 ? u : v, H);
                        need = d.Mag; double lead = d.Mag / main / 2; if (Fire(o, now, planeAt - lead, d, error, 2)) return o; if (now > planeAt - lead && d.Mag < .1 || planeAngle < .0003) { way = Way.Plan; o = new Order(); } if (now > planeAt + 120) { planeAt = -1; if (planeAngle < .004) way = Way.Plan; } return o;
                    }
                case Way.Plan: if (Ready(now, r, v, R, W)) Decide(); return o;
                case Way.Wait:
                case Way.Burn:
                    {
                        V3 d; if (now < t1 - dv1 / main / 2 - 5) { V3 s = r, u = v, P = R, Q = W; Drift.Ahead(mu, bulge, ref s, ref u, t1 - now);
                            Drift.Ahead(mu, bulge, ref P, ref Q, t1 - now); double keep = t2; if (!ToGo(t1, s, u, P, Q, false, out d)) {
                                way = Way.Plan; return o; } } else if (!ToGo(now, r, v, R, W, false, out d) || d.Mag > dv1 * 1.3 + 15) { way = Way.Plan;
                            return o; }
                        if (Fire(o, now, t1 - dv1 / main / 2, d, error, 1.5)) { if (o.push > 0 || o.slide.Mag > 0) { way = Way.Burn; fired = true; } return o; }
                        if (fired || now > t1 && d.Mag < .1) { way = Way.Coast; next = now + .5 * (t2 - now); o = new Order(); } return o;
                    }
                case Way.Coast:
                    {
                        double brake = t2 - Lead(Math.Max(q.Mag, Arrival(now, r, v, R, W))); if (now > t2 + 60 && dist > 6000 || now > brake && missed > 12000) { way = Way.Start; why = "Off course, planning again"; return o; } if (now > brake) { way = Way.Brake; dist0 = 1e99; return o; } if (next > brake - 60) next = 1e99; if (now > next) { way = Way.Fix; return o; }
                        o.warpTo = Math.Min(next, brake - 5); return o;
                    }
                case Way.Fix:
                    {
                        V3 d; if (!ToGo(now, r, v, R, W, true, out d)) { next = now + 60; way = Way.Coast; return o; } if (d.Mag > 60) { way = Way.Plan; why = "Off course, planning again"; return o; }
                        if (d.Mag < .04) { next = now + .5 * (t2 - now); if (t2 - now < 400) next = 1e99; way = Way.Coast; return o; } if (now > t2 - Lead(q.Mag)) { way = now > t2 + 60 && dist > 6000 ? Way.Start : Way.Brake; dist0 = 1e99; return o; } if (d.Mag > 4) { Fire(o, now, now - 1, d, error, 1.5); if (o.push == 0 && o.slide.Mag == 0) o.aim = d.Unit; return o; } o.slide = (d * .5).Max(small); return o;
                    }
                case Way.Brake:
                    {   if (dist0 > 1e98) dist0 = dist; if (dist > 15000 && dist > dist0 + 3000) { way = Way.Start; dist0 = 1e99; why = "Too far off, planning again"; return o; } dist0 = Math.Min(dist0, dist);      // time warp or a poor burn carried it past   // stop beside the other ship: always slow enough to stop in the distance left
                        double fast = Arrival(now, r, v, R, W);
                        if (missed < 1500 && t2 - now > fast / (.7 * main) + 200 / Math.Max(fast, 5) + 10)
                        {   // still on course: turn round and let the orbits bring the two together. Most of the speed now is only the curve of the paths and goes by itself
                            o.point = fast > 4; o.aim = -last.Unit; left = last; return o;
                        }
                        V3 s = r - Spot(R, W), g = -s.Unit; if (V3.Dot(-p, g) > 0 && V3.Dot(-p, g) < s.Mag && p.Off(g).Mag < Math.Max(250, Clear)) s = p.Unit * (dist - Trail);      // never fly past the other ship to reach the far side
                        double d = s.Mag; if (dist < 1800 && q.Mag < 4 && dist > Clear + 12 * q.Mag) { way = Way.There; return o; } double most = Math.Sqrt(2 * .35 * main * Math.Max(0, d - 200)) + 4; V3 toward = -s.Unit; double close = V3.Dot(q, toward);
                        V3 want = toward * Math.Min(most, Math.Max(close, Math.Min(12, 3 + d / 400))); V3 e = want - q; V3 slip = q.Off(toward); left = e; o.point = true; o.aim = q.Mag > 8 ? -q.Unit : e.Unit;
                        if (close > most || slip.Mag > .25 * Math.Max(close, 4) || close < 0) { o.aim = e.Unit; if (e.Mag > 4) { if (error < .06) o.push = Math.Min(main, e.Mag / 1.2); } else o.slide = (e * .5).Max(small); } else if (slip.Mag > .2 && d < 20000) o.slide = (-slip * .3).Max(small); return o;
                    }
            }
            return o;
        }
        static double Sq(double a) { return a * a; }
        static V3 Level(V3 r, V3 v, V3 H) { V3 up = r.Unit; double rise = V3.Dot(v, up); V3 flat = v - up * rise, along = V3.Cross(H, up).Unit; return along * flat.Mag - flat; }
        // speed between the two ships at the end of the coast: the braking must be planned for that, not for the speed now
        double Arrival(double now, V3 r, V3 v, V3 R, V3 W) { missed = 0; if (t2 <= now) return 0; Drift.Ahead(mu, bulge, ref r, ref v, t2 - now);
            Drift.Ahead(mu, bulge, ref R, ref W, t2 - now); missed = (r - Spot(R, W)).Mag; last = v - W; return last.Mag; }
        V3 last;            // speed against the other ship at that moment
        double missed;      // m from the aim point at the end of the coast, if nothing more is done
        double dist0 = 1e99; double Lead(double q) { return 100 + q / (.35 * main) ; }
        // point, wait for the moment, burn; returns false when done
        bool Fire(Order o, double now, double at, V3 d, double error, double soft)
        {
            left = d; if (d.Mag < .06) return false; bool fine = d.Mag <= 4 && (error > .05 || d.Mag < .4); o.point = !fine || now < at; o.aim = d.Unit; if (now < at && !fine) o.burn = at; if (now < at - 110) { o.warpTo = at - 105; return true; } if (now < at) { if (now < at - 50 && error < .04) o.warpTo = at - 45; return true; }      // already pointing the right way: skip the rest of the wait too
            if (now > at && fine) { o.point = false; o.slide = (d * .5).Max(small); return true; }
            if (error < .05) o.push = Math.Min(main, d.Mag / soft); return true;
        }
        public string Title { get { switch (way) { case Way.Plane: return "Matching the other ship's orbit plane"; case Way.Wait: return "Waiting for the right moment to burn"; case Way.Burn: return "Burning towards the other ship"; case Way.Coast: return "Coasting to the other ship"; case Way.Fix: return "Correcting the course"; case Way.Brake: return "Slowing down beside it"; case Way.There: return "Next to the other ship"; case Way.Cannot: return "Can't get there"; default: return "Planning"; } } }
    }
}
