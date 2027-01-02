// What the bot sees: reads the game into a Seen for Bot.cs. Changes nothing.
using System;
using System.Collections.Generic;
using System.Globalization;
using StarshipRefuel;
using UnityEngine;
namespace StarshipMissions
{
    static class U
    {
        public static void Log(string s) { Debug.Log("[StarshipMissions] " + s); }
        public static double Clock { get { return Planetarium.GetUniversalTime(); } }
        public static bool Number(string s, out double d)
        {
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        }
        public static string Name(Part p) { return p.partInfo.name; }
    }

    static class Ships
    {
        const double PadSize = 150;      // m: whatever stands nearer than this is in the way
        const double Litre = .005;       // t in one unit of KSP's fuel

        /// The part that names a ship for the bot: its root, which keeps its number through docking and undocking.
        public static uint Key(Vessel v)
        {
            if (v.loaded) return v.rootPart.flightID;
            ProtoVessel p = v.protoVessel;
            return p == null || p.protoPartSnapshots.Count == 0 ? 0 : p.protoPartSnapshots[p.rootIndex].flightID;
        }
        public static bool Holds(Vessel v, uint key)
        {
            if (key == 0) return false;
            if (v.loaded) return v.parts.Exists(p => p.flightID == key);
            return v.protoVessel != null && v.protoVessel.protoPartSnapshots.Exists(p => p.flightID == key);
        }
        public static Vessel Find(uint key)
        {
            return key == 0 ? null : FlightGlobals.Vessels.Find(v => v != null && Holds(v, key));
        }
        public static bool Clear(Vessel v)
        {
            CelestialBody b = v.mainBody;
            return v.situation == Vessel.Situations.ORBITING && v.orbit.PeR > b.Radius + (b.atmosphere ? b.atmosphereDepth : 5000);
        }

