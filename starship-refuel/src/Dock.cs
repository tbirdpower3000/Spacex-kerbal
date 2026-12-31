// Docking guidance: plain maths, no KSP, shared by the game (Docking.cs) and the test flights (DockSim.cs).
// The way real ships do it: stop at a safe distance, line up, come in along a straight corridor, stop once more close in, then a slow push.
// Everything is in one set of axes that doesn't turn. Metres, seconds, radians.
using System;
namespace StarshipRefuel
{
    public struct V3
    {
        public double x, y, z; public V3(double a, double b, double c) { x = a; y = b; z = c; }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.x + b.x, a.y + b.y, a.z + b.z); } public static V3 operator -(V3 a, V3 b) { return new V3(a.x - b.x, a.y - b.y, a.z - b.z); } public static V3 operator -(V3 a) { return new V3(-a.x, -a.y, -a.z); }
        public static V3 operator *(V3 a, double k) { return new V3(a.x * k, a.y * k, a.z * k); }
        public static double Dot(V3 a, V3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; } public static V3 Cross(V3 a, V3 b) { return new V3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public double Mag { get { return Math.Sqrt(Dot(this, this)); } } public V3 Unit { get { double m = Mag; return m > 1e-12 ? this * (1 / m) : new V3(0, 0, 0); } } public V3 Off(V3 n) { return this - n * Dot(this, n); }
        public V3 Max(double m) { double k = Mag; return k > m ? this * (m / k) : this; }
        public V3 Turn(V3 axis, double a) { V3 k = axis.Unit; return this * Math.Cos(a) + Cross(k, this) * Math.Sin(a) + k * (Dot(k, this) * (1 - Math.Cos(a))); }
        public double Angle(V3 b) { return Math.Atan2(Cross(this, b).Mag, Dot(this, b)); }
    }
    public class Port { public V3 pos, vel, face, up, centre, spin; public double size; }      // port place and speed, which way it faces, which way the nose is; the ship's centre, spin and size (radius)
    public enum Leg { Clear, Around, LineUp, Approach, Close, Push, BackOff }
    public class Dock
    {
        public Leg leg = Leg.Clear; public double accel = .1;                                   // weakest push available, m/s2
        public V3 face, up, want; public double gap, aside, tilt, roll, closing; public int tries; public bool failed; public string why = "";
        public const double Hold = 4, Contact = .3; double steady, waited; public double Gate, Safe;
        static double Deg(double r) { return r * 57.29578; }
        // Returns the push wanted, m/s2. face and up say how to turn the ship so that the two ports meet.
        public V3 Go(Port me, Port it, double dt)
        {
            V3 n = it.face, r = me.pos - it.pos, vr = me.vel - it.vel, c = me.centre - it.centre; face = -n; up = it.up;
            gap = V3.Dot(r, n); V3 off = r.Off(n); aside = off.Mag; tilt = Deg(me.face.Angle(face)); roll = Deg(me.up.Off(n).Angle(up)); closing = -V3.Dot(vr, n);
            Safe = me.size + it.size + 8; V3 arm = me.centre - me.pos; double d = c.Mag;          // centre to centre, no part of either ship can touch outside this
            // the start of the corridor: the port straight out, far enough for the centres to be past the safe distance
            V3 armWant = Turned(arm, me); Gate = Safe + 6; V3 atGate = it.pos + n * Gate; for (int i = 0; i < 4; i++) { double s = (atGate + armWant - it.centre).Mag; if (s < Safe + 4) { Gate += Safe + 5 - s; atGate = it.pos + n * Gate; } }
            bool aligned = tilt < 1.5 && roll < 2, still = it.spin.Mag < .006, inside = aside < Math.Max(.25, .06 * gap) && gap > -.2; V3 goal, along = new V3(0, 0, 0); double top;
            switch (leg)
            {
                case Leg.Clear:                                                                  // too near and not lined up: straight away from the other ship
                    if (d > Safe) { leg = Leg.Around; break; }
                    if (inside && tilt < 6 && roll < 6) { leg = gap > Hold + 1 ? Leg.Approach : Leg.BackOff; break; }
                    want = V3.Dot(vr, c.Unit) > 1.5 ? vr.Off(c.Unit) * 0 + c.Unit * 1.5 : c.Unit * 1.2; return Chase(want, vr, .5);
                case Leg.Around:
                    {
                        V3 to = atGate + armWant - it.centre, a = c.Unit, b = to.Unit; double ang = a.Angle(b); if (ang < .12 && (c - to).Mag < 12) { leg = Leg.LineUp; steady = 0; break; }
                        V3 axis = V3.Cross(a, b); if (axis.Mag < 1e-6) axis = V3.Cross(a, it.up); if (axis.Mag < 1e-6) axis = V3.Cross(a, new V3(1, 0, 0));
                        // aim round the safe sphere, never through it; far away that is almost a straight line
                        double see = d > Safe ? Math.Acos(Math.Min(1, Safe / d)) : 0, step = Math.Min(ang, Math.Max(.25, see)), rad = ang <= step + 1e-9 ? to.Mag : Math.Max(Safe + 6, Math.Min(d, to.Mag) ); V3 aim = it.centre + a.Turn(axis, step) * rad;
                        goal = aim - me.centre; top = Math.Min(8, Math.Max(1.2, goal.Mag * .02 + .8)); V3 v = Speed(goal, top); 
                        if (d < Safe + 6) { double inward = -V3.Dot(v, a); if (inward > 0) v = v + a * inward; if (d < Safe) v = v + a * .5; } want = v; return Chase(v, me_cv(me, it), .5);
                    }
                case Leg.LineUp:
                    steady = aligned && inside && still && vr.Mag < .25 ? steady + dt : 0; why = !still ? "Waiting for the other ship to stop turning" : "";
                    if (steady > 3) { leg = Leg.Approach; steady = 0; break; }
                    want = Speed(atGate - me.pos, 1.0); return Chase(want, vr, .5);
                case Leg.Approach:                                                               // down the corridor, slower as it gets nearer
                    if (gap < Hold + .3) { leg = Leg.Close; steady = waited = 0; break; }
                    if (!inside && aside > .1 * gap + .4 || tilt > 8 || roll > 8) { leg = gap < 15 ? Leg.BackOff : Leg.LineUp; break; }
                    along = n * -Math.Min(1.5, Math.Min(.12 + .035 * (gap - Hold), Math.Sqrt(.6 * accel * Math.Max(0, gap - Hold) + .01))); if (!inside || !aligned) along = along * .15; want = along + Speed(-off, .4); return Chase(want, vr, .8);
                case Leg.Close:                                                                  // the last stop: everything must be right before touching
                    waited += dt; steady = aside < .08 && tilt < .8 && roll < 1.2 && vr.Mag < .05 && still ? steady + dt : 0; if (steady > 2) { leg = Leg.Push; waited = 0; break; }
                    want = Speed(n * (Hold - gap) - off, .2); return Chase(want, vr, .9);
                case Leg.Push:
                    waited += dt; if (aside > .22 || tilt > 3 || roll > 4 || waited > 75) { leg = Leg.BackOff; tries++; waited = 0; if (tries >= 4) { failed = true; why = "The ports wouldn't catch."; } break; }
                    want = n * -(gap > 1 ? .12 : .08) + Speed(-off, .08); return Chase(want, vr, 1);
                case Leg.BackOff:
                    if (gap > 9) { leg = Leg.LineUp; steady = 0; if (gap < Gate - 5) leg = Leg.Approach; break; }
                    want = n * .4 + Speed(-off, .1); return Chase(want, vr, .8);
            }
            return Chase(new V3(0, 0, 0), vr, .3);
        }
        V3 me_cv(Port me, Port it) { return me.vel + V3.Cross(me.spin, me.centre - me.pos) - (it.vel + V3.Cross(it.spin, it.centre - it.pos)); }
        // Speed that still lets the ship stop in time
        V3 Speed(V3 to, double top) { double s = to.Mag; return to.Unit * Math.Min(top, Math.Min(.2 * s, Math.Sqrt(.7 * accel * s))); }
        static V3 Chase(V3 v, V3 now, double k) { return (v - now) * k; }
        // where the ship's centre will be from its port once it has turned to the docking position
        V3 Turned(V3 arm, Port me) { V3 s = V3.Cross(me.up, me.face), s2 = V3.Cross(up, face); V3 u = me.up.Off(me.face).Unit; s = V3.Cross(u, me.face); return face * V3.Dot(arm, me.face) + up * V3.Dot(arm, u) + s2 * V3.Dot(arm, s); }
        public string Title { get { switch (leg) { case Leg.Clear: return "Backing away first"; case Leg.Around: return "Flying to the docking side"; case Leg.LineUp: return "Lining up"; case Leg.Approach: return "Coming in"; case Leg.Close: return "Last check"; case Leg.Push: return "Docking"; default: return "Backing off to try again"; } } }

        // ---- turning. Same rule as the Starship autopilot's: a turn rate that can still be stopped in time. Returns -1..1 for each axis.
        public static V3 Steer(V3 err, V3 rate, V3 inertia, V3 torque) { return new V3(One(err.x, rate.x, inertia.x, torque.x), One(err.y, rate.y, inertia.y, torque.y), One(err.z, rate.z, inertia.z, torque.z)); }
        static double One(double e, double w, double I, double T) { if (T <= 1e-6 || I <= 1e-6) return 0; double a = T / I, s = Math.Abs(e), k = Math.Min(1.0, Math.Sqrt(a) * 2.2 + .1), want = Math.Sign(e) * Math.Min(k * s, Math.Min(.05, Math.Sqrt(a * s))); return Math.Max(-1, Math.Min(1, (want - w) * 2.5 * k * I / T)); }
        // the turn (axis times angle) that brings the port's facing and up onto the wanted ones
        public static V3 Error(V3 f, V3 u, V3 wf, V3 wu)
        {
            V3 c = V3.Cross(f, wf); double s = c.Mag, k = V3.Dot(f, wf); V3 e = s > 1e-6 ? c * (Math.Atan2(s, k) / s) : k < 0 ? u * Math.PI : new V3(0, 0, 0);
            if (k > .5) { V3 a = u.Off(f).Unit, b = wu.Off(f).Unit; e = e + f * Math.Atan2(V3.Dot(V3.Cross(a, b), f), V3.Dot(a, b)); } return e;
        }
        // ---- thrusters. Limiter in halves, so KSP never drops a small input; the stick then stays between 0.4 and 0.8
        public static double Limiter(double need) { double l = 1; while (l > .004 && need < .4 * l) l /= 2; return l; }
    }
}
