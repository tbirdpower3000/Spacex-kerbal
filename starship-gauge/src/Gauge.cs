// StarshipGauge, the KSP side: the "Can I make it?" card and the autosaves before risky steps. Unofficial, fan-made, needs no other mods.
// Trip.cs and Reach.cs do the sums, Watch.cs decides when to save, Card.cs says how it looks. This file only reads the game,
// draws, and writes and clears away its own saves. It never touches the ship.
// The autopilot (StarshipAutopilot) and docking (StarshipRefuel) are looked up by name, so it also runs without them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using UnityEngine;
using AP = StarshipAutopilot;
using RF = StarshipRefuel;

namespace StarshipGauge
{
    /// What the other two plugins can tell us.
    static class Others
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static bool looked;
        static FieldInfo auto, beside;
        static MethodInfo docking,
            find;

        static void Look()
        {
            if (looked)
                return;
            looked = true;
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
            {
                Type hud = a.assembly.GetType("StarshipAutopilot.Hud", false),
                    dock = a.assembly.GetType("StarshipRefuel.Docking", false),
                    docker = a.assembly.GetType("StarshipRefuel.Docker", false);
                if (hud != null)
                {
                    auto = hud.GetField("ShipAuto", Any);
                    beside = hud.GetField("Beside", Any);
                }
                if (dock != null && dock.GetProperty("On", Any) != null)
                    docking = dock.GetProperty("On", Any).GetGetMethod(true);
                if (docker != null)
                    find = docker.GetMethod("Find", Any);
            }
            Gauge.Log("autopilot " + (auto != null ? "found" : "not found") + ", docking " + (docking != null && find != null ? "found" : "not found"));
        }

        public static bool Auto { get { Look(); return auto != null && (bool)auto.GetValue(null); } }

        public static bool Docking { get { Look(); return docking != null && (bool)docking.Invoke(null, null); } }

        /// The autopilot comes in beside the tower first, which takes a little more fuel.
        public static bool Beside { get { Look(); return beside != null && (bool)beside.GetValue(null); } }

