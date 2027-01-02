// Checks of plan.js against the mod's own sums.   node check.js      (needs Python; the launch window check also needs Mono)
const P = require("./plan.js"), { execFileSync: run } = require("child_process"), fs = require("fs"), os = require("os"), path = require("path"), V = P.vec, here = __dirname, top = path.join(here, "..");
let bad = 0; const near = (what, a, b, tol) => { const ok = Math.abs(a - b) <= tol; if (!ok) bad++; console.log((ok ? "ok     " : "WRONG  ") + what + ": " + (+a).toFixed(2) + " against " + (+b).toFixed(2)); };
// 1. trip sums against starship-moon/src/mission.py, from its own parking heights and without margins
const py = JSON.parse(run(process.env.PYTHON || "python3", ["-c", "import json,mission as m;print(json.dumps([m.run('kerbin',0),m.run('kerbin',50),m.run('earth',0),m.run('earth',100)]))"], { cwd: path.join(top, "starship-moon/src"), env: { ...process.env, PYTHONDONTWRITEBYTECODE: "1" } }));
for (const r of py) {
  const w = { ...P.W[r.world === "earth" ? "rss" : r.world], park: r.world === "kerbin" ? 1e5 : 2.5e5 }, d = P.dry(w, "lander") + r.cargo_t, R = P.raptors(w), H = P.hohmann(w), t = r.trips["full tanks in orbit"], tag = `${r.world}, ${r.cargo_t} t cargo, `; let m = d + w.prop; const burn = dv => m /= Math.exp(dv / P.G0 / R.isp);
  near(tag + "empty mass", d, r.empty_t, .06); near(tag + "fuel in orbit after launch", P.toOrbit(w, d + w.prop) - d, r.fuel_in_orbit_unrefueled, .1);
  burn(H.out); near(tag + "after leaving", m - d, t[0].left, .1); burn(H.into); near(tag + "in moon orbit", m - d, t[1].left, .1); m -= P.descent(w, m).fuel; near(tag + "landed", m - d, t[2].left, .1); m -= P.ascent(w, m).fuel; near(tag + "back up", m - d, t[3].left, .1); burn(H.into); burn(H.out); near(tag + "home", m - d, t[5].left, .1);
}
// 1b. the V4 tanker against starship-v4/src/v4.py, and what one hands over on the real Earth against two V3 tankers
const four = JSON.parse(run(process.env.PYTHON || "python3", ["-c", "import json,v4,stats;v4.setup();print(json.dumps({w:dict(t=stats.TUNE[w],dry=v4.dry(w),back=v4.BACK[w],cargo=v4.CARGO,vac=v4.VAC_N) for w in ('kerbin','earth')}))"], { cwd: path.join(top, "starship-v4/src"), env: { ...process.env, PYTHONDONTWRITEBYTECODE: "1" } }));
for (const k of ["kerbin", "earth"]) {
  const a = P.W[k].v4, { t, dry, back, cargo, vac } = four[k]; near(`${k}, V4 empty ship`, a.shipDry, dry[0], .01); near(`${k}, V4 empty booster`, a.boostDry, dry[1], .01);
  for (const [what, x, y] of [["ship fuel", a.prop, t.ship_prop], ["booster fuel", a.boost, t.boost_prop], ["booster's way home", a.back, back], ["ship's landing fuel", a.keep, t.ship_reserve], ["sea-level engine", a.sl.sl, t.sl.sl], ["vacuum engine", a.vac.vac, t.vac.vac], ["tanker's cargo", P.CARGO4, cargo], ["vacuum engines", P.tankerWorld(P.W[k], true).vacN, vac]]) near(`${k}, V4 ${what}`, x, y, .01);
}
{ const q = { world: "earth", goal: "orbit", cargo: 0, start: 1798800000, tankers: 1, stay: 561600, pad: 72000, margin: .05, reserve: 26 }, give = tanker => P.plan({ ...q, tanker }).steps.find(s => s.tanker).give; near("V4 tanker against two of V3, t", give("v4"), 2 * give("v3"), .1); }
// 1c. the V4 lander's empty weight against starship-v4/src/moon4.py
const moon4 = JSON.parse(run(process.env.PYTHON || "python3", ["-c", "import json,moon4;print(json.dumps([moon4.dry('kerbin'),moon4.dry('earth')]))"], { cwd: path.join(top, "starship-v4/src"), env: { ...process.env, PYTHONDONTWRITEBYTECODE: "1" } }));
["kerbin", "earth"].forEach((k, i) => near(`${k}, V4 lander's empty mass`, P.dry(P.tankerWorld(P.W[k], true), "lander"), moon4[i], .01));
// 2. the burn for the moon: fly the found path under the planet's gravity alone and see where it ends (KSP does the same outside the moon's own zone)
for (const [k, t0] of [["kerbin", 0], ["kerbin", 4e5], ["earth", 1798000000], ["earth", 1799200000], ["rss", 1799200000]]) {
  const w = P.W[k], o = P.climbInto(k, t0), s = P.moonWindow(k, o, t0 + 6000), H = P.hohmann(w); let r = s.r1, v = s.v1, t = 0; const g = r => V.mul(r, -w.mu / V.len(r) ** 3);
  while (t < s.T - 1e-6) { const h = Math.min(s.T - t, .002 * Math.sqrt(V.len(r) ** 3 / w.mu)), a1 = g(r), r2 = V.add(r, V.mul(v, h / 2)), v2 = V.add(v, V.mul(a1, h / 2)), a2 = g(r2), r3 = V.add(r, V.mul(v2, h / 2)), v3 = V.add(v, V.mul(a2, h / 2)), a3 = g(r3), r4 = V.add(r, V.mul(v3, h)), v4 = V.add(v, V.mul(a3, h)), a4 = g(r4); r = V.add(r, V.mul(V.add(V.add(v, v4), V.mul(V.add(v2, v3), 2)), h / 6)); v = V.add(v, V.mul(V.add(V.add(a1, a4), V.mul(V.add(a2, a3), 2)), h / 6)); t += h; }
  near(`${k}, distance from ${w.moon}'s middle on arrival, km`, V.len(V.sub(r, P.moonAt(k, s.t + s.T)[0])) / 1e3, 0, 5); near(`${k}, burns against the textbook transfer, m/s`, s.total, H.out + H.into, k === "kerbin" ? 60 : 160);
}
// 3. the real Moon: Meeus's worked example (Astronomical Algorithms, example 47.a: 1992 April 12, 0h, distance 368,409.7 km, right ascension 134.688, declination 13.768), and how far off the launch site's turning is at a known moment
{ const r = P.moonAt("earth", Date.UTC(1992, 3, 12) / 1e3 - 59)[0]; near("real Moon, distance, km", V.len(r) / 1e3, 368409.7, 400); near("real Moon, right ascension", Math.atan2(r[1], r[0]) / P.RAD, 134.688, .3); near("real Moon, declination", Math.asin(r[2] / V.len(r)) / P.RAD, 13.768, .3); }
// 3b. a parked ship near the real Earth: step it along under the Earth's pull with its bulge, and compare speed, plane and place with the planner's formula
for (const t0 of [1798000000, 1799200000]) {
  const w = P.W.earth, o = P.climbInto("earth", t0); let [r, v] = P.at(o, o.t0), t = 0; near("parked ship's speed against a round orbit's, m/s", V.len(v), Math.sqrt(w.mu / V.len(r)), .01);
  const g = r => { const d = V.len(r), m = -w.mu / d ** 3, q = 1.5 * w.j2 * (w.r / d) ** 2, s = 5 * (r[2] / d) ** 2; return [m * r[0] * (1 + q * (1 - s)), m * r[1] * (1 + q * (1 - s)), m * r[2] * (1 + q * (3 - s))]; }, deg = (a, b) => Math.acos(Math.min(1, V.dot(V.unit(a), V.unit(b)))) / P.RAD;
  for (const days of [1, 7]) {
    for (; t < days * 86400; t += 10) { const h = 10, a1 = g(r), v2 = V.add(v, V.mul(a1, h / 2)), a2 = g(V.add(r, V.mul(v, h / 2))), v3 = V.add(v, V.mul(a2, h / 2)), a3 = g(V.add(r, V.mul(v2, h / 2))), v4 = V.add(v, V.mul(a3, h)), a4 = g(V.add(r, V.mul(v3, h))); r = V.add(r, V.mul(V.add(V.add(v, v4), V.mul(V.add(v2, v3), 2)), h / 6)); v = V.add(v, V.mul(V.add(V.add(a1, a4), V.mul(V.add(a2, a3), 2)), h / 6)); }
    const [p, u] = P.at(o, o.t0 + t); near(`  after ${days} days, plane, degrees`, deg(V.cross(r, v), V.cross(p, u)), 0, .1); near(`  after ${days} days, place, degrees`, deg(r, p), 0, 1);
  }
}
{ const a = P.capture(P.W.earth, 850), b = P.capture(P.W.rss, 850); near("real Moon against KSP's edge, extra braking, m/s", a - b, 30, 10); }
// 4. launch windows against Launch.cs, the code the game runs
const src = process.env.LAUNCH_SRC || path.join(top, "starship-refuel/src");
let mono = true; try { run("which", ["mcs"]); } catch { mono = false; }
if (!mono || !fs.existsSync(path.join(src, "Launch.cs"))) console.log("skipped: launch windows against Launch.cs (needs Mono and starship-refuel/src/Launch.cs)");
else {
  const d = fs.mkdtempSync(path.join(os.tmpdir(), "plan")), cases = [];
  for (let i = 0; i < 24; i++) { const k = i % 2 ? "earth" : "kerbin", w = { ...P.W[k] }, f = x => (Math.sin(i * 12.9898 + x) * 43758.5453) % 1, lat = w.lat, inc = Math.abs(lat) + Math.abs(f(1)) * .3, nd = f(2) * 6, nu = f(3) * 6, h = V.turn([0, -Math.sin(inc), Math.cos(inc)], [0, 0, 1], nd), a = V.turn([Math.cos(nd), Math.sin(nd), 0], h, nu); cases.push({ k, lat, r: w.r + w.park + Math.abs(f(4)) * 1e5, h, a }); }
  fs.writeFileSync(path.join(d, "t.cs"), `using System;using StarshipRefuel;static class T{static void Main(){var I=System.Globalization.CultureInfo.InvariantCulture;string l;while((l=Console.ReadLine())!=null){var s=l.Split(' ');var x=new double[s.Length];for(int i=0;i<x.Length;i++)x[i]=double.Parse(s[i],I);var a=new Launch{mu=x[0],height=x[1],lag=x[2],spin=x[3],axis=new V3(0,0,1)};a.Find(new V3(x[4],x[5],x[6]),new V3(x[7],x[8],x[9]),new V3(x[10],x[11],x[12]),60,4);Console.WriteLine(string.Join(" ",Array.ConvertAll(new[]{a.wait,a.miss,a.phase,a.cost,a.Heading(new V3(x[4],x[5],x[6]),new V3(0,0,1))},y=>y.ToString("R",I))));}}}`);
  run("mcs", ["-nowarn:219", "-out:" + d + "/t.exe", d + "/t.cs", ...["Launch.cs", "Meet.cs", "Dock.cs"].map(f => path.join(src, f))], { stdio: "pipe" }); const mine = [], input = [];
  for (const c of cases) { const w = P.W[c.k], j = w.j2; w.j2 = 0; const o = P.orbit(w, c.r, c.h, c.a, 0), [r, v] = P.at(o, 0), pad = [Math.cos(c.lat) * w.r, 0, Math.sin(c.lat) * w.r], padT = t => V.turn(pad, [0, 0, 1], 2 * Math.PI / w.day * t); mine.push(P.launchWindow(c.k, o, 0, 60, 4, padT)); input.push([w.mu, w.r + w.park, w.lag, 2 * Math.PI / w.day, ...pad, ...r, ...v].join(" ")); w.j2 = j; }
  const out = run("mono", [d + "/t.exe"], { input: input.join("\n") + "\n" }).toString().trim().split("\n").map(l => l.split(" ").map(Number)); let far = 0, dt = 0, dh = 0; out.forEach((o, i) => { const m = mine[i], a = m.cost + m.wait / 1500; far = Math.max(far, Math.abs(a - o[3])); dt = Math.max(dt, Math.abs(m.wait - o[0])); dh = Math.max(dh, Math.abs(m.heading - o[4])); });
  near("24 launch windows against Launch.cs, largest difference in cost, m/s", far, 0, .1); near("  in time, s", dt, 0, 5); near("  in heading, degrees", dh, 0, .1); fs.rmSync(d, { recursive: true });
}
// 5. whole plans: tanks never fill past the top, time never runs back, and one tanker fewer isn't enough
for (const world of ["kerbin", "earth"]) for (const goal of ["home", "orbit", "oneway"]) for (const cargo of [0, 50]) for (const [tanker, lander] of [["v3", "v3"], ["v4", "v3"], ["v4", "v4"]]) for (const sky of world === "earth" ? ["real", "ksp"] : [""]) {
  const e = world === "earth", q = { world, sky, goal, cargo, tanker, lander, start: e ? 1798800000 : 0, tankers: null, stay: e ? 561600 : 7200, pad: e ? 72000 : 3600, margin: .05, reserve: e ? 26 : 15 }, r = P.plan(q), s = r.steps; let ok = s.every((x, i) => x.left <= x.cap + .01 && x.end >= x.start && (!i || x.start >= s[i - 1].end - 1));
  if (r.ok && !r.two && r.tankers) ok = ok && !P.plan({ ...q, tankers: r.tankers - 1 }).ok; if (!ok) bad++; console.log((ok ? "ok     " : "WRONG  ") + `${world} ${sky} ${goal} ${cargo} t, ${tanker} tankers, ${lander} lander: ` + (r.ok ? `works with ${r.tankers} tankers, ${r.spare.toFixed(0)} t to spare` : `does not work (${r.spare.toFixed(0)} t)`) + `, ${((r.end - q.start) / 86400).toFixed(1)} days of 24 h`);
}
console.log(bad ? bad + " WRONG" : "all checks pass"); process.exit(bad ? 1 : 0);
