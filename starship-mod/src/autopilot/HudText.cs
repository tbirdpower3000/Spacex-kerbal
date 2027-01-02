// What the panel says: the numbers of both ships, what to do next, and the buttons that go with it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using KSP.UI.Screens;
namespace StarshipAutopilot
{
    public partial class Hud
    {
        // ------------------------------------------------ what it says
        void Update()
        {
            if (!FlightGlobals.ready || FlightGlobals.ActiveVessel == null)
                return;
            var v = FlightGlobals.ActiveVessel;
            if (Time.realtimeSinceStartup > slow)
            {
                slow = Time.realtimeSinceStartup + 1;
                if (b == null)
                    b = v.FindPartModuleImplementing<ModuleBoosterReturn>();
                Tanks(v);
            }
            Aim(v);
            if (Time.realtimeSinceStartup < next)
                return;
            next = Time.realtimeSinceStartup + .15f;
            Fill(v);
        }
        void Tanks(Vessel v)
        {
            if (b != null && b.vessel != null)
                boostFull = Math.Max(1, Cap(b.vessel, "StarshipV3.boost"));
            if (pilot != null)
                shipFull = Math.Max(1, Cap(v, "StarshipV3.ship") + Cap(v, "StationBuild.cargo") + Cap(v, "StarshipMoon.") +
                                           Cap(v, "StarshipRefuel.depot") + Cap(v, "StarshipV3.lander") + Cap(v, "StarshipV3.depot"));
            var t = v.situation == Vessel.Situations.PRELAUNCH ? Tower.Find(v.mainBody) : null;
            blocked = t != null && FlightGlobals.Vessels.Any(o => o != v && Blocks(o, t));
        }
        /// Something stands on the tower's arms, or a caught booster still hangs in them.
        static bool Blocks(Vessel o, Tower t)
        {
            double away = (o.GetWorldPos3D() - (Vector3d)t.Catch).magnitude;
            bool thing = o.vesselType != VesselType.Debris && o.vesselType != VesselType.EVA && o.vesselType != VesselType.Flag;
            return thing && away < 60 ||
                   o.loaded && away < 150 && o.FindPartModulesImplementing<ModuleBoosterReturn>().Any(m => m.caught);
        }
        static double Room(Part q)
        {
            double f = 0;
            foreach (var r in q.Resources)
                if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer")
                    f += r.maxAmount * r.info.density;
            return f;
        }
        static double Cap(Vessel v, string kind)
        {
            double f = 0;
            foreach (var q in v.parts)
                if (U.Plain(q.partInfo.name).StartsWith(kind))
                    f += Room(q);
            return f;
        }
        bool AtBooster(Vessel v)
        {
            return b != null && b.Alone && b.vessel == v;
        }
        void Aim(Vessel v)
        {
            p.aim = false;
            if (v == null || v.ReferenceTransform == null)
                return;
            p.want = -1;
            p.have = v.ctrlState.mainThrottle;
            V3 nose;
            Transform hull;
            if (AtBooster(v) && b.flying && b.g != null)
            {
                nose = b.last.nose;
                p.want = b.last.engines > 0 ? b.last.throttle : 0;
                hull = b.part.partTransform;
            }
            else if (pilot != null && pilot.order != null && pilot.order.aim && !Dock.On && other == null)
            {
                nose = pilot.order.nose;
                p.want = pilot.order.throttle;
                hull = pilot.hull != null ? pilot.hull.partTransform : null;
            }
            else
                return;
            if (hull == null)
                return; // it broke up
            Transform t = v.ReferenceTransform;
            Vector3 d = U.F(nose);
            float off = Vector3.Angle(hull.up, d), x = Vector3.Dot(d, t.right), y = -Vector3.Dot(d, t.forward),
                  m = Mathf.Sqrt(x * x + y * y);
            if (m < 1e-5f)
            {
                x = 0;
                y = 1;
                m = 1;
            }
            p.aim = true;
            p.off = off;
            double k = Math.Min(1.2, off / 40) / m;
            p.dx = x * k;
            p.dy = y * k; // the middle is where the nose points now; pull the nose towards the dot
        }
        string Where(Vessel v, V3 nose)
        {
            Vector3 d = U.F(nose), up = v.upAxis;
            float pitch = 90 - Vector3.Angle(up, d);
            if (pitch > 86)
                return "Nose straight up.";
            Vector3 flat = Vector3.ProjectOnPlane(d, up);
            double hd = Math.Atan2(Vector3.Dot(flat, (Vector3)v.east), Vector3.Dot(flat, (Vector3)v.north)) * 57.29578;
            if (hd < 0)
                hd += 360;
            return "Nose " + Math.Abs(pitch).ToString("F0") + "° " + (pitch < 0 ? "down" : "up") + ", heading " +
                   hd.ToString("F0") + "°.";
        }
        static string S(double t)
        {
            return t < 90 ? Math.Max(0, t).ToString("F0") + " s" : (t / 60).ToString("F0") + " min";
        }
        static string Pct(double x)
        {
            return (x * 100).ToString("F0") + "%";
        }
        void Say(string phase, string big, string small, bool alert = false)
        {
            p.phase = phase;
            p.big = big;
            p.small = small;
            p.alert = alert;
        }
        void Fill(Vessel v)
        {
            bool atB = AtBooster(v), joined = b != null && !b.Alone;
            p.clock = Clock(v);
            p.keys = new List<Press>();
            p.brief = "";
            p.bare = Bare;
            Pages(v);
            BoosterSide(v, atB, joined);
            ShipSide(v, atB, joined);
            p.plan = pilot != null ? pilot.Outlook : "";
            p.planBad = pilot != null && pilot.OutlookBad;
            Now(v, atB, joined);
            Seats(atB);
            var A = p.ship;
            bool low = keep > 0 && A.there && A.fuel < keep;
            string kept = "Keep " + keep.ToString("F0") + " t to brake, flip and land. You have " + A.fuel.ToString("F0") + " t.";
            string theirs = Theirs(joined || atB);
            if (theirs == "" && pilot != null)
                Orbiting(joined, low, kept);
            p.wind = Wind(v);
            p.foot = low ? "Low on landing fuel. " + kept : note != "" ? note : theirs != "" ? theirs : Foot(atB, joined);
        }
        /// What is happening and what to do.
        void Now(Vessel v, bool atB, bool joined)
        {
            if (atB)
                FillBooster(v);
            else if (pilot != null && pilot.order != null)
                FillShip(v, joined);
            else if (!joined)
                Say("", "", "");
            else if (!FillSplit(v, true))
                Say("", "Fly it by hand", "Super Heavy tells you here when to separate.");
        }
        /// The buttons to change seats.
        void Seats(bool atB)
        {
            if (b != null && b.flying && !riding && !atB && b.vessel.loaded && !b.vessel.packed)
                p.keys.Add(new Press(b.armed ? "Ride Super Heavy" : "Fly Super Heavy", Ride, false, !b.armed));
            if (riding)
                p.keys.Add(new Press("Back to ship", Back, false, b == null || !b.flying));
        }
        static string Clock(Vessel v)
        {
            double mt = v.missionTime;
            if (v.situation == Vessel.Situations.PRELAUNCH)
                return "Ready";
            return "T+" + (mt >= 3600 ? ((int)(mt / 3600)).ToString() + ":" : "") + ((int)(mt / 60) % 60).ToString("00") + ":" +
                   ((int)mt % 60).ToString("00");
        }
        const double Far = 30; // drag this much off what was expected is marked, percent. Up to 22 % was measured in good flights
        static void Air(Side s, DragWatch air)
        {
            s.air = air == null ? "" : air.Say();
            s.airOff = air != null && air.live && Math.Abs(air.Error) > Far;
        }
        // ------------------------------------------------ Super Heavy's half
        void BoosterSide(Vessel v, bool atB, bool joined)
        {
            var B = p.boost;
            B.there = b != null && b.vessel != null;
            B.here = atB;
            B.auto = b == null || b.armed;
            bool flies = B.there && b.flying;
            B.path = flies ? b.Path : "";
            Air(B, flies ? b.air : null);
            if (B.there)
                BoosterNumbers(B, joined);
            B.status = !B.there ? AwayStatus() : joined ? JoinedStatus(v) : atB && !b.armed && !b.caught ? "You're flying" : b.state;
        }
        /// The same speed as on KSP's nav ball, whichever of its three it shows. The nav ball is about the ship being
        /// flown, so for the other one "Target" means nothing and its speed over the ground is given.
        void Speed(Side side, Vessel v)
        {
            if (p.speeds > 0)
            {
                // KSP has no wind: the air turns with the planet, so the speed over the ground is the speed through the air
                side.against = Panel.Speeds[p.speeds].ToLowerInvariant();
                side.speed = p.speeds == 1 ? v.obt_speed : v.srfSpeed;
                return;
            }
            var mode = FlightGlobals.speedDisplayMode;
            bool orbit = mode == FlightGlobals.SpeedDisplayModes.Orbit;
            bool target = mode == FlightGlobals.SpeedDisplayModes.Target && v == FlightGlobals.ActiveVessel;
            side.against = target ? "target" : orbit ? "orbit" : "surface";
            side.speed = target ? FlightGlobals.ship_tgtSpeed : orbit ? v.obt_speed : v.srfSpeed;
        }
        /// Mach number, how hard the air pushes, and the speed a pilot's dial would show: the one that pushes as hard at sea
        /// level.
        static string Wind(Vessel v)
        {
            double push = v.dynamicPressurekPa;
            return push < .001 ? "No air to speak of here"
                               : string.Format(U.C, "Mach {0:F2}, air pushes {1:F1} kPa, dial {2:F0} m/s", v.mach, push,
                                               Math.Sqrt(2000 * push / SeaLevel));
        }
        const double SeaLevel = 1.225; // kg/m3, the standard air every dial is set to
        void BoosterNumbers(Side B, bool joined)
        {
            Speed(B, b.vessel);
            B.height = b.vessel.altitude;
            B.fuel = b.Fuel();
            B.full = boostFull;
            B.need = joined && b.need > 0 && b.need < 5000 ? b.need : -1;
            int n = b.Lit;
            B.inner = n >= 3 ? 1 : 0;
            B.outer = n >= 13 ? 1 : 0;
            B.rim = n >= 33 ? 1 : 0;
        }
        static string AwayStatus()
        {
            if (due > 0)
                return "On its way " + (dueTower ? "to the tower" : "to the pad") + ", home in " +
                       S(due - Planetarium.GetUniversalTime());
            return home != "" ? home : "Not in this flight";
        }
        static string JoinedStatus(Vessel v)
        {
            if (v.situation == Vessel.Situations.PRELAUNCH)
                return b.OnTower ? "Will return to the Starbase tower" : "Will land back here: the tower is at Starbase";
            return b.armed ? "Flies home after separation" : "You can fly it home after separation";
        }
        // ------------------------------------------------ Starship's half
        void ShipSide(Vessel v, bool atB, bool joined)
        {
            var A = p.ship;
            A.name = "STARSHIP";
            A.path = "";
            Air(A, null);
            if (pilot == null && !atB && !riding)
            {
                OtherShip(v, A);
                return;
            }
            var sv = pilot != null ? pilot.v : riding ? FlightGlobals.VesselsLoaded.FirstOrDefault(o => o.id == rideShip) : null;
            A.there = sv != null;
            A.here = pilot != null;
            A.auto = ShipAuto;
            A.lockAuto = pilot != null && !pilot.Steers;
            if (A.there)
            {
                Speed(A, sv);
                A.height = sv.altitude;
                A.full = shipFull;
            }
            if (pilot != null)
                Piloted(A, joined);
            A.status = pilot != null ? pilot.on ? "Autopilot is flying" : "You're flying"
                       : riding      ? "Waits at separation until you come back"
                                     : "Not in this flight";
        }
        void OtherShip(Vessel v, Side A)
        {
            A.name = "YOUR SHIP";
            A.there = A.here = true;
            A.auto = false;
            A.lockAuto = true;
            Speed(A, v);
            A.height = v.altitude;
            A.fuel = 0;
            A.full = 1;
            A.need = -1;
            A.inner = A.outer = 0;
            A.status = "You're flying. No autopilot for this one";
        }
        void Piloted(Side A, bool joined)
        {
            A.fuel = pilot.Fuel();
            A.path = pilot.Path;
            Air(A, pilot.computer.air);
            var o = pilot.order;
            keep = !joined && o != null && pilot.guide != null && Keeps(o.step) && OneHull(pilot.v) ? Needed(o, A.fuel) : -1;
            A.need = keep;
            int n = pilot.Lit;
            A.inner = n & 1;
            A.outer = n >> 1;
        }
        static bool Keeps(Step s)
        {
            return s != Step.Pad && s != Step.Down && s != Step.Flip && s != Step.Burn;
        }
        static bool OneHull(Vessel v)
        {
            return v.parts.Count(q => U.Plain(q.partInfo.name) == U.Ship) == 1;
        }
        double Needed(ShipOrder o, double fuel)
        {
            var f = pilot.now;
            f.prop = fuel;
            least = pilot.guide.Least(f, o.low, o.high > 0 ? o.high : 1e8);
            return pilot.guide.Reserve(f, o.low, o.high > 0 ? o.high : 1e8);
        }
        /// In orbit: docking, and a warning when the landing fuel is all that's left.
        void Orbiting(bool joined, bool low, string kept)
        {
            bool orbit = pilot.order != null && pilot.order.step == Step.InOrbit;
            if (low && orbit)
                Say("In orbit",
                    p.ship.fuel < least ? "Not enough fuel left to land" : "Down to your landing fuel: come home now", kept,
                    true);
            if (!joined && Dock.On)
            {
                Say(DockWord, Dock.Title, Dock.Detail);
                p.keys.Clear();
                p.keys.Add(new Press(StopWord, StopDock, false, true));
                p.ship.status = "Docking by itself";
                p.aim = false;
                return;
            }
            string offer = orbit && !joined && !pilot.on ? Dock.Offer : "";
            if (string.IsNullOrEmpty(offer))
                return;
            bool wide = offer.Length > 21;
            p.keys.Add(new Press(wide ? "Dock" : offer, Dock.Begin, false, true));
            if (wide && !low)
                p.small = offer + ". " + p.small;
        }
        string Foot(bool atB, bool joined)
        {
            if (riding)
                return "KSP flies one ship at a time. Go back and Starship carries on from the moment of separation; " +
                       "Super Heavy's flight home still counts.";
            if (pilot != null && pilot.dropped != "")
                return pilot.dropped;
            if (pilot != null && pilot.on)
                return Heading() + "Touch any flight or throttle key and Starship is yours again." +
                       (warpMine ? " Time warp is yours for this wait." : "");
            if (blocked)
                return "Something is standing on the tower's arms. Recover it before you launch.";
            if (joined && !b.armed)
                return "At separation, press Fly Super Heavy to take it home yourself. Starship waits for you at that moment.";
            if (b != null && b.flying && !atB)
                return "The autopilot flies Super Heavy home while you fly Starship.";
            return "You fly Starship. The dot shows where to point; its Autopilot switch is there if you want it.";
        }
        string Heading()
        {
            if (!pilot.GoingHome)
                return "";
            string way = pilot.guide.ret.Outside ? "Heading beside " : "Heading for the arms of ";
            return pilot.ToArms ? way + pilot.Where + ". " : "Landing on " + pilot.Where + ". ";
        }
        void FillBooster(Vessel v)
        {
            var g = b.g;
            if (b.caught || g == null || !b.flying)
            {
                Say("Super Heavy", b.state, riding ? "Go back to Starship when you're ready." : "");
                return;
            }
            int n = b.last.engines;
            string miss = g.miss < 0 || g.miss > 1e8 ? "" : "It would come down " + Panel.High(g.miss) + " from the tower. ";
            double light = (g.height - g.lightAt) / Math.Max(1, -v.verticalSpeed);
            if (b.Hands)
            {
                foreach (int k in new[] { 33, 13, 3, 0 })
                {
                    int kk = k;
                    p.keys.Add(
                        new Press(k == 0 ? "Off" : k.ToString(), () => b.Pick(kk), b.Lit == k, b.Lit != k && n == k && k > 0));
                }
                BoosterByHand(v, g, miss, light);
                return;
            }
            Say("Super Heavy", ModuleBoosterReturn.Words(g),
                g.phase == Phase.Fins        ? "Engines light in " + S(light) + ". " + miss
                : g.phase >= Phase.Landing13 ? Panel.High(g.height) + " above " + Under + "."
                                             : miss);
        }
        static string Under
        {
            get {
                return b.OnTower ? "the arms" : b.Moved ? "the ground" : "the pad";
            }
        }
        void BoosterByHand(Vessel v, Guide g, string miss, double light)
        {
            int n = b.last.engines;
            string pw = n == 0 ? "engines off" : n + " engines, " + Pct(b.last.throttle);
            bool wrong = b.Lit != n;
            switch (g.phase)
            {
            case Phase.Wait:
                Say("Separated", "Get ready to flip", "Let Starship pull clear first: light its engines.");
                break;
            case Phase.Flip:
                Say("Flip", "Swing round to the dot", "Light 3 engines at " + Pct(b.last.throttle) + ": they turn it.", wrong);
                break;
            case Phase.Boostback:
                Say("Boostback", "Burn: " + pw, miss + "Cut the engines when that is under 400 m.", wrong);
                break;
            case Phase.Coast:
                Say("Coasting", "Engines off, stay on the dot", miss + "The grid fins steer once there's air.",
                    b.Lit != 0 && v.ctrlState.mainThrottle > .01);
                break;
            case Phase.Fins:
                Say("Falling", light < 15 ? "Light 13 engines in " + S(light) : "Tail first, stay on the dot",
                    miss + "Landing burn in " + S(light) + ".", light < 6);
                break;
            default:
                Say("Landing burn", wrong ? "Switch to " + n + " engines" : "Stay on the dot: " + pw,
                    Panel.High(g.height) + " above " + Under + ", " + b.Near.Aside.ToString("F0") + " m off centre, drifting " +
                        b.Near.Drift.ToString("F1") + " m/s, falling " + (-v.verticalSpeed).ToString("F0") + " m/s.",
                    wrong);
                break;
            }
        }        /// The count to separation. True if it has something to say that can't wait.
        bool FillSplit(Vessel v, bool me)
        {
            double sep = b.SepIn;
            if (b.need > 0 && b.need < 5000 && v.situation != Vessel.Situations.PRELAUNCH && !v.LandedOrSplashed)
            {
                string keep =
                    "Super Heavy has " + b.fuel.ToString("F0") + " t and needs " + b.need.ToString("F0") + " t to get home.";
                double left = b.fuel - b.need;
                if (left < -45)
                {
                    Say("Climbing", "Super Heavy can't get home now", keep + " Separate whenever you like.", true);
                    return true;
                }
                if (left <= 0 || sep >= 0 && sep < .5)
                {
                    Say("Separation", me ? "SEPARATE NOW: press Space" : "Separating", keep, true);
                    return true;
                }
                if (sep >= 0 && sep < 20)
                {
                    Say("Climbing", "Separate in " + sep.ToString("F0") + " s",
                        keep + (me ? " Press Space at zero." : " The autopilot does it."), sep < 6);
                    return true;
                }
            }
            return false;
        }
        /// On the pad with a ship in orbit to fly to: when to go.
        void FillWindow(string offer)
        {
            double left = Window.Launch - Planetarium.GetUniversalTime();
            if (!pilot.on)
                pilot.waiting = false;
            if (pilot.on)
            {
                p.keys.Add(new Press("Wait for the window", () => pilot.waiting = !pilot.waiting, pilot.waiting));
                p.keys.Add(new Press("Lift off now", pilot.LiftOff, false, !pilot.waiting));
            }
            if (left > 60)
                p.keys.Add(new Press("Skip ahead", Window.Skip));
            string how = pilot.on ? pilot.waiting ? " It lifts off by itself." : "" : " Full throttle, then Space.";
            Say("Launch window", offer, Window.Detail + how);
        }
        void FillShip(Vessel v, bool joined)
        {
            var o = pilot.order;
            bool me = !pilot.on;
            if (!joined && me && o.step != Step.Pad)
                EngineKeys();
            if (joined && FillSplit(v, me))
                return;
            if (o.step <= Step.InOrbit)
                FillUp(joined, me, o);
            else if (o.step <= Step.Entry)
                FillHome(v, me, o);
            else
                FillLanding(v, me, o);
            if (!joined)
                DumpKey(me, o);
        }
        /// Too heavy to land: a button that throws out what is too much. Also while the autopilot falls with too much.
        void DumpKey(bool me, ShipOrder o)
        {
            FuelDump d = pilot.dumping;
            if (o.step < Step.InOrbit || o.step >= Step.Flip || pilot.v.packed || !OneHull(pilot.v))
            {
                d.Halt();
                return;
            }
            double fuel = pilot.Fuel(), now = Planetarium.GetUniversalTime(), stop = pilot.StopAt(keep);
            if (d.On)
            {
                string left = Math.Ceiling(d.ToGo(fuel)).ToString("F0") + " t";
                Say("Dumping fuel", "Dumping fuel: " + left + " to go",
                    "It stops by itself at the most Starship can land with. Stop dumping keeps the rest.");
            }
            else if (stop < 0 || !me && !o.tooHeavy)
                return;
            else if (o.step == Step.InOrbit)
                Say("In orbit", "Too heavy to land", "You have " + fuel.ToString("F0") + " t of fuel. It can land with " +
                    stop.ToString("F0") + " t, so the rest has to go before you fly home.");
            p.keys.RemoveAll(k => k.label == "Fly home"); // it would only say no
            string word = d.On ? "Stop dumping" : d.Asking(now) ? "Sure? Press again" : "Dump " + (fuel - stop).ToString("F0") + " t";
            p.keys.Insert(0, new Press(word, () => d.Press(Planetarium.GetUniversalTime(), pilot.StopAt(keep)), d.On, !d.On));
        }
        void EngineKeys()
        {
            int l = pilot.Lit;
            p.keys.Add(new Press(pilot.All.ToString(), () => pilot.Pick(6), l == 3));
            p.keys.Add(new Press("3", () => pilot.Pick(3), l == 1));
            p.keys.Add(new Press("Off", () => pilot.Pick(0), l == 0));
        }
        static string Low(ShipOrder o)
        {
            return "Low point " + Panel.High(o.low) + ", high point " +
                   (o.high > 0 && o.high < 1e9 ? Panel.High(o.high) : "away from here") + ".";
        }
        string Dot(ShipOrder o)
        {
            return o.aim ? Where(pilot.v, o.nose) + " " : "";
        }
        // ------------------------------------------------ Starship on the way up
        void FillUp(bool joined, bool me, ShipOrder o)
        {
            string where = Dot(o), path = Low(o), top = Panel.High(pilot.guide.orbit);
            double sep = joined ? b.SepIn : -1;
            string note = sep > 0 && sep < 600 ? " Separation in " + S(sep) + "." : "";
            switch (o.step)
            {
            case Step.Pad:
                OnPad(joined, top);
                break;
            case Step.Up:
                Say("Lift-off", me ? "Straight up" : "Climbing straight up", "Stay on the dot until you're clear of the tower." + note);
                break;
            case Step.Lean:
                Say("Climbing", me ? "Lean over with the dot" : "Leaning over", where + note);
                break;
            case Step.Raise:
                Say("Climbing", me ? "Burn along the dot" : "Raising the high point",
                    where + "Until the high point reaches " + top + ". Now " + Panel.High(o.high) + ".");
                break;
            case Step.Coast:
            case Step.Orbit:
                LastBurn(me, o, where, path);
                break;
            default:
                InOrbit(!joined && me, path);
                break;
            }
        }
        void InOrbit(bool mine, string path)
        {
            Say("In orbit", "You're in orbit", path + (pilot.Returns ? " Fly home takes Starship back to Starbase." : ""));
            if (mine && pilot.Returns)
                p.keys.Insert(0, new Press("Fly home", FlyHome, false, true));
        }
        void LastBurn(bool me, ShipOrder o, string where, string path)
        {
            if (o.step == Step.Coast)
            {
                Say("Coasting", "Relight in " + S(o.wait), (me ? "Engines off. " : "") + "One last burn makes the orbit round. " + path,
                    me && o.wait < 10);
                if (!me)
                    SkipKey();
                return;
            }
            bool nearly = pilot.guide.climb != null && pilot.guide.climb.leg == Leg.Orbit;
            Say("Into orbit", nearly ? "Nearly there: a little more, level" : me ? "Burn along the dot" : "Burning for orbit",
                where + path);
        }
        void OnPad(bool joined, string top)
        {
            string window = Window.Offer;
            if (joined && window != "")
                FillWindow(window);
            else if (joined && pilot.on)
            {
                p.keys.Add(new Press("Lift off", pilot.LiftOff, false, true));
                Say("On the pad", "Ready: press Lift off",
                    "The autopilot flies to a " + top + " orbit and separates when it's time.");
            }
            else
                Say("On the pad", "Full throttle, then Space", "Go straight up first. The dot shows when to start leaning.");
        }
        // ------------------------------------------------ Starship on the way down
        void FillHome(Vessel v, bool me, ShipOrder o)
        {
            var h = pilot.guide.ret;
            if (Again(h, o))
                return;
            if (o.step == Step.Ready)
            {
                Say("Going home", o.wait < 1 ? "Turning to brake" : "Brake in " + S2(o.wait),
                    "Starbase will pass " + Panel.High(Math.Abs(h.sideMiss)) + " to the side, close enough to steer to.");
                SkipKey();
            }
            else if (o.step == Step.Brake)
                Say("Going home", "Braking out of orbit",
                    "Until the way down ends at Starbase." + (h.miss < 1e7 ? " Now " + Panel.High(h.miss) + " too far." : ""));
            else if (pilot.GoingHome)
            {
                if (h.way == Way.Coast && !me)
                    SkipKey();
                Say("Coming home",
                    h.way == Way.Coast ? "Falling towards Starbase" : me ? "Heat shield first, follow the dot" : "Steering to Starbase",
                    (me ? Dot(o) + Roll(o) : "") + InAir() + Aimed(h) + "Down in " + S2(h.fallFor) + ".");
            }
            else
                Say("Coming down", me ? "Heat shield first" : "Holding heat shield first",
                    InAir() + Dot(o) + Roll(o) + (o.tooHeavy ? Heavy() : "Don't let the nose drop: in thick air it's hard to lift again."));
        }
        /// The way down misses Starbase, and there is fuel to do something about it.
        bool Again(Home h, ShipOrder o)
        {
            if (h == null || h.way != Way.Up && h.way != Way.Fix)
                return false;
            if (h.way == Way.Fix)
                Say("Going home", "Pushing the way down to Starbase", "It would have come down too far away.");
            else if (o.step == Step.Ready)
            {
                Say("Going home", "Back up: last burn in " + S2(o.wait), "Then it waits for a pass over Starbase.");
                SkipKey();
            }
            else
                Say("Going home", "Going back up to orbit", "This way down misses Starbase. It comes down on a later pass.");
            return true;
        }
        string InAir()
        {
            double t = pilot.Air;
            return t > 0 ? "Reaches the air in " + S2(t) + ". " : "";
        }
        string Aimed(Home h)
        {
            if (h.miss < 0 || h.miss >= 1e7)
                return "";
            string place = !pilot.ToArms ? "the landing spot" : h.narrow && !h.Outside ? "the arms" : "its aim beside the tower";
            return "Heading for " + Panel.High(h.miss) + " from " + place + ". ";
        }
        void FillLanding(Vessel v, bool me, ShipOrder o)
        {
            switch (o.step)
            {
            case Step.Flop:
                Say("Belly flop",
                    o.tooHeavy                      ? "Too heavy to land"
                    : o.wait >= 0 && o.wait < 60 ? "Flip in " + S(o.wait)
                    : me                         ? "Stay flat, belly down"
                                                 : "Holding flat",
                    o.tooHeavy ? Heavy() : Dot(o) + Roll(o) + "Flip at " + Panel.High(o.flipAt) + " above the ground.",
                    o.tooHeavy || o.wait < 6);
                break;
            case Step.Flip:
                Say("Flip", me ? "FLIP NOW: " + o.engines + " engines, " + Pct(o.throttle) : "Flipping",
                    "Swing the nose up onto the dot; the engines turn it.", true);
                break;
            case Step.Burn:
                Burning(v, me, o);
                break;
            case Step.Down:
                bool held = pilot.hold != null && pilot.hold.caught;
                Say("Home", held ? pilot.hold.state : "Landed", held ? "Recover Starship before you use this tower again." : "");
                break;
            default:
                Say("", "", "The flying help works on worlds with air.");
                break;
            }
        }
        void Burning(Vessel v, bool me, ShipOrder o)
        {
            bool arms = pilot.GoingHome && pilot.ToArms;
            string off = pilot.GoingHome ? ", " + pilot.Near.Aside.ToString("F0") + " m off centre" : "";
            string doing = !arms ? "Landing burn"
                : pilot.guide.ret.Outside ? "Down beside the tower"
                : pilot.guide.ret.check ? "In between the arms"
                : "Down into the arms";
            Say("Landing burn", me ? "Stay on the dot: " + Pct(o.throttle) : doing,
                Panel.High(Math.Max(0, pilot.now.height)) + (arms ? " above the arms" : " up") + off + ", falling " +
                    (-v.verticalSpeed).ToString("F0") + " m/s, drifting " + v.horizontalSrfSpeed.ToString("F0") + " m/s." +
                    (o.engines == 3 && pilot.Lit == 3 && me ? " Use only the 3 centre engines." : ""),
                me && pilot.Lit == 0);
        }
        static string S2(double t)
        {
            return t < 90 ? S(t) : t < 5400 ? (t / 60).ToString("F0") + " min" : (t / 3600).ToString("F1") + " hours";
        }
        void FlyHome()
        {
            if (pilot == null || pilot.on)
                return;
            if (Dock.On && !Dock.Leaving)
            {
                note = Taken;
                return;
            }
            if (pilot.v.packed)
            {
                note = "Stop time warp first.";
                return;
            }
            if (!OneHull(pilot.v))
            {
                note = "Undock first: Fly home brings one Starship down, not two.";
                return;
            }
            leaver = pilot.v;
            leave.Press();
        }
        void StartHome()
        {
            string why = pilot.ComeHome(keep, least);
            double effort = pilot.Effort;
            U.Log("flaps for the fall: " + (effort * 100).ToString("F0") + " % of their travel");
            note = why == "" && effort > Balance.Most
                       ? "Careful: with this cargo the nose is too heavy for the flaps. Starship may tip over on the way down."
                       : why != "" || !pilot.sparing ? why
                       : "Tight on fuel: if there isn't enough for the arms, it lands on the ground beside the tower.";
            if (why == "")
            {
                pilot.dropped = "";
                ShipAuto = true;
            }
            else
                U.Log("not flying home: " + why);
        }
        string Heavy()
        {
            string how = pilot.StopAt(keep) >= 0 ? " Press Dump, or burn fuel, until " : " Burn fuel until ";
            return how + Math.Max(0, pilot.Most).ToString("F0") + " t is left; you have " +
                   pilot.Fuel().ToString("F0") + " t.";
        }
        string Roll(ShipOrder o)
        {
            if (o.belly.Mag < .5)
                return "";
            V3 n = pilot.now.nose, a = pilot.now.belly.Off(n).Unit, c = o.belly.Off(n).Unit;
            double r = Math.Atan2(V3.Dot(V3.Cross(a, c), n), V3.Dot(a, c)) * 57.3;
            return Math.Abs(r) < 12
                       ? ""
                       : "Roll " + (r > 0 ? "left " : "right ") + Math.Abs(r).ToString("F0") + "° to put the heat shield first. ";
        }
    }
}
