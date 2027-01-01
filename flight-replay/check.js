// Tests the page's sums and its recordings, without the game or a browser.   node check.js
const A = require("assert"), F = require("./flights.js"), R = require("./replay.js"), near = (a, b, d, w) => A(Math.abs(a - b) <= d, `${w}: ${a}, expected ${b}`);
const [real, k2, k1, earth, e3, e2, e4] = ["flight16", "kerbin-2", "kerbin-1", "earth-1", "earth-3", "earth-2", "earth-4"].map(i => F.find(f => f.id === i));
for (const f of F) for (const w of ["booster", "ship"]) for (let i = 1; i < f[w].length; i++) A(f[w][i][0] > f[w][i - 1][0], `${f.id} ${w}: time runs backwards at ${f[w][i][0]}`);
// Flight 16 against the readings themselves (starship-sim/data)
const P = require("path").join(__dirname, "../starship-sim/data"), E = JSON.parse(require("fs").readFileSync(P + "/flight16-events.json")).events, ev = (k, v) => E.find(e => e.key === k && e.vehicle === v);
near(R.at(real.ship, 120).v * 3.6, 4825, 1, "Flight 16 speed at two minutes"); near(R.at(real.ship, 120).h, 39800, 1, "Flight 16 height at two minutes");
A.equal(real.split, ev("stage_sep", "ship").t); A.equal(real.marks.find(m => /engines off/.test(m[1]))[0], ev("seco", "ship").t); near(R.at(real.ship, 487).v * 3.6, ev("seco", "ship").value, 1, "speed at cutoff");
A.equal(R.state(real, "booster", 170).is, "none"); A.equal(R.state(real, "booster", 360).is, "none"); A.equal(R.state(real, "booster", 392).how, "caught"); A(R.at(real.ship, 250).est & 2, "the estimated height must be marked"); A.equal(R.at(real.ship, 5000), null);
// ours
near(R.at(k2.booster, k2.split).h, R.at(k2.ship, k2.split).h, 60, "both ships at separation"); A.equal(R.state(k2, "booster", 427).how, "caught"); A.equal(R.state(k2, "ship", 2526).how, "crashed"); A.equal(R.state(k1, "booster", 200).is, "none"); A.equal(R.chapters(earth).home, false); near(R.at(earth.ship, 120).h, 57500, 500, "real-Earth height at two minutes");
near(real.ends.ship[0] - R.passes(real.ship, 30000, true), 209, 3, "Flight 16's last 30 km");
// the three real-Earth flights home: they end where the landing record says, and the drag figures belong to the ship's own recording
near(e3.ends.ship[0], 90962.8, .1, "refueled ship's end"); near(e2.ends.ship[0], 114185.9 + 61128.24, 1, "tanker's end, on its launch's clock"); near(e4.ends.ship[0], 91033.9, .1, "V4's end"); near(e3.split, 132.4, .1, "separation");
for (const f of [e3, e2, e4]) for (const r of f.drag) { const p = R.at(f.ship, f.ends.ship[0] + r[0]); if (p) near(p.h, r[1], 60, f.id + " height under the drag figure at " + r[0]); }
const mean = (f, k) => f.drag.filter(r => r[1] < 70e3 && r[1] > 50e3).reduce((t, r) => t + r[k], 0); for (const f of [e3, e2, e4]) near(mean(f, 3) / mean(f, 2), 1.76, .06, f.id + " actual over expected drag, 70 to 50 km"); A(e2.drag.at(-1)[1] >= 25e3, "no drag figures after the tanker lost its attitude");
// recordings read straight from the game's files: a launch, the booster on its own clock, Starship, and an older flight that must stay out
const HEAD = "t_s,ut,world,role,pilot,altitude_m,speed_ms,climb_ms,lat,lon,lean_deg,air_kpa,mach,g,mass_t,fuel_t,throttle,hottest_pct\n", file = (name, off, role, T, z = 1000) => ({ name, text: HEAD + T.map(([t, v, h]) => [t - off, z + t, "Kerbin", role(t), "", h, v, ...Array(11).fill(0)].join()).join("\n") + "\n" });
const up = k2.ship.filter(r => r[0] <= 92), own = R.read([file("3_ship.csv", 0, () => "ship", k2.ship.filter(r => r[0] > 92)), file("1_launch.csv", 0, t => t <= k2.split ? "stack" : "ship", up), file("2_booster.csv", 76.5, () => "booster", k2.booster.filter(r => r[0] > 92)), file("0_old.csv", 0, () => "stack", up, 1)]);
near(own.split, k2.split, 1, "separation"); for (const t of [40, 200, 400]) { near(R.at(own.booster, t).h, R.at(k2.booster, t).h, 400, "booster height at " + t); near(R.at(own.ship, t).v, R.at(k2.ship, t).v, 6, "ship speed at " + t); }
A.equal(own.ends.booster[1], "down"); A.equal(own.ends.ship[1], "crashed"); A.throws(() => R.read([{ name: "x.csv", text: "a,b\n1,2\n" }]), /isn't a recording/); A.throws(() => R.read([file("s.csv", 0, () => "ship", k2.ship.filter(r => r[0] > 92))]), /launch file/);
// the other real flights, and the simulator beside the flight it stands for
for (const [id, v] of [["flight12", 149], ["flight13", 146], ["flight14", 149], ["flight15", 145]]) { const f = F.find(f => f.id === id); A.equal(f.kind, "real"); A.equal(f.split, v); near(R.at(f.ship, 60).v * 3.6, 1400, 250, id + " speed after a minute"); A.equal(R.chapters(f).home, id === "flight12"); A.equal(R.state(f, "booster", f.ends.booster[0] + 1).is, "down"); }
for (const f of F.filter(f => f.kind === "ksp")) { const s = F.find(s => s.id === f.sim); A(s && s.kind === "sim" && s.world === f.world, f.id + " needs a simulator flight on its planet"); near(s.split, f.split, 7, f.id + " separation against the simulator"); }
for (const s of F.filter(f => f.kind === "sim")) { A.equal(s.ends.booster[1], "caught"); A.equal(s.ends.ship[1], "caught"); near(R.at(s.ship, s.ends.ship[0]).v, 1, 2, s.id + " speed at the catch"); near(R.at(s.booster, s.split).h, R.at(s.ship, s.split).h, 900, s.id + " both ships at separation"); }
// the forecast: the saved one, its middle inside its range, and never shown as a real flight
const W = require("../flight-forecast/flight17.json"), P17 = F.find(f => f.id === "forecast17"); A.equal(P17.kind, "forecast"); A.equal(P17.band.length, W.bands.t.length); near(R.at(P17.ship, 120).v * 3.6, W.prediction.v120.middle, 40, "forecast speed at two minutes"); A.equal(R.chapters(P17).home, false);
P17.band.forEach((b, i) => { const r = P17.ship[i]; A(b[0] === r[0] && b[1] <= r[1] && r[1] <= b[2] && b[3] <= r[2] && r[2] <= b[4], "forecast outside its own range at " + b[0]); });
console.log("ALL AS EXPECTED");
