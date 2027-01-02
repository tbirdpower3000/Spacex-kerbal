// Tests of the onboard systems: flight computer, navigation check, engine and fuel monitoring, tower frame, mass tensor.
// The flights use the ship of the failure practice (starship-failures/src/ShipBody.cs), which has six separate engines.
using System;
using System.Linq;
using StarshipAutopilot;

static partial class Tests
{
    static void Systems()
    {
        TowerAxes();
        MassSpread();
        TensorTurns();
        Reckoning();
        Pace();
        ShortPush();
        Leaks();
        Air();
        NormalClimbs();
        OneWay();
        LowerOrbit();
        NoOrbit();
        GoForCatch();
        OtherCores();
        WayHome();
    }

    // ---- tensors against exact answers

    static void TowerAxes()
    {
        V3 up = new V3(1, 2, 2).Unit,
            away = new V3(2, 1, -2).Unit;
        var tower = new TowerFrame(up * 600000, away);
        Near("FS-45", "the tower's axes have length 1 and stand square", tower.axes.Fault, 0, 1e-12);
        V3 across = V3.Cross(up, away),
            r = tower.at + up * 50 + away * 3 - across * 4,
            v = up * -7 + across * 2;
        Approach a = tower.See(r, v, up, away);
        Near("FS-45", "height over the arms, m", a.place.y, 50, 1e-6);
        Near("FS-45", "away from the tower, m", a.place.z, 3, 1e-6);
        Near("FS-45", "across the arms, m", a.place.x, -4, 1e-6);
        Near("FS-45", "distance from the middle line, m", a.Aside, 5, 1e-6);
        Near("FS-45", "falling speed in the tower's axes, m/s", a.speed.y, -7, 1e-9);
        Near("FS-45", "speed across the arms, m/s", a.Drift, 2, 1e-9);
        Near("FS-45", "no pointing error when it hangs straight", a.turn, 0, 1e-7);
        V3 nose = Home.Turn(up, across, .1);
        a = tower.See(r, v, nose, Home.Turn(away, across, .1));
        Near("FS-45", "a lean of 0.1 radian", a.lean, .1, 1e-9);
        a = tower.See(r, v, up, Home.Turn(away, up, .2));
        Near("FS-45", "a roll of 0.2 radian counts in the pointing error", a.turn, .2, 1e-9);
        Near("FS-45", "but not in the lean", a.lean, 0, 1e-7);
        V3 back = tower.axes.Out(tower.axes.Into(v)) - v;
        Near("FS-45", "into the tower's axes and out again changes nothing", back.Mag, 0, 1e-12);
    }

    static void MassSpread()
    {
        // two weights on a rod, 3 t at -2 m and 1 t at 6 m: the centre is at 0 and I = 3 * 4 + 1 * 36
        var m = new MassTensor();
        Tensor none = MassTensor.Plain(new V3(0, 0, 0));
        m.Add(3, new V3(10, -2, 5), none);
        m.Add(1, new V3(10, 6, 5), none);
        Near("FS-46", "centre of mass, m", (m.Center - new V3(10, 0, 5)).Mag, 0, 1e-12);
        Near("FS-46", "two weights on a rod, turned across it, t m2", m.About.x.x, 48, 1e-9);
        Near("FS-46", "and turned about the rod itself, t m2", m.About.y.y, 0, 1e-9);
        // a box of 12 t with sides 2, 4 and 6 m: I = m (b2 + c2) / 12, then turned by 30 degrees about z
        V3 box = new V3(16 + 36, 4 + 36, 4 + 16);
        double angle = Math.PI / 6,
            c = Math.Cos(angle),
            s = Math.Sin(angle);
        Tensor part = new Tensor(new V3(c, s, 0), new V3(-s, c, 0), new V3(0, 0, 1)),
            turned = MassTensor.Turned(box, part);
        Near("FS-46", "a slanted box about x, t m2", turned.x.x, 52 * c * c + 40 * s * s, 1e-9);
        Near("FS-46", "its cross term, t m2", turned.x.y, (52 - 40) * s * c, 1e-9);
        m.Clear();
        m.Add(12, new V3(7, 8, 9), turned);
        Near("FS-46", "where a single part sits doesn't matter, t m2", m.About.x.y, turned.x.y, 1e-9);
        Is("FS-46", "it is a real body's tensor", MassTensor.Real(m.About), "real");
        Tensor wrong = MassTensor.Plain(new V3(1, 1, 5));
        Is("FS-46", "an impossible tensor is refused", !MassTensor.Real(wrong), "refused");
    }

