// The flight deck's three touchscreens with the real flight on them. Each is drawn into its own picture ten times a second by a small camera of ours; the same picture shows in the seat view and when walking.
// Screen axes: 1600 wide, 1000 high, x right, y down, as in ../src/displays.py.
using System; using System.Collections.Generic; using System.Globalization; using UnityEngine; using UnityEngine.Rendering;
namespace StarshipCabin
{
    /// where a fingertip has to go to press something (same rule as the hand panel in station-vr)
    public class Press
    {
        float was = 1, last = -9;
        public bool Touch(float z, bool over, float time) { bool through = was < -.006f && z >= -.006f && z < .05f; was = z; if (!through || !over || time - last < .35f) return false; last = time; return true; }
        public void Away() { was = 1; }
    }
    public static class Hue
    {
        public static readonly Color Back = C(7, 10, 15), White = C(234, 239, 243), Dim = C(128, 143, 158), Line = C(34, 46, 58), Blue = C(92, 190, 240), Green = C(96, 214, 140), Orange = C(245, 140, 60), Red = C(220, 70, 60), Key = C(22, 32, 42), Lit = C(26, 70, 100), Sky = C(40, 104, 158), Ground = C(112, 78, 46), Water = C(18, 56, 92);
        static Color C(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }
    }
    /// one screen: a few shapes and words, a camera, a picture
    public class Board
    {
        public const int W = 1600, H = 1000, PxW = 1024, PxH = 640; const float K = .001f; static Font font; static Shader plain; static readonly Dictionary<Color, Material> inks = new Dictionary<Color, Material>();
        public readonly RenderTexture picture; readonly Transform root; readonly Camera eye; Transform page; float depth; readonly List<Rect> keys = new List<Rect>(); readonly List<Action> acts = new List<Action>(); readonly List<MeshRenderer> faces = new List<MeshRenderer>(); readonly List<Mesh> mine = new List<Mesh>(); readonly Press press = new Press(); readonly Press press2 = new Press();
        public Board(string name, int place)
        {
            if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Arial" }, 64); if (plain == null) plain = Look.Plain;
            root = new GameObject("StarshipCabin " + name).transform; UnityEngine.Object.DontDestroyOnLoad(root.gameObject); root.position = new Vector3(0, -20000 - 50 * place, 0); picture = new RenderTexture(PxW, PxH, 16, RenderTextureFormat.ARGB32) { name = name, useMipMap = true, autoGenerateMips = true, antiAliasing = 4, filterMode = FilterMode.Trilinear, anisoLevel = 8 }; picture.Create();
            var c = new GameObject("eye"); c.transform.SetParent(root, false); c.transform.localPosition = new Vector3(0, 0, -2); eye = c.AddComponent<Camera>(); eye.enabled = false; eye.orthographic = true; eye.orthographicSize = H * K / 2; eye.aspect = (float)W / H; eye.nearClipPlane = .5f; eye.farClipPlane = 4; eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = Hue.Back; eye.cullingMask = 1 << 5; eye.targetTexture = picture; eye.stereoTargetEye = StereoTargetEyeMask.None; eye.useOcclusionCulling = false; eye.allowHDR = false; root.gameObject.SetActive(false); Clear();
        }
        public void Destroy() { Wipe(); picture.Release(); UnityEngine.Object.Destroy(picture); if (root != null) UnityEngine.Object.Destroy(root.gameObject); }
        void Wipe() { foreach (Mesh m in mine) UnityEngine.Object.Destroy(m); mine.Clear(); if (page != null) UnityEngine.Object.Destroy(page.gameObject); page = null; }
        public void Clear() { Wipe(); keys.Clear(); acts.Clear(); faces.Clear(); page = new GameObject("page").transform; page.SetParent(root, false); depth = 0; press.Away(); press2.Away(); }
        static Material Ink(Color c) { Material m; if (inks.TryGetValue(c, out m) && m != null) return m; var t = new Texture2D(1, 1, TextureFormat.RGB24, false); t.SetPixel(0, 0, c); t.Apply(); return inks[c] = Look.Solid(t); }
        static Vector3 P(float x, float y) { return new Vector3((x - W / 2f) * K, (H / 2f - y) * K, 0); }
        float Next() { return depth -= .0005f; }                                              // later things lie in front of earlier ones
        public MeshRenderer Shape(Vector3[] p, int[] t, Color c, Vector2[] uv = null)
        {
            var g = new GameObject("shape") { layer = 5 }; g.transform.SetParent(page, false); g.transform.localPosition = new Vector3(0, 0, Next()); var m = new Mesh { vertices = p, uv = uv ?? new Vector2[p.Length], triangles = t }; m.RecalculateBounds(); mine.Add(m); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Ink(c); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return r;
        }
        static readonly int[] Two = { 0, 1, 2, 0, 2, 3 }; static readonly Vector2[] Full = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        public MeshRenderer Box(float x, float y, float w, float h, Color c) { return Shape(new[] { P(x, y + h), P(x, y), P(x + w, y), P(x + w, y + h) }, Two, c, Full); }
        public MeshRenderer Disc(float x, float y, float r, Color c) { const int N = 64; var p = new Vector3[N + 1]; var t = new int[N * 3]; p[N] = P(x, y); for (int i = 0; i < N; i++) { float a = -2 * Mathf.PI * i / N; p[i] = P(x + r * Mathf.Cos(a), y + r * Mathf.Sin(a)); t[3 * i] = N; t[3 * i + 1] = (i + 1) % N; t[3 * i + 2] = i; } return Shape(p, t, c); }
        /// a line that can change every moment; n points
        public class Wire
        {
            readonly Mesh m; readonly Vector3[] v; readonly float wide; public readonly MeshRenderer r; internal Wire(Mesh m, MeshRenderer r, int n, float wide) { this.m = m; this.r = r; this.wide = wide * K / 2; v = new Vector3[2 * n]; }
            public void Set(Vector2[] q) { int n = v.Length / 2; for (int i = 0; i < n; i++) { Vector3 a = P(q[Math.Max(0, i - 1)].x, q[Math.Max(0, i - 1)].y), b = P(q[Math.Min(n - 1, i + 1)].x, q[Math.Min(n - 1, i + 1)].y), d = (b - a).normalized, s = new Vector3(-d.y, d.x, 0) * wide, c = P(q[i].x, q[i].y); v[2 * i] = c + s; v[2 * i + 1] = c - s; } m.vertices = v; m.RecalculateBounds(); }
        }
        public Wire Line(int n, float wide, Color c) { var t = new List<int>(); for (int i = 0; i + 1 < n; i++) t.AddRange(new[] { 2 * i, 2 * i + 2, 2 * i + 1, 2 * i + 1, 2 * i + 2, 2 * i + 3 }); var r = Shape(new Vector3[2 * n], t.ToArray(), c); return new Wire(r.GetComponent<MeshFilter>().sharedMesh, r, n, wide); }
        public static void Turn(Renderer r, float x, float y, float degrees) { r.transform.localRotation = Quaternion.Euler(0, 0, degrees); Vector3 c = P(x, y), q = r.transform.localRotation * c; r.transform.localPosition = new Vector3(c.x - q.x, c.y - q.y, r.transform.localPosition.z); }          // about a point of the screen
        public static void Move(Component r, float x, float y) { var p = P(x, y); r.transform.localPosition = new Vector3(p.x, p.y, r.transform.localPosition.z); }
        /// a shape drawn round (0, 0), to be put in place with Move
        public MeshRenderer Dot(float r, Color c) { var q = Disc(W / 2f, H / 2f, r, c); return q; }
        public static void Width(Renderer r, float x, float share) { float s = Mathf.Clamp01(share); Vector3 c = P(x, 0); r.transform.localScale = new Vector3(Mathf.Max(.0001f, s), 1, 1); r.transform.localPosition = new Vector3(c.x * (1 - r.transform.localScale.x), 0, r.transform.localPosition.z); }
        public TextMesh Text(float x, float y, float high, Color c, TextAnchor a = TextAnchor.UpperLeft, string s = "")
        {
            var g = new GameObject("text") { layer = 5 }; g.transform.SetParent(page, false); Vector3 p = P(x, y); p.z = Next() - .01f; g.transform.localPosition = p; var t = g.AddComponent<TextMesh>(); t.font = font; t.fontSize = 64; t.characterSize = 10f / 64 * high * K; t.anchor = a; t.alignment = a == TextAnchor.UpperRight || a == TextAnchor.MiddleRight ? TextAlignment.Right : a == TextAnchor.UpperLeft || a == TextAnchor.MiddleLeft ? TextAlignment.Left : TextAlignment.Center; t.color = c; t.richText = false; t.text = s; g.GetComponent<MeshRenderer>().sharedMaterial = font.material; return t;
        }
        public static void Say(TextMesh t, string s) { if (t.text != s) t.text = s; } public static void Paint(Renderer r, Color c) { var m = Ink(c); if (r.sharedMaterial != m) r.sharedMaterial = m; }
        public MeshRenderer Key(float x, float y, float w, float h, string s, Action a, Color c, float size = 34) { var r = Box(x, y, w, h, c); keys.Add(new Rect(x, y, w, h)); acts.Add(a); faces.Add(r); if (s != "") Text(x + w / 2, y + h / 2, size, Hue.White, TextAnchor.MiddleCenter, s); return r; }
        /// u, v from 0 to 1, from the lower left corner. True when a key was there
        public bool Hit(float u, float v) { var p = new Vector2(u * W, (1 - v) * H); for (int i = keys.Count - 1; i >= 0; i--) if (keys[i].Contains(p)) { Action a = acts[i]; if (a != null) a(); return true; } return false; }
        bool Over(float u, float v) { var p = new Vector2(u * W, (1 - v) * H); foreach (Rect r in keys) if (r.Contains(p)) return true; return false; }
        /// a fingertip at u, v and depth metres behind the glass (less than 0: in front)
        public bool Finger(float u, float v, float behind) { bool on = u >= 0 && u <= 1 && v >= 0 && v <= 1; if (!on) { press.Away(); return false; } return press.Touch(behind, Over(u, v), Time.unscaledTime) && Hit(u, v); }
        public void Draw() { root.gameObject.SetActive(true); eye.Render(); root.gameObject.SetActive(false); }
    }
    /// what the ship says about itself, read once for all screens
    public static class Say
    {
        static readonly CultureInfo C = CultureInfo.InvariantCulture; public static string N(double v, string f) { return double.IsNaN(v) || double.IsInfinity(v) ? "-" : v.ToString(f, C); }
        public static string High(double m) { double a = Math.Abs(m); return a < 9950 ? N(m, "#,0") + " m" : a < 9.95e5 ? N(m / 1000, "#,0.0") + " km" : N(m / 1000, "#,0") + " km"; }
        public static string Fast(double v) { return Math.Abs(v) < 99.95 ? N(v, "0.0") : N(v, "#,0"); }
        public static string Clock(double s) { if (double.IsNaN(s) || double.IsInfinity(s)) return "-"; bool neg = s < 0; s = Math.Abs(s); long t = (long)s; string r = t >= 86400 ? t / 3600 + " h " + (t / 60 % 60).ToString("00", C) : t >= 3600 ? t / 3600 + ":" + (t / 60 % 60).ToString("00", C) + ":" + (t % 60).ToString("00", C) : t / 60 + ":" + (t % 60).ToString("00", C); return (neg ? "-" : "") + r; }
    }
    /// the three screens together
    public class Screens
    {
        public readonly Board[] boards = new Board[3]; readonly int[] tab = { 0, 0, 0 }, shown = { -1, -1, -1 }; readonly Action[] fill = new Action[3]; readonly TextMesh[] clock = new TextMesh[3]; readonly Outside belly; readonly Pilot pilot = new Pilot(); public Part cabin; public Action walk; public string walkWords = ""; float drawn = -9; int turn; string was = "";
        static readonly string[][] Tabs = { new[] { "Orbit", "Landing", "Docking" }, new[] { "Attitude", "Belly camera" }, new[] { "Ship", "Crew" } }; static readonly string[] Names = { "Flight path", "Flight", "Starship" };
        public Screens() { for (int i = 0; i < 3; i++) boards[i] = new Board("screen " + (i + 1), i); belly = new Outside(); }
        public void Destroy() { foreach (Board b in boards) b.Destroy(); belly.Destroy(); }
        Vessel V { get { return cabin == null ? null : cabin.vessel; } }
        public void Tick()
        {
            if (V == null || Time.unscaledTime - drawn < .034f) return; drawn = Time.unscaledTime; int i = turn++ % 3;          // one screen each time, so each is new ten times a second
            string state = V.id + "|" + Cabins.Target(V) + "|" + cabin.protoModuleCrew.Count + "|" + walkWords + "|" + pilot.There; if (state != was) { was = state; for (int k = 0; k < 3; k++) shown[k] = -1; }
            if (shown[i] != tab[i]) { shown[i] = tab[i]; Lay(i); } Board.Say(clock[i], V.situation == Vessel.Situations.PRELAUNCH ? "On the pad" : "T+ " + Say.Clock(V.missionTime)); if (i == 1 && tab[1] == 1) belly.Shoot(cabin); fill[i](); boards[i].Draw();
        }
        void Lay(int i)
        {
            Board b = boards[i]; b.Clear(); b.Text(44, 26, 46, Hue.White, TextAnchor.UpperLeft, Names[i]); clock[i] = b.Text(Board.W - 44, 32, 38, Hue.Dim, TextAnchor.UpperRight); b.Box(0, 102, Board.W, 3, Hue.Line); string[] t = Tabs[i]; float w = Board.W / (float)t.Length;
            for (int k = 0; k < t.Length; k++) { int to = k; b.Key(w * k + 6, 884, w - 12, 110, t[k], () => tab[i] = to, k == tab[i] ? Hue.Lit : Hue.Key, 40); }
            fill[i] = i == 0 ? (tab[0] == 0 ? Orbit(b) : tab[0] == 1 ? Landing(b) : Docking(b)) : i == 1 ? (tab[1] == 0 ? Ball(b) : Belly(b)) : tab[2] == 0 ? Ship(b) : Crew(b);
        }
        static TextMesh Number(Board b, float x, float y, string name, Color c, float high = 84) { b.Text(x, y, 32, Hue.Dim, TextAnchor.UpperLeft, name); return b.Text(x, y + 36, high, c); }

