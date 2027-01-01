// The inside of the crewed Starship. In the seats it replaces what you see of KSP's own crew cabin (only for this part, only while you play: no file of KSP or of our other mods is changed).
// "Walk around" takes only the camera for a walk; the crew stays in the seats, and the ship and its orbit are not touched.
using System; using System.Collections.Generic; using UnityEngine; using UnityEngine.EventSystems;
namespace StarshipCabin
{
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Cabin : MonoBehaviour, IDecks
    {
        const string Made = "StarshipCabin room", Lock = "StarshipCabin"; const float Big = 1.45f; const int Window = 0x43414249, Inner = 20, People = 16;
        const ControlTypes Locked = (ControlTypes.ALL_SHIP_CONTROLS | ControlTypes.CAMERACONTROLS | ControlTypes.CAMERAMODES | ControlTypes.MAP_TOGGLE | ControlTypes.VESSEL_SWITCHING | ControlTypes.EVA_INPUT | ControlTypes.THROTTLE | ControlTypes.STAGING) & ~(ControlTypes.PAUSE | ControlTypes.TIMEWARP);
        DeckFile[] decks; Screens screens; Material[] shown; Mesh quad; StationVR.Headset vr; readonly Dictionary<InternalModel, Transform[]> fitted = new Dictionary<InternalModel, Transform[]>(); readonly Dictionary<InternalModel, float> seen = new Dictionary<InternalModel, float>();
        readonly Stroll me = new Stroll(); Part part; Transform root; Transform[] glass; bool walking, seated, hidden, flare; float look, near, fov; int wrong; double felt; Vector3 camPos; Quaternion camRot; Rect box = new Rect(20, 90, 290, 0); readonly List<Renderer> hull = new List<Renderer>(); readonly List<Part> plain = new List<Part>();

        void Start() { Drive.me = this; vr = new StationVR.Headset(); if (vr.missing != null) vr = null; GameEvents.onVesselChange.Add(Changed); GameEvents.onGameSceneLoadRequested.Add(Scene); GameEvents.onHideUI.Add(Hide); GameEvents.onShowUI.Add(Show); }
        void OnDestroy() { Leave(false); if (Drive.me == this) Drive.me = null; GameEvents.onVesselChange.Remove(Changed); GameEvents.onGameSceneLoadRequested.Remove(Scene); GameEvents.onHideUI.Remove(Hide); GameEvents.onShowUI.Remove(Show); if (decks != null) foreach (DeckFile d in decks) d.Drop(); if (screens != null) screens.Destroy(); if (shown != null) foreach (Material m in shown) Destroy(m); if (quad != null) Destroy(quad); }
        void Changed(Vessel v) { Leave(false); } void Scene(GameScenes s) { Leave(false); } void Hide() { hidden = true; } void Show() { hidden = false; }
        static CameraManager.CameraMode Mode { get { return CameraManager.Instance == null ? CameraManager.CameraMode.Flight : CameraManager.Instance.currentCameraMode; } }
        /// the cabin whose seat you are looking from, or null
        Part Seat { get { if (Mode != CameraManager.CameraMode.IVA) return null; Kerbal k = CameraManager.Instance.IVACameraActiveKerbal; return k != null && Cabins.Is(k.InPart) && k.InPart.internalModel != null && fitted.ContainsKey(k.InPart.internalModel) ? k.InPart : null; } }
        bool Ready { get { return decks != null && decks[0].Ready && decks[1].Ready; } }
        public bool Free(int deck, double x, double y) { return decks[deck].Free(x, y); }

        void Update() { Safely(Think); } void LateUpdate() { Safely(Follow); }
        void Safely(Action a) { if (wrong >= 3) return; try { a(); } catch (Exception e) { Debug.LogException(e); if (++wrong == 3) { Look.Log("switched off after three errors"); try { Leave(false); } catch (Exception f) { Debug.LogException(f); } } } }
        void Think()
        {
            if (!FlightGlobals.ready) return; if (decks != null) foreach (DeckFile d in decks) if (d.Work()) break; if (Time.realtimeSinceStartup > look) { look = Time.realtimeSinceStartup + .5f; Find(); } if (!Ready) return;
            Part sitting = walking ? null : Seat; Part here = walking ? part : sitting; if (here == null) return; if (screens.cabin != here) screens.cabin = here; screens.walk = walking ? (Action)(() => Leave(true)) : () => Walk(here); screens.walkWords = walking ? "Back to your seat" : "Walk around the cabin"; screens.Tick();
            Transform[] g = walking ? glass : fitted[here.internalModel]; Touch(g); if (walking) Step();
        }

        // ---- the seats
        void Find()
        {
            bool any = false; foreach (Vessel v in FlightGlobals.VesselsLoaded) foreach (Part p in v.parts)
                {
                    if (!Cabins.Is(p)) continue; if (p.protoModuleCrew.Count > 0) { any = true; Button(p); } InternalModel m = p.internalModel; if (m == null || fitted.ContainsKey(m)) continue; float t; if (!seen.TryGetValue(m, out t)) { seen[m] = Time.realtimeSinceStartup; continue; } if (Ready && Time.realtimeSinceStartup - t > 1) Fit(p, m);          // a moment for the crew to sit down
                }
            if (any && decks == null && Look.Able) { decks = new[] { new DeckFile("deck1"), new DeckFile("deck2") }; screens = new Screens(); quad = Plan.Quad(); shown = new Material[3]; for (int i = 0; i < 3; i++) shown[i] = Look.Solid(screens.boards[i].picture); Look.Log("loading the cabin"); }
            foreach (InternalModel m in new List<InternalModel>(seen.Keys)) if (m == null) { seen.Remove(m); fitted.Remove(m); }
        }
        static bool Crew(Component c) { for (Transform t = c.transform; t != null; t = t.parent) if (t.GetComponent<Kerbal>() != null) return true; return false; }          // GetComponentInParent misses what is switched off, such as a spare helmet
        void Fit(Part p, InternalModel m)
        {
            fitted[m] = null; bool on = false; foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true)) if (!Crew(r)) { on |= r.enabled; Destroy(r); } foreach (Collider c in m.GetComponentsInChildren<Collider>(true)) if (!Crew(c)) Destroy(c); foreach (Light l in m.GetComponentsInChildren<Light>(true)) if (!Crew(l)) Destroy(l);          // KSP's crew cabin goes, its seats and its crew stay
            Quaternion turn = Quaternion.Inverse(Quaternion.Euler(90, 180, 0)); var g = new GameObject(Made) { layer = Inner }.transform; g.SetParent(m.transform, false); g.localRotation = turn; g.localPosition = Vector3.zero; foreach (DeckFile d in decks) d.Put(g, Inner, on); fitted[m] = Plan.Glass(g, screens.boards, shown, quad, Inner, on);          // KSP turns every inside by (90, 180, 0) against its part
            for (int i = 0; i < 2; i++) { var l = new GameObject("lamp").AddComponent<Light>(); l.transform.SetParent(g, false); l.transform.localPosition = Plan.U(-.6, 0, i * Plan.Deck + 1.95); l.type = LightType.Point; l.range = 7; l.intensity = 1.1f; l.color = new Color(1, .97f, .92f); l.shadows = LightShadows.None; l.cullingMask = 1 << People | 1 << Inner; }
            float off = 0; for (int i = 0; i < m.seats.Count && i < Plan.Seats.Length; i++)
            {
                InternalSeat s = m.seats[i]; Transform t = s.seatTransform; if (t == null) continue; if (s.portraitCamera != null) s.portraitCamera.transform.SetParent(t, true); t.SetParent(g, false); t.localScale = Vector3.one * Big; t.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.up); t.localPosition = Plan.Eye(i) - new Vector3(0, .75f, 0);
                if (s.portraitCamera != null) { s.portraitCameraInitialPosition = s.portraitCamera.transform.localPosition; s.portraitCameraInitialRotation = s.portraitCamera.transform.localRotation; } Kerbal k = s.kerbalRef; if (k == null || k.eyeTransform == null) continue;
                off = Mathf.Max(off, Vector3.Angle(k.eyeTransform.forward, g.TransformDirection(Vector3.left))); t.position += g.TransformPoint(Plan.Eye(i)) - k.eyeTransform.position;          // people are bigger than Kerbals: their eyes go where a person's would be
            }
            Look.Log("cabin fitted in " + p.vessel.vesselName + ", " + m.seats.Count + " seats, " + p.protoModuleCrew.Count + " aboard, eyes up to " + off.ToString("F0") + " degrees off straight ahead, shown " + on);
        }
        void Button(Part p)
        {
            PartModule m = p.Modules.Contains("ModuleCommand") ? p.Modules["ModuleCommand"] : null; if (m == null) return; BaseEvent e = m.Events["StarshipCabinWalk"]; if (e == null) { Part it = p; e = new BaseEvent(m.Events, "StarshipCabinWalk", () => Walk(it), new KSPEvent { guiName = "Walk around the cabin", guiActive = true, guiActiveUncommand = true }); m.Events.Add(e); } e.guiActive = !walking && Ready;
        }

        // ---- touching the screens
        void Touch(Transform[] g)
        {
            if (g == null) return; bool headset = vr != null && vr.On; if (headset) { Transform hand; Vector3 tip; if (!vr.Hands(out hand, out tip)) return; for (int i = 0; i < 3; i++) { Vector3 q = g[i].InverseTransformPoint(tip); if (screens.boards[i].Finger(q.x / Plan.W + .5f, q.y / Plan.H + .5f, q.z) && !vr.NoBuzz) vr.Buzz(); } return; }
            if (!Input.GetMouseButtonDown(0) || EventSystem.current != null && EventSystem.current.IsPointerOverGameObject() || walking && !hidden && box.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y))) return; Camera c = walking ? FlightCamera.fetch.mainCamera : InternalCamera.Instance.GetComponentInChildren<Camera>(); if (c == null) return; Ray r = c.ScreenPointToRay(Input.mousePosition);
            for (int i = 0; i < 3; i++) { Vector3 o = g[i].InverseTransformPoint(r.origin), d = g[i].InverseTransformDirection(r.direction); if (d.z < 1e-4f || o.z > 0) continue; Vector3 q = o - d * (o.z / d.z); float u = q.x / Plan.W + .5f, v = q.y / Plan.H + .5f; if (u < 0 || u > 1 || v < 0 || v > 1) continue; screens.boards[i].Hit(u, v); return; }
        }

        // ---- walking
        internal bool Walking { get { return walking; } } internal string Title { get { return me.On == 1 ? "Flight deck" : "Crew deck"; } }
        internal string Detail { get { return me.ladder ? "On the ladder: Space up, Ctrl down" : me.Floating ? "No push, so you float" : "You feel " + (felt / 9.80665).ToString("F2") + " g"; } }
        internal bool Offer() { double f; Part p = Cabins.In(FlightGlobals.ActiveVessel); return !walking && Ready && p != null && Cabins.No(p, out f) == null; }
        internal void Go() { Part p = Seat ?? Cabins.In(FlightGlobals.ActiveVessel); if (p != null) Walk(p); }
        static void Say(string s) { ScreenMessages.PostScreenMessage(s, 4f); }
        internal void Other() { Place(1 - me.On); }
        void Place(int deck)
        {
            double wx = deck == 1 ? 1.35 : -2.9, bx = wx, by = 0, best = 99; for (double x = -3.6; x <= 3.6; x += .1) for (double y = -2; y <= 2; y += .1) { double d = Math.Abs(x - wx) + Math.Abs(y); if (d < best && decks[deck].Free(x, y)) { best = d; bx = x; by = y; } } me.x = bx; me.y = by; me.z = deck * Stroll.Deck; me.vx = me.vy = me.vz = me.pitch = 0; me.yaw = deck == 1 ? Math.PI : 0; me.floor = true; me.ladder = false;
        }
        public void Walk(Part p)
        {
            if (walking || !Ready || p == null || p.vessel != FlightGlobals.ActiveVessel) return; string no = Cabins.No(p, out felt); if (no != null) { Say(no); return; } Kerbal k = Mode == CameraManager.CameraMode.IVA ? CameraManager.Instance.IVACameraActiveKerbal : null; seated = k != null; int deck = k == null || k.InPart != p || k.protoCrewMember.seatIdx < 4 ? 1 : 0; part = p; Place(deck); me.g = felt;
            if (Mode != CameraManager.CameraMode.Flight) CameraManager.Instance.SetCameraFlight(); root = new GameObject("StarshipCabin walk").transform; foreach (DeckFile d in decks) d.Put(root, 0, true); glass = Plan.Glass(root, screens.boards, shown, quad, 0, true);
            FlightCamera c = FlightCamera.fetch; camPos = c.transform.localPosition; camRot = c.transform.localRotation; near = c.mainCamera.nearClipPlane; fov = c.FieldOfView; c.DeactivateUpdate(); if (!Drive.on) c.SetFoV(65); InputLockManager.SetControlLock(Locked, Lock); walking = true;
            hull.Clear(); foreach (Renderer r in p.GetComponentsInChildren<Renderer>()) if (r.enabled && r.GetComponentInParent<Part>() == p) { r.enabled = false; hull.Add(r); }          // the cabin's own outside would stand in the way; the rest of the ship stays visible through the windows
            flare = Sun.Instance != null && Sun.Instance.sunFlare != null && Sun.Instance.sunFlare.enabled; plain.Clear(); foreach (Part q in p.vessel.parts) if (q.highlightType == Part.HighlightType.OnMouseOver) { q.SetHighlight(false, false); plain.Add(q); q.highlightType = Part.HighlightType.Disabled; } if (UIPartActionController.Instance != null) UIPartActionController.Instance.Deactivate(); Look.Log("walking in " + p.vessel.vesselName + ", push " + felt.ToString("F2") + " m/s2");
        }
        internal void Leave(bool sit)
        {
            if (!walking) return; walking = false; InputLockManager.RemoveControlLock(Lock); FlightCamera c = FlightCamera.fetch; if (c != null) { c.mainCamera.nearClipPlane = near; c.transform.localPosition = camPos; c.transform.localRotation = camRot; if (!Drive.on) c.SetFoV(fov); c.ActivateUpdate(); } foreach (Renderer r in hull) if (r != null) r.enabled = true; hull.Clear();
            if (flare && Sun.Instance != null && Sun.Instance.sunFlare != null) Sun.Instance.sunFlare.enabled = true; foreach (Part p in plain) if (p != null) p.highlightType = Part.HighlightType.OnMouseOver; plain.Clear(); if (UIPartActionController.Instance != null) UIPartActionController.Instance.Activate(); if (root != null) Destroy(root.gameObject); root = null; glass = null; part = null; Look.Log("walk over");
            if (sit && seated && CameraManager.Instance != null && !(vr != null && vr.On)) CameraManager.Instance.SetCameraIVA();          // in the headset station-vr does that
        }
        static double Keys(KeyCode a, KeyCode b) { return (Input.GetKey(a) ? 1 : 0) - (Input.GetKey(b) ? 1 : 0); }
        void Step()
        {
            if (part == null || part.vessel == null || part.vessel != FlightGlobals.ActiveVessel || part.protoModuleCrew.Count == 0 || MapView.MapIsEnabled || Mode != CameraManager.CameraMode.Flight) { Leave(false); return; } if (FlightDriver.Pause) return; float dt = Time.unscaledDeltaTime; string no = Cabins.No(part, out felt); if (no != null) { Say(no); Leave(true); return; } me.g = felt;
            me.yaw += Keys(KeyCode.LeftArrow, KeyCode.RightArrow) * 1.6 * dt; me.pitch += Keys(KeyCode.UpArrow, KeyCode.DownArrow) * dt; if (Input.GetMouseButton(1)) { me.yaw -= Input.GetAxisRaw("Mouse X") * .045; me.pitch += Input.GetAxisRaw("Mouse Y") * .045; } me.pitch = Math.Max(-1.45, Math.Min(1.45, me.pitch));
            if (!Drive.on) { me.Step(dt, Keys(KeyCode.W, KeyCode.S), Keys(KeyCode.D, KeyCode.A), Keys(KeyCode.Space, KeyCode.LeftControl), Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift), Input.GetKeyDown(KeyCode.Space), this); return; }
            me.pitch = 0; me.yaw += Drive.turn; Drive.turn = 0; double body = me.yaw; me.yaw += Drive.head; me.Step(dt, Drive.ahead, Drive.right, Drive.up, Drive.fast, Drive.jump, this); me.yaw = body; Drive.jump = false;          // the head looks up and down by itself, and you walk the way you look
        }
        void Follow()
        {
            if (!walking || part == null) return; root.position = part.transform.position; root.rotation = part.transform.rotation; FlightCamera c = FlightCamera.fetch; float cp = (float)Math.Cos(me.pitch); Vector3 dir = new Vector3((float)Math.Cos(me.yaw) * cp, (float)Math.Sin(me.pitch), (float)Math.Sin(me.yaw) * cp); c.transform.position = root.TransformPoint(Plan.U(me.x, me.y, me.z + Stroll.Eye)); c.transform.rotation = root.rotation * Quaternion.LookRotation(dir, Vector3.up); c.mainCamera.nearClipPlane = .05f;
            if (Sun.Instance != null && Sun.Instance.sunFlare != null) Sun.Instance.sunFlare.enabled = false; if (ScaledCamera.Instance != null) ScaledCamera.Instance.transform.rotation = c.transform.rotation;
        }
        void OnGUI()
        {
            if (hidden || wrong >= 3 || !Ready || vr != null && vr.On) return; GUI.skin = HighLogic.Skin; if (walking) { box = GUILayout.Window(Window, box, Draw, "Starship's cabin", GUILayout.Width(290)); return; } Part p = Seat; if (p != null && GUI.Button(new Rect(20, 90, 190, 30), "Walk around the cabin")) Walk(p);
        }
        void Draw(int id)
        {
            GUILayout.Label("<b>" + Title + "</b>. " + Detail); if (GUILayout.Button(me.On == 1 ? "Go to the crew deck" : "Go to the flight deck")) Other(); GUILayout.Label("W A S D to walk, hold the right mouse button to look, Shift is faster. " + (me.Floating ? "Space up, Ctrl down." : "Hold Space at the ladder to climb, Ctrl to come down.") + " Click the three screens."); if (GUILayout.Button(seated ? "Back to your seat" : "Leave")) Leave(true); GUI.DragWindow();
        }
    }
    /// the way in for a headset plugin (starship-vr/station-vr), same as StationInside.Drive
    public static class Drive
    {
        internal static Cabin me; internal static bool on, fast, jump; internal static double ahead, right, up, turn, head;
        public static bool In { get { return me != null && me.Walking; } } public static bool Going { get { return In; } } public static string Title { get { return me == null ? "" : me.Title; } } public static string Detail { get { return me == null ? "" : me.Detail.Replace(": Space up, Ctrl down", ": right stick up and down"); } }
        public static bool Offer() { return me != null && me.Offer(); } public static void Go() { if (me != null) me.Go(); } public static void Leave() { if (me != null) me.Leave(true); } public static void Next(int decks) { if (me != null && me.Walking) me.Other(); }
        public static void Set(float[] a) { on = a[0] > 0; ahead = a[1]; right = a[2]; up = a[3]; turn += a[4]; head = a[5]; fast = a[6] > 0; jump |= a[7] > 0; if (!on) { turn = head = 0; jump = false; } }
    }
}
namespace StationVR { static class Plugin { public static void Log(string s) { StarshipCabin.Look.Log(s); } } }          // ../../station-vr/src/Names.cs is built in and writes its log lines here
