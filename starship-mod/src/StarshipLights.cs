// StarshipLights: lamps and lit windows for every Starship version. Our own code, plain KSP 1.12, no other mods needed.
// Everything is built when the ship loads, from the lists src/lights.py writes into the part configs, so the models stay as they are.
// KSP's own lights button (U) switches them all; each part also has its own switch.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace StarshipV3
{
    public class ModuleStarshipLights : PartModule
    {
        [KSPField] public string lamps = "";                    // kind|place|facing|aim|colour|reach,angle,power,size ; ...
        [KSPField] public string windows = "";                  // place|facing|width,height,corner,hull radius ; ...
        [KSPField] public string windowColour = "1,0.8,0.52";
        [KSPField] public float power = .1f;                    // electric charge a second

        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Lights"), UI_Toggle(enabledText = "On", disabledText = "Off")]
        public bool on = false;
        [KSPField(isPersistant = true, guiActive = true, guiActiveEditor = true, guiName = "Lamp brightness", guiFormat = "P0"), UI_FloatRange(minValue = .2f, maxValue = 2f, stepIncrement = .1f)]
        public float bright = 1f;

        class Lamp { public Light light; public Renderer lens, halo; public Material glow, shine; public Vector3 aim; public Color colour; public float power, size; public bool flash; }
        readonly List<Lamp> all = new List<Lamp>(); readonly List<Material> made = new List<Material>(); readonly List<Mesh> shapes = new List<Mesh>();
        GameObject root, glass; bool lit, fed = true; float shown = -1f; static Texture2D soft;

        [KSPAction("Toggle lights", KSPActionGroup.Light)]
        public void Toggle(KSPActionParam p) { on = p.type == KSPActionType.Toggle ? !on : p.type == KSPActionType.Activate; }

        public override void OnStart(StartState state)
        {
            if (!HighLogic.LoadedSceneIsFlight && !HighLogic.LoadedSceneIsEditor) return;
            if (root != null) return;
            try { Build(); } catch (Exception e) { Debug.LogError("[StarshipV3] lights: " + e); }
            bool spots = all.Exists(l => l.light != null); Fields["bright"].guiActive = Fields["bright"].guiActiveEditor = spots; Show(false);
        }

        // ---- building
        static float[] Nums(string s) { return Array.ConvertAll(s.Split(','), x => float.Parse(x, CultureInfo.InvariantCulture)); }
        static Vector3 Vec(string s) { float[] n = Nums(s); return new Vector3(n[0], n[1], n[2]); }
        static Color Col(string s) { float[] n = Nums(s); return new Color(n[0], n[1], n[2], 1f); }
        static string[] List(string s) { return s.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries); }
        Material Mat(Color c, params string[] names)
        {
            Shader s = null; foreach (string n in names) { s = Shader.Find(n); if (s != null) break; }
            if (s == null) throw new Exception("no shader " + names[0]);
            var m = new Material(s); if (m.HasProperty("_Color")) m.SetColor("_Color", c); made.Add(m); return m;
        }
        Renderer Piece(string name, Mesh mesh, Material m, Transform under)
        {
            var g = new GameObject(name); g.layer = part.gameObject.layer; g.transform.SetParent(under, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; if (!shapes.Contains(mesh)) shapes.Add(mesh);
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return r;
        }
        static Mesh Make(List<Vector3> v, List<int> t, Vector2[] uv = null)
        {
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); if (uv != null) m.uv = uv; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        // rings: (radius, distance along +z); the last ring closes to a point
        static Mesh Turned(params float[] rings)
        {
            const int K = 20; var v = new List<Vector3>(); var t = new List<int>(); int n = rings.Length / 2;
            for (int r = 0; r < n; r++) for (int i = 0; i < K; i++) { float a = i * 2f * Mathf.PI / K; v.Add(new Vector3(rings[2 * r] * Mathf.Cos(a), rings[2 * r] * Mathf.Sin(a), rings[2 * r + 1])); }
            for (int r = 0; r + 1 < n; r++) for (int i = 0; i < K; i++)
                { int a = r * K + i, b = r * K + (i + 1) % K; t.AddRange(new[] { a, b, a + K, b, b + K, a + K }); }
            return Make(v, t);
        }
        // a rounded pane bent to the hull; x across, y up, z out
        static Mesh Pane(float w, float h, float corner, float hull)
        {
            const int K = 8; var v = new List<Vector3> { Vector3.zero }; var t = new List<int>();
            for (int q = 0; q < 4; q++) for (int i = 0; i <= K; i++)
            {
                float a = (q + (float)i / K) * Mathf.PI / 2f, x = (q == 0 || q == 3 ? 1 : -1) * (w / 2 - corner) + corner * Mathf.Cos(a), y = (q < 2 ? 1 : -1) * (h / 2 - corner) + corner * Mathf.Sin(a);
                v.Add(new Vector3(x, y, -x * x / (2f * hull)));
            }
            int n = v.Count - 1; for (int i = 0; i < n; i++) t.AddRange(new[] { 0, 1 + i, 1 + (i + 1) % n });
            return Make(v, t);
        }
        static Texture2D Soft()
        {
            if (soft != null) return soft; const int N = 64; soft = new Texture2D(N, N, TextureFormat.RGBA32, true); soft.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float r = new Vector2(x + .5f - N / 2, y + .5f - N / 2).magnitude / (N / 2), f = Mathf.Clamp01(1f - r); f = f * f * f + .8f * Mathf.Clamp01(1f - r / .22f); f = Mathf.Clamp01(f);
                soft.SetPixel(x, y, new Color(f, f, f, f));
            }
            soft.Apply(); return soft;
        }
        void Build()
        {
            Transform old = part.partTransform.Find("StarshipLights"); if (old != null) DestroyImmediate(old.gameObject);      // a copy made in the VAB brings its lamps along
            root = new GameObject("StarshipLights"); root.layer = part.gameObject.layer; root.transform.SetParent(part.partTransform, false); string[] flat = { "KSP/Unlit", "Unlit/Color", "KSP/Emissive/Diffuse" };
            glass = new GameObject("windows"); glass.transform.SetParent(root.transform, false);
            if (windows != "")
            {
                Material m = Mat(Col(windowColour), flat); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Texture2D.whiteTexture);
                foreach (string s in List(windows))
                {
                    string[] f = s.Trim().Split('|'); float[] n = Nums(f[2]); Vector3 outward = Vec(f[1]);
                    Transform t = Piece("window", Pane(n[0], n[1], n[2], n[3]), m, glass.transform).transform; t.localPosition = Vec(f[0]) + outward * .025f; t.localRotation = Quaternion.LookRotation(outward, Vector3.up);
                }
            }
            if (lamps == "") return;
            Material shell = Mat(new Color(.2f, .2f, .21f, 1f), "KSP/Diffuse", "Diffuse"); Mesh quad = Make(new List<Vector3> { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) }, new List<int> { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 },
                new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            foreach (string s in List(lamps))
            {
                string[] f = s.Trim().Split('|'); float[] n = Nums(f[5]); var l = new Lamp { aim = Vec(f[3]).normalized, colour = Col(f[4]), power = n[2], size = n[3], flash = f[0] == "flash" }; bool spot = f[0] == "spot"; float r = l.size;
                var g = new GameObject("lamp"); g.transform.SetParent(root.transform, false); g.transform.localPosition = Vec(f[1]); g.transform.localRotation = Quaternion.LookRotation(l.aim, Mathf.Abs(l.aim.y) > .9f ? Vec(f[2]) : Vector3.up);
                Piece("shell", spot ? Turned(0, -.2f, r * .7f, -.2f, r, -.05f, r, .1f, r * .86f, .1f, r * .86f, .07f) : Turned(r * 1.3f, -.03f, r * 1.3f, .03f, r * .9f, .05f), shell, g.transform);
                if (spot) { Transform a = Piece("bracket", Turned(.05f, 0, .05f, .3f), shell, root.transform).transform; a.localPosition = Vec(f[1]); a.localRotation = Quaternion.LookRotation(-Vec(f[2]), Vector3.up); }
                l.glow = Mat(l.colour, flat); if (l.glow.HasProperty("_MainTex")) l.glow.SetTexture("_MainTex", Texture2D.whiteTexture);
                l.lens = Piece("lens", spot ? Turned(r * .86f, .075f, r * .5f, .09f, 0, .095f) : Turned(r * .9f, .05f, r * .75f, .1f, r * .4f, .135f, 0, .145f), l.glow, g.transform);
                l.shine = Mat(l.colour, "KSP/Particles/Additive", "Legacy Shaders/Particles/Additive", "Particles/Additive"); l.shine.mainTexture = Soft(); l.halo = Piece("halo", quad, l.shine, g.transform); l.halo.transform.localPosition = new Vector3(0, 0, .2f);
                if (spot)
                {
                    l.light = g.AddComponent<Light>(); l.light.type = LightType.Spot; l.light.color = l.colour; l.light.range = n[0]; l.light.spotAngle = n[1]; l.light.shadows = LightShadows.None; l.light.renderMode = LightRenderMode.ForcePixel;
                    l.light.cullingMask = 1 | 1 << 1 | 1 << 4 | 1 << 15 | 1 << 16 | 1 << 17 | 1 << 19 | 1 << 28;      // parts, water, ground and buildings, Kerbals; not the far-away planets
                }
                all.Add(l);
            }
        }

        // ---- running
        void Show(bool yes)
        {
            lit = yes; if (glass != null) glass.SetActive(yes);
            foreach (Lamp l in all) { if (l.light != null) l.light.enabled = yes; l.halo.enabled = yes; l.glow.SetColor("_Color", yes && !l.flash ? l.colour : l.colour * .12f); }
        }
        public void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || root == null || vessel == null || !vessel.loaded) return;
            if (!on || CheatOptions.InfiniteElectricity) { fed = true; return; }
            if (!vessel.packed) { double want = power * TimeWarp.fixedDeltaTime; fed = part.RequestResource("ElectricCharge", want) >= want * .5; }
        }
        public void LateUpdate()
        {
            if (root == null) return; bool want = on && fed; if (want != lit) Show(want);
            if (shown != bright) { shown = bright; foreach (Lamp l in all) if (l.light != null) l.light.intensity = l.power * bright; }
            if (!lit || all.Count == 0) return;
            Camera c = HighLogic.LoadedSceneIsFlight && FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : Camera.main; if (c == null) return;
            bool wink = Time.time % 1.5f < .09f;
            foreach (Lamp l in all)
            {
                Transform h = l.halo.transform; Vector3 to = c.transform.position - h.position; float d = to.magnitude; if (d < .01f) continue;
                float seen = l.light != null ? Mathf.Pow(Mathf.Clamp01(Vector3.Dot(h.parent.forward, to / d)), 3f) : Mathf.InverseLerp(-.3f, .3f, Vector3.Dot(h.parent.forward, to / d));
                if (l.flash) { l.glow.SetColor("_Color", wink ? l.colour : l.colour * .12f); if (!wink) seen = 0f; }
                h.rotation = Quaternion.LookRotation(-to, c.transform.up); h.localScale = Vector3.one * Mathf.Max(l.size * 7f, d * (l.flash ? .03f : .018f));      // stays visible from far away
                Color k = l.colour * (.6f * seen); k.a = .6f * seen; l.shine.SetColor("_TintColor", k); if (l.shine.HasProperty("_Color")) l.shine.SetColor("_Color", k); l.halo.enabled = seen > .01f;
            }
        }
        public void OnDestroy() { foreach (var m in made) Destroy(m); foreach (var m in shapes) Destroy(m); if (root != null) Destroy(root); }
        public override string GetInfo() { return "Lights: press U.\nUses " + power.ToString("0.##") + " electric charge a second."; }
    }
}
