// Super Heavy's flight home with something broken. The same stiff booster as the autopilot's own test flights (Sim.cs),
// but every engine pushes from its own place, so a dead one tips it. The autopilot isn't told: in the game it reads the
// engines' push once, before anything breaks.
using System;
using StarshipAutopilot;

public class BoosterFault
{
    public string name = "nothing broken";
    public int center; // dead ones of the center 3, one bit each
    public int middle; // dead ones of the ring of 10, one bit each
    public Phase at = Phase.Wait;
    public double below = 1e9; // m above the arms
    public bool on;

    public bool Dead(int i)
    {
        return on && (i < 3 ? center >> i & 1 : middle >> (i - 3) & 1) == 1;
    }
}

public class BoosterFlight
{
    const double Dt = .02; // s
    const double ComUp = 27; // center of mass above the engines, m
    const double Swing = 8 * Math.PI / 180;
    static readonly double[] centerAt = { 0, 108, 252 }; // degrees, starship-mod/src/spec.py
    readonly World w;
    readonly Booster b;
    readonly Guide g;
    readonly BoosterFault fault;
    readonly V3 target,
        place,
        north,
        east = new V3(0, 1, 0);
    V3 r, v, nose, side,
        om = new V3(0, 0, 0),
        u = new V3(0, 0, 0);
#if TOLD
    Order last;
#endif
    public double prop, start;
    public string end = "";
    public bool good;
    public double rose, // fastest it ever climbed once the landing burn was lit, m/s
        hung, // and how long it came down slower than 15 m/s, s
        cutAt = 1e9, // all its engines quit at this moment, s
        took, // the whole flight, s
        off; // from the middle between the arms at the end, m
    public bool trace;
    public bool struck; // it touched the tower or its arms
    public Phase was; // what it was doing when they quit
    const double Hold = 43; // the arms hold it this far above the middle of its mass, m
    const double Ground = -66; // the ground, from where the middle of its mass hangs when caught, m

    public BoosterFlight(bool earth, BoosterFault fault, int countOn = 13, double beside = 0)
    {
        this.fault = fault;
        w = Worlds.Get(earth);
        b = Worlds.Booster(earth);
        b.countOn = countOn;
        double la = Worlds.Latitude(earth),
            along = earth ? 1350 : 1000,
            up = earth ? 700 : 600;
        V3 up0 = new V3(Math.Cos(la), 0, Math.Sin(la)),
            level = V3.Cross(up0, east);
        north = level;
        place = target = up0 * (w.radius + Worlds.Ground(earth) + 6 + 33 + ComUp);
        V3 u0 = (up0 + east * (along * (earth ? 42 : 32) / w.radius)).Unit;
        r = u0 * (w.radius + (earth ? 60e3 : 36e3));
        v = east.Off(u0).Unit * along + u0 * up;
        nose = v.Unit;
        side = V3.Cross(nose, u0).Unit;
        g = new Guide(w, b) { target = target, away = -north };
        if (beside > 0)
            g.Careful(beside, 33);
        start = prop = g.FuelNeeded(r, v);
    }

    /// Without engines it falls on, and only where it comes down counts.
    void Quit(Craft s)
    {
        if (fault.center == 0)
            was = g.phase;
        fault.center = 7;
        fault.middle = 1023;
        fault.on = true;
        Falls();
        if (Above < Ground)
            end = struck ? "hit the tower" : "fell clear of it";
    }

    /// It isn't going to the arms any more: does it touch them, or the tower?
    void Falls()
    {
        struck |= Solid.Hit(r, nose, -26, 44, place + place.Unit * Hold, -north);
    }

    double Above
    {
        get { return r.Mag - place.Mag; }
    }

    V3 Third
    {
        get { return V3.Cross(nose, side); }
    }

    public void Fly()
    {
        double arms = 0;
        for (double t = 0; t < 900 && end == ""; t += Dt)
        {
            double I = (195000 + 300 * prop) * b.dry / 300,
                mass = b.dry + prop;
            var s = new Craft
            {
                r = r,
                v = v,
                nose = nose,
                mass = mass,
                prop = prop,
                pivot = I / mass / ComUp,
            };
            if (g.phase >= fault.at && g.height < fault.below && g.phase < Phase.Caught)
                fault.on = true;
#if TOLD
            Notice(last);
#endif
            Order o = g.Step(s, Dt);
#if TOLD
            last = o;
#endif
            arms = Math.Max(0, Math.Min(1, arms + (o.closeArms ? Dt / 5 : -Dt / 5)));
            took = t;
            if (trace && g.phase >= Phase.Landing13 && t % .5 < Dt)
                Console.WriteLine(
                    "{0,6:F1} {1,-9} up {2,6:F1}, out {3,6:F1}, across {4,6:F1}, {5,5:F1} m/s down, {6,5:F1} aside, lean {7,4:F1}, x{8} {9:F2}, {10:F1} t",
                    t, g.phase, Above, V3.Dot(r - place, -north), V3.Dot(r - place, east), -V3.Dot(v, r.Unit), v.Off(r.Unit).Mag,
                    Math.Acos(Math.Min(1, V3.Dot(nose, r.Unit))) * 57.3, o.engines, o.throttle, prop
                );
            if (t >= cutAt)
                Quit(s);
            else if (g.phase == Phase.Lost || g.here)
                Falls();
            if (g.phase == Phase.Lost && t < cutAt && Above < Ground)
                end = struck ? "hit the tower" : "crashed clear of it";
            else if ((arms >= 1 || g.here) && Held(s))
                end = g.here ? "on the ground" : "caught";
            else if (g.here && Above < Ground)
                end = "crashed beside the tower";
            else
                Move(o, mass, I);
            double climb = V3.Dot(v, r.Unit);
            if (g.phase >= Phase.Landing13)
                rose = Math.Max(rose, climb);
            if (g.phase >= Phase.Landing13 && climb > -15)
                hung += Dt;
        }
        off = (r - place).Off(place.Unit).Mag;
        good = end == "caught" || end == "on the ground";
        if (end == "")
            end = "never came down";
    }

#if TOLD
    /// The suggested change: compare the push of the lit engines with what it should be, and plan with what's there.
    void Notice(Order o)
    {
        int alive = 0;
        for (int i = 0; i < o.engines; i++)
            alive += fault.Dead(i) ? 0 : 1;
        if (o.engines == 3)
            b.well3 = Math.Max(.01, alive / 3.0);
        if (o.engines == 13)
            b.well13 = Math.Max(.01, alive / 13.0);
    }
#endif

