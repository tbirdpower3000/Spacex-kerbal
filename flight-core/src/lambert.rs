//! Lambert's problem: the speeds needed to go from one place to another in a given time.
//!
//! Dario Izzo's method ("Revisiting Lambert's problem", 2015), the same sums as `Orbits.Lambert` in `starship-refuel/src/Meet.cs`.
//! The answer is flown with `coast` before it is given out, so a path that misses is never called a path.

use crate::coast::{coast, State};
use crate::fault::Fault;
use crate::vec3::Vec3;
use core::f64::consts::{LN_2, PI};

/// Householder's steps. Izzo needs 2 or 3; the rest is room.
const STEPS: u32 = 20;
/// Most full turns that may be asked for.
pub const MOST_TURNS: u32 = 100;
/// A path may miss its end by this share of the way.
const MISS: f64 = 1e-6;

/// The question.
#[derive(Clone, Copy, Debug)]
pub struct Ask {
    /// The planet's pull, m3/s2.
    pub mu: f64,
    /// Start, m from the planet's middle.
    pub r1: Vec3,
    /// End, m.
    pub r2: Vec3,
    /// Time between them, s.
    pub t: f64,
    /// The path turns about this direction.
    pub h: Vec3,
    /// Full turns on the way.
    pub turns: u32,
    /// With full turns there are two paths; this picks the one with the larger x.
    pub big: bool,
}

/// The triangle of start, end and the planet's middle, in Izzo's own sizes.
struct Triangle {
    l: f64, // lambda, -1 to 1: how far round the path goes
    t: f64, // the time, without a unit
    n: f64, // full turns
}

/// Time for x, without a unit (Lagrange's equation).
fn time(x: f64, l: f64, n: f64) -> f64 {
    let a = 1.0 / (1.0 - x * x);
    if a > 0.0 {
        let al = 2.0 * libm::acos(x.clamp(-1.0, 1.0));
        let b = libm::copysign(2.0 * libm::asin(libm::sqrt(l * l / a).min(1.0)), l);
        let arcs = (al - libm::sin(al)) - (b - libm::sin(b)) + 2.0 * PI * n;
        return a * libm::sqrt(a) * arcs / 2.0;
    }
    let al = 2.0 * libm::log(x + libm::sqrt(x * x - 1.0));
    let w = libm::sqrt(-l * l / a);
    let b = libm::copysign(2.0 * libm::log(w + libm::sqrt(w * w + 1.0)), l);
    -a * libm::sqrt(-a) * ((b - libm::sinh(b)) - (al - libm::sinh(al))) / 2.0
}

impl Triangle {
    /// Where to start looking.
    fn guess(&self, big: bool) -> Result<f64, Fault> {
        let (l, t, n) = (self.l, self.t, self.n);
        if n > 0.0 {
            if t < n * PI {
                return Err(Fault::NoPath);
            }
            let k = if big { 8.0 * t / (n * PI) } else { (n * PI + PI) / (8.0 * t) };
            let q = libm::pow(k, 2.0 / 3.0);
            return Ok((q - 1.0) / (q + 1.0));
        }
        let t0 = libm::acos(l) + l * libm::sqrt(1.0 - l * l);
        let t1 = 2.0 / 3.0 * (1.0 - l * l * l);
        Ok(if t >= t0 {
            libm::pow(t0 / t, 2.0 / 3.0) - 1.0
        } else if t < t1 {
            2.5 * t1 * (t1 - t) / (t * (1.0 - libm::pow(l, 5.0))) + 1.0
        } else {
            libm::pow(t / t0, LN_2 / libm::log(t1 / t0)) - 1.0
        })
    }

    /// One of Householder's steps: how far x is off.
    fn off(&self, x: f64) -> f64 {
        let (l, l3, k) = (self.l, self.l * self.l * self.l, 1.0 - self.l * self.l);
        let now = time(x, l, self.n);
        let u = 1.0 - x * x;
        let y = libm::sqrt(1.0 - l * l * u);
        let d1 = (3.0 * now * x - 2.0 + 2.0 * l3 * x / y) / u;
        let d2 = (3.0 * now + 5.0 * x * d1 + 2.0 * k * l3 / (y * y * y)) / u;
        let d3 = (7.0 * x * d2 + 8.0 * d1 - 6.0 * k * l3 * l * l * x / libm::pow(y, 5.0)) / u;
        let d = now - self.t;
        d * (d1 * d1 - d * d2 / 2.0) / (d1 * (d1 * d1 - d * d2) + d3 * d * d / 6.0)
    }

