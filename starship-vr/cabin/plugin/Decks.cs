// The two baked decks (out of ../out/StarshipCabin/PluginData), read by a helper thread so the game doesn't stutter, and how they look. Same files as the station's rooms: "ROOM1" shapes with a walking map, and one BC7 picture a deck.
using System; using System.Collections.Generic; using System.IO; using System.Threading; using UnityEngine; using UnityEngine.Rendering;
namespace StarshipCabin
{
    public static class Look
    {
        static Shader plain; static bool asked; public static void Log(string s) { Debug.Log("[StarshipCabin] " + s); }
        public static Shader Plain { get { if (!asked) { asked = true; foreach (string n in new[] { "KSP/Unlit", "Unlit/Texture", "KSP/UnlitColor", "KSP/Emissive/Diffuse" }) if ((plain = Shader.Find(n)) != null) break; Log("shader " + (plain == null ? "missing" : plain.name)); } return plain; } }
        public static bool Able { get { return Plain != null && SystemInfo.SupportsTextureFormat(TextureFormat.BC7); } }
        public static Material Solid(Texture t) { var m = new Material(Plain) { mainTexture = t }; if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white); if (m.HasProperty("_Emissive")) { m.SetTexture("_Emissive", t); m.SetColor("_EmissiveColor", Color.white); m.SetColor("_Color", Color.black); } return m; }
        public static string At(string f) { return Path.Combine(Path.Combine(KSPUtil.ApplicationRootPath, "GameData/StarshipCabin/PluginData"), f); }
    }
    public class DeckFile
    {
        class Piece { public int kind; public string picture; public Vector3[] p; public Vector2[] uv; public int[] tri; }
        readonly string name; readonly List<Piece> pieces = new List<Piece>(); byte[] pixels, map; int size, nx, ny, step; float cell, x0, y0; volatile bool read; volatile string error; Texture2D tex; readonly List<Texture2D> more = new List<Texture2D>(); Mesh[] meshes; Material[] mats; public bool Ready { get; private set; } public bool Failed { get; private set; }
        public DeckFile(string name) { this.name = name; ThreadPool.QueueUserWorkItem(_ => { try { Read(); } catch (Exception e) { error = e.GetType().Name + ": " + e.Message; } read = true; }); }
        static byte[] All(string path) { var all = new MemoryStream(); for (int i = 1; ; i++) { string f = i == 1 ? path : path + i; if (i > 1 && !File.Exists(f)) return all.ToArray(); byte[] b = File.ReadAllBytes(f); all.Write(b, 0, b.Length); } }          // a file may come in pieces: name.room, name.room2 ...
        void Read()
        {
            using (var b = new BinaryReader(new MemoryStream(All(Look.At(name + ".room")))))
            {
                if (new string(b.ReadChars(5)) != "ROOM1") throw new InvalidDataException("not a room file"); int n = b.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    var q = new Piece { kind = b.ReadByte(), picture = b.ReadString() }; int points = b.ReadInt32(), corners = b.ReadInt32(); q.p = new Vector3[points]; q.uv = new Vector2[points]; q.tri = new int[corners];
                    for (int k = 0; k < points; k++) { float x = b.ReadSingle(), y = b.ReadSingle(); q.p[k] = new Vector3(x, y, b.ReadSingle()); } for (int k = 0; k < points; k++) { float u = b.ReadSingle(); q.uv[k] = new Vector2(u, b.ReadSingle()); } for (int k = 0; k < corners; k++) q.tri[k] = b.ReadInt32(); pieces.Add(q);
                }
                cell = b.ReadSingle(); x0 = b.ReadSingle(); y0 = b.ReadSingle(); nx = b.ReadInt32(); ny = b.ReadInt32(); map = b.ReadBytes(nx * ny); if (map.Length != nx * ny) throw new InvalidDataException("cut off");
            }
            byte[] f = All(Look.At(name + ".bc7")); size = BitConverter.ToInt32(f, 4); pixels = new byte[f.Length - 12]; Buffer.BlockCopy(f, 12, pixels, 0, pixels.Length);
        }
        public bool Free(double x, double y) { if (!Ready) return false; int i = (int)Math.Floor((x - x0) / cell), j = (int)Math.Floor((y - y0) / cell); return i >= 0 && i < nx && j >= 0 && j < ny && map[i * ny + j] != 0; }
        /// a bit of the work each frame; true when it did something
        public bool Work()
        {
            if (Ready || Failed || !read) return false; if (error != null) { Look.Log(name + " did not load. " + error); Failed = true; return true; }
            if (step == 0)
            {
                tex = new Texture2D(size, size, TextureFormat.BC7, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = "cabin " + name };
                try { tex.LoadRawTextureData(pixels); } catch (Exception e) { Look.Log(name + ": small copies of the picture refused (" + e.Message + "), using the big one only"); UnityEngine.Object.Destroy(tex); var top = new byte[size * size]; Buffer.BlockCopy(pixels, 0, top, 0, top.Length); tex = new Texture2D(size, size, TextureFormat.BC7, false) { wrapMode = TextureWrapMode.Clamp }; tex.LoadRawTextureData(top); }
                tex.Apply(false, true); pixels = null; meshes = new Mesh[pieces.Count]; mats = new Material[pieces.Count]; step = 1; return true;
            }
            int i = step - 1; Piece q = pieces[i]; var m = new Mesh { name = "cabin " + name + " " + i, indexFormat = IndexFormat.UInt32 }; m.vertices = q.p; m.uv = q.uv; m.triangles = q.tri; m.RecalculateBounds(); m.UploadMeshData(true); meshes[i] = m; mats[i] = Look.Solid(q.kind == 0 ? tex : Picture(q.picture)); q.p = null; q.uv = null; q.tri = null; if (++step > pieces.Count) { Ready = true; Look.Log(name + " ready"); } return true;
        }
        Texture2D Picture(string n) { var t = new Texture2D(2, 2, TextureFormat.RGB24, true) { anisoLevel = 4, wrapMode = TextureWrapMode.Clamp }; string f = Look.At(n + ".png"); if (File.Exists(f)) ImageConversion.LoadImage(t, File.ReadAllBytes(f)); else Look.Log("no picture " + n); more.Add(t); return t; }
        public void Put(Transform root, int layer, bool shown) { for (int i = 0; i < meshes.Length; i++) Made(name, meshes[i], mats[i], root, layer).enabled = shown; }
        public static MeshRenderer Made(string n, Mesh m, Material a, Transform to, int layer) { var g = new GameObject(n) { layer = layer }; g.transform.SetParent(to, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = a; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r; }
        public void Drop() { if (meshes != null) foreach (Mesh m in meshes) if (m != null) UnityEngine.Object.Destroy(m); if (mats != null) foreach (Material m in mats) if (m != null) UnityEngine.Object.Destroy(m); if (tex != null) UnityEngine.Object.Destroy(tex); foreach (Texture2D t in more) UnityEngine.Object.Destroy(t); Ready = false; Failed = true; }
    }
}
