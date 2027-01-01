// Starship as the guidance sees it: everything it needs to know, read from the game, then checked and judged by the flight
// computer. ShipHome.cs holds the places it can come home to, ShipHands.cs works the controls, Ship.cs decides.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using KSP.UI.Screens;
namespace StarshipAutopilot
{
    partial class ShipPilot
    {
        public Vessel v;
        public Part hull;
        public ShipGuide guide;
        public ShipOrder order;
        public Flight now;
        public ModuleBoosterReturn booster;
        public bool on;
        public string dropped = "";
        float set = -1;
        double cda = 240, size = 1, grip = .259;
        public int All
        {
            get {
                return sl.Count + vac.Count;
            }
        }
        readonly List<ModuleEnginesFX> sl = new List<ModuleEnginesFX>(), vac = new List<ModuleEnginesFX>();
        int parts = -1;
        CelestialBody body;
        World world;
        public bool Good
        {
            get {
                return v != null && hull != null && hull.vessel == v;
            }
        }
        /// A space station in orbit, even one still joined to the Starship that carried it up: nothing here flies it. On the way
        /// up it is just cargo.
        static bool Station(Vessel v)
        {
            return (v.situation == Vessel.Situations.ORBITING || v.situation == Vessel.Situations.ESCAPING) &&
                   v.ctrlState.mainThrottle < .01f &&
                   v.parts.Any(p => p.partInfo.name.StartsWith("WheelStation.") || p.partInfo.name == "StationBuild.hub") &&
                   !v.parts.Any(p => U.Plain(p.partInfo.name) == U.Cluster);
        }
        public static Part Hull(Vessel v)
        {
            if (v == null || !v.loaded || Station(v))
                return null;
            return v.parts.FirstOrDefault(p => U.Plain(p.partInfo.name) == U.Ship) ??
                   (Rising(v) ? v.parts.FirstOrDefault(p => U.Rider(p.partInfo.name)) : null);
        }
        /// Still on its way up from home. The Moon lander and the depot have no flaps or heat shield: the autopilot takes them to
        /// orbit, and there other panels take over.
        static bool Rising(Vessel v)
        {
            return v.parts.Any(p => U.Plain(p.partInfo.name) == U.Cluster) ||
                   v.mainBody == FlightGlobals.GetHomeBody() && !v.LandedOrSplashed && v.orbit.ApA > 0 &&
                       v.orbit.ApA < 4 * v.mainBody.atmosphereDepth && v.orbit.PeA < v.mainBody.atmosphereDepth;
        }
        /// It can come home through the air.
        public bool Returns
        {
            get {
                return U.Plain(hull.partInfo.name) == U.Ship;
            }
        }
        const double Longer = 1.34; // Starship V4 is 70 m, V3 52 m: more side to the air
        public ShipPilot(Vessel v, Part hull)
        {
            this.v = v;
            this.hull = hull;
            if (hull.partInfo.name.Contains("V4") || v.parts.Count(p => U.Plain(p.partInfo.name) == "StarshipV3.raptorVac") > 3)
                size = Longer;
            cda *= size;
            v.OnPreAutopilotUpdate += Touch;
            v.OnFlyByWire += Fly;
        }
        public void Off()
        {
            Shared.Set(null);
            if (v != null)
            {
                v.OnPreAutopilotUpdate -= Touch;
                v.OnFlyByWire -= Fly;
            }
        }
        static double Push(ModuleEnginesFX e, double p, out double isp)
        {
            isp = Math.Max(1, e.atmosphereCurve.Evaluate((float)p));
            return e.maxThrust * isp / Math.Max(1, e.atmosphereCurve.Evaluate(0));
        }
        public int Lit
        {
            get {
                int a = sl.Any(e => e.EngineIgnited) ? 1 : 0, b = vac.Any(e => e.EngineIgnited) ? 2 : 0;
                return a + b;
            }
        } // 1: centre three, 2: vacuum three
        public void Pick(int n)
        {
            foreach (var e in sl)
                if (n >= 3 != e.EngineIgnited)
                {
                    if (n >= 3)
                        e.Activate();
                    else
                        e.Shutdown();
                }
            foreach (var e in vac)
                if (n >= 6 != e.EngineIgnited)
                {
                    if (n >= 6)
                        e.Activate();
                    else
                        e.Shutdown();
                }
        }
        public double Fuel()
        {
            double f = 0;
            foreach (var p in v.parts)
                foreach (var r in p.Resources)
                    if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer")
                        f += r.amount * r.info.density;
            return booster != null ? f - booster.Fuel() : f;
        }
        void Look()
        {
            if (parts != v.parts.Count)
            {
                parts = v.parts.Count;
                changed = true;
                sl.Clear();
                vac.Clear();
                foreach (var p in v.parts)
                {
                    if (U.Plain(p.partInfo.name) == "StarshipV3.raptorSl")
                        sl.AddRange(p.FindModulesImplementing<ModuleEnginesFX>());
                    if (U.Plain(p.partInfo.name) == "StarshipV3.raptorVac")
                        vac.AddRange(p.FindModulesImplementing<ModuleEnginesFX>());
                }
                booster = v.FindPartModuleImplementing<ModuleBoosterReturn>();
                var gimbal = sl.Count > 0 ? sl[0].part.FindModuleImplementing<ModuleGimbal>() : null;
                if (gimbal != null)
                    grip = Math.Sin(gimbal.gimbalRange * Math.PI / 180);
            }
            if (body != v.mainBody)
            {
                body = v.mainBody;
                world = U.Planet(body);
                guide = null;
                computer = new FlightComputer(world);
                kind = "";
            }
        }        // ------------------------------------------------ the readings
        /// What the engines can do now and at the ground.
        struct Power
        {
            public double lit, flow; // push of the engines that are on, kN, and that push over their efficiency
            public double three, six; // the center three and all, here
            public double low3, low6; // the same at the ground
            public double isp3;
            public double real; // what the engines that are on really push now
        }
        Power Engines()
        {
            var e = new Power();
            double p = v.staticPressurekPa / 101.325, isp, air0 = body.atmosphere ? body.atmospherePressureSeaLevel / 101.325 : 0;
            foreach (var q in v.parts)
                foreach (var m in q.Modules)
                {
                    var one = m as ModuleEnginesFX;
                    if (one == null || !one.EngineIgnited)
                        continue;
                    double f = Push(one, p, out isp);
                    e.lit += f;
                    e.real += one.finalThrust;
                    e.flow += f / isp;
                }
            foreach (var one in sl)
            {
                e.three += Push(one, p, out isp);
                e.low3 += Push(one, air0, out isp);
            }
            e.six = e.three;
            e.low6 = e.low3;
            foreach (var one in vac)
            {
                e.six += Push(one, p, out isp);
                e.low6 += Push(one, air0, out isp);
            }
            e.isp3 = sl.Count > 0 ? Math.Max(1, sl[0].atmosphereCurve.Evaluate((float)p)) : 300;
            if (e.lit < 1)
            {
                e.lit = booster != null ? 47000 : e.six;
                e.flow = e.lit / (booster != null ? 310 : 340);
            }
            return e;
        }
        /// How much the air holds it back lying flat, measured on the way down.
        void LearnArea(Transform t, double thr)
        {
            double air = v.dynamicPressurekPa;
            Vector3 dir = ((Vector3)v.srf_velocity).normalized;
            bool flat = Mathf.Abs(Vector3.Dot(dir, t.up)) < .5f && !v.packed;
            if (booster != null || thr >= .01 && Lit != 0 || air <= 1 || !flat)
                return;
            double c = Math.Max(100, Math.Min(900, v.geeForce * 9.81 * v.totalMass / air));
            cda += (c - cda) * .02;
        }
        /// How far its engines sit below the middle of its mass, m.
        double Arm(Transform t)
        {
            Vector3 com = v.CoM;
            return sl.Count > 0 ? sl.Max(e => Vector3.Dot(com - e.part.partTransform.position, t.up)) : 18;
        }
        Flight Told()
        {
            Transform t = hull.partTransform;
            Power e = Engines();
            double arm = Arm(t), thr = v.ctrlState.mainThrottle;
            LearnArea(t, thr);
            inertia = Vehicle.Inertia(v);
            // KSP measures both heights from the root part, here the nose, 20 to 30 m above the middle of its mass
            Vector3d up = ((Vector3d)v.CoMD - body.position).normalized;
            double about = Vehicle.About(v, inertia, t.forward),
                   height = v.radarAltitude - Vector3d.Dot((Vector3d)v.vesselTransform.position - v.CoMD, up) - arm - 3;
            return new Flight { r = U.V(v.CoMD - body.position),
                                v = U.V(v.srf_velocity),
                                nose = U.V((Vector3d)t.up),
                                belly = U.V((Vector3d)t.right),
                                mass = v.totalMass,
                                prop = Fuel(),
                                thrust = e.lit,
                                ve = e.lit / e.flow * Guide.G0,
                                f3 = Math.Max(1, e.three),
                                f6 = Math.Max(1, e.six),
                                low3 = e.low3,
                                real = Math.Max(.01, e.real),
                                low6 = e.low6,
                                ve3 = e.isp3 * Guide.G0,
                                height = height,
                                pivot = Math.Min(40, about / (v.totalMass * Math.Max(5, arm))),
                                hang = (hold != null ? hold.pinHeight : 34.7f) + Foot,
                                spinUp = (.8 * e.three * grip * arm + 2000) / about,
                                throttle = Lit == 0 && booster == null ? 0 : thr,
                                cda = cda,
                                size = size,
                                sets = 1 + vac.Count / 3.0,
                                booster = booster != null,
                                docked = sl.Count > 3,
                                time = Planetarium.GetUniversalTime(),
                                ground = v.situation == Vessel.Situations.PRELAUNCH || v.Splashed || v.Landed && (booster != null ||
                                         ShipGuide.Down(true, height, v.srfSpeed, thr)) };
        }
        public void Read()
        {
            Look();
            world.spin = U.V(body.angularVelocity);
            now = Told();
            if (guide == null)
                guide = new ShipGuide(world, now.r) { stays = !Returns };
            if (hold == null)
                hold = hull.FindModuleImplementing<ModuleShipCatch>();
            guide.push = on ? Climb.Push(world) : 1;
            guide.safe = Hud.Beside;
            guide.plane = Window.Plane();
            guide.arms = hold != null && booster == null && body == FlightGlobals.GetHomeBody() && Tower.Find(body) != null;
            var told = now;
            try
            {
                Onboard();
                broken = "";
            }
            catch (Exception e)
            { // the guidance flies on without them
                now = told;
                if (broken == "")
                    U.Log("the onboard systems failed: " + e);
                broken = "Onboard checks failed. Flying on without them.";
            }
            if (hold != null && hold.caught)
            {
                order = new ShipOrder { nose = now.nose, step = Step.Down };
                guide.ret = null;
                return;
            }
            if (guide.ret != null)
                Homeward(guide.ret);
            else
            {
                order = Guarded();
                HeadForHome();
            }
        }
        // ------------------------------------------------ the onboard systems
        public FlightComputer computer;
        Tensor inertia;
        bool changed; // parts came or went: weight and fuel jump, and that is no fault
        /// Navigation, engines, fuel, drag and the plan, before the guidance is asked. In fast time warp KSP moves the ship on
        /// its orbit by itself, and there is nothing to check.
        void Onboard()
        {
            Shared.Set(v == FlightGlobals.ActiveVessel ? computer.air : null);
            if (v.packed)
                return;
            if (changed)
            {
                changed = false;
                computer.health.Restart(now);
                U.Log(Vehicle.Tell(v));
            }
            computer.button = dumping.On;
            computer.Step(guide, ref now);
            if (computer.dump && on)
                Vehicle.Dump(v, FlightComputer.Dumping * TimeWarp.fixedDeltaTime);
            if (dumping.On)
                Overboard();
            string news = computer.warning != "" ? computer.warning : computer.plan.ToString();
            if (kind == news.Substring(0, Math.Min(12, news.Length)))
                return;
            kind = news.Substring(0, Math.Min(12, news.Length)); // the figures in it change all the time
            U.Log("flight computer: " + computer.warning + " " + computer.say);
        }
        string kind = "", broken = "";
        Globe Planet
        {
            get {
                Vector3d zero = body.GetSurfaceNVector(0, 0), ninety = body.GetSurfaceNVector(0, 90),
                         north = body.GetSurfaceNVector(90, 0);
                return new Globe(U.V(north), U.V(zero), U.V(ninety), body.Radius);
            }
        }
        /// Weight and flight path, for the panel.
        public string Path
        {
            get {
                Spherical s = Planet.From(now.r, now.v);
                return "Mass " + now.mass.ToString("N0", U.C) + " t" +
                       (s.speed < 1 ? "" : string.Format(U.C, ", path {0:+0.0;-0.0;0.0}°, hdg {1:F0}°", s.climb * 57.29578,
                                                         s.heading * 57.29578));
            }
        }
        /// The plan in words. On the way home: where it is, and where Starbase is from there.
        public string Outlook
        {
            get {
                if (guard.fault != "")
                    return "Autopilot refused a bad " + guard.fault + (guard.Cut ? ". Engines held off: take over." : ".");
                if (broken != "")
                    return broken;
                if (computer.warning != "")
                    return computer.warning;
                if (!GoingHome || guide.ret.way < Way.Coast)
                    return order != null && order.step < Step.InOrbit ? computer.say : "";
                double along, right;
                Globe g = Planet;
                Spherical s = g.From(now.r, now.v);
                g.Range(s, guide.ret.goal, out along, out right);
                string side = Math.Abs(right) < 100 ? "" : ", " + Panel.High(Math.Abs(right)) + (right > 0 ? " to the right" : " to the left"),
                       stage = guide.ret.arms && (!guide.ret.narrow || guide.ret.Outside) ? " Aiming beside the tower first." : "";
                return Panel.High(along) + " to go" + side + "." + stage;
            }
        }
        public bool OutlookBad
        {
            get {
                return guard.fault != "" || broken != "" || computer.warning != "" || computer.plan > Plan.Orbit;
            }
        }
        /// Where it hangs to the tower or landing spot, in that place's own axes.
        public Approach Near
        {
            get {
                return new TowerFrame(guide.ret.goal, guide.ret.away).See(now.r, now.v, now.nose, now.belly);
            }
        }
        // ------------------------------------------------ one step of the way home
        void Homeward(Home h)
        {
            if (Spot(body))
                Point(h);
            var was = h.way;
            order = Guarded();
            if (guide.ret != null && h.way == Way.None)
            {
                guide.ret = null;
                if (on)
                    Give(h.why);
            }
            else if (h.lost && goal != null && !goal.here)
                Below(h);
            else if (h.way != was)
                U.Log("way home: " + h.way + " at " + v.altitude.ToString("F0") + " m, " + v.srfSpeed.ToString("F0") + " m/s, " +
                      Told(h));
            if (h.way < Way.Coast || now.time <= nextNote)
                return;
            nextNote = now.time + 10;
            if (v.altitude < world.top)
                U.Log("way home: " + v.altitude.ToString("F0") + " m, " + v.srfSpeed.ToString("F0") + " m/s, " + Told(h));
        }
        double nextFree;
        /// The place moves with the planet, so it is worked out afresh every step.
        void Point(Home h)
        {
            Vector3d g = goal.At(body, goal.alt);
            h.goal = U.V(g - body.position);
            h.arms = goal.t != null;
            if (!h.arms)
                return;
            if (h.way < Way.Land)
                h.check = Hud.Beside || sparing;
            if (now.time > nextFree)
            {
                nextFree = now.time + .5;
                h.hold = hold == null || goal.t.root == null ? "The tower can't take it" : !goal.t.Free(v) ? "Something stands at the tower"
                                                                                       : computer.NoCatch(now);
            }
            h.away = U.V(body.GetWorldSurfacePosition(goal.lat2, goal.lon2, goal.alt) - g).Off(h.goal.Unit).Unit;
            if (h.way >= Way.Coast)
                now.height = Up(now.height, now.r, h.goal);
        }
        /// It can't reach its place: from now on it goes for the ground where it comes down.
        void Below(Home h)
        {
            Vector3d c = body.position + new Vector3d(h.falls.x, h.falls.y, h.falls.z);
            double la = body.GetLatitude(c), lo = body.GetLongitude(c), al = Math.Max(0, body.TerrainAltitude(la, lo, true));
            U.Log(h.why + " " + Told(h));
            goal = new Place { lat = la, lon = lo, alt = al, rail = al, lat2 = la, lon2 = lo, here = true };
            h.arms = false;
            if (hold != null)
                hold.leaving = true;
            U.Log("Starship's way home ends at " + Where + ": " + la.ToString("F5") + ", " + lo.ToString("F5") + ", " +
                  al.ToString("F1") + " m");
        }
        const double AtTower = 5000; // this near the tower its arms count too, m
        // The height left to come down, m: the measured distance to the ground below, wherever that is. Near a tower that
        // will catch it, the way down to the arms, unless the ground is nearer.
        double Up(double ground, V3 r, V3 place)
        {
            if ((r - place).Off(place.Unit).Mag > AtTower)
                return ground;
            return Math.Min(ground, body.GetAltitude((Vector3d)hold.Pin) - goal.rail);
        }
        readonly Guard guard = new Guard();
        string faulty = "";
        // every reading and order goes through the guard; a refused one is written to the log once
        ShipOrder Guarded()
        {
            ShipOrder o = guard.Go(guide, now, TimeWarp.fixedDeltaTime);
            if (guard.fault != faulty)
            {
                faulty = guard.fault;
                U.Log(faulty == "" ? "Starship's readings are good again" : "Starship: refused a bad " + faulty + guard.Trace);
            }
            return o;
        }
        double nextNote;
        string Told(Home h)
        {
            return "miss " + h.miss.ToString("F0") + " m, nose " + (h.alpha * 57.3).ToString("F1") + " roll " +
                   (h.bank * 57.3).ToString("F0") + " deg, drag x" + h.kD.ToString("F2") + " lift x" + h.kL.ToString("F2") +
                   ", off the wanted heading " +
                   (Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(now.nose, order.nose)))) * 57.3).ToString("F0") + " deg, fuel " +
                   Fuel().ToString("F0") + " t, " + now.height.ToString("F0") + " m left to come down" + Checked;
        }
        /// For the log: what the onboard systems saw so far.
        string Checked
        {
            get {
                return ", drag " + computer.air.ratio.ToString("F2") + " of the expected" +
                       (computer.nav.refused > 0 ? ", " + computer.nav.refused + " readings refused" : "");
            }
        }
        public bool Steers
        {
            get {
                return order != null && order.aim && order.step != Step.InOrbit && order.step != Step.Down &&
                       order.step != Step.NoAir;
            }
        }    }
}
