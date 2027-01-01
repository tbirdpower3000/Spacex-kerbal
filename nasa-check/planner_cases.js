// Writes what the Moon trip planner (mission-planner/plan.js) works out, so that GMAT can work the same things out by itself.
// node planner_cases.js > cases.json. Metres, seconds, m/s. Axes: the planner's own (north pole and equinox of the date).
const P = require("../mission-planner/plan.js"), DAY = 86400, start = Date.UTC(2027, 0, 5) / 1000, out = { moon: [], pad: [], drift: [], trips: [], homeward: [], transfers: P.hohmann(P.W.earth) };
for (let i = 0; i < 60; i++) { const t = start + i * 6.1 * DAY; out.moon.push({ t, r: P.moonAt("earth", t)[0], v: P.moonAt("earth", t)[1] }); if (i < 12) out.pad.push({ t, r: P.padAt("earth", t) }); }
{ const o = P.climbInto("earth", start); for (const d of [0, 1, 3, 7]) { const [r, v] = P.at(o, o.t0 + d * DAY); out.drift.push({ t: o.t0 + d * DAY, days: d, r, v }); } }
for (let i = 0; i < 12; i++) {
  const t0 = start + i * 29.3 * DAY, o = P.climbInto("earth", t0), w = P.moonWindow("earth", o, o.t0 + 600); if (!w) { out.trips.push({ t0, none: true }); continue; }
  const [r, v] = P.at(o, w.t); out.trips.push({ t0, t: w.t, T: w.T, r, v, burned: w.v1, out: w.out, into: w.into, vinf: w.vinf, r2: w.r2, moon: [.95, 1, 1.05].map(h => P.moonAt("earth", w.t + w.T * h)[0]) });
  const back = w.t + w.T + 7 * DAY, h = P.homeward("earth", back), m = P.moonAt("earth", back); out.homeward.push({ t: back, T: h.T, dv: h.dv, brake: h.brake, h: h.h, moon: m[0], moonV: m[1] });
}
console.log(JSON.stringify(out));
