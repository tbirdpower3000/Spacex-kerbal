// Where the seats, eyes and screens are. Only sums, so the picture test can run it too.
using System; using UnityEngine;
namespace StarshipCabin
{
    /// where things stand. Room axes as in ../src/cabin.py: x towards the heat shield, y to the side, z up, z = 0 on the crew deck's floor, .70 m above the part's own origin
    public static class Plan
    {
        public const float Lift = .70f, Deck = (float)Stroll.Deck, EyeHigh = 1.25f, W = .636f, H = .396f; public static Vector3 U(double x, double y, double z) { return new Vector3((float)x, (float)z + Lift, (float)y); }
        /// 16 seats, the two pilots in the middle of the flight deck first
        public static readonly double[][] Seats = { new[] { .25, -.42, 1.0 }, new[] { .25, .42, 1.0 }, new[] { .25, -1.26, 1.0 }, new[] { .25, 1.26, 1.0 }, new[] { -1.70, -.90, 0 }, new[] { -1.70, .90, 0 }, new[] { -1.70, -1.62, 0 }, new[] { -1.70, 1.62, 0 }, new[] { -.15, -.90, 0 }, new[] { -.15, .90, 0 }, new[] { -.15, -1.62, 0 }, new[] { -.15, 1.62, 0 }, new[] { 1.40, -.90, 0 }, new[] { 1.40, .90, 0 }, new[] { 1.40, -1.62, 0 }, new[] { 1.40, 1.62, 0 } };
        /// where the eyes of somebody in seat i are
        public static Vector3 Eye(int i) { double[] s = Seats[i]; return U(s[0] + .09, s[1], s[2] * Deck + EyeHigh); }
        /// a point of screen k (0 left, 1 middle, 2 right): u to the right and v up from its middle, d towards the crew
        public static Vector3 OnScreen(int k, double u, double v, double d)
        {
            int n = k - 1; double a = n * .20, l = 20 * Math.PI / 180, cx = .84 - .07 * Math.Abs(n), cy = -n * .685, x = -d * Math.Cos(l) + v * Math.Sin(l), y = -u, z = v * Math.Cos(l) + d * Math.Sin(l), gx = cx + x * Math.Cos(a) - y * Math.Sin(a), gy = cy + x * Math.Sin(a) + y * Math.Cos(a); return U(.25 - gx, -gy, Deck + .90 + z);
        }
        /// a frame on each screen: x right, y up, z away from you
        public static Transform[] Glass(Transform root, Board[] boards, Material[] mats, Mesh quad, int layer, bool shown)
        {
            var o = new Transform[3]; for (int k = 0; k < 3; k++) { var r = DeckFile.Made("screen " + (k + 1), quad, mats[k], root, layer); r.enabled = shown; Vector3 c = OnScreen(k, 0, 0, .002), up = OnScreen(k, 0, 1, .002) - c, away = c - OnScreen(k, 0, 0, 1.002); r.transform.localPosition = c; r.transform.localRotation = Quaternion.LookRotation(away, up); o[k] = r.transform; } return o;
        }
        public static Mesh Quad() { float w = W / 2, h = H / 2; var m = new Mesh { vertices = new[] { new Vector3(-w, -h, 0), new Vector3(-w, h, 0), new Vector3(w, h, 0), new Vector3(w, -h, 0) }, uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; m.RecalculateBounds(); return m; }
    }
}
