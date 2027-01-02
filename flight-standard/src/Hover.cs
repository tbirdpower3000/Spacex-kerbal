// The last 700 m into a tower's arms, and the way out when they don't close (FS-56 to FS-59). The ship turns as in KSP:
// the real steering law, and swivelling engines that answer late and shove the tail sideways. The arms and the tower
// are solid. Made after the first Starship V4 landing on the real Earth, 2026-12-31, which hovered and hit the arms.
using System;
using StarshipAutopilot;

/// One kind of ship, in tonnes, metres and kN.
public class Hull
{
    public double dry,
        arm, // from the middle of its mass down to the engines
        tail, // from the pins the arms hold down to the foot
        pins, // from the middle of its mass up to those pins
        engine, // push of one sea-level engine
        vacuum, // and of all the others together
        swivel, // degrees
        size,
        sets;

    public static Hull V3
    {
        get { return new Hull { dry = 100, arm = 17, tail = 42, pins = 21, engine = 2451.7, vacuum = 2556, swivel = 15, size = 1, sets = 2 }; }
    }

    public static Hull V4
    {
        get { return new Hull { dry = 130.6, arm = 25.4, tail = 59.9, pins = 31.8, engine = 2950, vacuum = 6000, swivel = 10, size = 1.34, sets = 3 }; }
    }

    public double Turning(double prop)
    {
        return size > 1 ? 53000 + 190 * Math.Min(prop, 269) : 20000 + 110 * prop;
    }
}

public class HoverFlight
{
    const double Late = 8, // how fast the swivelling follows the command, 1/s
        Foot = 46.9, // the foot's resting place above the sea, m
        Turned = 57.29578;
    public Hull hull = Hull.V4;
    public double fuel = 40, // t, when the last 700 m begin
        step = .02, // s. KSP makes it four times as long at four times the speed
        aside = 25; // m
    public bool stuck, // the arms never close
        check, // it comes in beside the tower first
        weak; // its engines push too little from the start
    public bool caught, // what came of it
        touched,
        left; // it gave up on the arms
    public double lean, // the most in the last part, degrees
        speed,
        drift,
        over, // fuel left
        rose, // the most it climbed again on the way into the arms, m
        lowest = 1e9;

    readonly World w = Worlds.Get(true);
    V3 up, along, toTower, rest, goal, r, v, nose, belly, turning, swing;
    double prop, throttle = .4, time, shut;
    ShipGuide g;

    public string Fly()
    {
        Start();
        for (; time < 400 && prop > 0; time += step)
        {
            ShipOrder o = g.Go(Told());
            Move(o);
            Touch();
            if (time > 30)
                lean = Math.Max(lean, Lean);
            Rising();
            if (left ? High < .3 : Held())
                break;
        }
        over = prop;
        speed = -V3.Dot(v, up);
        drift = v.Off(up).Mag;
        string end = caught ? "caught" : prop <= 0 ? "out of fuel" : left ? "on the ground" : "still hanging";
        return string.Format("{0} after {1:F0} s, {2:F0} t left, leaned {3:F1} degrees, {4:F1} m/s down, {5:F1} aside", end, time, over, lean, speed, drift);
    }

    void Rising()
    {
        if (left)
            return;
        lowest = Math.Min(lowest, High);
        rose = Math.Max(rose, High - lowest);
    }

    void Start()
    {
        up = new V3(Math.Cos(.4537), 0, Math.Sin(.4537));
        along = new V3(0, 1, 0);
        toTower = V3.Cross(up, along);
        rest = goal = up * (w.radius + Foot);
        prop = fuel;
        r = rest + up * (716 + hull.tail - hull.pins) + along * 5 + toTower * aside;
        v = up * -92;
        nose = (up + along * .02).Unit;
        belly = toTower;
        turning = swing = new V3(0, 0, 0);
        g = new ShipGuide(w, r) { landing = true, burning = true, home = true, arms = true };
        g.ret = new Home(w) { way = Way.Land, arms = true, narrow = true, check = check };
    }

