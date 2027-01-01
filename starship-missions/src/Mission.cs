// The mission in KSP: keeps the plan in the save, looks at the game twice a second, does what Bot.cs says, and shows the window.
using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using StarshipRefuel;
using UnityEngine;
namespace StarshipMissions
{
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.FLIGHT, GameScenes.SPACECENTER, GameScenes.TRACKSTATION)]
    public class Mission : ScenarioModule, IPen
    {
        const float LoadTime = 400;                 // s: a scene change that the bot asked for is over by then
        const double Touch = .15;                   // a flight key pressed further than this is the player taking over
        static float asked = -999;                  // when the bot last changed the scene; any other loading pauses it
        readonly Panel panel = new Panel();
        readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();
        readonly Film film = new Film();
        Rect box = new Rect(-1, 90, (float)Panel.W, 200);
        ApplicationLauncherButton button;
        Texture2D icon;
        Vessel hooked;
        bool open, hidden, hands;
        float next, listed = -99;

        Bot Bot { get { return panel.bot; } }

        // ---------------------------------------------------------------- start, end and the save
        public void Start()
        {
            icon = Icon();
            panel.start = Begin;
            panel.pause = () => Halt("You paused the mission.");
            panel.carry = Carry;
            panel.drop = () => { Halt(""); panel.bot = new Bot(); listed = -99; };
            GameEvents.onGUIApplicationLauncherReady.Add(AddButton);
            GameEvents.onHideUI.Add(Hide);
            GameEvents.onShowUI.Add(Show);
            if (ApplicationLauncher.Ready) AddButton();
            open |= Bot.steps.Count > 0;
        }
        public void OnDestroy()
        {
            Hook(null);
            GameEvents.onGUIApplicationLauncherReady.Remove(AddButton);
            GameEvents.onHideUI.Remove(Hide);
            GameEvents.onShowUI.Remove(Show);
            if (button != null && ApplicationLauncher.Instance != null) ApplicationLauncher.Instance.RemoveModApplication(button);
            Destroy(icon);
        }
        void Hide() { hidden = true; }
        void Show() { hidden = false; }
        void AddButton()
        {
            const ApplicationLauncher.AppScenes Flying = ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW;
            const ApplicationLauncher.AppScenes Where = Flying | ApplicationLauncher.AppScenes.SPACECENTER;
            if (button == null)
                button = ApplicationLauncher.Instance.AddModApplication(() => open = true, () => open = false, null, null, null, null, Where, icon);
            if (open) button.SetTrue(false);
        }
        /// Two rockets, one behind the other.
        static Texture2D Icon()
        {
            const int N = 38;
            var t = new Texture2D(N, N, TextureFormat.ARGB32, false);
            for (int x = 0; x < N; x++)
                for (int y = 0; y < N; y++)
                {
                    bool near = Rocket(x - 13, y - 4, 26), far = Rocket(x - 25, y - 10, 22);
                    t.SetPixel(x, y, near ? Color.white : far ? new Color(.36f, .84f, .75f) : Color.clear);
                }
            t.Apply();
            return t;
        }
        static bool Rocket(int x, int y, int tall)
        {
            if (y < 0 || y > tall) return false;
            double half = y > tall - 9 ? 4.0 * (tall - y) / 9 : y < 5 ? 6 : 4;
            return Math.Abs(x) <= half;
        }

        public override void OnSave(ConfigNode n)
        {
            foreach (string line in Bot.Write()) n.AddValue("line", line);
            n.AddValue("speed", panel.speed);
            n.AddValue("pump", panel.pump);
            n.AddValue("keep", panel.keep.ToString("F0"));
            n.AddValue("film", panel.film);
        }
        public override void OnLoad(ConfigNode n)
        {
            try { panel.bot = Bot.Read(n.GetValues("line")); }
            catch (Exception e)
            {
                panel.bot = new Bot();
                U.Log("the mission in this save couldn't be read: " + e.Message);
            }
            n.TryGetValue("speed", ref panel.speed);
            n.TryGetValue("pump", ref panel.pump);
            n.TryGetValue("keep", ref panel.keep);
            n.TryGetValue("film", ref panel.film);
            panel.speed = Mathf.Clamp(panel.speed, 1, 4);
            panel.pump = Mathf.Clamp(panel.pump, 0, 4);
            bool ours = Time.realtimeSinceStartup - asked < LoadTime;
            asked = -999;
            if (Bot.on && !ours) Bot.Pause("The game was loaded or you changed the scene. Press Carry on to go on from here.");
        }

        // ---------------------------------------------------------------- the buttons
        void Begin()
        {
            var b = new Bot();
            b.steps.AddRange(panel.Plan());
            panel.bot = b;
            Carry();
        }
        void Carry()
        {
            hands = false;
            Bot.Start();
            U.Log("the mission goes on, " + Bot.total + " launched so far");
        }
        void Halt(string why)
        {
            if (!Bot.on) return;
            if (Bot.Now != null && Bot.Now.stage == Stage.Pad && HighLogic.LoadedSceneIsFlight) Link.Disarm();
            Slow();
            Bot.Pause(why);
        }
        static void Slow() { if (TimeWarp.fetch != null && TimeWarp.CurrentRateIndex > 0) TimeWarp.SetRate(0, false); }

        // ---------------------------------------------------------------- twice a second
        public void Update()
        {
            if (Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + .5f;
            try { Tick(); }
            catch (Exception e)
            {
                U.Log("stopped by an error: " + e);
                Halt("The bot ran into an error and stopped. The ship is yours; KSP.log says what happened.");
            }
        }
        void Tick()
        {
            panel.problem = Link.Ready ? "" : "The bot doesn't fit the installed autopilot. Missing: " + Link.Missing;
            if (panel.problem != "") { Halt(panel.problem); return; }
            if (open && Bot.steps.Count == 0) Lists();
            if (Bot.on) Work();
        }
        void Work()
        {
            Hook(HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null);
            NewShip();
            Seen s = Eyes.Look(Bot, Bot.used, hands);
            if (s.steady && s.room >= 0) panel.room = s.room;
            Act a = Bot.Next(s);
            if (!Bot.on) { Ended(); return; }
            if (a != Act.None)
            {
                if (a == Act.Launch || a == Act.ToCenter || a == Act.Focus) asked = Time.realtimeSinceStartup;
                Hands.Do(a, Bot, Bot.Now, Bot.used, panel.keep);
                return;
            }
            if (HighLogic.LoadedSceneIsFlight && s.steady && s.active) Speed(s);
        }
        void Ended()
        {
            Slow();
            open = true;
            U.Log(Bot.why != "" ? "paused: " + Bot.why : Bot.say);
            ScreenMessages.PostScreenMessage("Mission: " + (Bot.why != "" ? Bot.why : Bot.say), 8f);
        }
        void NewShip()
        {
            Flight f = Bot.Now;
            Vessel v = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            if (f == null || v == null || f.stage != Stage.Pad || f.ship != 0 || Time.timeSinceLevelLoad < 4) return;
            if (v.loaded && v.situation == Vessel.Situations.PRELAUNCH) Bot.OnPad(v.rootPart.flightID);
        }
        void Lists()
        {
            if (Time.realtimeSinceStartup - listed < 5) return;
            listed = Time.realtimeSinceStartup;
            panel.goals.Clear();
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == null || v.mainBody != FlightGlobals.GetHomeBody() || !Ships.Clear(v) || !Ships.Socket(v)) continue;
                uint key = Ships.Key(v);
                panel.goals.Add(new Goal { name = v.GetDisplayName(), key = key, room = Ships.Room(v, key) });
            }
            Put(panel.tankers, Hands.Rockets(true));
            Put(panel.firsts, Hands.Rockets(false));
            Put(panel.lasts, Hands.Crewed());
        }
        static void Put(List<string> to, List<string> from)
        {
            to.Clear();
            to.AddRange(from);
        }

        // ---------------------------------------------------------------- the player's hands
        void Hook(Vessel v)
        {
            if (hooked == v) return;
            if (hooked != null) hooked.OnPreAutopilotUpdate -= Feel;
            hooked = v;
            hands = false;
            if (v != null) v.OnPreAutopilotUpdate += Feel;
        }
        void Feel(FlightCtrlState c)
        {
            double most = Math.Max(Math.Abs(c.pitch - c.pitchTrim), Math.Max(Math.Abs(c.yaw - c.yawTrim), Math.Abs(c.roll - c.rollTrim)));
            most = Math.Max(most, Math.Max(Math.Abs(c.X), Math.Max(Math.Abs(c.Y), Math.Abs(c.Z))));
            if (most > Touch) hands = true;
        }

        // ---------------------------------------------------------------- the time lapse
        void Speed(Seen s)
        {
            if (s.sending) { Pumping(); return; }
            Vessel v = FlightGlobals.ActiveVessel;
            if (v.packed || TimeWarp.WarpMode == TimeWarp.Modes.HIGH && TimeWarp.CurrentRateIndex > 0) return;
            bool air = v.mainBody.atmosphere && v.altitude < v.mainBody.atmosphereDepth;
            double height = Math.Min(v.altitude, v.heightFromTerrain >= 0 ? v.heightFromTerrain : v.altitude);
            int want = Lapse.Burns(Bot.Now.stage, air, v.ctrlState.mainThrottle > .01f, height, s.docking, panel.speed) - 1;
            if (TimeWarp.CurrentRateIndex == want) return;
            TimeWarp.fetch.Mode = want > 0 ? TimeWarp.Modes.LOW : TimeWarp.Modes.HIGH;
            TimeWarp.SetRate(want, false, false);
        }
        // the stock rates are 1, 5, 10, 50 and 100; the refueling plugin holds it at 100 at most
        void Pumping()
        {
            if (TimeWarp.CurrentRateIndex == panel.pump) return;
            TimeWarp.fetch.Mode = TimeWarp.Modes.HIGH;
            TimeWarp.SetRate(panel.pump, false, false);
        }
        public void LateUpdate()
        {
            if (Bot.on && panel.film && HighLogic.LoadedSceneIsFlight && Bot.Now != null) film.Roll(Bot.Now.stage);
        }

        // ---------------------------------------------------------------- the window
        public void OnGUI()
        {
            if (!open || hidden) return;
            if (box.x < 0) box.x = Screen.width - box.width - 60;
            box.height = (float)Math.Max(panel.H, 40);
            box = GUI.Window(0x5F0E7, box, id => { panel.Draw(this); GUI.DragWindow(new Rect(0, 0, box.width - 50, 30)); }, GUIContent.none, GUIStyle.none);
        }
        public void Box(double x, double y, double w, double h, double round, Ink c)
        {
            var at = new Rect((float)x, (float)y, (float)w, (float)h);
            GUI.DrawTexture(at, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, new Color(c.r, c.g, c.b, c.a), 0, (float)round);
        }
        public void Text(double x, double y, double w, double h, string s, int size, bool bold, int align, Ink c)
        {
            string key = size + "|" + bold + "|" + align + "|" + (h > 30);
            GUIStyle g;
            if (!styles.TryGetValue(key, out g))
            {
                g = new GUIStyle { fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, wordWrap = h > 30, clipping = TextClipping.Clip };
                g.alignment = h > 30 ? TextAnchor.UpperLeft : align < 0 ? TextAnchor.MiddleLeft : align > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                styles[key] = g;
            }
            g.normal.textColor = new Color(c.r, c.g, c.b, c.a);
            GUI.Label(new Rect((float)x, (float)y, (float)w, (float)h), s, g);
        }
        public bool Click(double x, double y, double w, double h)
        {
            return GUI.Button(new Rect((float)x, (float)y, (float)w, (float)h), GUIContent.none, GUIStyle.none);
        }
    }

    /// Moves KSP's camera from view to view. The right mouse button or the wheel gives the camera back for half a minute.
    class Film
    {
        const float Rest = 30;
        float free = -99;
        double shown = -1;

        public void Roll(Stage stage)
        {
            float now = Time.realtimeSinceStartup;
            if (Input.GetMouseButton(1) || Math.Abs(Input.GetAxis("Mouse ScrollWheel")) > .001f) free = now + Rest;
            FlightCamera c = FlightCamera.fetch;
            if (now < free || c == null || MapView.MapIsEnabled || CameraManager.Instance.currentCameraMode != CameraManager.CameraMode.Flight) return;
            Shot s = Lapse.View(stage, now);
            double n = Math.Floor(now / Lapse.ShotTime) * 10 + (int)stage;
            FlightCamera.CamHdg = (float)(s.turn * Math.PI / 180);
            if (n == shown) return;
            shown = n;
            FlightCamera.CamPitch = (float)(s.tilt * Math.PI / 180);
            c.SetDistance((float)s.far);
        }
    }
}
