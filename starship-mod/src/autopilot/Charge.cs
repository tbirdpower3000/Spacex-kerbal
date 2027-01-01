// Who has the controls. Every autopilot of ours says so in one shared notice (starship-helm/src/Helm.cs); here the panel's own one
// says it, and the panel shows whoever has the ship, with its keys to skip a wait and to stop it. It also fills in the list of what
// they are doing, which Story.cs draws.
using System;
using System.Collections.Generic;
using System.Linq;
using StarshipHelm;
using UnityEngine;
namespace StarshipAutopilot
{
    public partial class Hud
    {
        const string Me = "Autopilot", Big = "Super Heavy";
        const double Shortest = 20; // s, a wait too short for a button
        bool told;                  // our notice is up
        Notice other;               // another autopilot that has this ship, or null: then it is ours or the player's
        void Listen()
        {
            Helm.Clock = () => Time.time;
            Helm.Log = U.Log;
            p.story.flip = () =>
            {
                p.story.open = !p.story.open;
                Keep();
            };
        }
        /// Every physics step: who has the ship, and our own notice.
        void Charge(Vessel v)
        {
            Notice n = Helm.Who(v.id);
            other = n == null || n.name == Me ? null : n;
            bool mine = pilot != null && pilot.on;
            if (mine)
                Helm.Tell(Ours(v));
            else if (told)
                Helm.Leave(Me);
            told = mine;
            if (pilot != null)
                Explain();
            if (b != null && b.g != null && b.flying)
                ExplainBooster();
        }
        /// Turns our autopilot on, if its switch is on and no other one has the ship.
        void Engage()
        {
            if (!ShipAuto || pilot.on || Dock.On)
                return;
            if (other != null)
                ShipAuto = false; // it took the ship since: our switch doesn't come back by itself when it is done
            else
                pilot.Take();
        }
        Notice Ours(Vessel v)
        {
            double until = pilot.Until(), now = Planetarium.GetUniversalTime(), fire = pilot.Fires;
            return new Notice {
                name = Me,
                ship = v.id,
                doing = p.big,
                detail = p.small,
                next = fire > now ? fire : until > now ? until : -1,
                burn = fire > now,
                firm = pilot.Busy,
                skip = CanSkip ? (Action)Skip : null,
                stop = pilot.Give,
            };
        }
        // ------------------------------------------------ skipping a wait
        /// Where a skip ends, s of game time, or -1. Still turning to the braking burn: early enough to finish the turn afterwards.
        double SkipTo
        {
            get {
                double until = pilot.Until();
                return until > 0                      ? until
                       : pilot.order.step == Step.Ready ? pilot.now.time + pilot.order.wait - Turning
                                                      : -1;
            }
        }
        const double Turning = 95; // s before the engines start, room to turn round
        bool CanSkip
        {
            get {
                return Story.On && pilot != null && pilot.on && pilot.order != null && !BoosterNear && TimeWarp.CurrentRateIndex == 0 &&
                       SkipTo > Planetarium.GetUniversalTime() + Shortest;
            }
        }
        void Skip()
        {
            if (CanSkip)
                TimeWarp.fetch.WarpTo(SkipTo);
        }
        void SkipKey()
        {
            if (CanSkip)
                p.keys.Insert(0, new Press(pilot.Fires > 0 ? "Skip to the burn" : "Skip ahead", Skip, false, true));
        }
        // ------------------------------------------------ another autopilot has the ship
        /// Fills the panel with what that one does, and returns the line at the bottom. Empty: no other one has it, or the panel is about Super Heavy.
        string Theirs(bool booster)
        {
            if (pilot != null && pilot.on)
                p.brief = Me + ": " + p.big;
            if (!Story.On || other == null || booster)
                return "";
            string line = Helm.Line(other, Planetarium.GetUniversalTime());
            int cut = other.name.Length + 2;
            Say(other.name, line.Length > cut ? char.ToUpperInvariant(line[cut]) + line.Substring(cut + 1) : line, other.detail);
            p.brief = p.ship.status = line;
            p.ship.auto = true;
            p.aim = false;
            p.keys.Clear();
            if (other.skip != null)
                p.keys.Add(new Press(Helm.SkipWord(other), other.skip, false, true));
            if (other.stop != null)
                p.keys.Add(new Press("Stop", StopOther, false, other.skip == null));
            return other.name + " has the controls. Press Stop or Manual and the ship is yours.";
        }
        void StopOther()
        {
            leave.Cancel();
            if (other != null && other.stop != null)
                other.stop("You took over.");
            other = null;
        }
        // ------------------------------------------------ the list
        void Tell(string name, string text)
        {
            Helm.Say(name, Planetarium.GetUniversalTime(), text);
        }
        /// The list as the panel shows it: this flight's lines, with the time since liftoff, and what goes on now.
        void Pages(Vessel v)
        {
            p.story.rows.Clear();
            if (!p.story.open)
                return;
            double now = Planetarium.GetUniversalTime(), zero = now - v.missionTime;
            foreach (Said s in Helm.Lines())
                if (s.time >= zero - 60)
                    p.story.rows.Add(new Row { time = Since(s.time - zero), who = s.name, text = s.text });
            Notice n = Helm.Who(v.id);
            string line = n == null ? "You're flying. No autopilot has the controls." : Helm.Line(n, now);
            if (n != null && line.Length > n.name.Length + 2)
                line = char.ToUpperInvariant(line[n.name.Length + 2]) + line.Substring(n.name.Length + 3);
            p.story.rows.Add(new Row { time = "Now", who = n == null ? "" : n.name, text = line, now = true });
        }
        static string Since(double t)
        {
            int s = (int)Math.Max(0, t);
            return "T+" + (s >= 3600 ? (s / 3600) + ":" : "") + (s / 60 % 60).ToString("00") + ":" + (s % 60).ToString("00");
        }
        // what was last said, to say each thing once
        string step = "", plan = "", phase = "";
        bool joinedWas;
        ShipPilot sayer;
        void Explain()
        {
            bool joined = pilot.booster != null;
            if (sayer != pilot)
            {
                sayer = pilot;
                step = plan = "";
                joinedWas = joined;
            }
            if (joinedWas && !joined && b != null)
                Tell(Me, "Separated. Super Heavy has " + b.Fuel().ToString("F0") + " t left for its own way home.");
            joinedWas = joined;
            string s = !pilot.on || pilot.order == null ? "" : Doing(pilot.order);
            string key = s == "" ? "" : pilot.order.step + (pilot.GoingHome ? " " + pilot.guide.ret.way : "");
            if (key != step && s != "")
                Tell(Me, s);
            if (key == "" && step != "" && pilot.dropped != "")
                Tell(Me, pilot.dropped);
            step = key;
            Replan();
        }
        /// The flight computer changed its mind: lower orbit, dumping fuel, coming down.
        void Replan()
        {
            string key = pilot.on ? pilot.computer.plan + pilot.computer.warning : "";
            if (key != plan && key != "" && (pilot.computer.plan != Plan.Orbit || pilot.computer.warning != "") && pilot.computer.say != "")
                Tell(Me, "Change of plan. " + pilot.computer.say);
            plan = key;
        }
        string Doing(ShipOrder o)
        {
            string top = Panel.High(pilot.guide.orbit);
            switch (o.step)
            {
            case Step.Up:
                return "Lift-off. Straight up until it is clear of the tower.";
            case Step.Lean:
                return "Leaning over: most of the work is going sideways fast enough, not going up.";
            case Step.Raise:
                return "Raising the high point to " + top + ". It is " + Panel.High(o.high) + " now.";
            case Step.Coast:
                return "Engines off: high enough. In " + Helm.Long(o.wait) + ", at the top, one more burn makes the orbit round.";
            case Step.Orbit:
                return "Burning sideways at the top, or it would fall back: the low point is still " + Panel.High(o.low) + ".";
            case Step.InOrbit:
                return "In orbit, " + Panel.High(o.low) + " by " + Panel.High(o.high) + ".";
            default:
                return pilot.GoingHome ? HomeDoing(pilot.guide.ret, o) : LandDoing(o);
            }
        }
        string HomeDoing(Home h, ShipOrder o)
        {
            switch (h.way)
            {
            case Way.Up:
                return o.step == Step.Ready ? "On the way up. In " + Helm.Long(o.wait) + ", at the top, one more burn keeps it out of the air."
                                            : "This way down misses Starbase, and there is fuel to spare: going back up to orbit, " +
                                              "to come down on a later pass.";
            case Way.Fix:
                return "This way down ends too far from Starbase: a burn moves it there.";
            case Way.Wait:
                return "Going home: it brakes by " + h.brakeV.ToString("F0") + " m/s in " + Helm.Long(h.wait) + ", when Starbase will pass " +
                       Panel.High(Math.Abs(h.sideMiss)) + " to the side. The flaps can steer " + Panel.High(h.cap) + " sideways.";
            case Way.Turn:
                return "Turning tail first, ready to brake in " + S(h.wait) + ".";
            case Way.Brake:
                return "Engines on: braking until the way down ends at Starbase.";
            case Way.Coast:
                return "Engines off. Falling towards Starbase, belly first. The air does the rest of the braking.";
            case Way.Fall:
                return o.step == Step.Entry ? "In the air: steering by rolling and by how high the nose is, heading for " + pilot.Where + "." : LandDoing(o);
            default:
                return LandDoing(o);
            }
        }
        string LandDoing(ShipOrder o)
        {
            switch (o.step)
            {
            case Step.Entry:
                return "Coming down belly first, so the heat shield takes the heat.";
            case Step.Flop:
                return "Falling flat: the air slows it as much as it can. The flip comes at " + Panel.High(o.flipAt) + ".";
            case Step.Flip:
                return "Flip: " + o.engines + " engines on, swinging the tail down.";
            case Step.Burn:
                return "Landing burn with " + o.engines + " engines" + (pilot.GoingHome ? ", heading for " + pilot.Where : "") + ".";
            default:
                return "";
            }
        }
        void ExplainBooster()
        {
            string key = b.g.phase + (b.g.Outside ? " outside" : "");
            if (key == phase)
                return;
            phase = key;
            string miss = b.g.miss < 0 || b.g.miss > 1e8 ? "" : " It would come down " + Panel.High(b.g.miss) + " from its aim now.";
            Tell(Big, ModuleBoosterReturn.Words(b.g) + "." + miss);
        }
    }
}
