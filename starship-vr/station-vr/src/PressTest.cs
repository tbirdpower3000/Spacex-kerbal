// mcs PressTest.cs with the two classes that need no game: buttons and sticks.   See test.sh
using System; using StationVR;
static class PressTest
{
    static int bad; static void Say(bool ok, string s) { Console.WriteLine((ok ? "ok   " : "WRONG ") + s); if (!ok) bad++; }
    static int Push(Press p, float from, float to, bool over, ref float t, float speed = .3f) { int n = 0; float dt = 1 / 72f, z = from, d = Math.Sign(to - from) * speed * dt; while ((to - z) * d > 0) { z += d; t += dt; if (p.Touch(z, over, t)) n++; } return n; }
    static int Main()
    {
        float t = 1; var p = new Press(); Say(Push(p, -.1f, .03f, true, ref t) == 1, "a push presses once"); Say(Push(p, .03f, -.1f, true, ref t) == 0, "pulling back does nothing"); Say(Push(p, -.1f, .03f, true, ref t) == 1, "the next push works again"); p.Away();
        Say(Push(p, .2f, -.1f, true, ref t) == 0, "a finger from behind does nothing"); Say(Push(p, -.1f, .03f, false, ref t) == 0, "a push beside the buttons does nothing");
        p = new Press(); t += 1; Push(p, -.1f, -.01f, true, ref t); int n = 0; for (int i = 0; i < 72; i++) { t += 1 / 72f; if (p.Touch(i % 2 == 0 ? -.004f : -.008f, true, t)) n++; } Say(n <= 3, "a trembling finger presses " + n + " times in a second, never more than 3");
        p = new Press(); t += 1; Say(Push(p, -.2f, .04f, true, ref t, 2f) == 1, "a quick jab at 2 m/s still counts");
        var s = new Sticks(); s.Read(.1f, -.1f, 0, 0, false); Say(s.ahead == 0 && s.right == 0, "a loose stick doesn't creep"); s.Read(0, 1, 0, 0, false); Say(Math.Abs(s.ahead - 1) < 1e-6, "full ahead is 1");
        float sum = 0; for (int i = 0; i < 50; i++) { s.Read(0, 0, 1, 0, false); sum += s.turn; } Say(Math.Abs(sum + Math.PI / 6) < 1e-5, "holding the stick right turns once, 30 degrees to the right"); s.Read(0, 0, 0, 0, false); s.Read(0, 0, -1, 0, false); Say(s.turn > .5, "left turns left"); s.Read(0, 0, 0, 1, false); Say(s.up == 1 && s.turn == 0, "stick up is up, not a turn");
        s.Read(0, 1, 0, 0, true); Say(s.Fast, "a click runs"); s.Read(0, 1, 0, 0, false); Say(s.Fast, "keeps running"); s.Read(0, 0, 0, 0, false); Say(!s.Fast, "letting go walks again"); Console.WriteLine(bad == 0 ? "ALL OK" : bad + " WRONG"); return bad;
    }
}
