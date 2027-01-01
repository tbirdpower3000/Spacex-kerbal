// Boosters on their way home while nobody is near: kept in the saved game, and put on the tower when they arrive.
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
    /// Boosters whose flight home is being calculated. Kept in the saved game until they arrive.
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT, GameScenes.TRACKSTATION, GameScenes.SPACECENTER)]
    public class Records : ScenarioModule
    {
        static Records me;
        static ConfigNode carry;
        static double carryAt;
        readonly List<ConfigNode> list = new List<ConfigNode>();
        float next;
        public override void OnAwake()
        {
            base.OnAwake();
            me = this;
            if (!HighLogic.LoadedSceneIsFlight)
                Hud.NoRide();
        }
        public static void Add(ConfigNode v, double at)
        {
            if (me == null)
                return;
            var n = new ConfigNode("BOOSTER");
            n.AddValue("arrives", U.N(at));
            n.AddNode(v);
            me.list.Add(n);
        }
        public static bool Coming
        {
            get {
                return me != null &&
                       me.list.Any(b =>
                                   {
                                       var v = b.GetNode("VESSEL");
                                       return v != null &&
                                              v.GetNodes("PART").Any(p => p.GetNodes("MODULE").Any(
                                                                         m => m.GetValue("name") == "ModuleBoosterReturn" &&
                                                                              (m.GetValue("home") ?? "").EndsWith(";1")));
                                   });
            }
        } // a booster due at the first tower
        public static void Carry(ConfigNode v, double at)
        {
            carry = v;
            carryAt = at;
        }
        public override void OnLoad(ConfigNode n)
        {
            list.Clear();
            foreach (var b in n.GetNodes("BOOSTER"))
                list.Add(b.CreateCopy());
            if (carry != null)
            {
                Add(carry, carryAt);
                carry = null;
            }
        }
        public override void OnSave(ConfigNode n)
        {
            foreach (var b in list)
                n.AddNode(b.CreateCopy());
        }
        void Update()
        {
            if (list.Count == 0 || Time.realtimeSinceStartup < next || HighLogic.CurrentGame == null ||
                HighLogic.CurrentGame.flightState == null || (HighLogic.LoadedSceneIsFlight && !FlightGlobals.ready))
                return;
            next = Time.realtimeSinceStartup + 1;
            double now = Planetarium.GetUniversalTime();
            foreach (var b in list.ToArray())
            {
                double at;
                if (!double.TryParse(b.GetValue("arrives"), NumberStyles.Float, U.C, out at))
                    continue;
                if (at > now)
                {
                    Hud.Pending(at);
                    continue;
                }
                list.Remove(b);
                try
                {
                    var pv = new ProtoVessel(b.GetNode("VESSEL"), HighLogic.CurrentGame);
                    pv.Load(HighLogic.CurrentGame.flightState);
                    U.Log("booster is home: " + pv.vesselName);
                    Hud.Home();
                }
                catch (Exception e)
                {
                    U.Log("could not put the booster on the tower: " + e);
                }
            }
        }
    }
}
