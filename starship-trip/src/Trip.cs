// The trip to the Moon and back in KSP. Route.cs plans and Guide.cs flies; this file reads the game, works the controls and draws
// the panel. It moves the ship only with its engines, which burn fuel as usual. Any flight key hands the ship back.
// Other plugins can find the static members of Trip by name: Offer, Begin, Stop, On, Title, Detail, Ended.
using System;
using System.Collections.Generic;
using System.Reflection;
using StarshipRefuel;
using UnityEngine;

namespace StarshipTrip
{
    public static class Trip
    {
        internal static Pilot me;

        public static bool On
        {
            get { return me != null && (me.on || me.route != null); }
        }

        public static string Title
        {
            get { return me != null ? me.Title() : ""; }
        }

        public static string Detail
        {
            get { return me != null ? me.Detail() : ""; }
        }

        /// How the last trip ended, "" while none has.
        public static string Ended = "";

        /// The words for a button, or null when there is nothing to offer.
        public static string Offer()
        {
            return me == null || On ? null : me.Offered();
        }

        /// Plans the trip and flies it, or carries on with one that was interrupted.
        public static void Begin()
        {
            if (Offer() != null)
                me.Look(true);
        }

        public static void Stop()
        {
            if (me != null)
                me.End("Trip stopped. The ship is yours.");
        }
    }

    /// Axes that don't turn. KSP's own turn with the planet near the ground, so everything is measured along the moon's orbit.
    class Axes
    {
        readonly V3 x, y, z;

        public Axes(CelestialBody moon, double t0)
        {
            V3 r = V(moon.orbit.getRelativePositionAtUT(t0).xzy), v = V(moon.orbit.getOrbitalVelocityAtUT(t0).xzy);
            x = r.Unit;
            z = V3.Cross(r, v).Unit;
            y = V3.Cross(z, x);
        }

        public static V3 V(Vector3d a)
        {
            return new V3(a.x, a.y, a.z);
        }

        public V3 In(Vector3d a)
        {
            V3 b = V(a);
            return new V3(V3.Dot(b, x), V3.Dot(b, y), V3.Dot(b, z));
        }

        public V3 Out(V3 a)
        {
            return x * a.x + y * a.y + z * a.z;
        }
    }

    /// The ship's engines, fuel and turning force.
    class Rig
    {
        const double G0 = 9.80665;
        public readonly Vessel v;
        const double Same = 1; // s of efficiency: engines this close to the best count as the same kind
        readonly List<ModuleEngines> main = new List<ModuleEngines>(), use = new List<ModuleEngines>();
        readonly List<ITorqueProvider> turners = new List<ITorqueProvider>();
        readonly PartModule swap; // the Moon lander's switch between Raptors and landing engines
        readonly int parts;
        public double thrust, exhaust = 3300; // kN, m/s

        public Rig(Vessel v)
        {
            this.v = v;
            parts = v.parts.Count;
            foreach (Part p in v.parts)
            {
                if (Raptor(p))
                    main.AddRange(p.FindModulesImplementing<ModuleEngines>());
                foreach (PartModule m in p.Modules)
                {
                    if (m is ITorqueProvider)
                        turners.Add((ITorqueProvider)m);
                    if (m.moduleName == "ModuleMoonThrust")
                        swap = m;
                }
            }
            Weigh();
        }

        public static bool Raptor(Part p)
        {
            return p.partInfo.name.StartsWith("Starship", StringComparison.Ordinal) && p.partInfo.name.Contains("raptor");
        }

        public bool Whole
        {
            get { return v != null && v.loaded && v.parts.Count == parts && main.Count > 0; }
        }

        static double Vacuum(ModuleEngines e)
        {
            return e.atmosphereCurve.Evaluate(0);
        }

        static bool Works(ModuleEngines e)
        {
            return e != null && e.isEnabled && e.maxThrust > 1 && !(e.EngineIgnited && e.flameout);
        }

        /// Which engines to burn. In space the vacuum Raptors alone: they get more speed out of each tonne, and the wheels turn the ship.
        /// Every engine in the air, where the ship needs the sea-level ones to steer, and when a vacuum engine is out, because then the
        /// push is off to one side and only the sea-level engines can swivel against that.
        void Choose()
        {
            double best = 0;
            foreach (ModuleEngines e in main)
                best = e == null ? best : Math.Max(best, Vacuum(e));
            bool all = v.atmDensity > 0;
            foreach (ModuleEngines e in main)
                all |= e == null || Vacuum(e) > best - Same && !Works(e);
            use.Clear();
            foreach (ModuleEngines e in main)
                if (Works(e) && (all || Vacuum(e) > best - Same))
                    use.Add(e);
        }

        /// The push of the engines it burns.
        public void Weigh()
        {
            Choose();
            double push = 0, flow = 0;
            foreach (ModuleEngines e in use)
            {
                double f = e.maxThrust * e.thrustPercentage / 100;
                push += f;
                flow += f / (Vacuum(e) * G0);
            }
            thrust = push;
            if (flow > 0)
                exhaust = push / flow;
        }

