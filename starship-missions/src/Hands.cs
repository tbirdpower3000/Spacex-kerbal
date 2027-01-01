// What the bot does: presses the same buttons a player would. It never sets a speed, a position, an orbit or an amount of fuel.
using System;
using System.Collections.Generic;
using System.IO;
using StarshipRefuel;
using UnityEngine;
namespace StarshipMissions
{
    static class Hands
    {
        public static string Crafts { get { return KSPUtil.ApplicationRootPath + "saves/" + HighLogic.SaveFolder + "/Ships/VAB/"; } }

        /// The rockets in this save that the autopilot can fly and that have a docking port: tankers (true) or the others.
        public static List<string> Rockets(bool tankers)
        {
            var o = new List<string>();
            if (!Directory.Exists(Crafts)) return o;
            foreach (string file in Directory.GetFiles(Crafts, "*.craft"))
            {
                string text = File.ReadAllText(file);
                if (!text.Contains(".shipEngine_")) continue;
                bool probe = text.Contains("StarshipRefuel.portProbe");
                bool other = text.Contains("StarshipRefuel.portDrogue");
                if (tankers ? probe : other && !probe) o.Add(Path.GetFileNameWithoutExtension(file));
            }
            o.Sort(StringComparer.Ordinal);
            return o;
        }

        /// Rockets with our crew port, which fits the Moon lander's nose.
        public static List<string> Crewed()
        {
            return Rockets(false).FindAll(n => File.ReadAllText(Crafts + n + ".craft").Contains("StarshipCrew.portCrew"));
        }

        public static void Do(Act a, Bot bot, Flight f, List<uint> flown, double keep)
        {
            if (a != Act.Arm) U.Log(a + " for " + f.craft + " from " + f.site + ", " + f.stage);
            switch (a)
            {
                case Act.ToCenter: ToCenter(); break;
                case Act.WarpCenter: TimeWarp.fetch.WarpTo(Link.Coming(f.site) + 5); break;
                case Act.ClearPad: ClearPad(f, flown); break;
                case Act.Launch: Launch(bot, f); break;
                case Act.Arm: Aim(bot, f); Link.Arm(); break;
                case Act.LiftOff: Link.LiftOff(); break;
                case Act.Skip: LaunchWindow.Skip(); break;
                case Act.Focus: Focus(f); break;
                case Act.Dock: Aim(bot, f); Docking.Begin(); break;
                case Act.Send: Send(f, keep); break;
                case Act.Undock: Undock(f); break;
                case Act.FlyHome: Link.FlyHome(); break;
            }
        }
        // the same two steps as KSP's own "Space Center" button
        static void ToCenter()
        {
            GamePersistence.SaveGame("persistent", HighLogic.SaveFolder, SaveMode.OVERWRITE);
            HighLogic.LoadScene(GameScenes.SPACECENTER);
        }
        static void ClearPad(Flight f, List<uint> flown)
        {
            foreach (Vessel v in Ships.OnPad(f.site)) if (Ships.Used(v, flown)) Recover(v);
        }
        /// KSP's own recovery: refunds the ship in a career.
        public static void Recover(Vessel v)
        {
            U.Log("recovering " + v.GetDisplayName());
            ShipConstruction.RecoverVesselFromFlight(v.protoVessel, HighLogic.CurrentGame.flightState);
        }
        /// Tankers fly empty. The other ships take KSP's usual crew, if they have seats and somebody is free; nobody new is hired.
        static VesselCrewManifest Crew(ConfigNode craft, Kind kind)
        {
            if (kind == Kind.Fill) return VesselCrewManifest.FromConfigNode(craft);
            return HighLogic.CurrentGame.CrewRoster.DefaultCrewForVessel(craft, null, false);
        }
        static void Launch(Bot bot, Flight f)
        {
            string file = Crafts + f.craft + ".craft";
            ConfigNode craft = ConfigNode.Load(file);
            if (craft == null) { U.Log("no rocket file " + f.craft); return; }
            FlightDriver.StartWithNewLaunch(file, HighLogic.CurrentGame.flagURL, f.site, Crew(craft, bot.StepOf(f).kind));
        }
        static void Aim(Bot bot, Flight f)
        {
            Vessel w = Ships.Find(bot.StepOf(f).target);
            if (w != null && FlightGlobals.fetch.VesselTarget != (ITargetable)w) FlightGlobals.fetch.SetVesselTarget(w);
        }
        static void Focus(Flight f)
        {
            Vessel v = Ships.Find(f.ship);
            if (v == null) return;
            if (HighLogic.LoadedSceneIsFlight) { if (v.loaded) FlightGlobals.ForceSetActiveVessel(v); else FlightGlobals.SetActiveVessel(v); return; }
            GamePersistence.SaveGame("persistent", HighLogic.SaveFolder, SaveMode.OVERWRITE);
            FlightDriver.StartAndFocusVessel("persistent", FlightGlobals.Vessels.IndexOf(v));
        }
        static void Send(Flight f, double keep)
        {
            ModuleRefuelPort p = Ships.Port(FlightGlobals.ActiveVessel, f.ship);
            if (p == null) return;
            p.keep = (float)Math.Max(p.keep, keep);
            if (p.CanSend() > .1) p.Send();
        }
        static void Undock(Flight f)
        {
            ModuleRefuelPort p = Ships.Port(FlightGlobals.ActiveVessel, f.ship);
            ModuleDockingNode n = p == null ? null : p.Undockable();
            if (n == null) return;
            n.Undock();
            Focus(f);      // the docking plugin backs the flown ship away a moment later: that must be the tanker
        }
    }
}
