// Draws the panel with KSP's own window system, and lets the person drag it.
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
        // ------------------------------------------------ drawing
        float K
        {
            get {
                return Mathf.Min(Mathf.Clamp(GameSettings.UI_SCALE, .6f, 2.5f), Screen.width / (float)(Panel.W + 20));
            }
        }
        Vector2 down;
        bool moved;
        readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();
        void OnGUI()
        {
            if (hidden || !FlightGlobals.ready || FlightGlobals.ActiveVessel == null ||
                !Shows() && other == null)
                return;
            float k = K;
            bool small = p.mini || Bare;
            double w = small && !p.story.open ? Panel.TabW : Panel.W, h = small ? Panel.TabH : Panel.H, above = p.story.Above;
            if (at.x < 0)
                at =
                    new Vector2((float)(.5 - w * k / 2 / Screen.width),
                                1 - (float)(h * k + 235 * GameSettings.UI_SCALE * GameSettings.UI_SCALE_NAVBALL) / Screen.height);
            Vector2 o = new Vector2(Mathf.Clamp(at.x * Screen.width, 0, Mathf.Max(0, Screen.width - (float)w * k)),
                                    Mathf.Clamp(at.y * Screen.height, (float)above * k, Mathf.Max((float)above * k, Screen.height - (float)h * k)));
            var was = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(o.x, o.y, 0), Quaternion.identity, new Vector3(k, k, 1));
            var e = Event.current;
            bool inside = Over(e.mousePosition, w, h, small);
            if (e.type == EventType.MouseDown && inside)
            {
                down = e.mousePosition;
                grab = GUIUtility.GUIToScreenPoint(e.mousePosition) - o;
                drag = true;
                moved = false;
            }
            p.Draw(this);
            GUI.matrix = was;
            Drag(e, o, inside);
        }
        /// There is something of ours to show: a Starship, or Super Heavy.
        bool Shows()
        {
            return pilot != null || b != null && b.vessel != null || riding;
        }
        /// Only another autopilot's line to show.
        bool Bare
        {
            get {
                return !Shows();
            }
        }
        /// The mouse is on the panel, its tab or the open list, not on the empty space beside the tab.
        bool Over(Vector2 m, double w, double h, bool small)
        {
            var s = p.story;
            return new Rect(0, 0, small ? (float)Panel.TabW : (float)w, (float)h).Contains(m) ||
                   new Rect(14, -(float)Story.TabH, (float)Story.TabW, (float)Story.TabH).Contains(m) ||
                   s.open && new Rect(0, -(float)s.Above, (float)Panel.W, (float)Story.High).Contains(m);
        }
        void Drag(Event e, Vector2 o, bool inside)
        {
            if (e.type == EventType.MouseDrag && drag)
            {
                Vector2 m = e.mousePosition - grab;
                if ((m - o).magnitude > 4)
                    moved = true;
                if (moved)
                    at = new Vector2(m.x / Screen.width, m.y / Screen.height);
                e.Use();
            }
            if (e.type == EventType.MouseUp && drag)
            {
                drag = false;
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
            if (Event.current.type != EventType.Repaint || w <= 0 || h <= 0)
                return;
            GUI.DrawTexture(new Rect((float)x, (float)y, (float)w, (float)h), Texture2D.whiteTexture, ScaleMode.StretchToFill,
                            true, 0, C(c), 0, (float)Math.Min(round, Math.Min(w, h) / 2));
        }
        public void Ring(double x, double y, double r, double t, Ink c)
        {
            if (Event.current.type != EventType.Repaint)
                return;
            GUI.DrawTexture(new Rect((float)(x - r), (float)(y - r), (float)(2 * r), (float)(2 * r)), Texture2D.whiteTexture,
                            ScaleMode.StretchToFill, true, 0, C(c), (float)t, (float)r);
        }
        public void Text(double x, double y, double w, double h, string s, int size, bool bold, int align, Ink c)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s))
                return;
            int id = size * 100 + (bold ? 10 : 0) + (align + 1) + (h > 30 ? 20 : 0);
            GUIStyle g;
            if (!styles.TryGetValue(id, out g))
            {
                GUI.skin = null;
                g = new GUIStyle(GUI.skin.label) { fontSize = size,
                                                   fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                                                   wordWrap = h > 30,
                                                   clipping = TextClipping.Clip,
                                                   padding = new RectOffset(0, 0, 0, 0),
                                                   margin = new RectOffset(0, 0, 0, 0),
                                                   alignment = h > 30      ? TextAnchor.UpperLeft
                                                               : align < 0 ? TextAnchor.MiddleLeft
                                                               : align > 0 ? TextAnchor.MiddleRight
                                                                           : TextAnchor.MiddleCenter };
                styles[id] = g;
            }
            g.normal.textColor = C(c);
            g.Draw(new Rect((float)x, (float)y, (float)w, (float)h), s, false, false, false, false);
        }
        public bool Click(double x, double y, double w, double h)
        {
            var r = new Rect((float)x, (float)y, (float)w, (float)h);
            if (Event.current.type != EventType.MouseUp || !drag || moved || !r.Contains(Event.current.mousePosition) ||
                !r.Contains(down))
                return false;
            GUIUtility.keyboardControl = 0;
            return true;
        }
    }
}
