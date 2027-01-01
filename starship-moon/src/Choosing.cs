// Automatic Moon landing in KSP: the player moves the landing spot on the way down, as Apollo's crews did.
// Redirect.cs decides whether the ship can get there; this file reads the keys and the mouse and draws the markers.
// A move is only taken when the landing flown ahead to the new spot works. Until then the ship keeps flying to the old one.
using System;
using System.Diagnostics;
using UnityEngine;

namespace StarshipMoon
{
    public partial class Pilot
    {
        const float Quiet = .25f; // s without a key before a new spot is worked out
        const float Shown = 7; // s a refused spot and the last words stay
        const float Again = .12f, First = .35f; // s between steps while a key is held, and before the second one
        const double Room = 60; // m to keep from anything that stands there
        const float Ring = 15; // m, a little more than the legs reach
        static readonly Color Green = new Color(.35f, 1, .45f), Yellow = new Color(1, .85f, .2f), Red = new Color(1, .35f, .3f);

        Redirect ask; // being worked out
        Rest rest; // the landing as it is, flown ahead for the time that is left to move the spot
        double wantLat, wantLon, wantHigh; // the spot asked for
        bool wanting, refused, picking;
        string said = "";
        float keyAt, saidAt, stepAt;
        double closes = -1; // s, game time when it is too late to move the spot
        Material ink;

        void Forget()
        {
            ask = null;
            rest = null;
            wanting = refused = picking = false;
            said = "";
            closes = -1;
        }

        bool Movable
        {
            get { return on && climb == null && Redirect.Open(guide.stage); }
        }

        void Choose()
        {
            if (!Movable)
            {
                if (ask != null || wanting)
                    Forget();
                return;
            }
            if (!MapView.MapIsEnabled && InputLockManager.IsUnlocked(ControlTypes.KEYBOARDINPUT))
            {
                Press();
                Click();
            }
            if (Time.time - saidAt > Shown && ask == null)
            {
                said = "";
                wanting &= !refused;
            }
            if (wanting && !refused && ask == null && Time.time - keyAt > Quiet)
                Ask();
            Ahead();
        }

        // ---- the keys and the mouse
        /// m that one press moves the spot.
        double Stride()
        {
            double h = guide.high;
            return h > 20000 ? 1000 : h > 5000 ? 200 : h > 1000 ? 50 : 20;
        }

        void Press()
        {
            int away = (Input.GetKey(KeyCode.I) ? 1 : 0) - (Input.GetKey(KeyCode.K) ? 1 : 0);
            int right = (Input.GetKey(KeyCode.L) ? 1 : 0) - (Input.GetKey(KeyCode.J) ? 1 : 0);
            if (away == 0 && right == 0)
            {
                stepAt = 0;
                return;
            }
            keyAt = Time.time;
            if (Time.time < stepAt)
                return;
            stepAt = Time.time + (stepAt > 0 ? Again : First);
            CelestialBody b = rig.v.mainBody;
            Axes(b);
            V3 from = wanting ? V(b.GetSurfaceNVector(wantLat, wantLon)) : V(b.GetSurfaceNVector(lat, lon));
            // as seen on the screen: I moves it away from you, L to the right
            Transform eye = FlightCamera.fetch.mainCamera.transform;
            V3 ahead = (V((Vector3d)eye.forward) + V((Vector3d)eye.up)).Off(from).Unit, side = V3.Cross(from, ahead);
            Want(from + (ahead * away + side * right).Unit * (Stride() / b.Radius));
        }

        void Click()
        {
            Vector2 mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (!picking || !Input.GetMouseButtonDown(0) || box.Contains(mouse))
                return;
            picking = false;
            CelestialBody b = rig.v.mainBody;
            Ray ray = FlightCamera.fetch.mainCamera.ScreenPointToRay(Input.mousePosition);
            V3 spot;
            if (Sight.Hit(Mapped(b), V((Vector3d)ray.origin - b.position), V((Vector3d)ray.direction).Unit, out spot))
                Want(spot);
            else
                Say("There is no ground where you clicked.");
        }

