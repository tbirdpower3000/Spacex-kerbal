// Super Heavy's landing with engines that don't light, and its higher landing burn (FS-68).
using System;
using StarshipAutopilot;

static partial class Tests
{
    static void DeadEngines()
    {
        var b = new Booster();
        Near("FS-68", "switched off it plans with all the push", b.Planned, 1, 0);
        b.countOn = Booster.Careful;
        Near("FS-68", "switched on it plans with 9 of 13", b.Planned, 9.0 / 13, 1e-9);
        b.well13 = 11.0 / 13;
        Near("FS-68", "2 known to be dead are counted once", b.Planned * b.well13, 9.0 / 13, 1e-9);
        b.well13 = 7.0 / 13;
        Near("FS-68", "with fewer left than it counts on, it plans with those", b.Planned, 1, 0);
        foreach (bool earth in new[] { true, false })
        {
            string where = earth ? "Earth, " : "Kerbin, ";
            BoosterFlight now = Landing(earth, 0, 13),
                well = Landing(earth, 0, Booster.Careful);
            string kept = now.start.ToString("F0") + " and " + well.start.ToString("F0") + " t";
            Is("FS-68", where + "it keeps more fuel", well.start > now.start + 12, kept);
            Is("FS-68", where + "all lit: caught, never climbing", well.good && well.rose < 1, well.rose.ToString("F1") + " m/s up");
            string slow = now.hung.ToString("F0") + " and " + well.hung.ToString("F0") + " s";
            Is("FS-68", where + "all lit: hovers no longer than before", well.hung < now.hung + 5, slow);
            // dead ones all on one side tip it the most
            foreach (int dead in new[] { 1, 7, 0x1F, 0x155, 0x3E0 })
            {
                BoosterFlight f = Landing(earth, dead, Booster.Careful);
                string came = f.end + ", " + f.prop.ToString("F0") + " t left";
                Is("FS-68", where + "ring engines " + Convert.ToString(dead, 2) + " don't light", f.good, came);
            }
        }
    }

    static BoosterFlight Landing(bool earth, int ring, int countOn)
    {
        var f = new BoosterFlight(earth, new BoosterFault { middle = ring, at = Phase.Landing13 }, countOn);
        f.Fly();
        return f;
    }
}
