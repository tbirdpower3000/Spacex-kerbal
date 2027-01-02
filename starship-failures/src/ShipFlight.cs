// Starship's whole way home from orbit with something broken: brakes, steers down, flips, and is caught by the arms or
// lands. Flown by the autopilot's own guidance files, unchanged.
using System;
using System.Collections.Generic;
using StarshipAutopilot;

public class Fallen
{
    public double at, // s
        off; // where it came down, m from the middle between the arms
    public bool struck; // on the way it touched the tower or its arms
    public StarshipAutopilot.Step step;
}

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
    public double took; // the whole flight, s
    public List<Fallen> falls; // set it to get, twice a second, where it would come down if all engines quit there and then
    public bool struck; // it touched the tower or its arms
    public double calm = -1, // the time warp ended this long before the engines started, s
        aim; // and it pointed this far from the burn when they did, degrees
    double warped = -1;
    V3 place; // between the arms, where the middle of its mass hangs when caught

    public ShipFlight(bool earth, double cargo, double fuel, Fault fault, double beside = 0)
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
        place = goal;
        floor = goal.Mag - w.radius;
        s.r = Home.Turn(up, n, 1) * (w.radius + (earth ? 200e3 : 100e3));
        s.v = V3.Cross(n, s.r).Unit * Math.Sqrt(w.mu / s.r.Mag) - V3.Cross(w.spin, s.r);
        s.nose = s.v.Unit;
        s.belly = (-s.r.Unit).Off(s.nose).Unit;
        guide = new ShipGuide(w, s.r) { ret = new Home(w) { check = beside > 0 } };
        guide.ret.Start();
    }

    public double told = 1e99; // from this moment, s, the guidance knows how flat the planet really is

    public int ups; // times it went back up to orbit, and what that took, t
    public double upCost,
        far; // at the end, m from the tower
    bool rising;

    /// Starts instead so many radians further round its orbit, and the planet is as flat as `shape` says.
    public void Flatten(World shape, double on)
    {
        s.shape = shape;
        V3 turn = V3.Cross(w.spin, s.r),
            vi = s.v + turn,
            n = V3.Cross(s.r, vi).Unit;
        s.r = Home.Turn(s.r, n, on);
        s.v = Home.Turn(vi, n, on) - V3.Cross(w.spin, s.r);
        s.nose = s.v.Unit;
        s.belly = (-s.r.Unit).Off(s.nose).Unit;
    }

    /// Starts instead on its way down, on an orbit from `high` down to `low` (m), passing height `here` so many degrees
    /// before the tower, in a plane turned by `tilt` degrees to the side. The autopilot is switched on right there.
    public void StartFalling(double low, double high, double here, double before, double tilt)
    {
        V3 up = goal.Unit,
            n = Home.Turn(V3.Cross(up, new V3(0, 1, 0)).Unit, V3.Cross(V3.Cross(up, new V3(0, 1, 0)), up).Unit, tilt / 57.3);
        double a = w.radius + (low + high) / 2,
            e = (high - low) / 2 / a,
            p = a * (1 - e * e),
            r = w.radius + here,
            speed = Math.Sqrt(w.mu * (2 / r - 1 / a)),
            across = Math.Sqrt(w.mu * p) / r;
        s.r = Home.Turn(up, n, -before / 57.3) * r;
        s.v = V3.Cross(n, s.r).Unit * across - s.r.Unit * Math.Sqrt(Math.Max(0, speed * speed - across * across)) - V3.Cross(w.spin, s.r);
        s.nose = s.v.Unit;
        s.belly = (-s.r.Unit).Off(s.nose).Unit;
        guide.ret.StartDown();
    }

    void CountUps()
    {
        bool up = guide.ret.way == Way.Up || guide.ret.way == Way.Fix;
        if (up != rising)
        {
            ups += up ? 1 : 0;
            upCost += up ? s.prop : -s.prop;
        }
        rising = up;
    }

    /// Fuel from this orbit: the least Fly home sets off with, and what it takes to be caught.
    public double Needs(bool caught, bool beside)
    {
        guide.arms = caught;
        guide.safe = beside;
        double h = s.Height;
        Flight now = s.Told(h, 0);
        return caught ? guide.Reserve(now, h, h) : guide.Least(now, h, h);
    }

    public void Fly()
    {
        while (t < 400000 && end == "")
        {
            if (t >= told)
                w.flat = s.shape.flat;
            guide.ret.goal = goal;
            guide.ret.arms = arms;
            guide.ret.away = away;
            ShipOrder o = guide.Go(s.Told(s.Height - floor - 18, t));
            if (guide.ret == null || guide.ret.way == Way.None)
            {
                end = "no way home" + (guide.ret == null ? "" : ": " + guide.ret.why);
                break;
            }
            GroundInstead();
            CountUps();
            if (!arms)
                struck |= Hits(s);
            if (falls != null && s.Height < 15000 && t >= nextFall)
                falls.Add(IfQuit(o));
            s.fault.Watch(o.step, s.Height - floor);
            if (calm < 0 && warped >= 0 && o.step == StarshipAutopilot.Step.Brake && o.throttle > 0)
            {
                calm = t - warped;
                aim = Math.Acos(Math.Min(1, V3.Dot(s.nose, o.nose))) * 57.3;
            }
            Tell(o);
            if (o.step == StarshipAutopilot.Step.Ready && o.wait > 46 && V3.Dot(s.nose, o.nose) > .97)
            {
                Wait(Math.Min(20, o.wait - 45)); // time warp, as in the game: until 45 s before the engines start
                warped = t;
                continue;
            }
            if (Ended())
                break;
            double dt = s.Height < w.top ? .02
                : o.step == StarshipAutopilot.Step.Brake || o.step == StarshipAutopilot.Step.Ready ? .05
                : .1;
            s.Step(o, dt);
            t += dt;
            took = t;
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

    double nextFall;

    bool Hits(ShipBody b)
    {
        return Solid.Hit(b.r, b.nose, -18, 34, place + place.Unit * 24, away);
    }

    /// All engines quit here. It falls on as it lies, with its flaps working, until it is down.
    Fallen IfQuit(ShipOrder o)
    {
        nextFall = t + .5;
        ShipBody b = s.Copy();
        b.fault.sl = b.fault.vac = 7;
        b.fault.on = true;
        var f = new Fallen { at = t, step = o.step };
        while (b.Height > Worlds.Ground(earth) + 6)
        {
            b.Step(o, .02);
            f.struck |= Hits(b);
        }
        f.off = (b.r - place).Off(place.Unit).Mag;
        return f;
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
            V3 a = s.Weight(p),
                p2 = p + vi * d + a * (.5 * d * d);
            vi = vi + (a + s.Weight(p2)) * (.5 * d);
            p = p2;
        }
        s.r = Home.Turn(p, k, -w.spin.Mag * T);
        vi = Home.Turn(vi, k, -w.spin.Mag * T);
        s.v = vi - V3.Cross(w.spin, s.r);
        s.nose = Home.Turn(s.nose, k, -w.spin.Mag * T).Unit; // it keeps its direction in space
        s.belly = Home.Turn(s.belly, k, -w.spin.Mag * T).Unit;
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
        off = (s.r - goal).Off(goal.Unit).Mag;
        far = (s.r - place).Off(place.Unit).Mag;
        lean = Math.Acos(Math.Min(1, V3.Dot(s.nose, up))) * 57.3;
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
