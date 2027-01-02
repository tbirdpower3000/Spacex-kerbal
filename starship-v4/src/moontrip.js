// How many launches a Moon trip takes with V4's Moon lander and depot, next to V3's. On paper: the Moon trip planner's sums (mission-planner/plan.js).
//   node moontrip.js [--write]      (a few seconds; --write saves ../moontrip.json)
// Rules, the planner's own: 5 % extra on every burn, 26 t left in the lander at the end, 40 t (V4 52 t) in the crew ship for its landing, a V4 tanker hands over 192.3 t (from the 200 t SpaceX plans).
// Our estimates, not published by anyone: every weight of the V4 lander and depot (moon4.py), and the return by dips into the air (moon-return, 1,130 m/s of braking in place of about 3,130).
const fs = require("fs"), path = require("path"), P = require("../../mission-planner/plan.js"), { execFileSync } = require("child_process"), { exp, ceil, max } = Math, G0 = P.G0;
const MARGIN = 1.05, GAS = 1.0111, DIPS = 1130, KEEP = { v3: 40, v4: 52 }, SPARE = 26, GIVES = P.W.earth.v4.gives, CARGO = 200; let bad = 0;
const near = (what, a, b, tol) => { if (!(Math.abs(a - b) <= tol)) { bad++; console.log(`WRONG  ${what}: ${a} against ${b}`); } };
// the planner's weights against moon4.py
const py = JSON.parse(execFileSync(process.env.PYTHON || "python3", ["-c", "import json,moon4;print(json.dumps({w:dict(l=moon4.dry(w),d=moon4.depot_dry(w),boil=moon4.m.BOIL['depot_tank'][0]) for w in ('kerbin','earth')}))"], { cwd: __dirname, env: { ...process.env, PYTHONDONTWRITEBYTECODE: "1" } }));
for (const k of ["kerbin", "earth"]) near(k + " V4 lander's empty weight", P.dry(P.tankerWorld(P.W[k], true), "lander"), py[k].l, .01);
near("V4 lander's boil-off", P.W.earth.v4.boil, py.earth.boil, .001);
// whole trips, launch by launch, by the planner
const E = { world: "earth", start: 1798800000, tankers: null, stay: 561600, pad: 72000, margin: .05, reserve: SPARE, tanker: "v4" }, M = { world: "kerbin", start: 0, tankers: null, stay: 7200, pad: 3600, margin: .05, reserve: 15, tanker: "v4" };
const trip = q => { const r = P.plan(q), land = r.steps.find(s => s.act === "land"); return { ok: r.ok, tankers: r.tankers, launches: r.launches, to_lander: r.steps.filter(s => s.tanker && s.shipId === "lander").length, spare: +r.spare.toFixed(0), touchdown_t: r.ok ? Math.round(land.left) : null }; };
const out = { rules: { margin: .05, lander_keeps_t: SPARE, crew_ship_keeps_t: KEEP, tanker_gives_t: GIVES, dips_braking_ms: DIPS }, trips: [] };
for (const [name, base] of [["Moon, KSP real Earth", { ...E, sky: "ksp" }], ["Moon, real sky", { ...E, sky: "real" }], ["Mun", M]]) for (const goal of ["oneway", "orbit", "home"]) for (const cargo of [0, 50, 100, 200]) for (const lander of ["v3", "v4"]) out.trips.push({ where: name, goal, cargo, lander, ...trip({ ...base, goal, cargo, lander }) });
// the same with the fuel as a plain number, for the cases the planner doesn't know: return by dips, and a depot filled first
const home = P.plan({ ...E, sky: "ksp", goal: "home", cargo: 0 }), dv = id => home.steps.find(s => s.id === id).dv, w3 = P.W.rss, w4 = P.tankerWorld(w3, true), after = (f, m, v) => m / exp(v * MARGIN / G0 / P.raptors(f).isp);
function lander(f, dry) { return fuel => { let m = after(f, after(f, dry + fuel, dv("l-leave")), dv("l-arrive")); if (m < dry) return -1; m -= P.descent(f, m).fuel * MARGIN; return m; }; }
function needs(f, empty, cargo) { const d = empty + cargo; return least(x => { let m = lander(f, d)(x); if (m < d) return -1; m -= cargo; m -= P.ascent(f, m).fuel * MARGIN; return after(f, m, 60) - empty; }, SPARE); }      // the cargo stays on the Moon
function crew(f, empty, brake, keep) { return least(x => { let m = empty + x; for (const v of [dv("c-leave"), dv("c-arrive"), 60, dv("c-home"), brake]) m = after(f, m, v); return m - empty; }, keep); }
function least(f, keep) { let lo = 0, hi = 9000; for (let i = 0; i < 60; i++) { const x = (lo + hi) / 2; if (f(x) < keep) lo = x; else hi = x; } return hi; }
const arrives = (f, d) => P.toOrbit(f, d + f.prop) - d - f.hold;
const L = [["v3", w3], ["v4", w4]].map(([id, f]) => ({ id, f, dry: P.dry(f, "lander") })), C = { f: w3, dry: P.dry(w3, "crew") }, row = (dry, f, cargo, fuel) => ({ fuel_t: Math.round(fuel), tank_t: f.prop, fits: fuel <= f.prop, arrives_t: Math.round(arrives(f, dry + cargo)), tankers: max(0, (fuel - arrives(f, dry + cargo)) / GIVES) });
out.landed_and_left = []; for (const l of L) for (const cargo of [0, 50, 100, 150, 200]) out.landed_and_left.push({ lander: l.id, cargo, ...row(l.dry, l.f, cargo, needs(l.f, l.dry, cargo)) });
out.crew = ["engines", "dips"].map(how => ({ how, ...row(C.dry, C.f, 0, crew(C.f, C.dry, how === "dips" ? DIPS : dv("c-brake"), KEEP.v3)) }));
// depot first: it arrives with what its own climb leaves, tankers fill it, then it fills the lander and the crew ship in one docking each
const D = py.earth.d, depotHas = P.toOrbit(w4, D + w4.prop + CARGO) - D - w4.hold, totals = []; out.depot = { empty_t: +D.toFixed(1), holds_t: w4.prop + CARGO, arrives_t: Math.round(depotHas) };
for (const l of L) for (const c of out.crew) for (const cargo of [0, 100]) {
  const a = out.landed_and_left.find(x => x.lander === l.id && x.cargo === cargo); if (!a.fits) { totals.push({ lander: l.id, home: c.how, cargo, fits: false }); continue; }
  const direct = ceil(a.tankers - 1e-9) + ceil(c.tankers - 1e-9), give = (a.fuel_t - a.arrives_t + c.fuel_t - c.arrives_t) * GAS, pooled = ceil((give - depotHas) / GIVES), again = ceil(give / GIVES); totals.push({ lander: l.id, home: c.how, cargo, fits: true, tankers: direct, launches: direct + 2, with_new_depot: pooled + 3, with_depot_already_up: again + 2, depot_big_enough_in_one_fill: give <= w4.prop + CARGO });
}
out.totals = totals;
// the plain sums have to agree with the planner where both know the case
for (const l of L) { const a = out.landed_and_left.find(x => x.lander === l.id && !x.cargo), b = out.trips.find(t => t.where === "Moon, KSP real Earth" && t.goal === "orbit" && t.lander === l.id && !t.cargo); near(l.id + " lander's tankers, sums against planner", ceil(a.tankers), b.tankers, 0); }
console.log("\nwhole trips by the planner, V4 tankers (tanker flights / launches; lander's tankers in brackets)"); for (const w of ["Moon, KSP real Earth", "Moon, real sky", "Mun"]) for (const g of ["oneway", "orbit", "home"]) for (const c of [0, 50, 100, 200]) console.log(w.padEnd(22), g.padEnd(7), String(c).padStart(4) + " t ", ["v3", "v4"].map(l => { const t = out.trips.find(x => x.where === w && x.goal === g && x.cargo === c && x.lander === l); return l + " lander: " + (t.ok ? `${t.tankers} / ${t.launches} (${t.to_lander}), ${t.spare} t spare, touches down with ${t.touchdown_t} t` : "no").padEnd(50); }).join("  "));
console.log("\nland with cargo, leave it there, back to low Moon orbit"); console.table(out.landed_and_left); console.log("crew ship there and back"); console.table(out.crew); console.log("depot", out.depot); console.table(totals);
if (process.argv.includes("--write")) fs.writeFileSync(path.join(__dirname, "..", "moontrip.json"), JSON.stringify(out, null, 1) + "\n");
console.log(bad ? bad + " WRONG" : "all checks pass"); process.exit(bad ? 1 : 0);