    double Lean
    {
        get { return Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, up)))) * Turned; }
    }

    /// The point the height counts from: the pins on the arms, or the foot on the ground.
    V3 Hangs
    {
        get { return left ? r - nose * (hull.tail - hull.pins) - goal : r + nose * hull.pins - goal - up * hull.tail; }
    }

    double High
    {
        get { return V3.Dot(Hangs, up); }
    }

    Flight Told()
    {
        if (g.ret.lost && !left)
        {
            left = true;
            goal = g.ret.falls.Unit * w.radius;
        }
        g.ret.goal = goal;
        g.ret.away = toTower * -1;
        g.ret.arms = !left;
        double m = hull.dry + prop,
            three = 3 * hull.engine,
            i = hull.Turning(prop);
        return new Flight
        {
            r = r,
            v = v,
            nose = nose,
            belly = belly,
            mass = m,
            prop = prop,
            thrust = three,
            ve = 3250,
            ve3 = 3250,
            f3 = three,
            real = throttle * three * (weak ? .6 : 1),
            low3 = three,
            f6 = three + hull.vacuum,
            low6 = three + hull.vacuum,
            height = High,
            throttle = throttle,
            cda = 240 * hull.size,
            size = hull.size,
            sets = hull.sets,
            time = time,
            spinUp = (.8 * three * Math.Sin(hull.swivel / Turned) * hull.arm + 2000) / i,
            pivot = i / m / hull.arm,
            hang = hull.tail,
        };
    }

    void Move(ShipOrder o)
    {
        throttle = o.engines > 0 ? o.throttle : 0;
        double m = hull.dry + prop,
            i = hull.Turning(prop),
            round = m * 14, // about its long axis
            centre = 3 * hull.engine * throttle,
            push = centre + (o.engines == 6 ? hull.vacuum * throttle : 0),
            side = centre * Math.Sin(hull.swivel / Turned),
            most = side * hull.arm + 1500,
            roll = side + 900,
            q = .5 * 1.2 * v.Mag * v.Mag / 1000;
        V3 third = V3.Cross(belly, nose),
            wrong = Attitude.Error(nose, o.nose, belly, o.belly.Mag > .5 ? o.belly : belly);
        Tensor axes = new Tensor(belly, nose, third);
        V3 wanted = TensorSteering.Command(axes.Into(wrong), axes.Into(turning), MassTensor.Plain(new V3(i, round, i)), new V3(most, roll, most));
        swing = swing + (wanted - swing) * Math.Min(1, Late * step);
        turning = turning + (belly * (swing.x * most / i) + nose * (swing.y * roll / round) + third * (swing.z * most / i)) * step;
        V3 shove = V3.Cross(belly * swing.x + third * swing.z, nose) * -side; // turning the nose one way pushes the ship the other way
        V3 a = up * (-w.mu / r.Mag / r.Mag) + (nose * push + shove) / m - v.Unit * (q * 67 * hull.size / m);
        nose = Home.Turn(nose, turning.Unit, turning.Mag * step).Unit;
        belly = Home.Turn(belly, turning.Unit, turning.Mag * step).Off(nose).Unit;
        v = v + a * step;
        r = r + v * step;
        prop = Math.Max(0, prop - push / 3250 * step);
    }

    /// As in ShipCatch.cs: the arms close while it is between them, and take it when it hangs still enough.
    bool Held()
    {
        double down = -V3.Dot(v, up),
            off = Hangs.Off(up).Mag;
        bool between = High < Math.Min(25, Math.Max(3, 5.5 * down + 1)) && High > -3 && off < 3;
        shut = between && !stuck ? shut + step : 0;
        return caught = shut > 5 && Math.Abs(High) < 1.5 && off < 2.2 && v.Mag < 4 && Lean < 9;
    }

    /// Twelve places round the hull at three heights, and the rear flaps, against the arms and the tower.
    void Touch()
    {
        V3 third = V3.Cross(belly, nose),
            foot = r - nose * (hull.tail - hull.pins) - rest;
        for (int i = 0; i < 12; i++)
            for (int h = 0; h < 3; h++)
                Against(foot + nose * (6 * h) + (belly * Math.Cos(i * Math.PI / 6) + third * Math.Sin(i * Math.PI / 6)) * 4.6);
        for (int k = 0; k < 4; k++)
            Against(foot + nose * (k < 2 ? 4 : 12) + third * (k % 2 == 0 ? 8.5 : -8.5));
    }

    void Against(V3 p)
    {
        const double Open = 17 / Turned, // the arms swung out
            Long = 27,
            Thick = 1.6;
        double x = Math.Abs(V3.Dot(p, along)),
            y = V3.Dot(p, toTower),
            h = V3.Dot(p, up) - hull.tail; // above the arms
        if (x < 7 && y > 21 && h < 46)
            touched = true;
        if (h > 1 || h < -4)
            return;
        double reach = (18.4 - y) * Math.Cos(Open) + (x - 6.9) * Math.Sin(Open),
            across = (x - 6.9) * Math.Cos(Open) - (18.4 - y) * Math.Sin(Open);
        touched |= reach > 0 && reach < Long && Math.Abs(across) < Thick;
    }
}

