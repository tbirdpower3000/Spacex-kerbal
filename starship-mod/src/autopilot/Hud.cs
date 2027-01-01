// The HUD in flight: which ship has a pilot, its switches, time warp, and changing seats. HudText.cs fills in what it says,
// HudDraw.cs and Panel.cs draw it, ShipPilot.cs flies Starship.
// Each ship has its own Autopilot/Manual switch. Starship starts on Manual: nothing flies it unless its switch is turned on, and
// touching a flight key turns it off again. Super Heavy starts on Autopilot. Its switch only changes when clicked, because one
// knocked key in the landing burn would lose the catch.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using KSP.UI.Screens;
using StarshipHelm;
namespace StarshipAutopilot
{
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public partial class Hud : MonoBehaviour, IPen
    {
        static ModuleBoosterReturn b;
        static string note = "", home = "";
        static double due = -1;
        static bool dueTower;
        static Guid rideShip;
        static bool riding;
        static ConfigNode result;
        static double resultAt;
        /// The switch: both ships come down beside the tower first. Off: straight to its arms.
        public static bool Beside = true;
        public static bool ShipAuto; // Starship's switch: off unless the person turns it on
        public static void Pending(double at)
        {
            due = at;
            dueTower = true;
        }
        public static void NoRide()
        {
            riding = false;
            result = null;
            ShipAuto = false;
        }
        public static void Show(ModuleBoosterReturn m)
        {
            b = m;
            note = home = "";
        }
        public static void Later(double at, bool tower)
        {
            due = at;
            dueTower = tower;
            note = "";
        }
        public static void Home()
        {
            due = -1;
            home = "Back on the tower";
            ScreenMessages.PostScreenMessage("Super Heavy is home.", 6);
        }
        public static void Done(ModuleBoosterReturn m)
        {
            home = m.OnTower ? "Caught by the tower" : m.Moved ? "Landed away from the tower" : "Landed where it took off";
            ScreenMessages.PostScreenMessage("Super Heavy: " + home + "!", 6);
            if (riding)
            {
                result = m.Store();
                resultAt = Planetarium.GetUniversalTime();
            }
        }
        readonly Panel p = new Panel();
        ShipPilot pilot;
        bool first = true, hidden;
        float next, slow;
        Vector2 at = new Vector2(-1, -1), grab;
        bool drag;
        double keep = -1, least = -1, boostFull = 1, shipFull = 1;
        bool blocked;
        static string Notes
        {
            get {
                return KSPUtil.ApplicationRootPath + "GameData/StarshipV3/PluginData/hud.txt";
            }
        }
        // Why did a part blow up? KSP only says that it did, so write down the reason.
        void Why(EventReport r)
        {
            if (r != null && r.origin != null && r.origin.partInfo != null && r.origin.partInfo.name.StartsWith("Starship"))
                U.Log("part lost: " + r.origin.partInfo.name + ", " + r.eventType + ", other: " + r.other + ", " + r.msg +
                      ", craft " +
                      (r.origin.vessel != null ? r.origin.vessel.vesselName + " " + r.origin.vessel.geeForce.ToString("F1") + " g"
                                               : "?") +
                      ", skin " + r.origin.skinTemperature.ToString("F0") + " K");
        }
        void Reasons(bool add)
        {
            foreach (var e in new[] { GameEvents.onCrash, GameEvents.onCollision, GameEvents.onOverheat, GameEvents.onOverG,
                                      GameEvents.onOverPressure })
                if (add)
                    e.Add(Why);
                else
                    e.Remove(Why);
        }
        void Awake()
        {
            Reasons(true);
            GameEvents.onHideUI.Add(Hide);
            GameEvents.onShowUI.Add(Unhide);
            if (!riding && !Returning)
            {
                b = null;
                note = home = "";
                due = -1;
                ShipAuto = false;
            }
            Returning = false;
            p.fold = () =>
            {
                p.mini = !p.mini;
                Keep();
            };
            p.boost.set = SetBoost;
            p.ship.set = SetShip;
            p.setWarp = SetWarp;
            p.setSafe = SetSafe;
            p.setSpeeds = SetSpeeds;
            Ears.Wire(p);
            try
            {
                var a = File.ReadAllText(Notes).Split(' ');
                at = new Vector2(float.Parse(a[0], U.C), float.Parse(a[1], U.C));
                p.mini = a[2] == "1";
                p.warp = a.Length > 3 && a[3] == "1";
                p.speeds = a.Length > 4 ? Math.Max(0, Math.Min(Panel.Speeds.Length - 1, int.Parse(a[4], U.C))) : 0;
                p.safe = Beside = a.Length < 6 || a[5] != "0";
                p.story.open = Story.On && a.Length > 6 && a[6] == "1";
                if (a.Length < 6)
                    at.y -= 24 * K / Screen.height; // saved when the panel was one row lower
            }
            catch (Exception e)
            {
                U.Log("the panel starts in its usual place: " + e.Message); // the first time there is no such file yet
            }
            AutoWarp = p.warp;
            Listen();
        }
        static bool Returning;
        void Keep()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Notes));
                File.WriteAllText(Notes, at.x.ToString("F4", U.C) + " " + at.y.ToString("F4", U.C) + " " + (p.mini ? "1" : "0") +
                                             " " + (p.warp ? "1" : "0") + " " + p.speeds.ToString(U.C) + " " + (p.safe ? "1" : "0") +
                                             " " + (p.story.open ? "1" : "0"));
            }
            catch (Exception e)
            {
                U.Log("the panel's place isn't kept: " + e.Message);
            }
        }
        void OnDestroy()
        {
            Reasons(false);
            GameEvents.onHideUI.Remove(Hide);
            GameEvents.onShowUI.Remove(Unhide);
            if (pilot != null)
                pilot.Off();
            Helm.Leave(Me);
        }
        void Hide()
        {
            hidden = true;
        }
        void Unhide()
        {
            hidden = false;
        }
        void FixedUpdate()
        {
            if (!FlightGlobals.ready || FlightGlobals.ActiveVessel == null)
                return;
            OpenArms();
            var v = FlightGlobals.ActiveVessel;
            Man(v);
            Charge(v);
            if (pilot == null)
            {
                leave.Cancel();
                return;
            }
            if (!pilot.on || v.packed)
                pilot.Read();
            Leave(v);
            Engage();
            if (pilot.on && v.packed && BurnSoon(pilot.order) && TimeWarp.CurrentRateIndex > 0)
                TimeWarp.SetRate(0, false); // out of time warp in time for the next burn
            Warp(v);
            Slow(v);
        }
        /// Landing burns run at normal speed. KSP's fast physics takes steps up to four times as long, too coarse to steer a
        /// ship between a tower's arms.
        void Slow(Vessel v)
        {
            if (v.packed || TimeWarp.WarpMode != TimeWarp.Modes.LOW || TimeWarp.CurrentRateIndex == 0)
                return;
            if (!(pilot != null && pilot.Landing) && !(BoosterNear && b.Landing))
                return;
            TimeWarp.SetRate(0, true);
            ScreenMessages.PostScreenMessage("Normal time speed for the landing", 4);
            U.Log("time speed back to normal for the landing");
        }
        static bool BurnSoon(ShipOrder o)
        {
            double early = o.step == Step.Ready ? 40 + TimeWarp.CurrentRate * .1 : 40;
            return o.wait >= 0 && o.wait < early;
        }
        /// Arms that nothing has claimed go back to open.
        void OpenArms()
        {
            foreach (var t in Tower.All(FlightGlobals.GetHomeBody()))
                if (Time.time - t.claimed > 1)
                    t.Move(false, first ? 100 : Time.fixedDeltaTime);
            first = false;
        }
        /// The pilot it has is still the right one. A Moon lander or depot already clear of the air may have its last burn to come.
        bool Keeps(Vessel v)
        {
            return pilot.Good && pilot.v == v && (pilot.on && !pilot.Returns || ShipPilot.Hull(v) != null);
        }
        /// A pilot for the Starship that is being flown now, and none for anything else.
        void Man(Vessel v)
        {
            if (pilot != null && !Keeps(v))
            {
                if (pilot.v == v && pilot.on)
                    pilot.Give("You're in orbit. The autopilot leaves a space station alone.");
                if (!pilot.Returns && pilot.dropped != "")
                    ScreenMessages.PostScreenMessage(pilot.dropped, 8); // the panel goes away here
                pilot.Off();
                pilot = null;
            }
            if (pilot != null)
                return;
            var h = ShipPilot.Hull(v);
            if (h != null)
                pilot = new ShipPilot(v, h);
        }
        // ------------------------------------------------ another ship close by
        readonly Departure leave = new Departure();
        Vessel leaver;
        static string Taken
        {
            get {
                return Dock.Leaving ? "Backing away from the other ship first. Let it finish."
                                    : "Docking has the controls. Stop docking first.";
            }
        }
        static string DockWord
        {
            get {
                return Dock.Leaving ? "Backing away" : "Docking";
            }
        }
        static string StopWord
        {
            get {
                return Dock.Leaving ? "Stop" : "Stop docking";
            }
        }
        void StopDock()
        {
            leave.Cancel();
            Dock.Stop();
        }
        // Fly home starts only when no other ship is near, and steps back if one comes near before the braking burn.
        void Leave(Vessel v)
        {
            if (pilot.on)
            {
                Interrupt(v);
                return;
            }
            if (!leave.waiting)
                return;
            if (v != leaver)
            {
                leave.Cancel();
                return;
            }
            if (v.packed)
            {
                TimeWarp.SetRate(0, false);
                return;
            }
            string near = Neighbors.Near(v);
            Act act = leave.Next(near != null, Dock.Leaving, Time.time);
            if (act == Act.Go)
                StartHome();
            else if (act == Act.GiveUp)
                note = "Fly home didn't start: " + near + ". Back away on the thrusters, then press it again.";
            else if (act == Act.BackAway)
            {
                note = "Backing away first: " + near + ". Then Fly home starts by itself.";
                U.Log("Fly home waits: " + near + (Dock.Away() ? ", backing away" : ", no thruster control for it"));
            }
        }
        void Interrupt(Vessel v)
        {
            if (!pilot.BeforeBurn)
                return;
            string near = Neighbors.Near(v);
            double room = near == null && pilot.Turning ? Neighbors.Room(pilot.Burn) : 1e9;
            if (near == null && room >= Neighbors.BurnRoom)
                return;
            string why = near ?? "the braking burn would pass " + room.ToString("F0") + " m from another ship";
            TimeWarp.SetRate(0, false);
            U.Log("Fly home stops: " + why);
            pilot.Give("Fly home waits: " + why + ".");
            leaver = v;
            leave.Press();
        }
        // ------------------------------------------------ time warp
        // The autopilot asks KSP to warp once for each wait and stops in good time. Slow it down or stop it with KSP's own keys
        // and that wait is yours. Never while Super Heavy is flying: KSP would stop simulating it
        public static bool AutoWarp; // the switch, for the docking plugin to read
        double warpTo = -1, calm, asked;
        bool warpMine;
        float ran; // when it last ran fast. KSP sets its rate to 0 while it is still slowing down for the target, and that isn't
                   // the person stopping it
        /// Super Heavy is flying home nearby.
        static bool BoosterNear
        {
            get {
                return b != null && b.flying && b.Alone && b.vessel != null && b.vessel.loaded;
            }
        }
        void Warp(Vessel v)
        {
            double until = pilot != null && p.warp && !Dock.On && !BoosterNear ? pilot.Until() : -1,
                   t = Planetarium.GetUniversalTime();
            int rate = TimeWarp.CurrentRateIndex;
            if (until < 0)
            {
                calm = Time.realtimeSinceStartup;
                if (warpTo > 0 && rate > 0 && t > warpTo - 5)
                    TimeWarp.SetRate(0, false);
                warpTo = -1;
                warpMine = false;
                return;
            }
            if (warpTo > 0 && Math.Abs(until - warpTo) < 90)
            {
                Warping(v, rate, t, until);
                return;
            }
            if (rate > 0 || v.packed || until < t + 20 || Time.realtimeSinceStartup < calm + 3)
                return;
            warpTo = until;
            warpMine = false;
            asked = Time.realtimeSinceStartup;
            U.Log("time warp for " + (until - t).ToString("F0") + " s");
            TimeWarp.fetch.WarpTo(until);
        }
        /// In the warp it asked for: did the person stop it, or is it time to stop?
        void Warping(Vessel v, int rate, double t, double until)
        {
            if (rate > 0 || TimeWarp.CurrentRate > 1.01f || v.packed)
                ran = Time.realtimeSinceStartup;
            if (rate == 0 && !warpMine && Time.realtimeSinceStartup > Math.Max(asked + 4, ran + 3) && t < warpTo - 20)
            {
                warpMine = true;
                U.Log("time warp stopped early: left to the person for this wait");
            }
            else if (rate > 0 && t > until)
                TimeWarp.SetRate(0, false);
        }
        void SetWarp(bool to)
        {
            p.warp = AutoWarp = to;
            if (!to && warpTo > 0 && TimeWarp.CurrentRateIndex > 0)
            {
                TimeWarp.fetch.CancelAutoWarp(0);
                TimeWarp.SetRate(0, false);
            }
            warpTo = -1;
            warpMine = false;
            Keep();
        }
        // ------------------------------------------------ the switches
        void SetSafe(bool to)
        {
            p.safe = Beside = to;
            bool late = pilot != null && pilot.Landing || BoosterNear && b.Landing;
            note = late ? "It is landing already: the switch counts from the next landing." : "";
            U.Log("tower approach: " + (to ? "beside it first" : "straight in"));
            Keep();
        }
        void SetSpeeds(int to)
        {
            p.speeds = to;
            Keep();
        }
        void SetBoost(bool auto)
        {
            if (b == null)
                return;
            b.armed = auto;
            note = auto ? ""
                   : b.Alone && b.vessel != FlightGlobals.ActiveVessel
                       ? "Press Fly Super Heavy to take its controls. Until then the autopilot keeps flying it."
                       : "";
        }
        void SetShip(bool auto)
        {
            if (!auto)
                leave.Cancel();
            if (!auto)
            {
                if (other != null)
                    StopOther();
                if (pilot != null && pilot.on)
                    pilot.Give("Starship is yours.");
                ShipAuto = false;
                return;
            }
            if (other != null)
            {
                note = other.name + " flies this ship already. Press Stop first.";
                return;
            }
            if (pilot == null && !riding)
            {
                note = "There's no autopilot for this ship: it only flies Starships, Moon landers and depots, up to orbit. Super Heavy's works as usual.";
                return;
            }
            if (pilot == null)
            {
                note = "You're at Super Heavy's controls. Starship's autopilot takes over when you go back to it.";
                ShipAuto = true;
                return;
            }
            if (Dock.On)
            {
                note = Taken;
                return;
            }
            if (!pilot.Steers)
            {
                note = pilot.order != null && pilot.order.step == Step.InOrbit
                           ? "In orbit, press Fly home and the autopilot brings Starship back to Starbase."
                           : "The autopilot can't help here.";
                return;
            }
            note = "";
            pilot.dropped = "";
            ShipAuto = true;
        }
        // ------------------------------------------------ riding, and coming back
        void Ride()
        {
            var v = FlightGlobals.ActiveVessel;
            rideShip = v.id;
            result = null;
            GamePersistence.SaveGame(U.RideSave, HighLogic.SaveFolder, SaveMode.OVERWRITE);
            riding = true;
            note = "";
            U.Log("riding the booster; the ship is kept in the save \"" + U.RideSave + "\"");
            FlightGlobals.ForceSetActiveVessel(b.vessel);
        }
        void Back()
        {
            var game = GamePersistence.LoadGame(U.RideSave, HighLogic.SaveFolder, true, false);
            if (game == null || game.flightState == null)
            {
                note = "Couldn't open the save \"" + U.RideSave + "\".";
                return;
            }
            var l = game.flightState.protoVessels;
            l.RemoveAll(q => q.protoPartSnapshots.Any(s => U.Plain(s.partName) == U.Cluster) &&
                             q.protoPartSnapshots.All(s => !U.Rider(s.partName)) &&
                             q.protoPartSnapshots.Any(s => s.modules.Any(m => m.moduleName == "ModuleBoosterReturn" &&
                                                                              m.moduleValues.GetValue("flying") == "True")));
            int i = l.FindIndex(q => q.vesselID == rideShip);
            if (i < 0)
            {
                note = "Starship isn't in that save.";
                return;
            }
            if (result == null && b != null && b.vessel == FlightGlobals.ActiveVessel)
                result = b.Rest(out resultAt);
            if (result != null)
                Records.Carry(result, resultAt);
            riding = false;
            Returning = true;
            result = null;
            b = null;
            note = "";
            FlightDriver.StartAndFocusVessel(game, i);
        }
    }
}
