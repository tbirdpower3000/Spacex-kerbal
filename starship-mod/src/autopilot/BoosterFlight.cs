// Super Heavy's own flight home in the game: reads it, asks Core.cs, and works its engines, fins and arms.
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
    public partial class ModuleBoosterReturn
    {
        // ------------------------------------------------ on its own
        void Begin()
        {
            if (!FindEngines() || home == "")
            {
                state = "Can't fly home: " + (home == "" ? "it doesn't know where it launched from" : "no engines");
                U.Log(state);
                return;
            }
            flying = true;
            FindRider();
            double m;
            Weigh(out m, out fuel);
            tower = Tower.Find(vessel.mainBody);
            own.dry = m - fuel;
            moved = false;
            Fresh();
            g = Make();
            Aim(g, Vector3.Dot(vessel.CoM - part.partTransform.position, part.partTransform.up));
            if (vessel.verticalSpeed < -50)
                g.phase = vessel.dynamicPressurekPa > 1.5 ? Phase.Fins : Phase.Flip;
            lit = -1;
            Light(0);
            vessel.ActionGroups.SetGroup(KSPActionGroup.SAS, false);
            vessel.ActionGroups.SetGroup(KSPActionGroup.RCS, false);
            finsOut = false;
            vessel.vesselRanges = Far();
            vessel.OnFlyByWire += Fly;
            hooked = true;
            busy = false;
            answer = null;
            Hud.Show(this);
            if (OnTower && tower != null)
                tower.Ignore(vessel);
            try
            {
                Directory.CreateDirectory(KSPUtil.ApplicationRootPath + "GameData/StarshipV3/PluginData");
                csv = new StreamWriter(KSPUtil.ApplicationRootPath +
                                       "GameData/StarshipV3/PluginData/booster-flight.csv") { AutoFlush = true };
                csv.WriteLine("ut,phase,altitude_m,speed_ms,vertical_ms,above_target_m,miss_m,fuel_t,engines,throttle,q_kpa," +
                              "drag_area_m2,tilt_deg,off_centre_m,sideways_ms,pivot_m");
            }
            catch (Exception e)
            {
                U.Log("no flight log: " + e.Message);
            }
            U.Log("booster on its own at " + vessel.altitude.ToString("F0") + " m, " + vessel.srfSpeed.ToString("F0") + " m/s, " +
                  fuel.ToString("F0") + " t of fuel, " + own.dry.ToString("F0") + " t empty");
        }
        void Unhook()
        {
            if (hooked && on != null)
                on.OnFlyByWire -= Fly;
            hooked = false;
        }
        /// From a little before the landing burn until the arms have it.
        public bool Landing
        {
            get {
                return g != null && (g.phase >= Phase.Landing13 && g.phase < Phase.Caught || g.phase == Phase.Fins && Above() < 6000);
            }
        }
        // The booster's height above the real ground below it, measured from the ends of its engines, m
        double Above()
        {
            Transform t = part.partTransform;
            return vessel.radarAltitude - engineArm - Vector3.Dot(vessel.CoM - t.position, t.up) - 3;
        }
        bool Watching
        {
            get {
                return vessel.loaded && !vessel.packed && vessel.mainBody.pqsController != null;
            }
        }
        // It can't reach its place and lands on the ground below: from now on that is where it's going, for the display,
        // the saved game and the log.
        void Elsewhere()
        {
            moved = true;
            var b = vessel.mainBody;
            Vector3d p = b.position + new Vector3d(g.target.x, g.target.y, g.target.z);
            Quaternion q = Quaternion.Inverse(b.bodyTransform.rotation) * part.partTransform.rotation;
            home = string.Join(";", new[] { U.N(b.GetLatitude(p)), U.N(b.GetLongitude(p)), U.N(b.GetAltitude(p)), U.N(q.x),
                                            U.N(q.y), U.N(q.z), U.N(q.w), "0" });
            U.Log("lands on the ground below, " + Above().ToString("F0") + " m down: " + g.why);
            ScreenMessages.PostScreenMessage("Super Heavy: " + g.why, 8);
        }
        bool moved;
        public bool Moved
        {
            get {
                return moved;
            }
        }
        Craft Now()
        {
            double m;
            Weigh(out m, out fuel);
            inertia = Vehicle.Inertia(vessel);
            return new Craft { sees = Watching,
                               ground = Above(),
                               r = U.V(vessel.CoMD - vessel.mainBody.position),
                               v = U.V(vessel.srf_velocity),
                               nose = U.V((Vector3d)part.partTransform.up),
                               mass = m,
                               prop = fuel,
                               pivot = Math.Min(40, Vehicle.About(vessel, inertia, part.partTransform.forward) / m /
                                                        Math.Max(5, Arm)) };
        }
        void Tell(Phase was)
        {
            if (was == Phase.Wait && rider != null)
                U.Log("room to Starship when it turns: " + g.gap.ToString("F0") + " m");
            U.Log(g.phase + " at " + vessel.altitude.ToString("F0") + " m, " + vessel.srfSpeed.ToString("F0") + " m/s, miss " +
                  g.miss.ToString("F0") + " m, fuel " + fuel.ToString("F0") + " t, drag area " + g.b.cda.ToString("F0") + " m2 " +
                  g.why);
        }
        // How much of an engine set's push is still there: the share of its nozzles that still get any. They all push
        // equally. Not the sum of their shares, which stays the same when the working ones are raised to make up for it.
        double Well(int set)
        {
            var e = sets[set];
            return e == null ? 1 : Booster.Working(e.thrustTransformMultipliers);
        }
        void CheckEngines()
        {
            double w3 = Well(2), w13 = Well(1);
            if (Math.Abs(w3 - own.well3) > .01 || Math.Abs(w13 - own.well13) > .01)
                U.Log("Super Heavy's push now: center 3 " + w3.ToString("P0") + ", middle 13 " + w13.ToString("P0"));
            own.well3 = w3;
            own.well13 = w13;
            own.countOn = higherBurn ? Booster.Careful : 13;
            if (g == null)
                return;
            g.b.well3 = w3;
            g.b.well13 = w13;
            g.b.countOn = own.countOn;
        }
        // ------------------------------------------------ its onboard systems
        Tensor inertia;
        Navigator nav;
        public DragWatch air;
        double stepped; // when they last looked, s of game time
        bool astray, broken;
        /// How far its engines sit below the middle of its mass, m.
        double Arm
        {
            get {
                return engineArm + Vector3.Dot(vessel.CoM - part.partTransform.position, part.partTransform.up);
            }
        }
        void Fresh()
        {
            if (world == null)
                world = U.Planet(vessel.mainBody);
            nav = new Navigator(world);
            air = new DragWatch(world);
            stepped = Planetarium.GetUniversalTime();
            U.Log("booster: " + Vehicle.Tell(vessel));
        }
        /// Compares the readings with its own reckoning, and the drag with what was expected.
        void Onboard(ref Craft s)
        {
            double now = Planetarium.GetUniversalTime(), dt = now - stepped;
            stepped = now;
            nav.Check(ref s.r, ref s.v, ref s.nose, dt);
            if (nav.Astray != astray)
            {
                astray = nav.Astray;
                U.Log("booster: " + (astray ? "flying on its own reckoning, " + nav.fault : "its readings fit again"));
            }
            double push = sets.Where(x => x != null && x.EngineIgnited).Sum(x => (double)x.finalThrust),
                   area = DragWatch.BoosterArea(g.b, s.nose, s.v, air.Mach(s.r, s.v));
            air.Watch(s.r, s.v, s.mass, s.nose * push, area, dt);
            if (vessel == FlightGlobals.ActiveVessel)
                Shared.Set(air);
        }
        /// Weight and flight path, for the panel.
        public string Path
        {
            get {
                Vector3d speed = vessel.srf_velocity;
                double climb = Math.Atan2(vessel.verticalSpeed, vessel.horizontalSrfSpeed) * 57.29578;
                return "Mass " + vessel.totalMass.ToString("N0", U.C) + " t" +
                       (speed.magnitude < 1 ? "" : ", path " + climb.ToString("+0.0;-0.0;0.0", U.C) + "°");
            }
        }
        /// Where it hangs to the tower, in the tower's own axes.
        public Approach Near
        {
            get {
                return See(U.V(vessel.CoMD - vessel.mainBody.position), U.V(vessel.srf_velocity));
            }
        }
        Approach See(V3 r, V3 v)
        {
            Transform t = part.partTransform;
            return new TowerFrame(g.target, g.away).See(r, v, U.V((Vector3d)t.up), U.V((Vector3d)t.right));
        }
        float nextApproach;
        // ------------------------------------------------ one step
        void Fly(FlightCtrlState c)
        {
            if (g == null || vessel == null || vessel.packed || caught || lost)
                return;
            var s = Now();
            Aim(g, Vector3.Dot(vessel.CoM - part.partTransform.position, part.partTransform.up));
            g.gap = Gap();
            if (Time.time > nextApproach)
            {
                nextApproach = Time.time + .5f;
                Approach(g);
            }
            CheckEngines();
            var told = s;
            try
            {
                Onboard(ref s);
                broken = false;
            }
            catch (Exception e)
            { // the guidance flies on without them
                s = told;
                if (!broken)
                    U.Log("booster: the onboard checks failed: " + e);
                broken = true;
            }
            var was = g.phase;
            bool mine = Hands;
            Seat(c, s, mine);
            last = Guarded(s);
            state = mine ? "You're flying" : Words(g);
            Prepare();
            if (g.phase != was)
                Tell(was);
            if (g.phase == Phase.Lost)
            {
                Lose(c, mine);
                return;
            }
            if (!mine)
                Steer(c);
            Note(s);
            if (!Held(s))
                return;
            Light(0);
            c.mainThrottle = 0;
            if (vessel == FlightGlobals.ActiveVessel)
                FlightInputHandler.state.mainThrottle = 0;
            Caught();
        }
        /// The arms have it, or it stands on the ground.
        bool Held(Craft s)
        {
            return OnTower ? tower != null && tower.Closed && g.InReach(s) : vessel.Landed && g.height < 3;
        }
        /// The tower's truss out of the way, and the grid fins open.
        void Prepare()
        {
            if (OnTower && tower != null && g.height < 3000 && Time.time > nextIgnore)
            {
                nextIgnore = Time.time + 1;
                tower.Ignore(vessel);
            } // again and again: KSP forgets it when Starbase is switched off for being far away
            if (finsOut || g.phase < Phase.Coast || g.phase >= Phase.Caught)
                return;
            finsOut = true; // once, so folding them by hand afterwards still works
            ModuleGridFin.All(vessel, true);
            U.Log("opening the grid fins at " + vessel.altitude.ToString("F0") + " m");
        }
        void Lose(FlightCtrlState c, bool mine)
        {
            lost = true;
            flying = false;
            if (mine)
                return;
            Light(0);
            c.mainThrottle = 0;
        }
        /// Who has the controls. When that changes, or a person flies it, the guidance looks afresh at where it is.
        void Seat(FlightCtrlState c, Craft s, bool mine)
        {
            double wind = vessel.dynamicPressurekPa;
            if (mine != handsWas)
            {
                handsWas = mine;
                g.Again(s, wind);
                U.Log(mine ? "you have the booster" : "the autopilot has the booster");
                vessel.ActionGroups.SetGroup(KSPActionGroup.SAS, mine);
                if (mine)
                    FlightInputHandler.state.mainThrottle = c.mainThrottle = (float)(lit > 0 ? last.throttle : 0);
            }
            if (!mine)
                return;
            if (c.mainThrottle < .01f || lit <= 0)
                g.EnginesCut();
            if (Time.time <= nextAgain)
                return;
            nextAgain = Time.time + 2;
            if (g.phase == Phase.Coast || g.phase >= Phase.Landing13 || wind > 1.5)
                g.Again(s, wind);
        }
        void Steer(FlightCtrlState c)
        {
            if (last.engines > 0)
                Light(last.engines);
            c.mainThrottle = last.engines > 0 ? (float)last.throttle : 0;
            Transform t = part.partTransform;
            Vector3 roll = OnTower && tower != null ? tower.root.right : t.right;
            V3 e = Attitude.Error(U.V((Vector3d)t.up), last.nose, U.V((Vector3d)t.right), U.V((Vector3d)roll));
            double F = sets.Where(x => x != null && x.EngineIgnited).Sum(x => (double)x.finalThrust), gim = F * .139 * Arm;
            Vector3 most = new Vector3((float)gim, (float)(F * .139 * 1.4), (float)gim), p, n;
            foreach (var q in vessel.parts)
                foreach (var md in q.Modules)
                    if (md is ModuleReactionWheel || md is ModuleGridFin)
                    {
                        ((ITorqueProvider)md).GetPotentialTorque(out p, out n);
                        most += new Vector3(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z));
                    }
            Vehicle.Steer(vessel, c, inertia, e, most);
        }
        /// A line for the flight log, twice a second.
        void Note(Craft s)
        {
            double ut = Planetarium.GetUniversalTime();
            if (csv == null || ut < nextLog)
                return;
            nextLog = ut + .5;
            Approach a = See(s.r, s.v);
            csv.WriteLine(string.Join(
                ",", new[] { ut.ToString("F2", U.C), g.phase.ToString(), vessel.altitude.ToString("F1", U.C),
                             vessel.srfSpeed.ToString("F1", U.C), vessel.verticalSpeed.ToString("F1", U.C),
                             g.height.ToString("F1", U.C), g.miss.ToString("F1", U.C), fuel.ToString("F1", U.C),
                             last.engines.ToString(), last.throttle.ToString("F2", U.C),
                             vessel.dynamicPressurekPa.ToString("F2", U.C), g.b.cda.ToString("F0", U.C),
                             Vector3.Angle(part.partTransform.up, vessel.upAxis).ToString("F1", U.C),
                             a.Aside.ToString("F2", U.C), a.Drift.ToString("F2", U.C), s.pivot.ToString("F1", U.C) }));
        }
        public static string Words(Guide g)
        {
            switch (g.phase)
            {
            case Phase.Wait:
                return "Waiting for Starship to pull clear";
            case Phase.Flip:
                return "Turning round";
            case Phase.Boostback:
                return "Burning back towards the tower";
            case Phase.Coast:
                return "Coasting back";
            case Phase.Fins:
                return "Falling, steering with the grid fins";
            case Phase.Landing13:
                return "Landing burn, 13 engines";
            case Phase.Landing3:
                return g.Outside ? "Beside the tower, checking before it goes in" : g.check && !g.here ? "In between the arms" : "Landing burn, 3 engines";
            case Phase.Hold:
                return "Between the arms";
            case Phase.Lost:
                return "Lost: " + g.why;
            default:
                return "Home";
            }
        }
        // ------------------------------------------------ caught
        void Caught()
        {
            caught = true;
            flying = false;
            g.phase = Phase.Caught;
            Unhook();
            U.Log((OnTower ? "CAUGHT" : "LANDED") + " with " + fuel.ToString("F0") + " t of fuel left");
            if (csv != null)
            {
                csv.Close();
                csv = null;
            }
            Keep();
            if (OnTower)
                Grab(false);
            Hud.Done(this);
        }
        void Keep()
        {
            state = OnTower ? "Caught by the tower" : "Landed";
            if (OnTower)
                Stay();
        }
        void OffRails(Vessel v)
        {
            if (v == vessel && caught && OnTower)
            {
                Keep();
                Grab(true);
            }
        }    }
}
