// The bot's wires to the autopilot and HUD (StarshipAutopilot.dll), looked up by name so that neither plugin needs the other to load.
// If a name is missing the bot refuses to start and says which one.
using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
namespace StarshipMissions
{
    static class Link
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static bool looked;
        static Type hud, pilotType, records;
        static FieldInfo shipAuto, pilot, waiting, isOn, dropped, list, me;
        static MethodInfo flyHome, setWarp, liftOff;
        static PropertyInfo homeward;
        static UnityEngine.Object found;
        public static string Missing = "";
        /// The installed autopilot flies the Moon lander and the depot to orbit too (hud-29 or newer).
        public static bool Riders { get; private set; }

        static T Need<T>(T x, string name) where T : class
        {
            if (x == null) Missing += (Missing == "" ? "" : ", ") + name;
            return x;
        }
        static Type Find(string name)
        {
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
            {
                Type t = a.assembly.GetType(name, false);
                if (t != null) return t;
            }
            return null;
        }
        public static bool Ready
        {
            get
            {
                if (!looked) Look();
                return Missing == "";
            }
        }
        static void Look()
        {
            looked = true;
            hud = Need(Find("StarshipAutopilot.Hud"), "the Starship autopilot");
            pilotType = Need(Find("StarshipAutopilot.ShipPilot"), "ShipPilot");
            records = Need(Find("StarshipAutopilot.Records"), "Records");
            if (hud == null || pilotType == null || records == null) return;
            shipAuto = Need(hud.GetField("ShipAuto", Any), "ShipAuto");
            pilot = Need(hud.GetField("pilot", Any), "pilot");
            flyHome = Need(hud.GetMethod("FlyHome", Any, null, Type.EmptyTypes, null), "FlyHome");
            setWarp = Need(hud.GetMethod("SetWarp", Any, null, new[] { typeof(bool) }, null), "SetWarp");
            liftOff = Need(pilotType.GetMethod("LiftOff", Any, null, Type.EmptyTypes, null), "LiftOff");
            waiting = Need(pilotType.GetField("waiting", Any), "waiting");
            isOn = Need(pilotType.GetField("on", Any), "on");
            dropped = Need(pilotType.GetField("dropped", Any), "dropped");
            homeward = Need(pilotType.GetProperty("GoingHome", Any), "GoingHome");
            Riders = pilotType.GetProperty("Returns", Any) != null;
            me = Need(records.GetField("me", Any), "Records.me");
            list = Need(records.GetField("list", Any), "Records.list");
            if (Missing != "") U.Log("the autopilot doesn't fit this bot, missing: " + Missing);
        }
        static object Hud
        {
            get
            {
                if (found == null) found = UnityEngine.Object.FindObjectOfType(hud);
                return found;
            }
        }
        static object Pilot { get { return Hud == null ? null : pilot.GetValue(Hud); } }

        public static bool On { get { return Pilot != null && (bool)isOn.GetValue(Pilot); } }
        public static bool Homeward { get { return Pilot != null && (bool)homeward.GetValue(Pilot, null); } }
        public static string Dropped { get { return Pilot == null ? "" : (string)dropped.GetValue(Pilot) ?? ""; } }

        /// The HUD's switches, as the player would set them: autopilot, auto time warp, and "Wait for the window" on the pad.
        public static void Arm()
        {
            if (Hud == null) return;
            shipAuto.SetValue(null, true);
            setWarp.Invoke(Hud, new object[] { true });
            if (On) waiting.SetValue(Pilot, true);
        }
        public static void LiftOff() { if (On) liftOff.Invoke(Pilot, null); }
        public static void FlyHome() { if (Hud != null) flyHome.Invoke(Hud, null); }
        /// Hands the ship back when the player pauses the bot on the pad, so that it doesn't lift off by itself.
        public static void Disarm() { if (Pilot != null) waiting.SetValue(Pilot, false); }

        /// When the next calculated booster lands on this pad, s on the game's clock; -1 when none is due.
        public static double Coming(string site)
        {
            object r = me.GetValue(null);
            if (r == null) return -1;
            double first = -1;
            foreach (ConfigNode b in (IEnumerable)list.GetValue(r))
            {
                ConfigNode v = b.GetNode("VESSEL");
                double at;
                if (v == null || !U.Number(b.GetValue("arrives"), out at)) continue;
                bool tower = v.GetValue("landedAt") == Bot.Starbase;
                if (tower == (site == Bot.Starbase) && (first < 0 || at > first)) first = at;
            }
            return first;
        }
    }
}
