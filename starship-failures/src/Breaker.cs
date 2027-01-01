// Breaks and mends parts in KSP. Nothing is destroyed: an engine gets no fuel, a nozzle's share of the thrust goes to
// zero, and a flap's own steering is switched off where it stands. Mending puts the old figures back.
using System.Collections.Generic;
using UnityEngine;

namespace StarshipFailures
{
    public class Breaker
    {
        const string Cluster = "StarshipV3.boostCluster";
        const string FlapModule = "ModuleStarshipFlap";
        const float NoThrust = .001f; // kN. Not zero: the autopilot and KSP divide by it

        /// An engine as it was before anything broke.
        class Whole
        {
            public float thrust; // kN
            public float flow; // t/s
            public float[] shares;
        }

        readonly Dictionary<ModuleEngines, Whole> whole = new Dictionary<ModuleEngines, Whole>();

        /// A V4 part does the same job as the V3 part of that name.
        static string Plain(Part p)
        {
            return p.partInfo.name.Replace("StarshipV4.", "StarshipV3.");
        }

        public static bool Raptor(Part p)
        {
            return Plain(p) == "StarshipV3.raptorSl" || Plain(p) == "StarshipV3.raptorVac";
        }

        public static bool Booster(Part p)
        {
            return Plain(p) == Cluster;
        }

        /// The set of 13 engines is lit.
        public static bool LandingLit(Part p)
        {
            ModuleEngines e = p.FindModulesImplementing<ModuleEngines>().Find(x => x.engineID == "Mid13");
            return e != null && e.EngineIgnited && e.currentThrottle > 0;
        }

        public static PartModule Flap(Part p)
        {
            return p.Modules.Contains(FlapModule) ? p.Modules[FlapModule] : null;
        }

        static object Get(PartModule m, string field)
        {
            BaseField f = m.Fields[field];
            return f == null ? null : f.GetValue(m);
        }

        static void Set(PartModule m, string field, object value)
        {
            BaseField f = m.Fields[field];
            if (f != null)
                f.SetValue(value, m);
        }

        public static float Fold(PartModule flap)
        {
            object x = Get(flap, "fold");
            return x is float ? (float)x : 0;
        }

        /// Notes how the flap was set, so mending can put that back. at: degrees, below 0 for where it is now.
        public static void Remember(Break b, PartModule flap, float at)
        {
            object steering = Get(flap, "steering"),
                fold = Get(flap, "manualFold");
            b.steered = !(steering is bool) || (bool)steering;
            b.was = fold is float ? (float)fold : 0;
            b.stuck = at < 0 ? Fold(flap) : at;
        }

        /// Makes the game match the list. Asked again and again, because KSP reads engines afresh when it loads a ship.
        public void Apply(Part p, List<Break> all)
        {
            Break own = all.Find(x => x.part == p.flightID && x.kind != Kind.Nozzle);
            if (Raptor(p))
                foreach (ModuleEngines e in p.FindModulesImplementing<ModuleEngines>())
                    Starve(e, own != null);
            else if (Booster(p))
                Cut(p, all);
            else if (own != null && Flap(p) != null)
            {
                Set(Flap(p), "steering", false);
                Set(Flap(p), "manualFold", own.stuck);
            }
        }

        public static void Free(Break b, Part p)
        {
            PartModule flap = p == null ? null : Flap(p);
            if (flap == null)
                return;
            Set(flap, "manualFold", b.was);
            Set(flap, "steering", b.steered);
        }

        Whole Before(ModuleEngines e)
        {
            Whole w;
            if (!whole.TryGetValue(e, out w))
                whole[e] = w = new Whole { thrust = e.maxThrust, flow = e.maxFuelFlow, shares = e.thrustTransformMultipliers.ToArray() };
            return w;
        }

        /// A dead Raptor. Its thrust figure goes down too, because Starship's autopilot reads that: it knows.
        void Starve(ModuleEngines e, bool dead)
        {
            if (!dead && !whole.ContainsKey(e))
                return;
            Whole w = Before(e);
            e.maxFuelFlow = dead ? 0 : w.flow;
            e.maxThrust = dead ? NoThrust : w.thrust;
            if (!dead)
                whole.Remove(e);
        }

        /// No flame and no sound from a dead engine that the autopilot keeps switched on.
        public static void Douse(ModuleEngines e)
        {
            if (e.EngineIgnited && !e.flameout)
                e.Flameout("Failed (practice)", false, true);
        }

        /// Super Heavy's engines are one part with three sets that share nozzles: all 33, the middle 13 and the center 3.
        void Cut(Part p, List<Break> all)
        {
            var sets = p.FindModulesImplementing<ModuleEngines>();
            ModuleEngines main = sets.Find(x => x.engineID == "All33");
            if (main == null)
                return;
            var spots = new List<Vector3>();
            foreach (Break b in all)
                if (b.part == p.flightID && b.kind == Kind.Nozzle && b.index < main.thrustTransforms.Count)
                    spots.Add(p.transform.InverseTransformPoint(main.thrustTransforms[b.index].position));
            foreach (ModuleEngines e in sets)
                Share(p, e, spots);
            foreach (ModuleGimbal g in p.FindModulesImplementing<ModuleGimbal>())
                g.CreateEngineList();
        }

        /// The booster's thrust figure is left alone: its autopilot isn't told.
        void Share(Part p, ModuleEngines e, List<Vector3> spots)
        {
            if (spots.Count == 0 && !whole.ContainsKey(e))
                return;
            Whole w = Before(e);
            var dead = new bool[w.shares.Length];
            for (int i = 0; i < dead.Length; i++)
            {
                Vector3 at = p.transform.InverseTransformPoint(e.thrustTransforms[i].position);
                dead[i] = spots.Exists(s => (s - at).magnitude < .3f);
                Flame(e.thrustTransforms[i], !dead[i]);
            }
            float left;
            float[] now = Nozzles.Shares(w.shares, dead, out left);
            for (int i = 0; i < now.Length; i++)
                e.thrustTransformMultipliers[i] = now[i];
            e.maxFuelFlow = w.flow * left;
            if (spots.Count == 0)
                whole.Remove(e);
        }

        static void Flame(Transform nozzle, bool on)
        {
            foreach (KSPParticleEmitter f in nozzle.GetComponentsInChildren<KSPParticleEmitter>(true))
                if (f.transform != nozzle && f.gameObject.activeSelf != on)
                    f.gameObject.SetActive(on);
        }

        /// Is this part working right now? A surprise only comes while it is.
        public static bool InUse(Part p, Kind kind)
        {
            if (kind == Kind.Flap)
                return p.vessel.dynamicPressurekPa > .3 && p.vessel.verticalSpeed < -5;
            foreach (ModuleEngines e in p.FindModulesImplementing<ModuleEngines>())
                if (e.EngineIgnited && e.finalThrust > 1)
                    return true;
            return false;
        }
    }
}
