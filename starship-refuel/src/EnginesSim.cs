// mono EnginesSim.exe: are the engines after docking as they were before? Compiled with -define:CHECK, without KSP.
using System;
using System.Linq;
using StarshipRefuel;

static class EnginesSim
{
    static int bad;

    /// Docks as Docking.cs does: the main engines on and the rest off, then the main ones off, then put back.
    static void Case(string what, string before, string main, string want, bool early = false)
    {
        var names = before.Select((c, i) => (100 + i / 2) + ":" + i).ToList();
        var on = before.Select(c => c == '1').ToList();
        var m = main.Select(c => c == '1').ToList();
        string kept = Lit.Write(names, on);
        for (int i = 0; i < on.Count; i++)
            on[i] = m[i] && early; // ended early: the main engines are still on
        string got = new string(Lit.After(kept, names, on, m).Select(b => b ? '1' : '0').ToArray());
        Console.WriteLine((got == want ? "ok   " : "BAD  ") + what + ": " + before + " before, " + got + " after");
        if (got != want)
            bad++;
    }

    static int Main()
    {
        // centre three, then vacuum three; the last figure is the Moon lander's ring
        Case("Tanker, all six on", "111111", "000111", "111111");
        Case("Tanker, stopped in mid-burn", "111111", "000111", "111111", true);
        Case("only the centre three on", "111000", "000111", "111000", true);
        Case("everything off", "000000", "000111", "000111");
        Case("lander on its landing engines", "0000001", "0001110", "0000001", true);
        var n = new[] { "1:0", "2:0" };
        bool same = Lit.After("", n, new[] { true, false }, new[] { false, true }).SequenceEqual(new[] { true, false });
        Console.WriteLine((same ? "ok   " : "BAD  ") + "backing away or parking without a burn changes nothing");
        if (!same)
            bad++;
        Console.WriteLine(bad == 0 ? "ALL AS EXPECTED" : bad + " NOT AS EXPECTED");
        return bad;
    }
}
