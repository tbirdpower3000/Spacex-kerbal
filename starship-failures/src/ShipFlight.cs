// Starship's whole way home from orbit with something broken: brakes, steers down, flips, and is caught by the arms or
// lands. Flown by the autopilot's own guidance files, unchanged.
using System;
using StarshipAutopilot;

public class ShipFlight
{
    public readonly ShipBody s;
    public string end = ""; // how it ended
    public bool good; // caught, or down gently
    public double speed, lean, off; // at the end: m/s, degrees, m from the spot
    public double flipAt; // m
    readonly World w;
    readonly bool earth;
    readonly ShipGuide guide;
    V3 goal,
        away;
    bool arms = true;
    double floor, // height of the landing place, m
        t,
        shut,
        near = 1e9; // closest the hull came to the tower, m
    StarshipAutopilot.Step last = StarshipAutopilot.Step.Pad;
    public bool trace;

    public ShipFlight(bool earth, double cargo, double fuel, Fault fault)
    {
        this.earth = earth;
        s = new ShipBody(earth, cargo, fuel) { fault = fault.Copy() };
        w = s.w;
        double la = Worlds.Latitude(earth);
        V3 up = new V3(Math.Cos(la), 0, Math.Sin(la)),
            east = new V3(0, 1, 0),
            n = V3.Cross(up, east).Unit;
        goal = up * (w.radius + Worlds.Ground(earth) + 60.9);
        away = -new V3(0, 0, 1).Off(up).Unit;
        floor = goal.Mag - w.radius;
        s.r = Home.Turn(up, n, 1) * (w.radius + (earth ? 200e3 : 100e3));
        s.v = V3.Cross(n, s.r).Unit * Math.Sqrt(w.mu / s.r.Mag) - V3.Cross(w.spin, s.r);
        s.nose = s.v.Unit;
        s.belly = (-s.r.Unit).Off(s.nose).Unit;
        guide = new ShipGuide(w, s.r) { ret = new Home(w) };
        guide.ret.Start();
    }

    public void Fly()
    {
        while (t < 400000 && end == "")
        {
            guide.ret.goal = goal;
            guide.ret.arms = arms;
            guide.ret.away = away;
            ShipOrder o = guide.Go(s.Told(s.Height - floor - 18, t));
            if (guide.ret == null || guide.ret.way == Way.None)
            {
                end = "no way home";
                break;
            }
            GroundInstead();
            s.fault.Watch(o.step, s.Height - floor);
            Tell(o);
            if (o.step == StarshipAutopilot.Step.Ready && o.wait > 130)
            {
                Wait(Math.Min(20, o.wait - 120));
                continue;
            }
            if (Ended())
                break;
            double dt = s.Height < w.top ? .02
                : o.step == StarshipAutopilot.Step.Brake || o.step == StarshipAutopilot.Step.Ready ? .05
                : .1;
            s.Step(o, dt);
            t += dt;
        }
        Score();
    }

    /// The autopilot says the fuel won't reach the tower, or the arms didn't take it: it lands on the ground where it says.
    void GroundInstead()
    {
        if (!guide.ret.lost || !arms)
            return;
        arms = false;
        goal = guide.ret.falls.Unit * (w.radius + Worlds.Ground(earth));
        floor = goal.Mag - w.radius;
    }

    void Tell(ShipOrder o)
    {
        if (o.step != last && o.step == StarshipAutopilot.Step.Flip)
            flipAt = s.Height - floor;
        if (trace && (o.step != last || s.Height < w.top && t % 10 < .02 || o.step >= StarshipAutopilot.Step.Flip && t % 1 < .02))
            Console.WriteLine(
                "{0,8:F0} {1,-6} up {2,7:F0} m {3,5:F0} m/s off aim {4,4:F0} deg, throttle {5:F2} x{6}, "
                    + "flaps {7:F0} {8:F0} {9:F0} {10:F0}, miss {11:F0} m, fuel {12:F0}{13}",
                t, o.step, s.Height - floor, s.v.Mag, Math.Acos(Math.Min(1, V3.Dot(s.nose, o.nose))) * 57.3, s.thr, o.engines,
                s.fold[0], s.fold[1], s.fold[2], s.fold[3], guide.ret.miss, s.prop, s.fault.on ? " BROKEN" : ""
            );
        last = o.step;
    }

    /// Round the orbit without steering, gravity only.
    void Wait(double T)
    {
        V3 k = w.spin.Unit,
            p = s.r,
            vi = s.v + V3.Cross(w.spin, s.r);
        double d = T / 40;
        for (int i = 0; i < 40; i++)
        {
            V3 a = p * (-w.mu / Math.Pow(p.Mag, 3)),
                p2 = p + vi * d + a * (.5 * d * d);
            vi = vi + (a + p2 * (-w.mu / Math.Pow(p2.Mag, 3))) * (.5 * d);
            p = p2;
        }
        s.r = Home.Turn(p, k, -w.spin.Mag * T);
        vi = Home.Turn(vi, k, -w.spin.Mag * T);
        s.v = vi - V3.Cross(w.spin, s.r);
        s.nose = -vi.Unit;
        s.belly = (-s.r.Unit).Off(s.nose).Unit;
        t += T;
    }

    bool Ended()
    {
        double low = s.Height - floor - 20 * V3.Dot(s.nose, s.r.Unit);
        if (arms && s.Height < floor + 400)
            return InArms(low);
        if (low > 0)
            return false;
        end = "down";
        return true;
    }

    /// The tower: its arms take 5 s to close; the truss stands 21 m from the middle and reaches 91 m above the resting place.
    bool InArms(double low)
    {
        V3 up = s.r.Unit,
            pin = (s.r + s.nose * 24 - goal).Off(goal.Unit);
        double hi = low + 2,
            sink = -V3.Dot(s.v, up);
        for (int z = -18; z <= 34; z += 4)
        {
            V3 point = s.r + s.nose * z - goal;
            if (V3.Dot(point, goal.Unit) < 91)
                near = Math.Min(near, 21 - 4.5 + V3.Dot(point, away));
        }
        bool closing = hi < Math.Min(25, Math.Max(3, 5.5 * sink + 1)) && hi > -2 && pin.Mag < 3;
        shut = closing ? shut + .02 : Math.Max(0, shut - .02);
        bool still = s.v.Mag < 4 && V3.Dot(s.nose, up) > .988;
        if (shut > 5 && Math.Abs(hi) < 1.5 && pin.Mag < 2.2 && still)
            end = near > 2 ? "caught" : "hit the tower";
        else if (hi < -4)
            end = "fell past the arms";
        return end != "";
    }

    void Score()
    {
        V3 up = s.r.Unit;
        speed = s.v.Mag;
        lean = Math.Acos(Math.Min(1, V3.Dot(s.nose, up))) * 57.3;
        off = (s.r - goal).Off(goal.Unit).Mag;
        if (end == "down")
        {
            good = V3.Dot(s.v, up) > -5 && s.v.Off(up).Mag < 2.5 && lean < 8 && s.prop > 0;
            end = good ? "landed on the ground" : "crashed";
        }
        else
            good = end == "caught";
        if (end == "")
            end = "never came down";
    }
}
