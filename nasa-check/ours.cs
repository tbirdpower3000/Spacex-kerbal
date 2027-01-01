// Our own answers, written down for JEOD to check: orbits by Meet.cs, and whole dockings by DockSim.cs with every push the thrusters gave.
// Compiled by run.sh together with Dock.cs, Meet.cs and a copy of DockSim.cs that run.sh makes write its steps into Log.
using System;
using System.IO;
using StarshipRefuel;

/// One docking, step by step: pushes N and N m about each ship's axes, and where both ships were.
public static class Log
{
    static BinaryWriter pushA, pushB;
    static StreamWriter path;
    static int step;
    public static int Every = 500; // steps between two lines of the path
    static readonly double[] jets = new double[20]; // how hard each thruster nozzle blew since the last line, 0 to 1
    static int jet;

    public static void Open(string folder, int seed)
    {
        pushA = new BinaryWriter(File.Create(Path.Combine(folder, "a" + seed + ".bin")));
        pushB = new BinaryWriter(File.Create(Path.Combine(folder, "b" + seed + ".bin")));
        path = new StreamWriter(Path.Combine(folder, "ours" + seed + ".csv"));
        step = jet = 0;
    }

    public static void Close()
    {
        pushA.Close();
        pushB.Close();
        path.Close();
    }

    static void Put(BinaryWriter w, V3 f, V3 t, double k)
    {
        foreach (double x in new[] { f.x, f.y, f.z, t.x, t.y, t.z })
            w.Write(x * k);
    }

    /// One nozzle's share of its full push, called for each in turn
    public static void Jet(double share)
    {
        jets[jet++ % 20] += share / Every;
    }

    /// kN and kN m on the flown ship in this step
    public static void Push(V3 force, V3 torque)
    {
        Put(pushA, force, torque, 1000);
    }

    /// The other ship's steadying, as the turning force it stands for: I dw/dt + w x (I w)
    public static void Hold(V3 before, V3 after, V3 inertia, double dt)
    {
        V3 change = (after - before) * (1 / dt),
            h = new V3(inertia.x * before.x, inertia.y * before.y, inertia.z * before.z),
            t = new V3(inertia.x * change.x, inertia.y * change.y, inertia.z * change.z) + V3.Cross(before, h);
        Put(pushB, new V3(0, 0, 0), t, 1000);
    }

    /// Place, speed, three axes and turning rate of both ships, at the start of a step
    public static void At(double t, params V3[] all)
    {
        if (step++ % Every != 0)
            return;
        path.Write(t.ToString("R"));
        foreach (V3 a in all)
            path.Write("," + a.x.ToString("R") + "," + a.y.ToString("R") + "," + a.z.ToString("R"));
        foreach (double j in jets)
            path.Write("," + j.ToString("F3"));
        Array.Clear(jets, 0, 20);
        path.WriteLine();
    }
}

static class Ours
{
    static void Main(string[] a)
    {
        if (a[0] == "orbit")
        {
            a = Array.FindAll(a, s => s != "orbit");
        }
        else
        {
            if (Environment.GetEnvironmentVariable("EVERY") != null)
                Log.Every = int.Parse(Environment.GetEnvironmentVariable("EVERY"));
            for (int i = 2; i < a.Length; i++)
            {
                Log.Open(a[1], int.Parse(a[i]));
                bool ok = DockSim.Fly(int.Parse(a[i]), false, new System.Collections.Generic.List<double>());
                Log.Close();
                Console.WriteLine("seed " + a[i] + (ok ? " docked" : " FAILED"));
            }
            return;
        }
        // orbit: mu, place, speed, then the times to answer for
        double[] x = Array.ConvertAll(a, double.Parse);
        for (int i = 7; i < x.Length; i++)
        {
            V3 r = new V3(x[1], x[2], x[3]),
                v = new V3(x[4], x[5], x[6]);
            Orbits.Coast(x[0], ref r, ref v, x[i]);
            Console.WriteLine(string.Join(" ", Array.ConvertAll(new[] { r.x, r.y, r.z, v.x, v.y, v.z }, q => q.ToString("R"))));
        }
    }
}
