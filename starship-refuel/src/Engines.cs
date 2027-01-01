// Docking burns with one set of main engines and switches them off for the last stretch. This puts every engine back
// as it was before, so the ship can be flown by hand afterwards.
using System;
using System.Collections.Generic;
using System.Globalization;
#if !CHECK
using UnityEngine;
#endif

namespace StarshipRefuel
{
    /// Which engines were on before docking changed them, kept as text so that it survives a saved game.
    public static class Lit
    {
        public const string None = "none"; // written down, and nothing was on

        public static string Write(IList<string> names, IList<bool> on)
        {
            var o = new List<string>();
            for (int i = 0; i < names.Count; i++)
                if (on[i])
                    o.Add(names[i]);
            return o.Count == 0 ? None : string.Join(",", o.ToArray());
        }

        /// What each engine should be after docking. Nothing written down: docking changed nothing, all stay as they are.
        /// All were off before: the main ones go on, because with every engine off the throttle does nothing.
        /// An engine at zero throttle burns no fuel.
        public static bool[] After(string was, IList<string> names, IList<bool> on, IList<bool> main)
        {
            var o = new bool[names.Count];
            var set = new HashSet<string>((was ?? "").Split(','));
            bool known = false;
            foreach (string n in names)
                known |= set.Contains(n);
            for (int i = 0; i < o.Length; i++)
                o[i] = string.IsNullOrEmpty(was) ? on[i] : known ? set.Contains(names[i]) : on[i] || main[i];
            return o;
        }
    }

#if !CHECK
    public partial class Docker
    {
        string litWas = ""; // "": docking hasn't touched the engines
        readonly List<ModuleEngines> touched = new List<ModuleEngines>();

        static string Name(ModuleEngines e)
        {
            return e.part.flightID.ToString(CultureInfo.InvariantCulture) + ":" + e.part.Modules.IndexOf(e).ToString(CultureInfo.InvariantCulture);
        }

        /// Before the first change. The refueling ports keep it too, for a game saved in mid-docking.
        void Remember(List<ModuleEngines> all)
        {
            if (litWas != "")
                return;
            touched.Clear();
            touched.AddRange(all);
            litWas = Lit.Write(all.ConvertAll(e => Name(e)), all.ConvertAll(e => e.EngineIgnited));
            foreach (var q in v.FindPartModulesImplementing<ModuleRefuelPort>())
                q.lit = litWas;
        }

        /// After docking, however it ended. By then both ships may be one, so this goes by the engines and not by the ship.
        void Relight()
        {
            if (litWas == "")
                return;
            Restore(litWas, touched, main);
            if (v != null)
                foreach (var q in v.FindPartModulesImplementing<ModuleRefuelPort>())
                    q.lit = "";
            if (mine != null)
                foreach (var q in mine.part.FindModulesImplementing<ModuleRefuelPort>())
                    q.lit = "";
            litWas = "";
            touched.Clear();
        }

        static void Restore(string was, List<ModuleEngines> all, List<ModuleEngines> main)
        {
            all = all.FindAll(e => e != null && e.part != null && e.isEnabled);
            bool[] to = Lit.After(was, all.ConvertAll(e => Name(e)), all.ConvertAll(e => e.EngineIgnited), all.ConvertAll(e => main.Contains(e)));
            int on = 0;
            for (int i = 0; i < to.Length; i++)
            {
                if (to[i] && !all[i].EngineIgnited)
                    all[i].Activate();
                else if (!to[i] && all[i].EngineIgnited)
                    all[i].Shutdown();
                on += to[i] ? 1 : 0;
            }
            Log("engines put back: " + on + " of " + to.Length + " on, at zero throttle");
        }

        /// A game saved in mid-docking comes back with the engines as docking had them.
        static void Relight(Vessel w, List<ModuleRefuelPort> ports)
        {
            string was = "";
            foreach (var q in ports)
            {
                if (!string.IsNullOrEmpty(q.lit))
                    was = q.lit;
                q.lit = "";
            }
            if (was == "")
                return;
            FlightInputHandler.state.mainThrottle = 0;
            var all = w.FindPartModulesImplementing<ModuleEngines>();
            Restore(was, all, all.FindAll(e => e.staged));
        }
    }
#endif
}