        /// The ship the docking autopilot would go to, or null.
        public static Vessel Target(Vessel v)
        {
            Look();
            if (find == null)
                return null;
            var args = new object[find.GetParameters().Length];
            for (int i = 1; i < args.Length; i++)
                args[i] = false; // not from the launch pad
            args[0] = v;
            return find.Invoke(null, args) as Vessel;
        }
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Gauge : MonoBehaviour, IPen
    {
        const string Hulls = "StarshipV3.shipEngine StarshipV4.shipEngine StarshipMoon.landerEngine StarshipRefuel.depotEngine StarshipV4.landerEngine StarshipV4.depotEngine",
            Booster = "StarshipV3.boostCluster StarshipV4.boostCluster";
        const double Longer = 1.34; // a V4 ship's length over V3's, as in the autopilot's Hud.cs
        readonly Card card = new Card();
        readonly Watch watch = new Watch();
        readonly Shelf shelf = new Shelf();
        bool hidden,
            broken;
        float next,
            nextFind,
            opened = -1;
        Vessel ship,
            other;
        AP.World world;
        CelestialBody worldOf;
        double lastAt = -1; // real time of the newest save
        string lastWhat = "";
        Risk due; // a save that KSP didn't allow yet
        float dueUntil;

        static string Folder { get { return KSPUtil.ApplicationRootPath + "GameData/StarshipGauge/PluginData/"; } }

        public static void Log(string s)
        {
            Debug.Log("[StarshipGauge] " + s);
        }

        // ------------------------------------------------ start and end
        public void Awake()
        {
            card.fold = () => { card.mini = !card.mini; Keep(); };
            card.flip = () => { card.saves = !card.saves; Keep(); Log("autosaves " + (card.saves ? "on" : "off")); };
            GameEvents.onHideUI.Add(Hide);
            GameEvents.onShowUI.Add(Show);
            try
            {
                if (File.Exists(Folder + "autosaves.txt"))
                    shelf.Read(File.ReadAllText(Folder + "autosaves.txt"));
                if (File.Exists(Folder + "gauge.txt"))
                {
                    string[] a = File.ReadAllText(Folder + "gauge.txt").Split(' ');
                    var c = System.Globalization.CultureInfo.InvariantCulture;
                    at = new Vector2(float.Parse(a[0], c), float.Parse(a[1], c));
                    card.mini = a[2] == "1";
                    card.saves = a[3] != "0";
                }
            }
            catch (Exception e)
            {
                Log("settings not read: " + e.Message);
            }
        }

        public void OnDestroy()
        {
            GameEvents.onHideUI.Remove(Hide);
            GameEvents.onShowUI.Remove(Show);
        }

        void Hide() { hidden = true; }

        void Show() { hidden = false; }

        void Keep()
        {
            var c = System.Globalization.CultureInfo.InvariantCulture;
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Folder + "gauge.txt", at.x.ToString("F4", c) + " " + at.y.ToString("F4", c) + " " + (card.mini ? 1 : 0) + " " + (card.saves ? 1 : 0));
            }
            catch (Exception e)
            {
                Log("settings not kept: " + e.Message);
            }
        }

        // ------------------------------------------------ a few times a second
        public void Update()
        {
            if (broken || !FlightGlobals.ready || FlightGlobals.ActiveVessel == null || Time.realtimeSinceStartup < next)
                return;
            next = Time.realtimeSinceStartup + .25f;
            if (opened < 0)
                opened = Time.realtimeSinceStartup;
            try
            {
                Tick(FlightGlobals.ActiveVessel);
            }
            catch (Exception e)
            {
                broken = true; // leave the rest of the flight alone rather than fail four times a second
                card.rows.Clear();
                Log("switched off until the next flight: " + e);
            }
        }

        static bool Has(Vessel v, string names, out int count)
        {
            count = 0;
            foreach (Part p in v.parts)
                if (p.partInfo != null && names.Contains(p.partInfo.name))
                    count++;
            return count > 0;
        }

        void Tick(Vessel v)
        {
            int hulls,
                boosters;
            bool mine = Has(v, Hulls, out hulls);
            if (!mine || Has(v, Booster, out boosters) || v.state == Vessel.State.DEAD)
            {
                card.rows.Clear();
                due = Risk.None;
                return;
            }
            if (v != ship)
            {
                ship = v;
                other = null;
                nextFind = 0;
                Forget();
            }
            bool docking = Others.Docking;
            if (Time.realtimeSinceStartup >= nextFind)
            {
                nextFind = Time.realtimeSinceStartup + 2;
                Vessel w = hulls == 1 ? Others.Target(v) : null;
                if (w != other && !docking)
                {
                    other = w;
                    Forget();
                }
            }
            if (hulls > 1)
                card.rows = new List<Row> { new Row { name = "Docked together", say = "Shows after undocking", note = "Both ships' fuel is counted as one now." } };
            else if (v.mainBody.atmosphere && v.altitude < .3 * v.mainBody.atmosphereDepth && v.ctrlState.mainThrottle > .01f)
                card.rows.Clear(); // the landing burn is on: too late to ask
            else
                card.rows = Trip.Ask(Read(v, docking));
            if (card.saves && !BoosterFlying(v))
                Guard(v, docking);
            else
                due = Risk.None;
            card.last = lastAt < 0 ? "None yet on this flight" : "Last: " + lastWhat + ", " + Ago(Time.realtimeSinceStartup - lastAt);
        }

        static string Ago(double s)
        {
            return s < 60 ? "just now" : s < 5400 ? (s / 60).ToString("F0") + " min ago" : (s / 3600).ToString("F0") + " h ago";
        }

        // ------------------------------------------------ reading the ship
        static double Load(Part p, string name)
        {
            PartResource r = p.Resources.Get(name);
            return r == null ? 0 : r.amount * r.info.density;
        }

        static double Fuel(Vessel v, bool nose)
        {
            double fuel = 0,
                ox = 0;
            foreach (Part p in v.parts)
                if (nose || p.FindModuleImplementing<ModuleCommand>() == null)
                {
                    fuel += Load(p, "LiquidFuel");
                    ox += Load(p, "Oxidizer");
                }
            return Math.Min(fuel / .45, ox / .55); // they burn together at 45 to 55
        }

        static PartModule Find(Vessel v, string name)
        {
            foreach (Part p in v.parts)
                foreach (PartModule m in p.Modules)
                    if (m.moduleName == name)
                        return m;
            return null;
        }

        static Body World(CelestialBody b, bool moonOfHome)
        {
            return new Body
            {
                name = b.displayName.Split('^')[0],
                mu = b.gravParameter,
                radius = b.Radius,
                air = b.atmosphere ? b.atmosphereDepth : 0,
                orbit = moonOfHome ? b.orbit.semiMajorAxis : 0,
                soi = b.sphereOfInfluence,
            };
        }

        Now Read(Vessel v, bool docking)
        {
            CelestialBody home = FlightGlobals.GetHomeBody(),
                b = v.mainBody;
            Orbit o = v.orbit;
            var s = new Now
            {
                mass = v.totalMass,
                fuel = Fuel(v, true),
                landed = v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH,
                docking = docking,
                low = o.PeA,
                high = o.eccentricity < 1 ? o.ApA : -1,
                height = Math.Max(0, v.radarAltitude),
                speed = v.srfSpeed,
                climb = v.verticalSpeed,
            };
            s.home = World(home, false);
            s.here = b == home ? s.home : World(b, b.referenceBody == home);
            Orbit after = o.nextPatch;
            s.headedHome = o.patchEndTransition == Orbit.PatchTransitionType.ESCAPE && after != null && after.referenceBody == home && home.atmosphere && after.PeA < home.atmosphereDepth;
            Engines(v, s);
            foreach (Part p in v.parts)
                if (p.partInfo.name.Contains("shipFlapAft"))
                    s.flaps = true;
            if (s.flaps && home.atmosphere)
                s.reserve = Reserve(v, home, s.mass, s.fuel, false);
                s.least = Reserve(v, home, s.mass, s.fuel, true);
            if (other != null && b == other.mainBody && !s.landed)
            {
                s.other = other.GetDisplayName().Split('^')[0];
                double kept = 0;
                foreach (Part p in v.parts)
                    foreach (PartModule m in p.Modules)
                        if (m.moduleName == "ModuleRefuelPort" && m.Fields["keep"] != null)
                            kept = Math.Max(kept, Convert.ToDouble(m.Fields["keep"].GetValue(m)));
                s.tank = Math.Max(0, Fuel(v, false) - kept);
                if (!docking)
                    Search(v, b);
                lock (gate)
                {
                    s.plane = plane;
                    s.reach = reach;
                    s.searching = !answered;
                }
            }
            return s;
        }

        /// Pushes and exhaust speeds: the Raptors together for the big burns, the most efficient kind alone for docking, as the docking autopilot does.
        static void Engines(Vessel v, Now s)
        {
            double push = 0,
                flow = 0,
                best = 0,
                all = 0,
                allFlow = 0;
            foreach (ModuleEngines e in v.FindPartModulesImplementing<ModuleEngines>())
            {
                double isp = e.atmosphereCurve.Evaluate(0),
                    F = e.maxThrust * e.thrustPercentage / 100;
                if (!e.isEnabled || isp <= 0 || F <= 0)
                    continue;
                best = Math.Max(best, isp);
                all += F;
                allFlow += F / isp;
                if (Plain(e.part).StartsWith("StarshipV3.raptor"))
                {
                    push += F;
                    flow += F / isp;
                }
            }
            if (push <= 0)
            {
                push = all;
                flow = allFlow;
            }
            s.push = Math.Max(1, push);
            s.ve = flow > 0 ? push / flow * 9.80665 : 3300;
            s.dockVe = best > 0 ? best * 9.80665 : 3300;
        }

        /// A V4 part does the same job as the V3 part of that name.
        static string Plain(Part p)
        {
            return p.partInfo.name.Replace("StarshipV4.", "StarshipV3.");
        }

        /// The autopilot's own sum for braking, flipping and landing at home. Same readings as its display uses (Hud.cs, ShipPilot.Read).
        Func<double, double, double, double> Reserve(Vessel v, CelestialBody home, double mass, double fuel, bool least)
        {
            if (worldOf != home)
            {
                worldOf = home;
                world = Air(home);
            }
            double sea = home.atmospherePressureSeaLevel / 101.325,
                p = v.staticPressurekPa / 101.325,
                l3 = 0,
                l6 = 0,
                f3 = 0,
                f6 = 0,
                grip = .259,
                vacs = 0,
                size = v.parts.Exists(q => q.partInfo.name == "StarshipV4.shipEngine") ? Longer : 1,
                isp3 = 300,
                arm = 18;
            Part hull = v.parts.Find(q => Hulls.Contains(q.partInfo.name));
            bool first = true;
            foreach (ModuleEnginesFX e in v.FindPartModulesImplementing<ModuleEnginesFX>())
            {
                double vac = Math.Max(1, e.atmosphereCurve.Evaluate(0)),
                    low = e.maxThrust * Math.Max(1, e.atmosphereCurve.Evaluate((float)sea)) / vac,
                    now = Math.Max(1, e.atmosphereCurve.Evaluate((float)p));
                if (Plain(e.part) == "StarshipV3.raptorVac")
                {
                    l6 += low;
                    f6 += e.maxThrust * now / vac;
                    vacs++;
                }
                if (Plain(e.part) != "StarshipV3.raptorSl")
                    continue;
                l3 += low;
                l6 += low;
                f3 += e.maxThrust * now / vac;
                f6 += e.maxThrust * now / vac;
                double d = Vector3.Dot(v.CoM - e.part.partTransform.position, hull.partTransform.up);
                arm = first ? d : Math.Max(arm, d);
                if (first)
                    isp3 = now;
                var gimbal = e.part.FindModuleImplementing<ModuleGimbal>();
                if (gimbal != null)
                    grip = Math.Sin(gimbal.gimbalRange * Math.PI / 180);
                first = false;
            }
            if (first)
                return null;
            var guide = new AP.ShipGuide(world, new AP.V3(world.radius + 1e5, 0, 0)) { arms = Find(v, "ModuleShipCatch") != null, safe = Others.Beside, landing = v.altitude < world.top && v.verticalSpeed < 0 };
            double spin = (.8 * f3 * grip * arm + 2000) / Math.Max(1, v.MOI.x);
            Func<double, AP.Flight> ship = dry => new AP.Flight { mass = dry + fuel, prop = fuel, low3 = l3, low6 = l6, f3 = Math.Max(1, f3), f6 = Math.Max(1, f6), ve3 = isp3 * 9.80665, spinUp = spin, cda = 240 * size, size = size, sets = 1 + vacs / 3 };
            return (dry, low, high) => least ? guide.Least(ship(dry), low, high) : guide.Reserve(ship(dry), low, high);
        }

        /// The planet's air as a table, the same way the autopilot reads it (Autopilot.cs, U.Planet).
        static AP.World Air(CelestialBody b)
        {
            const int n = 2000;
            double top = b.atmosphereDepth;
            var t = new AP.Air[n + 2];
            for (int i = 0; i < n + 2; i++)
            {
                double h = top * i / n,
                    p = b.GetPressure(h),
                    T = b.GetTemperature(h),
                    d = b.GetDensity(p, T);
                t[i] = new AP.Air { p = p, rho = d, sound = Math.Max(150, d > 0 ? b.GetSpeedOfSound(p, d) : 300) };
            }
            return new AP.World
            {
                mu = b.gravParameter,
                radius = b.Radius,
                top = top,
                spin = new AP.V3(b.angularVelocity.x, b.angularVelocity.y, b.angularVelocity.z),
                air = h => t[(int)Math.Max(0, Math.Min(n, h / top * n))],
            };
        }

        // ------------------------------------------------ the way to the other ship, worked out beside the flight
        readonly object gate = new object();
        double plane,
            reach = -1;
        bool answered,
            busy;
        int round; // which question the answer belongs to
        float nextSearch;

        void Forget()
        {
            lock (gate)
            {
                round++;
                plane = 0;
                reach = -1;
                answered = false;
            }
            nextSearch = 0;
        }

        static RF.V3 V(Vector3d a)
        {
            return new RF.V3(a.x, a.y, a.z);
        }

        void Search(Vessel v, CelestialBody b)
        {
            if (busy || Time.realtimeSinceStartup < nextSearch || v.ctrlState.mainThrottle > .01f && !v.packed)
                return;
            nextSearch = Time.realtimeSinceStartup + 10;
            double now = Planetarium.GetUniversalTime(),
                mu = b.gravParameter,
                floor = b.Radius + (b.atmosphere ? b.atmosphereDepth + 5000 : 15000);
            RF.V3 r = V(v.CoMD - b.position),
                u = V(v.obt_velocity),
                R = V(other.orbit.getRelativePositionAtUT(now).xzy),
                W = V(other.orbit.getOrbitalVelocityAtUT(now).xzy);
            if (other.loaded)
            {
                R = V(other.CoMD - b.position);
                W = V(other.obt_velocity);
            }
            int mine = round;
            busy = true;
            ThreadPool.QueueUserWorkItem(x =>
            {
                double a = 0,
                    c = -1;
                try
                {
                    if (!Reach.Find(mu, floor, r, u, R, W, out a, out c))
                        c = -1;
                }
                catch (Exception)
                {
                    c = -1;
                }
                lock (gate)
                    if (mine == round)
                    {
                        plane = a;
                        reach = double.IsNaN(a + c) ? -1 : c;
                        answered = true;
                    }
                busy = false;
            });
        }

        // ------------------------------------------------ autosaves
        /// Super Heavy on its way home nearby: a save now would hold it in mid-air.
        static bool BoosterFlying(Vessel v)
        {
            foreach (Vessel w in FlightGlobals.VesselsLoaded)
            {
                PartModule m = w == v ? null : Find(w, "ModuleBoosterReturn");
                if (m != null && m.Fields["flying"] != null && (bool)m.Fields["flying"].GetValue(m))
                    return true;
            }
            return false;
        }

        void Guard(Vessel v, bool docking)
        {
            CelestialBody b = v.mainBody;
            Orbit o = v.orbit;
            double air = b.atmosphere ? b.atmosphereDepth : 0,
                now = Planetarium.GetUniversalTime();
            var s = new Look
            {
                ship = v.id.ToString(),
                time = Time.realtimeSinceStartup - opened,
                height = v.altitude,
                ground = v.radarAltitude,
                climb = v.verticalSpeed,
                low = o.PeA,
                air = air,
                radius = b.Radius,
                gravity = b.gravParameter / b.Radius / b.Radius,
                landed = v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH,
                orbiting = v.situation == Vessel.Situations.ORBITING,
                docking = docking,
                auto = Others.Auto,
            };
            if (air > 0 && v.altitude > air && o.PeA < air)
            {
                double t = o.GetNextTimeOfRadius(now, b.Radius + air) - now;
                if (t >= 0 && v.verticalSpeed < 0)
                    s.toAir = t;
            }
            if (other != null && other.loaded)
            {
                s.near = other.id.ToString();
                s.gap = (other.CoMD - v.CoMD).magnitude;
                s.closing = (other.obt_velocity - v.obt_velocity).magnitude;
            }
            Risk k = watch.Go(s);
            if (k != Risk.None)
            {
                due = k;
                dueUntil = Time.realtimeSinceStartup + 10;
            }
            if (due == Risk.None)
                return;
            if (Time.realtimeSinceStartup > dueUntil)
            {
                Log("no save " + Watch.Name(due) + ": KSP said " + FlightGlobals.ClearToSave(false));
                due = Risk.None;
            }
            else if (Allowed())
            {
                k = due;
                due = Risk.None;
                Save(v, k, docking);
            }
        }

        /// The same rules as KSP's own quicksave key.
        static bool Allowed()
        {
            if (!HighLogic.CurrentGame.Parameters.Flight.CanQuickSave)
                return false;
            ClearToSaveStatus c = FlightGlobals.ClearToSave(false);
            return c != ClearToSaveStatus.NOT_WHILE_ABOUT_TO_CRASH && c != ClearToSaveStatus.NOT_WHILE_ON_A_LADDER && c != ClearToSaveStatus.NOT_WHILE_MOVING_OVER_SURFACE;
        }

        void Save(Vessel v, Risk kind, bool docking)
        {
            string folder = HighLogic.SaveFolder,
                dir = KSPUtil.ApplicationRootPath + "saves/" + folder + "/",
                when = KSPUtil.PrintDateCompact(Planetarium.GetUniversalTime(), true).Replace(",", ""),
                name = Shelf.Name(kind, v.GetDisplayName().Split('^')[0], when, x => File.Exists(dir + x + ".sfs"));
            double at = Planetarium.GetUniversalTime();
            if (shelf.Same(folder, kind, name, at))
            {
                Log("no new save " + Watch.Name(kind) + ": there is one from a moment ago");
                return;
            }
            GameEvents.onGameAboutToQuicksave.Fire();
            Game game = HighLogic.CurrentGame.Updated(); // a copy: what is running stays as it is
            game.startScene = GameScenes.FLIGHT; // so that loading it goes straight back to the ship
            string made = GamePersistence.SaveGame(game, name, folder, SaveMode.ABORT); // ABORT: never write over a save that is there
            game.startScene = GameScenes.SPACECENTER;
            if (string.IsNullOrEmpty(made) || !File.Exists(dir + name + ".sfs"))
            {
                Log("the save \"" + name + "\" was not written");
                return;
            }
            lastAt = Time.realtimeSinceStartup;
            lastWhat = Watch.Name(kind);
            Log("saved \"" + name + "\"");
            ScreenMessages.PostScreenMessage("Saved " + lastWhat + ". To come back to it: Alt+F9." + (kind == Risk.Docking && docking ? " Then press Dock again." : kind == Risk.Home ? " Then press Fly home again." : ""), 6f);
            foreach (Shelf.Item old in shelf.Add(new Shelf.Item { folder = folder, file = name, kind = kind, at = at, stamp = File.GetLastWriteTimeUtc(dir + name + ".sfs").Ticks }))
                Clear(old);
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Folder + "autosaves.txt", shelf.Write());
            }
            catch (Exception e)
            {
                Log("list of autosaves not kept: " + e.Message);
            }
        }

        /// Gives saves from before 2027 names that KSP can load. Nothing in them changes, and nothing is written over.
        internal static void Mend()
        {
            string list = Folder + "autosaves.txt";
            if (!File.Exists(list))
                return;
            var shelf = new Shelf();
            shelf.Read(File.ReadAllText(list));
            List<Shelf.Item> bad = shelf.Broken();
            if (bad.Count == 0)
                return;
            foreach (Shelf.Item i in bad)
                try
                {
                    string dir = KSPUtil.ApplicationRootPath + "saves/" + i.folder + "/",
                        plain = Shelf.Plain(i.file),
                        name = plain;
                    if (!File.Exists(dir + i.file + ".sfs"))
                        continue;
                    for (int n = 2; File.Exists(dir + name + ".sfs"); n++)
                        name = plain + " (" + n + ")";
                    File.Move(dir + i.file + ".sfs", dir + name + ".sfs");
                    Log("renamed \"" + i.file + "\" to \"" + name + "\", so that KSP can load it");
                    if (File.Exists(dir + i.file + ".loadmeta") && !File.Exists(dir + name + ".loadmeta"))
                        File.Move(dir + i.file + ".loadmeta", dir + name + ".loadmeta");
                }
                catch (Exception e)
                {
                    Log("couldn't rename \"" + i.file + "\": " + e.Message);
                }
            File.WriteAllText(list, shelf.Write());
        }

        /// Deletes one of our own old saves. If the file was written again since, someone saved over it: then it is theirs and stays.
        static void Clear(Shelf.Item old)
        {
            string path = KSPUtil.ApplicationRootPath + "saves/" + old.folder + "/" + old.file;
            try
            {
                if (!File.Exists(path + ".sfs"))
                    return;
                if (File.GetLastWriteTimeUtc(path + ".sfs").Ticks != old.stamp)
                {
                    Log("left \"" + old.file + "\" alone: it was changed since");
                    return;
                }
                File.Delete(path + ".sfs");
                if (File.Exists(path + ".loadmeta"))
                    File.Delete(path + ".loadmeta");
                Log("cleared away the old save \"" + old.file + "\"");
            }
            catch (Exception e)
            {
                Log("couldn't clear away \"" + old.file + "\": " + e.Message);
            }
        }

        // ------------------------------------------------ drawing
        Vector2 at = new Vector2(-1, -1), // top left corner, as shares of the screen
            grab,
            down;
        bool drag,
            moved;
        readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();

        public void OnGUI()
        {
            if (hidden || broken || card.rows.Count == 0 || !FlightGlobals.ready || MapView.MapIsEnabled && FlightGlobals.ActiveVessel == null)
                return;
            float k = Mathf.Clamp(GameSettings.UI_SCALE, .6f, 2.5f),
                w = (float)Card.W * k,
                h = (float)card.H * k;
            if (at.x < 0)
                at = new Vector2(1 - (w + 50 * k) / Screen.width, .22f); // right side, clear of KSP's own buttons
            var o = new Vector2(Mathf.Clamp(at.x * Screen.width, 0, Mathf.Max(0, Screen.width - w)), Mathf.Clamp(at.y * Screen.height, 0, Mathf.Max(0, Screen.height - h)));
            Matrix4x4 was = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(o.x, o.y, 0), Quaternion.identity, new Vector3(k, k, 1));
            Event e = Event.current;
            bool inside = new Rect(0, 0, (float)Card.W, (float)card.H).Contains(e.mousePosition);
            if (e.type == EventType.MouseDown && inside)
            {
                down = e.mousePosition;
                grab = GUIUtility.GUIToScreenPoint(e.mousePosition) - o;
                drag = true;
                moved = false;
            }
            card.Draw(this);
            GUI.matrix = was;
            if (e.type == EventType.MouseDrag && drag)
            {
                Vector2 m = e.mousePosition - grab;
                if ((m - o).magnitude > 4)
                    moved = true;
                if (moved)
                    at = new Vector2(Mathf.Max(0, m.x / Screen.width), m.y / Screen.height);
                e.Use();
            }
            else if (e.type == EventType.MouseUp && drag)
            {
                drag = false;
                if (moved)
                    Keep();
                e.Use();
            }
            else if (e.type == EventType.MouseDown && inside)
                e.Use();
        }

        static Color C(Ink c)
        {
            return new Color(c.r, c.g, c.b, c.a);
        }

        public void Box(double x, double y, double w, double h, double round, Ink c)
        {
            if (Event.current.type == EventType.Repaint && w > 0 && h > 0)
                GUI.DrawTexture(new Rect((float)x, (float)y, (float)w, (float)h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, C(c), 0, (float)Math.Min(round, Math.Min(w, h) / 2));
        }

        public void Text(double x, double y, double w, double h, string s, int size, bool bold, int align, Ink c)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s))
                return;
            int id = size * 100 + (bold ? 10 : 0) + align + 1 + (h > 30 ? 20 : 0);
            GUIStyle g;
            if (!styles.TryGetValue(id, out g))
            {
                GUI.skin = null;
                g = new GUIStyle(GUI.skin.label)
                {
                    fontSize = size,
                    fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    wordWrap = h > 30,
                    clipping = TextClipping.Clip,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                    alignment = h > 30 ? TextAnchor.UpperLeft : align < 0 ? TextAnchor.MiddleLeft : align > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter,
                };
                styles[id] = g;
            }
            g.normal.textColor = C(c);
            g.Draw(new Rect((float)x, (float)y, (float)w, (float)h), s, false, false, false, false);
        }

        public bool Click(double x, double y, double w, double h)
        {
            var r = new Rect((float)x, (float)y, (float)w, (float)h);
            if (Event.current.type != EventType.MouseUp || !drag || moved || !r.Contains(Event.current.mousePosition) || !r.Contains(down))
                return false;
            GUIUtility.keyboardControl = 0;
            return true;
        }
    }

    /// Once, when the game has loaded: names of older autosaves.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class NameMender : MonoBehaviour
    {
        public void Start()
        {
            try
            {
                Gauge.Mend();
            }
            catch (Exception e)
            {
                Debug.Log("[StarshipGauge] older autosaves not renamed: " + e.Message);
            }
        }
    }
}
