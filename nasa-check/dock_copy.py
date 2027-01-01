"""Makes a copy of DockSim.cs that also writes down each step (Log, in ours.cs). The flying itself stays as it is.   python3 dock_copy.py DockSim.cs copy.cs"""
import sys
s = open(sys.argv[1]).read()
def swap(a, b):
    global s
    if s.count(a) != 1: sys.exit("DockSim.cs has changed, look at dock_copy.py: " + a)
    s = s.replace(a, b)
swap("static class DockSim", "public static class DockSim")
swap("static int Main(", "public static int OldMain(")
swap("Port a = me.P(), b = it.P();", "Log.At(t, me.r, me.v, me.X, me.Y, me.Z, me.w, it.r, it.v, it.X, it.Y, it.Z, it.w); if (t == 0) { Masses(me); Masses(it); } Port a = me.P(), b = it.P();")
swap("lim = l; oldStick = u * (1 / l);", "lim = l; oldStick = u * (1 / l); Log.Push(F, T);")
swap("if (p <= 0) continue; V3 f", "Log.Jet(p * lim); if (p <= 0) continue; V3 f")
swap("it.w = it.w * (1 - .1 * dt); it.Spin(dt);", "V3 wasB = it.w; it.w = it.w * (1 - .1 * dt); it.Spin(dt); Log.Hold(wasB, it.w, it.I, dt);")
swap("    static double Cap(Body b, V3 d)", "    static void Masses(Body b) { Console.WriteLine(\"mass \" + b.m.ToString(\"R\") + \" \" + b.I.x.ToString(\"R\") + \" \" + b.I.y.ToString(\"R\") + \" \" + b.I.z.ToString(\"R\") + \" port \" + b.port.x + \" \" + b.port.y + \" \" + b.port.z); }\n    static double Cap(Body b, V3 d)")
open(sys.argv[2], "w").write(s)
