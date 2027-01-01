//! Orbit sums for the Starship mod, loaded into KSP by `FlightCore.cs`.
//!
//! Written to the Power of Ten rules of NASA's Jet Propulsion Laboratory: every loop has a fixed limit, nothing calls itself,
//! no memory is asked for, functions are short and every answer is checked. README.md says how each rule is enforced.
#![cfg_attr(not(feature = "std"), no_std)]

pub mod coast;
#[allow(unsafe_code)]
mod door;
pub mod fault;
pub mod lambert;
#[cfg(not(feature = "std"))]
#[allow(unsafe_code)]
mod no_panic;
pub mod vec3;
