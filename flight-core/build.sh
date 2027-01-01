#!/bin/sh
# Builds the library: for KSP on Windows into out/flight_core.native, and for Linux (tests) into target/.
#   sh build.sh        needs Rust with the target x86_64-pc-windows-gnu, and LLVM's linker (apt install lld)
# The Windows file asks nothing of any other file, not even of Windows itself, so there is nothing else to install.
# Both builds fail if the compiler can't show that the library never stops the game ("panics"). See src/no_panic.rs.
set -e
cd "$(dirname "$0")"
W=x86_64-pc-windows-gnu
cargo build --release --locked
cargo rustc --release --locked --target $W --crate-type staticlib
mkdir -p out
# LLVM's linker complains about a missing name after it has thrown unused code away, so what is left is really used.
ld.lld -m i386pep --shared --gc-sections --no-insert-timestamp --strip-all --dynamicbase --nxcompat --high-entropy-va -Xlink=-noentry \
  -Xlink=-export:flight_core_shape -Xlink=-export:flight_core_coast -Xlink=-export:flight_core_lambert \
  -u flight_core_shape -u flight_core_coast -u flight_core_lambert -o out/flight_core.native target/$W/release/libflight_core.a
