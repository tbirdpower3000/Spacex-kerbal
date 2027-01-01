// Automatic Moon landing in KSP. Planner.cs picks the spot and Descent.cs flies; this file reads the game, works the
// controls and draws the small panel. It moves the ship only with its engines, which burn fuel as usual, and turns it with
// the reaction wheels and the engines' own swing. Any flight key hands the ship back.
// Who has the ship is written down in the shared notice, starship-helm/src/Helm.cs: another autopilot that flies it lets go first.
// A HUD can find the static members of Landing by name, as with StarshipRefuel.Docking: Offer, Begin, Stop, On, Title, Detail.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using StarshipHelm;
using UnityEngine;

namespace StarshipMoon
{
    public static class Landing
    {
        internal static Pilot me;

        public static bool On
        {
            get { return me != null && me.on; }
        }

        public static string Title
        {
            get { return me != null ? me.Title() : ""; }
        }

        public static string Detail
        {
            get { return me != null ? me.Detail() : ""; }
        }

        /// The words for a button, or null when there is nothing to offer.
        public static string Offer()
        {
            bool free = me != null && !me.on && me.planner == null && Pilot.Fits(FlightGlobals.ActiveVessel);
            return free ? "Land on " + Pilot.Name(FlightGlobals.ActiveVessel) : null;
        }

        /// Finds a spot and flies there.
        public static void Begin()
        {
            if (Offer() != null)
                me.Look(true);
        }

        /// Stops the landing and goes back to orbit.
        public static void Abort()
        {
            if (me != null)
                me.Back();
        }

        public static void Stop()
        {
            if (me != null)
                me.End("Landing stopped. The ship is yours.");
        }
    }

    /// Everything on the lander that the landing needs to read or work.
    class Rig
    {
        const double G0 = 9.80665;
        public readonly Vessel v;
        public readonly ModuleMoonThrust swap;
        public Engines raptors, small;
        readonly ModuleEnginesFX ring;
        readonly List<ModuleEnginesFX> main = new List<ModuleEnginesFX>();
        readonly List<ModuleMoonLeg> legs = new List<ModuleMoonLeg>();
        readonly List<ITorqueProvider> turners = new List<ITorqueProvider>();
        readonly int parts;

        public Rig(Vessel v)
        {
            this.v = v;
            parts = v.parts.Count;
            foreach (Part p in v.parts)
            {
                if (U.Raptor(p))
                    main.AddRange(p.FindModulesImplementing<ModuleEnginesFX>());
                legs.AddRange(p.FindModulesImplementing<ModuleMoonLeg>());
                foreach (PartModule m in p.Modules)
                    if (m is ITorqueProvider && !(m is ModuleRCS))
                        turners.Add((ITorqueProvider)m);
                if (swap == null)
                    swap = p.FindModuleImplementing<ModuleMoonThrust>();
            }
            if (swap != null)
                ring = swap.part.FindModuleImplementing<ModuleEnginesFX>();
            Weigh();
        }

        public bool Whole
        {
            get { return v != null && v.loaded && swap != null && ring != null && main.Count > 0 && legs.Count > 0 && v.parts.Count == parts; }
        }

        /// The push there is with every engine that can still burn.
        public void Weigh()
        {
            raptors = Sum(main);
            small = ring == null ? new Engines() : Sum(new List<ModuleEnginesFX> { ring });
        }

        static Engines Sum(List<ModuleEnginesFX> list)
        {
            double push = 0, flow = 0;
            foreach (ModuleEnginesFX e in list)
            {
                if (e == null || !e.isEnabled || e.EngineIgnited && e.flameout)
                    continue;
                double f = e.maxThrust * e.thrustPercentage / 100;
                push += f;
                flow += f / (e.atmosphereCurve.Evaluate(0) * G0);
            }
            return new Engines(push, flow > 0 ? push / flow : 1);
        }

