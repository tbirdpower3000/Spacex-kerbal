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

        // Real heat (HeatMath.cs), on when a part has points: only on the real Earth. Kerbin keeps KSP's own sums, made for its lower speeds.
        [KSPField] public string points = "";                  // see HeatSkin.Parse
        [KSPField] public float area = 0f;                     // m2, tiles and steel together
        [KSPField] public float spaceGlow = .6f;               // black tiles and bare steel together, in space: estimate
        [KSPField(guiActive = false, guiName = "Average skin", guiFormat = "0", guiUnits = " K")] public float average;
        [KSPField(guiActive = false, guiName = "Steel under the tiles", guiFormat = "0", guiUnits = " K")] public float wall;
        [KSPField(guiActive = false, guiName = "Heat from the air", guiFormat = "0.0", guiUnits = " W/cm2")] public float heating;
        [KSPField(guiActive = false, guiName = "Spots without tiles", guiFormat = "0")] public int lost;
        HeatSkin real; HeatWorker worker; double linkIn, linkSkin; bool failed; int told;

        float[] ring; ModuleStarshipFlap flap; bool started;

        public override void OnStart(StartState state)
        {
            // A part KSP gives no body of its own (our thrusters) must not be strutted: the strut's joint then sits on the part above,
            // and when KSP's own ground anchor on the root part lets go, Unity reports the break to every joint there and the thrusters drop off.
            if (part.PhysicsSignificance == 1) part.autoStrutMode = Part.AutoStrutMode.Off;
            ring = TileMath.Parse(rings); flap = part.FindModuleImplementing<ModuleStarshipFlap>(); started = true;
            linkIn = part.skinInternalConductionMult; linkSkin = part.skinSkinConductionMult; real = HeatSkin.Parse(points); if (area <= 0) real = null;
            if (points != "" && real == null) Debug.LogError("[StarshipV3] can't read the heat points of " + part.name);
            foreach (string f in new[] { "average", "wall", "heating", "lost" }) Fields[f].guiActive = real != null;
            share = 1f; if (HighLogic.LoadedSceneIsFlight && Applies()) { Set(); if (real != null) LetGo(); }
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

        // ---- Real heat. KSP's own flows in and out of this part's skin are off meanwhile. It is told the temperature of the point closest to its limit,
        // so its gauges, its glow and its "too hot" rule work as always, and the autopilots read the right thing.
        void Take()
        {
            worker = new HeatWorker(real, part.skinTemperature, part.temperature); told = worker.Last.lost;
        }
        void Hold()
        {
            part.heatConvectiveConstant = 0; part.emissiveConstant = 0; part.absorptiveConstant = 0; part.skinInternalConductionMult = 1e-6; part.skinSkinConductionMult = 1e-6;
        }
        void LetGo()
        {
            if (worker != null) { part.skinTemperature = worker.Last.average; worker = null; real = HeatSkin.Parse(points); }
            heating = 0; part.skinInternalConductionMult = linkIn; part.skinSkinConductionMult = linkSkin; Set(); part.emissiveConstant = part.absorptiveConstant = spaceGlow; average = (float)part.skinTemperature;
        }
        // true: KSP's own sums have nothing to do this time
        bool Real()
        {
            if (real == null || failed) return false;
            bool air = vessel.atmDensity > 0 && !vessel.LandedOrSplashed;
            if (worker == null) { if (!air || vessel.srfSpeed < 700) { if (!air) { average = skin; return true; } return false; } Take(); }
            else if (!air || (vessel.srfSpeed < 300 && worker.Last.skin < 400)) { LetGo(); return true; }
            if (worker.Wrong != null) { failed = true; Debug.LogError("[StarshipV3] real heat stopped on " + part.name + ", KSP's own takes over: " + worker.Wrong); LetGo(); return false; }
            Vector3 v = ((Vector3)vessel.srf_velocity).normalized; Transform hull = Hull; if (flap != null) v = flap.Unfold(v);
            HeatResult r = worker.Last;
            worker.Next(new HeatAir { speed = vessel.srfSpeed, density = vessel.atmDensity, outside = vessel.atmosphericTemperature, belly = Vector3.Dot(v, hull.right), along = Vector3.Dot(v, hull.up), side = Vector3.Dot(v, hull.forward) }, part.temperature, TimeWarp.fixedDeltaTime);
            Hold(); part.skinTemperature = r.skin; part.skinMaxTemp = r.limit; part.AddThermalFlux(r.into * area * .001);
            skin = (float)r.skin; limit = (float)r.limit; average = (float)r.average; wall = (float)r.wall; heating = (float)(r.heating * 1e-4); lost = r.lost;
            if (r.lost > told) { told = r.lost; Debug.Log(string.Format("[StarshipV3] {0}: a tile melted at {1:0} m and {2:0} m/s, {3} of {4} spots without tiles", part.name, vessel.altitude, vessel.srfSpeed, r.lost, real.points.Length)); }
            return true;
        }

        public void FixedUpdate()
        {
            if (worker != null && vessel != null && vessel.packed) LetGo();      // fast time warp: KSP cools the part
            if (!started || !HighLogic.LoadedSceneIsFlight || vessel == null || !vessel.loaded || vessel.packed || !Applies()) return;
            skin = (float)part.skinTemperature;
            if (Real()) return;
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
