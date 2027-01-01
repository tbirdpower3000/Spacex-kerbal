// An automatic launch with engines out. The whole stack is a point that turns slowly, as in the autopilot's own test
// flights; once Starship is on its own it is the stiff body of ShipBody.cs.
using System;
using StarshipAutopilot;

public class ClimbFlight
{
    readonly bool earth;
    readonly World w;
    readonly int boosterOut; // dead engines of the 33 from T+20 s on
    readonly Fault fault;
    public ShipBody s;
    public string end = "";
    public bool good;
    public double low, high, separated; // m, m, s
    public double worst; // furthest off its aim after separation, degrees
    public double boosterLeft; // t of fuel in the booster at separation

    public ClimbFlight(bool earth, int boosterOut, Fault fault)
    {
        this.earth = earth;
        this.boosterOut = boosterOut;
        this.fault = fault;
        w = Worlds.Get(earth);
    }

    public void Fly()
    {
        double la = Worlds.Latitude(earth);
        V3 up0 = new V3(Math.Cos(la), 0, Math.Sin(la)),
            r = up0 * (w.radius + Worlds.Ground(earth) + 80);
        var guide = new ShipGuide(w, r) { push = Climb.Push(w) };
        s = new ShipBody(earth, 20, earth ? 1600 : 450)
        {
            r = r,
            v = new V3(0, 0, 0),
            nose = up0,
            belly = new V3(0, 1, 0),
        };
        double t = Stack(guide, up0);
        if (end != "")
            return;
        separated = t;
        s.fault = fault.Copy();
        s.fault.on = s.fault.sl + s.fault.vac > 0;
        double limit = t + 4000; // the Earth's climb ends with a burn half a turn later
        for (; t < limit; t += .02)
        {
            ShipOrder o = guide.Go(s.Told(s.Height, t));
            low = o.low;
            high = o.high;
            if (o.step == StarshipAutopilot.Step.InOrbit || guide.climb.leg == Leg.Orbit || guide.landing || s.prop <= 0)
                break;
            if (t > separated + 10)
                worst = Math.Max(worst, Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(s.nose, o.nose)))) * 57.3);
            if (o.engines < 0)
                o.engines = 6;
            s.Step(o, .02);
        }
        good = low > w.top * 1.02;
        end = good ? "in orbit" : s.prop <= 0 ? "out of fuel before orbit" : "didn't reach orbit";
    }

    /// Both ships together, up to the moment the booster has just enough fuel to fly home. Returns the time.
    double Stack(ShipGuide guide, V3 up0)
    {
        Booster b = Worlds.Booster(earth);
        var g = new Guide(w, b) { target = up0 * (w.radius + Worlds.Ground(earth) + 66), away = new V3(up0.z, 0, -up0.x) };
        double prop = earth ? 3650 : 1500,
            check = 0;
        const double dt = .05;
        for (double t = 0; t < 600; t += dt)
        {
            double p = s.Here().p,
                alive = t > 20 ? 33 - boosterOut : 33,
                F = b.Thrust(1, p) * alive,
                ve = b.Isp(p) * Guide.G0,
                m = s.Mass + b.dry + prop,
                q;
            Flight f = s.Told(s.Height, t);
            f.mass = m;
            f.booster = true;
            f.thrust = F;
            f.ve = ve;
            ShipOrder o = guide.Go(f);
            Lean(o.nose, .07 * dt);
            F *= o.throttle;
            s.v = s.v + (g.Accel(s.r, s.v, m, 45, out q) + s.nose * (F / m)) * dt;
            s.r = s.r + s.v * dt;
            prop -= F / ve * dt;
            if (prop <= 0 || s.Height < 0)
            {
                end = "the booster ran dry";
                return t;
            }
            if (t < check || s.Height < .25 * w.top)
                continue;
            check = t + 1;
            double need = g.FuelNeeded(s.r, s.v);
            if (need < 900 && prop <= need)
            {
                boosterLeft = prop;
                s.belly = s.belly.Off(s.nose).Unit;
                return t;
            }
        }
        end = "never separated";
        return 600;
    }

    void Lean(V3 aim, double most)
    {
        double turn = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(s.nose, aim)))),
            step = Math.Min(turn, most);
        if (turn > 1e-6)
            s.nose = (s.nose * Math.Cos(step) + aim.Off(s.nose).Unit * Math.Sin(step)).Unit;
    }
}
