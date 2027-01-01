// Super Heavy's flight computer in the game: its engines, where it comes back to, and when to separate. BoosterFlight.cs flies it
// home with Core.cs, BoosterAway.cs finishes the flight as a calculation when it is out of range.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Globalization;
using UnityEngine;
using KSP.UI.Screens;
namespace StarshipAutopilot
{
    /// The booster's flight computer.
    public partial class ModuleBoosterReturn : ModuleTowerHeld
    {
        Guard guard;
        Guide guarded;
        string faulty = "";
        // every reading and order goes through the guard; a refused one is written to the log once
        Order Guarded(Craft s)
        {
            if (guard == null || guarded != g)
            {
                guard = new Guard();
                guarded = g;
            }
            Order o = guard.Step(g, s, TimeWarp.fixedDeltaTime);
            if (guard.fault != faulty)
            {
                faulty = guard.fault;
                U.Log(faulty == "" ? "booster readings are good again" : "booster: refused a bad " + faulty + guard.Trace);
            }
            if (g.here && !moved)
                Elsewhere();
            return o;
        }
        [KSPField]
        public float engineArm = 60f; // how far the engines' pivots sit below this part's origin, metres
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Super Heavy flown by"),
         UI_Toggle(enabledText = "Autopilot", disabledText = "You")]
        public bool armed =
            true; // the HUD's switch. By hand only counts while you are at its controls: left alone, the autopilot flies it
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Separate when it's time"),
         UI_Toggle(enabledText = "By itself", disabledText = "By hand")]
        public bool letGo = false;
        // A higher landing burn, planned on 9 of the 13 engines, so that it still stops when up to 5 don't light. Costs
        // fuel, so set it before launch: what the booster keeps for its way home grows with it.
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Landing burn"),
         UI_Toggle(enabledText = "Higher, for dead engines", disabledText = "Normal")]
        public bool higherBurn = false;
        [KSPField(isPersistant = true)]
        public bool flying, hadShip;
        public bool Hands
        {
            get {
                return !armed && vessel == FlightGlobals.ActiveVessel;
            }
        }
        bool handsWas;
        public double margin, rate;
        double marginAt;
        double lastNeed;
        bool sent;
        [KSPField(isPersistant = true)]
        public string home = ""; // lat, lon, alt, rotation of this part when it's back, and whether that's on the tower
        [KSPField(guiActive = true, guiName = "Booster")]
        public string state = "Ready";
        // how far the ship it let go has pulled away since then, m; plenty when there's none near
        Part rider;
        double beside;
        double Gap()
        {
            if (rider == null || rider.vessel == null || rider.vessel == vessel)
                return 1e9;
            double d = (rider.partTransform.position - part.partTransform.position).magnitude;
            if (beside <= 0)
                beside = d;
            return d - beside;
        }
        void FindRider()
        {
            beside = 0;
            rider = FlightGlobals.VesselsLoaded.Where(v => v != vessel)
                        .SelectMany(v => v.parts)
                        .Where(p => U.Rider(p.partInfo.name))
                        .OrderBy(p => (p.partTransform.position - part.partTransform.position).sqrMagnitude)
                        .FirstOrDefault();
            if (rider != null && (rider.partTransform.position - part.partTransform.position).magnitude > 200)
                rider = null;
        }
        public Guide g;
        public Order last;
        public double fuel, need = -1;
        public bool Alone;
        public bool lost;
        int parts = -1;
        World world;
        Booster own;
        bool hooked;
        Vessel on;
        float closeSoon;
        bool finsOut;
        float nextIgnore, nextAgain;
        double nextNeed, nextLog;
        bool busy;
        int staging;
        StreamWriter csv;
        ModuleEnginesFX[] sets;
        MultiModeEngine modes;
        volatile Answer answer;
        class Answer
        {
            public bool ok;
            public double time, left, ut;
            public string why;
        }

        [KSPAction("Fly the booster home now")]
        public void HomeAction(KSPActionParam p)
        {
            if (Alone && !flying && !caught)
                Begin();
        }
        [KSPEvent(guiActive = true, guiName = "Fly home now")]
        public void HomeNow()
        {
            if (Alone && !flying && !caught)
                Begin();
        }

        public override void OnStart(StartState s)
        {
            if (!HighLogic.LoadedSceneIsFlight)
                return;
            GameEvents.onVesselGoOffRails.Add(OffRails);
            GameEvents.onVesselChange.Add(Changed);
            if (caught)
                Keep();
        }
        public void OnDestroy()
        {
            GameEvents.onVesselGoOffRails.Remove(OffRails);
            GameEvents.onVesselChange.Remove(Changed);
            Unhook();
            LetGo();
            if (csv != null)
                csv.Close();
        }
        void Changed(Vessel v)
        {
            if (hooked && vessel != null)
                vessel.vesselRanges = Far();
        }
        static VesselRanges Far()
        {
            var r = new VesselRanges();
            foreach (var s in new[] { r.flying, r.subOrbital, r.orbit, r.escaping })
            {
                s.load = 70000;
                s.unload = 75000;
                s.unpack = 60000;
                s.pack = 66000;
            }
            return r;
        }

        IEnumerable<Part> Mine()
        {
            var q = new Stack<Part>();
            q.Push(part);
            while (q.Count > 0)
            {
                var p = q.Pop();
                yield return p;
                foreach (var c in p.children)
                    q.Push(c);
            }
        } // this section and everything below it
        void Weigh(out double mass, out double prop)
        {
            mass = prop = 0;
            foreach (var p in Mine())
            {
                mass += p.mass;
                foreach (var r in p.Resources)
                {
                    double m = r.amount * r.info.density;
                    mass += m;
                    if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer")
                        prop += m;
                }
            }
        }
        public double Fuel()
        {
            double m, f;
            Weigh(out m, out f);
            return f;
        }
        public double SepIn
        {
            get {
                return marginAt <= 0 || rate <= .1 ? -1 : (margin - rate * (Planetarium.GetUniversalTime() - marginAt)) / rate;
            }
        } // seconds until it has only the fuel it needs to get home
        bool FindEngines()
        {
            if (sets != null)
                return sets[1] != null;
            sets = new ModuleEnginesFX[3];
            foreach (var p in Mine())
                if (U.Plain(p.partInfo.name) == U.Cluster)
                {
                    modes = p.FindModuleImplementing<MultiModeEngine>();
                    foreach (var e in p.FindModulesImplementing<ModuleEnginesFX>())
                    {
                        if (e.engineID == "All33")
                            sets[0] = e;
                        if (e.engineID == "Mid13")
                            sets[1] = e;
                        if (e.engineID == "Center3")
                            sets[2] = e;
                    }
                }
            if (sets[1] != null)
            {
                var c = sets[2];
                own = new Booster { f1Vac = c.maxThrust / 3, ispVac = c.atmosphereCurve.Evaluate(0),
                                    ispSl = c.atmosphereCurve.Evaluate(1) };
                own.f1Sl = own.f1Vac * own.ispSl / own.ispVac;
                CheckEngines();
            }
            return sets[1] != null;
        }
        public int Lit
        {
            get {
                return lit >= 0 ? lit : sets != null && sets[0] != null && sets[0].EngineIgnited ? 33 : 0;
            }
        }
        public void Pick(int n)
        {
            if (FindEngines())
                Light(n);
        }
        int lit = -1;
        void Light(int n)
        {
            if (n == lit)
                return;
            lit = n;
            int k = n == 33 ? 0 : n == 13 ? 1 : n == 3 ? 2 : -1;
            if (modes != null)
                modes.autoSwitch = false;
            for (int i = 0; i < 3; i++)
            {
                var e = sets[i];
                if (e == null)
                    continue;
                if (i == k)
                {
                    e.isEnabled = true;
                    e.manuallyOverridden = false;
                    e.Activate();
                }
                else
                {
                    if (e.EngineIgnited)
                        e.Shutdown();
                    e.isEnabled = i == 0 && k < 0;
                    e.manuallyOverridden = !e.isEnabled;
                }
            }
        }

        void Plan()
        { // where to come back to: the tower if it launched from there, otherwise the spot it launched from
            tower = Tower.Find(vessel.mainBody);
            Transform t = part.partTransform;
            bool onTower = tower != null && (tower.root.position - t.position).magnitude < 3000;
            Vector3 p = t.position;
            Quaternion r = t.rotation;
            if (onTower)
                Pose(out p, out r);
            var b = vessel.mainBody;
            Quaternion q = Quaternion.Inverse(b.bodyTransform.rotation) * r;
            home = string.Join(";", new[] { U.N(b.GetLatitude(p)), U.N(b.GetLongitude(p)), U.N(b.GetAltitude(p)), U.N(q.x),
                                            U.N(q.y), U.N(q.z), U.N(q.w), onTower ? "1" : "0" });
            U.Log("will come back to " + (onTower ? "the Starbase tower" : "its launch spot") + ": " + home);
        }
        public override bool OnTower
        {
            get {
                return home.EndsWith(";1");
            }
        }
        double[] Home()
        {
            return home.Split(';').Select(x => double.Parse(x, U.C)).ToArray();
        }
        void HomePose(out Vector3d p, out Quaternion r)
        {
            var h = Home();
            var b = vessel.mainBody;
            p = b.GetWorldSurfacePosition(h[0], h[1], h[2]);
            r = b.bodyTransform.rotation * new Quaternion((float)h[3], (float)h[4], (float)h[5], (float)h[6]);
        }
        Guide Make()
        {
            if (world == null)
                world = U.Planet(vessel.mainBody);
            var q = new Guide(world, own.Copy()) { towerCatch = OnTower, still = 4, tol = 2.2, upright = .988 };
            Approach(q);
            return q;
        }
        /// The safe approach or straight to the tower, as the panel's switch says, until the landing burn.
        void Approach(Guide q)
        {
            if (OnTower && Hud.Beside)
                q.Careful(Guide.Beside, Lower);
            else
                q.Straight();
            q.hold = tower == null || tower.root == null ? "the tower isn't there" : tower.Free(vessel) ? "" : "something stands at the tower";
        }
        /// How much lower it stands on the ground beside the tower than it hangs in the arms, m.
        double Lower
        {
            get {
                var h = Home();
                return Math.Max(0, Math.Min(90, h[2] - Math.Max(0, vessel.mainBody.TerrainAltitude(h[0], h[1], true)) - engineArm - 3));
            }
        }
        void Aim(Guide q, double comAbove)
        { // the target moves with the planet, so it's worked out afresh every step
            q.w.spin = U.V(vessel.mainBody.angularVelocity);
            if (q.here)
                return;
            Vector3d p;
            Quaternion r;
            HomePose(out p, out r);
            Vector3 up = r * Vector3.up;
            q.target = U.V(p + (Vector3d)up * (comAbove - (OnTower ? 0 : .7)) - vessel.mainBody.position);
            q.away = OnTower && tower != null ? U.V(-tower.root.forward) : U.V(r * Vector3.right);
        }

        void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || !FlightGlobals.ready)
                return;
            if (parts != vessel.parts.Count || on != vessel)
                Changed();
            if (vessel.situation == Vessel.Situations.PRELAUNCH && home == "" && !vessel.packed)
                Plan();
            if (!Alone)
                KeepOff();
            if (caught)
            {
                Settle();
                return;
            }
            Events["HomeNow"].active = Alone && !flying;
            if (!Alone)
                Watch();
            else if (hooked)
                Return();
        }
        /// The 13-engine set is only for the way back.
        void KeepOff()
        {
            if (lit >= 0 || !FindEngines())
                return;
            sets[1].isEnabled = false;
            sets[1].manuallyOverridden = true;
        }
        /// Parts came or went, or it became a craft of its own: is it flying home from here?
        void Changed()
        {
            parts = vessel.parts.Count;
            bool ship = vessel.parts.Any(p => U.Rider(p.partInfo.name)), was = Alone;
            Alone = !ship;
            if (on != vessel)
                Unhook();
            on = vessel;
            if (ship)
                hadShip = true;
            bool let = !was && hadShip && !flying && !vessel.LandedOrSplashed;
            if (Alone && !caught && (let || flying && !hooked))
                Begin();
        }
        /// On its way home: the calculated end of the flight when it is too far off, and the arms when it is near.
        void Return()
        {
            var a = answer;
            if (a != null)
            {
                answer = null;
                busy = false;
                Arrive(a);
                return;
            }
            Vessel me = FlightGlobals.ActiveVessel;
            bool away = vessel != me && (vessel.packed || (vessel.GetWorldPos3D() - me.GetWorldPos3D()).magnitude > 55000);
            if (away && !busy && g != null)
                HandOver();
            if (!OnTower || tower == null || g == null || g.phase < Phase.Landing13)
                return;
            if (last.closeArms)
                closeSoon = 1;
            tower.claimed = Time.time;
            tower.Move(closeSoon > 0, TimeWarp.fixedDeltaTime);
            closeSoon -= TimeWarp.fixedDeltaTime;
        }
        // ------------------------------------------------ on the way up: is it time to separate?
        void Watch()
        {
            if (vessel != FlightGlobals.ActiveVessel || home == "" || vessel.situation == Vessel.Situations.PRELAUNCH ||
                vessel.packed || !FindEngines())
                return;
            double m, now = Planetarium.GetUniversalTime();
            Weigh(out m, out fuel);
            if (need > 0 && need < 1e4)
                Margin(now);
            if (staging > 0)
            {
                if (--staging == 0)
                    StageManager.ActivateNextStage();
                return;
            }
            if (!busy && now > nextNeed)
                AskNeed(m, now);
            if (MayLetGo())
            {
                U.Log("separating with " + fuel.ToString("F0") + " t in the booster, needs " + need.ToString("F0") + " t");
                Light(3);
                staging = 25;
                sent = true;
            }
        }
        /// How fast the fuel to spare is going, for the count to separation.
        void Margin(double now)
        {
            double d = fuel - need;
            if (marginAt > 0 && (need == lastNeed || now <= marginAt + .3))
                return;
            if (marginAt > 0)
            {
                double k = (margin - d) / (now - marginAt);
                rate = rate <= 0 ? k : rate + (k - rate) * .4;
            }
            margin = d;
            marginAt = now;
            lastNeed = need;
        }
        /// The fuel it needs to get home from here, worked out on another core. That sum gets a planet of its own, because
        /// this one's turning is written afresh every step.
        void AskNeed(double m, double now)
        {
            nextNeed = now + .7;
            busy = true;
            tower = Tower.Find(vessel.mainBody);
            CheckEngines();
            var q = Make();
            q.w = new World { mu = q.w.mu, radius = q.w.radius, top = q.w.top, spin = q.w.spin, air = q.w.air };
            q.b.dry = m - fuel;
            Aim(q, -28);
            V3 r = U.V(vessel.CoMD - vessel.mainBody.position), v = U.V(vessel.srf_velocity);
            ThreadPool.QueueUserWorkItem(
                _ =>
                {
                    try
                    {
                        need = q.FuelNeeded(r, v);
                    }
                    catch (Exception e)
                    {
                        need = 1e9;
                        U.Log("fuel check: " + e.Message);
                    }
                    busy = false;
                });
        }
        /// Only the fuel to get home is left, it is high enough, climbing on its own engines, and the next stage is this separation.
        bool MayLetGo()
        {
            bool due = need > 0 && need < 900 && fuel <= need;
            if (!letGo && !Hud.ShipAuto || sent || !due)
                return false;
            var dec = part.FindModuleImplementing<ModuleDecouple>();
            bool climbing = vessel.altitude > .25 * vessel.mainBody.atmosphereDepth && vessel.verticalSpeed > 0 &&
                            sets[0].EngineIgnited;
            return climbing && dec != null && !dec.isDecoupled && part.inverseStage == StageManager.CurrentStage - 1;
        }
        public override string GetInfo()
        {
            return "Flies Super Heavy back after separation. Launched from Starbase, the tower catches it; launched from " +
                   "elsewhere, it lands where it took off.";
        }
    }
}