    static void TensorTurns()
    {
        Tensor inertia = new Tensor(new V3(9e4, 2e3, 0), new V3(2e3, 8e3, 0), new V3(0, 0, 9.5e4));
        V3 rate = new V3(.1, .2, -.1),
            change = new V3(.01, -.02, .03),
            torque = TensorSteering.Torque(inertia, rate, change);
        // written out by hand from I a + w x (I w)
        V3 L = new V3(9e4 * .1 + 2e3 * .2, 2e3 * .1 + 8e3 * .2, 9.5e4 * -.1);
        double x = 9e4 * .01 + 2e3 * -.02 + (.2 * L.z - -.1 * L.y);
        Near("FS-46", "turning force about x with Euler's equation, kN m", torque.x, x, 1e-9);
        V3 most = new V3(1e5, 1e4, 1e5),
            err = new V3(.02, 0, -.01),
            main = new V3(9e4, 8e3, 9.5e4),
            zero = new V3(0, 0, 0);
        V3 plain = Attitude.Command(err, zero, main, most),
            whole = TensorSteering.Command(err, zero, MassTensor.Plain(main), most);
        Near("FS-46", "steering is as before for a balanced ship that isn't turning", (plain - whole).Mag, 0, 1e-12);
        whole = TensorSteering.Command(err * 1e3, rate * 50, inertia, new V3(1, 0, 1));
        bool inside = Math.Abs(whole.x) <= 1 && whole.y == 0 && Math.Abs(whole.z) <= 1;
        Is("FS-06", "steering with the tensor stays between -1 and 1", inside, whole.x + ", " + whole.y + ", " + whole.z);
    }

    // ---- navigation

    /// A ship falling round Kerbin for a while, with the readings spoiled now and then. Returns the worst error passed on.
    static double Orbiting(Navigator nav, World w, Func<int, V3, V3> spoil, int steps, out V3 truth, out V3 told)
    {
        const double dt = .02;
        var fall = new Guide(w, new Booster());
        V3 r = new V3(w.radius + 100000, 0, 0),
            v = new V3(0, 2100, 0),
            nose = new V3(0, 1, 0);
        double worst = 0;
        truth = told = r;
        for (int i = 0; i < steps; i++)
        {
            double q;
            V3 a = fall.Accel(r, v, 300, 0, out q) + nose * 12;
            r = r + v * dt + a * (.5 * dt * dt);
            v = v + a * dt;
            V3 at = spoil(i, r),
                speed = v,
                points = nose;
            nav.Check(ref at, ref speed, ref points, dt);
            worst = Math.Max(worst, (at - r).Mag);
            truth = r;
            told = at;
        }
        return worst;
    }

    static void Reckoning()
    {
        World w = Plant.Kerbin();
        V3 truth,
            told;
        var nav = new Navigator(w);
        double worst = Orbiting(nav, w, (i, r) => r, 1000, out truth, out told);
        Is("FS-43", "a normal flight has nothing refused", nav.refused == 0 && worst == 0, nav.refused + " refused");
        nav = new Navigator(w);
        V3 off = new V3(300, -200, 100);
        worst = Orbiting(nav, w, (i, r) => i > 200 && i % 40 < 3 ? r + off * (1 + i % 40) : r, 1000, out truth, out told);
        Is("FS-43", "false places are all refused", nav.refused == 59, nav.refused + " of 59");
        Near("FS-43", "and the reckoning takes their place, worst error in m", worst, 0, .5);
        nav = new Navigator(w);
        V3 none = new V3(double.NaN, 0, 0);
        worst = Orbiting(nav, w, (i, r) => i >= 200 && i < 250 ? none : r, 251, out truth, out told);
        Near("FS-43", "a full second without readings, worst error in m", worst, 0, 1);
        nav = new Navigator(w);
        Orbiting(nav, w, (i, r) => i > 200 ? r + off : r, 260, out truth, out told);
        Near("FS-43", "a ship that really was moved is believed after a few readings, m", (told - truth - off).Mag, 0, 1e-6);
    }

