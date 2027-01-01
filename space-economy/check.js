// node check.js: checks the sums of econ.js. Exit code 1 when one fails.
const E = require("./econ.js"), P = require("../mission-planner/plan.js"), fs = require("fs"), path = require("path"), { exp, abs } = Math; let bad = 0;
const ok = (name, good, say = "") => { console.log((good ? "ok    " : "WRONG ") + name + (say ? ": " + say : "")); if (!good) bad++; }, near = (a, b, t) => abs(a - b) <= t;
// 1 the same ships as the Moon trip planner, which checks its own against the mod
const W = (P.W || P.worlds || {}).earth, src = W ? null : fs.readFileSync(path.join(__dirname, "../mission-planner/plan.js"), "utf8"), has = s => W ? true : src.includes(s);
if (W) { ok("V3 and V4 fuel as in the Moon planner", W.prop === E.SHIPS.v3.prop && W.v4.prop === E.SHIPS.v4.prop); ok("V4 tanker as in the Moon planner", near(W.v4.gives, E.SHIPS.v4.gives[0], 1)); ok("V4 empty weight inside our range", W.v4.shipDry >= E.SHIPS.v4.dry[1] && W.v4.shipDry <= E.SHIPS.v4.dry[2], W.v4.shipDry + " t"); }
else ok("ship figures as in the Moon planner", has("prop: 1600") && has("prop: 2560") && has("gives: 192.3") && has("shipDry: 131.086"));
// 2 each mining trip flown in 2,000 small burns instead of with the formula
for (const [place, from, reach] of [["moon", "low", "easy"], ["moon", "yard", "easiest"], ["moon", "yard", "harder"], ["leo", "low", "easiest"], ["mars", "yard", "easy"]]) {
  const q = { ...E.DEFAULT, place, reach, order: "both" }, x = E.middle(q), t = E.trip(q, x, from), ve = x.isp * 9.80665e-3, burn = (m, dv) => { for (let i = 0; i < 2000; i++) m -= m * (dv / 2000) / ve / (1 + dv / 4000 / ve); return m; };
  const out = place === "mars" ? x.out : from === "low" ? x.out : x.out - 3.2 + E.PLACES[place].off, back = x.back + (place === "leo" ? 3.2 : 0), after = place === "moon" && from === "low" ? x.home : 0;
  const start = t.D + t.need * E.KEEP; let m = burn(start, out) + t.iron; m = burn(m, back) - t.iron; if (after) m = burn(m, after); ok(`trip flown step by step, ${place} ${from} ${reach}`, near(m, t.D, .6), `${Math.round(t.iron)} t of iron on ${Math.round(t.need)} t of fuel, ends ${(m - t.D).toFixed(2)} t off empty`);
}
{ const q = { ...E.DEFAULT, place: "leo", reach: "easiest", rock: "dark", melt: "split" }, x = E.middle(q), t = E.trip(q, x, "yard"); let m = (t.D + 2560 * E.KEEP + t.own) / E.ratio(x.back + 3.2, x.isp) - t.own - t.yardOut * (1 - E.KEEP); m /= E.ratio(x.out, x.isp); ok("ship that fills its tanks where it mines comes round again empty", t.own > 0 && near(m, t.D, .6), `${Math.round(t.own)} t of iron a trip, ends ${(m - t.D).toFixed(2)} t off empty`); }
// 3 accuracy: against sums made by others. Nobody has mined an asteroid, so there is no flight to compare with
const keck = (5.5 + 1300) * (E.ratio(.17, 3000) - 1); ok("Keck study 2012, 1,300 t asteroid brought home on 0.17 km/s", near(keck, 7.7, .4), `${keck.toFixed(2)} t of fuel, study 7.7 t, off by ${((keck / 7.7 - 1) * 100).toFixed(1)} %`);
const ve = 3.7265, D = 181, r = exp(4 / ve), a = ((D + 2560) / r - D * r) / (r - 1); ok("mining ship's own sums (212 t of iron)", near(a, 212, 1), a.toFixed(0) + " t");
const mu = 398600.44, sun = 1.32712e11, au = 1.495979e8, aM = 1.523679 * au, vE = Math.sqrt(sun / au), vinf = Math.sqrt(sun * (2 / au - 2 / (au + aM))) - vE, leo = 6378 + 400, tmi = Math.sqrt(vinf ** 2 + 2 * mu / leo) - Math.sqrt(mu / leo);
ok("leaving for Mars, worked out from the orbits (Taylor 2022: 3.57 km/s)", near(tmi, 3.57, .1), tmi.toFixed(2) + " km/s"); ok("cargo to Mars orbit = Taylor's 3.57 + 1.88", near(E.PLACES.mars.to[0], 5.45, .001));
// 4 the years: nothing appears or gets lost
for (const place of ["leo", "moon", "mars"]) for (const order of ["earth", "iron", "fuel", "both"]) for (const grow of [false, true]) {
  const q = { ...E.DEFAULT, place, order, grow, again: grow, air: true }, z = E.run(q, E.middle(q), true), F = z.frames, last = F.at(-1); let fine = true;
  for (let i = 1; i < F.length; i++) if (F[i].launches < F[i - 1].launches || F[i].iron < -1e-6 || F[i].fuel < -1e-6 || F[i].launches - F[i - 1].launches > E.rateOf(q) * 5 / 365.25 + 1e-6 + (F[i - 1].launches === 0 ? 2 : 0)) fine = false;
  const lost = z.ironIn - z.usedIron - z.ironLeft; if (!fine || !near(lost, 0, 1e-3) || !Number.isFinite(z.launches)) ok(`books balance, ${place} ${order}${grow ? " growing" : ""}`, false, `iron missing ${lost}`);
}
ok("books balance in 24 setups: no iron lost, no stock below nothing, never more launches than allowed", !bad);
ok("small station from Earth in low orbit = the building plan's 119 flights", near(E.run({ ...E.DEFAULT, place: "leo", order: "earth" }, E.middle({ ...E.DEFAULT, place: "leo", order: "earth" })).launches, 119, .01));
let n = 0, nan = 0; for (const ship in E.SHIPS) for (const rock in E.ROCK) for (const melt in E.MELT) for (const reach in E.REACH) for (const build in E.BUILDS) { const q = { ...E.DEFAULT, ship, rock, melt, reach, build, order: "both" }, z = E.run(q, E.middle(q)); n++; if (![z.launches, z.cost, z.ironIn].every(Number.isFinite)) nan++; } ok(`${n} other choices give numbers`, !nan);
{ const q = { ...E.DEFAULT, place: "mars", order: "earth" }; ok("launch sites: approved limits hold, and add up", near(E.fromSite(q, "texas"), 25, 1e-9) && near(E.fromSite(q, "ksc"), 365.25 / 14, 1e-9) && E.fromSite({ ...q, pads: { ...q.pads, la: 10 } }, "la") === 0, E.rateOf(q).toFixed(1) + " launches a year");
  const L = E.limits(q), P = [1, 2, 5, 10, 17, 50].map(n => E.withPads(q, n)); ok("more pads never make it slower, and never beat the yard and the trip", P.every((v, i) => (v ?? 99) >= L.floor - 1e-9 && (!i || (v ?? 99) <= (P[i - 1] ?? 99) + 1e-9)) && near(L.launching + L.building + L.rest, L.all, 1e-9), `${P.map(v => v?.toFixed(1))} years, at least ${L.floor.toFixed(1)}`);
  ok("Mars floor by hand: next window, trip, and the yard's 5 t a day", near(L.floor, (780 + 260 + 3886 / 5) / 365.25, .05), L.floor.toFixed(2) + " years"); }
