// The part of the trip's autopilot that runs in KSP at every step: who may fly, start and end, time warp, steering and the panel.
using System;
using System.Diagnostics;
using StarshipRefuel;
using UnityEngine;

namespace StarshipTrip
{
    enum Way
    {
        None,
        Out, // from a low orbit to the moon
        Home,
        OnOut, // already on the way
        OnHome,
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Pilot : MonoBehaviour
    {
        const string Lock = "StarshipTrip";
        const float KeyPush = .15f; // of full stick: more than this is the player taking over
        const long Slice = 6; // ms of planning in each picture
        internal bool on;
        internal Route route;
        Rig rig;
        Guide guide;
        Plan plan;
        Order order;
        World world;
        CelestialBody moon;
        double zero; // s, game time the axes are laid out for
        bool go, warp, asked, locked, rcsWas, hidden, arrived;
        float since, set, looked = -9;
        double warped = -1;
        string note = "";
        Way way;
        Stage was;

        static void Log(string s)
        {
            UnityEngine.Debug.Log("[StarshipTrip] " + s);
        }

        static Vector3 F(V3 a)
        {
            return new Vector3((float)a.x, (float)a.y, (float)a.z);
        }

        static string Name(CelestialBody b)
        {
            return b.GetDisplayName().Replace("^N", "").Replace("The ", "the ");
        }

        public void Awake()
        {
            Trip.me = this;
            GameEvents.onHideUI.Add(Hide);
            GameEvents.onShowUI.Add(Show);
        }

        public void OnDestroy()
        {
            if (on)
                Release();
            GameEvents.onHideUI.Remove(Hide);
            GameEvents.onShowUI.Remove(Show);
            if (Trip.me == this)
                Trip.me = null;
        }

        void Hide()
        {
            hidden = true;
        }

        void Show()
        {
            hidden = false;
        }

        // ---- who can go where
        /// A Starship by itself in space, with its booster gone and nothing docked.
        static bool Fits(Vessel v)
        {
            if (v == null || !v.loaded || v.situation != Vessel.Situations.ORBITING && v.situation != Vessel.Situations.ESCAPING)
                return false;
            bool raptor = false;
            foreach (Part p in v.parts)
            {
                if (p.partInfo.name.Contains("boost"))
                    return false;
                raptor |= Rig.Raptor(p);
                ModuleDockingNode n = p.FindModuleImplementing<ModuleDockingNode>();
                if (n != null && n.otherNode != null && n.state.StartsWith("Docked", StringComparison.Ordinal))
                    return false;
            }
            return raptor;
        }

        /// The moon of this trip: the one the ship is at, the target, or else the heaviest one of this planet.
        static CelestialBody Choose(Vessel v)
        {
            CelestialBody b = v.mainBody, star = Planetarium.fetch.Sun, best = null;
            if (b == star)
                return null;
            if (b.referenceBody != star && b.referenceBody != b)
                return b.atmosphere ? null : b;
            ITargetable t = FlightGlobals.fetch.VesselTarget;
            foreach (CelestialBody m in b.orbitingBodies)
            {
                if (m.atmosphere || !m.hasSolidSurface)
                    continue;
                if (t is CelestialBody && (CelestialBody)t == m)
                    return m;
                if (best == null || m.Mass > best.Mass)
                    best = m;
            }
            return best;
        }

        static World Make(CelestialBody moon, double t0)
        {
            const double Big = 3e6; // m: larger planets are taken for the real Earth
            CelestialBody p = moon.referenceBody;
            Axes a = new Axes(moon, t0);
            double air = p.atmosphere ? p.atmosphereDepth : 2e4;
            return new World
            {
                mu = p.gravParameter,
                radius = p.Radius,
                floor = air + 5000,
                park = air * 1.45, // 101 km at Kerbin, 203 km at the real Earth
                axis = a.In(p.angularVelocity).Unit,
                tilt = (p.Radius > Big ? 26.5 : 5.5) * Math.PI / 180, // Starbase's latitude and a bit, so Fly home can reach it
                moon = new Moon
                {
                    mu = moon.gravParameter,
                    radius = moon.Radius,
                    edge = moon.sphereOfInfluence,
                    low = moon.Radius < 1e6 ? 2e4 : 1e5,
                    r0 = a.In(moon.orbit.getRelativePositionAtUT(t0).xzy),
                    v0 = a.In(moon.orbit.getOrbitalVelocityAtUT(t0).xzy),
                    t0 = t0,
                },
            };
        }

        State Where(Vessel v)
        {
            double now = Planetarium.GetUniversalTime();
            Axes a = new Axes(moon, zero);
            bool rails = v.packed;
            Vector3d r = rails ? v.orbit.getRelativePositionAtUT(now).xzy : v.CoMD - v.mainBody.position;
            Vector3d u = rails ? v.orbit.getOrbitalVelocityAtUT(now).xzy : v.obt_velocity;
            return new State { atMoon = v.mainBody == moon, t = now, r = a.In(r), v = a.In(u) };
        }

        /// Sets moon, world and way for the ship as it is now.
        void Sort(Vessel v)
        {
            way = Way.None;
            if (!Fits(v))
                return;
            moon = Choose(v);
            if (moon == null)
                return;
            zero = Planetarium.GetUniversalTime();
            world = Make(moon, zero);
            way = Judge(world, Where(v));
        }

        static Way Judge(World w, State s)
        {
            double half = Conic.Half(s.atMoon ? w.moon.mu : w.mu, s.r, s.v), low = Orbits.Low(s.atMoon ? w.moon.mu : w.mu, s.r, s.v);
            double high = half > 0 ? 2 * half - low : 1e99;
            if (s.atMoon && high < w.moon.edge * .5)
                return low > w.moon.radius + 5000 ? Way.Home : Way.None;
            if (s.atMoon)
                return V3.Dot(s.r, s.v) < 0 ? Way.OnOut : Way.OnHome;
            if (high < w.moon.r0.Mag * .2)
                return low > w.radius + w.floor - 5000 ? Way.Out : Way.None;
            State p;
            if (Path.Enter(w, s, Orbits.Period(w.mu, w.moon.r0, w.moon.v0) * .6, out p))
                return Way.OnOut;
            return low < w.radius + 4 * w.park && high < 1.5 * w.moon.r0.Mag ? Way.OnHome : Way.None;
        }

        string To(bool home)
        {
            return home ? "a low orbit of " + Name(moon.referenceBody) : Name(moon);
        }

        internal string Offered()
        {
            if (on || route != null)
                return null;
            switch (way)
            {
                case Way.Out:
                    return "Fly to " + To(false);
                case Way.Home:
                    return "Fly back to " + To(true);
                case Way.OnOut:
                    return "Carry on to " + To(false);
                case Way.OnHome:
                    return "Carry on to " + To(true);
                default:
                    return null;
            }
        }

        // ---- planning
        internal void Look(bool fly)
        {
            Vessel v = FlightGlobals.ActiveVessel;
            Sort(v);
            plan = null;
            note = "";
            arrived = false;
            go = fly;
            if (way == Way.None)
                return;
            string busy = Others.Busy();
            if (busy != null)
            {
                note = busy + " is flying the ship. Stop it first.";
                return;
            }
            rig = new Rig(v);
            if (way == Way.OnOut || way == Way.OnHome)
            {
                Begin(new Guide(world, way == Way.OnHome));
                return;
            }
            rig.Weigh();
            route = new Route(world, Read());
            Log(string.Format("planning: {0} from {1}, mass {2:F0} t, orbit {3:F0} by {4:F0} m",
                Offer(way), v.mainBody.name, v.totalMass, v.orbit.PeA, v.orbit.ApA));
        }

        static string Offer(Way w)
        {
            return w == Way.Home ? "home" : "to the moon";
        }

        public void Update()
        {
            if (!asked)
            {
                asked = true;
                warp = Others.AutoWarp;
            }
            if (route != null)
                Plans();
            else if (!on && (Time.realtimeSinceStartup > looked + 1 || Time.realtimeSinceStartup < looked))
            {
                looked = Time.realtimeSinceStartup;
                Way before = way;
                if (plan == null)
                    Sort(FlightGlobals.ActiveVessel);
                else if (rig.v != FlightGlobals.ActiveVessel || !Fits(rig.v))
                    plan = null;
                if (way != before)
                    note = "";
            }
        }

        void Plans()
        {
            if (rig.v != FlightGlobals.ActiveVessel || !Fits(rig.v))
            {
                route = null;
                return;
            }
            Stopwatch clock = Stopwatch.StartNew();
            while (!route.done && clock.ElapsedMilliseconds < Slice)
                route.Work();
            if (!route.done)
                return;
            plan = route.best;
            note = plan == null ? route.why + "." : "";
            route = null;
            if (plan == null)
            {
                Finish("no plan: " + note);
                return;
            }
            Log(string.Format("plan: burn {0:F1} m/s in {1:F0} s, brake {2:F1} m/s, there in {3:F0} s, fuel {4:F0} t",
                plan.burn, plan.at - Planetarium.GetUniversalTime(), plan.brake, plan.arrive - Planetarium.GetUniversalTime(), rig.Fuel()));
            if (go)
                Go();
        }

        void Finish(string why)
        {
            Trip.Ended = why;
            Log("end: " + why);
        }

        void Go()
        {
            if (plan == null || !Fits(rig.v) || !rig.Whole)
                return;
            if (!plan.Enough(rig.v.totalMass, rig.Fuel(), rig.exhaust))
            {
                note = "Not enough fuel for this trip. Refuel first.";
                Finish(note);
                return;
            }
            rig.Weigh();
            if (plan.at - Guide.Long(Read(), plan.burn) / 2 - Planetarium.GetUniversalTime() < 60)
            {
                Look(true); // it was left standing too long
                return;
            }
            Begin(new Guide(world, plan));
        }

        // ---- start and end
        void Begin(Guide g)
        {
            guide = g;
            plan = null;
            on = true;
            order = new Order();
            since = Time.time;
            was = g.stage;
            warped = -1;
            note = "";
            set = 0;
            Trip.Ended = "";
            FlightInputHandler.state.mainThrottle = 0;
            rcsWas = rig.v.ActionGroups[KSPActionGroup.RCS];
            rig.v.ActionGroups.SetGroup(KSPActionGroup.SAS, false);
            rig.v.ActionGroups.SetGroup(KSPActionGroup.RCS, false);
            rig.v.OnPreAutopilotUpdate += Touch;
            rig.v.OnFlyByWire += Fly;
            Log("start, " + (g.home ? "home" : "to the moon") + ", " + g.stage);
        }

        void Release()
        {
            on = false;
            Hold(false);
            FlightInputHandler.state.mainThrottle = 0;
            if (rig.v == null)
                return;
            rig.v.OnPreAutopilotUpdate -= Touch;
            rig.v.OnFlyByWire -= Fly;
            rig.v.ActionGroups.SetGroup(KSPActionGroup.RCS, rcsWas);
            rig.v.ActionGroups.SetGroup(KSPActionGroup.SAS, true);
        }

        internal void End(string why)
        {
            route = null;
            if (!on)
                return;
            Release();
            if (TimeWarp.CurrentRateIndex > 0)
                TimeWarp.SetRate(0, false);
            Sort(FlightGlobals.ActiveVessel); // now, or the next look would find a new way and wipe the note
            note = why;
            looked = Time.realtimeSinceStartup;
            Finish(why);
            ScreenMessages.PostScreenMessage(why, 6f);
        }

        /// Before SAS adds its own: this is what the player is pressing.
        void Touch(FlightCtrlState c)
        {
            if (!on || Time.time - since < .7f || rig.v != FlightGlobals.ActiveVessel)
                return;
            float turn = Mathf.Max(Mathf.Abs(c.pitch - c.pitchTrim), Mathf.Max(Mathf.Abs(c.yaw - c.yawTrim), Mathf.Abs(c.roll - c.rollTrim)));
            if (turn > KeyPush || Mathf.Abs(c.mainThrottle - set) > .03f)
                End("You took over. The ship is yours.");
        }

        // ---- every physics step
        V3 Nose()
        {
            return new Axes(moon, zero).In((Vector3d)rig.v.ReferenceTransform.up);
        }

        Reading Read()
        {
            return new Reading { s = Where(rig.v), nose = Nose(), mass = rig.v.totalMass, fuel = rig.Fuel(), thrust = rig.thrust, exhaust = rig.exhaust };
        }

        public void FixedUpdate()
        {
            if (!on)
                return;
            if (!rig.Whole || rig.v != FlightGlobals.ActiveVessel)
            {
                End("Trip stopped: the ship has changed.");
                return;
            }
            string busy = Others.Busy();
            if (busy != null)
            {
                End("Trip stopped: " + busy + " has taken over.");
                return;
            }
            rig.Weigh();
            Reading a = Read();
            order = guide.Step(a, TimeWarp.fixedDeltaTime);
            if (guide.stage != was)
                Changed(a);
            if (guide.stage == Stage.Failed)
                End("Trip stopped: " + guide.why + ". The ship is yours.");
            else if (guide.stage == Stage.There)
            {
                arrived = true;
                End(string.Format("In orbit round {0}, {1:F0} by {2:F0} km, with {3:F0} t of fuel left.",
                    Name(rig.v.mainBody), rig.v.orbit.PeA / 1000, rig.v.orbit.ApA / 1000, a.fuel));
            }
            else if (a.fuel < .1)
                End("Out of fuel. The ship is yours.");
            else
                Wait(a.s.t);
        }

        void Changed(Reading a)
        {
            was = guide.stage;
            Log(string.Format("{0}: {1:F1} m/s to go, {2:F1} burnt, low point {3:F0} m in {4:F0} s, mass {5:F1} t, fuel {6:F1} t, refused {7} bad readings",
                was, guide.left, guide.spent, guide.low, guide.arrive - a.s.t, a.mass, a.fuel, guide.refused));
        }

        // Time warp carries the ship along its orbit without thrust, so it is locked while there is work to do.
        void Hold(bool to)
        {
            if (to == locked)
                return;
            locked = to;
            if (to)
                InputLockManager.SetControlLock(ControlTypes.TIMEWARP, Lock);
            else
                InputLockManager.RemoveControlLock(Lock);
        }

        void Wait(double now)
        {
            double left = order.free - now;
            bool busy = order.free <= 0 || left <= 0;
            Hold(busy);
            int rate = TimeWarp.CurrentRateIndex;
            if (busy)
            {
                if (rate > 0)
                    TimeWarp.SetRate(0, rig.v.packed);
                return;
            }
            // slow down in time, also when the player warps
            if (rate > 0 && left < TimeWarp.CurrentRate * .5)
                TimeWarp.SetRate(rate - 1, true, false);
            else if (warp && rate == 0 && left > 15 && Math.Abs(order.free - warped) > 60)
                Skip();
        }

        void Skip()
        {
            warped = order.free;
            TimeWarp.fetch.WarpTo(warped);
        }

        void Fly(FlightCtrlState c)
        {
            if (!on || rig.v == null || rig.v.packed || rig.v != FlightGlobals.ActiveVessel)
                return;
            Transform t = rig.v.ReferenceTransform;
            V3 turn = new V3(0, 0, 0);
            if (order.point)
            {
                V3 aim = new Axes(moon, zero).Out(order.aim), nose = Axes.V((Vector3d)t.up), x = V3.Cross(nose, aim);
                double angle = nose.Angle(aim);
                // pointing exactly backwards: any way round will do
                turn = x.Mag > 1e-6 ? x.Unit * angle : Axes.V((Vector3d)t.right) * (V3.Dot(nose, aim) < 0 ? Math.PI : 0);
                rig.Light();
            }
            V3 error = Axes.V((Vector3d)t.InverseTransformDirection(F(turn)));
            V3 w = Dock.Steer(error, Axes.V((Vector3d)rig.v.angularVelocity), Axes.V((Vector3d)rig.v.MOI), Axes.V((Vector3d)rig.Torque()));
            c.pitch = -(float)w.x;
            c.roll = -(float)w.y;
            c.yaw = -(float)w.z;
            set = order.push > 0 && rig.thrust > 0 ? Mathf.Clamp01((float)(order.push * rig.v.totalMass / rig.thrust)) : 0;
            c.mainThrottle = set;
            FlightInputHandler.state.mainThrottle = set;
        }

        // ---- words and the panel
        internal string Title()
        {
            if (route != null)
                return "Planning the trip";
            if (on)
                return Words.Title(guide.stage, guide.home, guide.Steering, Name(guide.home ? moon.referenceBody : moon));
            return plan != null ? "Trip to " + To(plan.home) : "";
        }

        internal string Detail()
        {
            double now = Planetarium.GetUniversalTime();
            if (route != null)
                return "This takes a few seconds.";
            if (on)
                return Words.Detail(guide, now);
            if (plan == null || note.Length > 0)
                return note;
            string planet = Name(moon.referenceBody), there = plan.home ? planet : Name(moon);
            return Words.Offer(plan, now, rig.v.totalMass, rig.Fuel(), rig.exhaust, there, planet);
        }

        readonly Desk desk = new Desk();
        bool small;

        public void OnGUI()
        {
            if (!hidden && (on || route != null || plan != null || way != Way.None) && moon != null)
                desk.Show(Fill());
        }

        Board Fill()
        {
            Board b = new Board { skip = warp, small = small, turnSkip = () => warp = !warp, fold = () => small = !small };
            bool home = on ? guide.home : plan != null ? plan.home : way == Way.Home || way == Way.OnHome;
            b.Ends(Name(moon.referenceBody), Name(moon), home);
            b.title = Title();
            if (on)
            {
                b.Flying(guide, Where(rig.v));
                double left = order.free - Planetarium.GetUniversalTime();
                if (!warp && left > 15 && TimeWarp.CurrentRateIndex == 0)
                    b.Key("Skip ahead", false, Skip);
            }
            if (on || route != null)
            {
                if (route != null)
                    b.note = "This takes a few seconds.";
                b.Key("Stop", false, () => End("Trip stopped. The ship is yours."));
                return b;
            }
            if (plan != null && rig.v != null)
            {
                if (b.Planned(plan, Planetarium.GetUniversalTime(), rig.v.totalMass, rig.Fuel(), rig.exhaust))
                    b.Key("Go", true, Go);
                b.Key("Plan again", false, () => Look(false));
                return b;
            }
            Idle(b, Name(home ? moon.referenceBody : moon));
            return b;
        }

        /// Nothing is planned or flying: what it can do, and how the last trip ended.
        void Idle(Board b, string place)
        {
            bool again = way == Way.OnOut || way == Way.OnHome;
            b.title = Offered() ?? "";
            b.note = again ? "Takes over from where the ship is now." : "Flies into a low orbit of " + place + ". Plan first, then decide.";
            if (again)
                b.along = Board.Along(world, Where(FlightGlobals.ActiveVessel), way == Way.OnHome);
            if (note.Length > 0)
                b.Said(note, arrived, again);
            if (Offered() != null)
                b.Key(again ? "Carry on" : "Plan the trip", true, () => Look(false));
        }
    }
}
