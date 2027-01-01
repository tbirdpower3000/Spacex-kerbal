//! Where a coasting ship goes: one planet's pull, no engines, no air.
//!
//! Universal variables, the same sums as `Conic.Coast` in `starship-trip/src/Sky.cs`. Every step stays between two bounds,
//! so it can't run away on long thin orbits. Metres, seconds, one set of axes that never turns.

use crate::fault::Fault;
use crate::vec3::Vec3;
use core::f64::consts::PI;

/// Steps that are always enough: halving alone reaches the last digit in about 60.
const STEPS: u32 = 80;
/// The energy and the turning of the orbit may not change by more than this share.
const KEPT: f64 = 1e-6;

/// A ship's place and speed from the planet's middle.
#[repr(C)]
#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct State {
    /// m
    pub r: Vec3,
    /// m/s
    pub v: Vec3,
}

/// What stays the same while x is looked for.
struct Orbit {
    r0: f64,    // m
    slope: f64, // r.v / root(mu)
    al: f64,    // 1/m, one over half the orbit's length. Below zero when the ship is leaving for good
}

/// The two Stumpff functions: cosine and sine for closed orbits, their open cousins for the others.
fn stumpff(z: f64) -> (f64, f64) {
    let q = libm::sqrt(libm::fabs(z));
    if q < 1e-3 {
        (0.5 - z / 24.0, 1.0 / 6.0 - z / 120.0)
    } else if z > 0.0 {
        ((1.0 - libm::cos(q)) / z, (q - libm::sin(q)) / (q * z))
    } else {
        ((libm::cosh(q) - 1.0) / -z, (libm::sinh(q) - q) / (q * -z))
    }
}

impl Orbit {
    /// root(mu) times the time that belongs to x, and the distance there, which is how fast the first one grows.
    fn reach(&self, x: f64) -> (f64, f64) {
        let z = self.al * x * x;
        let (c, s) = stumpff(z);
        let k = 1.0 - self.al * self.r0;
        let time = self.slope * x * x * c + k * x * x * x * s + self.r0 * x;
        let away = self.slope * x * (1.0 - z * s) + k * x * x * c + self.r0;
        (time, away.max(1.0))
    }

    /// An x that is surely far enough. want: root(mu) times the time.
    fn bound(&self, side: f64, want: f64) -> f64 {
        if self.al > 0.0 {
            return 2.1 * PI / libm::sqrt(self.al);
        }
        let mut to = libm::sqrt(self.r0) / 8.0;
        for _ in 0..STEPS {
            if self.reach(side * to).0 * side >= want {
                break;
            }
            to *= 2.0;
        }
        to
    }

    /// The x that belongs to this time: Newton's steps, halved whenever one would leave the bounds.
    fn solve(&self, side: f64, want: f64) -> Result<f64, Fault> {
        let (mut from, mut to) = (0.0, self.bound(side, want));
        let mut x = if self.al > 0.0 { want * self.al } else { to / 2.0 };
        for _ in 0..STEPS {
            let (time, away) = self.reach(side * x);
            let off = time * side - want;
            if off > 0.0 {
                to = x;
            } else {
                from = x;
            }
            let mut next = x - off / away;
            if !(next >= from && next <= to) {
                next = (from + to) / 2.0;
            }
            let step = libm::fabs(next - x);
            x = next;
            if step <= 1e-13 * libm::fabs(x) + 1e-12 {
                return Ok(x * side);
            }
        }
        // the last digits can keep hopping; that is fine as long as the time is right
        let off = libm::fabs(self.reach(side * x).0 * side - want);
        if off <= 1e-9 * (want + self.r0) {
            Ok(x * side)
        } else {
            Err(Fault::NotSettled)
        }
    }
}

/// Energy per kilogram, J/kg.
fn energy(mu: f64, s: &State) -> f64 {
    s.v.dot(s.v) / 2.0 - mu / s.r.mag()
}

/// An orbit keeps its energy and its turning. An answer that doesn't is refused.
fn kept(mu: f64, a: &State, b: &State) -> bool {
    let scale = mu / a.r.mag() + a.v.dot(a.v);
    let turning = (a.r.cross(a.v) - b.r.cross(b.v)).mag();
    libm::fabs(energy(mu, a) - energy(mu, b)) <= KEPT * scale
        && turning <= KEPT * a.r.mag() * libm::sqrt(scale)
}

/// Where the ship is after `t` seconds. Below zero looks back. mu: the planet's pull, m3/s2.
///
/// # Errors
/// `BadQuestion` for numbers that can't be, `NotSettled` and `BadAnswer` when the answer can't be trusted.
pub fn coast(mu: f64, from: &State, t: f64) -> Result<State, Fault> {
    let r0 = from.r.mag();
    let sane = mu > 0.0 && mu.is_finite() && r0 > 1.0 && r0.is_finite() && from.v.ordinary();
    if !sane || !t.is_finite() {
        return Err(Fault::BadQuestion);
    }
    let root = libm::sqrt(mu);
    let o = Orbit {
        r0,
        slope: from.r.dot(from.v) / root,
        al: 2.0 / r0 - from.v.dot(from.v) / mu,
    };
    let mut left = t;
    if o.al > 0.0 {
        // whole turns change nothing
        let turn = 2.0 * PI / (root * libm::pow(o.al, 1.5));
        left -= turn * libm::round(t / turn);
    }
    let side = if left < 0.0 { -1.0 } else { 1.0 };
    let x = o.solve(side, root * libm::fabs(left))?;
    let (c, s) = stumpff(o.al * x * x);
    let (f, g) = (1.0 - x * x / r0 * c, left - x * x * x * s / root);
    let r = from.r * f + from.v * g;
    let far = r.mag();
    let fd = root / (far * r0) * (o.al * x * x * x * s - x);
    let gd = 1.0 - x * x / far * c;
    let to = State {
        r,
        v: from.r * fd + from.v * gd,
    };
    if kept(mu, from, &to) {
        Ok(to)
    } else {
        Err(Fault::BadAnswer)
    }
}
