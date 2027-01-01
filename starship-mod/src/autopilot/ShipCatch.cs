// The tower's arms and Starship: when they close, and when they have it.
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
    /// Lets a tower's arms catch Starship under its forward flaps, on autopilot or by hand. It sits on the engine section and
    /// only watches: whoever flies brings the ship down between the arms.
    public class ModuleShipCatch : ModuleTowerHeld
    {
        [KSPField(isPersistant = true)]
        public string site = "Starbase";
        [KSPField(isPersistant = true)]
        public bool turned;
        [KSPField(guiActive = true, guiName = "Tower catch")]
        public string state = "Ready";
        float closeSoon, nextIgnore, nextLook, saidWhy;
        Tower near;
        ModuleBoosterReturn below;
        int parts = -1;
        // flaps out to the sides, over the arms, and the heat shield away from the tower, or towards it if it came in that way
        // round
        protected override Quaternion Facing
        {
            get {
                return Quaternion.LookRotation(tower.root.right * (turned ? -1 : 1), tower.root.up);
            }
        }
        internal override Tower Whose()
        {
            return Tower.All(vessel.mainBody).FirstOrDefault(t => t.root.name == site);
        }
        public override void OnStart(StartState s)
        {
            who = "ship";
            if (!HighLogic.LoadedSceneIsFlight)
                return;
            GameEvents.onVesselGoOffRails.Add(OffRails);
            if (caught)
                Hold();
        }
        public void OnDestroy()
        {
            GameEvents.onVesselGoOffRails.Remove(OffRails);
            LetGo();
        }
        void Hold()
        {
            state = "Caught by " + (site == "Starbase" ? "the tower" : "the second tower");
            Stay();
        }
        void OffRails(Vessel v)
        {
            if (v == vessel && caught)
            {
                Hold();
                Grab(true);
            }
        }
        public bool leaving; // the arms couldn't take it: they open again and let it go
        public Vector3 Pin
        {
            get {
                return part.partTransform.position + part.partTransform.up * pinHeight;
            }
        }
        void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null || !FlightGlobals.ready)
                return;
            if (caught)
            {
                Settle();
                return;
            }
            // not when KSP calls it landed: it says that too when a flap touches an arm
            if (leaving || vessel.packed || vessel.Splashed || vessel.altitude > 6000)
            {
                near = null;
                return;
            }
            if (parts != vessel.parts.Count)
            {
                parts = vessel.parts.Count;
                below = vessel.FindPartModuleImplementing<ModuleBoosterReturn>();
            }
            if (below != null)
                return;
            LookForTower();
            if (near != null && near.root != null)
                Reach();
        }
        /// The free tower it is above, if any. Twice a second.
        void LookForTower()
        {
            if (Time.time <= nextLook)
                return;
            nextLook = Time.time + .5f;
            near = null;
            foreach (var t in Tower.All(vessel.mainBody))
            {
                Vector3 q = t.root.InverseTransformPoint(Pin);
                bool above = new Vector2(q.x, q.z).magnitude < 120 && q.y > 60 && q.y < 3000;
                if (above && t.root.gameObject.activeInHierarchy && t.Free(vessel))
                    near = t;
            }
        }
        /// Closes the arms when it is between them, and takes it when it hangs still enough.
        void Reach()
        {
            if (Time.time > nextIgnore)
            {
                nextIgnore = Time.time + 1;
                near.Ignore(vessel);
            }
            Vector3 d = near.root.InverseTransformPoint(Pin);
            float up = d.y - Tower.Rail, off = new Vector2(d.x, d.z).magnitude, down = -(float)vessel.verticalSpeed,
                  lean = Vector3.Angle(part.partTransform.up, near.root.up), sp = (float)vessel.srfSpeed,
                  dt = TimeWarp.fixedDeltaTime;
            bool between = up < Mathf.Min(25, Mathf.Max(3, 5.5f * down + 1)) && up > -3 && off < 3;
            if (between && down > -1.5f)
                closeSoon = 1;
            near.claimed = Time.time;
            near.Move(closeSoon > 0, dt);
            closeSoon -= dt;
            if (!near.Closed || Mathf.Abs(up) > 1.5f)
                return;
            string how = sp.ToString("F1") + " m/s, " + off.ToString("F1") + " m off centre, leaning " + lean.ToString("F1") + " deg";
            if (off < 2.2f && sp < 4 && lean < 9)
                Take(how);
            else if (Time.time > saidWhy)
            {
                saidWhy = Time.time + 2;
                U.Log("the arms can't take Starship yet: " + how);
            }
        }
        void Take(string how)
        {
            tower = near;
            site = near.root.name;
            turned = Vector3.Dot(part.partTransform.right, near.root.forward) > 0;
            caught = true;
            foreach (var p in vessel.parts)
                foreach (var e in p.FindModulesImplementing<ModuleEnginesFX>())
                    if (e.EngineIgnited)
                        e.Shutdown();
            if (vessel == FlightGlobals.ActiveVessel)
                FlightInputHandler.state.mainThrottle = 0;
            vessel.ctrlState.mainThrottle = 0;
            U.Log("CAUGHT Starship at " + site + ", " + how);
            Hold();
            Grab(false);
            ScreenMessages.PostScreenMessage("Starship: " + state + "!", 6);
        }
        public override string GetInfo()
        {
            return "Starbase's catch arms can take Starship under its forward flaps.";
        }
    }
}