    /// The game goes from normal speed to four times and back, in steps that grow and shrink. Its clock is already one step
    /// ahead of the ship when the readings are taken, so the ship has moved by the step before. Returns the longest time
    /// without a good reading, s.
    static double Paced(Navigator nav, World w, Func<int, V3, V3> spoil)
    {
        var fall = new Guide(w, new Booster());
        V3 r = new V3(w.radius + 78000, 0, 0),
            v = new V3(0, 7390, 0),
            nose = new V3(0, 1, 0);
        double step = .02,
            before = .02,
            blind = 0,
            worst = 0;
        for (int i = 0; i < 1500; i++)
        {
            double q,
                want = i / 300 % 2 == 1 ? .08 : .02;
            if (i % 2 == 0) // the game changes its speed once a picture, and a picture is two steps here
                step = Math.Abs(want - step) < 1e-4 ? want : step + (want - step) * .24;
            V3 a = fall.Accel(r, v, 300, 0, out q);
            r = r + v * before + a * (.5 * before * before);
            v = v + a * before;
            V3 at = spoil(i, r),
                speed = v,
                points = nose;
            int had = nav.refused;
            nav.Check(ref at, ref speed, ref points, step);
            blind = nav.refused > had ? blind + step : 0;
            worst = Math.Max(worst, blind);
            before = step;
        }
        return worst;
    }

    static void Pace()
    {
        World w = Worlds.Get(true);
        var nav = new Navigator(w);
        double blind = Paced(nav, w, (i, r) => r);
        Is("FS-107", "no reading is refused while the game changes its speed", nav.refused == 0,
           nav.refused + " refused, " + blind.ToString("F2") + " s in a row");
        nav = new Navigator(w);
        V3 off = new V3(300, -200, 100);
        Paced(nav, w, (i, r) => i > 250 && i % 40 < 3 ? r + off * (1 + i % 40) : r);
        int wrong = Enumerable.Range(251, 1249).Count(i => i % 40 < 3);
        Is("FS-107", "false places are still refused then, and only those", nav.refused == wrong, nav.refused + " of " + wrong);
    }

    // ---- engines and fuel

    /// Burns in space for half a minute with a share of the push and a leak.
    static Health Burning(double share, double leak)
    {
        const double dt = .02;
        World w = Plant.Kerbin();
        var health = new Health(w);
        var fall = new Guide(w, new Booster());
        var s = new Flight
        {
            r = new V3(w.radius + 100000, 0, 0),
            v = new V3(0, 1500, 0),
            nose = new V3(0, 1, 0),
            mass = 500,
            prop = 300,
            thrust = 8000,
            ve = 3300,
            throttle = .8,
        };
        for (int i = 0; i < 1500; i++)
        {
            double q,
                push = s.thrust * s.throttle * share,
                used = (push / s.ve + leak) * dt;
            health.Watch(s, dt);
            s.v = s.v + (fall.Accel(s.r, s.v, s.mass, 0, out q) + s.nose * (push / s.mass)) * dt;
            s.r = s.r + s.v * dt;
            s.mass -= used;
            s.prop -= used;
        }
        return health;
    }

    static void ShortPush()
    {
        Near("FS-44", "healthy engines, share of their push", Burning(1, 0).power, 1, .01);
        Near("FS-44", "engines that give 80 %", Burning(.8, 0).power, .8, .01);
        Near("FS-44", "engines that give nothing", Burning(0, 0).power, 0, .01);
    }

    static void Leaks()
    {
        Health tight = Burning(1, 0),
            leaking = Burning(1, 1);
        Is("FS-44", "no leak is reported when there is none", !tight.leak, tight.loss.ToString("F2") + " t/s");
        Is("FS-44", "a leak is noticed", leaking.leak, "leak: " + leaking.leak);
        Near("FS-44", "and measured, t/s", leaking.loss, 1, .05);
    }

    // ---- drag, expected against actual

