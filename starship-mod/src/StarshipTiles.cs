// StarshipTiles: makes the black tiles work as a heat shield. Our own code, plain KSP 1.12, no other mods needed.
// KSP heats a part as a whole, so this works out how much of the surface that meets the air is tiled, and moves the
// part between two behaviours: tiles (little heat gets in, high limit) and bare steel (all of it, low limit).
// Under the tiles lies a thin backup layer (KSP's Ablator) that burns away only when the tiles get close to their limit.
using System;
using System.Globalization;
using UnityEngine;

namespace StarshipV3
{
    // The sums on their own, so they can be tested outside KSP (src/tilecheck.sh).
    public static class TileMath
    {
        // rings: normal along the ship, area, degrees of tile each side of the belly line; three numbers per ring.
        // The motion is given in the ship's frame: toward the belly, along the ship to the nose, to the side.
        public static float Share(float[] rings, float belly, float along, float side)
        {
            double tile = 0, all = 0, total = 0;
            for (int r = 0; r + 2 < rings.Length; r += 3)
            {
                double a = rings[r], area = rings[r + 1], limit = rings[r + 2], flat = Math.Sqrt(Math.Max(0, 1 - a * a)); total += area;
                for (int i = 0; i < 48; i++)
                {
                    double az = (i + .5) * 7.5 - 180, t = az * Math.PI / 180, facing = a * along + flat * (Math.Cos(t) * belly + Math.Sin(t) * side);
                    if (facing <= 0) continue;
                    all += facing * area / 48; if (Math.Abs(az) < limit) tile += facing * area / 48;
                }
            }
            // almost no air on it (hull sections behind the nose): count the tiled part of the circle
            if (all < .02 * total) { double k = 0; for (int r = 0; r + 2 < rings.Length; r += 3) k += rings[r + 1] * Math.Min(180, rings[r + 2]) / 180; return total > 0 ? (float)(k / total) : 1f; }
            return (float)(tile / all);
        }
        public static float[] Parse(string s)
        {
            string[] p = s.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries); var o = new float[p.Length];
            for (int i = 0; i < p.Length; i++) o[i] = float.Parse(p[i], CultureInfo.InvariantCulture); return o;
        }
    }

    public class ModuleStarshipTiles : PartModule
    {
        [KSPField] public string shape = "hull";               // hull, flap, engine (inside the skirt) or mounted (sits on the hull)
        [KSPField] public string rings = "";                   // see TileMath.Share
        [KSPField] public float tileHeat = .1f, tileGlow = .05f, tileLimit = 3000f;      // share of KSP's heat flow let in, KSP's emissivity, kelvin
        [KSPField] public float steelHeat = 1f, steelGlow = .4f, steelLimit = 1800f;
        [KSPField] public float backupFrom = .8f;              // the backup layer starts to burn at this share of the tiles' limit
        [KSPField] public float backupHeat = 10000f;           // kJ taken away by each unit

        [KSPField(guiActive = true, guiName = "Air on the tiles", guiFormat = "P0")] public float share = 1f;
        [KSPField(guiActive = true, guiName = "Skin", guiFormat = "0", guiUnits = " K")] public float skin;
        [KSPField(guiActive = true, guiName = "Skin limit", guiFormat = "0", guiUnits = " K")] public float limit;

        float[] ring; ModuleStarshipFlap flap; bool started;

        public override void OnStart(StartState state)
        {
            // A part KSP gives no body of its own (our thrusters) must not be strutted: the strut's joint then sits on the part above,
            // and when KSP's own ground anchor on the root part lets go, Unity reports the break to every joint there and the thrusters drop off.
            if (part.PhysicsSignificance == 1) part.autoStrutMode = Part.AutoStrutMode.Off;
            ring = TileMath.Parse(rings); flap = part.FindModuleImplementing<ModuleStarshipFlap>(); started = true;
            share = 1f; if (HighLogic.LoadedSceneIsFlight && Applies()) Set();
        }

        Transform Hull { get { return (shape == "hull" || part.parent == null) ? part.partTransform : part.parent.partTransform; } }
        // thrusters are shared with Super Heavy, which has no tiles: leave those as KSP made them
        bool Applies() { return shape != "mounted" || (part.parent != null && part.parent.FindModuleImplementing<ModuleStarshipTiles>() != null); }

        float Want(Vector3 v)
        {
            Transform hull = Hull; float along = Vector3.Dot(v, hull.up);
            if (shape == "engine") return Mathf.InverseLerp(-.6f, -.3f, along);          // the skirt covers it unless the ship falls engines first
            if (shape == "flap") { if (flap != null) v = flap.Unfold(v); return Mathf.InverseLerp(-.25f, -.05f, Vector3.Dot(v, hull.right)); }
            if (shape == "mounted")
            {
                Vector3 n = Vector3.ProjectOnPlane(part.partTransform.position - hull.position, hull.up).normalized;
                if (Vector3.Dot(n, v) < .1f) return 1f;                                // in the ship's own shadow
                return Vector3.Angle(n, hull.right) < 105f ? 1f : 0f;
            }
            return TileMath.Share(ring, Vector3.Dot(v, hull.right), along, Vector3.Dot(v, hull.forward));
        }

        void Set()
        {
            part.heatConvectiveConstant = Mathf.Lerp(steelHeat, tileHeat, share); part.emissiveConstant = Mathf.Lerp(steelGlow, tileGlow, share);
            part.skinMaxTemp = limit = Mathf.Lerp(steelLimit, tileLimit, share * share);
        }

        public void FixedUpdate()
        {
            if (!started || !HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded || vessel.packed || !Applies()) return;
            skin = (float)part.skinTemperature;
            if (vessel.srfSpeed < 50 || vessel.atmDensity <= 0) return;
            share = Mathf.MoveTowards(share, Want(((Vector3)vessel.srf_velocity).normalized), .7f * TimeWarp.fixedDeltaTime); Set();
            double over = part.skinTemperature - tileLimit * backupFrom;
            if (over > 0 && share > .5f && part.Resources.Contains("Ablator"))
            {
                double kw = over * part.skinThermalMass * part.skinExposedAreaFrac * 2, used = part.RequestResource("Ablator", kw * TimeWarp.fixedDeltaTime / backupHeat);
                if (used > 0) part.AddExposedThermalFlux(-used * backupHeat / TimeWarp.fixedDeltaTime);
            }
        }

        public override string GetInfo()
        {
            return "The black tiled side is a heat shield. Come home with it facing the air." + (shape == "hull" ? "\nTiles: up to " + tileLimit + " K\nBare steel: up to " + steelLimit + " K" : "");
        }
    }
}
