// A self-growing city on the Moon: how many launches and years, with and without the Moon's own material. Needs econ.js.
// Same rules as econ.js: [middle, low, high], P = published, E = our estimate, O = our own design. Sources are in README.md.
(function (root) {
const E = typeof module !== "undefined" ? require("./econ.js") : root.Econ, { min, max } = Math, { ratio, KEEP } = E, STEP = 1 / 48, LIMIT = 60;
const SHIPS = {      // dry: as a lander, E; cargo P for V3 (100 t, NASA's lander); V4's 200 t is its planned load to orbit
  v3: { name: "Starship V3", dry: [120, 105, 140], cargo: 100, prop: 1600 }, v4: { name: "Starship V4", dry: [142, 125, 165], cargo: 200, prop: 2560 }, big: { name: "Twice V4", dry: [275, 240, 320], cargo: 400, prop: 5120 } };
const HOME = { earth: "Fly home on fuel from Earth", oxygen: "Fly home, oxygen made on the Moon", stay: "Stay on the Moon" };
const OXYGEN = .78, HOLD = 26, SEATS = 50;   // share of oxygen in the fuel; t kept for landing, as in the Moon planner; E people on one ship
const COMMON = { isp: [372, 365, 378], gives: [192, 170, 220], down: [6, 5.85, 6.2], up: [2.75, 2.6, 2.9],       // km/s from low Earth orbit to the ground, and from there to Earth's air
  each: [50, 25, 100],       // E: t of city for each person. The space station has about 60
  out: [.5, .13, 1],         // t a year made by a tonne of machines. P both ends: Metzger 2013 (12 t grow to 156 t in 20 years), NASA's 1980 study (100 t make 100 t a year)
  food: [.5, .2, 1] };       // E: t a year from Earth for each person, with nearly all water and air used again
const LABEL = { ...E.LABEL, down: "fuel to land on the Moon", up: "fuel to fly home", each: "how heavy the city is per person", out: "how much the Moon's machines make", food: "supplies people need", made: "how much can be made on the Moon", dry: "empty weight of the ships" };
const DEFAULT = { people: 1000, rate: 100, ship: "v4", home: "earth", made: .9, grow: .5 };
function inputs(q) { const o = { ...COMMON, dry: SHIPS[q.ship].dry }; if (q.made > 0) o.made = [q.made, max(0, q.made - .1), min(.98, q.made + .05)]; else delete o.out; if (q.home === "stay") delete o.up; return o; }
const middle = q => Object.fromEntries(Object.entries(inputs(q)).map(([k, v]) => [k, v[0]]));
/** launches for one landing: the ship and the tankers that fill it in low Earth orbit */
function landing(q, x) {
  const s = SHIPS[q.ship], back = q.home === "stay" ? 0 : x.dry * (ratio(x.up, x.isp) - 1), carry = q.home === "oxygen" ? back * (1 - OXYGEN) : back, r = ratio(x.down, x.isp) - 1;
  const cargo = max(0, min(s.cargo, (s.prop * KEEP - carry) / r - x.dry - HOLD - carry)), fuel = ((x.dry + cargo + HOLD + carry) * r + carry) / KEEP;      // less cargo when the tanks are too small
  return { launches: 1 + fuel / x.gives, fuel, cargo, back, oxygen: q.home === "oxygen" ? back * OXYGEN : 0 };
}
/** one run. New things need `made` from the Moon and the rest from Earth; what the Moon can't make in time comes ready-made from Earth */
function run(q, x, log) {
  const goal = q.people * x.each, L = landing(q, x), cargo = L.cargo, made = x.made || 0, old = []; let t = 0, M = 0, all = 0, people = 0, launches = 0, landed = 0, local = 0, eaten = 0, trips = 0, self = null, owed = 0; const frames = [{ t: 0, all: 0, launches: 0 }];
  for (; t < LIMIT && all < goal - 1e-6;) {
    let n = q.rate * STEP / L.launches, crew = min(n, owed / SEATS); owed -= crew * SEATS; people += crew * SEATS; trips += n; launches += q.rate * STEP; n -= crew;
    const food = people * x.food * STEP, earth = max(0, n * cargo - food); landed += n * cargo; eaten += min(food, n * cargo);
    old.push(M); const ready = old.length > 48 ? old[old.length - 49] : 0, can = max(0, ready * (x.out || 0) * STEP - (n + crew) * L.oxygen);      // a year to set machines up (NASA's study)
    const fresh = min(can + earth, made < 1 ? earth / (1 - made) : 1e9, goal - all), own = min(can, fresh * made); local += own; all += fresh; if (q.made > 0) M += fresh * q.grow;
    owed += fresh / goal * q.people; t += STEP; if (self === null && own > earth) self = t; if (log) frames.push({ t, all, launches });
  }
  const ok = all >= goal - 1e-6; return { years: ok ? t : null, launches, landings: trips, landed, local, eaten, all, goal, self, people, frames, per: L };
}
const pick = (a, p) => [...a].sort((u, v) => u - v)[min(a.length - 1, Math.floor(p * a.length))];
function many(q, n = 200, seed = 7) {
  const I = inputs(q), R = E.rng(seed), X = [], runs = []; for (let i = 0; i < n; i++) { const x = {}; for (const k in I) x[k] = I[k][1] + (I[k][2] - I[k][1]) * R(); X.push(x); runs.push(run(q, x)); }
  const late = LIMIT + 1, band = f => [.5, .05, .95].map(p => pick(runs.map(f), p)), why = Object.keys(I).map(k => ({ key: k, label: LABEL[k], share: E.share(X.map(x => x[k]), runs.map(r => r.years ?? late)) })).filter(e => e.share > .03).sort((a, b) => b.share - a.share).slice(0, 3);
  return { q, finished: runs.filter(r => r.years !== null).length / n, years: band(r => r.years ?? late), launches: band(r => r.launches), landings: band(r => r.landings), landed: band(r => r.landed), local: band(r => r.local), self: band(r => r.self ?? late), why };
}
const api = { SHIPS, HOME, DEFAULT, LIMIT, inputs, middle, landing, run, many }; if (typeof module !== "undefined") module.exports = api; else root.MoonCity = api;
})(typeof self !== "undefined" ? self : this);