    /// Falls through Kerbin's air belly first for 20 s, with the real drag so many times the figures.
    static DragWatch Braking(double real, double push)
    {
        const double dt = .02;
        World w = Plant.Kerbin();
        var watch = new DragWatch(w);
        var fall = new Guide(w, new Booster());
        V3 r = new V3(w.radius + 32000, 0, 0),
            v = new V3(-100, 1500, 0),
            nose = new V3(1, 0, 0);
        const double Mass = 250;
        for (int i = 0; i < 1000; i++)
        {
            double none,
                q = watch.Pressure(r, v),
                area = DragWatch.ShipArea(nose, v, watch.Mach(r, v), q, 1);
            watch.Watch(r, v, Mass, nose * push, area, dt);
            V3 a = fall.Accel(r, v, Mass, 0, out none) - v.Unit * (real * q * area / Mass) + nose * (push / Mass);
            v = v + a * dt;
            r = r + v * dt;
        }
        return watch;
    }

    static void Air()
    {
        DragWatch right = Braking(1, 0),
            hard = Braking(1.9, 0),
            lit = Braking(1.3, 2000);
        Near("FS-47", "drag as expected: actual over expected", right.ratio, 1, .01);
        Near("FS-47", "real drag 1.9 times the figures, as in the crash of 2026-12-31", hard.ratio, 1.9, .02);
        Near("FS-47", "the error in percent", hard.Error, 90, 2);
        Near("FS-47", "the engines' push is not taken for drag", lit.ratio, 1.3, .02);
        Is("FS-47", "both are given in kN", hard.actual > 1.8 * hard.expected && hard.expected > 1, hard.Say());
        World w = Plant.Kerbin();
        var space = new DragWatch(w);
        V3 r = new V3(w.radius + 90000, 0, 0),
            v = new V3(0, 2100, 0);
        space.Watch(r, v, 300, r * 0, 240, .02);
        space.Watch(r, v, 300, r * 0, 240, .02);
        Is("FS-47", "above the air nothing is compared", !space.live && space.ratio == 1, "ratio " + space.ratio);
    }

    // ---- the flight computer

    class Climbed
    {
        public string end = "still flying";
        public double left; // t
        public double speed; // m/s at the ground
        public double low; // lowest point of the orbit, m
        public Forecast first = new Forecast(); // the first look ahead
        public string warned = ""; // the first warning
        public bool turned; // it began to come down or threw fuel out
        public FlightComputer computer;
    }

    /// From separation to orbit or the ground. sl, vac: dead engines, one bit each. fuel: share of a full load.
    static Climbed AfterSeparation(bool earth, double cargo, int sl, int vac, double fuel, bool helped, bool cores = false, bool stays = false)
    {
        const double dt = .02;
        World w = Worlds.Get(earth);
        V3 up = new V3(1, 0, 0),
            east = new V3(0, 1, 0);
        var s = new ShipBody(earth, cargo, (earth ? 1600 : 450) * fuel)
        {
            r = up * (w.radius + (earth ? 62e3 : 33e3)),
            v = east * (earth ? 1300 : 900) + up * (earth ? 650 : 600),
            belly = new V3(0, 0, 1),
            fault = new Fault { sl = sl, vac = vac, on = sl + vac > 0 },
        };
        s.nose = s.v.Unit;
        var g = new ShipGuide(w, up * w.radius) { stays = stays };
        var c = new Climbed { computer = new FlightComputer(w) };
        c.computer.work.atOnce = !cores; // the flight here runs far faster than the clock
        Flight f = s.Told(s.Height, 0);
        f.booster = true;
        c.computer.Step(g, ref f);
        g.Go(f);
        ShipOrder o = null;
        for (double t = 0; t < 4000 && c.end == "still flying"; t += dt)
        {
            f = s.Told(s.Height, t);
            if (helped)
                c.computer.Step(g, ref f);
            while (c.computer.work.Busy && !c.computer.work.Finished)
                System.Threading.Thread.Sleep(0); // as long as the real flight would leave it
            o = g.Go(f);
            c.turned |= g.landing || c.computer.dump || o.step > Step.InOrbit;
            Look(c, t);
            Finish(c, g, s, o);
            if (!g.landing)
                o.engines = 6;
            s.Step(o, dt);
            if (helped && c.computer.dump)
                s.prop = Math.Max(0, s.prop - FlightComputer.Dumping * dt);
        }
        c.left = s.prop;
        c.low = o.low;
        return c;
    }