        Action Orbit(Board b)
        {
            const float X = 560, Y = 490; const int N = 97; var planet = b.Dot(1, Hue.Water); b.Text(44, 830, 32, Hue.Dim, TextAnchor.UpperLeft, ""); var ring = b.Line(N, 6, Hue.Blue); var ship = b.Dot(15, Hue.White); var place = b.Text(44, 826, 32, Hue.Dim); var q = new Vector2[N];
            TextMesh hi = Number(b, 1120, 130, "Highest point", Hue.White, 76), lo = Number(b, 1120, 314, "Lowest point", Hue.White, 76), sp = Number(b, 1120, 498, "Orbital speed", Hue.White, 76), ne = Number(b, 1120, 682, "Time to highest point", Hue.Orange, 76);
            return () =>
            {
                var o = V.orbit; var body = V.mainBody; bool open = o.eccentricity >= 1; Board.Say(hi, open ? "Leaving" : Say.High(o.ApA)); Board.Say(lo, Say.High(o.PeA)); Board.Say(sp, Say.N(o.orbitalSpeed, "#,0") + " m/s"); Board.Say(ne, open ? "-" : Say.Clock(o.timeToAp)); Board.Say(place, "Around " + body.bodyName + (o.PeA < 0 && !V.LandedOrSplashed ? ", path meets the ground" : ""));
                double e = Math.Min(.999, o.eccentricity), a = open ? Math.Abs(o.PeR) / (1 - .9) : o.semiMajorAxis, far = open ? o.PeR * 4 : a * (1 + e), scale = 330 / Math.Max(far, body.Radius); if (open) e = .9; planet.transform.localScale = Vector3.one * (float)(body.Radius * scale); double p = a * (1 - e * e);          // the focus, the planet's middle, stays in the middle of the picture
                Vector2 m = new Vector2(X, Y); Board.Move(planet, X, Y); for (int i = 0; i < N; i++) { double t = 2 * Math.PI * i / (N - 1), r = Math.Min(p / (1 + e * Math.Cos(t)), 360 / scale); q[i] = m + new Vector2((float)(r * scale * Math.Cos(t)), -(float)(r * scale * Math.Sin(t))); } ring.Set(q);
                double n = o.TrueAnomalyAtUT(Planetarium.GetUniversalTime()); if (double.IsNaN(n)) n = 0; double d = Math.Min(o.radius * scale, 365); Board.Move(ship, X + (float)(d * Math.Cos(n)), Y - (float)(d * Math.Sin(n)));
            };
        }
        Action Landing(Board b)
        {
            TextMesh h = Number(b, 60, 140, "Height above the ground", Hue.White, 110), v = Number(b, 60, 350, "", Hue.White, 110), vw = b.Text(60, 350, 32, Hue.Dim), s = Number(b, 60, 560, "Sideways", Hue.White, 110), g = Number(b, 820, 140, "Push felt", Hue.White, 84), w = Number(b, 820, 350, "Push against weight", Hue.White, 84), t = Number(b, 820, 560, "Ground in", Hue.Orange, 84); var words = b.Text(60, 800, 36, Hue.Dim);
            return () =>
            {
                double high = Math.Max(0, V.heightFromTerrain >= 0 ? V.heightFromTerrain : V.radarAltitude), down = -V.verticalSpeed; Board.Say(h, Say.High(high)); Board.Say(vw, down < -.05 ? "Rising at" : "Falling at"); Board.Say(v, Say.Fast(Math.Abs(down)) + " m/s"); Board.Say(s, Say.Fast(V.horizontalSrfSpeed) + " m/s"); Board.Say(g, Say.N(V.geeForce, "0.00") + " g"); double push, most; Cabins.Push(V, out push, out most); double weight = V.totalMass * V.graviticAcceleration.magnitude; Board.Say(w, weight > 0 ? Say.N(push / weight, "0.00") + " of " + Say.N(most / weight, "0.0") : "-"); Board.Say(t, down > .5 && high > 1 ? Say.Clock(high / down) : "-"); Board.Say(words, V.LandedOrSplashed ? "Standing on " + V.mainBody.bodyName : pilot.Words);
            };
        }
        Action Docking(Board b)
        {
            var at = b.Text(60, 140, 50, Hue.White); TextMesh d = Number(b, 60, 250, "Distance", Hue.White, 110), c = Number(b, 60, 470, "Closing at", Hue.White, 110), s = Number(b, 60, 680, "Sliding past at", Hue.White, 84); const float X = 1180, Y = 500; b.Disc(X, Y, 270, Hue.Line); b.Disc(X, Y, 264, Hue.Back); b.Disc(X, Y, 92, Hue.Line); b.Disc(X, Y, 88, Hue.Back); b.Box(X - 270, Y - 1, 540, 3, Hue.Line); b.Box(X - 1, Y - 270, 3, 540, Hue.Line); var dot = b.Dot(22, Hue.Green); var w = b.Text(X, 800, 32, Hue.Dim, TextAnchor.UpperCenter);
            return () =>
            {
                ITargetable t = V.targetObject; if (t == null || t.GetTransform() == null) { Board.Say(at, "No target chosen"); foreach (TextMesh k in new[] { d, c, s }) Board.Say(k, "-"); dot.enabled = false; Board.Say(w, "Choose a ship or port as target in KSP"); return; }
                Vector3d far = (Vector3d)(t.GetTransform().position - V.ReferenceTransform.position), move = V.obt_velocity - (Vector3d)t.GetObtVelocity(); double l = far.magnitude, close = l > .01 ? Vector3d.Dot(move, far / l) : 0; Board.Say(at, t.GetName()); Board.Say(d, l < 1000 ? Say.N(l, "0.0") + " m" : Say.High(l)); Board.Say(c, Say.N(close, "0.00") + " m/s"); Board.Say(s, Say.N(l > .01 ? (move - far / l * close).magnitude : 0, "0.00") + " m/s");
                Vector3 q = V.ReferenceTransform.InverseTransformDirection((Vector3)(far / Math.Max(l, .01))); dot.enabled = true; float x = q.x, y = -q.z, m = Mathf.Sqrt(x * x + y * y), deg = Mathf.Atan2(m, q.y) * Mathf.Rad2Deg, k2 = m < 1e-5f ? 0 : Mathf.Min(deg / 30, 1) * 248 / m; Board.Move(dot, X + x * k2, Y - y * k2); Board.Paint(dot, deg < 3 ? Hue.Green : Hue.Orange); Board.Say(w, Say.N(deg, "0") + " degrees off the nose. Edge: 30");
            };
        }
        Action Ball(Board b)
        {
            const float X = 800, Y = 440, R = 300; const int N = 40; b.Disc(X, Y, R + 9, Hue.Line); b.Disc(X, Y, R, Hue.Sky); var tri = new List<int>(); for (int i = 1; i + 1 < N; i++) tri.AddRange(new[] { 0, i, i + 1 }); var land = b.Shape(new Vector3[N], tri.ToArray(), Hue.Ground); var mesh = land.GetComponent<MeshFilter>().sharedMesh; var v = new Vector3[N]; var bars = new List<MeshRenderer>(); for (int k = -5; k <= 5; k++) { float w = k == 0 ? 2 * R : k % 2 == 0 ? 190 : 100; bars.Add(b.Box(X - w / 2, Y - (k == 0 ? 3 : 2), w, k == 0 ? 6 : 4, Hue.White)); }
            b.Box(X - 150, Y - 5, 100, 10, Hue.Orange); b.Box(X + 50, Y - 5, 100, 10, Hue.Orange); b.Disc(X, Y, 9, Hue.Orange);
            TextMesh sp = Number(b, 50, 140, "Speed", Hue.White), hi = Number(b, 50, 340, "Height", Hue.White), g = Number(b, 50, 540, "Push felt", Hue.White), pi = Number(b, 1210, 140, "Nose up", Hue.White), he = Number(b, 1210, 340, "Heading", Hue.White); b.Text(1210, 540, 32, Hue.Dim, TextAnchor.UpperLeft, "Flown by"); var who = b.Text(1210, 576, 64, Hue.White); if (pilot.There) b.Key(1210, 670, 340, 96, "Switch", pilot.Flip, Hue.Key, 38); var words = b.Text(X, 800, 34, Hue.Dim, TextAnchor.UpperCenter);
            return () =>
            {
                Transform t = V.ReferenceTransform; Vector3 up = ((Vector3)(V.CoMD - V.mainBody.position)).normalized, nose = t.up; float pitch = 90 - Vector3.Angle(up, nose); Vector3 q = t.InverseTransformDirection(up); float ux = q.x, uy = -q.z, l = Mathf.Sqrt(ux * ux + uy * uy); if (l < .02f) { ux = 0; uy = 1; } else { ux /= l; uy /= l; }          // where up is, seen along the nose with the windows' side on top
                float per = R / 75f, d = Mathf.Clamp(-pitch * per, -R, R), roll = -Mathf.Atan2(ux, uy) * Mathf.Rad2Deg; float half = Mathf.Acos(Mathf.Clamp(d / R, -1, 1)); for (int i = 0; i < N; i++) { float a = -Mathf.PI / 2 + (Mathf.PI - half) * (1 - 2f * i / (N - 1)); v[i] = new Vector3((X - Board.W / 2f + R * Mathf.Cos(a)) * .001f, (Board.H / 2f - Y + R * Mathf.Sin(a)) * .001f, 0); } mesh.vertices = v; mesh.RecalculateBounds(); Board.Turn(land, X, Y, roll); land.enabled = half < Mathf.PI - .01f;
                for (int k = -5; k <= 5; k++) { float h = d + 15 * k * per; MeshRenderer r = bars[k + 5]; bool on = Mathf.Abs(h) < (k == 0 ? R - 2 : R * .86f); r.enabled = on; if (!on) continue; float w = k == 0 ? Mathf.Sqrt(R * R - h * h) / R : 1; Quaternion z = Quaternion.Euler(0, 0, roll); r.transform.localRotation = z; r.transform.localScale = new Vector3(w, 1, 1); Vector3 c = new Vector3((X - Board.W / 2f) * .001f, (Board.H / 2f - Y) * .001f, 0), p = c + z * (new Vector3(0, h * .001f, 0) - new Vector3(c.x * w, c.y, 0)); r.transform.localPosition = new Vector3(p.x, p.y, r.transform.localPosition.z); }
                string kind; double speed = Cabins.Speed(V, out kind); Board.Say(sp, Say.Fast(speed) + " m/s"); Board.Say(hi, Say.High(V.altitude)); Board.Say(g, Say.N(V.geeForce, "0.00") + " g"); Board.Say(pi, Say.N(pitch, "0") + "°"); Vector3 north = Vector3.ProjectOnPlane(V.mainBody.transform.up, up), flat = Vector3.ProjectOnPlane(nose, up); float head = Vector3.SignedAngle(north, flat, up); Board.Say(he, flat.sqrMagnitude < .003f ? "-" : Say.N((head + 360) % 360, "000") + "°");
                Board.Say(who, pilot.There ? (pilot.On ? "AUTOPILOT" : "HAND") : "HAND"); who.color = pilot.On ? Hue.Green : Hue.White; Board.Say(words, pilot.Words != "" ? pilot.Words : "Speed against " + kind);
            };
        }
        Action Belly(Board b) { var r = b.Box(0, 106, Board.W, 772, Hue.Back); belly.Put(r); b.Text(40, 130, 36, Hue.White, TextAnchor.UpperLeft, "Camera under the heat shield side"); var h = b.Text(Board.W - 40, 130, 36, Hue.White, TextAnchor.UpperRight); return () => Board.Say(h, Say.High(Math.Max(0, V.radarAltitude)) + " high, " + Say.Fast(Math.Abs(V.verticalSpeed)) + (V.verticalSpeed > .05 ? " m/s up" : " m/s down")); }
        Action Ship(Board b)
        {
            var got = Cabins.Stores(V); var bars = new List<Action>(); int n = Math.Min(4, got.Count); for (int i = 0; i < n; i++) { string name = got[i].name; float y = 135 + 84 * i; b.Text(50, y, 40, Hue.White, TextAnchor.UpperLeft, got[i].words); b.Box(470, y + 8, 780, 36, Hue.Key); var bar = b.Box(470, y + 8, 780, 36, got[i].name == "ElectricCharge" ? Hue.Green : Hue.Blue); var t = b.Text(1550, y, 40, Hue.White, TextAnchor.UpperRight); bars.Add(() => { double a, m; Cabins.Store(V, name, out a, out m); Board.Width(bar, 470, m > 0 ? (float)(a / m) : 0); double kg = Cabins.Weight(name); Board.Say(t, kg > 0 ? Say.N(a * kg, a * kg < 100 ? "0.0" : "#,0") + " t" : Say.N(m > 0 ? 100 * a / m : 0, "0") + " %"); }); }
            var mass = b.Text(50, 480, 36, Hue.Dim); string[] names = { "SAS", "Thrusters", "Lights", "Legs", "Brakes" }; KSPActionGroup[] gs = { KSPActionGroup.SAS, KSPActionGroup.RCS, KSPActionGroup.Light, KSPActionGroup.Gear, KSPActionGroup.Brakes }; var faces = new MeshRenderer[5];
            for (int i = 0; i < 5; i++) { var k = gs[i]; faces[i] = b.Key(50 + 302 * i, 560, 290, 130, names[i], () => V.ActionGroups.ToggleGroup(k), Hue.Key, 40); } b.Key(50, 716, 1498, 130, walkWords, () => { if (walk != null) walk(); }, Hue.Lit, 42);
            return () => { foreach (Action a in bars) a(); Board.Say(mass, V.vesselName + ", " + Say.N(V.totalMass, "#,0") + " t, " + V.GetCrewCount() + " aboard"); for (int i = 0; i < 5; i++) Board.Paint(faces[i], V.ActionGroups[gs[i]] ? Hue.Lit : Hue.Key); };
        }
        Action Crew(Board b)
        {
            var c = cabin.protoModuleCrew; for (int i = 0; i < Math.Min(16, c.Count); i++) { float x = i % 2 == 0 ? 50 : 820, y = 130 + 90 * (i / 2); b.Box(x, y, 730, 78, Hue.Key); b.Text(x + 24, y + 39, 38, Hue.White, TextAnchor.MiddleLeft, c[i].name); b.Text(x + 706, y + 39, 32, Hue.Dim, TextAnchor.MiddleRight, c[i].trait + ", seat " + (c[i].seatIdx + 1)); } if (c.Count == 0) b.Text(800, 450, 46, Hue.Dim, TextAnchor.MiddleCenter, "Nobody in the cabin"); return () => { };
        }
    }
}
