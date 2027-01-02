using System; using StarshipCabin;
class Free : IDecks { bool IDecks.Free(int d, double x, double y) { return Math.Sqrt(x * x + y * y) < 3.2; } }
class T
{
    static int bad; static void Ok(string n, bool b) { Console.WriteLine((b ? "ok   " : "BAD  ") + n); if (!b) bad++; }
    static void Main()
    {
        var m = new Free(); Func<double, Stroll> At = g => new Stroll { g = g }; Action<Stroll, double, double, double, double> Run = (s, t, a, r, u) => { for (double k = 0; k < t; k += .02) s.Step(.02, a, r, u, false, false, m); };
        var w = At(9.81); Run(w, 2, 1, 0, 0); Ok("walks 2 s at 1.4 m/s, got " + (w.x + 2.9).ToString("F2"), Math.Abs(w.x + 2.9 - 2.69) < .1 && w.floor && w.z == 0);
        Run(w, 10, 1, 0, 0); Ok("stops at the wall, x " + w.x.ToString("F2"), w.x < 3.25 && w.floor);
        w = At(9.81); w.x = 2.75; Run(w, .5, 0, 0, 1); Ok("takes the ladder, z " + w.z.ToString("F2"), w.ladder && w.z > .2); Run(w, 1, 0, 0, 0); double h = w.z; Run(w, 1, 1, 0, 0); Ok("holds on without falling or leaving sideways", w.z == h && Math.Abs(w.x - 2.75) < .01);
        Run(w, 5, 0, 0, 1); Ok("reaches the flight deck, z " + w.z.ToString("F2"), Math.Abs(w.z - Stroll.Deck) < 1e-6); Run(w, 1.5, -1, 0, 0); Ok("steps off onto the flight deck, x " + w.x.ToString("F2"), w.floor && !w.ladder && w.x < 2.3 && w.On == 1 && Math.Abs(w.z - Stroll.Deck) < 1e-6);
        Run(w, .8, 1, 0, 0); Ok("walking over the opening doesn't drop you, z " + w.z.ToString("F2"), w.z > Stroll.Deck - .01); w.x = 2.75; w.y = 0; Run(w, .2, 0, 0, 0); Run(w, 5, 0, 0, -1); Ok("climbs down again", w.z == 0 && w.floor && w.On == 0);
        foreach (double g in new[] { 9.81, 1.62 }) { w = At(g); w.Step(.02, 0, 0, 0, false, true, m); double top = 0, t = 0; while (!w.floor && t < 9) { w.Step(.01, 0, 0, 0, false, false, m); top = Math.Max(top, w.z); t += .01; } double want = Math.Min(2.2 * 2.2 / 2 / g, Stroll.Low - Stroll.Tall); Ok("jump at " + g + " m/s2: " + top.ToString("F2") + " m, back after " + t.ToString("F2") + " s", w.floor && Math.Abs(top - want) < .03); }
        w = At(0); Run(w, 3, 0, 0, 1); Ok("floats up to the ceiling only, z " + w.z.ToString("F2"), Math.Abs(w.z - .42) < .01); w.x = 2.75; w.y = 0; Run(w, 8, 0, 0, 1); Ok("floats through the opening, z " + w.z.ToString("F2"), w.On == 1 && w.z > Stroll.Deck); Run(w, 3, -1, 0, 0); Run(w, 5, 0, 0, -1); Ok("and can't sink through the upper floor, z " + w.z.ToString("F2"), Math.Abs(w.z - Stroll.Deck) < .01);
        var dice = new Random(1); w = At(0); bool ok = true; for (int i = 0; i < 400000; i++) { if (i % 50 == 0) { w.g = dice.Next(3) == 0 ? 0 : dice.NextDouble() * 20; w.yaw = dice.NextDouble() * 6; } w.Step(.02, dice.NextDouble() * 2 - 1, dice.NextDouble() * 2 - 1, dice.NextDouble() * 2 - 1, dice.Next(2) == 0, dice.Next(20) == 0, m); ok &= w.z >= 0 && w.z <= Stroll.Deck + .37 && Math.Sqrt(w.x * w.x + w.y * w.y) < 3.3 && (w.On == 1 || w.z < .43 || Math.Abs(w.x - 2.75) < .37 && Math.Abs(w.y) < .35); } Ok("400,000 random steps never leave the rooms", ok);
        Console.WriteLine(bad == 0 ? "ALL OK" : bad + " BAD"); Environment.Exit(bad);
    }
}
