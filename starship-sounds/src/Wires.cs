// The names this plugin reads in the other plugins, looked up when the game runs, so that none of them needs another to load.
// No KSP in here: SoundsTest.cs runs the same search on the real plugins.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace StarshipSounds
{
    public class Wires
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly string[] Needed =
        {
            "StarshipAutopilot.Hud: pilot b home keep",
            "StarshipAutopilot.ShipPilot: v on order now hold computer GoingHome",
            "StarshipAutopilot.ShipOrder: step wait tooHeavy",
            "StarshipAutopilot.Flight: height prop",
            "StarshipAutopilot.ModuleShipCatch: caught",
            "StarshipAutopilot.FlightComputer: warning",
            "StarshipAutopilot.ModuleBoosterReturn: Alone flying lost fuel need SepIn g",
            "StarshipAutopilot.Guide: phase",
        };
        static readonly string[] Extra =
        {
            "StarshipRefuel.Docking: On Title Leaving me",
            "StarshipRefuel.Docker: parkMode",
            "StarshipTrip.Trip: On Title",
            "StarshipMoon.Landing: On Title me",
            "StarshipMoon.Pilot: rig",
            "StarshipMoon.Rig: Above Feet",
        };

        static readonly string[] Newer = // since hud-32
        {
            "StarshipAutopilot.ShipPilot: dumping guide",
            "ShipPilot.dumping: On",
            "StarshipAutopilot.ShipGuide: ret",
            "StarshipAutopilot.Home: way",
        };

        readonly Dictionary<string, MemberInfo> found = new Dictionary<string, MemberInfo>();
        readonly Dictionary<string, Type> types = new Dictionary<string, Type>();
        public readonly List<string> missing = new List<string>(); // without these there are no sounds from the autopilot
        public readonly List<string> without = new List<string>(); // plugins that aren't there, or don't fit: left out
        public readonly List<string> older = new List<string>(); // what an older autopilot doesn't have yet: no lines about it

        public Wires(Func<string, Type> find)
        {
            foreach (string s in Needed)
                Look(find, s, missing);
            foreach (string s in Extra)
                Look(find, s, without);
            foreach (string s in Newer)
                Look(find, s, older);
        }

        // the class that only the plugin itself has, for each of them
        static readonly string[] Owners = { "StarshipAutopilot.Hud", "StarshipRefuel.Docking", "StarshipTrip.Trip", "StarshipMoon.Landing" };

        /// The type in the plugin that owns it. The fuel gauge and the Moon trip have copies of the autopilot's classes built in, under
        /// the same names: those belong to other objects, and reading the real ones with them fails.
        public static Type In(IEnumerable<Assembly> all, string name)
        {
            string owner = Array.Find(Owners, o => o.StartsWith(name.Substring(0, name.LastIndexOf('.') + 1)));
            foreach (Assembly a in all)
                if (owner != null && a.GetType(owner, false) != null)
                    return a.GetType(name, false);
            return null;
        }

        /// The type of what a name gives, for the test. Null when it isn't there.
        public Type Gives(string name)
        {
            MemberInfo m;
            if (!found.TryGetValue(name, out m))
                return null;
            return m is FieldInfo ? ((FieldInfo)m).FieldType : m is PropertyInfo ? ((PropertyInfo)m).PropertyType : ((MethodInfo)m).ReturnType;
        }

        void Look(Func<string, Type> find, string line, List<string> gaps)
        {
            string[] parts = line.Split(new[] { ": " }, StringSplitOptions.None);
            string kind = parts[0].Substring(parts[0].LastIndexOf('.') + 1);
            if (kind == "Pilot")
                kind = "MoonPilot";
            Type t = find(parts[0]) ?? Gives(parts[0]);
            if (t == null)
            {
                gaps.Add(parts[0]);
                return;
            }
            types[kind] = t;
            foreach (string name in parts[1].Split(' '))
            {
                MemberInfo m = (MemberInfo)t.GetField(name, Any) ?? t.GetProperty(name, Any) ?? (MemberInfo)t.GetMethod(name, Any);
                if (m == null)
                    gaps.Add(parts[0] + "." + name);
                else
                    found[kind + "." + name] = m;
            }
        }

        public Type Kind(string kind)
        {
            Type t;
            return types.TryGetValue(kind, out t) ? t : null;
        }

        public bool Has(string name)
        {
            return found.ContainsKey(name);
        }

        /// The value of a field or property, or what a method gives back. Null when the name or the thing isn't there.
        public object Get(string name, object of, params object[] with)
        {
            MemberInfo m;
            if (!found.TryGetValue(name, out m))
                return null;
            var f = m as FieldInfo;
            if (f != null)
                return of == null && !f.IsStatic ? null : f.GetValue(of);
            var call = m as MethodInfo ?? ((PropertyInfo)m).GetGetMethod(true);
            return of == null && !call.IsStatic ? null : call.Invoke(of, with);
        }

        public bool Is(string name, object of)
        {
            return Equals(Get(name, of), true);
        }

        public double Num(string name, object of, double none)
        {
            object x = Get(name, of);
            return x == null ? none : Convert.ToDouble(x);
        }

        public string Text(string name, object of)
        {
            object x = Get(name, of);
            return x == null ? "" : x.ToString();
        }
    }
}
