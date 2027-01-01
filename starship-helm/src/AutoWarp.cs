// The one switch for time warp: the flight display's "Auto time warp" (starship-mod/src/autopilot/Hud.cs), read and set by name because
// the display is another plugin and may be missing. Without it each system has its own switch, which starts on.
using System;
using System.Reflection;
using UnityEngine;

namespace StarshipHelm
{
    static class AutoWarp
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static Type type;
        static UnityEngine.Object hud;
        static FieldInfo panel, warp;
        static MethodInfo set;
        static float looked = -9;
        static bool own = true;

        /// Finds the display of this flight. Once a second at most, because looking through the game is slow.
        static bool Found()
        {
            if (hud != null)
                return true;
            float now = Time.realtimeSinceStartup;
            if (now < looked + 1 && now >= looked)
                return false;
            looked = now;
            if (type == null)
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                    type = type ?? a.GetType("StarshipAutopilot.Hud");
            if (type == null)
                return false;
            panel = type.GetField("p", Any);
            warp = panel == null ? null : panel.FieldType.GetField("warp", Any);
            set = type.GetMethod("SetWarp", Any, null, new[] { typeof(bool) }, null);
            hud = warp == null || set == null ? null : UnityEngine.Object.FindObjectOfType(type);
            return hud != null;
        }

        public static bool On
        {
            get { return Found() ? (bool)warp.GetValue(panel.GetValue(hud)) : own; }
            set
            {
                own = value;
                if (Found())
                    set.Invoke(hud, new object[] { value });
            }
        }
    }
}
