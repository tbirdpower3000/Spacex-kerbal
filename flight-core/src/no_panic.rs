//! Rust stops the whole program when something goes badly wrong (a "panic"), and here that would be KSP itself.
//! So this library must not have one anywhere. The handler below calls a name that doesn't exist. If the compiler can't
//! prove that no panic is left, the name stays in and the build fails.

extern "C" {
    fn flight_core_can_panic() -> !;
}

#[panic_handler]
fn panic(_: &core::panic::PanicInfo<'_>) -> ! {
    // SAFETY: never runs, and never links
    unsafe { flight_core_can_panic() }
}

/// Named by Rust's own ready-made parts for cleaning up after a panic. There is none, so it is never called.
#[no_mangle]
extern "C" fn rust_eh_personality() {}
