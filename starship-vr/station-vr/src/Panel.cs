// A small panel that floats above your left hand and always faces you. You press its buttons with the tip of your right index finger.
// Panel axes: x right, y up, z away from you, metres. The front is at z = 0; your finger comes from z < 0.
using System; using System.Collections.Generic; using UnityEngine; using UnityEngine.Rendering;
namespace StationVR
{
    /// where a fingertip has to go to press something. No KSP or Unity code in here, so PressTest.cs can run it.
    public class Press
    {
        public const float Front = -.006f, Deep = .05f, Near = .05f, Pause = .35f; float was = 1; float last = -9;
        /// z now and a button under the finger -> pressed? A press is the finger going through the front from your side, not coming back out.
        public bool Touch(float z, bool over, float time)
        {
            bool through = was < Front && z >= Front && z < Deep; was = z; if (!through || !over || time - last < Pause) return false; last = time; return true;
        }
        public void Away() { was = 1; }
    }
    public class Panel
    {
        public class Row { public string text; public Action act; public bool half, second; }
        float W = .20f; const float RowH = .030f, Gap = .005f, Pad = .008f, Head = .013f, Body = .0085f; const int Px = 64;
        static Texture2D dark, blue, light; static Font font; static Shader plain;
        readonly Transform root; readonly List<GameObject> made = new List<GameObject>(); readonly List<Rect> rects = new List<Rect>(); readonly List<Renderer> faces = new List<Renderer>(); readonly List<Action> acts = new List<Action>(); readonly Press press = new Press(); Rect all; string shown; int layer = -1, hot = -1; TextMesh info; string said;
        public Transform Root { get { return root; } } public float Height { get; private set; }
        public Panel() { root = new GameObject("StationVR panel").transform; UnityEngine.Object.DontDestroyOnLoad(root.gameObject); }
        public void Destroy() { if (root != null) UnityEngine.Object.Destroy(root.gameObject); }
        static Texture2D Flat(Color c) { var t = new Texture2D(1, 1, TextureFormat.RGB24, false); t.SetPixel(0, 0, c); t.Apply(); return t; }
        static bool Ready()
        {
            if (font != null) return true; foreach (string n in new[] { "KSP/Unlit", "Unlit/Texture", "KSP/UnlitColor" }) if (plain == null) plain = Shader.Find(n); font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            dark = Flat(new Color(.05f, .07f, .10f)); blue = Flat(new Color(.10f, .28f, .46f)); light = Flat(new Color(.25f, .60f, .85f)); return font != null && plain != null;
        }
        Renderer Quad(string n, Rect r, float z, Texture2D t)
        {
            var g = new GameObject(n); g.transform.SetParent(root, false); made.Add(g); var m = new Mesh { vertices = new[] { new Vector3(r.xMin, r.yMin, z), new Vector3(r.xMin, r.yMax, z), new Vector3(r.xMax, r.yMax, z), new Vector3(r.xMax, r.yMin, z) }, uv = new Vector2[4], triangles = new[] { 0, 1, 2, 0, 2, 3 } }; m.RecalculateBounds();
            g.AddComponent<MeshFilter>().mesh = m; var q = g.AddComponent<MeshRenderer>(); var a = new Material(plain) { mainTexture = t }; if (a.HasProperty("_Color")) a.SetColor("_Color", Color.white); q.sharedMaterial = a; q.shadowCastingMode = ShadowCastingMode.Off; q.receiveShadows = false; return q;
        }
        static float Wide(string s) { font.RequestCharactersInTexture(s, Px); float w = 0; CharacterInfo c; foreach (char k in s) if (font.GetCharacterInfo(k, out c, Px)) w += c.advance; return w; }
        /// a line break wherever the next word would not fit
        static string Wrap(string s, float wide) { var o = new System.Text.StringBuilder(); float w = 0, gap = Wide(" "); foreach (string k in s.Split(' ')) { float l = Wide(k); if (w > 0 && w + gap + l > wide) { o.Append('\n'); w = 0; } else if (w > 0) { o.Append(' '); w += gap; } o.Append(k); w += l; } return o.ToString(); }
        TextMesh Text(string s, float x, float y, float high, float wide, TextAnchor anchor)
        {
            var g = new GameObject("text"); g.transform.SetParent(root, false); made.Add(g); var t = g.AddComponent<TextMesh>(); t.font = font; t.fontSize = Px; t.characterSize = 10f / Px; t.anchor = anchor; t.alignment = anchor == TextAnchor.UpperLeft ? TextAlignment.Left : TextAlignment.Center; t.color = Color.white; t.text = s;
            g.GetComponent<MeshRenderer>().sharedMaterial = font.material; float k = high, w = Wide(s) / Px * high; if (anchor != TextAnchor.UpperLeft && w > wide) k *= wide / w; g.transform.localPosition = new Vector3(x, y, -.002f); g.transform.localScale = Vector3.one * k; return t;          // with characterSize 10/fontSize one unit is one letter's height
        }
        /// title and rows make the panel; the small print under the title may change every moment, so it doesn't rebuild it
        public void Show(string title, string small, int lines, List<Row> rows, int toLayer)
        {
            if (!Ready()) return; string key = title + "|" + lines + "|"; foreach (Row r in rows) key += r.text + (r.half ? "/" : "|");
            if (key != shown || layer != toLayer)
            {
                shown = key; layer = toLayer; hot = -1; said = null; foreach (GameObject g in made) { var f = g.GetComponent<MeshFilter>(); if (f != null) { UnityEngine.Object.Destroy(f.sharedMesh); UnityEngine.Object.Destroy(g.GetComponent<Renderer>().sharedMaterial); } UnityEngine.Object.Destroy(g); } made.Clear(); rects.Clear(); faces.Clear(); acts.Clear(); info = null; W = title == "" ? .10f : .20f;
                float h = Pad, line = Body * 1.25f; if (title != "") h += Head * 1.5f; if (lines > 0) h += lines * line + Gap; for (int i = 0; i < rows.Count; i++) if (!rows[i].second) h += RowH + Gap; h += Pad - Gap; Height = h; all = new Rect(-W / 2, 0, W, h); Quad("back", all, .002f, dark);
                float y = h - Pad; if (title != "") { Text(title, 0, y, Head, W - 2 * Pad, TextAnchor.UpperCenter); y -= Head * 1.5f; } if (lines > 0) { info = Text("", -W / 2 + Pad, y, Body, W - 2 * Pad, TextAnchor.UpperLeft); y -= lines * line + Gap; }
                foreach (Row r in rows)
                {
                    float full = W - 2 * Pad, half = (full - Gap) / 2; if (r.second) y += RowH + Gap; var b = new Rect(-W / 2 + Pad + (r.second ? half + Gap : 0), y - RowH, r.half ? half : full, RowH); faces.Add(Quad("button", b, 0, blue)); rects.Add(b); acts.Add(r.act); Text(r.text, b.center.x, b.center.y, Head, b.width - .006f, TextAnchor.MiddleCenter); y -= RowH + Gap;
                }
                foreach (GameObject g in made) g.layer = layer;
            }
            if (info != null && small != said) { said = small; info.text = Wrap(small, (W - 2 * Pad) / Body * Px); }
            for (int i = 0; i < rows.Count; i++) acts[i] = rows[i].act; root.gameObject.SetActive(true);
        }
        public void Hide() { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); press.Away(); }
        /// fingertip in the world's axes; true when a button was pressed
        public bool Finger(Vector3 world)
        {
            Vector3 p = root.InverseTransformPoint(world); int at = -1; for (int i = 0; i < rects.Count; i++) if (rects[i].Contains(new Vector2(p.x, p.y))) at = i; int glow = at >= 0 && p.z > -Press.Near && p.z < Press.Deep ? at : -1;
            if (glow != hot) { if (hot >= 0 && hot < faces.Count) faces[hot].sharedMaterial.mainTexture = blue; hot = glow; if (hot >= 0) faces[hot].sharedMaterial.mainTexture = light; }
            if (!press.Touch(p.z, at >= 0, Time.unscaledTime)) return false; Action a = acts[at]; if (a != null) a(); return true;
        }
    }
}
