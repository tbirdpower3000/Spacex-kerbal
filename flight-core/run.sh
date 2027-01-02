#!/bin/sh
# Builds the Rust sums, checks them against the rules, and flies them next to the C# ones. Under a minute.
# Needs Rust with the target x86_64-pc-windows-gnu, LLVM's linker and Mono (apt install lld mono-mcs mono-runtime), not KSP.
#   sh flight-core/run.sh                                   GMAT=<its console program> also tries the bridge with the real GMAT
set -e
cd "$(dirname "$0")"
python3 check.py
cargo clippy --release --locked --quiet
sh build.sh
mkdir -p out/test
R=../starship-refuel/src
A=../starship-mod/src/autopilot
X=../starship-trip/src
# Sky.cs knows the dips through the air (Down.cs), and those need the guidance and the autopilot's own sums.
OLD="$R/Dock.cs $R/Meet.cs $X/Sky.cs $X/Heavens.cs $X/Route.cs $X/Words.cs $X/Guide.cs $X/Down.cs $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs $A/Dips.cs"
# Meet.cs is older than the rules and has two unused variables (219).
mcs -warn:4 -warnaserror -nowarn:219 -optimize+ -out:out/test/tests.exe cs/FlightCore.cs cs/Tests.cs $OLD &
mcs -warn:4 -warnaserror -nowarn:219 -optimize+ -out:out/test/bridge.exe cs/FlightCore.cs cs/Gmat.cs cs/RealSky.cs cs/Desk.cs cs/Listener.cs cs/BridgeTests.cs $OLD
wait $!
mono out/test/tests.exe target/release/libflight_core.so
mono out/test/bridge.exe target/release/libflight_core.so out/test/work $GMAT
