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
// The launch track (mass driver): electric magnets throw oxygen to a catcher beyond the far side of the Moon (the L2 point), where landers fill up.
const TRACK = { speed: 2.4, perKm: 54,      // P: 2.4 km/s, the Moon's escape speed (NASA SP-428, 1977). P 27 t per km of track (Heppenheimer 1977), twice: throwing and bringing the sleds back
  most: 80000, start: 10 };                 // t a year: 25.4 kg every 10 s (Miller 2023). O: work on it starts when the city weighs ten times as much as the track
const TRACKED = { base: [425, 300, 1300],   // E: t without the rails. Miller's design is 425 t, for 80,000 t a year; SP-428's is 3,130 t, for 650,000
  work: [.85, .7, .96],      // share of the electricity that ends up in the cargo. P 84 % (Miller), 96 % (SP-428)
  sun: [20, 10, 50],         // E: t of solar plant for each megawatt
  net: [200, 100, 500],      // E: t of catcher, all from Earth. Nobody has built one
  caught: [.9, .7, .97],     // E: share of the throws that is caught
  shell: [.15, .05, .3],     // E: t of Moon metal around each tonne of oxygen
  there: [3.6, 3.5, 3.7], drop: [2.75, 2.65, 2.85] };      // E: km/s from low Earth orbit to L2, and from L2 to the ground
const SPARE = [.4, .1, .7], PUSH = .055;    // E: t of oxygen left over for each tonne the Moon makes (its soil is over 40 % oxygen); share of the catch burned to hold the catcher in place against throws arriving at 200 m/s (Heppenheimer)
const PULL = { 1000: "1,000 g", 100: "100 g", 30: "30 g", 3: "3 g, people could ride" };
const LABEL = { ...E.LABEL, down: "fuel to land on the Moon", up: "fuel to fly home", each: "how heavy the city is per person", out: "how much the Moon's machines make", food: "supplies people need", made: "how much can be made on the Moon", dry: "empty weight of the ships",
  base: "how heavy the launch track is", work: "how much power the track wastes", sun: "how heavy its power plant is", net: "how heavy the catcher is", caught: "how many throws are caught", shell: "the metal shells around the oxygen", there: "fuel to reach the catcher", drop: "fuel from the catcher to the ground", spare: "how much oxygen is left over from making metal" };
