// Tests the page's sums and its recordings, without the game or a browser.   node check.js
const A = require("assert"), F = require("./flights.js"), R = require("./replay.js"), near = (a, b, d, w) => A(Math.abs(a - b) <= d, `${w}: ${a}, expected ${b}`);
const [real, k2, k1, earth] = F;
for (const f of F) for (const w of ["booster", "ship"]) for (let i = 1; i < f[w].length; i++) A(f[w][i][0] > f[w][i - 1][0], `${f.id} ${w}: time runs backwards at ${f[w][i][0]}`);
// Flight 16 against the readings themselves (starship-sim/data)
const P = require("path").join(__dirname, "../starship-sim/data"), E = JSON.parse(require("fs").readFileSync(P + "/flight16-events.json")).events, ev = (k, v) => E.find(e => e.key === k && e.vehicle === v);
near(R.at(real.ship, 120).v * 3.6, 4825, 1, "Flight 16 speed at two minutes"); near(R.at(real.ship, 120).h, 39800, 1, "Flight 16 height at two minutes");
A.equal(real.split, ev("stage_sep", "ship").t); A.equal(real.marks.find(m => /engines off/.test(m[1]))[0], ev("seco", "ship").t); near(R.at(real.ship, 487).v * 3.6, ev("seco", "ship").value, 1, "speed at cutoff");
A.equal(R.state(real, "booster", 170).is, "none"); A.equal(R.state(real, "booster", 360).is, "none"); A.equal(R.state(real, "booster", 392).how, "caught"); A(R.at(real.ship, 250).est & 2, "the estimated height must be marked"); A.equal(R.at(real.ship, 5000), null);
// ours
near(R.at(k2.booster, k2.split).h, R.at(k2.ship, k2.split).h, 60, "both ships at separation"); A.equal(R.state(k2, "booster", 427).how, "caught"); A.equal(R.state(k2, "ship", 2526).how, "crashed"); A.equal(R.state(k1, "booster", 200).is, "none"); A.equal(R.chapters(earth).home, false); near(R.at(earth.ship, 120).h, 57500, 500, "real-Earth height at two minutes");
near(real.ends.ship[0] - R.passes(real.ship, 30000, true), 209, 3, "Flight 16's last 30 km");
// recordings read straight from the game's files: a launch, the booster on its own clock, Starship, and an older flight that must stay out
const HEAD = "t_s,ut,world,role,pilot,altitude_m,speed_ms,climb_ms,lat,lon,lean_deg,air_kpa,mach,g,mass_t,fuel_t,throttle,hottest_pct\n", file = (name, off, role, T, z = 1000) => ({ name, text: HEAD + T.map(([t, v, h]) => [t - off, z + t, "Kerbin", role(t), "", h, v, ...Array(11).fill(0)].join()).join("\n") + "\n" });
const up = k2.ship.filter(r => r[0] <= 92), own = R.read([file("3_ship.csv", 0, () => "ship", k2.ship.filter(r => r[0] > 92)), file("1_launch.csv", 0, t => t <= k2.split ? "stack" : "ship", up), file("2_booster.csv", 76.5, () => "booster", k2.booster.filter(r => r[0] > 92)), file("0_old.csv", 0, () => "stack", up, 1)]);
near(own.split, k2.split, 1, "separation"); for (const t of [40, 200, 400]) { near(R.at(own.booster, t).h, R.at(k2.booster, t).h, 400, "booster height at " + t); near(R.at(own.ship, t).v, R.at(k2.ship, t).v, 6, "ship speed at " + t); }
A.equal(own.ends.booster[1], "down"); A.equal(own.ends.ship[1], "crashed"); A.throws(() => R.read([{ name: "x.csv", text: "a,b\n1,2\n" }]), /isn't a recording/); A.throws(() => R.read([file("s.csv", 0, () => "ship", k2.ship.filter(r => r[0] > 92))]), /launch file/);
console.log("ALL AS EXPECTED");
