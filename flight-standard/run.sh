#!/bin/sh
# Checks the flight code against the rules in README.md. Needs Python 3 and Mono (apt install mono-mcs mono-runtime), not KSP.
#   sh flight-standard/run.sh        code rules, requirements, known-answer and fault tests (about 2 minutes)
#   sh flight-standard/run.sh full   also flies every simulated flight (about 15 minutes on four processors)
#   sh flight-standard/run.sh rules | trips | flights   one third of full: GitHub runs the three side by side
set -e
cd "$(dirname "$0")/.."
A=starship-mod/src/autopilot
T=$(mktemp -d)
trap 'rm -rf "$T"' EXIT
case "$1" in ''|full|rules|trips|flights) ;; *) echo "unknown part: $1"; exit 2 ;; esac
part() { [ "$WHAT" = all ] || [ "$WHAT" = "$1" ]; }
WHAT=all; LONG=$1; case "$1" in rules|trips|flights) WHAT=$1; LONG=full ;; esac

if part rules; then
python3 flight-standard/codecheck.py
python3 flight-standard/trace.py
sh starship-helm/src/check.sh | tail -1

# Every compiler warning counts as an error for the guidance and its tests.
SYSTEMS="$A/Frame.cs $A/Inertia.cs $A/Navigator.cs $A/Health.cs $A/DragWatch.cs $A/Background.cs $A/FlightComputer.cs $A/Course.cs $A/Globe.cs"
F=starship-failures/src
mcs -define:TOLD -warn:4 -warnaserror -optimize+ -out:"$T/tests.exe" $A/Core.cs $A/Climb.cs $A/Home.cs $A/Ship.cs $A/Guard.cs $A/Depart.cs $A/Balance.cs $A/FuelDump.cs $SYSTEMS $F/Worlds.cs $F/Fault.cs $F/ShipBody.cs $F/BoosterFlight.cs $F/ShipFlight.cs flight-standard/src/*.cs
mono "$T/tests.exe" > "$T/tests.txt" || { grep -v ^PASS "$T/tests.txt"; exit 1; }
M=starship-moon/src
mcs -warn:4 -warnaserror -out:"$T/land.exe" $M/Descent.cs $M/Meter.cs $M/Ascent.cs $M/Planner.cs $M/Redirect.cs $M/LandSim.cs
echo "tests: $(grep -c ^PASS "$T/tests.txt") passed"
printf '%s\n' Mun Minmus Moon | xargs -P 3 -I{} sh -c 'mono "$0/land.exe" $1 {} > "$0/{}.log" && tail -1 "$0/{}.log" || { cat "$0/{}.log"; exit 1; }' "$T" "$([ "$LONG" = full ] && echo 300 || echo 20)"
fi

if part trips; then
sh moon-return/run.sh
X=starship-trip/src
sh $X/sim.sh "$T/trip.exe"
printf '%s\n' Mun Minmus Moon | xargs -P 3 -I{} sh -c 'mono "$0/trip.exe" $1 {} > "$0/trip{}.log" && tail -1 "$0/trip{}.log" || { cat "$0/trip{}.log"; exit 1; }' "$T" "$([ "$LONG" = full ] && echo 200 || echo 15)"
printf '%s\n' MunDips MinmusDips MoonDips | xargs -P 3 -I{} sh -c 'mono "$0/trip.exe" $1 {} > "$0/trip{}.log" && tail -1 "$0/trip{}.log" || { cat "$0/trip{}.log"; exit 1; }' "$T" "$([ "$LONG" = full ] && echo 60 || echo 8)"
printf '%s\n' MunDipsPast MinmusDipsPast MoonDipsPast MunPast | xargs -P 4 -I{} sh -c 'mono "$0/trip.exe" $1 {} > "$0/trip{}.log" && tail -1 "$0/trip{}.log" || { cat "$0/trip{}.log"; exit 1; }' "$T" "$([ "$LONG" = full ] && echo 40 || echo 6)"
# every world pulling at once, as with Principia
printf '%s\n' MunAll MinmusDipsAll MoonAll MoonDipsAll | xargs -P 4 -I{} sh -c 'mono "$0/trip.exe" $1 {} > "$0/trip{}.log" && tail -1 "$0/trip{}.log" || { cat "$0/trip{}.log"; exit 1; }' "$T" "$([ "$LONG" = full ] && echo 10 || echo 1)"
# docking and launch windows round the flattened Earth, as with Principia
R=starship-refuel/src
mcs -nowarn:219 -optimize+ -out:"$T/meet.exe" $R/MeetSim.cs $R/Bumpy.cs $R/Meet.cs $R/Dock.cs
mcs -nowarn:219 -optimize+ -out:"$T/launch.exe" $R/LaunchSim.cs $R/Bumpy.cs $R/Launch.cs $R/Meet.cs $R/Dock.cs
M=$([ "$LONG" = full ] && echo 10 || echo 2)
printf '%s\n' "meet.exe $M 1000 0 60 flat" "meet.exe $M 3000 0 60 flat" "launch.exe $M 1 flat" "meet.exe 20 50" |
  xargs -P 4 -I{} sh -c 'mono "$0"/$1 > "$0/$(echo "$1" | tr " " _).log" && echo "$1: $(tail -1 "$0/$(echo "$1" | tr " " _).log")" || { cat "$0/$(echo "$1" | tr " " _).log"; exit 1; }' "$T" {}
fi
[ "$LONG" = full ] && part flights || exit 0

mcs -nowarn:219 -out:"$T/sim.exe" $A/Core.cs $A/Climb.cs $A/Home.cs $A/Ship.cs $A/Sim.cs
# the longest first, so that no processor waits for them at the end
printf '%s\n' 'home earms' 'home e' 'home karms' 'home k' '0 4' '4 8' '8 12' '12 16' '16 20' launch plane apart down hand earth 'flat 6 100' |
  xargs -P "$(nproc)" -I{} sh -c 'mono "$0/sim.exe" $1 > "$0/$(echo "$1" | tr " " _).log" && echo "flights $1: as expected" || { cat "$0/$(echo "$1" | tr " " _).log"; exit 1; }' "$T" {}
