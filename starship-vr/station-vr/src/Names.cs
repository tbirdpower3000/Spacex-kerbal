// Other mods, found by name when the game runs. None of them has to be there, and nothing here has to be rebuilt when they change.
using System; using System.Reflection; using UnityEngine;
namespace StationVR
{
    static class Names
    {
        const BindingFlags S = BindingFlags.Public | BindingFlags.Static, I = BindingFlags.Public | BindingFlags.Instance;
        public static Type Find(string n) { foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) { Type t = a.GetType(n, false); if (t != null) return t; } return null; }
        public static T Call<T>(Type t, string n, params Type[] a) where T : class { MethodInfo m = t == null ? null : t.GetMethod(n, S, null, a, null); return m == null ? null : Delegate.CreateDelegate(typeof(T), m, false) as T; }
        public static Func<T> Value<T>(Type t, string n) { PropertyInfo p = t == null ? null : t.GetProperty(n, S); MethodInfo m = p == null ? null : p.GetGetMethod(); return m == null ? null : Delegate.CreateDelegate(typeof(Func<T>), m, false) as Func<T>; }
        public static Func<T> Value<T>(object o, string n) { PropertyInfo p = o == null ? null : o.GetType().GetProperty(n, I); MethodInfo m = p == null ? null : p.GetGetMethod(); return m == null ? null : Delegate.CreateDelegate(typeof(Func<T>), o, m, false) as Func<T>; }
        public static object Member(object o, string n) { if (o == null) return null; FieldInfo f = o.GetType().GetField(n, I); if (f != null) return f.GetValue(o); PropertyInfo p = o.GetType().GetProperty(n, I); return p == null ? null : p.GetValue(o, null); }
    }
    /// KerbalVR (0.9.4.5) and SteamVR: is the headset on, where are the hands, what do the sticks say
    class Headset
    {
        public readonly string missing; readonly Func<bool> running; readonly Action<string, bool> set; readonly PropertyInfo system; readonly Type steam, haptics; Func<Vector2> move, look; Func<bool> jump, sprint; bool asked; object right; Func<Vector3> tip; MethodInfo buzz;
        public Headset()
        {
            Type core = Names.Find("KerbalVR.Core"), inter = Names.Find("KerbalVR.InteractionSystem"); steam = Names.Find("Valve.VR.SteamVR_Input"); haptics = Names.Find("KerbalVR.HapticUtils"); running = Names.Value<bool>(core, "IsVrRunning"); set = Names.Call<Action<string, bool>>(core, "SetActionSetActive", typeof(string), typeof(bool)); system = inter == null ? null : inter.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            missing = core == null ? "KerbalVR" : running == null ? "IsVrRunning" : set == null ? "SetActionSetActive" : system == null ? "InteractionSystem" : steam == null ? "SteamVR_Input" : null;
        }
        public bool On { get { return running(); } }
        public void Sticks(bool walking, bool spacewalk) { set("EVA", walking || spacewalk); set("flight", !walking); }
        object Act(string kind, string n) { MethodInfo m = steam.GetMethod(kind, BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(bool) }, null); return m == null ? null : m.Invoke(null, new object[] { n, false }); }
        void Ask() { if (asked) return; asked = true; move = Names.Value<Vector2>(Act("GetVector2Action", "MoveStick"), "axis"); look = Names.Value<Vector2>(Act("GetVector2Action", "LookStick"), "axis"); jump = Names.Value<bool>(Act("GetBooleanAction", "Jump"), "stateDown"); sprint = Names.Value<bool>(Act("GetBooleanAction", "Sprint"), "stateDown"); Plugin.Log("sticks: move " + (move != null) + ", look " + (look != null) + ", jump " + (jump != null) + ", sprint " + (sprint != null)); }
        public Vector2 Move { get { Ask(); return move == null ? Vector2.zero : move(); } } public Vector2 Look { get { Ask(); return look == null ? Vector2.zero : look(); } } public bool Jump { get { Ask(); return jump != null && jump(); } } public bool Sprint { get { Ask(); return sprint != null && sprint(); } }
        /// false while there are no hands
        public bool Hands(out Transform hand, out Vector3 finger)
        {
            hand = null; finger = Vector3.zero; object i = system.GetValue(null, null); object l = Names.Member(i, "LeftHand"), r = Names.Member(i, "RightHand"); Component a = l as Component, b = r as Component; if (a == null || b == null) return false;
            if (!ReferenceEquals(r, right) || tip == null) { right = r; tip = Names.Value<Vector3>(r, "FingertipPosition"); } if (tip == null) return false; hand = a.transform; finger = tip(); return true;
        }
        public void Buzz() { try { object h = Names.Member(right, "handType"); if (haptics == null || h == null) return; if (buzz == null) buzz = haptics.GetMethod("Light", new[] { h.GetType() }); if (buzz != null) buzz.Invoke(null, new[] { h }); } catch (Exception) { haptics_off = true; } } bool haptics_off; public bool NoBuzz { get { return haptics_off; } }
    }
    /// automatic docking (StarshipRefuel)
    class Docking
    {
        public readonly Func<bool> On; public readonly Func<string> Title, Detail, Offer; public readonly Action Begin, Stop; public bool There { get { return On != null && Title != null && Detail != null && Offer != null && Begin != null && Stop != null; } }
        public Docking() { Type t = Names.Find("StarshipRefuel.Docking"); On = Names.Value<bool>(t, "On"); Title = Names.Value<string>(t, "Title"); Detail = Names.Value<string>(t, "Detail"); Offer = Names.Call<Func<string>>(t, "Offer"); Begin = Names.Call<Action>(t, "Begin"); Stop = Names.Call<Action>(t, "Stop"); }
    }
    /// rooms to walk in: the station's (StationInside) or Starship's cabin (StarshipCabin)
    class Rooms
    {
        public readonly Func<bool> In, Going, Offer; public readonly Func<string> Title, Detail; public readonly Action Go, Leave; public readonly Action<int> Next; public readonly Action<float[]> Set; public bool There { get { return In != null && Going != null && Offer != null && Title != null && Detail != null && Go != null && Leave != null && Next != null && Set != null; } }
        public Rooms(string drive) { Type t = Names.Find(drive); In = Names.Value<bool>(t, "In"); Going = Names.Value<bool>(t, "Going"); Offer = Names.Call<Func<bool>>(t, "Offer"); Title = Names.Value<string>(t, "Title"); Detail = Names.Value<string>(t, "Detail"); Go = Names.Call<Action>(t, "Go"); Leave = Names.Call<Action>(t, "Leave"); Next = Names.Call<Action<int>>(t, "Next", typeof(int)); Set = Names.Call<Action<float[]>>(t, "Set", typeof(float[])); }
    }
}
