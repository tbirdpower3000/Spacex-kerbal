// Test flights between random orbits. mcs MeetSim.cs Bumpy.cs Meet.cs Dock.cs && mono MeetSim.exe [flights] [seed] [time jumps] [reach of both ships together, m] [flat | blind]
// flat: round a flattened Earth, as with Principia, with finer bumps (J3, J4) the guidance isn't told of. blind: it isn't told of the flattening either
using System; using System.Collections.Generic; using StarshipRefuel;
static class MeetSim
{
    static double U(Random q, double a, double b) { return a + (b - a) * q.NextDouble(); }
    static void Make(double mu, double a, double e, double inc, double node, double arg, double nu, out V3 r, out V3 v) { double p = a * (1 - e * e), R = p / (1 + e * Math.Cos(nu)), k = Math.Sqrt(mu / p); r = new V3(R * Math.Cos(nu), R * Math.Sin(nu), 0); v = new V3(-k * Math.Sin(nu), k * (e + Math.Cos(nu)), 0); V3 z = new V3(0, 0, 1), x = new V3(1, 0, 0); r = r.Turn(z, arg).Turn(x, inc).Turn(z, node); v = v.Turn(z, arg).Turn(x, inc).Turn(z, node); }
    static List<double> dvs = new List<double>(), hours = new List<double>(), over = new List<double>();
    static double Big = 60;    // reach of both ships together, m, for meeting a big station
    static int Jumps = 0;      // how many times a person warps 1,960 s ahead at a bad moment
    // KSP loads the other ship, and so knows its size, only this close
    static double Look(Meet m, double apart) { if (apart < 2300) m.size = Big; return apart; }
    static bool Clear(double end, double nearest) { return end < 1800 && end > 150 && nearest > Big; }
    static bool Fly(int seed, bool print)
    {
        var q = new Random(seed); bool earth = q.Next(3) == 0 | Bumpy.On;
            double mu = earth ? 3.986e14 : 3.5316e12, body = earth ? 6.371e6 : 6e5, air = earth ? 1.4e5 : 7e4, lo = earth ? 1.8e5 : 8e4, hi = earth ?
            6e5 : 3e5; V3 r, v, R, W;
        double h1 = U(q, lo, hi), h2 = q.Next(3) == 0 ? h1 : U(q, lo, hi), di = q.Next(2) == 0 ? U(q, 0, .003) : U(q, 0, .06), inc = U(q, 0, 1), nd = U(q, 0, 6.28); Make(mu, body + h1 + 5e3, U(q, 0, .004), inc, nd, U(q, 0, 6.28), U(q, 0, 6.28), out r, out v); Make(mu, body + h2 + 5e3, U(q, 0, .004), inc + di, nd, U(q, 0, 6.28), U(q, 0, 6.28), out R, out W);
        var m = new Meet { mu = mu, floor = body + air + 5e3 }; m.bulge = Bumpy.Told(mu);
            double t = 0, used = 0, mass = U(q, 220, 700), eff = U(q, .97, 1.03), err = 0, plan = 0; m.main = Math.Min(10, 4500 / mass);
            m.small = 30 / mass; V3 nose = new V3(1, 0, 0); Way last = m.way; double low = 1e99, near = 1e99; double wait = 0;
        int jumps = Jumps; while (t < 400000)
        {
            near = Math.Min(near, Look(m, (r - R).Mag));
            double dt = .05; var o = m.Go(t, r, v, R, W, err, dt); if (m.way != last) { if (print) Console.WriteLine((t / 60).ToString("F1") + " min " + m.way + " dist " + ((r - R).Mag / 1000).ToString("F2") + " km rel " + (v - W).Mag.ToString("F1") + " m/s used " + used.ToString("F1") + " need " + m.need.ToString("F1") + " turns " + m.turns + " " + m.why); if (m.way == Way.Wait) plan = used + m.need; if (m.way == Way.Plan && last == Way.Fix) wait++; last = m.way; }
            if (m.way == Way.There) break; if (m.way == Way.Cannot) break; if (o.warpTo > t + 1) dt = Math.Min(50, o.warpTo - t); else if (jumps > 0 && t > 3000 && q.NextDouble() < .0005) { jumps--; dt = 1960; } else if (!(o.push > 0) && !(o.slide.Mag > 0) && o.aim.Mag < .5) dt = .5;
            if (o.point && o.aim.Mag > .5) { double a = nose.Angle(o.aim), st = Math.Min(a, .045 * dt); V3 ax = V3.Cross(nose, o.aim); if (ax.Mag < 1e-9) ax = V3.Cross(nose, r); nose = nose.Turn(ax, st).Unit; err = nose.Angle(o.aim); } else err = 1;
            V3 ac = dt > 1900 ? new V3(0, 0, 0) : nose * (o.push * eff) + o.slide * eff;      // no thrust in fast warp
            used += ac.Mag * dt; v = v + ac * (dt / 2); Bumpy.Coast(mu, ref r, ref v, dt); v = v + ac * (dt / 2); Bumpy.Coast(mu, ref R, ref W, dt);
                t += dt; low = Math.Min(low, r.Mag);
        }
        double d = (r - R).Mag, s = (v - W).Mag; bool ok = m.way == Way.There && Clear(d, near) && s < 12 && low > body + air;
            if (!ok || print) Console.WriteLine((ok ? "met" : "FAILED") + " seed " + seed + (earth ? " earth" : " kerbin") + " " + m.way + " " +
            m.why + " dist " + d.ToString("F0") + " m rel " + s.ToString("F2") + " after " + (t / 3600).ToString("F1") + " h, used " +
            used.ToString("F0") + " planned " + plan.ToString("F0") + " m/s, plane " + (di * 57.3).ToString("F2") + " nearest " + near.ToString("F0")
            + " m, lowest " + ((low - body - air) / 1000).ToString("F1") + " km over the air, h1 " + (h1 / 1000).ToString("F0") + " h2 " + (h2 /
            1000).ToString("F0"));
        if (ok && used - plan > 60 && Jumps == 0) Console.WriteLine("costly seed " + seed + (earth ? " earth" : " kerbin") + " used " + used.ToString("F0") + " planned " + plan.ToString("F0"));
        if (ok) { dvs.Add(used); hours.Add(t / 3600); over.Add(used - plan); } return ok;
    }
    static int Main(string[] a)
    {
        int n = a.Length > 0 ? int.Parse(a[0]) : 10, s = a.Length > 1 ? int.Parse(a[1]) : 1, good = 0; if (a.Length > 2) Jumps = int.Parse(a[2]);
            if (a.Length > 3) Big = double.Parse(a[3]); Bumpy.Read(a); if (n == 0) return Fly(s, true) ? 0 : 1;
            for (int i = 0; i < n; i++) if (Fly(s + i, false)) good++;
        dvs.Sort(); hours.Sort(); over.Sort(); int k = dvs.Count; Console.WriteLine(good + " of " + n + " met." + (k > 0 ? " m/s used: middle " + dvs[k / 2].ToString("F0") + ", most " + dvs[k - 1].ToString("F0") + ". Hours: middle " + hours[k / 2].ToString("F1") + ", most " + hours[k - 1].ToString("F1") + ". Extra over plan: middle " + over[k / 2].ToString("F1") + ", most " + over[k - 1].ToString("F1") : "")); return good == n ? 0 : 1;
    }
}
