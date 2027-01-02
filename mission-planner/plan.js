// Moon trip planner: the sums. No page code here, so check.js can run it in Node.
// Metres, seconds, tonnes, kN. Vectors are [x, y, z] with z towards the planet's north pole and x fixed among the stars.
// Same figures as starship-mod/src/stats.py and starship-moon/src/figures.py; same trip sums as starship-moon/src/mission.py; same launch window as starship-refuel/src/Launch.cs. V4 tanker: starship-v4/src/v4.py, V4 lander: starship-v4/src/moon4.py.
(function (root) {
const G0 = 9.80665, PI = Math.PI, RAD = PI / 180, { sqrt, sin, cos, atan2, exp, log, abs, min, max } = Math;
const add = (a, b) => [a[0] + b[0], a[1] + b[1], a[2] + b[2]], mul = (a, k) => [a[0] * k, a[1] * k, a[2] * k], sub = (a, b) => add(a, mul(b, -1));
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = a => sqrt(dot(a, a)), unit = a => mul(a, 1 / len(a)), off = (a, n) => sub(a, mul(n, dot(a, n)));
const turn = (a, n, w) => add(add(mul(a, cos(w)), mul(cross(n, a), sin(w))), mul(n, dot(n, a) * (1 - cos(w))));
const wrap = x => atan2(sin(x), cos(x)), mod = (x, m) => ((x % m) + m) % m;

// ---- the two worlds
const W = {
  kerbin: {
    planet: "Kerbin", moon: "the Mun", Moon: "The Mun", mu: 3.5316e12, r: 6e5, park: 1.013e5, day: 21549.425, clockDay: 21600, spin0: 90 * RAD, lat: -5.2325 * RAD, lon: -79.541 * RAD,
    start: 1.7, mm: 6.5138398e10, mr: 2e5, a: 1.2e7, soi: 2429559.1, low: 2e4, lag: 27.5 * RAD, j2: 0,        // lag: how far a climb ends behind the pad, measured in two flights
    boost: 1500, prop: 450, need: 3400, back: 435, keep: 50, header: 12, climb: 330, hold: 0, boil: 0,       // hold: taken off each climb's leftover fuel for its uncertainty (starship-measure)
    sl: { sl: 1300, isp: [330, 300], mass: 2.5 }, vac: { vac: 1500, isp: [355, 100], mass: 3.5 }, boostDry: 300.2, shipDry: 180, lander: { nose: 26, cabin: 30, ring: 14, tank: 56, engine: 19.5, leg: 3 },
    // meet: m/s to reach the other ship after a launch window, the middle of the runs in starship-refuel/src/LaunchSim.cs
    horizon: 1.5e5, meet: 125,
    v4: { boost: 1650, prop: 720, back: 465, keep: 66, sl: { sl: 1560, isp: [330, 300], mass: 2.5 }, vac: { vac: 1800, isp: [355, 100], mass: 3.5 }, boostDry: 314.523, shipDry: 234.246, lander: { nose: 26, cabin: 30, ring: 14, tank: 94.43, engine: 25.07, leg: 4.5 }, boil: 0 } },
  earth: {
    planet: "Earth", moon: "the Moon", Moon: "The Moon", mu: 3.986004418e14, r: 6.371e6, park: 2.03e5, day: 86164.0905, clockDay: 86400, lat: 25.9966 * RAD, lon: -97.1542 * RAD,
    mm: 4.9048695e12, mr: 1.7374e6, a: 3.844e8, soi: 6.61e7, low: 1e5, lag: 19 * RAD, j2: 1.08263e-3, edge: false,      // edge: KSP's moon stops pulling at a fixed distance, the real one doesn't
    boost: 3650, prop: 1600, need: 9400, back: 530, keep: 40, header: 12, climb: 500, hold: 26, boil: .62,
    sl: { sl: 250 * G0, isp: [350, 333], mass: 1.72 }, vac: { vac: 275 * G0, isp: [380, 120], mass: 2.5 }, boostDry: 275.2, shipDry: 100, lander: { nose: 14.5, cabin: 22, ring: 9, tank: 30, engine: 10.5, leg: 2 },
    horizon: 1.3e6, meet: 110,
    // gives: t handed over, counted from SpaceX's plan and not from our sums: 200 t to orbit against V3's 100 t, so twice what our V3 tanker gives (as starship-crew/src/tankers.js).
    // These sums alone give 173 t; the mod's autopilot in our simulator delivers 250 t (starship-v4/README.md)
    v4: { boost: 4050, prop: 2560, back: 560, keep: 52, sl: { sl: 300 * G0, isp: [350, 333], mass: 1.72 }, vac: { vac: 300 * G0, isp: [380, 120], mass: 2.5 }, boostDry: 289.572, shipDry: 131.086, gives: 192.3, lander: { nose: 14.5, cabin: 22, ring: 9, tank: 50.59, engine: 13.5, leg: 3 }, boil: 1.05 } } };
W.rss = { ...W.earth, j2: 0, edge: true, boil: 0 };                          // the same ships in KSP with Real Solar System: a round Earth, KSP's moon edge, nothing boils off in the lander
const CARGO4 = 200;                                                          // propellant in the V4 tanker's cargo section, t
/** a ship's own figures: the world's, or V4's in their place */
const tankerWorld = (w, v4) => v4 ? { ...w, ...w.v4, vacN: 6 } : w;
const LAND = [100 * 6 * 3, 325];                                             // the 18 landing engines: kN together, s
const PORT = .5, THRUSTERS = .2, CARGO = 100, GAS = 1.0111, FLOW = .15, SETTLE = 948;       // refueling port and four thrusters, t; tanker section, t; gas lost pushing the rest; t/s; s of settling

function raptors(w) { const s = w.sl, v = w.vac, sv = s.sl * s.isp[0] / s.isp[1], n = w.vacN || 3, F = 3 * sv + n * v.vac; return { F, isp: F / (3 * sv / s.isp[0] + n * v.vac / v.isp[0]) }; }
function dry(w, kind) { if (kind === "lander") { const m = w.lander; return m.nose + m.cabin + m.ring + m.tank + m.engine + 4 * m.leg + 3 * w.sl.mass + (w.vacN || 3) * w.vac.mass + PORT + THRUSTERS; } return w.shipDry + THRUSTERS + PORT + (kind === "crew" ? PORT : 0); }      // crew: Starship V3 Crewed Refuelable, with a crew port as well (starship-crew)
/** fuel left in the parking orbit after launch; up: everything the ship weighs at liftoff */
function toOrbit(w, up) { const ib = w.sl.isp[1] * .3 + w.sl.isp[0] * .7, full = up + w.boostDry + w.boost, dv1 = G0 * ib * log(full / (full - w.boost + w.back)); return up / exp((w.need - dv1) / G0 / raptors(w).isp); }
const burnt = (m, dv, isp) => m - m / exp(dv / G0 / isp);

// ---- positions
function moonAt(k, t) {
  if (k === "kerbin") { const w = W.kerbin, n = sqrt(w.mu / w.a ** 3), q = w.start + n * t, v = n * w.a; return [[w.a * cos(q), w.a * sin(q), 0], [-v * sin(q), v * cos(q), 0]]; }
  const f = t => {      // the real Moon, main terms of Meeus, Astronomical Algorithms ch. 47 (about 0.1 degrees); t: seconds since 1970, UTC
    const d = t / 86400 + 2440587.5 - 2451545, L = 218.3164477 + 13.17639648 * d, D = (297.8501921 + 12.19074912 * d) * RAD, M = (357.5291092 + .98560028 * d) * RAD, N = (134.9633964 + 13.06499295 * d) * RAD, F = (93.272095 + 13.22935024 * d) * RAD;
    const lo = (L + 6.288774 * sin(N) + 1.274027 * sin(2 * D - N) + .658314 * sin(2 * D) + .213618 * sin(2 * N) - .185116 * sin(M) - .114332 * sin(2 * F) + .058793 * sin(2 * D - 2 * N) + .057066 * sin(2 * D - M - N) + .053322 * sin(2 * D + N) + .045758 * sin(2 * D - M) - .040923 * sin(M - N) - .03472 * sin(D) - .030383 * sin(M + N)) * RAD;
    const la = (5.128122 * sin(F) + .280602 * sin(N + F) + .277693 * sin(N - F) + .173237 * sin(2 * D - F) + .055413 * sin(2 * D - N + F) + .046271 * sin(2 * D - N - F)) * RAD;
    const r = 1000 * (385000.56 - 20905.355 * cos(N) - 3699.111 * cos(2 * D - N) - 2955.968 * cos(2 * D) - 569.925 * cos(2 * N) + 246.158 * cos(2 * D - 2 * N) - 204.586 * cos(2 * D - M) - 170.733 * cos(2 * D + N) - 152.138 * cos(2 * D - M - N) - 129.62 * cos(M - N) + 108.743 * cos(D) + 104.755 * cos(M + N));
    const e = 23.4393 * RAD, x = cos(la) * cos(lo), y = cos(la) * sin(lo), z = sin(la); return mul([x, y * cos(e) - z * sin(e), y * sin(e) + z * cos(e)], r); };
  return [f(t), mul(sub(f(t + 60), f(t - 60)), 1 / 120)];
}
const spin = (k, t) => k === "kerbin" ? W.kerbin.spin0 + 2 * PI * t / W.kerbin.day : (280.46061837 + 360.98564736629 * (t / 86400 + 2440587.5 - 2451545)) * RAD;
function padAt(k, t) { const w = W[k], q = spin(k, t) + w.lon; return mul([cos(w.lat) * cos(q), cos(w.lat) * sin(q), sin(w.lat)], w.r); }
/** a ship put at height r with the speed of a round orbit: normal h and direction a at time t0. KSP's planets are round. The real Earth's bulge turns the plane (node)
    and changes how fast the ship goes round (Brouwer's first-order terms; the last one is there because the ship's speed is set where it arrives, not averaged over the orbit) */
function orbit(w, r, h, a, t0) { const n = sqrt(w.mu / r ** 3), ci = h[2], q = (w.r / r) ** 2; return { r, h, a, t0, v: sqrt(w.mu / r), n: n * (1 + 1.5 * w.j2 * q * (4 * ci * ci - 1) + 2.25 * w.j2 * q * (1 - ci * ci - 2 * a[2] * a[2])), node: -1.5 * n * w.j2 * q * ci }; }
function at(o, t) { const s = t - o.t0, z = [0, 0, 1], h = turn(o.h, z, o.node * s), p = turn(turn(o.a, z, o.node * s), h, o.n * s); return [mul(p, o.r), mul(cross(h, p), o.v)]; }
const period = o => 2 * PI / o.n;

// ---- when to launch towards a ship in orbit (Launch.cs)
const PER = 1 / 1500;                                                       // 25 minutes of waiting count as 1 m/s
function launchCost(k, o, t, height, padT) {
  const w = W[k], p = unit(padT(t)), [P, Q] = at(o, t), H = unit(cross(P, Q)), n = unit(off(H, p)), miss = Math.acos(min(1, dot(n, H))), om = sqrt(w.mu / height ** 3), T = 2 * PI / om, v = sqrt(w.mu / height), P2 = at(o, t + T / 6)[0];
  const a = turn(turn(p, n, -w.lag), n, om * T / 6), q = unit(off(P2, n)); let ph = atan2(dot(cross(a, q), n), dot(a, q)) - 15000 / height; if (ph < -PI) ph += 2 * PI;
  const dv = 2 * v * sin(miss / 2) + abs(len(P2) - height) / height * .5 * v, A = v * abs(ph) * T / 3 / PI; let chase = 2 * sqrt(A * PER); if (ph < 0) chase *= 1.5;
  return { t, n, miss, phase: ph, burn: dv, chase, cost: dv + chase, hours: sqrt(A / PER) / 3600 };
}
const memo = new Map();                                                     // the same window is asked for again each time a tanker is added
function kept(key, f) { if (!memo.has(key)) { if (memo.size > 600) memo.clear(); memo.set(key, f()); } return memo.get(key); }
const same = (k, o, t) => [k, o.t0, o.r, ...o.h, ...o.a, t].join();
function launchWindow(k, o, t0, soonest = 60, days = 4, padT) { return padT ? findLaunch(k, o, t0, soonest, days, padT) : kept("L" + same(k, o, t0) + soonest, () => findLaunch(k, o, t0, soonest, days, t => padAt(k, t))); }
function moonWindow(k, o, t0) { return kept("M" + same(k, o, t0), () => findBurn(k, o, t0)); }
function findLaunch(k, o, t0, soonest, days, padT) {
  const w = W[k], h = w.r + w.park, st = min(period(o) / 60, w.day / 300); let best = null, bc = 1e99, x = 0; const c = s => launchCost(k, o, t0 + s, h, padT), f = s => s < soonest ? 1e99 : c(s).cost + s * PER;
  for (let s = soonest; s < soonest + days * w.day && s * PER < bc; s += st) { const q = f(s); if (q < bc) { bc = q; x = s; } }
  for (let s = st / 2; s > .1; s /= 2) for (let j = 0; j < 4; j++) { const a = f(x - s), b = f(x + s); if (a < bc) { bc = a; x -= s; } else if (b < bc) { bc = b; x += s; } else break; }
  best = c(x); best.wait = x; best.dv = max(w.meet, best.cost); best.heading = heading(k, best.n, best.t, padT); return best;
}
function heading(k, n, t, padT = t => padAt(k, t)) { const w = W[k], h = w.r + w.park, p = padT(t), up = unit(p), v = sub(mul(unit(cross(n, up)), sqrt(w.mu / h)), cross([0, 0, 2 * PI / w.day], p)), e = unit(cross([0, 0, 1], up)); return mod(atan2(dot(v, e), dot(v, cross(up, e))) / RAD, 360); }
/** the orbit a climb ends in, due east (over the stars) unless a plane is given */
function climbInto(k, t, n) { const w = W[k], p = unit(padAt(k, t)); n = n || unit(cross(p, unit(cross([0, 0, 1], p)))); const r = w.r + w.park, om = sqrt(w.mu / r ** 3); return orbit(w, r, n, turn(p, n, -w.lag + om * w.climb), t + w.climb); }

// ---- the way to the moon: Lambert's problem, the path between two places in a given time
function stumpff(z) { if (z > 1e-6) { const s = sqrt(z); return [(1 - cos(s)) / z, (s - sin(s)) / s ** 3]; } if (z < -1e-6) { const s = sqrt(-z); return [(Math.cosh(s) - 1) / -z, (Math.sinh(s) - s) / s ** 3]; } return [.5 - z / 24, 1 / 6 - z / 120]; }
function lambert(mu, r1, r2, T, h) {
  const a = len(r1), b = len(r2), c = dot(r1, r2) / a / b, th = dot(cross(r1, r2), h) >= 0 ? Math.acos(max(-1, min(1, c))) : 2 * PI - Math.acos(max(-1, min(1, c))), A = sin(th) * sqrt(a * b / (1 - cos(th))); if (abs(A) < 1) return null;
  const y = z => { const [C, S] = stumpff(z); return a + b + A * (z * S - 1) / sqrt(C); }, tof = z => { const [C, S] = stumpff(z), Y = y(z); return Y < 0 ? -1 : ((Y / C) ** 1.5 * S + A * sqrt(Y)) / sqrt(mu); };
  let lo = -20, hi = 39.4; for (let i = 0; i < 48; i++) { const m = (lo + hi) / 2; if (tof(m) < T) lo = m; else hi = m; }
  const Y = y((lo + hi) / 2), g = A * sqrt(Y / mu); return [mul(sub(r2, mul(r1, 1 - Y / a)), 1 / g), mul(sub(mul(r2, 1 - Y / b), r1), 1 / g)];
}
/** speed change between flying past the moon at vinf and a round low orbit round it */
function capture(w, vinf) { const q = w.mr + w.low; return sqrt(vinf * vinf + 2 * w.mm / q - (w.edge === false ? 0 : 2 * w.mm / w.soi)) - sqrt(w.mm / q); }
function transfer(k, o, t, T) {
  const w = W[k], [r1, v1] = at(o, t), [r2, vm] = moonAt(k, t + T), h = cross(r1, v1), s = lambert(w.mu, r1, r2, T, h); if (!s) return null;
  const out = len(sub(s[0], v1)), vinf = len(sub(s[1], vm)), into = capture(w, vinf), m = moonAt(k, t)[0], u = unit(h), q = unit(off(m, u)), p = unit(r1); return { t, T, out, into, vinf, total: out + into, lead: mod(atan2(dot(cross(p, q), u), dot(p, q)) / RAD, 360), v1: s[0], r1, r2 };
}
/** plain textbook figures, the same as mission.py's transfer() */
function hohmann(w, d = w.a, vm = sqrt(w.mu / w.a)) { const r = w.r + w.park, a = (r + d) / 2, vis = x => sqrt(w.mu * (2 / x - 1 / a)); return { out: vis(r) - sqrt(w.mu / r), into: capture(w, vm - vis(d)), T: PI * sqrt(a ** 3 / w.mu), slow: vis(d) }; }
function findBurn(k, o, t0) {
  const w = W[k], P = period(o), T0 = hohmann(w).T, st = P / 36, Ts = k === "kerbin" ? [.8, .9, 1, 1.1] : [.7, .8, .9, 1, 1.1]; let best = null, bc = 1e99, x, y;
  const f = (t, T) => { if (t < t0) return 1e99; const s = transfer(k, o, t, T); return s ? s.total + (t - t0) * PER : 1e99; }, base = hohmann(w), floor = (base.out + base.into) * .97;
  for (let t = t0; t < t0 + w.horizon && floor + (t - t0) * PER < bc; t += st) { const p = unit(at(o, t)[0]); for (const c of Ts) { const m = unit(moonAt(k, t + T0 * c)[0]); if (dot(p, m) > -.75) continue; const q = f(t, T0 * c); if (q < bc) { bc = q; x = t; y = T0 * c; } } }
  if (x === undefined) return null;
  for (let s = st / 2, e = T0 * .05; s > .5; s /= 2, e /= 2) for (let j = 0; j < 6; j++) { let hit = false; for (const [a, b] of [[s, 0], [-s, 0], [0, e], [0, -e], [s, e], [-s, -e], [s, -e], [-s, e]]) { const q = f(x + a, y + b); if (q < bc) { bc = q; x += a; y += b; hit = true; break; } } if (!hit) break; }
  best = transfer(k, o, x, y); best.wait = x - t0; return best;
}

// ---- landing and climbing on the moon, flown in small steps (mission.py)
function descent(w, m, hand = 60) {
  const { F, isp } = raptors(w), mu = w.mm, R = w.mr, ra = R + w.low, rp = R + (R < 1e6 ? 8e3 : 15e3), a = (ra + rp) / 2, dv0 = sqrt(mu / ra) - sqrt(mu * (2 / ra - 1 / a)), m1 = m / exp(dv0 / G0 / isp), g = mu / R ** 2, k = .9 * F / m1 < 12 ? .9 : 12 * m1 / F, dt = .25;
  let h = rp - R, vx = sqrt(mu * (2 / rp - 1 / a)), vy = 0, mm = m1, t = 0;
  while (t < 3000 && h > 0 && vx >= 2) { const acc = k * F / mm, gg = mu / (R + h) ** 2 - vx * vx / (R + h), left = vx / acc, want = -2 * (h - hand - 200) / max(left, 1); let ay = max(-gg, min(.8 * acc, (want - vy) / 8 + gg)); ay = max(0, ay); const ax = sqrt(max(0, acc * acc - ay * ay)); vx -= ax * dt; vy += (ay - gg) * dt; h += vy * dt; mm -= k * F / isp / G0 * dt; t += dt; }
  const drop = sqrt(max(vy, -999) ** 2 + 2 * g * max(0, h - hand)), mm2 = mm / exp(drop * 1.1 / G0 / isp), secs = hand / 3, mm3 = mm2 * exp(-g * secs / G0 / LAND[1]);
  return { dv: G0 * isp * log(m / mm2) + g * secs, fuel: m - mm3, drop: dv0, seconds: t + secs + PI * sqrt(a ** 3 / mu), brake: t };
}
function ascent(w, m) {
  let { F, isp } = raptors(w); const mu = w.mm, R = w.mr, g = mu / R ** 2, [Fl, il] = LAND, s = sqrt(200 / (Fl / m - g)), m1 = m * exp(-Fl / m * s / G0 / il), dt = .1, top = w.low; let h = 100, vy = (Fl / m - g) * s, vx = 0, mm = m1, t = 0, a = 0; F = min(F, 12 * m1);
  for (;;) { const r = R + h, e = (vx * vx + vy * vy) / 2 - mu / r, L = r * vx; a = -mu / 2 / e; if (a * (1 + sqrt(max(0, 1 + 2 * e * L * L / mu / mu))) - R >= top || t > 3000) break; const acc = F / mm, gg = mu / (r * r) - vx * vx / r, ay = min(.7 * acc, max(0, 25 - vy) / 10 + gg), ax = sqrt(acc * acc - ay * ay); vx += ax * dt; vy += (ay - gg) * dt; h += vy * dt; mm -= F / isp / G0 * dt; t += dt; }
  const ra = R + top, m2 = mm / exp((sqrt(mu / ra) - sqrt(max(0, mu * (2 / ra - 1 / a)))) / G0 / isp); return { dv: Fl / m * s + G0 * isp * log(m1 / m2), fuel: m - m2, seconds: t + s + PI * sqrt(ra ** 3 / mu) };
}
/** the way back: out of the low moon orbit, falling to the parking height in a plane the pad can reach */
function homeward(k, t) {
  const w = W[k], [rm, vm] = moonAt(k, t), d = len(rm), p = unit(rm), H = hohmann(w, d), dec = Math.asin(p[2]), i = max(abs(w.lat), abs(dec)); let best = null;
  const e = unit(cross([0, 0, 1], p)), n = cross(p, e), b = Math.acos(min(1, cos(i) / cos(dec)));       // compass angle of a course that keeps to that tilt
  for (const s of [1, -1]) { const u = add(mul(e, cos(b)), mul(n, s * sin(b))), dv = capture(w, len(sub(mul(u, H.slow), vm))); if (!best || dv < best.dv) best = { dv, T: H.T, brake: H.out, h: cross(p, u), a: mul(p, -1) }; }
  best.orbit = t2 => orbit(w, w.r + w.park, best.h, best.a, t2); return best;
}

// ---- the whole plan
const FLOWN = "flown by Starship, not the lander", DONE = "flown with another Starship", SIM = "simulated", PAPER = "on paper";
/** in: { world, sky: "ksp" for KSP with Real Solar System in place of the real sky (earth only), start, tanker: "v3" (default) or "v4", lander: "v3" (default) or "v4", goal: "home" | "orbit" | "oneway", tankers: null or a number, cargo, stay (s), pad (s between launches), margin (share), reserve (t), real: { stepId: { fuel (t really left), late (h later than planned) } } } */
function plan(q) {
  if (q.tankers != null) return run(q, q.tankers, q.tankers); let r, prev = null, n = 0, c = 0;
  for (let tries = 0; tries < 30; tries++) {
    r = run(q, n, c); if (r.ok) return r; const lo = r.ships.lander, cr = r.ships.crew;
    if (lo.low < q.reserve - 1e-6 && !lo.full) n++; else if (cr && cr.low < r.crewNeeds - 1e-6 && !cr.full) c++; else return r;
    prev = r;
  }
  return r;
}
function run(q, nLander, nCrew) {
  const k = q.world === "earth" && q.sky === "ksp" ? "rss" : q.world, w = W[k], k1 = 1 + q.margin, real = q.real || {}, steps = [], ships = {}, two = k !== "kerbin" && q.goal === "home"; let t = q.start;
  const make = (id, name, kind, cargo) => { const f = tankerWorld(w, id === "lander" && q.lander === "v4"); return ships[id] = { id, name, kind, f: w.boil ? f : { ...f, boil: 0 }, R: raptors(f), dry: dry(f, kind) + cargo, cap: f.prop, fuel: f.prop, low: 1e9, full: false }; };      // f: this ship's own figures
  function step(s, o) {      // o: id, title, start, end, dv, use, state, how, group
    const before = s.fuel; s.fuel = max(-s.dry * .9, s.fuel - (o.use || 0)); let end = o.end; const got = real[o.id]; if (got) { if (got.fuel != null) { s.fuel = got.fuel; s.low = 1e9; } if (got.late) end = max(o.start, end + got.late * 3600); }
    if (o.count !== false) s.low = min(s.low, s.fuel); steps.push({ ...o, end, ship: s.name, shipId: s.id, before, left: s.fuel, cap: s.cap, real: !!got }); return t = end;
  }
  const burn = (s, dv) => s.fuel <= -s.dry * .5 ? 0 : burnt(s.dry + s.fuel, dv * k1, s.R.isp);
  const boil = (s, secs) => s.f.boil * secs / 86400;
  function prep(s, tankers, tag) {
    const at0 = t, up = s.dry + s.cap; s.orbit = climbInto(k, at0); const left = toOrbit(s.f, up) - s.dry - w.hold;
    step(s, { id: tag + "launch", act: "climb", title: `Launch the ${s.name}`, start: at0, end: at0 + w.climb, use: s.cap - left, dv: w.need, state: s.kind === "lander" ? FLOWN : PAPER, count: tankers === 0, heading: heading(k, s.orbit.h, at0) });
    let ready = at0 + q.pad; const v4 = q.tanker === "v4", tw = tankerWorld(w, v4), tR = raptors(tw), tdry = dry(tw, "tanker"), load = tw.prop + (v4 ? CARGO4 : CARGO), plan = v4 && tw.gives;
    for (let i = 1; i <= tankers; i++) {
      const room = s.cap - s.fuel; if (room < 1) { s.full = true; if (q.tankers == null) break; }
      const win = launchWindow(k, s.orbit, max(ready, t) + 0), m0 = toOrbit(tw, tdry + load), m1 = m0 - burnt(m0, (win.dv + 15) * k1, tR.isp), sums = max(0, m1 - tdry - tw.keep - w.hold), spare = plan ? plan * GAS : sums, give = min(spare / GAS, room), meet = win.t + w.climb + 2400 + win.hours * 3600, pump = SETTLE + give / FLOW, end = meet + pump;
      step(s, { id: `${tag}tanker${i}`, act: "fill", title: `${v4 ? "V4 tanker" : "Tanker"} ${i}: launch, dock, pump`, start: win.t, end, use: -give + boil(s, end - t), dv: win.dv, state: v4 ? SIM : DONE, tanker: i, v4, give, win, meet, tankerLeft: tw.keep + w.hold + spare - give * GAS, sums: sums / GAS, count: i === tankers }); ready = max(win.t + q.pad, t); s.full = s.cap - s.fuel < 1.5;
    }
  }
  /** true when even the cheapest burns leave too little, so there's no need to look for a window yet */
  function hopeless(s) {
    if (q.tankers != null || s.full || q.real && Object.keys(q.real).length) return false; const H = hohmann(w), c = .95, m = [s.dry + s.fuel], eat = dv => m[0] -= burnt(m[0], dv * c * k1, s.R.isp), need = s.id === "lander" ? q.reserve : w.keep; eat(H.out); eat(H.into);
    if (s.id === "lander") { if (m[0] < s.dry) return true; m[0] -= descent(s.f, m[0]).fuel * k1; if (q.goal !== "oneway") { if (m[0] < s.dry) return true; m[0] -= ascent(s.f, m[0]).fuel * k1; } }
    if (q.goal === "home" && (s.id === "crew" || !two)) { eat(H.into); eat(H.out); } return m[0] - s.dry < need;
  }
  function toMoon(s, tag) {
    if (hopeless(s)) { s.low = -1; return false; }
    const win = moonWindow(k, s.orbit, t + 600); if (!win) return false;
    s.fuel -= boil(s, win.t - t); step(s, { id: tag + "leave", act: "leave", title: `Burn for ${w.moon}`, start: win.t, end: win.t + burn(s, win.out) / (s.R.F / s.R.isp / G0), dv: win.out, use: burn(s, win.out), state: k === "kerbin" ? FLOWN : PAPER, win });
    const arrive = max(t, win.t + win.T); s.fuel -= boil(s, arrive - t); step(s, { id: tag + "arrive", act: "arrive", title: `Brake into low orbit of ${w.moon}`, start: arrive, end: arrive + burn(s, win.into) / (s.R.F / s.R.isp / G0), dv: win.into, use: burn(s, win.into), state: PAPER }); return true;
  }
  const lowP = 2 * PI * sqrt((w.mr + w.low) ** 3 / w.mm), name = "Moon Lander"; let ok = true, crewNeeds = 0;
  const L = make("lander", name, "lander", q.cargo); prep(L, nLander, "l-"); ok = toMoon(L, "l-"); let C = null;
  if (two && ok) {
    C = make("crew", "crew Starship", "crew", 0); crewNeeds = w.keep; const wait0 = t; t += 3600; prep(C, nCrew, "c-"); ok = toMoon(C, "c-");
    if (ok) { L.fuel -= boil(L, t - wait0); step(C, { id: "c-dock", act: "dock", title: "Dock with the Moon Lander, crew moves across", start: t + lowP, end: t + lowP + 7200, dv: 60, use: burn(C, 60), state: PAPER }); }
  }
  if (ok) {
    const d = descent(L.f, L.dry + max(L.fuel, 0)), s0 = t + lowP / 2; step(L, { id: "l-land", act: "land", title: `Land on ${w.moon}`, start: s0, end: s0 + d.seconds, dv: d.dv, use: d.fuel * k1, state: PAPER, descent: d }); if (L.fuel < 0) L.low = min(L.low, L.fuel);
    if (q.goal !== "oneway") {
      const gone = t; t += q.stay; L.fuel -= boil(L, q.stay); const a = ascent(L.f, L.dry + max(L.fuel, 0)); step(L, { id: "l-climb", act: "up", title: "Climb back to low orbit", start: gone + q.stay, end: gone + q.stay + a.seconds, dv: a.dv, use: a.fuel * k1, state: PAPER });
      if (q.goal === "home") {
        const s = two ? C : L, tag = two ? "c-" : "l-";
        if (two) { C.fuel -= boil(C, t - gone); step(L, { id: "l-dock", act: "dock", title: "Dock with the crew Starship, crew moves back", start: t + lowP, end: t + lowP + 7200, dv: 60, use: burn(L, 60), state: PAPER }); }
        const go = t + lowP / 2, h = homeward(k, go); step(s, { id: tag + "home", act: "home", title: `Burn for ${w.planet}`, start: go, end: go + 60, dv: h.dv, use: burn(s, h.dv), state: PAPER });
        const arr = max(t, go + h.T); s.fuel -= boil(s, arr - t); step(s, { id: tag + "brake", act: "brake", title: `Brake into orbit of ${w.planet}, engines only`, start: arr, end: arr + 120, dv: h.brake, use: burn(s, h.brake), state: PAPER }); s.orbit = h.orbit(t);
        if (!two) {
          C = make("ride", "Starship V3 Crewed Refuelable", "crew", 0); C.fuel = toOrbit(w, C.dry + C.cap) - C.dry; const win = launchWindow(k, s.orbit, t + 600), use = burn(C, win.dv + 15), meet = win.t + w.climb + 2400 + win.hours * 3600;
          step(C, { id: "r-meet", act: "ride", title: "Launch a crewed Starship and meet the lander", start: win.t, end: meet, dv: win.dv, use, state: PAPER, win }); C.low = 1e9;
        } else C.low = min(C.low, C.fuel);
        const T = 2 * PI * sqrt((w.r + w.park) ** 3 / w.mu); step(C, { id: "r-down", act: "down", title: `Fly home to Starbase`, start: t + 1800, end: t + 1800 + T * 1.2, dv: 0, use: 0, state: k === "kerbin" ? "flown by another Starship" : "crashed three times in KSP, fix not flown yet", count: false });
      }
    }
  }
  const safe = L.low >= q.reserve - 1e-6 && (!two || C && C.low >= crewNeeds - 1e-6), broke = L.low < 0 || two && C && C.low < 0, land = steps.find(s => s.act === "land");
  return { steps, ships, ok: ok && safe, broke: !ok || broke, noWindow: !ok, crewNeeds, spare: L.low, crewSpare: two && C ? C.low : null, tankers: steps.filter(s => s.tanker).length, launches: steps.filter(s => s.act === "climb" || s.act === "fill" || s.act === "ride").length, start: q.start, end: t, landed: land && land.end, w, two };
}
const api = { W, CARGO4, tankerWorld, plan, run, raptors, dry, toOrbit, descent, ascent, hohmann, capture, lambert, transfer, moonWindow, launchWindow, launchCost, homeward, moonAt, padAt, climbInto, orbit, at, period, heading, vec: { add, sub, mul, dot, cross, len, unit, turn }, G0, RAD };
if (typeof module !== "undefined") module.exports = api; else root.Plan = api;
})(typeof self !== "undefined" ? self : this);