    static void Look(Climbed c, double t)
    {
        if (c.first.time <= 0)
            c.first = c.computer.ahead;
        if (c.computer.warning != "" && c.warned == "")
            c.warned = c.computer.warning + " At " + t.ToString("F1") + " s.";
        if (t > 3999)
            c.end = "never finished";
    }

    static void Finish(Climbed c, ShipGuide g, ShipBody s, ShipOrder o)
    {
        c.speed = s.v.Mag;
        if (g.climb.leg == Leg.Orbit || o.step == Step.InOrbit)
            c.end = "orbit";
        else if (s.Height < 2)
            c.end = "ground";
    }

    static string Tell(Climbed c)
    {
        return string.Format("{0}, {1:F0} t left, {2:F1} m/s, plan {3}. {4}", c.end, c.left, c.speed, c.computer.plan, c.warned);
    }

    static void NormalClimbs()
    {
        foreach (bool earth in new[] { false, true })
        {
            string where = earth ? "Earth" : "Kerbin";
            Climbed c = AfterSeparation(earth, 20, 0, 0, 1, true);
            bool calm = c.end == "orbit" && c.computer.plan == Plan.Orbit && c.warned == "";
            Is("FS-40", where + ": a normal climb keeps its plan, without a warning", calm, Tell(c));
            Near("FS-40", where + ": fuel left in orbit, foreseen 5 s after separation, t", c.first.left, c.left, 4);
            Climbed plain = AfterSeparation(earth, 20, 0, 0, 1, false);
            Near("FS-40", where + ": and flies exactly as without the computer, t", c.left, plain.left, 0);
        }
    }

    /// The Moon lander and the depot: no flaps, no heat shield, so orbit is the only way.
    static void OneWay()
    {
        foreach (bool earth in new[] { false, true })
        {
            string where = earth ? "Earth" : "Kerbin";
            Climbed c = AfterSeparation(earth, 20, 0, 0, 1, true, false, true),
                ship = AfterSeparation(earth, 20, 0, 0, 1, true);
            bool good = c.end == "orbit" && !c.turned && c.computer.plan == Plan.Orbit && !c.computer.say.Contains("land");
            Is("FS-101", where + ": a ship that can't come home goes to orbit", good, Tell(c) + " " + c.computer.say);
            Near("FS-101", where + ": exactly as Starship does, t left", c.left, ship.left, 0);
        }
        Climbed few = AfterSeparation(false, 20, 0, 0, .3, true, false, true);
        Is("FS-101", "little fuel: it keeps none back for a landing", few.end == "orbit" && !few.turned && few.computer.keep <= 0, Tell(few));
        Climbed weak = AfterSeparation(true, 20, 0, 7, 1, true, false, true);
        bool keeps = !weak.turned && weak.computer.plan == Plan.Stay;
        Is("FS-101", "too weak for orbit: it doesn't dump fuel or turn to land", keeps, Tell(weak) + " " + weak.computer.say);
    }

    static void LowerOrbit()
    {
        Climbed c = AfterSeparation(true, 20, 0, 0, .558, true),
            plain = AfterSeparation(true, 20, 0, 0, .558, false);
        bool good = c.end == "orbit" && c.computer.plan == Plan.LowOrbit && c.low > 1.02 * 140000 && c.left >= c.computer.keep;
        Is("FS-41", "short of fuel: a lower orbit that keeps the landing fuel", good, Tell(c));
        Is("FS-41", "it has more left than on the old plan", c.left > plain.left + .5, plain.left.ToString("F1") + " t before, now " + c.left.ToString("F1"));
        c = AfterSeparation(false, 20, 0, 0, .3, true);
        good = c.end == "orbit" && c.computer.plan == Plan.Stay;
        Is("FS-41", "it says so when it reaches orbit without the fuel to land", good, Tell(c));
    }

    static void NoOrbit()
    {
        const int All = 7; // every engine of a set
        string[] what =
        {
            "a third of the fuel",
            "the vacuum engines dead",
            "the vacuum engines and one center engine dead",
            "two center engines and one vacuum engine dead",
            "the center engines dead",
        };
        int[] sl = { 0, 0, 1, 3, All },
            vac = { 0, All, All, 1, 0 };
        var flown = new Climbed[2 * what.Length];
        System.Threading.Tasks.Parallel.For(
            0,
            flown.Length,
            i => flown[i] = AfterSeparation(true, 20, sl[i / 2], vac[i / 2], i < 2 ? .3 : 1, i % 2 == 1)
        );
        for (int i = 0; i < what.Length; i++)
            Down(what[i], flown[2 * i], flown[2 * i + 1]);
    }

