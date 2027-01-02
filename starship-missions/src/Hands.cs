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

        /// The rockets in this save that fit, by what their files hold.
        static List<string> Rockets(Predicate<string> fits)
        {
            var o = new List<string>();
            if (!Directory.Exists(Crafts)) return o;
            foreach (string file in Directory.GetFiles(Crafts, "*.craft"))
                if (fits(File.ReadAllText(file))) o.Add(Path.GetFileNameWithoutExtension(file));
            o.Sort(StringComparer.Ordinal);
            return o;
        }
        public static List<string> Tankers() { return Rockets(t => Rocket.Of(t) == Sort.Tanker); }
        /// The ships that can be launched first and then filled.
        public static List<string> Firsts() { return Rockets(t => Rocket.First(Rocket.Of(t), Link.Riders)); }
        public static List<string> Crewed() { return Rockets(Rocket.Crewed); }

        public static void Do(Act a, Bot bot, Flight f, double keep)
        {
            if (a != Act.Arm) U.Log(a + " for " + f.craft + " from " + f.site + ", " + f.stage);
            switch (a)
            {
                case Act.ToCenter: ToCenter(); break;
                case Act.WarpCenter: TimeWarp.fetch.WarpTo(Link.Coming(f.site) + 5); break;
                case Act.ClearPad: ClearPad(bot, f); break;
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
        /// The pad that is needed next, and Starbase's towers: only the bot's own tankers and boosters.
        static void ClearPad(Bot bot, Flight f)
        {
            var all = new HashSet<Vessel>(Ships.InYard());
            if (f.stage == Stage.Ready) all.UnionWith(Ships.OnPad(f.site));
            foreach (Vessel v in all) if (Ships.Used(v, bot)) Recover(v);
        }
        /// KSP's own recovery: refunds the ship in a career.
        public static void Recover(Vessel v)
        {
            U.Log("recovering " + v.GetDisplayName());
            ShipConstruction.RecoverVesselFromFlight(v.protoVessel, HighLogic.CurrentGame.flightState);
        }
        /// Tankers fly empty, and so does a Moon lander that a crewed ship will meet: its four seats are for them.
        /// The other ships take KSP's usual crew, if they have seats and somebody is free; nobody new is hired.
        static VesselCrewManifest Crew(ConfigNode craft, bool empty)
        {
            if (empty) return VesselCrewManifest.FromConfigNode(craft);
            return HighLogic.CurrentGame.CrewRoster.DefaultCrewForVessel(craft, null, false);
        }
        static void Launch(Bot bot, Flight f)
        {
            string file = Crafts + f.craft + ".craft";
            ConfigNode craft = ConfigNode.Load(file);
            if (craft == null) { U.Log("no rocket file " + f.craft); return; }
            bool empty = bot.Empty(f, Rocket.Of(File.ReadAllText(file)));
            FlightDriver.StartWithNewLaunch(file, HighLogic.CurrentGame.flagURL, f.site, Crew(craft, empty));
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
            if (n == null || Ships.Railed(n.vessel)) return;      // never in time warp: KSP would lose the other ship
            n.Undock();
            Focus(f);      // the docking plugin backs the flown ship away a moment later: that must be the tanker
        }
    }
}
