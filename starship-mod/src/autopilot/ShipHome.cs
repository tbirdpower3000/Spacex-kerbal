// Starship's way home in the game: the places it can end, when it can start, and when time may run fast. Home.cs flies it.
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
        /// Where Starship can come home to at Starbase: a tower's arms, or bare levelled ground 270 m from the first tower
        /// (picked with the Starbase models). Kept as places on the planet, so they're exact however far away the ship is.
        class Place
        {
            public bool here;
            public Tower t;
            public double lat, lon, alt, rail, lat2, lon2;
            public Vector3d At(CelestialBody b, double a)
            {
                return b.GetWorldSurfacePosition(lat, lon, a);
            }
        }
        static readonly List<Place> places = new List<Place>();
        static CelestialBody placesOn;
        Place goal;
        double nextPick;
        public ModuleShipCatch hold;
        static Place Make(CelestialBody b, Tower t, Tower first, float pin)
        {
            Vector3d p = t != null ? t.root.TransformPoint(0, Tower.Rail - pin, 0) : first.root.TransformPoint(-150, -6, -200),
                     q = (t ?? first).root.TransformPoint(0, 0, -100);
            return new Place { t = t,
                               lat = b.GetLatitude(p),
                               lon = b.GetLongitude(p),
                               alt = b.GetAltitude(p),
                               rail = b.GetAltitude(p) + (t != null ? pin : 0),
                               lat2 = b.GetLatitude(q),
                               lon2 = b.GetLongitude(q) };
        }
        const float Foot = 7.3f; // the engine section's origin above the ship's foot, metres
        // the first tower if it's free, then the second, then the ground. Asked again on the way down, until the belly flop
        bool Spot(CelestialBody b)
        {
            double now = Time.realtimeSinceStartup;
            bool known = goal != null && placesOn == b;
            if (known && (goal.t == null || goal.t.root != null) && (now < nextPick || Settled))
                return true;
            nextPick = now + 2;
            var first = Tower.Find(b);
            if (first == null)
                return known;
            hold = hull.FindModuleImplementing<ModuleShipCatch>();
            List(b, first);
            var was = goal;
            string no = computer != null ? computer.NoCatch(this.now) : "";
            goal = (no == "" && hold != null ? places.FirstOrDefault(p => p.t != null && p.t.Free(v)) : null) ?? places.Last();
            if (goal != was)
                U.Log("Starship's way home ends at " + Where + ": " + goal.lat.ToString("F5") + ", " + goal.lon.ToString("F5") +
                      ", " + goal.alt.ToString("F1") + " m" + (no == "" ? "" : ", not at a tower: " + no));
            return true;
        }
        /// Falling flat over its place: too late for another one.
        bool Settled
        {
            get {
                return GoingHome && guide.ret.way >= Way.Fall && v.srfSpeed < 480;
            }
        }
        /// All the places there are now, made again when the towers change.
        void List(CelestialBody b, Tower first)
        {
            var ts = Tower.All(b);
            if (placesOn == b && places.Count == ts.Count + 1 && !places.Any(p => p.t != null && p.t.root == null))
                return;
            placesOn = b;
            places.Clear();
            foreach (var t in ts)
                places.Add(Make(b, t, first, (hold != null ? hold.pinHeight : 34.7f) + Foot));
            places.Add(Make(b, null, first, 0));
        }
        public string Where
        {
            get {
                return goal != null && goal.here        ? "the ground below"
                       : goal == null || goal.t == null ? "the ground beside the towers"
                                                        : goal.t.Name;
            }
        }
        public bool ToArms
        {
            get {
                return goal != null && goal.t != null;
            }
        }
        /// The flip and the landing burn, and the last half minute before them.
        public bool Landing
        {
            get {
                return on && order != null &&
                       (order.step == Step.Flip || order.step == Step.Burn || order.step == Step.Flop && order.wait >= 0 && order.wait < 30);
            }
        }
        public bool GoingHome
        {
            get {
                return guide != null && guide.ret != null && guide.ret.way != Way.None;
            }
        }
        public string ComeHome(double keep)
        { // empty: on its way. Otherwise the reason it can't
            if (!Returns)
                return "This ship has no flaps or heat shield: it can't come home through the air.";
            if (booster != null || guide == null || guide.climb == null || v.mainBody != FlightGlobals.GetHomeBody() ||
                !Spot(v.mainBody))
                return "Starship can only fly home to Starbase, and there's none here.";
            double have = Fuel(), safe = keep * 1.2, g = world.mu / world.radius / world.radius,
                   most = now.low6 / (1.3 * g) - (now.mass - have);
            if (keep > 0 && have < safe)
                return "Not enough fuel to fly home: it needs " + safe.ToString("F0") + " t and has " + have.ToString("F0") +
                       " t.";
            if (have > most)
                return "Too heavy to land: burn or dump fuel until " + Math.Max(0, most).ToString("F0") +
                       " t is left. You have " + have.ToString("F0") + " t.";
            guide.ret = new Home(world);
            if (hold != null)
                hold.leaving = false;
            guide.ret.Start();
            Read();
            if (!GoingHome)
            {
                string why = guide.ret == null ? "" : guide.ret.why;
                guide.ret = null;
                return why == "" ? "Can't work out a way home from here." : why;
            }
            U.Log("flying home with " + have.ToString("F0") + " t, needs about " + keep.ToString("F0") + " t: braking in " +
                  guide.ret.wait.ToString("F0") + " s by " + guide.ret.brakeV.ToString("F0") + " m/s, Starbase " +
                  (guide.ret.sideMiss / 1000).ToString("F0") + " km to the side, reach " + (guide.ret.cap / 1000).ToString("F0") +
                  " km");
            return "";
        }
        /// The next moment time has to run normally again, if nothing needs doing before it: the relight on the way up, turning
        /// to brake, or the top of the air on the way down. -1: no wait now.
        public double Until()
        {
            if (!on || order == null || v.altitude < world.top || now.throttle > .01)
                return -1;
            if (order.step == Step.Coast && order.wait > 0)
                return now.time + order.wait - 45;
            if (!GoingHome)
                return -1;
            var h = guide.ret;
            if (h.way == Way.Wait && h.burnAt > 0)
                return h.burnAt - 95;
            if (h.way == Way.Coast)
            {
                double t = v.orbit.GetNextTimeOfRadius(now.time, world.radius + world.top);
                if (t > now.time && t < now.time + 20000)
                    return t - 60;
            }
            return -1;
        }        /// The flaps' share of travel it takes to hold it flat on the way down. More than 1: they can't.
        public double Effort
        {
            get {
                return Fuels.Effort();
            }
        }
        /// On its way home, but the braking burn hasn't started.
        public bool BeforeBurn
        {
            get {
                return GoingHome && guide.ret.way < Way.Brake;
            }
        }
        public bool Turning
        {
            get {
                return GoingHome && guide.ret.way == Way.Turn;
            }
        }
        /// The braking burn, m/s, in the game's axes.
        public Vector3d Burn
        {
            get {
                V3 b = (now.v + V3.Cross(world.spin, now.r)).Unit * -guide.ret.brakeV;
                return new Vector3d(b.x, b.y, b.z);
            }
        }
    }
}
