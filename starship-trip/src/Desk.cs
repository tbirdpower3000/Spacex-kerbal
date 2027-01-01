// Puts the panel on KSP's screen: draws it, moves it when it is dragged and passes on the clicks.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace StarshipTrip
{
    class Desk : IPaper
    {
        readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();
        Vector2 at = new Vector2(-1, 0), down, grab; // at: share of the screen
        bool drag, moved;

        static float Scale
        {
            get { return Mathf.Clamp(GameSettings.UI_SCALE, .6f, 2.5f); }
        }

        public void Show(Board b)
        {
            float k = Scale, w = (float)Board.W, h = (float)b.H;
            if (at.x < 0)
                at = new Vector2(1 - (w * k + 90) / Screen.width, .45f);
            Vector2 o = new Vector2(Mathf.Clamp(at.x * Screen.width, 0, Mathf.Max(0, Screen.width - w * k)),
                Mathf.Clamp(at.y * Screen.height, 0, Mathf.Max(0, Screen.height - h * k)));
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(o.x, o.y, 0), Quaternion.identity, new Vector3(k, k, 1));
            Event e = Event.current;
            bool inside = new Rect(0, 0, w, h).Contains(e.mousePosition);
            if (e.type == EventType.MouseDown && inside)
            {
                down = e.mousePosition;
                grab = GUIUtility.GUIToScreenPoint(e.mousePosition) - o;
                drag = true;
                moved = false;
            }
            b.Draw(this);
            GUI.matrix = old;
            Drag(e, o, inside);
        }

        void Drag(Event e, Vector2 o, bool inside)
        {
            if (e.type == EventType.MouseDrag && drag)
            {
                Vector2 m = e.mousePosition - grab;
                moved |= (m - o).magnitude > 4;
                if (moved)
                    at = new Vector2(Mathf.Max(0, m.x) / Screen.width, m.y / Screen.height);
                e.Use();
            }
            else if (e.type == EventType.MouseUp && drag)
            {
                drag = false;
                e.Use();
            }
            else if (e.type == EventType.MouseDown && inside)
                e.Use();
        }

        static Color C(Ink c)
        {
            return new Color(c.r, c.g, c.b, 1);
        }

        static Rect R(double x, double y, double w, double h)
        {
            return new Rect((float)x, (float)y, (float)w, (float)h);
        }

        public void Box(double x, double y, double w, double h, double round, Ink c)
        {
            if (Event.current.type == EventType.Repaint && w > 0 && h > 0)
                GUI.DrawTexture(R(x, y, w, h), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, C(c), 0, (float)Math.Min(round, Math.Min(w, h) / 2));
        }

        public void Text(double x, double y, double w, double h, string s, int size, bool bold, int side, Ink c)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s))
                return;
            bool wrap = h > 30;
            int id = size * 100 + (bold ? 10 : 0) + side + 1 + (wrap ? 20 : 0);
            GUIStyle g;
            if (!styles.TryGetValue(id, out g))
            {
                TextAnchor place = side < 0 ? TextAnchor.MiddleLeft : side > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                GUI.skin = null;
                g = new GUIStyle(GUI.skin.label)
                {
                    fontSize = size,
                    fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    wordWrap = wrap,
                    clipping = TextClipping.Clip,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0),
                    alignment = wrap ? TextAnchor.UpperLeft : place,
                };
                styles[id] = g;
            }
            g.normal.textColor = C(c);
            g.Draw(R(x, y, w, h), s, false, false, false, false);
        }

        public bool Click(double x, double y, double w, double h)
        {
            Rect r = R(x, y, w, h);
            if (Event.current.type != EventType.MouseUp || !drag || moved || !r.Contains(Event.current.mousePosition) || !r.Contains(down))
                return false;
            GUIUtility.keyboardControl = 0;
            return true;
        }
    }
}
