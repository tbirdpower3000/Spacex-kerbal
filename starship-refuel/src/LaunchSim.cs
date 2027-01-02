// Check of Launch.cs: launch at the time it gives, put the ship in the orbit the climb ends in, let Meet.cs fly the rest, and compare with launching at a random time.
// mono LaunchSim.exe <launches> <seed> [earth] [flat | blind]   flat: round the real, flattened Earth, as with Principia. blind: the sums aren't told of it
using System; using System.Collections.Generic; using StarshipRefuel;
static class LaunchSim
{
    static double U(Random q, double a, double b) { return a + (b - a) * q.NextDouble(); }
    static bool Meets(double mu, double floor, V3 r, V3 v, V3 R, V3 W, out double used, out double hours)
    {
        var m = new Meet { mu = mu, floor = floor, main = 10, small = .07, bulge = Bumpy.Told(mu) }; double t = 0, err = 0; used = 0;
            V3 nose = v.Unit;
        while (t < 400000) { double dt = .1; var o = m.Go(t, r, v, R, W, err, dt); if (m.way == Way.There || m.way == Way.Cannot) break; if (o.warpTo > t + 1) dt = Math.Min(50, o.warpTo - t); else if (o.push <= 0 && o.slide.Mag <= 0 && o.aim.Mag < .5) dt = .5; if (o.point && o.aim.Mag > .5) { double a = nose.Angle(o.aim); V3 ax = V3.Cross(nose, o.aim); if (ax.Mag < 1e-9) ax = V3.Cross(nose, r); nose = nose.Turn(ax, Math.Min(a, .045 * dt)).Unit; err = nose.Angle(o.aim); } else err = 1;
            V3 ac = nose * o.push + o.slide; used += ac.Mag * dt; v = v + ac * (dt / 2); Bumpy.Coast(mu, ref r, ref v, dt); v = v + ac * (dt / 2);
                Bumpy.Coast(mu, ref R, ref W, dt); t += dt; }
        hours = t / 3600; return m.way == Way.There;
    }
    static int Main(string[] a)
    {
        int n = int.Parse(a[0]), seed = int.Parse(a[1]), good = 0; bool earth = a.Length > 2; Bumpy.Read(a); var L = new List<double>();
            var LH = new List<double>(); var X = new List<double>(); var XH = new List<double>(); var WT = new List<double>();
        double mu = earth ? 3.986004418e14 : 3.5316e12, body = earth ? 6.371e6 : 6e5, h = earth ? 2.03e5 : 1.013e5, lag = (earth ? 17.9 : 27.5) / 57.29578, spin = 2 * Math.PI / (earth ? 86164.1 : 21549.425), air = earth ? 1.4e5 : 7e4; V3 z = new V3(0, 0, 1);
        for (int i = 0; i < n; i++)
        {
            var q = new Random(seed + i); double lat = (earth ? 26 : q.Next(2) == 0 ? -5.23 : -.1) / 57.29578, inc = q.Next(3) == 0 ? Math.Abs(lat) : U(q, Math.Abs(lat), Math.Abs(lat) + .3), rr = body + h + U(q, 0, earth ? 2e5 : 1e5), nd = U(q, 0, 6.28), nu = U(q, 0, 6.28);
            V3 pad = new V3(Math.Cos(lat), 0, Math.Sin(lat)) * body, R = new V3(Math.Cos(nu), Math.Sin(nu), 0) * rr, W = new V3(-Math.Sin(nu), Math.Cos(nu), 0) * Math.Sqrt(mu / rr); V3 xx = new V3(1, 0, 0); R = R.Turn(xx, inc).Turn(z, nd); W = W.Turn(xx, inc).Turn(z, nd);
            var l = new Launch { mu = mu, height = body + h, lag = lag, spin = spin, axis = z, bulge = Bumpy.Told(mu) };
                if (!l.Find(pad, R, W, 60, 3)) { Console.WriteLine("none"); continue; }
            Func<double, V3, double[]> go = (t, pl) => { double tc = 2 * Math.PI * Math.Sqrt(l.height * l.height * l.height / mu) / 6;
                V3 p = pad.Turn(z, spin * t).Unit.Off(pl).Unit.Turn(pl, -lag + 2 * Math.PI / 6), r = p * l.height, v = V3.Cross(pl, p) * Math.Sqrt(mu
                / l.height), P = R, Q = W; Bumpy.Coast(mu, ref P, ref Q, t + tc); double u, hr; bool ok = Meets(mu, body + air + 5e3, r, v, P, Q, out
                u, out hr); return new[] { ok ? 1 : 0, u, hr, (P - r).Mag }; };
            var g = go(l.wait, l.plane); double rt = U(q, 60, 86400 / 4); V3 p0 = pad.Turn(z, spin * rt).Unit, east = V3.Cross(z, p0).Unit; var b = go(rt, V3.Cross(p0, east).Unit);
            if (g[0] > 0) { good++; L.Add(g[1]); LH.Add(g[2]); WT.Add(l.wait / 3600); } if (b[0] > 0) { X.Add(b[1]); XH.Add(b[2]); } if (i < 4 || g[0] < 1) Console.WriteLine((g[0] > 0 ? "met" : "FAILED") + " seed " + (seed + i) + " inc " + (inc * 57.3).ToString("F1") + " window in " + (l.wait / 3600).ToString("F2") + " h, heading " + l.Heading(pad, z).ToString("F1") + ", plane miss " + (l.miss * 57.3).ToString("F2") + " deg, ahead " + (l.phase * 57.3).ToString("F1") + " deg, start " + (g[3] / 1000).ToString("F0") + " km, " + g[1].ToString("F0") + " m/s " + g[2].ToString("F1") + " h; random launch " + b[1].ToString("F0") + " m/s " + b[2].ToString("F1") + " h");
        }
        foreach (var k in new[] { L, LH, X, XH, WT }) k.Sort(); Func<List<double>, string> M = k => k.Count == 0 ? "-" : k[k.Count / 2].ToString("F1") + " (most " + k[k.Count - 1].ToString("F1") + ")"; Console.WriteLine((earth ? "Earth " : "Kerbin ") + good + "/" + n + " met. window: wait " + M(WT) + " h, " + M(L) + " m/s, " + M(LH) + " h. random launch due east: " + M(X) + " m/s, " + M(XH) + " h"); return good == n ? 0 : 1;
    }
}