static partial class Tests
{
    static void Hover()
    {
        foreach (bool longer in new[] { false, true })
            foreach (double step in new[] { .02, .08 })
                foreach (double fuel in new[] { 40.0, 220 })
                    foreach (double aside in new[] { -25.0, 25 })
                    {
                        string what = (longer ? "V4" : "V3") + ", steps of " + step + " s, " + fuel + " t, " + aside + " m aside: ";
                        var f = new HoverFlight { hull = longer ? Hull.V4 : Hull.V3, step = step, fuel = fuel, aside = aside };
                        string how = f.Fly();
                        Is("FS-56", what + "caught without touching the arms or the tower", f.caught && !f.touched, how);
                        Is("FS-56", what + "leans under 3 degrees over the arms", f.lean < 3, how);
                        var s = new HoverFlight { hull = f.hull, step = step, fuel = fuel, aside = aside, stuck = true };
                        how = s.Fly();
                        bool soft = s.speed < 2.5 && s.drift < 1 && s.over > 2;
                        Is("FS-57", what + "arms that don't close, it leaves them and lands on the ground", s.left && soft && !s.touched, how);
                    }
        NoClimbing();
        Is("FS-58", "a flap on an arm 150 m up is no landing", !ShipGuide.Down(true, 150, 3, .5), "");
        Is("FS-58", "nor at walking speed with the engines on", !ShipGuide.Down(true, 30, .2, .5), "");
        Is("FS-58", "touching the ground is", ShipGuide.Down(true, 1, 1.5, .5), "");
        Is("FS-58", "and so is standing still on a roof with the engines off", ShipGuide.Down(true, 30, .1, 0), "");
        Is("FS-58", "flying low is not", !ShipGuide.Down(false, 1, 0, 0), "");
    }

    static void NoClimbing()
    {
        foreach (bool longer in new[] { false, true })
            foreach (double fuel in new[] { 37.0, 60, 120 })
                foreach (double aside in new[] { -12.0, 12 })
                {
                    var f = new HoverFlight { hull = longer ? Hull.V4 : Hull.V3, fuel = fuel, aside = aside };
                    string how = f.Fly();
                    string what = (longer ? "V4, " : "V3, ") + fuel + " t, " + aside + " m aside: ";
                    Is("FS-100", what + "never climbs again on its way into the arms", f.caught && f.rose < 1, how + ", rose " + f.rose.ToString("F1") + " m");
                }
    }
}
