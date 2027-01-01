// Many booster returns with everything a little different each time. The booster is flown by the autopilot's own Core.cs and Climb.cs, unchanged; only the world around it is ours.
// What is true and what the autopilot believes are kept apart: it steers by its sensors, its own idea of the booster and the standard air, and never hears about the wind.
//   catch.exe climb <cases.csv> <out.csv>      the launch up to letting go: alt,vh,vv,range,prop(true) at that moment
//   catch.exe home <cases.csv> <weather.txt> <out.csv> [trace.csv]      the return and the catch
// The equations of motion are those of the autopilot's test simulator (Sim.cs), plus wind, gusts, sensor errors and engine lag. "catch.py check" proves that both give the same flight when those are off.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using StarshipAutopilot;
class Row { static readonly CultureInfo C = CultureInfo.InvariantCulture; public Dictionary<string, double> d = new Dictionary<string, double>(); public double this[string k] { get { return d[k]; } } public double Or(string k, double x) { double y; return d.TryGetValue(k, out y) ? y : x; }
    public static List<Row> Read(string f) { var l = File.ReadAllLines(f); var h = l[0].Split(','); return l.Skip(1).Where(x => x != "").Select(x => { var r = new Row(); var p = x.Split(','); for (int i = 0; i < h.Length; i++) r.d[h[i]] = double.Parse(p[i], C); return r; }).ToList(); } }
class Weather { public double[] h, u, v, T, lp;
    public static List<Weather> Read(string f) { var o = new List<Weather>(); foreach (var l in File.ReadAllLines(f)) { var p = l.Split(';').Select(x => x.Split(',').Select(y => double.Parse(y, CultureInfo.InvariantCulture)).ToArray()).ToArray(); o.Add(new Weather { h = p[0], u = p[1], v = p[2], T = p[3], lp = p[4].Select(x => Math.Log(x)).ToArray() }); } return o; }
    public double At(double[] y, double z, bool log) { z = Math.Max(z, h[0]); int i = 1; while (i < h.Length - 1 && h[i] < z) i++; double k = log && z < 1000 ? Math.Log(z / h[i - 1]) / Math.Log(h[i] / h[i - 1]) : (z - h[i - 1]) / (h[i] - h[i - 1]); return y[i - 1] + (y[i] - y[i - 1]) * Math.Min(1, k); }      // wind near the ground grows with the logarithm of height
    public double Top { get { return h[h.Length - 1]; } }
}
static class Catch {
    static readonly double[] eh = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 14, 16, 18, 20, 24, 28, 30, 35, 40, 45, 50, 55, 60, 65, 70, 75, 80, 85, 90, 95, 100, 110, 121.92, 140 }, ep = { 101.325, 89.95, 79.7, 70.47, 62.16, 54.69, 47.97, 41.95, 36.56, 31.74, 27.46, 20.34, 14.87, 10.77, 7.761, 5.613, 2.989, 1.625, 1.208, .5886, .2968, .1547, .0825, .04388, .0227, .01128, .005362, .002436, .001067, 4.569e-4, 1.927e-4, 8.121e-5, 3.53e-5, 8.14e-6, 2.4e-6, 1e-7 };
    static readonly double[] th = { 0, 8, 15, 21, 30, 42, 49.75, 60, 75, 91, 100, 110, 120, 140 }, tt = { 293, 250, 213, 213, 230, 258, 268, 247, 206, 191, 206, 256, 375, 560 }, el = Array.ConvertAll(ep, Math.Log);
    static double Line(double[] x, double[] y, double v) { int i = 1; while (i < x.Length - 1 && x[i] < v) i++; return y[i - 1] + (y[i] - y[i - 1]) * (v - x[i - 1]) / (x[i] - x[i - 1]); }
    static double Lat(bool e) { return (e ? 25.9966 : -5.23) * Math.PI / 180; } static double Ground(bool e) { return e ? 4 : 47; }
    static World Planet(bool earth, Weather w) {
        if (!earth) { double R = 600000, g = 9.81, H = 5600; return new World { mu = g * R * R, radius = R, top = 70000, spin = new V3(0, 0, 2.9157e-4), air = h => { double T = h < 11000 ? 288 - 6.5e-3 * h : 217, p = 101.325 * Math.Exp(-h / H); return new Air { p = p, rho = p * 1000 / (287 * T), sound = Math.Sqrt(1.4 * 287 * T) }; } }; }
        double dl = 0, dT = 0; if (w != null) { dl = w.lp[w.lp.Length - 1] - Line(eh, el, w.Top / 1000); dT = w.T[w.T.Length - 1] - Line(th, tt, w.Top / 1000); }      // above the weather record: the standard air, shifted to meet it
        return new World { mu = 3.98600435e14, radius = 6371000, top = 140000, spin = new V3(0, 0, 2 * Math.PI / 86164.0989), air = h => { double T, p; if (w != null && h < w.Top) { T = w.At(w.T, h, false); p = Math.Exp(w.At(w.lp, h, false)); } else { double k = w == null ? 0 : Math.Max(0, 1 - (h - w.Top) / 20000); T = Line(th, tt, h / 1000) + dT * k; p = Math.Exp(Line(eh, el, h / 1000) + dl); } return new Air { p = p, rho = p * 1000 / (287.05 * T), sound = Math.Sqrt(1.4 * 287.05 * T) }; } };
    }
    static Booster Make(bool e, double dry, double push, double isp) { return e ? new Booster { dry = dry, f1Sl = 2451.7 * push, f1Vac = 2576.8 * push, ispSl = 333 * isp, ispVac = 350 * isp } : new Booster { dry = dry, f1Sl = 1300 * push, f1Vac = 1430 * push, ispSl = 300 * isp, ispVac = 330 * isp }; }
    // ---- landing engines that don't light: a bit for each of the 13, the 3 in the center first. The autopilot counts them when they should be lit, as in the game
    static double Alive(int dead, int n) { int a = 0; for (int i = 0; i < n; i++) a += dead >> i & 1 ^ 1; return Math.Max(.01, a / (double)n); }