        // ---------------------------------------------------------------- fuel
        /// Tonnes of fuel that still fit in the ship with this key.
        public static double Room(Vessel v, uint key)
        {
            if (v == null) return -1;
            if (!v.loaded) return StoredRoom(v);
            Part p = v.parts.Find(q => q.flightID == key);
            return p == null ? -1 : Ship.Tonnes(Ship.Tanks(Ship.Side(p), true), true);
        }
        static double StoredRoom(Vessel v)
        {
            double t = 0;
            if (v.protoVessel == null) return -1;
            foreach (ProtoPartSnapshot p in v.protoVessel.protoPartSnapshots)
                foreach (ProtoPartResourceSnapshot r in p.resources)
                    if (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer") t += (r.maxAmount - r.amount) * Litre;
            return t;
        }
        /// The docked port on the tanker's side.
        public static ModuleRefuelPort Port(Vessel v, uint tanker)
        {
            if (v == null || !v.loaded) return null;
            foreach (ModuleRefuelPort p in v.FindPartModulesImplementing<ModuleRefuelPort>())
                if (p.Partner() != null && Ship.Side(p.part).Exists(q => q.flightID == tanker)) return p;
            return null;
        }

        /// A free refueling socket: the ship can be filled.
        const string Drogue = "StarshipRefuel.portDrogue";
        static bool FreeSocket(Part p)
        {
            return U.Name(p).StartsWith(Drogue, StringComparison.Ordinal) && p.FindModuleImplementing<ModuleRefuelPort>().Partner() == null;
        }
        public static bool Socket(Vessel v)
        {
            if (v.loaded) return v.parts.Exists(FreeSocket);
            return v.protoVessel != null && v.protoVessel.protoPartSnapshots.Exists(p => p.partName.StartsWith(Drogue, StringComparison.Ordinal));
        }

        // ---------------------------------------------------------------- the pads
        public static bool Pad(string site, out Vector3d at)
        {
            at = Vector3d.zero;
            PSystemSetup.SpaceCenterFacility f = PSystemSetup.Instance.GetSpaceCenterFacility(site);
            PSystemSetup.SpaceCenterFacility.SpawnPoint p = f == null ? null : f.GetSpawnPoint(site);
            Transform t = p == null ? null : p.GetSpawnPointTransform();
            if (t == null) return false;
            at = t.position;
            return true;
        }
        static bool Resting(Vessel v)
        {
            return v.vesselType != VesselType.Flag && (v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH);
        }
        public static List<Vessel> OnPad(string site)
        {
            Vector3d at;
            var o = new List<Vessel>();
            if (!Pad(site, out at)) return o;
            CelestialBody home = FlightGlobals.GetHomeBody();
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == null || v.mainBody != home || !Resting(v)) continue;
                Vector3d p = home.GetWorldSurfacePosition(v.latitude, v.longitude, v.altitude);
                if ((p - at).magnitude < PadSize) o.Add(v);
            }
            return o;
        }
        // ---------------------------------------------------------------- Starbase's towers, by the autopilot's own rule (Tower.Free)
        const double Yard = 700;         // m round a tower: both towers, and the ground where a ship without a tower lands
        static List<Transform> Towers()
        {
            var o = new List<Transform>();
            CelestialBody home = FlightGlobals.GetHomeBody();
            if (home == null || home.pqsController == null) return o;
            foreach (Transform t in home.pqsController.transform)
                if (t.name == "Starbase" || t.name == "Starbase2") o.Add(t);
            return o;
        }
        static Vector3d Where(Vessel v) { return v.mainBody.GetWorldSurfacePosition(v.latitude, v.longitude, v.altitude); }
        static int Size(Vessel v) { return v.loaded ? v.parts.Count : v.protoVessel == null ? 0 : v.protoVessel.protoPartSnapshots.Count; }
        static bool Holds(Transform tower, Vessel v)
        {
            if (v == null || v.mainBody != FlightGlobals.GetHomeBody() || Size(v) < 4) return false;
            Vector3 d = tower.InverseTransformPoint(Where(v));
            return new Vector2(d.x, d.z).magnitude < 40 && d.y > -20 && d.y < 260;
        }
        /// How many towers can take a ship now; -1 when they can't be found.
        public static int FreeTowers(bool due)
        {
            List<Transform> all = Towers();
            if (all.Count == 0) return -1;
            return all.FindAll(t => !(due && t.name == Bot.Starbase) && !FlightGlobals.Vessels.Exists(v => Holds(t, v))).Count;
        }
        /// Everything that rests at the towers or on the ground beside them.
        public static List<Vessel> InYard()
        {
            List<Transform> all = Towers();
            return FlightGlobals.Vessels.FindAll(v => v != null && v.mainBody == FlightGlobals.GetHomeBody() && Resting(v)
                && all.Exists(t => (Where(v) - t.position).magnitude < Yard));
        }