    fn solve(&self, big: bool) -> Result<f64, Fault> {
        let mut x = self.guess(big)?;
        for _ in 0..STEPS {
            if libm::fabs(x - 1.0) < 1e-4 {
                x = if x < 1.0 { 1.0 - 1e-4 } else { 1.0 + 1e-4 }; // at 1 exactly the sums divide by nothing
            }
            let step = self.off(x);
            x -= step;
            if !x.is_finite() || x <= -1.0 {
                return Err(Fault::NoPath);
            }
            if libm::fabs(step) <= 1e-11 {
                break;
            }
        }
        if libm::fabs(time(x, self.l, self.n) - self.t) <= 1e-6 * self.t {
            Ok(x)
        } else {
            Err(Fault::NotSettled)
        }
    }
}

/// True when the question can be a real one.
fn sane(q: &Ask) -> bool {
    let (a, b) = (q.r1.mag(), q.r2.mag());
    let places = a > 1.0 && b > 1.0 && a.is_finite() && b.is_finite();
    places && q.h.ordinary() && q.mu > 0.0 && q.mu.is_finite() && q.t > 0.0 && q.t.is_finite() && q.turns <= MOST_TURNS
}

/// The speeds at the start and at the end, m/s.
///
/// # Errors
/// `BadQuestion`, `NoPlane` and `NoPath` when there is no such path, `NotSettled` and `BadAnswer` when it can't be trusted.
pub fn lambert(q: &Ask) -> Result<(Vec3, Vec3), Fault> {
    if !sane(q) {
        return Err(Fault::BadQuestion);
    }
    let (a1, a2, c) = (q.r1.mag(), q.r2.mag(), (q.r2 - q.r1).mag());
    let i1 = q.r1.unit().ok_or(Fault::BadQuestion)?;
    let i2 = q.r2.unit().ok_or(Fault::BadQuestion)?;
    if c < 1.0 || i1.cross(i2).mag() < 1e-9 {
        return Err(Fault::NoPlane);
    }
    let mut ih = i1.cross(i2).unit().ok_or(Fault::NoPlane)?;
    let s = (a1 + a2 + c) / 2.0;
    let mut l = libm::sqrt((1.0 - c / s).max(0.0));
    if ih.dot(q.h) < 0.0 {
        l = -l;
        ih = -ih;
    }
    let tri = Triangle {
        l,
        t: libm::sqrt(2.0 * q.mu / (s * s * s)) * q.t,
        n: f64::from(q.turns),
    };
    let x = tri.solve(q.big)?;
    let y = libm::sqrt(1.0 - l * l * (1.0 - x * x));
    let g = libm::sqrt(q.mu * s / 2.0);
    let p = (a1 - a2) / c;
    let across = g * libm::sqrt((1.0 - p * p).max(0.0)) * (y + l * x);
    let v1 = i1 * (g * ((l * y - x) - p * (l * y + x)) / a1) + ih.cross(i1) * (across / a1);
    let v2 = i2 * (-g * ((l * y - x) + p * (l * y + x)) / a2) + ih.cross(i2) * (across / a2);
    flown(q, c, v1).map(|()| (v1, v2))
}

/// Flies the path and looks whether it arrives.
fn flown(q: &Ask, c: f64, v1: Vec3) -> Result<(), Fault> {
    let end = coast(q.mu, &State { r: q.r1, v: v1 }, q.t)?;
    // a path of several turns goes a longer way, and the rounding grows with it
    let way = (c + q.r1.mag()) * f64::from(q.turns + 1);
    if (end.r - q.r2).mag() <= MISS * way {
        Ok(())
    } else {
        Err(Fault::BadAnswer)
    }
}
