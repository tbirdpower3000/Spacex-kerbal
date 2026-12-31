#!/bin/sh
# Checks failure practice without KSP (needs Mono).
#   sh check.sh          the rules, and a few flights with something broken; about a minute
#   sh check.sh full     every practice flight, as the autopilot is now; about 6 minutes on four processors
#   sh check.sh fixes    the same with the changes in suggested.patch (guidance) and with steering that cancels a crooked push
# AP: folder with the autopilot's source.
set -e; cd "$(dirname "$0")"; AP=$(cd "${AP:-../../starship-mod/src/autopilot}" && pwd); T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
mcs -warn:4 -warnaserror -out:"$T/test.exe" Rules.cs Test.cs; mono "$T/test.exe" > "$T/test.txt" || { cat "$T/test.txt"; exit 1; }; tail -1 "$T/test.txt"
cp "$AP/Core.cs" "$AP/Climb.cs" "$AP/Home.cs" "$AP/Ship.cs" "$T"; D=
want=6
if grep -q well3 "$T/Core.cs"; then D=-define:TOLD; want=7 # hud-17 and later: the changes are in the autopilot, and the booster's dead engines are counted
elif [ "$1" = fixes ]; then patch -s -d "$T" -p1 < suggested.patch; D=-define:TOLD; fi
[ "$1" != fixes ] || export TRIM=1
mcs $D -nowarn:0219 -optimize+ -out:"$T/fly.exe" Worlds.cs Fault.cs ShipBody.cs ShipFlight.cs BoosterFlight.cs ClimbFlight.cs Flights.cs "$T/Core.cs" "$T/Climb.cs" "$T/Home.cs" "$T/Ship.cs"
fly() { xargs -P "$(nproc)" -I{} sh -c 'mono "$0/fly.exe" $1 > "$0/$(echo "$1" | tr " " _).txt" || echo "FAILED to run: $1"' "$T" {}; cat "$T"/ship_*.txt "$T"/booster_*.txt "$T"/climb_*.txt | sort; }
! grep -q ThreeCanFinish "$T/Ship.cs" || want=8 # hud-18 and later: Starship also copes with two dead center engines in the landing burn
if [ -n "$1" ]; then
  { for w in k e; do for i in $(seq 0 22); do [ $w = k ] && f=100 || f=60; echo "ship $w $i $f"; echo "ship $w $i 209"; done
    for i in $(seq 0 11); do echo "booster $w $i"; done; for i in $(seq 0 7); do echo "climb $w $i"; done; done; } | fly
  exit
fi
# a change in any of these is worth a look: the autopilot copes with the first six, with the seventh since hud-18, and with the last since hud-17
printf '%s\n' 'ship k 0 100' 'ship e 5 60' 'ship k 15 100' 'booster k 0' 'booster e 2' 'climb k 4' 'ship k 8 100' 'booster e 5' | fly > "$T/all.txt"
cat "$T/all.txt"; good=$(grep -c '| OK' "$T/all.txt"); lost=$(grep -c '| LOST' "$T/all.txt" || true)
[ "$good" = $want ] && [ "$lost" = $((8 - want)) ] || { echo "expected $want OK and $((8 - want)) LOST"; exit 1; }
