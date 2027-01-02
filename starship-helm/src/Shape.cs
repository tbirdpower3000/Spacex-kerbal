// How much a planet is flattened by its own spin, for the sums about the time to come. In plain KSP every planet is a ball and this is 0. In a
// game with the mod Principia the real Earth has its true shape, which turns a low orbit by several degrees a day, and nothing tells other mods
// where a ship will be: each autopilot works that out itself (Home.cs, Meet.cs, Launch.cs).
// The Moon's and the Sun's pull is left out here: it moves a low orbit round the real Earth by about 40 m in 12 hours, the shape by 850 km.
// The Moon trip needs them, and has them in starship-trip/src/Heavens.cs.
using System;
using UnityEngine;

namespace StarshipHelm
{
    public static class Shape
    {
        const double EarthJ2 = 1.08262668e-3, EarthRadius = 6378136.3; // as Principia has them, from the EGM2008 model
        static bool asked, real;

        /// Principia is in this game.
        static bool Principia
        {
            get
            {
                if (asked)
                    return real;
                asked = true;
                foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                    real |= a.assembly.GetName().Name == "principia.ksp_plugin_adapter";
                return real;
            }
        }

        /// 1.5 J2 mu R2 of this body, m5/s2. 0: a ball.
        public static double Of(CelestialBody b)
        {
            bool earth = Math.Abs(b.Radius / 6.371e6 - 1) < .01 && Math.Abs(b.gravParameter / 3.986e14 - 1) < .01;
            if (!earth || !Principia)
                return 0;
            Debug.Log("[Starship] planning with the shape of the real Earth, as Principia has it: " + b.name);
            return 1.5 * EarthJ2 * b.gravParameter * EarthRadius * EarthRadius;
        }
    }
}
