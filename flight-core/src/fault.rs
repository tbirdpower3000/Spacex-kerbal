//! Why a sum was refused. Every public sum gives an answer or one of these, never a number that can't be trusted.

/// The reason there is no answer. The numbers are what C# gets, 0 stands for "all is well".
#[repr(i32)]
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Fault {
    /// A question with something that isn't an ordinary number, or a size that can't be.
    BadQuestion = 1,
    /// The two places are in line with the planet's middle, so the path's plane isn't known.
    NoPlane = 2,
    /// No path does this: not that many turns in that time.
    NoPath = 3,
    /// The steps ran out before the answer was good enough.
    NotSettled = 4,
    /// The answer failed its own check.
    BadAnswer = 5,
    /// C# gave no place to read from or write to.
    NoPlace = 6,
}