        /// t the engines can use.
        public double Fuel()
        {
            double t = 0;
            foreach (Part p in v.parts)
                foreach (PartResource r in p.Resources)
                    if (r.flowState && (r.resourceName == "LiquidFuel" || r.resourceName == "Oxidizer"))
                        t += r.amount * r.info.density;
            return t;
        }

        /// The turning force, kN m, about the ship's right, nose and back. The thrusters count when they are on.
        public Vector3 Torque()
        {
            Vector3 sum = Vector3.zero, a, b;
            bool thrusters = v.ActionGroups[KSPActionGroup.RCS];
            foreach (ITorqueProvider t in turners)
            {
                if (t is ModuleRCS && !thrusters)
                    continue;
                t.GetPotentialTorque(out a, out b);
                sum += new Vector3(Most(a.x, b.x), Most(a.y, b.y), Most(a.z, b.z));
            }
            return sum;
        }

        static float Most(float a, float b)
        {
            return Mathf.Max(Mathf.Abs(a), Mathf.Abs(b));
        }

        /// Lights the engines it burns and shuts the others down. An engine at zero throttle burns nothing.
        public void Light()
        {
            if (swap != null && swap.Fields["on"] != null && (bool)swap.Fields.GetValue("on"))
                swap.Events["Swap"].Invoke();
            foreach (ModuleEngines e in main)
            {
                if (!Works(e) || use.Contains(e) == e.EngineIgnited) // a dead one is left alone: shut down, it would look well again
                    continue;
                if (use.Contains(e))
                    e.Activate();
                else
                    e.Shutdown();
            }
        }

        /// Hands the ship back with every Raptor ready, as it always did.
        public void Ready()
        {
            foreach (ModuleEngines e in main)
                if (Works(e) && !e.EngineIgnited)
                    e.Activate();
        }
    }

    /// The other autopilots, looked up by name because they are separate plugins that may be missing.
    static class Others
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static readonly Dictionary<string, Type> found = new Dictionary<string, Type>();

        static Type Find(string name)
        {
            Type t;
            if (found.TryGetValue(name, out t))
                return t;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                t = t ?? a.GetType(name);
            return found[name] = t;
        }

        /// A static or instance value as true or false; or is the answer when it isn't there.
        static bool Is(string type, string member, bool or)
        {
            Type t = Find(type);
            if (t == null)
                return or;
            FieldInfo f = t.GetField(member, Any);
            PropertyInfo p = f == null ? t.GetProperty(member, Any) : null;
            object x = f != null && f.IsStatic ? f.GetValue(null) : p != null && p.GetGetMethod(true).IsStatic ? p.GetValue(null, null) : null;
            return x is bool ? (bool)x : or;
        }

        static UnityEngine.Object hud;

        /// Hands the ship, in orbit, to the Starship autopilot's "Fly home". false: it isn't there.
        public static bool FlyHome()
        {
            Type t = Find("StarshipAutopilot.Hud");
            MethodInfo m = t == null ? null : t.GetMethod("FlyHome", Any, null, Type.EmptyTypes, null);
            object h = m == null ? null : UnityEngine.Object.FindObjectOfType(t);
            if (h != null)
                m.Invoke(h, null);
            return h != null;
        }

        /// Whether "Fly home" is there to hand the ship to.
        public static bool CanFlyHome
        {
            get
            {
                Type t = Find("StarshipAutopilot.Hud");
                return t != null && t.GetMethod("FlyHome", Any, null, Type.EmptyTypes, null) != null;
            }
        }

        /// The Starship autopilot takes the ship by itself when it falls into the air with its switch on. Not during the dips.
        public static void Quiet()
        {
            Type t = Find("StarshipAutopilot.Hud");
            FieldInfo f = t == null ? null : t.GetField("ShipAuto", Any);
            if (f != null && f.IsStatic && f.FieldType == typeof(bool))
                f.SetValue(null, false);
        }

        /// Whether the Starship autopilot is flying home.
        static bool FlyingHome()
        {
            Type t = Find("StarshipAutopilot.Hud"), u = Find("StarshipAutopilot.ShipPilot");
            FieldInfo f = t == null ? null : t.GetField("pilot", Any), g = u == null ? null : u.GetField("on", Any);
            PropertyInfo p = u == null ? null : u.GetProperty("GoingHome", Any);
            if (f == null || g == null || p == null)
                return false;
            if (hud == null)
                hud = UnityEngine.Object.FindObjectOfType(t);
            object pilot = hud == null ? null : f.GetValue(hud);
            return pilot != null && (bool)g.GetValue(pilot) && (bool)p.GetValue(pilot, null);
        }

        /// Which one is flying, or null.
        public static string Busy()
        {
            if (FlyingHome())
                return "Fly home";
            if (Is("StarshipRefuel.Docking", "On", false))
                return "Docking";
            return Is("StarshipMoon.Landing", "On", false) ? "The automatic landing" : null;
        }

        /// The Starship display's "Auto time warp" switch. Without the display the waits are skipped.
        public static bool AutoWarp
        {
            get { return Is("StarshipAutopilot.Hud", "AutoWarp", true); }
        }
    }
}
