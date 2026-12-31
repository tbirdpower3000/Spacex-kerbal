// The sums behind the replay page: no drawing in here, so check.js can test it with Node.
const GAP = 45;                                  // seconds without a reading before we say "no reading"
const AIR = { Earth: 100e3, Kerbin: 70e3 };       // where space starts, m: the usual line on Earth, the top of the air in KSP
const ORBIT = { Earth: 7363, Kerbin: 2041 };      // speed over the ground in low orbit, m/s: Flight 16 at engine cutoff, our Kerbin flight while coasting

/** speed and height of a track at time t. null: nothing recorded there. est: 1 speed unsure, 2 height unsure, 3 both */
function at(T, t) {
  if (!T.length || t < T[0][0] - 1 || t > T[T.length - 1][0] + 1) return null;
  let a = 0, b = T.length - 1; while (b - a > 1) { const m = (a + b) >> 1; if (T[m][0] <= t) a = m; else b = m; }
  const one = k => {                              // the nearest readings that hold this value, on both sides
    let i = a, j = b; while (i >= 0 && T[i][k] == null) i--; while (j < T.length && T[j][k] == null) j++;
    if (i < 0 || j >= T.length) { const p = T[i < 0 ? j : i]; return p && Math.abs(p[0] - t) <= 2 ? p[k] : null; }
    const p = T[i], q = T[j]; if (q[0] - p[0] > GAP) return Math.abs(p[0] - t) <= 1 ? p[k] : Math.abs(q[0] - t) <= 1 ? q[k] : null;
    return p[k] + (q[k] - p[k]) * Math.min(1, Math.max(0, (t - p[0]) / (q[0] - p[0] || 1)));
  };
  const v = one(1), h = one(2); return v == null && h == null ? null : { v, h, est: T[a][3] | (t > T[a][0] ? T[b][3] : 0) };
}
/** what a ship is doing: "read", "none" (nothing recorded) or "down" (caught, crashed), with its numbers */
function state(f, who, t) {
  const e = f.ends[who]; if (e && t >= e[0]) return { is: "down", how: e[1], text: e[2], h: 100, v: 0, est: 0 };
  const p = at(f[who], t); return p ? { is: "read", ...p } : { is: "none" };
}
const chapters = f => ({ launch: f.booster.length > 0 || f.ship.some(r => r[0] < 60), home: !!f.ends.ship });
/** the two parts of a flight that can be compared. The way home is counted back from touchdown, because the two flights stayed up for very different times. */
function clock(f, chapter, x) { return chapter === "home" ? f.ends.ship[0] + x : x; }
const SPAN = { launch: [0, 610], home: [-1869, 0] };
/** when a ship first passes a height on the way up, or last does on the way down */
function passes(T, h, down) {
  let found = null; for (let i = 1; i < T.length; i++) { const p = T[i - 1], q = T[i]; if (p[2] == null || q[2] == null || q[0] - p[0] > GAP) continue;
    if (down ? p[2] >= h && q[2] < h : p[2] <= h && q[2] > h) { found = p[0] + (q[0] - p[0]) * (h - p[2]) / (q[2] - p[2]); if (!down) return found; } }
  return found;
}
const highest = T => T.reduce((m, r) => r[2] != null && !(r[3] & 2) && (!m || r[2] > m[2]) ? r : m, null);

/** reads files the game's recorder saved (GameData/StarshipMeasure/PluginData/flights) into one flight */
function read(files) {
  const P = files.map(({ name, text }) => {
    const L = text.trim().split(/\r?\n/), H = L[0].split(","), c = n => H.indexOf(n), need = ["t_s", "ut", "world", "role", "altitude_m", "speed_ms"];
    if (need.some(n => c(n) < 0)) throw Error(name + " isn't a recording from the game: it needs the columns " + need.join(", ") + ".");
    const R = L.slice(1).map(l => l.split(",")).filter(r => r.length === H.length).map(r => ({ t: +r[c("t_s")], ut: +r[c("ut")], world: r[c("world")], role: r[c("role")], h: +r[c("altitude_m")], v: +r[c("speed_ms")] })).filter(r => [r.t, r.ut, r.h, r.v].every(Number.isFinite) && AIR[r.world]);
    return { name, R };
  }).filter(p => p.R.length > 1).sort((a, b) => a.name < b.name ? -1 : 1);
  const S = P.filter(p => p.R[0].role === "stack" && p.R[0].t < 15), stack = S[S.length - 1];
  if (!stack) throw Error("None of these files starts at liftoff with Starship on top of Super Heavy. Pick the launch file too.");
  const R = stack.R, zero = R[0].ut - R[0].t, world = R[0].world, later = P.filter(p => p !== stack && p.name > stack.name && p.R[0].world === world && p.R[0].ut >= R[0].ut);
  const row = r => [Math.round((r.ut - zero) * 100) / 100, r.v, Math.round(r.h), 0], of = who => [stack, ...later].flatMap(p => p.R.filter(r => r.role === who)).map(row);
  const up = R.filter(r => r.role === "stack").map(row), end = up[up.length - 1][0], line = T => thin([...up, ...T.filter(r => r[0] > end).sort((a, b) => a[0] - b[0])]);
  const f = { id: "own", name: "Your file", world, split: end, booster: line(of("booster")), ship: line([...of("ship"), ...of("lander")]), marks: [[end, "Separation"]], ends: {}, note: "Read from " + [stack, ...later].map(p => p.name).join(", ") + "." };
  for (const who of ["booster", "ship"]) { const T = f[who], z = T[T.length - 1]; if (z[0] > end + 60 && z[2] < 6000 && z[2] < highest(T)[2] / 5) f.ends[who] = [z[0], z[1] < 5 ? "down" : "crashed", (z[1] < 5 ? "Down, last reading " : "Recording ends at ") + (z[1] * 3.6).toFixed(0) + " km/h"]; }
  return f;
}
function thin(T) { const o = []; for (const r of T) if (!o.length || r[0] - o[o.length - 1][0] >= .99) o.push(r); if (T.length && o[o.length - 1] !== T[T.length - 1]) o.push(T[T.length - 1]); return o; }
if (typeof module !== "undefined") module.exports = { at, state, clock, chapters, passes, highest, read, SPAN, AIR, ORBIT, GAP };