const DEFAULT = { people: 1000, rate: 100, ship: "v4", home: "earth", made: .9, grow: .5, track: true, pull: 1000 };
const tracks = q => !!q.track && q.made > 0;      // without machines on the Moon there is no oxygen to throw
function inputs(q) { const o = { ...COMMON, dry: SHIPS[q.ship].dry }; if (q.made > 0) o.made = [q.made, max(0, q.made - .1), min(.98, q.made + .05)]; else delete o.out; if (q.home === "stay") delete o.up; if (tracks(q)) Object.assign(o, TRACKED); if (q.made > 0 && (q.track || q.home === "oxygen")) o.spare = SPARE; return o; }
const middle = q => Object.fromEntries(Object.entries(inputs(q)).map(([k, v]) => [k, v[0]]));
/** launches for one landing: the ship and the tankers that fill it in low Earth orbit */
function landing(q, x) {
  const s = SHIPS[q.ship], back = q.home === "stay" ? 0 : x.dry * (ratio(x.up, x.isp) - 1), carry = q.home === "oxygen" ? back * (1 - OXYGEN) : back, r = ratio(x.down, x.isp) - 1;
  const cargo = max(0, min(s.cargo, (s.prop * KEEP - carry) / r - x.dry - HOLD - carry)), fuel = ((x.dry + cargo + HOLD + carry) * r + carry) / KEEP;      // less cargo when the tanks are too small
  return { launches: 1 + fuel / x.gives, fuel, cargo, back, oxygen: q.home === "oxygen" ? back * OXYGEN : 0 };
}
/** the track itself: length from speed and pull (v*v / 2a), electricity for a tonne, weight */
function track(q, x, yearly = TRACK.most) {
  const v = TRACK.speed * 1000, a = q.pull * 9.80665, km = v * v / (2 * a) / 1000, each = v * v / 2 * 1000 / 3.6e6 / x.work;      // kWh for a tonne
  const mw = yearly * each / (8766 * .5) / 1000, rails = TRACK.perKm * km, plant = mw * x.sun;      // it works while the sun is up, half the time
  return { km, seconds: v / a, each, mw, rails, plant, weight: x.base + rails + plant };
}
/** t of ship fuel to bring a tonne from the ground to L2 by Starship, coming back empty: what the track replaces */
const byShip = (q, x, load = SHIPS[q.ship].cargo) => { const r = ratio(TRACKED.drop[0], x.isp), back = x.dry * (r - 1); return (back + (x.dry + load + back) * (r - 1)) / load; };
/** launches for one landing that fills up with thrown oxygen at L2; its methane still comes from Earth */
function tanked(q, x) {
  const s = SHIPS[q.ship], back = q.home === "stay" ? 0 : x.dry * (ratio(x.up, x.isp) - 1), carry = q.home === "oxygen" ? back * (1 - OXYGEN) : back, r1 = ratio(x.there, x.isp) - 1, r2 = ratio(x.drop, x.isp) - 1;
  const at = c => { const fill = (x.dry + c + HOLD + carry) * r2 + carry + HOLD, gas = fill * (1 - OXYGEN), leave = (x.dry + c + gas) * r1 + gas; return { fill, leave }; };
  const a = at(0), b = at(1), room = s.prop * KEEP, cargo = max(0, min(s.cargo, (room - a.leave) / (b.leave - a.leave), (room - a.fill) / (b.fill - a.fill))), { fill, leave } = at(cargo), fuel = leave / KEEP;
  return { launches: 1 + fuel / x.gives, fuel, cargo, back, oxygen: q.home === "oxygen" ? back * OXYGEN : 0, fill, need: fill * OXYGEN / (x.caught * (1 - PUSH)) };
}
/** one run. New things need `made` from the Moon and the rest from Earth; what the Moon can't make in time comes ready-made from Earth */
function run(q, x, log) {
  const goal = q.people * x.each, L = landing(q, x), made = x.made || 0, old = [], on = tracks(q), K = on ? tanked(q, x) : null, W = on ? track(q, x).weight : 0, year = q.rate * STEP;
  let t = 0, M = 0, all = 0, people = 0, launches = 0, landed = 0, local = 0, eaten = 0, trips = 0, self = null, owed = 0, rail = 0, net = on ? x.net : 0, ready = null, spare = 0, thrown = 0, filled = 0; const frames = [{ t: 0, all: 0, launches: 0 }];
  for (; t < LIMIT && all < goal - 1e-6;) {
    const begun = on && all >= TRACK.start * W, works = ready !== null && t >= ready;
    const n1 = works ? min(year / K.launches, spare / (K.need + K.oxygen), TRACK.most * STEP / K.need) : 0, n0 = max(0, year - (n1 ? n1 * K.launches : 0)) / L.launches; let n = n0 + n1, crew = min(n, owed / SEATS);
    const cargo = (n0 * L.cargo + n1 * (K?.cargo || 0)) / n, left = spare - n1 * (K ? K.need + K.oxygen : 0), home = max(0, n0 * L.oxygen - left);      // left-over oxygen first, then made on purpose
    thrown += n1 * (K?.need || 0); filled += n1; owed -= crew * SEATS; people += crew * SEATS; trips += n; launches += year; n -= crew;
    const food = people * x.food * STEP; let earth = max(0, n * cargo - food); landed += n * cargo; eaten += min(food, n * cargo);
    if (begun && net > 0) { const u = min(net, earth); net -= u; earth -= u; }      // the catcher goes up like cargo
    old.push(M); const old1 = old.length > 48 ? old[old.length - 49] : 0, can = max(0, old1 * (x.out || 0) * STEP - home - n1 * (K ? K.need * x.shell : 0));      // a year to set machines up (NASA's study)
    const track = begun && rail < W, fresh = min(can + earth, made < 1 ? earth / (1 - made) : 1e9, track ? W - rail : goal - all), own = min(can, fresh * made); local += own;
    if (track) rail += fresh; else { all += fresh; if (q.made > 0) M += fresh * q.grow; owed += fresh / goal * q.people; }
    spare = (x.spare || 0) * own + (on ? can - own : 0); t += STEP; if (ready === null && begun && rail >= W - 1e-6 && net <= 0) ready = t + 1;      // a year of trying it out
    if (self === null && own > earth) self = t; if (log) frames.push({ t, all, launches });
  }
  const ok = all >= goal - 1e-6; return { years: ok ? t : null, launches, landings: trips, landed, local, eaten, all, goal, self, people, frames, per: L, fill: K, ready: ready !== null && ready <= t ? ready : null, thrown, filled, weight: W };
}
const pick = (a, p) => [...a].sort((u, v) => u - v)[min(a.length - 1, Math.floor(p * a.length))];
function many(q, n = 200, seed = 7) {
  const I = inputs(q), R = E.rng(seed), X = [], runs = []; for (let i = 0; i < n; i++) { const x = {}; for (const k in I) x[k] = I[k][1] + (I[k][2] - I[k][1]) * R(); X.push(x); runs.push(run(q, x)); }
  const late = LIMIT + 1, band = f => [.5, .05, .95].map(p => pick(runs.map(f), p)), why = Object.keys(I).map(k => ({ key: k, label: LABEL[k], share: E.share(X.map(x => x[k]), runs.map(r => r.years ?? late)) })).filter(e => e.share > .03).sort((a, b) => b.share - a.share).slice(0, 3);
  return { q, finished: runs.filter(r => r.years !== null).length / n, years: band(r => r.years ?? late), launches: band(r => r.launches), landings: band(r => r.landings), landed: band(r => r.landed), local: band(r => r.local), self: band(r => r.self ?? late), ready: band(r => r.ready ?? late), thrown: band(r => r.thrown), filled: band(r => r.filled), why };
}
const api = { TRACK, PULL, byShip, tracks, track, tanked, SHIPS, HOME, DEFAULT, LIMIT, inputs, middle, landing, run, many }; if (typeof module !== "undefined") module.exports = api; else root.MoonCity = api;
})(typeof self !== "undefined" ? self : this);
