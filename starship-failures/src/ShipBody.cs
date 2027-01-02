// Starship as a stiff body with six separate engines and four moving flaps, so that one of them can break. The
// autopilot's own test flights turn the ship as if the flaps always balance it; this one works the balance out.
using System;
using StarshipAutopilot;

public class ShipBody
{
    public readonly World w;
    public readonly bool earth;
    public V3 r, v, nose, belly; // planet-fixed frame, m and m/s; directions
    public V3 om = new V3(0, 0, 0); // turning, rad/s
    public double dry; // t, cargo included
    public double cargo; // t
    public double prop; // t
    public double thr; // throttle now, 0 to 1
    public double kd = 1; // how wrong the guidance's drag and lift figures are
    public double kl = 1;
    public double[] fold = new double[4]; // degrees
    public Fault fault = new Fault();
    public static bool trim; // steering also cancels the pull of an off-center engine
    public double worst; // furthest off its aim while flying belly first, degrees
    public double cost; // furthest off its aim in the landing burn, after the flip, degrees

    double given; // the engines' push now, kN
    V3 u = new V3(0, 0, 0); // steering, as a share of what's there: about belly, nose and the third axis
    const double MaxFold = 70; // degrees
    const double FlapRate = 45; // degrees a second
    const double SlRadius = 1.05; // m
    const double VacRadius = 3; // m
    const double SlSwing = 15 * Math.PI / 180;
    const double Wheels = 2000; // kN m
    const double WheelsRoll = 900; // kN m

    // side-on drag, area times drag number in m2, and height above the skirt in m: starship-mod/src/balance.py
    static readonly double[] hullArea = { 66.2, 39.1, 179.4, 51.3 };
    static readonly double[] hullAt = { 44.6, 35.6, 20.1, 3.6 };
    static readonly double[] flapOut = { 13.6, 13.6, 50.7, 50.7 }; // KSP's drag cubes, open and folded
    static readonly double[] flapIn = { 3.1, 3.1, 18.7, 18.7 };
    static readonly double[] flapAt = { 45.8, 45.8, 7.8, 7.8 };
    static readonly double[] flapSide = { -5, 5, -6.5, 6.5 }; // E: middle of the flap from the ship's axis, m
    static readonly double cosMax = Math.Cos(MaxFold * Math.PI / 180);

    public ShipBody(bool earth, double cargo, double fuel)
    {
        this.earth = earth;
        this.cargo = cargo;
        w = Worlds.Get(earth);
        dry = (earth ? 100 : 180) + cargo;
        prop = fuel;
    }

    public ShipBody Copy()
    {
        var c = (ShipBody)MemberwiseClone();
        c.fold = (double[])fold.Clone();
        c.fault = fault.Copy();
        return c;
    }

    public World shape; // the planet as it really is, if that isn't a ball. The guidance only knows w

    /// What the planet pulls at r, m/s2.
    public V3 Weight(V3 r)
    {
        V3 g = r * (-w.mu / Math.Pow(r.Mag, 3));
        return shape != null ? g + shape.Bulge(r) : g;
    }

    public double Mass
    {
        get { return dry + prop; }
    }

    public double Height
    {
        get { return r.Mag - w.radius; }
    }

    /// Height of the center of mass above the skirt, m. The nose tank empties last.
    public double Center
    {
        get
        {
            double head = Math.Min(12, prop);
            double empty = (dry - cargo) * (earth ? 20.8 : 21.37);
            return (empty + cargo * 35.6 + head * 43.8 + (prop - head) * 20.1) / Mass;
        }
    }

    V3 Third
    {
        get { return V3.Cross(nose, belly); }
    }

    public double Sl(double p)
    {
        return earth ? 2576.8 + (2451.7 - 2576.8) * p : 1430 - 130 * p;
    }

    public double Vac(double p)
    {
        return earth ? 2697 * (1 - .684 * p) : 1500 * (1 - .718 * p);
    }

    public Air Here()
    {
        double h = Height;
        return h < w.top ? w.air(h) : new Air { sound = 300 };
    }

    static int Count(int bits)
    {
        return 3 - ((bits & 1) + (bits >> 1 & 1) + (bits >> 2 & 1));
    }

    /// What the autopilot is told, as Hud.cs reads it from the game: a dead engine counts for nothing.
    public Flight Told(double height, double time)
    {
        double p = Here().p / 101.325;
        int a = Count(fault.on ? fault.sl : 0),
            b = Count(fault.on ? fault.vac : 0);
        double f3 = Math.Max(1, a * Sl(p)),
            f6 = Math.Max(1, a * Sl(p) + b * Vac(p)),
            low3 = a * Sl(1),
            low6 = low3 + b * Vac(1);
        return new Flight
        {
            r = r,
            v = v,
            nose = nose,
            belly = belly,
            mass = Mass,
            prop = prop,
            thrust = f6,
            ve = 3200,
            f3 = f3,
            f6 = f6,
            real = given,
            ve3 = 3200,
            height = height,
            spinUp = (.8 * f3 * .259 * Center + 2000) / (Mass * 230),
            pivot = 230 / Center, // the swung engines shove the tail aside: this point above the middle of its mass stays
            throttle = thr,
            cda = 235,
            time = time,
            low3 = low3,
            low6 = low6,
        };
    }