#if NOW // dead.py and landings.py fly the mod's own autopilot. The copies in this folder are older and can't count dead engines or come down beside the tower
    static void Plan(Booster think, Row c) { think.countOn = (int)c.Or("plan", 13); }
    static void Beside(Guide g, Row c) { if (c.Or("beside", 0) > 0) g.Careful(c["beside"], 33); }
    static string At(Guide g) { return g.here ? g.why.Replace(",", ";") : g.phase.ToString(); }
    static void Count(Booster b, Booster think, int dead) { b.well3 = think.well3 = Alive(dead, 3); b.well13 = think.well13 = Alive(dead, 13); }
#else
    static void Plan(Booster think, Row c) { }
    static void Beside(Guide g, Row c) { }
    static string At(Guide g) { return g.phase.ToString(); }
    static void Count(Booster b, Booster think, int dead) { throw new InvalidOperationException("dead engines need the mod's autopilot: use dead.py"); }
#endif
    static V3 Tip(int dead, int n, double F, V3 side, V3 third, V3 nose) { V3 at = new V3(0, 0, 0); int a = 0; for (int i = 0; i < n; i++) if ((dead >> i & 1) == 0) { double k = (i < 3 ? new[] { 0, 108, 252 }[i] : 18 + 36 * (i - 3)) * Math.PI / 180, R = i < 3 ? 1.1 : 2.5; at = at + side * (R * Math.Cos(k)) + third * (R * Math.Sin(k)); a++; } return a == 0 ? at : V3.Cross(at, nose * (F / a)); }
    static V3 Rot(V3 v, V3 w) { double a = w.Mag; if (a < 1e-12) return v; V3 k = w / a; return v * Math.Cos(a) + V3.Cross(k, v) * Math.Sin(a) + k * (V3.Dot(k, v) * (1 - Math.Cos(a))); }
    static double Gauss(Random r) { return Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()); }
    static string F(double x) { return x.ToString("0.####", CultureInfo.InvariantCulture); }
    // ---- the launch, until the autopilot lets the booster go
    static string Climb(Row c) {
        bool earth = c["earth"] > 0; World w = Planet(earth, null); Booster b = Make(earth, c["dry"], c["push"], c["isp"]), think = Make(earth, c["dry"] + c["dryErr"], 1, 1); Plan(think, c); double la = Lat(earth), ship = c["ship"] + c["cargo"], fuel = c["sfuel"], prop = c["bfuel"], q, t = 0, dt = .05; V3 up0 = new V3(Math.Cos(la), 0, Math.Sin(la)), r = up0 * (w.radius + Ground(earth) + 80), v = new V3(0, 0, 0), nose = up0;
        var g = new Guide(w, think) { target = up0 * (w.radius + Ground(earth) + 66), away = new V3(up0.z, 0, -up0.x) }; Beside(g, c); var truth = new Guide(w, b) { target = g.target }; var cl = new Climb(w, r) { push = StarshipAutopilot.Climb.Push(w) }; double check = 0;
        for (; t < 400; t += dt) {
            double h = r.Mag - w.radius, p = h < w.top ? w.air(h).p : 0, Fo = b.Thrust(33, p), ve = b.Isp(p) * Guide.G0, m = ship + fuel + b.dry + prop; Order o = cl.Step(r, v, m, Fo, ve, true); double turn = Math.Acos(Math.Max(-1, Math.Min(1, V3.Dot(nose, o.nose)))), step = Math.Min(turn, .07 * dt); if (turn > 1e-6) nose = (nose * Math.Cos(step) + o.nose.Off(nose).Unit * Math.Sin(step)).Unit;
            Fo *= o.throttle; v = v + (truth.Accel(r, v, m, 45 * c["climbDrag"], out q) + nose * (Fo / m)) * dt; r = r + v * dt; prop -= Fo / ve * dt;
            if (t > check && h > .15 * w.top) { check = t + 1; double need = g.FuelNeeded(r, v); if (need < 900 && prop + c["fuelErr"] <= need && h > .25 * w.top) { V3 u = r.Unit; return string.Join(",", new[] { t, h, v.Off(u).Mag, V3.Dot(v, u), Math.Acos(V3.Dot(u, up0)) * w.radius, prop, need }.Select(F)); } }
            if (prop <= 0) break;
        } return "-1,0,0,0,0,0,0";
    }
    // ---- the way home
    static string Home(Row c, List<Weather> all, StreamWriter tr) {
        bool earth = c["earth"] > 0; Weather wx = c["weather"] >= 0 ? all[(int)c["weather"]] : null; World w = Planet(earth, wx), std = Planet(earth, null); Booster b = Make(earth, c["dry"], c["push"], c["isp"]), think = Make(earth, c["dry"] + c["dryErr"], 1, 1); Plan(think, c); int dead = (int)c.Or("dead", 0); var rnd = new Random((int)c["seed"]);
        double la = Lat(earth), comUp = 27, prop = c["prop"], dt = .02, cda = c["cda"], wk = c["windK"]; V3 up0 = new V3(Math.Cos(la), 0, Math.Sin(la)), east = new V3(0, 1, 0), north = V3.Cross(up0, east), target = up0 * (w.radius + Ground(earth) + 6 + 33 + comUp), away = -north;
        V3 up = (up0 + east * (c["range"] / w.radius)).Unit, r = up * (w.radius + c["alt"]), v = east.Off(up).Unit * c["vh"] + up * c["vv"], nose = v.Unit, side = V3.Cross(nose, up).Unit, om = new V3(0, 0, 0), u = new V3(0, 0, 0);
        var g = new Guide(std, think) { target = target, away = away, still = 4, tol = 2.2, upright = .988 }; if (c["strict"] > 0) { g.still = 1.5; g.tol = 1.6; g.upright = .996; } Beside(g, c); var phys = new Guide(w, b) { target = target };      // the same catch limits as in the game
        V3 pe = new V3(Gauss(rnd) * c["posErr"], Gauss(rnd) * c["posErr"], Gauss(rnd) * c["upErr"]), ve = new V3(Gauss(rnd), Gauss(rnd), Gauss(rnd)) * c["velErr"], tiltErr = side * Gauss(rnd) * c["tiltErr"] + up * Gauss(rnd) * c["tiltErr"]; V3 crook = new V3(Gauss(rnd), 0, Gauss(rnd)) * c["crook"];      // sensors: east, north, up
        var guard = new Guard(); double t = 0, arms = 0, thr = 0, minGap = 99, minTruss = 99, maxq = 0, ign = 0, vign = 0, tign = 0, xw = 0, gu = 0, gv = 0, near = 1e9, w10 = 0; int lit = 0; Phase last = Phase.Wait; string end = ""; double swing = 0, waitT = 0, firstOff = -1; double endOff = 0, endH = 0, endV = 0, endTilt = 0, hoverT = 0, passed = 0, landMiss = 0, finsMiss = 0; bool below = false;
        const double drift = 30; double ka = Math.Exp(-.02 / drift), kb = Math.Sqrt(1 - ka * ka);
        for (; t < 900; t += dt) {
            double mass = b.dry + prop, I = (195000 + 300 * prop) * b.dry / 300 * c["heavy"], h = r.Mag - w.radius, hgt = r.Mag - target.Mag;
            if (c["velErr"] > 0) { ve = ve * ka + new V3(Gauss(rnd), Gauss(rnd), Gauss(rnd)) * (c["velErr"] * kb); pe = pe * ka + new V3(Gauss(rnd) * c["posErr"], Gauss(rnd) * c["posErr"], Gauss(rnd) * c["upErr"]) * kb; }      // the error wanders, with a memory of half a minute
            if (dead > 0 && g.phase >= Phase.Landing13) Count(b, think, dead); double seen = Math.Max(0, prop + c["fuelErr"]), mSeen = think.dry + seen; var s = new Craft { r = r + east * pe.x + north * pe.y + up0 * pe.z, v = v + east * ve.x + north * ve.y + up0 * ve.z, nose = c["tiltErr"] > 0 ? Rot(nose, tiltErr).Unit : nose, mass = mSeen, prop = seen, pivot = c["guess"] * I / mass / comUp }; Order o = guard.Step(g, s, dt);
            if (g.phase != last) { if (g.phase == Phase.Landing13 && last == Phase.Fins) { ign = hgt; vign = v.Mag; tign = t; finsMiss = g.miss; } last = g.phase; }
            if (g.phase == Phase.Lost) { end = g.why.Contains("fuel") ? "fuel" : "below"; break; }
            if (r.Mag - target.Mag < -32.9) { end = v.Mag < 4 && V3.Dot(nose, up0) > .98 ? "beside" : "crashed"; break; }      // the ground in front of the tower
            arms = Math.Max(0, Math.Min(1, arms + (o.closeArms ? dt / 5 : -dt / 5))); V3 off = (r - target).Off(up0); double ax = Math.Abs(V3.Dot(off, east)), lean = V3.Dot(nose, up0);
            if (arms >= 1 && hgt < .4 && hgt > -1.6 && off.Mag < g.tol && v.Mag < g.still && lean > g.upright) { end = "caught"; break; }
            if (g.phase >= Phase.Landing13 && hgt < 63) { for (int z = -26; z <= 44; z += 10) { V3 pt = (r + nose * z - target).Off(up0); double zz = hgt + z; if (zz < 76 && Math.Abs(V3.Dot(pt, east)) < 12) minTruss = Math.Min(minTruss, 21 - 4.5 + V3.Dot(pt, away)); if (zz > 38 && zz < 48 && arms < .02 && ax < 20 && Math.Abs(V3.Dot(pt, away)) < 25) minGap = Math.Min(minGap, 10.9 - 4.5 - Math.Abs(V3.Dot(pt, east))); } if (minTruss < 0) { end = "tower"; break; } if (minGap < 0) { end = "arm"; break; } hoverT += dt; }
            if (g.phase >= Phase.Landing13 && hgt < 200) { swing = Math.Max(swing, Math.Acos(Math.Min(1, lean)) * 57.3); if (hgt > 58 && hgt < 90) waitT += dt; if (firstOff < 0 && hgt < 105) firstOff = off.Mag; }
            // air, wind and gusts
            Air A = h < w.top ? w.air(h) : new Air { sound = 300 }; V3 wind = new V3(0, 0, 0); if (wx != null && h < 40000) {
                double z = Math.Max(1, h), k = z > wx.Top ? Math.Max(0, 1 - (z - wx.Top) / (40000 - wx.Top)) : 1, zw = Math.Min(z, wx.Top), we = wx.At(wx.u, zw, true), wn = wx.At(wx.v, zw, true), ft = Math.Max(10, z / .3048); if (w10 == 0) w10 = Math.Sqrt(wx.u[0] * wx.u[0] + wx.v[0] * wx.v[0]);
                double low = .1 * w10 * .93 / Math.Pow(.177 + .000823 * Math.Min(1000, ft), .4), L = ft < 1000 ? ft / Math.Pow(.177 + .000823 * ft, 1.2) : 1750, sg = ft < 1000 ? low : ft < 2000 ? low + (1.5 - low) * (ft - 1000) / 1000 : z < 12000 ? 1.5 : Math.Max(0, 1.5 * (1 - (z - 12000) / 8000)); L *= .3048;
                double V = Math.Max(1, (v - east * we - north * wn).Mag), a1 = Math.Exp(-V * dt / L), b1 = sg * Math.Sqrt(1 - a1 * a1); gu = gu * a1 + b1 * Gauss(rnd); gv = gv * a1 + b1 * Gauss(rnd); wind = (east * (we * k + gu * c["gustK"]) + north * (wn * k + gv * c["gustK"])) * wk; }
            V3 va = v - wind; double sp = va.Mag, q = .5 * A.rho * sp * sp / 1000, M = sp / A.sound; maxq = Math.Max(maxq, q);
            double q2; V3 acc = phys.Accel(r, v, mass, 0, out q2), vu = va.Unit; double sn0 = nose.Off(vu).Mag; V3 drag = vu * (-q * .8 * (cda + 536 * sn0 * .9 * c["liftK"]) * Booster.DragMach(M)); acc = acc + drag / mass; V3 vp = vu.Off(nose); double sn = vp.Mag; V3 lift = vp.Unit * (-q * b.lift * c["liftK"] * Booster.LiftMach(M) * sn * sn * (sn < .7 ? 1 : 0)); acc = acc + lift / mass;
            V3 torque = V3.Cross(nose * (36.5 - comUp), lift); if (wx != null && sn >= .7) torque = torque + V3.Cross(nose * (36.5 - comUp), drag);      // side wind on a slow booster also turns it
            if (o.engines != lit) { if (lit == 0 || o.engines == 0) thr = o.engines == 0 ? 0 : c["lag"] > 0 ? 0 : o.throttle; else thr = thr * lit / o.engines; lit = o.engines; } thr = c["lag"] > 0 ? thr + (o.throttle - thr) * Math.Min(1, dt / c["lag"]) : o.throttle; double Fo = lit == 0 || prop <= 0 ? 0 : b.Thrust(lit, A.p) * Math.Min(1, thr); prop = Math.Max(0, prop - Fo / (b.Isp(A.p) * Guide.G0) * dt);
            double Ir = mass * 16, gim = Fo * Math.Sin(8 * Math.PI / 180) * comUp, finT = V3.Dot(vu, nose) < -.5 ? q * 13.65 * .85 * 39 * c["finK"] : 0, avail = gim + 1500 + finT; V3 wantSide = east.Off(o.nose).Unit, noseSeen = s.nose;
            V3 err = Attitude.Error(noseSeen, o.nose, side, wantSide), third = V3.Cross(nose, side); Func<V3, V3> loc = x => new V3(V3.Dot(x, side), V3.Dot(x, nose), V3.Dot(x, third)); double rollT = 1000 + Fo * .139 * 1.5 + finT / 39 * 6;
            V3 cmd = Attitude.Command(loc(err), loc(om), new V3(I, Ir, I), new V3(avail, rollT, avail)); u = u + (cmd - u) * Math.Min(1, dt * 6);
            torque = torque + side * (u.x * avail) + nose * (u.y * rollT) + third * (u.z * avail) + (side * crook.x + third * crook.z) * (Fo * comUp); if (dead > 0 && g.phase >= Phase.Landing13 && lit > 0) torque = torque + Tip(dead, lit, Fo, side, third, nose); V3 tl = loc(torque), al = new V3(tl.x / I, tl.y / Ir, tl.z / I); om = om + (side * al.x + nose * al.y + third * al.z) * dt;
            V3 gd = Rot(nose, (side * u.x + third * u.z) * (-8 * Math.PI / 180) - (side * crook.x + third * crook.z)); acc = acc + gd * (Fo / mass); if (finT > 0) acc = acc + V3.Cross(side * u.x + third * u.z, nose) * (finT / 39) / mass;
            nose = Rot(nose, om * dt).Unit; side = Rot(side, om * dt).Off(nose).Unit; v = v + acc * dt; r = r + v * dt;
            if (tr != null && (int)(t * 50 + .5) % 25 == 0) tr.WriteLine(string.Join(",", new[] { t, h, v.Mag, V3.Dot(v, up0), hgt, V3.Dot(off, east), V3.Dot(off, north), prop, lit, thr, q, Math.Acos(Math.Min(1, lean)) * 57.3, V3.Dot(wind, east), V3.Dot(wind, north), (double)g.phase, arms, g.b.cda }.Select(F)));
        }
        if (end == "") end = "time"; { V3 off = (r - target).Off(up0); endOff = off.Mag; endH = r.Mag - target.Mag; endV = v.Mag; endTilt = Math.Acos(Math.Min(1, V3.Dot(nose, up0))) * 57.3; }
        return end + "," + At(g) + "," + string.Join(",", new[] { t, prop, endOff, endH, endV, endTilt, maxq, ign, vign, tign > 0 ? t - tign : 0, finsMiss, minGap, minTruss, hoverT, swing, waitT, firstOff }.Select(F));
    }
    static int Main(string[] a) {
        if (a[0] == "climb") { using (var o = new StreamWriter(a[2])) { o.WriteLine("id,tsep,alt,vh,vv,range,prop,need"); foreach (var c in Row.Read(a[1])) o.WriteLine(F(c["id"]) + "," + Climb(c)); } return 0; }
        var wx = Weather.Read(a[2]); StreamWriter tr = a.Length > 4 ? new StreamWriter(a[4]) : null; if (tr != null) tr.WriteLine("t,alt,speed,climb,height,east,north,fuel,engines,throttle,q,lean,wind_e,wind_n,phase,arms,cda"); using (var o = new StreamWriter(a[3])) { o.WriteLine("id,end,phase,t,left,off,height,speed,lean,maxq,ign_h,ign_v,burn,fins_miss,gap,truss,near_s,swing,wait_s,off_100m"); foreach (var c in Row.Read(a[1])) o.WriteLine(F(c["id"]) + "," + Home(c, wx, tr)); } if (tr != null) tr.Close(); return 0;
    }
}
