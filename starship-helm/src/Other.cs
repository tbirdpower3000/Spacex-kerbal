// A second plugin for the test: the same Helm.cs compiled into another DLL.
using System;
using StarshipHelm;
public static class Other
{
    public static string log = "";
    public static void Clock(Func<double> c) { Helm.Clock = c; }
    public static void Say(string name, double t, string text) { Helm.Say(name, t, text); }
    public static string Take(string name, Guid ship, bool firm, bool force, bool bad)
    {
        return Helm.Take(new Notice
        {
            name = name, ship = ship, firm = firm, force = force, doing = "Flying", next = 1000, burn = true,
            stop = why => { log += name + "<" + why; if (bad) throw new InvalidOperationException("broken"); Helm.Leave(name); },
        });
    }
}