    /// The arms' limits in the game (Autopilot.cs): 4 m/s, 2.2 m off center, 9 degrees.
    bool Held(Craft s)
    {
        g.still = 4;
        g.tol = 2.2;
        g.upright = .988;
        return g.InReach(s);
    }

    void Move(Order o, double mass, double I)
    {
        double h = r.Mag - w.radius,
            none;
        Air A = h < w.top ? w.air(h) : new Air { sound = 300 };
        double q = .5 * A.rho * V3.Dot(v, v) / 1000,
            M = v.Mag / A.sound,
            each = o.engines == 0 || prop <= 0 ? 0 : b.Thrust(1, A.p) * o.throttle;
        V3 d = v.Unit,
            flow = d.Off(nose),
            lift = flow.Unit * (flow.Mag < .7 ? -q * b.lift * Booster.LiftMach(M) * flow.Mag * flow.Mag : 0),
            torque = V3.Cross(nose * (36.5 - ComUp), lift),
            a = g.Accel(r, v, mass, 0, out none);
        a = a - d * (q * .8 * (48 + 480 * flow.Mag) * Booster.DragMach(M) / mass) + lift / mass;
        V3 tip = new V3(0, 0, 0);
        double F = Engines(o.engines, each, ref tip);
        torque = torque + tip;
        V3 shove = Steer(o, mass, I, F, V3.Dot(d, nose) < -.5 ? q * 13.65 * .85 : 0, tip, ref torque);
        a = a + shove / mass;
        om = om + (side * (V3.Dot(torque, side) / I) + nose * (V3.Dot(torque, nose) / (mass * 16)) + Third * (V3.Dot(torque, Third) / I)) * Dt;
        nose = Rotate(nose, om * Dt).Unit;
        side = Rotate(side, om * Dt).Off(nose).Unit;
        v = v + a * Dt;
        r = r + v * Dt;
        prop = Math.Max(0, prop - F / (b.Isp(A.p) * Guide.G0) * Dt);
    }

    /// Push of the engines still alive, and how much they tip the booster.
    double Engines(int n, double each, ref V3 torque)
    {
        double F = 0;
        for (int i = 0; i < n; i++)
        {
            if (fault.Dead(i))
                continue;
            double a = (i < 3 ? centerAt[i] : 18 + 36 * (i - 3)) * Math.PI / 180,
                R = i < 3 ? 1.1 : 2.5;
            torque = torque + V3.Cross(side * (R * Math.Cos(a)) + Third * (R * Math.Sin(a)), nose * each);
            F += each;
        }
        return F;
    }

    V3 Steer(Order o, double mass, double I, double F, double fins, V3 tip, ref V3 torque)
    {
        double most = F * Math.Sin(Swing) * ComUp + 1500 + fins * 39,
            roll = 1000 + F * .139 * 1.5 + fins * 6;
        V3 err = Attitude.Error(nose, o.nose, side, east.Off(o.nose).Unit),
            cmd = Attitude.Command(Local(err), Local(om), new V3(I, mass * 16, I), new V3(most, roll, most));
        if (ShipBody.trim)
            cmd = cmd - Local(tip) / most;
        u = u + (cmd - u).Cap(2) * Math.Min(1, Dt * 6);
        u = u.Cap(1);
        torque = torque + side * (u.x * most) + nose * (u.y * roll) + Third * (u.z * most);
        V3 swung = Rotate(nose, (side * u.x + Third * u.z) * -Swing);
        return swung * F + V3.Cross(side * u.x + Third * u.z, nose) * fins;
    }

    V3 Local(V3 a)
    {
        return new V3(V3.Dot(a, side), V3.Dot(a, nose), V3.Dot(a, Third));
    }

    static V3 Rotate(V3 a, V3 by)
    {
        double angle = by.Mag;
        return angle < 1e-12 ? a : Home.Turn(a, by / angle, angle);
    }
}