        /// Fuel aboard that the engines can use, t.
        public double Fuel()
        {
            double t = 0;
            foreach (Part p in v.parts)
                foreach (PartResource r in p.Resources)
                    if (r.flowState && (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer"))
                        t += r.amount * r.info.density;
            return t;
        }

        /// m from the centre of mass down to the soles.
        public double Feet()
        {
            Transform t = swap.part.transform;
            return swap.feet + Vector3d.Dot(v.CoMD - (Vector3d)t.position, (Vector3d)t.up);
        }

        /// m of air under the soles.
        public double Above(double feet)
        {
            double h = v.radarAltitude;
            RaycastHit hit;
            if (!v.packed && h < 1500 && Physics.Raycast(v.CoM, -v.upAxis, out hit, 2000, 1 << 15))
                h = hit.distance;
            return h - feet;
        }

        public bool LegsDown()
        {
            return legs.TrueForAll(l => l.at >= 1);
        }

        public void Legs(bool down)
        {
            foreach (ModuleMoonLeg l in legs)
                l.down = down;
        }

        /// The turning force there is now, kN m, about the ship's right, nose and back. sure: only the reaction wheels,
        /// because the engines' swing is gone the moment they stop.
        public Vector3 Torque(bool sure)
        {
            Vector3 sum = Vector3.zero, a, b;
            foreach (ITorqueProvider t in turners)
            {
                if (sure && !(t is ModuleReactionWheel))
                    continue;
                t.GetPotentialTorque(out a, out b);
                sum += new Vector3(Most(a.x, b.x), Most(a.y, b.y), Most(a.z, b.z));
            }
            return sum;
        }

        static float Most(float a, float b)
        {
            return Mathf.Max(Mathf.Abs(a), Mathf.Abs(b));
        }

        public List<ModuleEnginesFX> Burning(int which)
        {
            return which == 2 ? new List<ModuleEnginesFX> { ring } : main;
        }

        /// 0 none, 1 Raptors, 2 landing engines. Lights what is needed; an engine at zero throttle burns nothing.
        public void Light(int which)
        {
            if (which == 0)
                return;
            if (swap.on != (which == 2))
                swap.Swap();
            if (which == 2)
            {
                if (!ring.EngineIgnited)
                    ring.Activate();
                return;
            }
            foreach (ModuleEnginesFX e in main)
                if (e != null && !e.EngineIgnited)
                    e.Activate();
        }
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public partial class Pilot : MonoBehaviour
    {
        const string Lock = "StarshipMoonLanding", Me = "Moon landing";
        const float KeyPush = .15f; // of full stick: more than this is the player taking over
        const long Slice = 6; // ms of planning in each picture
        internal bool on;
        internal Planner planner;
        Rig rig;
        Guide guide;
        BurnCheck check;
        Ascent climb; // the way back up, once the landing is stopped with the abort button
        V3 plane; // across the orbit the landing began from
        Plan plan;
        Order order;
        double lat, lon; // degrees, of the spot
        V3 north, zero, east; // the world's own axes when the search began
        bool go, locked, rcsWas, hidden;
        double began; // s, game time when the search began
        float since, set;
        readonly Waits waits = new Waits();
        string note = "";
        Stage was;

        static void Log(string s)
        {
            U.Log("landing: " + s);
        }

        static V3 V(Vector3d a)
        {
            return new V3(a.x, a.y, a.z);
        }

        static Vector3 F(V3 a)
        {
            return new Vector3((float)a.x, (float)a.y, (float)a.z);
        }

        internal static string Name(Vessel v)
        {
            return v.mainBody.GetDisplayName().Replace("^N", "").Replace("The ", "the ");
        }

        public void Awake()
        {
            Landing.me = this;
            Helm.Clock = () => Time.time;
            Helm.Log = Log;
            GameEvents.onHideUI.Add(Hide);
            GameEvents.onShowUI.Add(Show);
        }

        public void OnDestroy()
        {
            if (on)
                Release();
            GameEvents.onHideUI.Remove(Hide);
            GameEvents.onShowUI.Remove(Show);
            if (Landing.me == this)
                Landing.me = null;
        }

        void Hide()
        {
            hidden = true;
        }

        void Show()
        {
            hidden = false;
        }

        /// The lander by itself, in orbit round a world with ground and no air.
        internal static bool Fits(Vessel v)
        {
            return v != null && v.loaded && v.situation == Vessel.Situations.ORBITING && Lander(v);
        }

        static bool Lander(Vessel v)
        {
            if (v.mainBody.atmosphere || !v.mainBody.hasSolidSurface)
                return false;
            bool lander = false;
            foreach (Part p in v.parts)
            {
                if (U.Is(p, "StarshipV3.shipEngine", "StarshipV4.shipEngine") || U.Booster(p))
                    return false;
                lander |= U.Is(p, "StarshipMoon.landerRing", "StarshipV4.landerRing");
            }
            return lander;
        }

        // ---- finding a spot
        internal void Look(bool fly)
        {
            Vessel v = FlightGlobals.ActiveVessel;
            rig = new Rig(v);
            plan = null;
            go = fly;
            note = "";
            if (!rig.Whole)
            {
                note = "Something is missing on the lander.";
                return;
            }
            Moon m = Mapped(v.mainBody);
            CelestialBody b = v.mainBody;
            V3 sun = V((Planetarium.fetch.Sun.position - b.position).normalized);
            began = Planetarium.GetUniversalTime();
            planner = new Planner(m, Read(), Wanted(v), d => V3.Dot(d, sun) > .15);
            Log(string.Format("looking for a spot on {0}, mass {1:F0} t, orbit {2:F0} by {3:F0} m", b.name, v.totalMass, v.orbit.PeA, v.orbit.ApA));
        }

        void Axes(CelestialBody b)
        {
            north = V(b.GetSurfaceNVector(90, 0));
            zero = V(b.GetSurfaceNVector(0, 0));
            east = V(b.GetSurfaceNVector(0, 90));
        }

        /// The world with its hills, as it lies now.
        Moon Mapped(CelestialBody b)
        {
            Axes(b);
            V3 n = north, z = zero, e = east;
            Moon m = World(b);
            m.ground = d => b.TerrainAltitude(Latitude(d, n), Longitude(d, z, e), true);
            return m;
        }

        static Moon World(CelestialBody b)
        {
            double top = b.pqsController == null ? 0 : Math.Max(0, b.pqsController.radiusMax - b.Radius);
            return new Moon { mu = b.gravParameter, radius = b.Radius, spin = V(b.angularVelocity), top = top };
        }

        double Latitude(V3 d)
        {
            return Latitude(d, north);
        }

        double Longitude(V3 d)
        {
            return Longitude(d, zero, east);
        }

        static double Latitude(V3 d, V3 north)
        {
            return Math.Asin(Steer.Limit(V3.Dot(d, north), -1, 1)) * 180 / Math.PI;
        }

        static double Longitude(V3 d, V3 zero, V3 east)
        {
            return Math.Atan2(V3.Dot(d, east), V3.Dot(d, zero)) * 180 / Math.PI;
        }

        /// Where the player's target stands, if it stands on this world.
        static V3 Wanted(Vessel v)
        {
            ITargetable t = FlightGlobals.fetch.VesselTarget;
            Vessel w = t == null ? null : t.GetVessel();
            if (w == null || w == v || w.mainBody != v.mainBody || !w.LandedOrSplashed)
                return new V3(0, 0, 0);
            return V(v.mainBody.GetSurfaceNVector(w.latitude, w.longitude));
        }

        public void Update()
        {
            if (on && climb == null && GameSettings.AbortActionGroup.GetKeyDown())
                Back();
            Choose();
            Weighing();
            if (planner == null)
                return;
            if (rig.v != FlightGlobals.ActiveVessel || !Fits(rig.v))
            {
                planner = null;
                return;
            }
            Stopwatch clock = Stopwatch.StartNew();
            while (!planner.done && clock.ElapsedMilliseconds < Slice)
                planner.Work();
            if (!planner.done)
                return;
            Planner p = planner;
            planner = null;
            note = p.why.Length > 0 && p.best == null ? p.why + "." : "";
            plan = p.best;
            if (plan == null)
            {
                Log("no spot: " + p.why);
                return;
            }
            Place();
            if (go)
                Begin();
        }

        /// The spot's own latitude and longitude, from now on.
        void Place()
        {
            lat = Latitude(plan.site);
            lon = Longitude(plan.site);
            string text = "spot at {0:F4}, {1:F4}, {2:F0} m high, slope {3:F1} deg, {4:F0} t of {5:F0} t, down in {6:F0} s on {7}";
            Log(string.Format(text, lat, lon, plan.siteHeight, plan.slope * 57.3, plan.fuel, rig.Fuel(), plan.takes, rig.v.mainBody.name));
        }

        // ---- start and end
        void Begin()
        {
            if (plan == null || !Fits(rig.v) || !rig.Whole)
                return;
            if (rig.v.packed)
            {
                note = "Stop time warp first.";
                return;
            }
            double left = plan.burnAt - Planetarium.GetUniversalTime();
            if (left < 30)
            {
                Look(true);
                return;
            }
            if (!Mine())
                return;
            guide = new Guide(World(rig.v.mainBody), plan.burnAt, plan.low);
            climb = null;
            plane = V3.Cross(V(rig.v.CoMD - rig.v.mainBody.position), V(rig.v.obt_velocity));
            Take();
            Log("start");
            string spot = "Landing: the spot has a slope of {0:F0} degrees. It should take {1:F0} t of the {2:F0} t of fuel.";
            Note(string.Format(spot, plan.slope * 57.3, plan.fuel, rig.Fuel()));
            Note("Turning against the way it flies, so the engines can lower the orbit in " + Long(left) + ".");
        }

        /// Asks for the ship. Whatever autopilot had it lets go now.
        bool Mine()
        {
            string no = Helm.Take(new Notice { name = Me, ship = rig.v.id, doing = "Getting ready", stop = Lose });
            note = no ?? note;
            return no == null;
        }

        static void Note(string text)
        {
            Helm.Say(Me, Planetarium.GetUniversalTime(), text);
        }

        void Lose(string why)
        {
            End("Landing stopped: " + why);
        }

        bool Skippable
        {
            get { return on && order.burn > Helm.Early + 15 && TimeWarp.CurrentRateIndex == 0 && !waits.pressed; }
        }

        /// What the display and the other autopilots are told at every step.
        void Tell(Ship s)
        {
            bool firm = climb != null ? climb.way != Way.Coast : guide.stage > Stage.Coast;
            double next = order.burn > 0 ? s.time + order.burn : -1;
            Notice n = new Notice { name = Me, ship = rig.v.id, doing = Title(), detail = Detail(), next = next, burn = next > 0, firm = firm, stop = Lose };
            if (Skippable)
                n.skip = waits.Press;
            Helm.Tell(n);
        }

        /// From here on this flies the ship.
        void Take()
        {
            Forget();
            check = new BurnCheck();
            on = true;
            since = Time.time;
            was = Stage.Wait;
            waits.Clear();
            note = "";
            set = 0;
            FlightInputHandler.state.mainThrottle = 0;
            rcsWas = rig.v.ActionGroups[KSPActionGroup.RCS];
            rig.v.ActionGroups.SetGroup(KSPActionGroup.SAS, false);
            rig.v.ActionGroups.SetGroup(KSPActionGroup.RCS, false);
            rig.v.OnPreAutopilotUpdate += Touch;
            rig.v.OnFlyByWire += Fly;
        }

        void Check(Ship s)
        {
            int e = order.engines;
            double most = e == 2 ? s.small.thrust : s.raptors.thrust;
            string line = check.Step(s.time, s.fuel, e, order.throttle, most, rig.Burning(e), guide.meter.Share(e));
            if (line != null)
                Log(line);
        }

        // ---- back to orbit
        /// t of fuel to get back to orbit from here, with a fifth to spare.
        double Needed()
        {
            return Ascent.Need(World(rig.v.mainBody), Read()) * 1.2;
        }

        internal void Back()
        {
            if (!on || climb != null)
                return;
            if (guide.stage == Stage.Wait)
            {
                End("Landing stopped. You are still in orbit, and the ship is yours.");
                return;
            }
            Ship s = Read();
            double need = Needed();
            if (need > s.fuel * 1.2)
            {
                ScreenMessages.PostScreenMessage("Not enough fuel to go back to orbit. The landing goes on.", 6f);
                return;
            }
            Moon m = Mapped(rig.v.mainBody);
            climb = new Ascent(m, plane, guide.meter, guide.weak);
            Note(string.Format("Going back to orbit: about {0:F0} t of the {1:F0} t of fuel.", need, s.fuel));
            Log(string.Format("abort in {0}: {1:F0} m up, {2:F1} m/s down, {3:F1} along, fuel {4:F0} t, needs up to {5:F0} t, highest ground {6:F0} m",
                guide.stage, guide.high, guide.down, guide.along, s.fuel, need, m.top));
        }

        void Climb(Ship s)
        {
            Way before = climb.way;
            order = climb.Step(s);
            if (s.above > 200)
                rig.Legs(false);
            if (climb.way != before)
            {
                string text = "back up, {0}: {1:F0} m over the ground, orbit {2:F0} by {3:F0} m, fuel {4:F0} t, refused {5} readings";
                Log(string.Format(text, climb.way, s.above, climb.low, climb.high, s.fuel, climb.refused));
                if (climb.way == Way.Coast)
                    Note("High enough: the path tops out at " + Far(climb.high) + ". Engines off until the top.");
                else if (climb.way == Way.Round)
                    Note("At the top: burning sideways to make the orbit round, or it would fall back.");
            }
            if (climb.way == Way.Orbit)
                End("Back in orbit, " + Far(climb.low) + " by " + Far(climb.high) + ", with " + s.fuel.ToString("F0") + " t of fuel left.");
            else if (climb.way == Way.Failed)
                End("The way back to orbit stopped: " + climb.why + ". The ship is yours.");
            else if (s.fuel < .1)
                End("Out of fuel. The ship is yours.");
            else
                Wait(s);
        }

        void Release()
        {
            on = false;
            plan = null;
            Forget();
            Hold(false);
            Helm.Leave(Me);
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
            planner = null;
            if (!on)
                return;
            Release();
            if (TimeWarp.CurrentRateIndex > 0)
                TimeWarp.SetRate(0, false);
            note = why;
            Log("end: " + why);
            Note(why);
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
        Ship Read()
        {
            Vessel v = rig.v;
            CelestialBody b = v.mainBody;
            double feet = rig.Feet();
            Vector3 torque = rig.Torque(true), inertia = v.MOI;
            return new Ship
            {
                time = Planetarium.GetUniversalTime(),
                r = V(v.CoMD - b.position),
                v = V(v.obt_velocity),
                nose = V((Vector3d)rig.swap.part.transform.up),
                site = plan == null ? V(v.CoMD - b.position) : V(b.GetSurfaceNVector(lat, lon)) * (b.Radius + plan.siteHeight),
                mass = v.totalMass,
                fuel = rig.Fuel(),
                feet = feet,
                above = rig.Above(feet),
                quick = Math.Min(torque.x / Math.Max(1, inertia.x), torque.z / Math.Max(1, inertia.z)),
                legsDown = rig.LegsDown(),
                standing = v.Landed,
                raptors = rig.raptors,
                small = rig.small,
            };
        }

        public void FixedUpdate()
        {
            if (!on)
                return;
            if (!rig.Whole || rig.v != FlightGlobals.ActiveVessel)
            {
                End("Landing stopped: the ship has changed.");
                return;
            }
            rig.Weigh();
            Ship s = Read();
            Check(s);
            if (climb != null)
            {
                Climb(s);
                return;
            }
            order = guide.Step(s, TimeWarp.fixedDeltaTime);
            if (order.legs && !s.legsDown)
                rig.Legs(true);
            if (guide.stage != was)
                Changed(s);
            if (guide.stage == Stage.Failed)
                End("Landing stopped: " + guide.why + ". The ship is yours.");
            else if (guide.stage == Stage.Down)
                End("Landed on " + Name(rig.v) + " with " + s.fuel.ToString("F0") + " t of fuel left.");
            else if (s.fuel < .1)
                End("Out of fuel. The ship is yours.");
            else
                Wait(s);
        }

        /// What begins now and why, for the list the player can open.
        string Reason()
        {
            string where = Far(guide.high) + " up, " + Far(guide.off) + " to go";
            switch (guide.stage)
            {
                case Stage.Lower:
                    return "Burning to lower the orbit, so that it passes close over the ground near the spot.";
                case Stage.Coast:
                    return "The orbit is low enough. Coasting down and turning to brake.";
                case Stage.Brake:
                    return "Braking now: " + where + " at " + guide.along.ToString("F0") + " m/s. That is the distance the engines need.";
                case Stage.Descend:
                    return "Slow enough to come down upright: " + where + ", " + guide.down.ToString("F0") + " m/s down.";
                case Stage.Final:
                    return guide.weak ? "The landing engines push too little, so the Raptors land it."
                        : "Changing to the landing engines, " + Far(guide.high) + " up, so the Raptors don't blow up dust and rocks.";
                default:
                    return "";
            }
        }

        void Changed(Ship s)
        {
            was = guide.stage;
            string reason = Reason();
            if (reason.Length > 0)
                Note(reason);
            string text = "{0}: {1:F0} m up, {2:F0} m to go, {3:F1} m/s down, {4:F1} along, {5:F0} t, fuel {6:F0} t, refused {7} bad readings and {8} heights";
            Log(string.Format(text, was,
                guide.high, guide.off, guide.down, guide.along, s.mass, s.fuel, guide.refused, guide.jumps));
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

        void Wait(Ship s)
        {
            Tell(s);
            if (order.engines != 0)
                waits.Burning();
            bool busy = order.wait <= 0;
            Hold(busy);
            int rate = TimeWarp.CurrentRateIndex;
            if (busy && rate > 0)
            {
                TimeWarp.SetRate(0, rig.v.packed);
                return;
            }
            // slow down in time, also when the player warps
            if (rate > 0 && order.wait < TimeWarp.CurrentRate * .5)
                TimeWarp.SetRate(rate - 1, true, false);
            else if (waits.Go(s.time, s.time + order.wait, Time.realtimeSinceStartup, rate, AutoWarp.On))
                TimeWarp.fetch.WarpTo(s.time + order.wait);
        }

        void Fly(FlightCtrlState c)
        {
            if (!on || rig.v == null || rig.v.packed || rig.v != FlightGlobals.ActiveVessel)
                return;
            rig.Light(order.engines);
            Transform t = rig.v.ReferenceTransform;
            V3 nose = V((Vector3d)rig.swap.part.transform.up), x = V3.Cross(nose, order.nose);
            double angle = nose.Angle(order.nose);
            // pointing exactly backwards: any way round will do
            V3 turn = x.Mag > 1e-6 ? x.Unit * angle : V((Vector3d)t.right) * angle;
            Vector3 e = t.InverseTransformDirection(F(turn)), w = rig.v.angularVelocity, i = rig.v.MOI;
            Vector3 torque = rig.Torque(false), sure = rig.Torque(true);
            c.pitch = -(float)Steer.Axis(e.x, w.x, i.x, torque.x, sure.x);
            c.roll = -(float)Steer.Axis(0, w.y, i.y, torque.y, sure.y);
            c.yaw = -(float)Steer.Axis(e.z, w.z, i.z, torque.z, sure.z);
            set = order.engines == 0 ? 0 : (float)order.throttle;
            c.mainThrottle = set;
            FlightInputHandler.state.mainThrottle = set;
        }

        // ---- words and the panel
        internal string Title()
        {
            if (planner != null)
                return "Looking for flat ground";
            if (!on)
                return plan != null ? "Landing spot found" : "";
            return climb != null ? "Going back to orbit" : guide.weak ? "Landing on the Raptors" : Doing(guide.stage);
        }

        static string Doing(Stage stage)
        {
            switch (stage)
            {
                case Stage.Wait:
                    return "Waiting for the first burn";
                case Stage.Lower:
                    return "Lowering the orbit";
                case Stage.Coast:
                    return "Coasting down";
                case Stage.Brake:
                    return "Braking";
                case Stage.Descend:
                    return "Coming down";
                default:
                    return "On the landing engines";
            }
        }

        internal string Detail()
        {
            if (planner != null)
                return "This takes a few seconds.";
            if (!on)
                return plan != null ? Offered() : note;
            if (climb != null)
                return Upward() + "Any flight key gives you the ship.";
            string s = guide.stage == Stage.Wait || guide.stage == Stage.Coast ? Until() : "";
            if (guide.stage != Stage.Wait && guide.stage != Stage.Lower)
                s += Far(guide.high) + " up, " + Far(guide.off) + " to go, "
                    + guide.down.ToString("F1") + " m/s down, " + guide.along.ToString("F0") + " m/s along. ";
            return s + Pushing() + "Any flight key gives you the ship.";
        }

        string Until()
        {
            return (order.wait <= 0 && order.burn > Helm.Early ? "Turning for the burn first. " : "") + Long(order.burn) + " until the engines start. ";
        }

        /// Said only when the engines push clearly less than they should.
        string Pushing()
        {
            double share = guide.meter.Share(order.engines);
            return share < .93 ? "The engines give only " + (share * 100).ToString("F0") + " % of their push. " : "";
        }

        string Upward()
        {
            string s = climb.way == Way.Coast ? Until() : "";
            return s + (climb.high > 0 ? "The path now tops out at " + Far(climb.high) + ". " : "");
        }

        /// Is enough left to climb back to orbit after burning this much, t?
        bool Returns(double fuel)
        {
            double g = Math.Sqrt(rig.v.mainBody.gravParameter / rig.v.mainBody.Radius), landed = rig.v.totalMass - fuel;
            return rig.Fuel() - fuel > landed * (1 - Math.Exp(-1.12 * g / rig.raptors.exhaust)) * 1.1;
        }

        string Offered()
        {
            double have = rig.Fuel();
            string back = Returns(plan.fuel) ? "Enough is left to climb back to a low orbit." : "Not enough is left to climb back to orbit.";
            string text = "Slope {0:F0} degrees, down in {1}. It takes about {2:F0} t of your {3:F0} t of fuel. {4}";
            return string.Format(text, plan.slope * 57.3, Long(began + plan.takes - Planetarium.GetUniversalTime()), plan.fuel, have, back);
        }

        static string Long(double s)
        {
            return s < 90 ? Math.Max(0, s).ToString("F0") + " s" : (s / 60).ToString("F0") + " min";
        }

        static string Far(double m)
        {
            return Math.Abs(m) < 5000 ? m.ToString("F0") + " m" : (m / 1000).ToString("F1") + " km";
        }

        const string Help = "Finds flat ground under your orbit and lands there. Set a landed ship as your target to come down near it.";
        Rect box = new Rect(-1, 0, 330, 0);

        public void OnGUI()
        {
            bool stands = !on && Stands(FlightGlobals.ActiveVessel);
            if (hidden || !on && planner == null && !stands && !Fits(FlightGlobals.ActiveVessel))
                return;
            GUI.skin = HighLogic.Skin;
            Marks();
            if (box.x < 0)
                box = new Rect(Screen.width - 420, Screen.height * .3f, 330, 0);
            box = GUILayout.Window(0x4C414E44, box, Draw, stands || climb != null && on ? "Back to orbit" : "Automatic landing");
            box.x = Mathf.Clamp(box.x, 0, Screen.width - box.width);
            box.y = Mathf.Clamp(box.y, 0, Screen.height - 60);
        }

        void Draw(int id)
        {
            if (!on && Stands(FlightGlobals.ActiveVessel))
            {
                if (note.Length > 0)
                    GUILayout.Label("<b>" + note + "</b>");
                GUILayout.Label(Standing());
                Buttons();
                GUI.DragWindow();
                return;
            }
            string title = Title();
            if (title.Length > 0)
                GUILayout.Label("<b>" + title + "</b>");
            string detail = Detail();
            GUILayout.Label(detail.Length > 0 ? detail : Help);
            Spot();
            Keys();
            GUI.DragWindow();
        }

        void Abort()
        {
            if (!on || climb != null || guide.stage == Stage.Wait)
                return;
            double need = Needed(), have = rig.Fuel();
            GUI.enabled = need <= have * 1.2;
            string amount = "about " + need.ToString("F0") + " t of " + have.ToString("F0") + " t";
            string cost = need > have * 1.2 ? "not enough fuel" : need > have ? "fuel is tight" : amount;
            if (GUILayout.Button("Abort: back to orbit (" + cost + ")"))
                Back();
            GUI.enabled = true;
        }

        /// The switch, which is the flight display's too. Turned on in the middle of a wait it skips the rest of it.
        void Turn(bool to)
        {
            AutoWarp.On = to;
            waits.Clear();
        }

        void Keys()
        {
            bool auto = AutoWarp.On, to = GUILayout.Toggle(auto, " Skip the waits with time warp");
            if (to != auto)
                Turn(to);
            if (Skippable && GUILayout.Button("Skip to the burn"))
                waits.Press();
            if (on || planner != null)
            {
                Abort();
                if (GUILayout.Button("Stop"))
                    End("Landing stopped. The ship is yours.");
                return;
            }
            if (plan != null && GUILayout.Button("Land there"))
                Begin();
            if (GUILayout.Button(plan != null ? "Find another spot" : "Find a landing spot"))
                Look(false);
        }
    }
}
