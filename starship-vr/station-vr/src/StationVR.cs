// The station and Starship's cabin in the headset: a panel over the left hand to dock, undock and step inside, and the Quest's sticks to walk the rooms.
// It only presses the buttons of other mods (automatic docking in StarshipRefuel, rooms in StationInside, cabin in StarshipCabin). It never moves a ship or changes an orbit itself.
// It does nothing without KerbalVR, and nothing while the headset is off.
using System; using System.Collections; using System.Collections.Generic; using UnityEngine;
namespace StationVR
{
    /// what the sticks mean, without KSP code, so PressTest.cs can run it
    public class Sticks
    {
        public const float Dead = .15f, Snap = 30; bool turned, fast; public float ahead, right, up, turn; public bool Fast { get { return fast; } }
        static float Soft(float a) { float s = Math.Abs(a); return s < Dead ? 0 : Math.Sign(a) * (s - Dead) / (1 - Dead); }
        public void Read(float mx, float my, float lx, float ly, bool sprint)
        {
            right = Soft(mx); ahead = Soft(my); if (sprint) fast = !fast; if (right == 0 && ahead == 0 && !sprint) fast = false; up = Math.Abs(ly) > Math.Abs(lx) ? Soft(ly) : 0;
            turn = 0; if (Math.Abs(lx) < .3f) turned = false; else if (!turned && Math.Abs(lx) > .7f && Math.Abs(lx) > Math.Abs(ly)) { turned = true; turn = -Math.Sign(lx) * Snap * (float)Math.PI / 180; }          // steps of 30 degrees: smooth turning makes many people sick
        }
    }
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Plugin : MonoBehaviour
    {
        const float Above = .09f, Close = 2500; Headset vr; Docking dock; Rooms rooms, wheel, cabin; Panel panel; readonly Sticks sticks = new Sticks(); readonly float[] drive = new float[8], idle = new float[8]; readonly List<Panel.Row> rows = new List<Panel.Row>();
        bool open, was, seated, docking, sure; float checkedAt = -9, sticksAt = -9, sureAt; bool near, canEnter, canWalk; PartModule port; int wrong; string title, small; int lines;
        public static void Log(string s) { Debug.Log("[StationVR] " + s); }
        void Start()
        {
            vr = new Headset(); if (vr.missing != null) { Log("not used: no " + vr.missing); vr = null; enabled = false; return; }
            dock = new Docking(); rooms = wheel = new Rooms("StationInside.Drive"); cabin = new Rooms("StarshipCabin.Drive"); panel = new Panel(); panel.Hide(); Log("ready. Automatic docking " + (dock.There ? "found" : "missing") + ", rooms " + (wheel.There ? "found" : "missing or too old") + ", Starship's cabin " + (cabin.There ? "found" : "missing"));
        }
        void OnDestroy() { if (was) { was = false; try { vr.Sticks(false, Eva); } catch (Exception) { } } if (panel != null) panel.Destroy(); }
        static bool Cockpit { get { return CameraManager.Instance != null && CameraManager.Instance.currentCameraMode == CameraManager.CameraMode.IVA; } }
        static bool Eva { get { return FlightGlobals.ActiveVessel != null && FlightGlobals.ActiveVessel.isEVA; } }
        static Camera Eye { get { return Cockpit && InternalCamera.Instance != null ? InternalCamera.Instance.GetComponentInChildren<Camera>() : FlightCamera.fetch == null ? null : FlightCamera.fetch.mainCamera; } }

        void Update() { Safely(Think); } void LateUpdate() { Safely(Place); }
        void Safely(Action a) { if (vr == null) return; try { a(); } catch (Exception e) { if (++wrong <= 3) Debug.LogException(e); if (wrong == 3) { Log("switched off after three errors"); if (panel != null) panel.Hide(); foreach (Rooms r in new[] { wheel, cabin }) if (r.There) r.Set(new float[8]); vr = null; enabled = false; } } }

        void Think()
        {
            bool on = vr.On && FlightGlobals.ready && !MapView.MapIsEnabled; if (!was) rooms = cabin.There && cabin.In() || !wheel.There ? cabin : wheel; bool inside = rooms.There && rooms.In(); if (inside != was) { was = inside; sticksAt = -9; Log(inside ? "in the rooms" : "out of the rooms"); if (!inside) { vr.Sticks(false, Eva); if (on && seated) StartCoroutine(Sit(.3f)); } }
            if (rooms.There)
            {
                if (on && inside)
                {
                    if (Time.unscaledTime - sticksAt > 1) { sticksAt = Time.unscaledTime; vr.Sticks(true, false); }          // KerbalVR sets them back whenever the view changes
                    Vector2 m = vr.Move, l = vr.Look; sticks.Read(m.x, m.y, l.x, l.y, vr.Sprint); drive[1] = sticks.ahead; drive[2] = sticks.right; drive[3] = sticks.up; drive[4] = sticks.turn; drive[5] = Head(); drive[6] = sticks.Fast ? 1 : 0; drive[7] = vr.Jump ? 1 : 0;
                }
                else for (int i = 1; i < 8; i++) drive[i] = 0;
                drive[0] = on ? 1 : 0; rooms.Set(drive); Rooms other = rooms == wheel ? cabin : wheel; if (other.There) { idle[0] = drive[0]; other.Set(idle); }
            }
            if (docking && dock.There && !dock.On()) { docking = false; if (on && seated && Docked() != null) StartCoroutine(Sit(1.5f)); }          // KSP leaves the cockpit view when two ships become one
            if (Time.unscaledTime - checkedAt > 1) { checkedAt = Time.unscaledTime; near = Station(); canEnter = wheel.There && !Eva && wheel.Offer(); canWalk = cabin.There && !Eva && cabin.Offer(); port = Docked(); }
            if (sure && Time.unscaledTime - sureAt > 5) sure = false; if (on) Write(inside);
        }
        /// how far the head is turned from straight ahead, radians, + is left
        static float Head() { Camera c = FlightCamera.fetch.mainCamera; Vector3 f = Quaternion.Inverse(FlightCamera.fetch.transform.rotation) * c.transform.forward; return f.x * f.x + f.z * f.z < .05f ? 0 : -Mathf.Atan2(f.x, f.z); }
        static bool Station() { Vessel a = FlightGlobals.ActiveVessel; if (a == null) return false; foreach (Vessel v in FlightGlobals.VesselsLoaded) if ((v.CoM - a.CoM).magnitude < Close) foreach (Part p in v.parts) if (p.Modules.Contains("ModuleWheelTest")) return true; return false; }

        void Row(string text, Action act, bool half = false, bool second = false) { rows.Add(new Panel.Row { text = text, act = act, half = half, second = second }); }
        void Write(bool inside)
        {
            rows.Clear(); title = ""; small = ""; lines = 0; string offer = dock.There && !inside ? dock.Offer() : null; bool flying = dock.There && dock.On();
            if (inside) { title = rooms.Title(); small = rooms.Detail(); lines = 2; if (!open) { Row("Rooms", () => open = true); return; } if (rooms == cabin) Row("Other deck", () => rooms.Next(1)); else { Row("< Room", () => rooms.Next(-1), true); Row("Room >", () => rooms.Next(1), true, true); } Row(rooms == cabin ? seated ? "Back to your seat" : "Leave the cabin" : "Leave the station", () => { rooms.Leave(); open = false; }); Row("Close", () => open = false); return; }
            if (flying) { title = dock.Title(); small = dock.Detail(); lines = 4; Row("Stop docking", () => dock.Stop()); return; }
            if (rooms.There && rooms.Going()) { title = "Stepping inside"; Row("Wait ...", null); return; }
            if (!open) { Row(near ? "Station" : "Cabin", () => open = true); return; }
            title = near ? "Wheel station" : "Starship"; if (offer != null) Row(offer.Replace("Dock with ", "Dock: "), Dock); else if (port == null && dock.There && near) { small = "No free port that fits, or not in a clear orbit."; lines = 2; }
            if (canWalk) Row("Walk around the cabin", () => { seated = Cockpit; open = false; cabin.Go(); }); if (canEnter) Row("Go inside", Enter); if (port != null) Row(sure ? "Press again to undock" : "Undock", Undock); if (!Cockpit && Crewed(FlightGlobals.ActiveVessel) && !Eva) Row("Sit in the cockpit", () => StartCoroutine(Sit(0))); Row("Close", () => open = false);
        }
        void Dock() { seated = Cockpit; docking = true; dock.Begin(); Log("dock pressed, in the cockpit: " + seated); }
        void Enter() { seated = Cockpit; open = false; rooms = wheel; rooms.Go(); Log("go inside pressed"); }
        static bool Crewed(Vessel v) { return v != null && v.GetCrewCount() > 0; }
        /// back into the cockpit view
        IEnumerator Sit(float wait) { if (wait > 0) yield return new WaitForSecondsRealtime(wait); if (Cockpit || !Crewed(FlightGlobals.ActiveVessel) || CameraManager.Instance == null || rooms.There && rooms.Going()) yield break; bool ok = CameraManager.Instance.SetCameraIVA(); Log("back to the cockpit: " + ok); }
        /// our own docked port, when this ship is docked to something
        static PartModule Docked()
        {
            Vessel v = FlightGlobals.ActiveVessel; if (v == null || !v.loaded) return null; foreach (Part p in v.parts) foreach (PartModule m in p.Modules) { var n = m as ModuleDockingNode; if (n != null && n.Events["Undock"] != null && n.Events["Undock"].active && n.state.StartsWith("Docked", StringComparison.Ordinal)) return n; } return null;
        }
        void Undock()
        {
            if (!sure) { sure = true; sureAt = Time.unscaledTime; return; } sure = false; var n = port as ModuleDockingNode; port = null; if (n == null) return; seated = true; Log("undock pressed"); n.Undock(); StartCoroutine(After());
        }
        /// KSP may keep you with the empty half; go to the one with people aboard
        IEnumerator After()
        {
            yield return new WaitForSecondsRealtime(1); Vessel a = FlightGlobals.ActiveVessel; if (a != null && !Crewed(a)) foreach (Vessel v in FlightGlobals.VesselsLoaded) if (v != a && !v.isEVA && Crewed(v) && (v.CoM - a.CoM).magnitude < 120) { FlightGlobals.SetActiveVessel(v); break; }
            yield return new WaitForSecondsRealtime(1); yield return Sit(0);
        }

        void Place()
        {
            bool on = vr.On && !MapView.MapIsEnabled && (near || was || canWalk || dock.There && dock.On()); Transform hand; Vector3 finger; Camera eye = on ? Eye : null; if (eye == null || rows.Count == 0 || !vr.Hands(out hand, out finger)) { panel.Hide(); return; }
            panel.Show(title, small, lines, rows, Cockpit ? 20 : 0); Transform t = panel.Root; if (t.parent != hand) t.SetParent(hand, false); Vector3 up = hand.parent != null ? hand.parent.up : eye.transform.up;
            t.position = hand.position + up * Above; Vector3 to = t.position - eye.transform.position; if (to.sqrMagnitude < 1e-4f) return; t.rotation = Quaternion.LookRotation(to, up); if (panel.Finger(finger) && !vr.NoBuzz) vr.Buzz();
        }
    }
}