    /// One step of the flight: engines, air, steering.
    public void Step(ShipOrder o, double dt)
    {
        Air A = Here();
        double p = A.p / 101.325,
            q = .5 * A.rho * V3.Dot(v, v) / 1000,
            want = o.engines > 0 ? o.throttle : 0;
        thr += Math.Max(-dt * 1.5, Math.Min(dt * 1.5, want - thr));
        if (prop <= 0)
            thr = 0;
        V3 push,
            twist;
        double steer;
        Engines(o.engines, p, out push, out twist, out steer);
        given = push.Mag;
        V3 torque = twist + AirTorque(q, A);
        Steer(o, q, steer, twist, dt, ref torque, ref push);
        MoveFlaps(q, dt);
        Turn(torque, dt);
        Note(o, q);
        V3 a = Pull(q, A, push.Mag) + push / Mass;
        v = v + a * dt;
        r = r + v * dt;
        prop = Math.Max(0, prop - push.Mag / 3200 * dt);
    }

    void Note(ShipOrder o, double q)
    {
        double off = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, o.nose)))) * 57.3;
        if ((o.step == StarshipAutopilot.Step.Entry || o.step == StarshipAutopilot.Step.Flop) && q > .3)
            worst = Math.Max(worst, off);
        if (o.step == StarshipAutopilot.Step.Burn)
            cost = Math.Max(cost, off);
    }

    V3 Seat(bool vacuum, int i)
    {
        double a = (i * 120 + (vacuum ? 60 : 0)) * Math.PI / 180,
            R = vacuum ? VacRadius : SlRadius;
        return belly * (R * Math.Cos(a)) + Third * (R * Math.Sin(a)) - nose * Center;
    }

    void Engines(int n, double p, out V3 push, out V3 twist, out double steer)
    {
        push = twist = new V3(0, 0, 0);
        steer = 0;
        for (int i = 0; i < 6 && n > 0 && thr > 0; i++)
        {
            bool vacuum = i > 2;
            if (vacuum && n < 6 || fault.Dead(vacuum, i % 3))
                continue;
            double f = (vacuum ? Vac(p) : Sl(p)) * thr;
            push = push + nose * f;
            twist = twist + V3.Cross(Seat(vacuum, i % 3), nose * f);
            if (!vacuum)
                steer += f;
        }
    }

    double Open(int i)
    {
        return Math.Max(0, Math.Min(1, (Math.Cos(fold[i] * Math.PI / 180) - cosMax) / (1 - cosMax)));
    }

    double FlapArea(int i)
    {
        return flapIn[i] + (flapOut[i] - flapIn[i]) * Open(i);
    }

    /// Where a flap sits from the center of mass. Left and right are along the third axis.
    V3 Arm(int i)
    {
        return nose * (flapAt[i] - Center) + Third * flapSide[i];
    }

    /// The air pushes each part back along the airflow, as hard as the part lies across it.
    V3 AirTorque(double q, Air A)
    {
        V3 sum = new V3(0, 0, 0);
        if (q < 1e-6)
            return sum;
        V3 d = v.Unit;
        double k = q * .8 * Booster.DragMach(v.Mag / A.sound) * d.Off(nose).Mag;
        for (int i = 0; i < 4; i++)
        {
            sum = sum + V3.Cross(nose * (hullAt[i] - Center), d * (-k * hullArea[i]));
            sum = sum + V3.Cross(Arm(i), d * (-k * FlapArea(i)));
        }
        return sum;
    }

    /// Hud.cs and KSP together: the turn wanted, as a share of the turning force KSP reports, given to engines and wheels.
    void Steer(ShipOrder o, double q, double lit, V3 twist, double dt, ref V3 torque, ref V3 push)
    {
        double gim = lit * Math.Sin(SlSwing) * Center,
            gimRoll = lit * Math.Sin(SlSwing) * SlRadius,
            ease = o.throttle < .05 ? .5 : 1;
        V3 flaps = FlapPower(q),
            wantSide = o.belly.Mag > .5 ? o.belly : belly,
            most = new V3(gim + Wheels + flaps.x, gimRoll + WheelsRoll + flaps.y, gim + Wheels + flaps.z) * ease,
            inertia = new V3(Mass * 230, Mass * 20, Mass * 230),
            cmd = Attitude.Command(Local(Attitude.Error(nose, o.nose, belly, wantSide)), Local(om), inertia, most);
        if (trim)
        {
            V3 t = Local(twist);
            cmd = new V3(One(cmd.x - t.x / most.x), One(cmd.y - t.y / most.y), One(cmd.z - t.z / most.z));
        }
        u = u + (cmd - u) * Math.Min(1, dt * 8);
        torque = torque + belly * (u.x * gim + cmd.x * Wheels) + nose * (u.y * gimRoll + cmd.y * WheelsRoll)
            + Third * (u.z * gim + cmd.z * Wheels);
        // the swung engines also shove the tail sideways: torque = (-nose * Center) x shove
        V3 turn = belly * (u.x * gim) + Third * (u.z * gim);
        push = push + V3.Cross(turn, -nose) * (1 / Center);
    }

    static double One(double x)
    {
        return Math.Max(-1, Math.Min(1, x));
    }

    V3 Local(V3 a)
    {
        return new V3(V3.Dot(a, belly), V3.Dot(a, nose), V3.Dot(a, Third));
    }

    static bool Across(V3 d, V3 nose)
    {
        return Math.Abs(V3.Dot(d, nose)) < .77;
    }

    /// The turning force each flap says it has, as StarshipV3.cs tells the game. A jammed one still says so.
    V3 FlapPower(double q)
    {
        V3 sum = new V3(0, 0, 0),
            d = v.Unit;
        if (q < .005 || !Across(d, nose))
            return sum;
        for (int i = 0; i < 4; i++)
        {
            if (fault.Jammed(i))
                continue; // steering switched off: it reports nothing
            V3 t = Local(V3.Cross(Arm(i), d * (-(i < 2 ? 13.5 : 51) * (1 - cosMax) * .5 * .8 * q)));
            sum = sum + new V3(Math.Abs(t.x), Math.Abs(t.y), Math.Abs(t.z));
        }
        return sum;
    }

    /// ModuleStarshipFlap.Target: more drag on a flap whose drag helps the turn, less on the others.
    double Wanted(int i, double q)
    {
        V3 d = v.Unit;
        double along = V3.Dot(d, nose);
        if (q < .005)
            return fold[i];
        if (along > .77 && V3.Dot(v, r.Unit) > -5)
            return 0;
        if (along < -.77)
            return MaxFold;
        V3 across = d.Off(nose);
        if (across.Mag < .25)
            across = belly;
        V3 back = -across.Unit,
            turn = belly * u.x + nose * u.y + Third * u.z,
            lengthwise = nose * (flapAt[i] - Center),
            sideways = Third * flapSide[i];
        double c = V3.Dot(V3.Cross(lengthwise, back).Unit, turn) + V3.Dot(V3.Cross(sideways, back).Unit, turn);
        c = Math.Max(-1, Math.Min(1, c));
        return Math.Acos(cosMax + (1 - cosMax) * (.5 + .5 * c)) * 180 / Math.PI;
    }

    void MoveFlaps(double q, double dt)
    {
        for (int i = 0; i < 4; i++)
        {
            double want = Wanted(i, q);
            if (fault.Jammed(i))
                want = double.IsNaN(fault.jam) ? fold[i] : fault.jam;
            fold[i] += Math.Max(-FlapRate * dt, Math.Min(FlapRate * dt, want - fold[i]));
        }
    }

    void Turn(V3 torque, double dt)
    {
        V3 t = Local(torque);
        double I = Mass * 230;
        om = om + (belly * (t.x / I) + nose * (t.y / (Mass * 20)) + Third * (t.z / I)) * dt;
        nose = Rotate(nose, om * dt).Unit;
        belly = Rotate(belly, om * dt).Off(nose).Unit;
    }

    static V3 Rotate(V3 a, V3 by)
    {
        double angle = by.Mag;
        return angle < 1e-12 ? a : Home.Turn(a, by / angle, angle);
    }

    /// Gravity and air. The air's figures are the ones measured in KSP; a stuck flap adds or takes its share.
    V3 Pull(double q, Air A, double lit)
    {
        double none,
            sp = v.Mag;
        V3 a = new Guide(w, new Booster()).Accel(r, v, Mass, 0, out none);
        if (shape != null)
            a = a + shape.Bulge(r);
        if (q < 1e-7)
            return a;
        V3 d = v / sp,
            side = nose.Off(d).Unit;
        double M = sp / A.sound,
            al = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, d)))),
            drag,
            lift;
        if (lit > 1 && sp < 400)
        {
            drag = kd * Burner.Drag(Math.PI - al, q);
            lift = -Burner.Side(Math.PI - al, q);
        }
        else
        {
            drag = kd * Math.Max(60, Home.Drag(al, M));
            lift = kl * Home.Lift(al, M);
        }
        for (int i = 0; i < 4; i++)
            if (fault.Jammed(i) && Across(d, nose))
                drag += .8 * (FlapArea(i) - (flapOut[i] + flapIn[i]) / 2) * d.Off(nose).Mag;
        return a - d * (q * drag / Mass) + side * (q * lift / Mass);
    }
}