        /// The marker goes there at once; the ship only when the way has been worked out.
        void Want(V3 spot)
        {
            spot = spot.Unit;
            wantLat = Latitude(spot);
            wantLon = Longitude(spot);
            wantHigh = rig.v.mainBody.TerrainAltitude(wantLat, wantLon, true);
            wanting = true;
            refused = false;
            ask = null;
        }

        void Say(string text)
        {
            said = text;
            saidAt = Time.time;
            Note(text.TrimEnd('.') + ".");
        }

        // ---- can it get there?
        void Ask()
        {
            if (rig.v.packed)
            {
                Refuse("Stop time warp first");
                return;
            }
            CelestialBody b = rig.v.mainBody;
            Moon m = Mapped(b);
            V3 to = V(b.GetSurfaceNVector(wantLat, wantLon));
            if (Taken(b, to))
            {
                Refuse("Something stands there already");
                return;
            }
            Say("Working out the way there");
            rest = null;
            ask = new Redirect(m, Read(), guide, V(b.GetSurfaceNVector(lat, lon)), plan.siteHeight, to);
        }

        bool Taken(CelestialBody b, V3 to)
        {
            foreach (Vessel v in FlightGlobals.Vessels)
                if (v != rig.v && v.mainBody == b && v.LandedOrSplashed && to.Angle(V(b.GetSurfaceNVector(v.latitude, v.longitude))) * b.Radius < Room)
                    return true;
            return false;
        }

        void Ahead()
        {
            Stopwatch clock = Stopwatch.StartNew();
            if (ask != null)
            {
                while (ask.answer == Answer.Working && clock.ElapsedMilliseconds < Slice)
                    ask.Work();
                if (ask.answer != Answer.Working)
                    Settle(ask);
                return;
            }
            if (rest == null && closes < 0 && guide.stage >= Stage.Coast && !rig.v.packed)
            {
                Moon m = Mapped(rig.v.mainBody);
                rest = new Rest(m, Read(), guide, V(rig.v.mainBody.GetSurfaceNVector(lat, lon)), plan.siteHeight, false);
            }
            if (rest == null)
                return;
            while (!rest.done && clock.ElapsedMilliseconds < Slice)
                rest.Work();
            if (!rest.done)
                return;
            closes = rest.began + rest.closes;
            rest = null;
        }

        void Settle(Redirect q)
        {
            ask = null;
            if (q.answer != Answer.Yes)
            {
                Refuse(Why(q));
                return;
            }
            double far = q.site.Angle(q.was) * rig.v.mainBody.Radius;
            lat = wantLat;
            lon = wantLon;
            plan.siteHeight = q.height;
            plan.slope = q.slope;
            guide.moved = true;
            closes = q.now.began + q.now.closes;
            wanting = false;
            string cost = Math.Abs(q.Extra) < .5 ? "no extra fuel" : Math.Abs(q.Extra).ToString("F1") + " t of fuel " + (q.Extra > 0 ? "more" : "less");
            string back = q.old.lands && Returns(q.old.fuel) && !Returns(q.now.fuel) ? " Not enough is left then to climb back to orbit." : "";
            Say("Moved " + Far(far) + ": " + cost + "." + back);
            string text = "spot moved {0:F0} m in {1}, {2:F0} m up: now {3:F4}, {4:F4}, {5:F0} m high, slope {6:F1} deg, {7:F1} t more, {8:F0} t to the ground";
            Log(string.Format(text, far, guide.stage, guide.high, lat, lon, q.height, q.slope * 57.3, q.Extra, q.now.fuel));
        }

        static string Why(Redirect q)
        {
            switch (q.answer)
            {
                case Answer.Steep:
                    return "Too steep there, " + (q.slope * 57.3).ToString("F0") + " degrees";
                case Answer.Dry:
                    return "Not enough fuel to get there";
                case Answer.Late:
                    return "Too late to move the spot";
                default:
                    return "Out of reach";
            }
        }

        void Refuse(string why)
        {
            refused = true;
            Say(why + ". The ship still lands at the green ring.");
            Log("spot not moved: " + why);
        }

