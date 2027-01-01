// What the HUD uses of the docking plugin (StarshipRefuel), found by name so that it also works without it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using KSP.UI.Screens;
namespace StarshipAutopilot
{
    /// Automatic docking lives in another plugin, StarshipRefuel. Looked up by name, so the HUD works the same without it.
    static class Dock
    {
        static bool looked;
        static Func<string> offer, title, detail;
        static Func<bool> on;
        static Action begin, stop;
        // backing away after undocking, since refuel-17: without these four an older plugin still docks
        static Func<bool> away, leaving;
        static Func<string> near;
        static Func<Vector3d, double, double> room;
        static void Fresh(Type t)
        {
            away = Get<Func<bool>>(t, "Away");
            leaving = Get<Func<bool>>(t, "Leaving");
            near = Get<Func<string>>(t, "Near");
            var m = t.GetMethod("Room", new[] { typeof(Vector3d), typeof(double) });
            var kind = typeof(Func<Vector3d, double, double>);
            if (m != null)
                room = Delegate.CreateDelegate(kind, m, false) as Func<Vector3d, double, double>;
        }
        public static bool CanLeave
        {
            get {
                return Find() && away != null && leaving != null && near != null;
            }
        }
        public static bool Leaving
        {
            get {
                return CanLeave && Try(leaving);
            }
        }
        public static string Near
        {
            get {
                return CanLeave ? Try(near) : null;
            }
        }
        /// Starts backing away from a ship that is too close. False: it can't, or needn't.
        public static bool Away()
        {
            return CanLeave && Try(away);
        }
        /// The smallest gap to any other ship in the next so many seconds, m, after a change of speed now.
        public static double Room(Vector3d dv, double seconds)
        {
            return CanLeave && room != null ? Try(() => room(dv, seconds)) : 1e9;
        }
        static T Get<T>(Type t, string n)
            where T : class
        {
            var m = t.GetMethod(n, Type.EmptyTypes) ?? (t.GetProperty(n) != null ? t.GetProperty(n).GetGetMethod() : null);
            if (m != null)
                return Delegate.CreateDelegate(typeof(T), m, false) as T;
            var f = t.GetField(n);
            if (f == null)
                return null;
            if (typeof(T) == typeof(Func<bool>))
                return (T)(object)(Func<bool>)(() => (bool)f.GetValue(null));
            if (typeof(T) == typeof(Func<string>))
                return (T)(object)(Func<string>)(() => (string)f.GetValue(null));
            return null;
        }
        static bool Find()
        {
            if (!looked)
            {
                looked = true;
                foreach (var a in AssemblyLoader.loadedAssemblies)
                {
                    var t = a.assembly.GetType("StarshipRefuel.Docking", false);
                    if (t == null)
                        continue;
                    offer = Get<Func<string>>(t, "Offer");
                    title = Get<Func<string>>(t, "Title");
                    detail = Get<Func<string>>(t, "Detail");
                    on = Get<Func<bool>>(t, "On");
                    begin = Get<Action>(t, "Begin");
                    stop = Get<Action>(t, "Stop");
                    Fresh(t);
                    U.Log("docking " + (Ready ? "found" : "found, but it doesn't fit this HUD"));
                    break;
                }
            }
            return Ready;
        }
        static bool Ready
        {
            get {
                return offer != null && title != null && detail != null && on != null && begin != null && stop != null;
            }
        }
        static T Try<T>(Func<T> f)
        {
            try
            {
                return f();
            }
            catch (Exception e)
            {
                U.Log("docking: " + e.Message);
                offer = null;
                return default(T);
            }
        } // if it breaks, leave it out for the rest of the game
        public static bool On
        {
            get {
                return Find() && Try(on);
            }
        }
        public static string Offer
        {
            get {
                return Find() ? Try(offer) : null;
            }
        }
        public static string Title
        {
            get {
                return Find() ? Try(title) ?? "" : "";
            }
        }
        public static string Detail
        {
            get {
                return Find() ? Try(detail) ?? "" : "";
            }
        }
        public static void Begin()
        {
            if (Find())
                Try(() =>
                    {
                        begin();
                        return 0;
                    });
        }
        public static void Stop()
        {
            if (Find())
                Try(() =>
                    {
                        stop();
                        return 0;
                    });
        }
    }
    /// The launch window to a ship in orbit, also worked out by StarshipRefuel. Nothing shows without it or without a target.
    static class Window
    {
        static bool looked;
        static Func<string> offer, detail;
        static Func<double> launch;
        static Func<double[]> plane;
        static Action skip;

        static T Get<T>(Type t, string n)
            where T : class
        {
            var p = t.GetProperty(n);
            var m = p != null ? p.GetGetMethod() : t.GetMethod(n, Type.EmptyTypes);
            return m == null ? null : Delegate.CreateDelegate(typeof(T), m, false) as T;
        }

        static bool Find()
        {
            if (!looked)
            {
                looked = true;
                foreach (var a in AssemblyLoader.loadedAssemblies)
                {
                    var t = a.assembly.GetType("StarshipRefuel.LaunchWindow", false);
                    if (t == null)
                        continue;
                    offer = Get<Func<string>>(t, "Offer");
                    detail = Get<Func<string>>(t, "Detail");
                    launch = Get<Func<double>>(t, "Launch");
                    plane = Get<Func<double[]>>(t, "Plane");
                    skip = Get<Action>(t, "Skip");
                    U.Log("launch windows " + (Ready ? "found" : "found, but they don't fit this HUD"));
                    break;
                }
            }
            return Ready;
        }

        static bool Ready
        {
            get {
                return offer != null && detail != null && launch != null && plane != null && skip != null;
            }
        }

        // if it breaks, leave it out for the rest of the game
        static T Try<T>(Func<T> f, T none)
        {
            try
            {
                return Find() ? f() : none;
            }
            catch (Exception e)
            {
                U.Log("launch windows: " + e.Message);
                offer = null;
                return none;
            }
        }

        public static string Offer
        {
            get {
                return Try(() => offer(), null) ?? "";
            }
        }
        public static string Detail
        {
            get {
                return Try(() => detail(), null) ?? "";
            }
        }
        public static double Launch
        {
            get {
                return Try(() => launch(), double.NaN);
            }
        }
        public static void Skip()
        {
            Try(
                () =>
                {
                    skip();
                    return 0;
                },
                0);
        }

        public static V3 Plane()
        {
            double[] n = Try(() => plane(), null);
            if (n == null || n.Length != 3)
                return new V3(0, 0, 0);
            var p = new V3(n[0], n[1], n[2]);
            return p.Mag > .9 && p.Mag < 1.1 ? p : new V3(0, 0, 0);
        }
    }
}
