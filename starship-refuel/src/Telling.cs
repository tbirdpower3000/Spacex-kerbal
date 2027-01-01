// Docking's side of the shared notice (starship-helm/src/Helm.cs): it asks for the ship, says at every step what it does and what it
// waits for, and writes down each decision for the player with the numbers behind it.
using System;
using StarshipHelm;
using UnityEngine;

namespace StarshipRefuel
{
    public partial class Docker
    {
        const string Me = "Docking";
        internal readonly Waits waits = new Waits();

        /// Asks for the ship. Whatever autopilot had it lets go now.
        static bool Mine(Vessel a)
        {
            Helm.Clock = () => Time.time;
            Helm.Log = Log;
            string no = Helm.Take(new Notice { name = Me, ship = a.id, doing = "Getting ready", stop = Lose });
            if (no != null)
                ScreenMessages.PostScreenMessage(no, 6f);
            return no == null;
        }

        static void Lose(string why)
        {
            if (Docking.On)
                Docking.me.End("Docking stopped: " + why);
        }

        static void Note(string text)
        {
            Helm.Say(Me, Planetarium.GetUniversalTime(), text);
        }

        /// s of game time when the engines start next, or -1.
        double Burn(double now)
        {
            return dock == null && order != null && order.push <= 0 && order.burn > now ? order.burn : -1;
        }

        /// There is a wait to skip, and the button for it hasn't been pressed yet.
        internal bool Skippable
        {
            get
            {
                double now = Planetarium.GetUniversalTime(), burn = Burn(now), until = burn > 0 ? burn - Helm.Early : order != null ? order.warpTo : -1;
                return dock == null && order != null && order.push <= 0 && until > now + 15 && TimeWarp.CurrentRateIndex == 0 && !waits.pressed;
            }
        }

        void Tell(double now)
        {
            if (v == null || it == null)
                return;
            double burn = Burn(now), next = burn > 0 ? burn : dock == null && order != null && order.warpTo > now ? order.warpTo : -1;
            Notice n = new Notice { name = Me, ship = v.id, doing = Title(), detail = Detail(), next = next, burn = burn > 0, stop = Lose };
            if (Skippable)
                n.skip = waits.Press;
            Helm.Tell(n);
        }

        /// What begins now and why.
        void Explain(double now)
        {
            string far = (Far() / 1000).ToString("F1") + " km away";
            switch (meet.way)
            {
                case Way.Plane:
                    Note("The two orbits are tilted " + (meet.planeAngle * 57.3).ToString("F2") + " degrees apart."
                        + " Burning where they cross puts them in one plane.");
                    break;
                case Way.Plan:
                    Note((meet.why.Length > 0 ? meet.why : "Looking for the cheapest way to " + it.GetDisplayName()) + ".");
                    break;
                case Way.Wait:
                    Note("Found it: " + meet.need.ToString("F0") + " m/s in all, arriving in " + Long(meet.t2 - now) + ". There is fuel for "
                        + meet.budget.ToString("F0") + " m/s.");
                    break;
                case Way.Burn:
                    Note("Engines on: " + meet.dv1.ToString("F1") + " m/s puts it on a path to the other ship, " + far + ".");
                    break;
                case Way.Coast:
                    Note("On the way, " + far + ". Looking at the course again at half time.");
                    break;
                case Way.Fix:
                    Note("Course check, " + far + ": taking out what the last burn left over.");
                    break;
                case Way.Brake:
                    Note("Close: " + far + ". Slowing down to stop beside it, never faster than it can stop.");
                    break;
                case Way.There:
                    Note("Beside it, " + Far().ToString("F0") + " m away. From here only the thrusters push.");
                    break;
            }
        }
    }
}
