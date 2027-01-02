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
        public readonly FuelDump dumping = new FuelDump();

        /// The most fuel it can land with, t.
        public double Most
        {
            get { return FuelDump.Most(now.mass - Fuel(), now.low6, world.mu / world.radius / world.radius); }
        }

        /// Fuel the Dump button would stop at. Below 0: no button.
        public double StopAt(double need)
        {
            return Returns && booster == null && v.mainBody.atmosphere ? FuelDump.Stop(Fuel(), Most, Math.Max(need, 0)) : -1;
        }

        void Overboard()
        {
            double over = dumping.Step(Fuel(), FlightComputer.Dumping, TimeWarp.fixedDeltaTime);
            if (over > 0)
                Vehicle.Dump(v, over);
            else
                U.Log("fuel dump done: " + Fuel().ToString("F0") + " t left");
        }

        /// Too little fuel to land with, or too much. Empty: neither.
        string Unfit(double have, double keep, double least)
        {
            double most = Most;
            if (keep > 0 && have < least)
                return "Not enough fuel to fly home: it needs " + least.ToString("F0") + " t and has " + have.ToString("F0") +
                       " t.";
            if (have > most)
                return "Too heavy to land: press Dump fuel, or burn some, until " + Math.Max(0, most).ToString("F0") +
                       " t is left. You have " + have.ToString("F0") + " t.";
            return "";
        }

        /// Short of fuel for the arms: it comes down beside the tower first, whatever the switch says, and lands there if it must.
        public bool sparing;

        public string ComeHome(double keep, double least)
        { // empty: on its way. Otherwise the reason it can't
            if (!Returns)
                return "This ship has no flaps or heat shield: it can't come home through the air.";
            if (booster != null || guide == null || guide.climb == null || v.mainBody != FlightGlobals.GetHomeBody() ||
                !Spot(v.mainBody))
                return "Starship can only fly home to Starbase, and there's none here.";
            double have = Fuel();
            bool falls = Falls; // then there is no choice left about coming down, only about where
            string unfit = Unfit(have, falls ? 0 : keep, least);
            if (unfit != "")
                return unfit;
            sparing = keep > 0 && have < keep * 1.2;
            if (hold != null)
                hold.leaving = false;
            SetOut(falls);
            Read();
            if (!GoingHome)
            {
                string why = guide.ret == null ? "" : guide.ret.why;
                guide.ret = null;
                return why == "" ? "Can't work out a way home from here." : why;
            }
            U.Log("flying home with " + have.ToString("F0") + " t, needs about " + keep.ToString("F0") + " t: " +
                  (falls ? "on its way down already" : Braking(guide.ret)));
            return "";
        }

        void SetOut(bool falls)
        {
            guide.ret = new Home(world);
            if (falls)
                guide.ret.StartDown();
            else
                guide.ret.Start();
        }

        static string Braking(Home h)
        {
            return "braking in " + h.wait.ToString("F0") + " s by " + h.brakeV.ToString("F0") + " m/s, Starbase " +
                   (h.sideMiss / 1000).ToString("F0") + " km to the side, reach " + (h.cap / 1000).ToString("F0") + " km";
        }

        /// Its path ends in the air, and it goes round the planet rather than past it: it comes down whatever it does.
        bool Falls
        {
            get {
                return !now.ground && v.orbit.eccentricity < 1 && v.orbit.ApR < 2 * world.radius && v.orbit.PeR < world.radius + world.top;
            }
        }

        /// On autopilot and coming down without Fly home: it heads for Starbase too. Where that is out of reach and the fuel
        /// won't bring it there, it still lands where it comes down.
        void HeadForHome()
        {
            bool down = on && guide.ret == null && guide.landing && order.step == Step.Entry && now.v.Mag > 1000 && Falls;
            if (!down || !Returns || booster != null || v.mainBody != FlightGlobals.GetHomeBody() || !Spot(v.mainBody))
                return;
            sparing = now.prop < 1.2 * guide.Reserve(now, v.altitude, v.altitude);
            SetOut(true);
            U.Log("coming down with " + now.prop.ToString("F0") + " t: heading for Starbase");
        }
        /// The next moment time has to run normally again, if nothing needs doing before it: the relight on the way up, turning
        /// to brake, or the top of the air on the way down. -1: no wait now.
        public double Until()
        {
            if (!on || order == null || now.throttle > .01)
                return -1;
            if (now.ground)
                return waiting && !double.IsNaN(Window.Launch) ? Window.Launch - Ignition - Calm : -1;
            if (v.altitude < world.top)
                return -1;
            if (BurnNext && order.wait > 0)
                return Facing ? now.time + order.wait - Calm : Turned ? now.time + order.wait - ToTurn : -1;
            double t = Air;
            return t > 0 ? now.time + t - 60 : -1; // it turns its heat shield forward first
        }
        const double Calm = 45, // time runs normally again this long before the engines start, s.
            ToTurn = 95; // and this long if it doesn't point the way the burn needs, s
        double turnFrom = -1; // since when it has been turning to the burn
        /// It is waiting for the burn at the top of the climb, or for the one that takes it home.
        bool BurnNext
        {
            get {
                return order.step == Step.Coast || GoingHome && guide.ret.way == Way.Wait && guide.ret.burnAt > 0 ||
                       GoingHome && guide.ret.way == Way.Up && order.step == Step.Ready;
            }
        }
        /// Already pointing the way the next burn needs.
        bool Facing
        {
            get {
                return V3.Dot(now.nose, order.nose) > .97;
            }
        }
        /// It had a minute to turn there. Then the wait starts anyway, and ends sooner.
        bool Turned
        {
            get {
                if (v.packed)
                    return true;
                if (turnFrom < 0 || now.time < turnFrom || now.time > turnFrom + 200)
                    turnFrom = now.time;
                return now.time > turnFrom + 60;
            }
        }
        /// Seconds until it falls into the air. -1: it doesn't, or is in it.
        public double Air
        {
            get {
                bool falls = order != null && (order.step == Step.Entry || GoingHome && guide.ret.way == Way.Coast);
                if (!falls || v.altitude < world.top || v.orbit.PeR > world.radius + world.top)
                    return -1;
                double t = v.orbit.GetNextTimeOfRadius(now.time, world.radius + world.top);
                return t > now.time && t < now.time + 20000 ? t - now.time : -1;
            }
        }
        /// The flaps' share of travel it takes to hold it flat on the way down. More than 1: they can't.
        public double Effort
        {
            get {
                return Fuels.Effort();
            }
        }
        /// When the engines start next, s of game time, or -1.
        public double Fires
        {
            get {
                if (!on || order == null || now.throttle > .01)
                    return -1;
                if (now.ground)
                    return waiting && !double.IsNaN(Window.Launch) ? Window.Launch - Ignition : -1;
                return order.wait > 0 && (BurnNext || GoingHome && guide.ret.way == Way.Turn) ? now.time + order.wait : -1;
            }
        }
        /// Letting go now could lose the ship: engines running on the way up, or already on the way down.
        public bool Busy
        {
            get {
                return on && order != null && order.step != Step.Pad && order.step != Step.Coast && order.step != Step.InOrbit &&
                       order.step != Step.Ready && order.step != Step.Down;
            }
        }
        /// On its way home, but the braking burn hasn't started.
        public bool BeforeBurn
        {
            get {
                return GoingHome && guide.ret.way >= Way.Wait && guide.ret.way < Way.Brake;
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
