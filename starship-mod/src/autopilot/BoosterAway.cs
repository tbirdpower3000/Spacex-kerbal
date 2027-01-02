// Super Heavy too far away for KSP to simulate: the rest of its flight as a calculation, and the booster as a saved craft.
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
        // ------------------------------------------------ too far away for KSP: calculate the rest
        void HandOver()
        {
            busy = true;
            var q = g.Copy();
            q.Straight(); // only worked out: nothing comes near the tower
            var s = Now();
            Aim(q, Vector3.Dot(vessel.CoM - part.partTransform.position, part.partTransform.up));
            double ut = Planetarium.GetUniversalTime();
            U.Log("handing over to calculation in phase " + g.phase + ", " + s.prop.ToString("F0") + " t left");
            ThreadPool.QueueUserWorkItem(
                _ =>
                {
                    var a = new Answer { ut = ut };
                    try
                    {
                        a.ok = q.Finish(s, out a.time, out a.left);
                        a.why = q.why;
                    }
                    catch (Exception e)
                    {
                        a.why = e.Message;
                    }
                    answer = a;
                });
        }
        void Arrive(Answer a)
        {
            if (!a.ok)
            {
                lost = true;
                flying = false;
                state = "Lost: " + a.why;
                U.Log("the calculated flight failed: " + a.why);
                ScreenMessages.PostScreenMessage("Super Heavy won't make it back: " + a.why, 8);
                return;
            }
            Park(a.left);
            var n = Store();
            Records.Add(n, a.ut + a.time);
            U.Log("calculated: back in " + a.time.ToString("F0") + " s with " + a.left.ToString("F0") + " t");
            Hud.Later(a.ut + a.time, OnTower);
            vessel.Die();
        }
        /// Leaving the booster before it's home: work out the rest of its flight now. Null if it wouldn't make it.
        public ConfigNode Rest(out double at)
        {
            at = 0;
            if (!flying || g == null || vessel == null || vessel.packed)
                return null;
            var q = g.Copy();
            q.Straight(); // only worked out: nothing comes near the tower
            var s = Now();
            Aim(q, Vector3.Dot(vessel.CoM - part.partTransform.position, part.partTransform.up));
            double t, left;
            bool ok = q.Finish(s, out t, out left);
            U.Log("left the booster in phase " + g.phase + "; the calculated rest of its flight " +
                  (ok ? "gets it home in " + t.ToString("F0") + " s with " + left.ToString("F0") + " t" : "fails: " + q.why));
            if (!ok)
                return null;
            at = Planetarium.GetUniversalTime() + t;
            Park(left);
            return Store();
        }
        void Park(double left)
        {
            caught = true;
            flying = false;
            Unhook();
            ModuleGridFin.All(vessel, true);
            double have = 0;
            foreach (var p in Mine())
                foreach (var r in p.Resources)
                    if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer")
                        have += r.amount * r.info.density;
            double k = have > 0 ? Math.Min(1, left / have) : 0;
            foreach (var p in Mine())
                foreach (var r in p.Resources)
                    if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer")
                        r.amount *= k;
            Light(0);
        }
        /// This booster as a saved craft standing where it comes home.
        public ConfigNode Store()
        {
            var pv = vessel.BackupVessel();
            var n = new ConfigNode("VESSEL");
            pv.Save(n);
            var h = Home();
            Action<string, string> set = (a, b) => n.SetValue(a, b, true);
            var q = vessel.mainBody.pqsController;
            set("sit", "LANDED");
            set("landed", "True");
            set("splashed", "False");
            set("landedAt", OnTower ? "Starbase" : "KSC");
            set("displaylandedAt", OnTower ? "Starbase" : "KSC");
            set("skipGroundPositioning", "True");
            set("vesselSpawning", "False");
            set("lat", U.N(h[0]));
            set("lon", U.N(h[1]));
            set("alt", U.N(h[2]));
            set("hgt", "-1");
            set("rot", string.Join(",", h.Skip(3).Take(4).Select(U.N).ToArray()));
            set("nrm", "0,1,0");
            set("prst", "True");
            if (q != null)
            {
                set("PQSMin", q.minLevel.ToString());
                set("PQSMax", q.maxLevel.ToString());
            }
            var o = n.GetNode("ORBIT");
            if (o != null)
                o.SetValue("REF", vessel.mainBody.flightGlobalsIndex.ToString(), true);
            return n;
        }
    }
}
