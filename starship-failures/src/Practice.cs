// Failure practice in flight: a toolbar button opens a small window. Nothing breaks until the switch in it is on, and
// it is off again at every start of the game and every new flight.
using System;
using System.Collections.Generic;
using System.IO;
using KSP.UI.Screens;
using UnityEngine;

namespace StarshipFailures
{
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class FailurePractice : MonoBehaviour
    {
        const string SaveName = "Before failure practice";
        const int WindowId = 0x5F41;
        static readonly string[] stuckNames = { "where it is", "open", "folded" };
        static readonly float[] stuckAt = { -1, 0, 70 }; // degrees

        /// A part that can break: what it is called and which one it is.
        class Item
        {
            public Part part;
            public Kind kind;
            public int index;
            public string name;
        }

        readonly Breaker breaker = new Breaker();
        readonly Surprise surprise = new Surprise();
        readonly System.Random dice = new System.Random();
        readonly HashSet<uint> crashed = new HashSet<uint>(); // ships that hit something, by KSP's number
        List<Item> items = new List<Item>();
        Item victim; // what the surprise will break
        Outcome outcome;
        Part watched; // the broken part whose ship is being watched
        uint watchedShip;
        int stage;
        bool on,
            open,
            hidden,
            old; // something was broken when the flight was loaded
        int stuck; // how a flap sticks, an index into stuckAt
        float nextList,
            nextLook;
        string last = "";
        Rect at = new Rect(60, 120, 330, 10);
        ApplicationLauncherButton button;
        Texture2D icon;

        static void Log(string s)
        {
            FailureRecords.Log(s);
        }

        static void Tell(string s)
        {
            ScreenMessages.PostScreenMessage(s, 6f, ScreenMessageStyle.UPPER_CENTER);
        }

        // ------------------------------------------------ start and end
        public void Start()
        {
            icon = Icon();
            GameEvents.onGUIApplicationLauncherReady.Add(AddButton);
            GameEvents.onHideUI.Add(Hide);
            GameEvents.onShowUI.Add(Show);
            GameEvents.onCrash.Add(Crash);
            GameEvents.onCrashSplashdown.Add(Crash);
            if (ApplicationLauncher.Ready)
                AddButton();
        }

        public void OnDestroy()
        {
            GameEvents.onGUIApplicationLauncherReady.Remove(AddButton);
            GameEvents.onHideUI.Remove(Hide);
            GameEvents.onShowUI.Remove(Show);
            GameEvents.onCrash.Remove(Crash);
            GameEvents.onCrashSplashdown.Remove(Crash);
            if (button != null && ApplicationLauncher.Instance != null)
                ApplicationLauncher.Instance.RemoveModApplication(button);
        }

        void AddButton()
        {
            if (button == null)
                button = ApplicationLauncher.Instance.AddModApplication(
                    () => open = true, () => open = false, null, null, null, null, ApplicationLauncher.AppScenes.FLIGHT, icon);
        }

        void Hide()
        {
            hidden = true;
        }

        void Show()
        {
            hidden = false;
        }

        void Crash(EventReport e)
        {
            if (e.origin != null && e.origin.vessel != null)
                crashed.Add(e.origin.vessel.persistentId);
        }

        /// A flame with a bar across it.
        static Texture2D Icon()
        {
            const int n = 38;
            var t = new Texture2D(n, n, TextureFormat.ARGB32, false);
            for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                {
                    float dx = Mathf.Abs(x - 18.5f),
                        wide = y < 6 || y > 33 ? 0 : 9f * Mathf.Sin((y - 6) / 27f * Mathf.PI * .8f + .3f);
                    Color c = dx < wide * .5f ? new Color(1, .9f, .5f) : dx < wide ? new Color(1, .5f, .1f) : Color.clear;
                    if (Mathf.Abs(x - y) < 2.5f && x > 4 && x < 33)
                        c = new Color(.95f, .2f, .2f);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        // ------------------------------------------------ every step
        public void FixedUpdate()
        {
            if (!FlightGlobals.ready || FlightGlobals.ActiveVessel == null)
                return;
            List<Break> all = FailureRecords.list;
            if (Time.time >= nextList)
            {
                nextList = Time.time + .5f;
                items = Find(FlightGlobals.ActiveVessel);
                ApplyAll();
                old |= !on && (all.Count > 0 || FailureRecords.noLight > 0);
            }
            foreach (Break b in all)
                if (b.kind == Kind.Engine)
                    KeepOut(b);
            Await();
            WontLight();
            Follow();
        }

        /// Waits for the surprise. Its clock only runs while the chosen part is in use.
        void Await()
        {
            if (victim == null)
                return;
            if (victim.part == null || victim.part.vessel == null)
                victim = null; // gone before it could fail
            else if (!victim.part.vessel.packed && surprise.Tick(TimeWarp.fixedDeltaTime, Breaker.InUse(victim.part, victim.kind)))
            {
                Do(victim, dice.Next(stuckAt.Length));
                victim = null;
            }
        }

        /// The landing engines chosen not to light fail in the step in which the landing burn lights.
        void WontLight()
        {
            if (FailureRecords.noLight <= 0)
                return;
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
            {
                Part p = v.packed ? null : v.parts.Find(Breaker.Booster);
                if (p == null || !NoLight.Now(Breaker.LandingLit(p), v.radarAltitude, v.verticalSpeed))
                    continue;
                int n = FailureRecords.noLight;
                FailureRecords.noLight = 0;
                List<int> which = NoLight.Pick(n, dice, x => Broken(p, Kind.Nozzle, x) != null);
                foreach (int i in which)
                    Do(new Item { part = p, kind = Kind.Nozzle, index = i, name = "Super Heavy " + Nozzles.Ring(i) }, 0);
                string names = string.Join(", ", which.ConvertAll(i => (i + 1).ToString()).ToArray());
                Log(which.Count + " of 13 landing engines didn't light at " + v.radarAltitude.ToString("F0") + " m: number " + names);
                return;
            }
        }

        static Part Loaded(uint id)
        {
            Part p = FlightGlobals.FindPartByID(id);
            return p != null && p.vessel != null && p.vessel.loaded && !p.vessel.packed ? p : null;
        }

        static void KeepOut(Break b)
        {
            Part p = Loaded(b.part);
            if (p != null)
                foreach (ModuleEngines e in p.FindModulesImplementing<ModuleEngines>())
                    Breaker.Douse(e);
        }

        void ApplyAll()
        {
            var done = new HashSet<uint>();
            foreach (Break b in FailureRecords.list)
            {
                Part p = done.Add(b.part) ? Loaded(b.part) : null;
                if (p != null)
                    breaker.Apply(p, FailureRecords.list);
            }
        }

        // ------------------------------------------------ what can break
        static List<Item> Find(Vessel v)
        {
            var l = new List<Item>();
            int sl = 0,
                vac = 0;
            Part leftFlap = v.parts.Find(p => p.partInfo.name == "StarshipV3.shipFlapFl");
            foreach (Part p in v.parts)
            {
                if (Breaker.Raptor(p))
                {
                    bool center = p.partInfo.name.EndsWith("Sl");
                    string name = center ? "center engine " + ++sl : "vacuum engine " + ++vac;
                    l.Add(new Item { part = p, kind = Kind.Engine, name = name });
                }
                else if (Breaker.Flap(p) != null)
                    l.Add(new Item { part = p, kind = Kind.Flap, name = Side(p, leftFlap) + " flap" });
            }
            return l;
        }

        /// Left and right as the forward flaps are named.
        static string Side(Part flap, Part left)
        {
            string n = flap.partInfo.name;
            if (n.EndsWith("Fl"))
                return "left forward";
            if (n.EndsWith("Fr"))
                return "right forward";
            if (left == null || left.parent == null || flap.parent == null)
                return "rear";
            Vector3 a = left.transform.position - left.parent.transform.position,
                b = flap.transform.position - flap.parent.transform.position,
                up = flap.parent.transform.up;
            return Vector3.Dot(Vector3.ProjectOnPlane(a, up), Vector3.ProjectOnPlane(b, up)) > 0 ? "left rear" : "right rear";
        }

        static Part Cluster()
        {
            return FlightGlobals.ActiveVessel.parts.Find(Breaker.Booster);
        }

        static Break Broken(Part p, Kind kind, int index)
        {
            return FailureRecords.list.Find(b => b.Same(p.flightID, kind, index));
        }

        static int NextNozzle(Part p, int from, int to)
        {
            return Nozzles.Next(from, to, i => Broken(p, Kind.Nozzle, i) != null);
        }

        // ------------------------------------------------ breaking and mending
        void Do(Item it, int how)
        {
            if (it.part == null || it.part.vessel == null || Broken(it.part, it.kind, it.index) != null)
                return;
            var b = new Break { part = it.part.flightID, kind = it.kind, index = it.index, name = it.name };
            if (it.kind == Kind.Flap)
            {
                Breaker.Remember(b, Breaker.Flap(it.part), stuckAt[how]);
                b.name += " stuck at " + b.stuck.ToString("F0") + "\u00B0";
            }
            FailureRecords.list.Add(b);
            breaker.Apply(it.part, FailureRecords.list);
            Vessel v = it.part.vessel;
            Log(
                "broke " + b.name + " on " + v.vesselName + " at " + v.altitude.ToString("F0") + " m, " + v.srfSpeed.ToString("F0") + " m/s, "
                    + v.verticalSpeed.ToString("F0") + " m/s up, throttle " + v.ctrlState.mainThrottle.ToString("F2") + ", " + v.totalMass.ToString("F0") + " t"
            );
            Tell("Failed: " + b.name);
            outcome = new Outcome();
            watched = it.part;
            watchedShip = v.persistentId;
            crashed.Remove(watchedShip);
            stage = StageManager.CurrentStage;
            last = "";
        }

        void Mend(Break b)
        {
            FailureRecords.list.Remove(b);
            Part p = FlightGlobals.FindPartByID(b.part);
            Breaker.Free(b, p);
            if (p != null)
                breaker.Apply(p, FailureRecords.list);
            Log("mended " + b.name);
        }

        void MendAll()
        {
            surprise.armed = false;
            victim = null;
            outcome = null;
            FailureRecords.noLight = 0;
            last = "";
            foreach (Break b in FailureRecords.list.ToArray())
                Mend(b);
            old = false;
        }

        void Arm()
        {
            var can = new List<Item>(items);
            Part p = Cluster();
            // the booster counts as often as Starship's six engines do
            for (int i = 0; p != null && i < 6; i++)
            {
                int n = dice.Next(33);
                can.Add(new Item { part = p, kind = Kind.Nozzle, index = n, name = "Super Heavy " + Nozzles.Ring(n) });
            }
            can.RemoveAll(x => Broken(x.part, x.kind, x.index) != null);
            if (can.Count == 0)
                return;
            victim = can[dice.Next(can.Count)];
            surprise.Arm(dice);
            Log("a surprise is on its way");
        }

        // ------------------------------------------------ how it ended
        void Follow()
        {
            if (outcome == null || Time.time < nextLook)
                return;
            nextLook = Time.time + .5f;
            bool gone = watched == null || watched.vessel == null,
                hit = crashed.Contains(watchedShip);
            if (gone && !hit)
            { // out of KSP's sight, not lost: Super Heavy's flight is worked out by its autopilot when it is far away
                outcome = null;
                last = "Too far away to see how it ended.";
                return;
            }
            Vessel v = gone ? null : watched.vessel;
            bool staged = StageManager.CurrentStage != stage || !gone && v.persistentId != watchedShip;
            stage = StageManager.CurrentStage;
            if (!gone)
                watchedShip = v.persistentId;
            if (!gone && v.situation == Vessel.Situations.PRELAUNCH)
                return;
            bool news = gone
                ? outcome.Look(.5, false, 0, false, 0, 0, false)
                : outcome.Look(.5, true, v.parts.Count, staged, v.srfSpeed, v.radarAltitude, v.LandedOrSplashed);
            if (!news)
                return;
            last = "The ship " + outcome.said + " with " + Words.List(FailureRecords.list) + ".";
            Log("result: " + last);
            Tell(last);
        }

        // ------------------------------------------------ the window
        public void OnGUI()
        {
            if (!open || hidden || !FlightGlobals.ready || FlightGlobals.ActiveVessel == null)
                return;
            GUI.skin = HighLogic.Skin;
            at = GUILayout.Window(WindowId, at, Draw, "Failure practice");
            at.x = Mathf.Clamp(at.x, 0, Screen.width - 60);
            at.y = Mathf.Clamp(at.y, 0, Screen.height - 60);
        }

        void Draw(int id)
        {
            bool want = GUILayout.Toggle(on, on ? "On: things can break" : "Off: nothing can break");
            if (want != on)
                Switch(want);
            if (on)
                Buttons();
            if (old && !on)
                GUILayout.Label("This save already has something broken: " + Words.List(FailureRecords.list) + "." + Words.Waiting(FailureRecords.noLight));
            if ((FailureRecords.list.Count > 0 || FailureRecords.noLight > 0) && GUILayout.Button("Mend everything"))
                MendAll();
            if (last != "")
                GUILayout.Label(last);
            GUI.DragWindow();
        }

        /// Switching off mends everything, so the switch is also the way back.
        void Switch(bool want)
        {
            on = want;
            Log(on ? "switched on" : "switched off");
            if (on)
                Save();
            else
                MendAll();
            at.height = 10;
        }

        void Buttons()
        {
            if (items.Count > 0)
                GUILayout.Label("Starship: press to break, press again to mend");
            Row(Kind.Engine, "center");
            Row(Kind.Engine, "vacuum");
            Row(Kind.Flap, "forward");
            Row(Kind.Flap, "rear");
            if (items.Exists(x => x.kind == Kind.Flap))
            {
                GUILayout.Label("A flap sticks:");
                stuck = GUILayout.SelectionGrid(stuck, stuckNames, stuckNames.Length);
            }
            Part p = Cluster();
            if (p != null)
            {
                int n = FailureRecords.list.FindAll(b => b.part == p.flightID).Count;
                GUILayout.Label("Super Heavy: " + (33 - n) + " of 33 engines work. Break one more:");
                GUILayout.BeginHorizontal();
                Nozzle(p, "Center", 0, 3);
                Nozzle(p, "Middle ring", 3, 13);
                Nozzle(p, "Outer ring", 13, 33);
                GUILayout.EndHorizontal();
                Landing();
            }
            if (items.Count == 0 && p == null)
                GUILayout.Label("This ship has none of Starship's engines or flaps.");
            else if (victim != null)
                GUILayout.Label("Something will fail. You won't be told what or when.");
            else if (GUILayout.Button("Surprise me"))
                Arm();
        }

        /// How many of the 13 landing engines won't light. Which ones is left to chance.
        static void Landing()
        {
            int n = FailureRecords.noLight;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Won't light for landing: " + n + " of 13");
            if (GUILayout.Button("-", GUILayout.Width(30)) && n > 0)
                n--;
            if (GUILayout.Button("+", GUILayout.Width(30)) && n < NoLight.Most)
                n++;
            GUILayout.EndHorizontal();
            if (n != FailureRecords.noLight)
                Log(n + " landing engines are set not to light");
            FailureRecords.noLight = n;
        }

        void Row(Kind kind, string which)
        {
            var row = items.FindAll(x => x.kind == kind && x.name.Contains(which) && x.part != null);
            if (row.Count == 0)
                return;
            GUILayout.BeginHorizontal();
            foreach (Item it in row)
            {
                Break b = Broken(it.part, it.kind, it.index);
                string text = char.ToUpper(it.name[0]) + it.name.Substring(1).Replace(" engine", "").Replace(" flap", "");
                if (GUILayout.Button(b != null ? "<color=#ff7060>" + text + "</color>" : text))
                {
                    if (b != null)
                        Mend(b);
                    else
                        Do(it, stuck);
                }
            }
            GUILayout.EndHorizontal();
        }

        void Nozzle(Part p, string text, int from, int to)
        {
            int n = NextNozzle(p, from, to);
            if (n >= 0 && GUILayout.Button(text))
                Do(new Item { part = p, kind = Kind.Nozzle, index = n, name = "Super Heavy " + Nozzles.Ring(n) }, 0);
        }

        /// One save to come back to. It only ever writes over its own.
        void Save()
        {
            string file = KSPUtil.ApplicationRootPath + "saves/" + HighLogic.SaveFolder + "/" + SaveName + ".sfs";
            if (!HighLogic.CurrentGame.Parameters.Flight.CanQuickSave || FlightGlobals.ClearToSave(false) == ClearToSaveStatus.NOT_WHILE_ABOUT_TO_CRASH)
            {
                Tell("Failure practice is on. KSP doesn't allow a save right now.");
                return;
            }
            GameEvents.onGameAboutToQuicksave.Fire();
            Game game = HighLogic.CurrentGame.Updated();
            game.startScene = GameScenes.FLIGHT;
            string made = GamePersistence.SaveGame(game, SaveName, HighLogic.SaveFolder, SaveMode.OVERWRITE);
            game.startScene = GameScenes.SPACECENTER;
            bool ok = !string.IsNullOrEmpty(made) && File.Exists(file);
            Log(ok ? "saved \"" + SaveName + "\"" : "the save was not written");
            Tell(ok ? "Failure practice is on. Saved first: Alt+F9, \"" + SaveName + "\"." : "Failure practice is on, but it could not save first.");
        }
    }
}
