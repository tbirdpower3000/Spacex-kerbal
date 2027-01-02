// The part of the trip's autopilot that runs in KSP at every step: who may fly, start and end, time warp, steering and the panel.
using System;
using System.Diagnostics;
using StarshipHelm;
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
        OnDips, // home already, going round and round through the air
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Pilot : MonoBehaviour
    {
        const string Lock = "StarshipTrip", Me = "Moon trip";
        const float KeyPush = .15f; // of full stick: more than this is the player taking over
        const long Slice = 6; // ms of planning in each picture
        internal bool on;
        internal Route route;
        Search search; // finds the plan on another core; null in plain KSP, where it is quick
        readonly Parked parked = new Parked();
        Rig rig;
        Guide guide;
        Plan plan;
        Order order;
        World world;
        CelestialBody moon;
        double zero; // s, game time the axes are laid out for
        Shield shield; // null: no tiles, so it brakes on its engines
        static bool dips = true; // the player's switch for braking in the air
        static bool past; // the player's switch for a flyby, for a trip that hasn't begun
        static Done done; // the ship whose trip home ended in orbit: if it falls into the air after that, it is landing, not between dips
        static string pastShip; // the id of the ship that is on a flyby, kept in a file because a loaded game doesn't know. null: not read yet
        static Ear ear; // the Rust sums and GMAT listening along; null: switched off, or nothing planned yet
        bool heavy; // the nose is too heavy for the flaps
        double skin; // K, of the hottest part
        bool go, locked, rcsWas, hidden, arrived, landing;
        float since, set, looked = -9;
        readonly Waits waits = new Waits();
        string note = "";
        Way way;
        Stage was;

        static void Log(string s)
        {
            UnityEngine.Debug.Log("[StarshipTrip] " + s);
        }

        internal static ConfigNode Settings()
        {
            string file = KSPUtil.ApplicationRootPath + "GameData/StarshipTrip/PluginData/listen.cfg";
            return System.IO.File.Exists(file) ? ConfigNode.Load(file) : null;
        }

        /// Settings in GameData/StarshipTrip/PluginData/listen.cfg, which needn't be there: listen = false, gmat = <its console program>,
        /// and gravity = one or all (Sums.cs).
        static Ear Listen()
        {
            string data = KSPUtil.ApplicationRootPath + "GameData/", mine = data + "StarshipTrip/PluginData/", gmat = "";
            bool listen = true;
            ConfigNode c = Settings();
            if (c != null)
            {
                c.TryGetValue("listen", ref listen);
                c.TryGetValue("gmat", ref gmat);
            }
            return listen ? new Ear(data + "StarshipCore/PluginData/flight_core.native", gmat, mine + "gmat") : null;
        }

        void Tell(Route done)
        {
            if (world.moon.real != null)
                return; // they work with one world at a time, so they would only find fault with a right plan
            ear = ear ?? Listen();
            if (ear != null)
                ear.Hear(world, done.From, done.best, Offer(way));
        }

        void Hears()
        {
            string s = ear != null ? ear.Say() : null;
            if (s != null)
                UnityEngine.Debug.Log(s);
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
            Helm.Clock = () => Time.time;
            Helm.Log = Log;
            GameEvents.onHideUI.Add(Hide);
            GameEvents.onShowUI.Add(Show);
        }

        public void OnDestroy()
        {
            if (on)
                Release();
            Quit();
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
        /// In space, or between two dips: KSP calls that flying or suborbital.
        static bool High(Vessel v)
        {
            if (v.situation == Vessel.Situations.ORBITING || v.situation == Vessel.Situations.ESCAPING)
                return true;
            double air = v.mainBody.atmosphereDepth;
            bool up = v.situation == Vessel.Situations.FLYING || v.situation == Vessel.Situations.SUB_ORBITAL;
            return up && v.mainBody.atmosphere && v.altitude > .3 * air && v.orbit.ApA > air && v.orbit.PeA > .3 * air;
        }

        /// A Starship by itself in space, with its booster gone and nothing docked.
        static bool Fits(Vessel v)
        {
            if (v == null || !v.loaded || !High(v))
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

        static double Orbit(CelestialBody p)
        {
            return 1.45 * (p.atmosphere ? p.atmosphereDepth : 2e4); // 101 km at Kerbin, 203 km at the real Earth
        }

        /// How it brakes at home: in the air with a belly, else on the engines.
        void Brakes()
        {
            CelestialBody p = moon.referenceBody;
            heavy = shield != null && shield.At(moon) && !shield.Balanced; // what is aboard in a low orbit at home is burnt by then
            world.Use(dips && shield != null && !heavy ? shield.On(p, new Axes(moon, zero)) : null, Orbit(p));
        }

        static World Make(CelestialBody moon, double t0)
        {
            CelestialBody p = moon.referenceBody;
            Axes a = new Axes(moon, t0);
            double air = p.atmosphere ? p.atmosphereDepth : 2e4;
            return new World
            {
                mu = p.gravParameter,
                radius = p.Radius,
                floor = air + 5000,
                park = Orbit(p),
                axis = a.In(Gravity.Spin(p)).Unit,
                tilt = (p.Radius > World.Big ? 26.5 : 5.5) * Math.PI / 180, // Starbase's latitude and a bit, so Fly home can reach it
                moon = new Moon
                {
                    mu = moon.gravParameter,
                    radius = moon.Radius,
                    edge = moon.sphereOfInfluence,
                    low = moon.Radius < 1e6 ? 2e4 : 1e5,
                    pass = Moon.Pass(moon.Radius),
                    r0 = a.In(moon.orbit.getRelativePositionAtUT(t0).xzy),
                    v0 = a.In(moon.orbit.getOrbitalVelocityAtUT(t0).xzy),
                    t0 = t0,
                    real = Gravity.Sky(moon, a, t0),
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
            shield = Shield.Of(v);
            Brakes();
            way = Judge(world, Where(v));
            if (Others.Landing() || way == Way.OnDips && done.Is(v.id, zero))
                way = Way.None; // the other autopilot, or the player, is landing it
        }

        static Way AtMoon(World w, State s, double low, double high)
        {
            if (high < w.moon.edge * .5)
                return low > w.moon.radius + 5000 ? Way.Home : Way.None;
            return V3.Dot(s.r, s.v) < 0 ? Way.OnOut : Way.OnHome;
        }

        static Way Judge(World w, State s)
        {
            double half = Conic.Half(s.atMoon ? w.moon.mu : w.mu, s.r, s.v), low = Orbits.Low(s.atMoon ? w.moon.mu : w.mu, s.r, s.v);
            double high = half > 0 ? 2 * half - low : 1e99;
            if (s.atMoon)
                return AtMoon(w, s, low, high);
            if (w.belly != null && w.belly.Amid(low - w.radius, high - w.radius))
                return Way.OnDips;
            if (high < w.moon.r0.Mag * .2)
                return low > w.radius + w.floor - 5000 ? Way.Out : Way.None;
            State p;
            if (Path.Enter(w, s, Orbits.Period(w.mu, w.moon.r0, w.moon.v0) * .6, out p))
                return Way.OnOut;
            return low < w.radius + 4 * w.park && high < 1.5 * w.moon.r0.Mag ? Way.OnHome : Way.None;
        }

        // ---- past the moon without stopping
        static string PastFile
        {
            get { return KSPUtil.ApplicationRootPath + "GameData/StarshipTrip/PluginData/flyby.cfg"; }
        }

        /// Whether this ship's trip is a flyby: its own when it is on its way, else what the switch says.
        bool Past(Vessel v)
        {
            if (way != Way.OnOut || v == null)
                return way == Way.Out && past;
            if (pastShip == null)
            {
                ConfigNode c = System.IO.File.Exists(PastFile) ? ConfigNode.Load(PastFile) : null;
                pastShip = (c != null ? c.GetValue("ship") : null) ?? "";
            }
            return pastShip == v.id.ToString();
        }

        /// Writes down whether this ship stops at the moon. Without the file a loaded game takes the trip for one that stops.
        static void Remember(Vessel v, bool flyby)
        {
            pastShip = flyby ? v.id.ToString() : "";
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PastFile));
                ConfigNode c = new ConfigNode();
                c.AddValue("ship", pastShip);
                c.Save(PastFile);
            }
            catch (System.IO.IOException e)
            {
                Log("the flyby wasn't written down: " + e.Message);
            }
            catch (UnauthorizedAccessException e)
            {
                Log("the flyby wasn't written down: " + e.Message);
            }
        }

        /// The switch for a flyby. A plan that stands is made again.
        void TurnPast()
        {
            Vessel v = FlightGlobals.ActiveVessel;
            if (way == Way.OnOut)
                Remember(v, !Past(v));
            else
                past = !past;
            if (plan != null)
                Look(false);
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
                    return past ? "Fly past " + To(false) + " and home" : "Fly to " + To(false);
                case Way.Home:
                    return "Fly back to " + To(true);
                case Way.OnOut:
                    return (Past(FlightGlobals.ActiveVessel) ? "Carry on past " : "Carry on to ") + To(false);
                case Way.OnHome:
                case Way.OnDips:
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
            arrived = landing = false;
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
            if (way == Way.OnOut || way == Way.OnHome || way == Way.OnDips)
            {
                Begin(new Guide(world, way != Way.OnOut, way == Way.OnDips, Past(v)));
                return;
            }
            rig.Weigh();
            route = new Route(world, Read(), past);
            Log(string.Format("planning: {0} from {1}, mass {2:F0} t, orbit {3:F0} by {4:F0} m",
                way == Way.Out && past ? "past the moon" : Offer(way), v.mainBody.name, v.totalMass, v.orbit.PeA, v.orbit.ApA));
        }

        static string Offer(Way w)
        {
            return w == Way.Home ? "home" : "to the moon";
        }

        public void Update()
        {
            Hears();
            if (route != null)
                Plans();
            else if (search != null)
                Quit();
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
                if (way != Way.None && !(FlightGlobals.ActiveVessel.ctrlState.mainThrottle > 0))
                    parked.Look(FlightGlobals.ActiveVessel, world, moon, zero);
            }
        }

        /// Forgets a search that nobody waits for any more.
        void Quit()
        {
            if (search != null)
                search.Stop();
            search = null;
        }

        /// Goes on with the search. True when it is over.
        bool Found()
        {
            if (world.moon.real == null)
            {
                Stopwatch clock = Stopwatch.StartNew();
                while (!route.done && clock.ElapsedMilliseconds < Slice)
                    route.Work();
                return route.done;
            }
            if (search == null || search.Of != route)
            {
                Quit();
                search = new Search(route);
            }
            if (!search.Ready)
                return false;
            if (search.Broke.Length > 0)
            {
                Log("the search broke: " + search.Broke);
                route.Drop("The search for a trip failed");
            }
            search = null;
            return true;
        }

        void Plans()
        {
            if (rig.v != FlightGlobals.ActiveVessel || !Fits(rig.v))
            {
                route = null;
                Quit();
                return;
            }
            if (!Found())
                return;
            plan = route.best;
            if (plan != null)
                Tell(route);
            note = plan == null ? route.why + "." : "";
            route = null;
            if (plan == null)
            {
                Finish("no plan: " + note);
                return;
            }
            Log(string.Format("plan: burn {0:F1} m/s in {1:F0} s, brake {2:F1} m/s, there in {3:F0} s, fuel {4:F0} t",
                plan.burn, plan.at - Planetarium.GetUniversalTime(), plan.brake, plan.arrive - Planetarium.GetUniversalTime(), rig.Fuel()));
            Note(string.Format("Planned the burn: {0:F0} m/s, in {1}. It is the cheapest way found.", plan.burn,
                Words.Long(plan.at - Planetarium.GetUniversalTime())));
            if (plan.swing)
                Log(string.Format("flyby: past the moon in {0:F0} s at {1:F0} m", plan.pass - Planetarium.GetUniversalTime(), plan.passHeight));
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
            if (plan.at - Guide.Ahead(Read(), plan.burn) - Planetarium.GetUniversalTime() < 60)
            {
                Look(true); // it was left standing too long
                return;
            }
            Begin(new Guide(world, plan));
        }

        // ---- start and end
        static void Note(string text)
        {
            Helm.Say(Me, Planetarium.GetUniversalTime(), text);
        }

        void Lose(string why)
        {
            End("Trip stopped: " + why);
        }

        /// The next thing it waits for is an engine burn.
        bool BurnNext
        {
            get
            {
                if (guide.stage == Stage.Dips)
                    return guide.down != null && (guide.down.Phase == StarshipAutopilot.Dip.Arrive || guide.down.Phase == StarshipAutopilot.Dip.Out);
                return guide.stage == Stage.Wait || guide.stage == Stage.Fix || guide.stage == Stage.Brake;
            }
        }

        bool Skippable
        {
            get
            {
                double now = Planetarium.GetUniversalTime(), until = BurnNext ? guide.next - Helm.Early : order.free;
                return on && order.push <= 0 && until > now + 15 && TimeWarp.CurrentRateIndex == 0 && !waits.pressed;
            }
        }

        /// What the display and the other autopilots are told at every step.
        void Tell(double now)
        {
            bool waiting = order.push <= 0 && guide.next > now && guide.next < 1e98;
            Notice n = new Notice { name = Me, ship = rig.v.id, doing = Title(), detail = Detail(), stop = Lose };
            n.next = waiting ? guide.next : -1;
            n.burn = waiting && BurnNext;
            if (Skippable)
                n.skip = waits.Press;
            Helm.Tell(n);
        }

        void Begin(Guide g)
        {
            string no = Helm.Take(new Notice { name = Me, ship = rig.v.id, doing = "Getting ready", stop = Lose });
            if (no != null)
            {
                note = no;
                return;
            }
            g.Say = Note;
            guide = g;
            plan = null;
            done = new Done();
            swung = !g.swing;
            if (!g.home)
                Remember(rig.v, g.swing);
            on = true;
            order = new Order();
            since = Time.time;
            was = g.stage;
            waits.Clear();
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
            on = resting = false;
            Hold(false);
            Helm.Leave(Me);
            FlightInputHandler.state.mainThrottle = 0;
            if (rig.v == null)
                return;
            rig.v.OnPreAutopilotUpdate -= Touch;
            rig.v.OnFlyByWire -= Fly;
            rig.Ready();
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
            if (fast)
                TimeWarp.fetch.Mode = TimeWarp.Modes.HIGH;
            fast = false;
            Sort(FlightGlobals.ActiveVessel); // now, or the next look would find a new way and wipe the note
            note = why;
            looked = Time.realtimeSinceStartup;
            Finish(why);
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
        V3 Nose()
        {
            return new Axes(moon, zero).In(shield != null ? shield.Nose : (Vector3d)rig.v.ReferenceTransform.up);
        }

        Reading Read()
        {
            Reading a = new Reading { s = Where(rig.v), nose = Nose(), mass = rig.v.totalMass, fuel = rig.Fuel(), thrust = rig.thrust, exhaust = rig.exhaust };
            a.spins = Planetarium.FrameIsRotating();
            a.rails = rig.v.packed;
            if (shield == null)
                return a;
            a.belly = new Axes(moon, zero).In(shield.Belly);
            a.hot = shield.Hot(out skin);
            a.slow = rig.v.packed ? 0 : rig.v.geeForce * 9.80665; // what the ship feels: in a dip with the engines off that is the air
            return a;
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
            if (guide.stage == Stage.Dips)
                Others.Quiet();
            rig.Weigh();
            Reading a = Read();
            order = guide.Step(a, TimeWarp.fixedDeltaTime);
            if (!swung && !guide.swing)
                Swung(a);
            if (guide.stage != was)
                Changed(a);
            Dipped(a);
            if (guide.stage == Stage.Failed)
                End("Trip stopped: " + guide.why + ". The ship is yours.");
            else if (guide.stage == Stage.There)
                Arrive(a.s.t, a.fuel);
            else if (a.fuel < .1)
                End("Out of fuel. The ship is yours.");
            else
                Wait(a.s.t);
        }

        /// In orbit, there or at home.
        void Arrive(double now, double fuel)
        {
            arrived = true;
            landing = guide.home && Others.CanFlyHome;
            if (guide.home)
                done = new Done(rig.v.id, now);
            double over = landing ? Others.TooHeavy(rig.v, fuel, fuel) : 0;
            End(string.Format("In orbit round {0}, {1:F0} by {2:F0} km, with {3:F0} t of fuel left.{4}", Name(rig.v.mainBody),
                rig.v.orbit.PeA / 1000, rig.v.orbit.ApA / 1000, fuel, landing && over <= 0 ? " Fly home can take it from here." : ""));
            if (over <= 0)
                return;
            Note(Words.Burn(over));
            Log("too heavy for Fly home by " + Words.Num(over, "F1") + " t");
        }

        bool swung; // no flyby, or the moon is passed already

        /// The moon is passed, so now it is a trip home: look again whether the flaps can hold the ship with the fuel it still has.
        void Swung(Reading a)
        {
            swung = true;
            Brakes();
            Log(string.Format("past the moon: {0:F0} m over the ground, mass {1:F1} t, fuel {2:F1} t, {3}", guide.passHeight, a.mass, a.fuel,
                world.belly != null ? "home by dips" : "home on the engines"));
        }

        void Changed(Reading a)
        {
            was = guide.stage;
            Log(string.Format("{0}: {1:F1} m/s to go, {2:F1} burnt, low point {3:F0} m in {4:F0} s, mass {5:F1} t, fuel {6:F1} t, refused {7} bad readings",
                guide.swing ? was + " (flyby)" : was.ToString(), guide.left, guide.spent, guide.low, guide.arrive - a.s.t, a.mass, a.fuel, guide.refused));
        }

        StarshipAutopilot.Dip step;
        double told;

        /// One line in the log for each part of each dip, and every 10 s in the air: this is what gets compared with the test flights.
        void Dipped(Reading a)
        {
            Down d = guide.down;
            if (guide.stage != Stage.Dips || d == null || rig.v.packed || d.Phase == step && (!d.inAir || a.s.t < told))
                return;
            if (d.Phase != step)
                Note(Words.Dipping(d));
            step = d.Phase;
            told = a.s.t + 10;
            Log(string.Format("dip {0} {1}{2}: height {3:F0} m, far end {4:F0}, near end {5:F0}, feels {6:F2} m/s2, drag x{7:F2}, heat plan {8:F1}, "
                + "hottest {9:F0} % at {10:F0} K, off {11:F1} deg, air took {12:F0} m/s, engines {13:F0}, fuel {14:F1} t",
                d.Count + 1, step, d.Climbing ? " climbing out" : "", a.s.r.Mag - world.radius, d.high, d.low, a.slow, d.Drag, d.Heat,
                a.hot * 100, skin, a.nose.Angle(order.aim) * 57.3, d.Taken, guide.spent, a.fuel));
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
            Tell(now);
            if (order.push > 0)
                waits.Burning();
            if (order.brisk || fast)
            {
                Brisk(order.brisk);
                return;
            }
            double left = order.free - now;
            bool busy = order.free <= 0 || left <= 0;
            Hold(busy);
            int rate = TimeWarp.CurrentRateIndex;
            if (busy)
            {
                Stay(now, rate);
                return;
            }
            ending = order.free;
            Settle(rate);
            // slow down in time, also when the player warps
            if (rate > 0 && left < TimeWarp.CurrentRate * .5)
                TimeWarp.SetRate(rate - 1, true, false);
            else if (Calm && waits.Go(now, order.free, Time.realtimeSinceStartup, rate, AutoWarp.On))
            {
                resting = true;
                slowly = Time.time;
                TimeWarp.fetch.WarpTo(order.free);
            }
        }

        /// There is work to do: normal time.
        void Stay(double now, int rate)
        {
            resting = false;
            if (rate > 0)
            {
                Log(string.Format("out of time warp: {0}, {1:F0} s {2} its end, refused {3} readings so far", was, Math.Abs(ending - now),
                    now > ending ? "after" : "before", guide.refused));
                TimeWarp.SetRate(0, rig.v.packed);
            }
        }

        // KSP doesn't run time fast for a ship that feels a push, and its own steering and pumping count as one. So the ship comes to rest
        // first, and is left alone while time speeds up.
        const float Still = 1, Enough = 30; // s it has to be at rest, and the longest it waits for that
        bool resting; // no steering and no pumping
        double ending; // s, when the last wait was to end
        float moved = -9, restless = -9, slowly;

        bool Calm
        {
            get { return rig.v.packed || Time.time > moved + Still || Time.time > restless + Enough; }
        }

        void Settle(int rate)
        {
            if (rig.v.packed || rate > 0)
                slowly = Time.time;
            else if (rig.v.geeForce > .05 || rig.v.angularVelocity.magnitude > .01f)
                moved = Time.time;
            if (rig.v.packed || Time.time > moved + Still)
                restless = Time.time;
            if (Time.time > slowly + 4) // the player has stopped it, or KSP wouldn't: hold the ship again
                resting = false;
        }

        bool fast; // the quick time in the air was our doing

        /// In the air KSP runs time at most 4 times as fast, and it still works out every push on the ship. Back to normal as soon as
        /// the ship isn't where it should point.
        void Brisk(bool quick)
        {
            const int Fastest = 3; // the last of KSP's four speeds in the air
            bool warp = AutoWarp.On || waits.pressed;
            if (!warp && !fast)
            {
                Hold(false); // the player's own choice then
                return;
            }
            quick &= warp;
            Hold(true);
            int want = quick ? Fastest : 0;
            fast = quick;
            if (rig.v.packed || TimeWarp.CurrentRateIndex == want)
                return;
            TimeWarp.fetch.Mode = quick ? TimeWarp.Modes.LOW : TimeWarp.Modes.HIGH;
            TimeWarp.SetRate(want, !quick, false);
        }

        /// The switch, which is the flight display's too. Turned on in the middle of a wait it skips the rest of it.
        void TurnSkip()
        {
            AutoWarp.On = !AutoWarp.On;
            waits.Clear();
        }

        void Fly(FlightCtrlState c)
        {
            if (!on || rig.v == null || rig.v.packed || rig.v != FlightGlobals.ActiveVessel)
                return;
            if (resting)
                FlightInputHandler.state.mainThrottle = c.mainThrottle = set = 0;
            else
                Steer(c);
        }

        void Steer(FlightCtrlState c)
        {
            Transform t = rig.v.ReferenceTransform;
            V3 turn = new V3(0, 0, 0);
            if (order.point && order.belly.Mag > .5 && shield != null)
                turn = Flat();
            else if (order.point)
            {
                V3 aim = new Axes(moon, zero).Out(order.aim), nose = Axes.V(shield != null ? shield.Nose : (Vector3d)t.up), x = V3.Cross(nose, aim);
                double angle = nose.Angle(aim);
                // pointing exactly backwards: any way round will do
                turn = x.Mag > 1e-6 ? x.Unit * angle : Axes.V((Vector3d)t.right) * (V3.Dot(nose, aim) < 0 ? Math.PI : 0);
            }
            if (order.point)
                rig.Light();
            V3 error = Axes.V((Vector3d)t.InverseTransformDirection(F(turn)));
            V3 w = Dock.Steer(error, Axes.V((Vector3d)rig.v.angularVelocity), Axes.V((Vector3d)rig.v.MOI), Axes.V((Vector3d)rig.Torque()));
            c.pitch = -(float)w.x;
            c.roll = -(float)w.y;
            c.yaw = -(float)w.z;
            set = order.push > 0 && rig.thrust > 0 ? Mathf.Clamp01((float)(order.push * rig.v.totalMass / rig.thrust)) : 0;
            c.mainThrottle = set;
            FlightInputHandler.state.mainThrottle = set;
        }

        /// The turn that brings the nose where it should be and the tiles into the wind. In the air it also looks after the thrusters
        /// and pumps the fuel down to where the flaps can hold the ship.
        V3 Flat()
        {
            Axes a = new Axes(moon, zero);
            V3 nose = Axes.V(shield.Nose), belly = Axes.V(shield.Belly), aim = a.Out(order.aim), face = a.Out(order.belly);
            shield.Thrusters(guide.down != null && guide.down.inAir ? nose.Angle(aim) : 0);
            if (order.push <= 0 && shield.Pump(TimeWarp.fixedDeltaTime))
                moved = Time.time;
            return Dock.Error(nose, belly, aim, face);
        }

        // ---- words and the panel
        internal string Title()
        {
            if (route != null)
                return "Planning the trip";
            if (on)
                return Words.Title(guide, Name(guide.home ? moon.referenceBody : moon));
            return plan == null ? "" : (plan.swing ? "Trip past " : "Trip to ") + To(plan.home);
        }

        internal string Detail()
        {
            double now = Planetarium.GetUniversalTime();
            if (route != null)
                return world.moon.real != null ? "This can take a minute, because all worlds pull." : "This takes a few seconds.";
            if (on)
                return Words.Detail(guide, now);
            if (plan == null || note.Length > 0)
                return note;
            string planet = Name(moon.referenceBody), there = plan.home || plan.swing ? planet : Name(moon);
            return Words.Offer(plan, now, rig.v.totalMass, rig.Fuel(), rig.exhaust, there, planet);
        }

        readonly Desk desk = new Desk();
        bool small;

        public void OnGUI()
        {
            if (!hidden && (on || route != null || plan != null || way != Way.None) && moon != null)
                desk.Show(Fill());
        }

        bool Homeward
        {
            get { return on ? guide.home : plan != null ? plan.home : way == Way.Home || way == Way.OnHome || way == Way.OnDips; }
        }

        Board Fill()
        {
            Board b = new Board { skip = AutoWarp.On, small = small, turnSkip = TurnSkip, fold = () => small = !small };
            bool home = Homeward;
            b.Ends(Name(moon.referenceBody), Name(moon), home);
            b.title = Title();
            if (on || route != null)
            {
                Busy(b);
                return b;
            }
            if (shield != null && moon.referenceBody.atmosphere)
            {
                b.air = dips;
                b.turnAir = Turn;
                b.heavy = heavy && dips;
            }
            b.past = Past(FlightGlobals.ActiveVessel);
            b.turnPast = way == Way.Out || way == Way.OnOut ? (Action)TurnPast : null;
            if (plan != null && rig.v != null)
            {
                if (b.Planned(plan, Planetarium.GetUniversalTime(), rig.v.totalMass, rig.Fuel(), rig.exhaust))
                {
                    b.Key("Go", true, Go);
                    if (plan.swing)
                        b.Full(Words.Ahead(Others.TooHeavy(rig.v, rig.Fuel(), b.left)));
                }
                b.Key("Plan again", false, () => Look(false));
                return b;
            }
            Idle(b, Name(home ? moon.referenceBody : moon));
            return b;
        }

        /// Planning or flying.
        void Busy(Board b)
        {
            if (route != null)
                b.note = "This takes a few seconds.";
            else
                b.Flying(guide, Where(rig.v), skin);
            if (Skippable)
                b.Key(BurnNext ? "Skip to the burn" : "Skip ahead", false, waits.Press);
            b.Key("Stop", false, () => End("Trip stopped. The ship is yours."));
        }

        /// The switch for braking in the air. A plan that stands is made again.
        void Turn()
        {
            dips = !dips;
            bool again = plan != null;
            Sort(FlightGlobals.ActiveVessel);
            if (again)
                Look(false);
        }

        /// Home again: on to the ground, or first lighter.
        void Home(Board b)
        {
            double fuel = rig.Fuel();
            string burn = Words.Burn(Others.TooHeavy(rig.v, fuel, fuel));
            if (burn == "")
                b.Key("Fly home", true, () => landing = !Others.FlyHome());
            else
                b.note += " " + burn;
        }

        /// Nothing is planned or flying: what it can do, and how the last trip ended.
        void Idle(Board b, string place)
        {
            bool again = way == Way.OnOut || way == Way.OnHome || way == Way.OnDips;
            b.title = Offered() ?? "";
            b.note = again ? "Takes over from where the ship is now."
                : way == Way.Out && past ? "Swings round " + place + " without stopping and falls home. Plan first, then decide."
                : "Flies into a low orbit of " + place + ". Plan first, then decide.";
            if (again)
                b.along = Board.Along(world, Where(FlightGlobals.ActiveVessel), way == Way.OnHome);
            if (note.Length > 0)
                b.Said(note, arrived, again);
            if (landing && !again)
                Home(b);
            if (Offered() != null)
                b.Key(again ? "Carry on" : "Plan the trip", !landing || again, () => Look(false));
        }
    }
}
