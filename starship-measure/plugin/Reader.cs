// Reads the five measurements of Systems.cs from the game. What only the autopilot knows (where the nose should point, the fuel the way home
// needs, the planned path) it is asked for by name, so the recorder works without it: those columns are empty then. It only reads.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace StarshipMeasure {
public class Reader {
    const double G0 = 9.80665;
    const int Told = 9; // figures the autopilot hands over
    static bool looked;
    static Func<Vessel, double[]> seen;
    static Func<Vessel, double[]> drift;
    readonly Dictionary<ModuleEngines, ModuleEngines> design = new Dictionary<ModuleEngines, ModuleEngines>();
    Guid craft;
    Load load = new Load();
    double last = double.NaN;
    double awake; // s of physics since this craft was loaded or came out of fast warp: KSP's load reading jumps at first
    const double Calm = 1; // s
    readonly HashSet<string> faults = new HashSet<string>();

    static Func<Vessel, double[]> Find(Type t, string name) {
        var m = t.GetMethod(name, new[] { typeof(Vessel) });
        return m == null ? null : Delegate.CreateDelegate(typeof(Func<Vessel, double[]>), m, false) as Func<Vessel, double[]>;
    }
    static void Look() {
        if (looked)
            return;
        looked = true;
        foreach (var a in AssemblyLoader.loadedAssemblies) {
            var t = a.assembly.GetType("StarshipAutopilot.Shared", false);
            if (t == null)
                continue;
            seen = Find(t, "Seen");
            drift = Find(t, "Drift");
        }
        string told = seen == null ? "the autopilot doesn't hand over its aim and fuel need" : "aim and fuel need from the autopilot found";
        Debug.Log("[StarshipMeasure] " + told);
    }
    /// Another scene, or a flight gone back in time.
    public void Clear() {
        design.Clear();
        craft = Guid.Empty;
        last = double.NaN;
    }
    /// Every physics step, for the time above a load. In fast time warp there is none.
    public void Step(Vessel v) {
        double now = Planetarium.GetUniversalTime();
        if (v.id != craft || now < last) {
            load = new Load();
            design.Clear();
            craft = v.id;
            awake = 0;
            last = now;
        }
        awake = v.packed ? 0 : awake + now - last;
        if (awake > Calm)
            load.Step(v.geeForce, now - last);
        last = now;
    }
    /// One reading that fails leaves only its own columns empty.
    void Try(string what, Action read) {
        try {
            read();
        } catch (Exception e) {
            if (faults.Add(what))
                Debug.Log("[StarshipMeasure] can't read the " + what + ": " + e);
        }
    }
    /// hull: points up the nose, with its right side to the heat shield.
    public Systems Read(Vessel v, Transform hull) {
        var s = new Systems { load = load };
        Look();
        Try("engines", () => Engines(v, s));
        if (v.packed)
            return s;
        Try("load on the crew", () => Felt(v, hull, s));
        Try("autopilot's aim and fuel need", () => Ask(v, hull, s));
        Try("planned climb", () => Plan(v, s));
        return s;
    }
    /// What the crew feels: every push but gravity's, along the nose and towards the heat shield.
    static void Felt(Vessel v, Transform hull, Systems s) {
        Vector3d felt = (v.acceleration - v.graviticAcceleration) / G0;
        s.turn = v.angularVelocityD.magnitude * 180 / Math.PI;
        s.nose = Vector3d.Dot(felt, (Vector3d)hull.up);
        s.belly = Vector3d.Dot(felt, (Vector3d)hull.right);
    }
    // the order is the one in the autopilot's Telling.cs: fuel needed, t; fuel there then, t; aim x, y, z; push felt, %; leak, t/s; miss, m;
    // 1 when the fuel is the booster's
    static void Ask(Vessel v, Transform hull, Systems s) {
        double[] a = seen == null ? null : seen(v);
        if (a == null || a.Length < Told)
            return;
        s.need = a[0];
        s.left = a[1];
        var aim = new Vector3d(a[2], a[3], a[4]);
        s.off = double.IsNaN(aim.x) || aim.magnitude < .5 ? double.NaN : Vector3d.Angle((Vector3d)hull.up, aim);
        s.felt = a[5];
        s.leak = a[6];
        s.miss = a[7];
        s.booster = a[8] > 0;
        s.weight = v.totalMass - (s.booster ? 0 : v.parts.Sum(p => Recorder.Fuel(p)) - s.left);
    }
    static void Plan(Vessel v, Systems s) {
        double[] d = drift == null ? null : drift(v);
        if (d == null || d.Length < 3)
            return;
        s.up = d[0];
        s.right = d[1];
        s.ahead = d[2];
    }
    // ---- engines
    /// The same engine as it was designed. Failure practice lowers a dead engine's own figures, so those can't say what it should give.
    ModuleEngines Design(Part p, ModuleEngines e, int i) {
        ModuleEngines d;
        if (!design.TryGetValue(e, out d)) {
            var all = p.partInfo == null || p.partInfo.partPrefab == null ? null : p.partInfo.partPrefab.FindModulesImplementing<ModuleEngines>();
            design[e] = d = all != null && i < all.Count ? all[i] : e;
        }
        return d;
    }
    /// Every engine; of several sets on one part, as Super Heavy's, only the one that burns. And how fast the exhaust leaves: of the
    /// engines that burn, or of all when none does.
    void Engines(Vessel v, Systems s) {
        double push = 0, flow = 0, litPush = 0, litFlow = 0, air = v.staticPressurekPa / 101.325;
        foreach (var p in v.parts) {
            var all = p.FindModulesImplementing<ModuleEngines>();
            for (int i = 0; i < all.Count; i++) {
                ModuleEngines e = all[i], d = Design(p, e, i);
                double f = d.maxThrust, used = f / Math.Max(1, d.atmosphereCurve.Evaluate(0));
                push += f;
                flow += used;
                if (e.EngineIgnited) {
                    litPush += f;
                    litFlow += used;
                }
                if (e.EngineIgnited || all.Count == 1)
                    Add(s, p, e, d, air);
            }
        }
        s.exhaust = litFlow > 0 ? litPush / litFlow * G0 : flow > 0 ? push / flow * G0 : double.NaN;
    }
    /// Out of fuel is no fault of the engine. One that failure practice broke has lost its own figures too.
    static bool Dry(ModuleEngines e, ModuleEngines d) { return e.flameout && e.maxThrust > .5 * d.maxThrust; }
    // KSP's throttle of an engine already holds its thrust limit
    static void Add(Systems s, Part p, ModuleEngines e, ModuleEngines d, double air) {
        double vacuum = Math.Max(1, d.atmosphereCurve.Evaluate(0)), here = Math.Max(0, d.atmosphereCurve.Evaluate((float)air)),
               ought = e.EngineIgnited && !Dry(e, d) ? d.maxThrust * here / vacuum * e.currentThrottle : 0;
        int n = d.thrustTransformMultipliers == null ? 0 : d.thrustTransformMultipliers.Count;
        if (n < 2 || e.thrustTransformMultipliers == null || e.thrustTransformMultipliers.Count != n) {
            s.engines.Add(new Engine { name = p.partInfo == null ? "engine" : p.partInfo.title, push = e.finalThrust, ought = ought });
            return;
        }
        double whole = d.thrustTransformMultipliers.Sum(x => (double)x);
        for (int k = 0; k < n; k++)
            s.engines.Add(new Engine { name = e.engineID + " nozzle " + (k + 1), push = e.finalThrust * e.thrustTransformMultipliers[k],
                                       ought = ought * d.thrustTransformMultipliers[k] / Math.Max(.01, whole) });
    }
}
}
