//! Makes a name that nobody defines stop the Linux build. `no_panic.rs` leans on that; `build.sh` does the same for Windows.
fn main() {
    if std::env::var("CARGO_CFG_TARGET_OS").as_deref() == Ok("linux") {
        println!("cargo:rustc-cdylib-link-arg=-Wl,-z,defs");
    }
}
