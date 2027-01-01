// Space economy simulator: the sums. No page code here, so check.js can run it in Node.
// Tonnes, km/s, days, launches. P = published, E = our estimate, O = our own design. Sources are in README.md.
// Every uncertain input is [middle, low, high]; a run draws each one evenly between low and high.
(function (root) {
const G0 = 9.80665e-3, { exp, min, max, ceil, sqrt } = Math, YEAR = 365.25, STEP = 5;
const ratio = (dv, isp) => exp(dv / G0 / isp);

const SHIPS = {      // dry E; prop P for V3 and V4; gives: fuel one tanker hands over; bays: whole station barrels a flight; cap: iron that still fits inside, t
  v3: { name: "Starship V3", prop: 1600, dry: [120, 100, 140], gives: [96, 85, 110], bays: 1, cap: 2000 },
  v4: { name: "Starship V4", prop: 2560, dry: [150, 131, 175], gives: [192, 170, 220], bays: 1, cap: 2000 },       // V4's bay is V3's (starship-v4)
  big: { name: "Twice V4", prop: 5120, dry: [290, 250, 340], gives: [384, 340, 440], bays: 2, cap: 4000 } };        // O: nobody has announced it
const BUILDS = {     // starship, space-station/src/sizes.py: O
  small: { name: "Small wheel station", mass: 3886, loads: 119 }, large: { name: "Large wheel station", mass: 11111, loads: 340 }, own: { name: "Your own", mass: 2000, loads: 61 } };
const PLACES = {     // to: from low Earth orbit, for cargo; home: back to Earth's air, empty; off: from there to leaving Earth altogether; days: cargo's way out
  leo: { name: "Low Earth orbit", to: [0, 0, 0], home: [.1, .05, .15], off: 3.2, days: 1 },
  moon: { name: "Around the Moon", to: [3.63, 3.5, 3.75], home: [.45, .4, .7], off: .45, days: 5 },                // P Gateway's orbit
  mars: { name: "Around Mars", to: [5.45, 5.3, 5.6], home: null, off: 0, days: 260 } };                            // P Phobos's orbit; cargo ships stay there
const REACH = {      // out: from low Earth orbit; back: to the edge of Earth's pull, where the Moon helps to catch it
  easiest: { name: "Easiest", out: [4.25, 4, 4.5], back: [.4, .17, .6] }, easy: { name: "Easy", out: [4.6, 4.3, 4.9], back: [.9, .6, 1.2] }, harder: { name: "Harder", out: [5.2, 4.8, 5.6], back: [1.7, 1.2, 2.2] } };
const BELT = { out: [4, 3.5, 4.5], back: [4, 3.5, 4.5] };                                                         // from Phobos's orbit, each way
const ROCK = { metal: { name: "Metal", iron: [.85, .7, .95] }, stony: { name: "Stony", iron: [.2, .1, .3], bound: .1 },     // P 85 % in two asteroids; P stony, from meteorites; E the rest
  dark: { name: "Dark, with water and carbon", iron: [.02, .005, .04], bound: .18, fuel: true } };      // bound: iron locked up in minerals, which only current through the melt (or much fuel) sets free
// Ways to get the iron out. eff: share of the energy that ends up as heat in metal or rock; kit: t of equipment for each MW used; sun: runs on sunlight itself, else on solar panels; get: share of the loose metal that comes out
// P: the arc (583 to 667 kWh a tonne in steel mills) and the energy to melt and to boil iron. Microwaves: one lab test, 900 kJ for 50 g. The rest is E.
const MELT = {
  mirror: { name: "Sunlight and mirrors", eff: { metal: .5, rock: .5 }, kit: 0, sun: true, get: .9, say: "A big thin mirror aims sunlight at the rock. Light and simple, but weak far from the Sun." },
  coil: { name: "Induction coils", eff: { metal: .6, rock: .15 }, kit: 3, get: .95, say: "A coil makes currents inside the metal, so the metal heats itself. Rock hardly reacts." },
  micro: { name: "Microwaves", eff: { metal: .1, rock: .114 }, kit: 4, get: .8, pulse: true, say: "Crushed rock soaks microwaves up. Solid iron mostly throws them back. The energy is from one small lab test on imitation Moon soil, so a big oven should do better." },
  arc: { name: "Electric arc", eff: { metal: .57, rock: .57 }, kit: 3, get: .9, say: "A hot spark, as in a steel mill on Earth, with the energy real mills use. Needs rods that wear out." },
  split: { name: "Melt and split with current", eff: { metal: .55, rock: .55 }, kit: 6, get: .95, bound: true, say: "Current through molten rock also frees iron that is locked up as rust-like minerals, and gives oxygen." },
  gas: { name: "Gas, no melting", eff: { metal: .5, rock: .5 }, kit: 12, get: .9, cold: .25, say: "Carbon monoxide carries iron away as a gas at oven heat and drops it as pure metal. Little energy, more plant." },
  laser: { name: "Laser pulses tuned to iron", eff: { metal: .3, rock: .3 }, kit: 8, get: .8, pulse: true, vapor: 2.4, say: "A laser can only pick out one element once it is vapor, so the iron has to boil. That takes about seven times the energy of melting it, even if no rock boils with it." } };
const HEAT = { metal: .35, rock: .57 };      // MWh to melt a tonne, from deep cold: specific heat and heat of melting
const PANEL = 10, MIRROR = 1.5;              // E: kg for each kW of solar panels near Earth; kg for each m2 of mirror and frame
/** what melting needs. tonnes: rock a day; iron: share of loose metal in it; sun: distance from the Sun (1 = Earth's); on: share of the time pulsed methods are on; sort: crush the rock and pull the metal out with magnets first */
function melt(way, tonnes, iron, sun = 1, on = 1, bound = iron < .05 ? .18 : iron < .5 ? .1 : 0, sort = false) {
  const m = MELT[way], extra = m.bound ? bound * .8 : 0, c = m.cold || 1, rock = (1 - iron) * (sort && !m.bound ? .1 : 1);      // E: magnets leave a tenth of the rock in
  const perDay = tonnes * (m.vapor ? iron * m.vapor / m.eff.metal : iron * HEAT.metal * c / m.eff.metal + rock * HEAT.rock * c / m.eff.rock + extra * 4), kW = perDay / 24 * 1000;
  const area = m.sun ? kW / (1.361 / sun ** 2) : 0, peak = m.pulse ? kW / on : kW;
  return { kW, peak, area, across: 2 * sqrt(area / Math.PI), mass: m.sun ? area * MIRROR / 1000 : kW * PANEL * sun ** 2 / 1000 + peak * m.kit / 1000, perTonne: perDay / tonnes, iron: tonnes * (iron * m.get + extra) };
}
// Starship's launch sites. pads: what we start with; cap: launches a year the US government has approved (P); null: nothing approved yet
const SITES = { texas: { name: "Starbase, Texas", pads: 2, cap: 25 }, ksc: { name: "Kennedy, pad 39A", pads: 1, cap: 44 }, cape: { name: "Cape Canaveral, pad 37", pads: 2, cap: 76 }, la: { name: "Starbase Louisiana", pads: 0, cap: 0 } };
/** launches a year from one site, and from all of them. q.pace: days between launches from one pad; q.legal: stop at what is approved */
const fromSite = (q, k) => min(q.pads[k] * YEAR / q.pace, q.legal ? SITES[k].cap : 1e9), rateOf = q => q.rate ?? Object.keys(SITES).reduce((s, k) => s + fromSite(q, k), 0);
const ORDER = { earth: "Everything from Earth", iron: "Iron first", fuel: "Fuel first", both: "Iron and fuel together" };
const COMMON = {     // the rest of what nobody knows
  isp: [372, 365, 378], gear: [80, 40, 120], dig: [20, 10, 35], yield: [.15, .08, .2], local: [.5, .35, .65], trip: [300, 200, 400], belt: [648, 500, 800], wait: [180, 60, 300], heat: [1, .5, 2],
  dense: [.15, .1, .2], yard: [300, 150, 500], build: [5, 3, 8] };
const LABEL = { isp: "engine efficiency", gear: "weight of the mining gear", heat: "weight of the melting equipment", dig: "how fast the ship digs", yield: "fuel made from a tonne of dark rock", local: "how much can be made from local iron", trip: "travel time", belt: "travel time", wait: "waiting for the next asteroid",
  dense: "how tightly cargo packs", yard: "weight of the yard's machines", build: "how fast the yard builds", dry: "empty weight of the ships", gives: "fuel a tanker delivers", to: "fuel to get cargo there", home: "fuel for cargo ships' way back", out: "fuel to reach the asteroid", back: "fuel to bring the load home", iron: "iron in the rock" };
const BAY = 481;     // m3: the room one whole barrel takes, 7.5 m wide and 10.9 m long
const KEEP = .97;    // share of the tanks that can be used
const LAND = 40, WINDOW = 780;      // t to land a cargo ship (E); days between chances to leave for Mars; the clock starts just after one

/** every uncertain input with its range, for one setup */
function inputs(q) {
  const s = SHIPS[q.ship], p = PLACES[q.place], r = q.place === "mars" ? BELT : REACH[q.reach], o = { ...COMMON, dry: s.dry, gives: s.gives, to: p.to, out: r.out, back: r.back, iron: ROCK[q.rock].iron };
  if (p.home) o.home = p.home; if (q.local != null) o.local = [q.local, max(.05, q.local - .15), min(.95, q.local + .15)];
  if (q.speed) o.build = [q.speed, .6 * q.speed, 1.6 * q.speed]; delete o[q.place === "mars" ? "trip" : "belt"]; if (q.place === "leo") delete o.to;
  if (q.order === "earth") for (const k of ["gear", "dig", "yield", "local", "trip", "belt", "wait", "heat", "dense", "yard", "out", "back", "iron"]) delete o[k]; else if (q.order === "iron" && q.rock !== "dark") delete o.yield; return o;
}
const middle = q => Object.fromEntries(Object.entries(inputs(q)).map(([k, v]) => [k, v[0]]));

/** launches to bring one cargo load of m tonnes to the yard: the ship, and the tankers that fill it in low Earth orbit */
function deliver(q, x, m) {
  if (q.place === "leo") return 1; const r = ratio(x.to, x.isp), home = q.place === "moon" ? (x.dry + LAND) * (ratio(x.home, x.isp) - 1) + LAND : 0;
  return 1 + ((x.dry + m + home) * (r - 1) + home) / KEEP / x.gives;
}
/** what one mining trip takes and brings. from: "low" = filled in low Earth orbit, "yard" = filled at the yard */
function trip(q, x, from) {
  const s = SHIPS[q.ship], far = q.place === "mars", leo = q.place === "leo", K = ROCK[q.rock], M = melt(q.melt, x.dig, x.iron, far ? 2.6 : 1, 1, K.bound || 0), D = x.dry + x.gear + M.mass * x.heat, off = PLACES[q.place].off, out = far ? x.out : from === "low" ? x.out : x.out - 3.2 + off, back = x.back + (leo ? 3.2 : 0), Ro = ratio(out, x.isp), Rb = ratio(back, x.isp);
  const after = q.place === "moon" && from === "low" ? D * (ratio(x.home, x.isp) - 1) : 0;       // the empty ship goes down to low Earth orbit again, braking in the air
  const fuel = X => ((D + (D + X + after) * (Rb - 1) + after) * Ro - D) / KEEP, most = s.prop; let X = s.cap;
  if (fuel(X) > most) X = max(0, (((most * KEEP + D) / Ro - D - after) / (Rb - 1)) - D - after);
  const outOnly = D * (Ro - 1) / KEEP, rest = (D + s.prop * KEEP) / ratio(q.air && leo ? x.back + .3 : back, x.isp) - D, yardOut = D * (ratio(far ? x.out : x.out - 3.2 + off, x.isp) - 1) / KEEP;
  const own = K.fuel ? min(s.cap, max(0, ((D + s.prop * KEEP) / Rb - D - yardOut) / (1 - 1 / Rb))) : 0;      // tanks filled at the same asteroid: also brings the fuel for its next way out
  return { D, M, own, iron: X, need: fuel(X), outOnly, gain: rest - yardOut, yardOut };      // gain: fuel handed to the yard after keeping what the same ship needs to go out again
}

/** one run of the years. q: the setup, x: the inputs drawn for this run */
function run(q, x, log) {
  const B = BUILDS[q.build], mass = q.build === "own" ? q.mass : B.mass, loadsAll = (q.build === "own" ? mass * 119 / 3886 : B.loads) / SHIPS[q.ship].bays, mine = q.order !== "earth", far = q.place === "mars";
  const packed = BAY * SHIPS[q.ship].bays * (x.dense || .15), carry = min(packed, x.gives), local = mine ? x.local : 0;
  const one = mine ? { n: ceil(mass * (1 - local) / carry), t: carry } : { n: ceil(loadsAll), t: mass / ceil(loadsAll) }, perLoad = deliver(q, x, one.t);      // loads for one whole station
  const low = mine && trip(q, x, "low"), yard = mine && trip(q, x, "yard"), go = far ? x.belt : x.trip, per200 = deliver(q, x, x.gives) / x.gives, S = SHIPS[q.ship];
  let t = 0, launches = 0, queue = [], coming = [], parts = 0, iron = 0, fuel = 0, ironIn = 0, fuelIn = 0, trips = 0, done = 0, built = 0, usedIron = 0, first = null, firstLaunches = null, ordered = 0, fleet = [], earthT = 0; const frames = [];
  const order = (n, pr, then) => { queue.push({ n, left: n, pr, then }); queue.sort((a, b) => a.pr - b.pr); };
  const leave = () => far ? max(1, ceil(t / WINDOW)) * WINDOW + PLACES.mars.days : t + PLACES[q.place].days;
  const station = () => { ordered++; for (let i = 0; i < one.n; i++) order(perLoad, 3 + ordered, () => coming.push({ t: leave(), f: () => { parts += one.t; earthT += one.t; } })); };
  const start = (m, n) => {      // a new mining ship: n launches for its fuel, then off
    m.state = "ordered"; const wait = q.order === "fuel" && m.kind === "iron"; order(1 + n, 1, () => { if (far || wait) { m.state = "way"; m.t = leave(); } else { m.state = "out"; m.t = t + go; } });
  };
  // the ship to Mars's moon first, and then the fuel for its first way out, both from Earth
  const reach = mine && q.place !== "leo" ? yard.D * (ratio(x.to, x.isp) - 1) / KEEP / x.gives : 0;      // tankers to bring a mining ship to the yard
  const self = mine && ROCK[q.rock].fuel;      // iron ships that fill their own tanks where they mine
  const cost = kind => self && kind === "iron" && q.order !== "fuel" ? (far ? reach + yard.yardOut * per200 : low.outOnly / x.gives) : far ? reach + (kind === "fuel" ? yard.yardOut : q.order === "fuel" ? 0 : yard.need) * per200 : kind === "fuel" ? low.outOnly / x.gives : q.order === "fuel" ? reach : low.need / x.gives;
  const add = (kind, home) => { const m = { kind, state: "ordered", t: 0 }; fleet.push(m); if (home) { m.state = "ready"; } else start(m, cost(kind)); return m; };
  if (mine) {
    order(ceil(x.yard / carry) * deliver(q, x, carry), 0, () => 0);
    const n = q.ships, nf = q.order === "iron" ? 0 : max(1, Math.round(n / 2)), ni = max(q.order === "fuel" ? 1 : 0, n - nf) || 1;
    for (let i = 0; i < nf; i++) add("fuel"); if (q.order !== "fuel") for (let i = 0; i < ni; i++) add("iron"); else var later = ni;
  }
  station();
  const cap = rateOf(q) / YEAR; let credit = 0;
  for (; t <= q.years * YEAR; t += STEP) {
    credit += cap * STEP; while (queue.length && credit > 0) { const o = queue[0], k = min(credit, o.left); o.left -= k; credit -= k; launches += k; if (o.left < 1e-9) { queue.shift(); o.then(); } } if (!queue.length) credit = 0;
    for (let i = coming.length; i--;) if (coming[i].t <= t) { coming[i].f(); coming.splice(i, 1); }
    for (const m of fleet) {
      if (m.state === "way" && t >= m.t) { m.state = "ready"; if (m.kind === "fuel" || q.order !== "fuel") m.paid = true; }
      if (m.state === "out" && t >= m.t) { m.state = "mine"; m.load = m.kind === "fuel" ? S.prop : (m.from === "yard" ? yard : low).iron; if (m.kind === "iron" && (far || self)) m.load = self ? yard.own : yard.iron; m.t = t + max(m.load / (m.kind === "fuel" ? x.dig * x.yield : yard.M.iron), self && m.kind === "iron" ? S.prop / (x.dig * x.yield) : 0); }
      if (m.state === "mine" && t >= m.t) { m.state = "back"; m.t = t + go; }
      if (m.state === "back" && t >= m.t) { trips++; if (m.kind === "fuel") { const g = max(0, yard.gain); fuel += g; fuelIn += g; if (later) { for (; later > 0; later--) add("iron", false); } } else { iron += m.load; ironIn += m.load; } if (self && m.kind === "iron") m.from = "own"; m.state = "rest"; m.t = t + x.wait; m.again = m.kind === "fuel"; }
      if (m.state === "rest" && t >= m.t) m.state = "ready";
      if (m.state === "ready") {
        if (self && m.kind === "iron" && (m.paid || m.from === "own" || q.order !== "fuel")) { m.paid = false; m.from = "own"; if (yard.own > 0) { m.state = "out"; m.t = t + go; } else m.state = "stuck"; }
        else if (m.kind === "fuel") { if (yard.gain > 0 || far) { m.state = "out"; m.t = t + go; m.from = "yard"; } else m.state = "stuck"; }
        else if (m.paid) { m.paid = false; m.state = "out"; m.t = t + go; m.from = "yard"; }
        else if (yard.iron > 0 && fuel >= yard.need) { fuel -= yard.need; m.state = "out"; m.t = t + go; m.from = "yard"; }
        else if (q.order !== "fuel" && low.iron > 1) { m.state = "ordered"; m.from = "low"; order(far ? yard.need * per200 : low.need / x.gives, 2, () => { m.state = "out"; m.t = t + go; }); }
      }
    }
    if (q.grow && mine && fleet.length < q.max && iron > .6 * x.dry + 1 && !queue.some(o => o.pr === 2.5)) {      // the yard makes the hull; engines and gear come from Earth
      iron -= .6 * x.dry; usedIron += .6 * x.dry; const nf = fleet.filter(m => m.kind === "fuel").length, kind = q.order !== "iron" && nf <= fleet.length / 2 && fuel >= yard.yardOut ? "fuel" : "iron"; if (kind === "fuel") fuel -= yard.yardOut; order(deliver(q, x, min(x.gear + .4 * x.dry, x.gives)), 2.5, () => { add(kind, true); });
    }
    const d = min(x.build * STEP, mass - built), a = local, can = min(d, a < 1 ? parts / (1 - a) : 1e9, a > 0 ? iron / a : 1e9); if (can > 0) { built += can; parts -= can * (1 - a); iron -= can * a; usedIron += can * a; }
    if (built >= mass - .01) { done++; built = 0; if (first === null) { first = t / YEAR; firstLaunches = launches; } if (q.again) station(); else if (!log) break; else built = mass; if (!q.again && log && first !== null && t / YEAR > first + .1) done = 1; }
    if (log) frames.push({ t: t / YEAR, launches, built: q.again ? built / mass : first !== null ? 1 : built / mass, done: q.again ? done : first !== null ? 1 : 0, iron, ironIn, fuel, fuelIn, trips, fleet: fleet.map(m => ({ kind: m.kind, state: m.state, left: max(0, (m.t - t) / go) })) });
    if (!q.again && first !== null && log) break;
  }
  return { years: first, launches: firstLaunches ?? launches, total: launches, done, trips, ironIn, fuelIn, ironLeft: iron, usedIron, fleet: fleet.length, perLoad, loads: one.n, low, yard, frames, cost: (firstLaunches ?? launches) * q.price + (mine ? fleet.length * q.miner : 0) };
}

function rng(a) { return () => { a |= 0; a = a + 0x6D2B79F5 | 0; let t = Math.imul(a ^ a >>> 15, 1 | a); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
const pick = (a, p) => { const s = [...a].sort((x, y) => x - y); return s[min(s.length - 1, Math.floor(p * s.length))]; };
const rank = a => { const o = a.map((v, i) => [v, i]).sort((x, y) => x[0] - y[0]), r = Array(a.length); o.forEach((e, i) => r[e[1]] = i); return r; };
function share(a, b) { if (min(...b) === max(...b)) return 0; const A = rank(a), B = rank(b), n = A.length, m = (n - 1) / 2; let s = 0, p = 0; for (let i = 0; i < n; i++) { s += (A[i] - m) * (B[i] - m); p += (A[i] - m) ** 2; } return (s / p) ** 2; }
/** many runs: middle and the range that holds 90 % of them, and which inputs cause it (rank correlation squared) */
function many(q, n = 200, seed = 11) {
  const I = inputs(q), R = rng(seed), X = [], runs = []; for (let i = 0; i < n; i++) { const x = {}; for (const k in I) x[k] = I[k][1] + (I[k][2] - I[k][1]) * R(); X.push(x); runs.push(run(q, x)); }
  const ok = runs.filter(r => r.years !== null), band = f => [.5, .05, .95].map(p => pick(runs.map(f), p)), late = q.years + 1;
  const L = runs.map(r => r.launches), why = f => Object.keys(I).map(k => [k, share(X.map(x => x[k]), runs.map(f))]).filter(e => e[1] > .03).sort((a, b) => b[1] - a[1]).slice(0, 3).map(([k, s]) => ({ key: k, label: LABEL[k], share: s }));
  return { q, runs, finished: ok.length / n, launches: band(r => r.launches), years: band(r => r.years ?? late), cost: band(r => r.cost), done: band(r => r.done), iron: band(r => r.ironIn), fuel: band(r => r.fuelIn), trips: band(r => r.trips), total: band(r => r.total), whyLaunches: why(r => r.launches), whyYears: why(r => r.years ?? late), L };
}
/** what sets the pace of the middle run, in years: waiting for launches, the yard's building speed, and the rest (travel, windows, mining) */
function limits(q) {
  const x = middle(q), all = run(q, x).years; if (all === null) return null; const fast = { ...q, rate: 1e6 }, f = run(fast, x).years, r = run(fast, { ...x, build: 1e6 }).years;
  return { all, launching: max(0, all - f), building: max(0, f - r), rest: min(r, f), floor: f };
}
/** years of the middle run with n pads at the same pace and no legal limit */
const withPads = (q, n) => run({ ...q, rate: n * YEAR / q.pace }, middle(q)).years;
const DEFAULT = { build: "small", mass: 2000, place: "moon", order: "iron", ship: "v4", rock: "metal", melt: "mirror", reach: "easy", ships: 2, max: 8, grow: false, again: false, air: false, rate: null, pads: { texas: 2, ksc: 1, cape: 2, la: 0 }, pace: 14, legal: true, speed: 5, years: 40, price: 90, miner: 500, local: null };
const api = { SITES, fromSite, rateOf, limits, withPads, rng, share, SHIPS, BUILDS, PLACES, REACH, BELT, ROCK, MELT, HEAT, ORDER, COMMON, melt, LABEL, DEFAULT, KEEP, ratio, inputs, middle, deliver, trip, run, many };
if (typeof module !== "undefined") module.exports = api; else root.Econ = api;
})(typeof self !== "undefined" ? self : this);