// 5 precision: 200 runs are enough
for (const order of ["earth", "iron", "both"]) { const q = { ...E.DEFAULT, order }, A = E.many(q, 200), B = E.many(q, 3000, 5), d = A.launches.map((v, i) => v / B.launches[i] - 1); ok(`200 runs against 3,000, ${order}`, d.every(v => abs(v) < .08), `${B.launches.map(v => Math.round(v)).join(" / ")} launches, off by ${d.map(v => (v * 100).toFixed(1)).join(", ")} %`); }
// 6 melting
ok("melting a tonne of iron: 0.35 MWh, as in the mining ship's sums", near((.62 * (1811 - 200) + 247) / 3600, E.HEAT.metal, .01)); ok("a mirror works less well far from the Sun", near(E.melt("mirror", 20, .85, 2.6).area / E.melt("mirror", 20, .85, 1).area, 6.76, .01));
{ const a = E.melt("arc", 1, 1).perTonne * 1000; ok("electric arc uses what steel mills use, 583 to 667 kWh a tonne", a > 583 && a < 667, a.toFixed(0) + " kWh"); const b = E.melt("micro", 1, 0).perTonne * 1000; ok("microwaves use what the lab test used, 5,000 kWh a tonne of rock", near(b, 5000, 50), b.toFixed(0) + " kWh"); }
ok("magnets first: less energy for the same iron", E.melt("arc", 20, .2, 1, 1, .1, true).kW < .6 * E.melt("arc", 20, .2).kW && E.melt("arc", 20, .2, 1, 1, .1, true).iron === E.melt("arc", 20, .2).iron);
ok("pulsed microwaves: same energy, bigger transmitter", near(E.melt("micro", 20, .18, 1, .25).kW, E.melt("micro", 20, .18, 1, 1).kW, 1e-9) && E.melt("micro", 20, .18, 1, .25).mass > E.melt("micro", 20, .18).mass);
// 7 the city on the Moon
{ const M = require("./moon.js"), q = M.DEFAULT, x = M.middle(q);
  for (const home in M.HOME) for (const ship in M.SHIPS) { const k = { ...q, home, ship }, y = M.middle(k), L = M.landing(k, y), ve = y.isp * 9.80665e-3, burn = (m, dv) => { for (let i = 0; i < 2000; i++) m -= m * (dv / 2000) / ve / (1 + dv / 4000 / ve); return m; };
    let m = burn(y.dry + L.cargo + 26 + L.fuel * E.KEEP, y.down) - L.cargo - 26 + L.oxygen; if (home !== "stay") m = burn(m, y.up); if (!near(m, y.dry, .6) || L.fuel > M.SHIPS[ship].prop + .01) ok(`Moon landing flown step by step, ${ship} ${home}`, false, m - y.dry); }
  ok("Moon landings flown step by step, there and home: 9 ways end with empty tanks", !bad);
  for (const c of [50, 100]) { const r = P.plan({ world: "earth", start: 0, tanker: "v4", goal: "oneway", tankers: null, cargo: c, stay: 432000, pad: 86400, margin: .05, reserve: 26, real: {} }), L = ((120 + c + 26) * (E.ratio(6, 372) - 1)) / E.KEEP / 192 + 1; ok(`launches to land ${c} t one way, against the Moon planner`, near(Math.ceil(L), r.launches, 1), `${L.toFixed(1)} here, ${r.launches} there`); }
  for (const made of [0, .5, .9]) for (const people of [100, 1000]) { const z = M.run({ ...q, made, people }, { ...M.middle({ ...q, made, people }) }); if (!near(z.landed + z.local - z.eaten, z.all, z.per.cargo) && !(z.landed + z.local - z.eaten > z.all)) ok("city books balance", false, `${z.landed + z.local - z.eaten} against ${z.all}`); if (made === 0 && z.local) ok("nothing made on the Moon", false); }
  ok("city: everything in it was landed or made there", !bad); const e = M.run({ ...q, made: 0, people: 1000 }, { ...M.middle({ ...q, made: 0 }), food: 0 }), by = (50000 / 200 + 20) * M.landing(q, x).launches / 100; ok("city from Earth alone, without food, by hand", near(e.years, by, .3), `${e.years.toFixed(1)} and ${by.toFixed(1)} years`);
  const A = M.many(q), B = M.many(q, 3000, 5), d = A.years.map((v, i) => v / B.years[i] - 1); ok("city: 200 runs against 3,000", d.every(v => abs(v) < .1), `${B.years.map(v => v.toFixed(1)).join(" / ")} years, off by ${d.map(v => (v * 100).toFixed(1)).join(", ")} %`); }
process.exit(bad ? 1 : 0);
