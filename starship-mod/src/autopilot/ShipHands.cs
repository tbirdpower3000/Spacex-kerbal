// The hands on Starship's controls: throttle, engines, steering, fuel pumped for the fall, and giving the ship back.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using KSP.UI.Screens;
namespace StarshipAutopilot
{
    partial class ShipPilot
    {
        public void Take()
        {
            if (on || !Steers)
                return;
            on = true;
            set = -1;
            dropped = "";
            v.ActionGroups.SetGroup(KSPActionGroup.SAS, false);
            U.Log("Starship on autopilot at " + v.altitude.ToString("F0") + " m, " + order.step);
        }
        public void Give(string why)
        {
            if (!on)
                return;
            on = false;
            Hud.ShipAuto = false;
            dropped = why;
            if (guide != null && guide.ret != null && guide.ret.way < Way.Coast)
                guide.ret = null; // not braked yet: forget it, there will be another pass
            v.ActionGroups.SetGroup(KSPActionGroup.SAS, true);
            U.Log("Starship back to manual: " + why);
        }
        // On the way home: fuel pumped down to where the flaps can hold the ship, thrusters only when the nose strays.
        Tanks tanks;
        void Trim()
        {
            if (!GoingHome || guide.ret.way > Way.Fall || now.throttle > .01)
                return;
            if (guide.ret.way != Way.Brake)
                Fuels.Pump(TimeWarp.fixedDeltaTime);
            if (guide.ret.way < Way.Coast || v.altitude > world.top)
                return;
            double off = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(now.nose, order.nose))));
            bool lit = v.ActionGroups[KSPActionGroup.RCS], want = Balance.Thrusters(lit, off);
            if (want != lit)
                v.ActionGroups.SetGroup(KSPActionGroup.RCS, want);
        }
        Tanks Fuels
        {
            get {
                return tanks = tanks ?? new Tanks(v, hull.partTransform);
            }
        }
        public bool waiting;       // lift off by itself when the launch window comes
        const double Ignition = 2; // s from the key to the push
        bool Due()
        {
            double at = Window.Launch;
            if (!waiting || double.IsNaN(at) || now.time < at - Ignition || now.time > at + 15)
                return false;
            waiting = false;
            U.Log("lifting off for the launch window");
            return true;
        }
        public void LiftOff()
        {
            Throttle(null, 1);
            StageManager.ActivateNextStage();
        }
        void Throttle(FlightCtrlState c, double x)
        {
            set = (float)x;
            FlightInputHandler.state.mainThrottle = set;
            if (c != null)
                c.mainThrottle = set;
        }
        void Touch(FlightCtrlState c)
        { // before SAS adds its own: this is what the person is pressing
            if (!on || v != FlightGlobals.ActiveVessel || hold != null && hold.caught)
                return; // caught: the arms have just shut the engines down, that wasn't the person
            if (Math.Abs(c.pitch - c.pitchTrim) > .15 || Math.Abs(c.yaw - c.yawTrim) > .15 ||
                Math.Abs(c.roll - c.rollTrim) > .15 || set >= 0 && Math.Abs(c.mainThrottle - set) > .03)
                Give("You took over. Starship is yours.");
        }
        void Fly(FlightCtrlState c)
        {
            if (!on || v != FlightGlobals.ActiveVessel || v.packed || !Good)
                return;
            Read();
            if (now.ground && now.throttle < .01 && set <= 0)
            {
                if (Due())
                    LiftOff();
                return;
            } // waiting on the pad
            if (Finished(c))
                return;
            if (booster == null && order.engines > 0 && !now.ground)
                Pick(order.engines);
            Throttle(c, order.throttle);
            V3 side = now.belly, wantSide = order.belly.Mag > .5 ? order.belly : side;
            V3 e = Attitude.Error(now.nose, order.nose, side, wantSide);
            Vector3 most = Torque();
            Trim();
            if (order.throttle < .05)
                most *= .5f; // engines off: turn gently enough for the wheels to stop it again
            Vehicle.Steer(v, c, inertia, e, most);
        }
        /// Nothing left for the autopilot to do: it hands the ship back.
        bool Finished(FlightCtrlState c)
        {
            bool orbit = guide.climb != null && guide.climb.leg == Leg.Orbit && !guide.landing && !GoingHome;
            if (order.step == Step.Down)
            {
                Throttle(c, 0);
                Pick(0);
                bool held = hold != null && hold.caught;
                Give(held ? hold.state + "." : "Landed.");
                if (held)
                    v.ActionGroups.SetGroup(KSPActionGroup.SAS, false);
            }
            else if (order.step == Step.InOrbit || orbit)
            {
                Throttle(c, 0);
                Give("You're in orbit. Starship is yours." + (computer.plan != Plan.Orbit ? " " + computer.say : ""));
            }
            else if (!Steers)
                Give("The autopilot can't help here. Starship is yours.");
            else
                return false;
            return true;
        }
        /// The most turning force there is on each axis, kN m: engines, flaps, wheels, and thrusters when they are on.
        Vector3 Torque()
        {
            Vector3 sum = Vector3.zero, p, n;
            bool thrusters = v.ActionGroups[KSPActionGroup.RCS];
            foreach (var q in v.parts)
                foreach (var m in q.Modules)
                {
                    var tp = m as ITorqueProvider;
                    if (tp == null || m is ModuleRCS && !thrusters)
                        continue;
                    tp.GetPotentialTorque(out p, out n);
                    sum += new Vector3(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(n.x)), Mathf.Max(Mathf.Abs(p.y), Mathf.Abs(n.y)),
                                       Mathf.Max(Mathf.Abs(p.z), Mathf.Abs(n.z)));
                }
            return sum;
        }
    }
}