        // ---- the panel
        void Spot()
        {
            if (!on || climb != null)
                return;
            if (!Movable)
            {
                GUILayout.Label("Too late to move the landing spot.");
                return;
            }
            double left = closes - Planetarium.GetUniversalTime();
            string time = closes > 0 && left > 0 ? " for about " + Long(left) + " more" : "";
            GUILayout.Label("<b>Landing spot</b>: slope " + (plan.slope * 57.3).ToString("F0") + " degrees. You can move it" + time
                + ". Keys I, J, K, L: " + Stride().ToString("F0") + " m a press.");
            picking = GUILayout.Toggle(picking, picking ? " Now click on the ground" : " Pick it with the mouse");
            if (said.Length > 0)
                GUILayout.Label("<color=" + (refused ? "#ff5a4d" : ask != null ? "#ffd933" : "#59ff73") + ">" + said + "</color>");
        }

        // ---- the markers: a ring on the ground with a post, drawn over the picture
        void Marks()
        {
            bool none = plan == null || climb != null || planner != null || rig.v != FlightGlobals.ActiveVessel;
            if (none || MapView.MapIsEnabled || Event.current.type != EventType.Repaint)
                return;
            if (ink == null)
                ink = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
            CelestialBody b = rig.v.mainBody;
            if (!on)
                Mark(b.GetSurfaceNVector(lat, lon), plan.siteHeight, Green, "Landing spot");
            else
                Mark(b.GetSurfaceNVector(lat, lon), plan.siteHeight, Green, guide.stage < Stage.Final ? Far(guide.off) : "");
            if (on && wanting)
                Mark(b.GetSurfaceNVector(wantLat, wantLon), wantHigh, refused ? Red : Yellow, refused ? "No" : "");
        }

        void Mark(Vector3d up, double high, Color colour, string words)
        {
            Camera eye = FlightCamera.fetch.mainCamera;
            Vector3d ground = rig.v.mainBody.position + up * (rig.v.mainBody.Radius + high), to = (Vector3d)eye.transform.position - ground;
            Vector3 middle = eye.WorldToScreenPoint(ground);
            // behind the horizon or behind the camera
            if (Vector3d.Dot(to, up) < 0 || middle.z < 1)
                return;
            // never smaller than can be seen
            float size = Mathf.Max(Ring, 14 * middle.z * 2 * Mathf.Tan(eye.fieldOfView * Mathf.Deg2Rad / 2) / Screen.height);
            Vector3d a = Vector3d.Cross(up, Math.Abs(up.y) < .8 ? Vector3d.up : Vector3d.right).normalized, c = Vector3d.Cross(up, a);
            ink.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix();
            GL.Begin(GL.QUADS);
            GL.Color(colour);
            Vector3 before = eye.WorldToScreenPoint(ground + a * size);
            for (int k = 1; k <= 32; k++)
            {
                double at = 2 * Math.PI * k / 32;
                Vector3 next = eye.WorldToScreenPoint(ground + (a * Math.Cos(at) + c * Math.Sin(at)) * size);
                Line(before, next, 3);
                before = next;
            }
            Vector3 top = eye.WorldToScreenPoint(ground + up * (size * 2));
            Line(middle, top, 2);
            GL.End();
            GL.PopMatrix();
            GUI.color = colour;
            GUI.Label(new Rect(top.x + 6, Screen.height - top.y - 12, 160, 24), words);
            GUI.color = Color.white;
        }

        static void Line(Vector3 a, Vector3 b, float wide)
        {
            if (a.z < 0 || b.z < 0)
                return;
            Vector2 along = new Vector2(b.x - a.x, b.y - a.y).normalized * (wide / 2);
            GL.Vertex3(a.x - along.y, a.y + along.x, 0);
            GL.Vertex3(b.x - along.y, b.y + along.x, 0);
            GL.Vertex3(b.x + along.y, b.y - along.x, 0);
            GL.Vertex3(a.x + along.y, a.y - along.x, 0);
        }
    }
}