        static bool Has(Vessel v, string module)
        {
            if (v.loaded) return v.parts.Exists(p => p.Modules.Contains(module));
            return v.protoVessel.protoPartSnapshots.Exists(p => p.modules.Exists(m => m.moduleName == module));
        }
        static uint Launch(Vessel v)
        {
            if (v.loaded) return v.rootPart.missionID;
            return v.protoVessel == null || v.protoVessel.protoPartSnapshots.Count == 0 ? 0 : v.protoVessel.protoPartSnapshots[0].missionID;
        }
        /// A mission from an older save knows its tankers but not its launches, which name the boosters.
        public static void Learn(Bot bot)
        {
            foreach (uint k in bot.used)
            {
                Vessel v = Find(k);
                if (v != null && !Holds(v, bot.Now == null ? 0 : bot.StepOf(bot.Now).target)) bot.Launched(Launch(v));
            }
        }
        /// A tanker or a booster that this mission launched and that is home with nobody aboard: the bot may recover those, and nothing else.
        public static bool Used(Vessel v, Bot bot)
        {
            if (v.GetCrewCount() > 0 || v.situation == Vessel.Situations.PRELAUNCH) return false;
            if (bot.used.Exists(k => Holds(v, k))) return true;
            return Has(v, "ModuleBoosterReturn") && !Has(v, "ModuleCommand") && bot.launches.Contains(Launch(v));
        }
        /// On rails, or fast time warp hasn't quite ended. The rate's index is already 0 while the ship is still on rails and KSP slows down,
        /// so the index says nothing: undocking then made KSP delete the other ship (first run, 2027-01-01).
        public static bool Railed(Vessel v)
        {
            return v.packed || TimeWarp.WarpMode == TimeWarp.Modes.HIGH && TimeWarp.CurrentRate > 1.001f;
        }
        /// Super Heavy still flying close enough for KSP to simulate it.
        public static bool Booster()
        {
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
                foreach (Part p in v.parts)
                {
                    PartModule m = p.Modules.Contains("ModuleBoosterReturn") ? p.Modules["ModuleBoosterReturn"] : null;
                    if (m != null && m.Fields["flying"] != null && (bool)m.Fields.GetValue("flying")) return true;
                }
            return false;
        }
    }

    static class Eyes
    {
        public static Seen Look(Bot bot, bool hands)
        {
            var s = new Seen { now = U.Clock, real = Time.realtimeSinceStartup, hands = hands };
            s.flightScene = HighLogic.LoadedSceneIsFlight;
            s.center = HighLogic.LoadedScene == GameScenes.SPACECENTER;
            s.steady = (s.flightScene || s.center) && Time.timeSinceLevelLoad > 4 && (!s.flightScene || FlightGlobals.ready);
            if (!s.steady) return s;
            Flight f = bot.Now;
            if (f == null) return s;
            Target(bot, f, s);
            Ships.Learn(bot);
            Ground(bot, f, s);
            Vessel v = Ships.Find(f.ship);
            s.alive = v != null;
            if (v != null) s.orbit = Ships.Clear(v);
            if (s.flightScene) InFlight(f, v, s);
            return s;
        }
        static void Target(Bot bot, Flight f, Seen s)
        {
            uint key = bot.StepOf(f).target;
            Vessel w = Ships.Find(key);
            s.target = w != null;
            s.room = Ships.Room(w, key);
            s.joined = w != null && Ships.Holds(w, f.ship);
        }
        static void Ground(Bot bot, Flight f, Seen s)
        {
            if (f.stage == Stage.Ready || f.stage == Stage.Home)
            {
                s.due = Link.Coming(Bot.Starbase) > s.now - 2;
                s.towers = Ships.FreeTowers(s.due);
                s.yardOurs = Ships.InYard().Exists(v => Ships.Used(v, bot));
            }
            if (f.stage != Stage.Ready) return;
            s.coming = Link.Coming(f.site);
            foreach (Vessel v in Ships.OnPad(f.site))
                if (Ships.Used(v, bot)) s.padOurs = true;
                else if (v.vesselType != VesselType.Debris) s.padOther = true;
        }
        static void InFlight(Flight f, Vessel v, Seen s)
        {
            Vessel a = FlightGlobals.ActiveVessel;
            s.canLeave = FlightGlobals.ClearToSave(false) == ClearToSaveStatus.CLEAR;
            s.booster = Ships.Booster();
            s.pilot = Link.On;
            s.homeward = Link.Homeward;
            s.dropped = Link.Dropped;
            s.docking = Docking.On;
            s.leaving = Docking.Leaving;
            s.near = f.stage == Stage.Leave && Docking.Near() != null;
            s.window = LaunchWindow.Launch;
            if (v == null) return;
            s.active = v == a;
            s.packed = Ships.Railed(v);
            s.pad = v.situation == Vessel.Situations.PRELAUNCH || f.stage == Stage.Pad && v.Landed;
            s.down = v.LandedOrSplashed;
            ModuleRefuelPort p = Ships.Port(v, f.ship);
            if (p == null) return;
            s.sending = p.sending;
            s.moved = p.moved;
            s.canSend = p.CanSend();
        }
    }
}