    static void GoForCatch()
    {
        World w = Worlds.Get(false);
        var s = new ShipBody(false, 20, 100) { r = new V3(w.radius + 90e3, 0, 0), v = new V3(0, 2000, 0), nose = new V3(0, 1, 0), belly = new V3(0, 0, 1) };
        var c = new FlightComputer(w);
        var g = new ShipGuide(w, s.r);
        Flight f = s.Told(s.Height, 0);
        c.Step(g, ref f);
        Is("FS-49", "a healthy ship may come to the tower", c.NoCatch(f) == "", c.NoCatch(f));
        f.docked = true;
        f.low3 *= 2;
        c.Step(g, ref f);
        f = s.Told(s.Height, .01);
        c.Step(g, ref f);
        Is("FS-49", "nor does undocking from another ship turn it away", c.NoCatch(f) == "", c.NoCatch(f));
        s.fault = new Fault { sl = 1, on = true };
        f = s.Told(s.Height, .02);
        Is("FS-49", "one with a dead landing engine may not", c.NoCatch(f) != "", c.NoCatch(f));
        s.fault = new Fault();
        for (int i = 1; i < 20; i++)
        {
            f = s.Told(s.Height, i * .02);
            f.r = new V3(double.NaN, 0, 0);
            c.Step(g, ref f);
            if (i == 2)
                Is("FS-49", "a single bad step is no reason to turn away", c.NoCatch(f) == "", c.NoCatch(f));
        }
        Is("FS-49", "nor one whose readings are bad", c.NoCatch(f) != "", c.NoCatch(f));
    }

    // ---- other cores

    static string[] Late(Background<string> work, params Func<string>[] parts)
    {
        work.Ask(10, parts);
        for (int i = 0; i < 2000 && !work.Finished; i++)
            System.Threading.Thread.Sleep(1);
        return work.Take(10.6);
    }

    static void OtherCores()
    {
        foreach (int dead in new[] { 0, 7 })
        {
            Climbed here = AfterSeparation(true, 20, dead, 0, .5, true),
                cores = AfterSeparation(true, 20, dead, 0, .5, true, true);
            string what = "on other cores the flight is the same to the last bit, dead engines " + dead;
            bool same = here.left.Equals(cores.left) && here.speed.Equals(cores.speed) && here.computer.plan == cores.computer.plan;
            Is("FS-48", what, same, Tell(cores));
        }
        var work = new Background<string>();
        int main = System.Threading.Thread.CurrentThread.ManagedThreadId,
            worker = main;
        string[] got = Late(work, () => "a", () => "b", () => (worker = System.Threading.Thread.CurrentThread.ManagedThreadId) + "");
        Is("FS-48", "answers come in the order of the parts", got != null && got[0] == "a" && got[1] == "b", "");
        Is("FS-48", "the work is not done on the game's own thread", worker != main, "");
        got = Late(work, () => "a", () => { throw new InvalidOperationException("broken on purpose"); });
        Is("FS-48", "a calculation that breaks gives no answer, and says so", got == null && work.fault.Contains("on purpose"), work.fault);
        work.Ask(20, new Func<string>[] { () => { System.Threading.Thread.Sleep(50); return "slow"; } });
        Is("FS-48", "one that isn't ready holds nothing up", work.Take(20.6) == null && work.Busy, "");
        Is("FS-48", "one that comes too late is dropped", work.Take(24) == null && !work.Busy && work.fault != "", work.fault);
        work.Ask(30, new Func<string>[] { () => "early" });
        Is("FS-48", "an answer is not used before its time", work.Take(30.2) == null && work.Busy, "");
        Is("FS-48", "nor after a saved game went back in time", work.Take(12) == null && !work.Busy, "");
    }

    static void Down(string what, Climbed plain, Climbed c)
    {
        bool good = c.end == "ground" && c.computer.plan == Plan.Land && c.speed < 8;
        Is("FS-42", what + ": lands on its engines", good, Tell(c));
        Is("FS-42", what + ": was lost before", plain.end != "orbit" && plain.speed > 20, Tell(plain));
    }
}
