//! The door to C#: the only file with `unsafe` in it. It reads the question, calls the plain sums and writes the answer.
//!
//! Nothing is kept between calls, so any number of threads may call at the same time.

use crate::coast::{coast, State};
use crate::fault::Fault;
use crate::lambert::{lambert, Ask};
use crate::vec3::Vec3;

/// Goes up whenever a question or an answer changes shape. The C# side refuses any other number.
pub const SHAPE: i32 = 1;

fn code(r: Result<(), Fault>) -> i32 {
    r.err().map_or(0, |f| f as i32)
}

/// The shape of the questions and answers this library knows.
#[no_mangle]
#[must_use]
pub extern "C" fn flight_core_shape() -> i32 {
    SHAPE
}

/// Coasts for `t` seconds. Gives 0, or the number of the fault, and then `to` is left alone.
///
/// # Safety
/// `from` and `to` must each be null or point to a whole `State`.
#[no_mangle]
#[must_use]
pub unsafe extern "C" fn flight_core_coast(mu: f64, from: *const State, t: f64, to: *mut State) -> i32 {
    // SAFETY: the caller promises null or a whole State; null becomes None
    let (from, to) = unsafe { (from.as_ref(), to.as_mut()) };
    let (Some(from), Some(to)) = (from, to) else {
        return Fault::NoPlace as i32;
    };
    code(coast(mu, from, t).map(|s| *to = s))
}

/// Lambert's problem. `v` gets the speeds at the start and the end. Gives 0 or the number of the fault, and then `v` is left alone.
///
/// # Safety
/// `places` must be null or point to three vectors (start, end, turning direction), `v` to two.
#[no_mangle]
#[must_use]
pub unsafe extern "C" fn flight_core_lambert(
    mu: f64,
    places: *const [Vec3; 3],
    t: f64,
    turns: u32,
    big: i32,
    v: *mut [Vec3; 2],
) -> i32 {
    // SAFETY: the caller promises null or whole arrays; null becomes None
    let (places, v) = unsafe { (places.as_ref(), v.as_mut()) };
    let (Some(&[r1, r2, h]), Some(v)) = (places, v) else {
        return Fault::NoPlace as i32;
    };
    let ask = Ask {
        mu,
        r1,
        r2,
        t,
        h,
        turns,
        big: big != 0,
    };
    code(lambert(&ask).map(|(a, b)| *v = [a, b]))
}
