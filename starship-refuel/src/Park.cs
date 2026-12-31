// Parking beside another ship without docking: plain maths, no KSP, shared by the game (Parking.cs) and the test flights (ParkSim.cs).
// The only places where a ship stays put beside another without thrust are on the other ship's own orbit, a little ahead or behind.
// So it flies there, round the other ship and never through it, turns its doors to it, and then trims its speed until both orbits take equally long.
using System;
namespace StarshipRefuel
{
    public enum ParkLeg { Fly, Trim, Done }
    public class Park
    {
        public ParkLeg leg = ParkLeg.Fly;
        public double mu, reach, accel = .1;                // the planet's pull; both ships' reach from their centres added up, m; weakest push, m/s2
        public int side;                                    // 1 ahead of the other ship, -1 behind it; chosen from where this ship starts
        public V3 face, up;                                 // which way the doors and the nose should point
        public double left, error, trimmed;                 // m to the spot; m/s along the orbit still to correct, smoothed; s spent trimming
        double steady, bias; V3 mean;

        public double Distance { get { return Math.Max(150, reach + 20); } }

        // m in an hour, more than 0: away from the other ship. A difference in speed moves a ship three times as far along the orbit, the other way.
        public double Drift { get { return 3 * 3600 * (bias + side * error); } }

        // This ship r, v and the other R, W, measured from the planet. doorsOff: how far the doors and nose are off, radians;
        // spin: this ship's turning. Returns the push wanted, m/s2.
        public V3 Go(V3 r, V3 v, V3 R, V3 W, double doorsOff, V3 spin, double dt)
        {
            if (side == 0) side = V3.Dot(r - R, W) >= 0 ? 1 : -1;
            V3 P = R, Q = W;
            Orbits.Coast(mu, ref P, ref Q, side * Distance / W.Mag);            // where the other ship will be, or was: a place on its own orbit
            V3 toHub = (R - r).Unit, nose = up.Off(toHub);
            face = toHub;
            if (nose.Mag > .05) up = nose.Unit; else up = V3.Cross(R, W).Off(toHub).Unit;
            left = (P - r).Mag;
            V3 pull = Pull(P) - Pull(r);
            if (leg == ParkLeg.Trim) return Trim(r, v, R, W, Q, dt);
            return Fly(r, v, R, W, P, Q, doorsOff, spin, dt) + pull;
        }

        V3 Fly(V3 r, V3 v, V3 R, V3 W, V3 P, V3 Q, double doorsOff, V3 spin, double dt)
        {
            V3 turn = V3.Cross(R, W) * (1 / V3.Dot(R, R));                      // the pair goes round the planet together
            V3 still = left < 10 ? Q : W + V3.Cross(turn, r - R), want = still + Way(r, R, P);
            bool there = left < 1.5 && (v - still).Mag < .03 && doorsOff < .035 && (spin - turn).Mag < .003;
            steady = there ? steady + dt : 0;
            if (steady > 3) { leg = ParkLeg.Trim; trimmed = steady = 0; mean = new V3(0, 0, 0); }
            return (want - v) * .5;
        }

        // Speed towards the spot, round the other ship
        V3 Way(V3 r, V3 R, V3 P)
        {
            V3 c = r - R, to = P - R, a = c.Unit;
            double d = c.Mag, safe = reach + 10, ang = a.Angle(to.Unit);
            double see = d > safe ? Math.Acos(Math.Min(1, safe / d)) : 0, step = Math.Min(ang, Math.Max(.25, see));
            V3 axis = V3.Cross(a, to.Unit);
            if (axis.Mag < 1e-6) axis = V3.Cross(a, new V3(0, 0, 1));
            if (axis.Mag < 1e-6) axis = V3.Cross(a, new V3(1, 0, 0));
            double far = ang <= step + 1e-9 ? to.Mag : Math.Max(safe + 6, Math.Min(d, to.Mag));
            V3 goal = R + a.Turn(axis, step) * far - r, speed = Slow(goal);
            double inward = -V3.Dot(speed, a);
            if (d < safe + 6 && inward > 0) speed = speed + a * inward;
            return d < safe ? speed + a * .5 : speed;
        }

        // A speed the thrusters can still stop from
        V3 Slow(V3 to)
        {
            double s = to.Mag, top = Math.Min(8, .8 + .02 * s);
            return to.Unit * Math.Min(top, Math.Min(.2 * s, Math.Sqrt(.7 * accel * s)));
        }

        // Two orbits take equally long when speed and height add up to the same energy. Aim a hair to the side that drifts away from the other ship:
        // slower ahead of it, faster behind it. Three hours at 1 mm/s too much is about 30 m.
        V3 Trim(V3 r, V3 v, V3 R, V3 W, V3 Q, double dt)
        {
            trimmed += dt;
            double allow = Math.Min(.002, .0003 + .00002 * trimmed), energy = V3.Dot(W, W) / 2 - mu / R.Mag;
            double speed = Math.Sqrt(2 * (energy + mu / r.Mag)) - side * 2.5 * allow;
            V3 e = Q.Unit * speed - v;
            bias = 2.5 * allow;
            mean = mean + (e - mean) * Math.Min(1, dt * 1.5);
            error = V3.Dot(mean, Q.Unit);
            steady = Math.Abs(error) < allow && mean.Mag < 5 * allow ? steady + dt : 0;
            if (steady > 4 || trimmed > 240) leg = ParkLeg.Done;
            if (left > 8) { leg = ParkLeg.Fly; steady = 0; }
            return e * .4;
        }
        V3 Pull(V3 r) { return r * (-mu / Math.Pow(r.Mag, 3)); }
        public string Title { get { return leg == ParkLeg.Fly ? "Flying to the parking spot" : leg == ParkLeg.Trim ? "Matching orbits" : "Parked"; } }
    }
}
