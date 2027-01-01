// How many tanker flights does the real Moon trip take, and what would bring it to Elon Musk's "6 to 8"?   node tankers.js [json]
// Same rocket sums as mission-planner/plan.js: real burns, 5 % extra on each, the planner's reserves. Nothing is tuned to reach a number.
// Musk's words (October 2026, answering a NASA adviser's "around 22"): "more like 6 to 8". No fuel per flight, orbit or ship version was given with it.
//   https://teslanorth.com/2026/10/22/elon-starship-moon-refueling-estimate/   https://keeptrack.space/x-report/spacex-brief-2026-10-23
const P = require("../../mission-planner/plan.js"), w = P.W.earth, G0 = P.G0, isp = P.raptors(w).isp, K = 1.05, { exp, ceil, max } = Math;
const base = P.plan({ world: "earth", goal: "home", cargo: 0, start: 1798800000, tankers: null, stay: 561600, pad: 72000, margin: .05, reserve: 26 }), step = id => base.steps.find(s => s.id === id), dv = id => step(id).dv;
const V3 = step("l-tanker2").give, V4 = V3 * 2;       // t handed over by one tanker. V4: planned 200 t to orbit against V3's 100 t (https://en.wikipedia.org/wiki/SpaceX_Starship), the same share lost on the way
const DAY = 86400, boil = days => w.boil * days, burn = (m, v) => m / exp(v * K / G0 / isp);
/** fuel left at the end (t) of a trip that starts from low Earth orbit with `fuel` aboard */
function lander(fuel, o) {
  let m = o.dry + fuel; m = burn(m, dv("l-leave")); m -= boil(5); if (o.meet) { m = burn(m, o.meet.into); m = burn(m, o.meet.down); } else m = burn(m, dv("l-arrive"));
  if (m < o.dry) return -1; m -= P.descent(w, m).fuel * K + boil(7.5); if (m < o.dry) return -1; m -= P.ascent(w, m).fuel * K; if (o.meet) m = burn(m, o.meet.up); return m - o.dry;
}
function crew(fuel, o) { let m = o.dry + fuel; m = burn(m, dv("c-leave")); m -= boil(5); m = burn(m, dv("c-arrive")); m = burn(m, 60); m -= boil(9); m = burn(m, dv("c-home")); m -= boil(5); m = burn(m, o.brake); return m - o.dry; }
function flights(trip, o) {
  let lo = 0, hi = 6000; for (let i = 0; i < 50; i++) { const f = (lo + hi) / 2; if (trip(f, o) < o.keep) lo = f; else hi = f; }
  const left = P.toOrbit(w, o.dry + w.prop) - o.dry - w.hold; let n = 0; for (let i = 0; i < 60; i++) n = max(0, (hi + boil(n * 20 / 24) - left) / o.give);      // boiling while the tankers come, one every 20 hours
  return { fuel: Math.round(hi), n: ceil(n - 1e-6), exact: +n.toFixed(1), fits: hi <= w.prop };
}
const L = P.dry(w, "lander"), C = P.dry(w, "crew"), brake = dv("c-brake"), out = [];
function show(name, trip, o) { const r = flights(trip, o); out.push({ name, ...r }); console.log(name.padEnd(74), String(r.fuel).padStart(5) + " t", String(r.n).padStart(3), "(" + r.exact + ")", r.fits ? "" : "DOESN'T FIT in 1,600 t tanks"); return r; }
// Where Orion could wait instead: the halo orbit (round figures from textbooks: 450 m/s in, 2,750 m/s each way to the ground), or the polar orbit 100 x 6,500 km high that Artemis IV may use
// (https://en.wikipedia.org/wiki/Artemis_IV). m/s in, and extra m/s down and up against low orbit.
const q = w.mr + w.low, stretch = Math.sqrt(w.mm * (2 / q - 2 / (2 * q + 6.4e6))) - Math.sqrt(w.mm / q), halo = { into: 450, down: 850, up: 900 }, oval = { into: dv("l-arrive") - stretch, down: stretch, up: stretch };
console.log(`one V3 tanker hands over ${V3.toFixed(0)} t, one V4 tanker about ${V4.toFixed(0)} t\n\nLANDING and back up to the crew ship`.padEnd(76)); const l = { dry: L, keep: 26, give: V3 };
show("today: V3 tankers, low Moon orbit", lander, l); show("V4 tankers", lander, { ...l, give: V4 }); show("V3 tankers, meeting in the halo orbit instead", lander, { ...l, meet: halo }); show("V4 tankers, meeting in the halo orbit instead", lander, { ...l, meet: halo, give: V4 });
show("V3 tankers, meeting in the 100 x 6,500 km orbit", lander, { ...l, meet: oval }); show("V4 tankers, meeting in the 100 x 6,500 km orbit", lander, { ...l, meet: oval, give: V4 });
for (const d of [90, 80]) { show(`V3 tankers, lander of ${d} t instead of ${L.toFixed(0)} t`, lander, { ...l, dry: d }); show(`V4 tankers, lander of ${d} t`, lander, { ...l, dry: d, give: V4 }); }
console.log("\nCREW HOME in the crewed Starship"); const c = { dry: C, keep: 40, give: V3, brake };
show("today: V3 tankers, engines brake into low orbit", crew, c); show("V4 tankers", crew, { ...c, give: V4 });
const some = max(0, brake - 600); show("V3 tankers, engines brake to 8.4 km/s, air does the rest", crew, { ...c, brake: some }); show("V4 tankers, engines brake to 8.4 km/s, air does the rest", crew, { ...c, brake: some, give: V4 });
show("V3 tankers, engines brake 1,130 m/s, dips into the air do the rest", crew, { ...c, brake: 1130 }); show("V4 tankers, engines brake 1,130 m/s, dips do the rest", crew, { ...c, brake: 1130, give: V4 }); // ../../moon-return
show("V3 tankers, no engine braking (our heat shield fails)", crew, { ...c, brake: 0 }); show("V4 tankers, no engine braking (our heat shield fails)", crew, { ...c, brake: 0, give: V4 });
for (const n of [8, 6]) { const r = (d, g) => flights(lander, { ...l, dry: d, give: g }).n <= n; let g = 90; while (!r(L, g)) g += 1; console.log(`\n${n} flights for the landing need tankers that hand over ${g} t each, at today's lander weight`); }
console.log("planner, for comparison:", base.steps.filter(s => /^l-tanker/.test(s.id)).length, "+", base.steps.filter(s => /^c-tanker/.test(s.id)).length);
if (process.argv[2] === "json") require("fs").writeFileSync(__dirname + "/../out/tankers.json", JSON.stringify(out, null, 1));
