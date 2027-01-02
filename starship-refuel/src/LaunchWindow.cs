// The launch window in KSP. Launch.cs does the sums; this file reads the game. The HUD looks these members up by name: Offer, Detail, Launch, Skip, Plane.
using System; using System.IO; using System.Globalization; using UnityEngine;
namespace StarshipRefuel
{
    public static class LaunchWindow
    {
        internal static Watcher me;
        /// One line for the pad, or null when there is no ship in orbit to launch towards.
        public static string Offer() { try { return me == null ? null : me.Line(); } catch (Exception e) { Watcher.Oops(e); return null; } }
        public static string Detail { get { try { return me == null ? "" : me.More(); } catch (Exception e) { Watcher.Oops(e); return ""; } } }
        /// Universal time of the best launch, NaN when there is none.
        public static double Launch { get { return me == null || !me.Shown ? double.NaN : me.at; } }
        /// Warps to 45 s before the window, as every skipped wait does.
        public static void Skip() { if (me != null && me.Shown && me.at > Planetarium.GetUniversalTime() + 60) TimeWarp.fetch.WarpTo(me.at - 45); }
        /// The plane to climb in: x, y, z at right angles to it, in the game's axes at this moment. Null when no window is being used.
        public static double[] Plane() { try { return me == null ? null : me.Normal(); } catch (Exception e) { Watcher.Oops(e); return null; } }
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Watcher : MonoBehaviour
    {
        // On the real Earth the engines stop at 160 km; the climb ends half a turn later, with the burn that makes the orbit round
        static bool Round(Vessel v)
        {
            return v.orbit.PeR > v.mainBody.Radius + v.mainBody.atmosphereDepth && v.orbit.ApR - v.orbit.PeR < 12000;
        }
        internal double at = double.NaN; Vessel target, ship; Launch plan; V3 parts; double due, heading; bool onPad, climbing, following; double left, lat, lon, quiet; static bool said;
        static V3 V(Vector3d a) { return new V3(a.x, a.y, a.z); }
        internal static void Oops(Exception e) { if (!said) { said = true; Debug.LogWarning("[StarshipRefuel] launch window: " + e); } }
        public void Awake() { LaunchWindow.me = this; } public void OnDestroy() { if (LaunchWindow.me == this) LaunchWindow.me = null; }
        static bool Resting(Vessel v) { return v.situation == Vessel.Situations.PRELAUNCH || v.situation == Vessel.Situations.LANDED; }
        internal bool Shown { get { return onPad && target != null && plan != null && plan.found; } }

        static void At(Vessel w, double t, out V3 r, out V3 u) { r = V(w.orbit.getRelativePositionAtUT(t).xzy); u = V(w.orbit.getOrbitalVelocityAtUT(t).xzy); }
        // The target when the ship is to lift off. With Principia its orbit has turned by then, which KSP's own orbit doesn't know
        void AtDue(out V3 r, out V3 u)
        {
            double now = Planetarium.GetUniversalTime();
            bool flat = plan != null && plan.bulge.much > 0;
            At(target, flat ? now : due, out r, out u);
            if (flat)
                Drift.Ahead(plan.mu, plan.bulge, ref r, ref u, due - now);
        }
        // KSP's axes turn with the planet near the ground, so the plane is kept as parts along the target's own orbit
        void Keep(V3 n) { V3 r, u; AtDue(out r, out u); V3 a = r.Unit, h = V3.Cross(r, u).Unit, b = V3.Cross(h, a); parts = new V3(V3.Dot(n, a), V3.Dot(n, h), V3.Dot(n, b)); }
        V3 Back() { V3 r, u; AtDue(out r, out u); V3 a = r.Unit, h = V3.Cross(r, u).Unit, b = V3.Cross(h, a); return (a * parts.x + h * parts.y + b * parts.z).Unit; }
        internal double[] Normal() { if (!(Shown || following) || target == null) return null; V3 n = Back(); return new[] { n.x, n.y, n.z }; }

        void Work(Vessel v, Vessel w, double now)
        {
            CelestialBody b = v.mainBody; V3 r, u, spin = V(b.angularVelocity), pad = V(v.CoMD - b.position); At(w, now, out r, out u); double height, lag; Climbs(b, out height, out lag);
            var l = new Launch {
                mu = b.gravParameter, height = height, lag = lag, axis = spin.Unit, spin = spin.Mag, bulge = new Oblate(StarshipHelm.Shape.Of(b),
                V((Vector3d)b.bodyTransform.up)) }; if (!l.Find(pad, r, u, 60, 4)) { plan = null; at = double.NaN; return; }
            plan = l; target = w; at = now + l.wait; due = at; heading = l.Heading(pad, V((Vector3d)b.transform.up)); Keep(l.plane);
            Debug.Log("[StarshipRefuel] launch window for " + w.GetDisplayName() + ": in " + (l.wait / 60).ToString("F1") + " min, heading " + heading.ToString("F1") + ", planes " + (l.miss * 57.3).ToString("F2") + " deg apart, target " + (l.phase * 57.3).ToString("F1") + " deg ahead, lag " + (lag * 57.3).ToString("F1") + " deg");
        }
        float next; string line = "", more = "";
        public void Update()
        {
            if (Time.time < next) return; next = Time.time + .5f; try { Look(); } catch (Exception e) { Oops(e); }
        }
        void Look()
        {
            Vessel v = FlightGlobals.ActiveVessel; if (v == null || v.mainBody == null || v.packed && !Resting(v)) return; double now = Planetarium.GetUniversalTime(); if (v != ship) { ship = v; onPad = climbing = following = false; plan = null; target = null; }
            if (Resting(v))
            {
                climbing = following = false; onPad = v.mainBody.atmosphere && v.mainBody.angularVelocity.magnitude > 0; lat = v.latitude; lon = v.longitude; left = now; if (!onPad) return;
                Vessel w = Docker.Find(v, true); if (w == null) { target = null; plan = null; at = double.NaN; return; } if (w != target || plan == null || now > at + 20) Work(v, w, now);
                if (Shown) Words(now); return;
            }
            if (onPad)
            {   // just lifted off: follow the target's plane only when this was its window
                following = Shown && Math.Abs(now - at) < 90; if (following) { V3 r, u; At(target, now, out r, out u); due = now; Keep(V3.Cross(r, u).Off(V(v.CoMD - v.mainBody.position).Unit).Unit); Debug.Log("[StarshipRefuel] lifted off " + (now - at).ToString("F0") + " s from the window"); }
                onPad = false; climbing = true; left = now; quiet = 0;
            }
            if (climbing)
            {   // measure this climb, so the next window fits this ship better
                if (now - left > 4500 || v.mainBody != ship.mainBody) { climbing = false; following = false; return; }
                bool up = v.situation == Vessel.Situations.ORBITING && Round(v) && v.ctrlState.mainThrottle < .01f; quiet = up ? quiet + .5 : 0; if (quiet < 4) return; climbing = following = false; Learn(v, now);
            }
        }
        void Words(double now)
        {
            double s = at - now; line = s > 0 ? "Launch in " + Long(s) + " for " + target.GetDisplayName() : "Launch now for " + target.GetDisplayName();
            more = "Heading " + heading.ToString("F0") + " deg, planes " + (plan.miss * 57.3).ToString("F1") + " deg apart. Docking then needs roughly " + Math.Max(20, (plan.cost - plan.wait * StarshipRefuel.Launch.PerSecond)).ToString("F0") + " m/s.";
        }
        internal string Line() { return Shown ? line : null; } internal string More() { return Shown ? more : ""; }
        static string Long(double s) { int t = (int)s; return t < 60 ? t + " s" : t < 3600 ? t / 60 + " min " + (t % 60).ToString("00") + " s" : t / 3600 + " h " + (t / 60 % 60).ToString("00") + " min"; }

        // ---- how the climb goes: the height it ends at and how far behind the pad's direction the ship is then
        static string Path { get { return KSPUtil.ApplicationRootPath + "GameData/StarshipRefuel/PluginData/climbs.txt"; } }
        // climbs measured before hud-27 don't count on the real Earth
        static string Name(CelestialBody b) { return b.Radius > 3e6 ? b.name + "-low" : b.name; }
        static void Climbs(CelestialBody b, out double height, out double lag)
        {   // the autopilot's own height; measured in two flights on Kerbin, and in its simulator for the real Earth
            // the Earth's was 19 before hud-27's low climb, which gains 1.1 degrees on the way up
            height = b.Radius + 1.45 * b.atmosphereDepth; lag = (b.Radius > 3e6 ? 17.9 : 27.5) / 57.29578;
            try { if (File.Exists(Path)) foreach (string l in File.ReadAllLines(Path)) { var p = l.Split(' '); double h, g; if (p.Length == 3 && p[0] == Name(b) && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out h) && double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out g)) { height = b.Radius + h; lag = g / 57.29578; } } } catch (Exception e) { Oops(e); }
        }
        void Learn(Vessel v, double now)
        {
            CelestialBody b = v.mainBody; V3 r = V(v.CoMD - b.position), u = V(v.obt_velocity), h = V3.Cross(r, u).Unit, spin = V(b.angularVelocity), pad = V(b.GetWorldSurfacePosition(lat, lon, 0) - b.position).Turn(spin, -spin.Mag * (now - left)).Off(h).Unit, q = r.Unit;
            double an = Math.Atan2(V3.Dot(V3.Cross(pad, q), h), V3.Dot(pad, q)); if (an < 0) an += 2 * Math.PI; double a = v.orbit.semiMajorAxis, lag = Math.Sqrt(b.gravParameter / (a * a * a)) * (now - left) - an; lag = Math.Atan2(Math.Sin(lag), Math.Cos(lag)); double top = a - b.Radius, was, old; Climbs(b, out was, out old); was -= b.Radius;
            Debug.Log("[StarshipRefuel] climb measured: " + (now - left).ToString("F0") + " s, orbit " + (top / 1000).ToString("F1") + " km, lag " + (lag * 57.3).ToString("F2") + " deg"); if (Math.Abs(lag - old) * 57.3 > 15 || Math.Abs(top - was) > .15 * was) return;      // flown some other way: don't learn from it
            string l = Name(b) + " " + ((top + was) / 2).ToString("F0", CultureInfo.InvariantCulture) + " " + ((lag + old) / 2 * 57.29578).ToString("F3", CultureInfo.InvariantCulture); string all = l + "\n"; if (File.Exists(Path)) foreach (string k in File.ReadAllLines(Path)) if (k.Trim() != "" && !k.StartsWith(Name(b) + " ")) all += k + "\n"; Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)); File.WriteAllText(Path, all);
        }
    }
}
