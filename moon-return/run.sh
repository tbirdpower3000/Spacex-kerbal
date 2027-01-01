#!/bin/sh
# Flies a few Moon returns by dips, outside the game. Needs Mono. Fails when a ship is lost or gets too hot.
set -e
cd "$(dirname "$0")/.."
A=starship-mod/src/autopilot
T=$(mktemp -d)
trap 'rm -rf "$T"' EXIT
mcs -warn:4 -warnaserror -optimize+ -out:"$T/dips.exe" moon-return/DipSim.cs $A/Dips.cs $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs
printf '%s\n' 'Earth 5 20000 14.5' 'Earth 8 20000 20' 'Kerbin 30 3000 14.5' | xargs -P 3 -I{} sh -c 'mono "$0/dips.exe" $1 > "$0/$(echo "$1" | tr " " _).log" || { cat "$0/$(echo "$1" | tr " " _).log"; exit 1; }' "$T" {}
grep -h reached "$T"/*.log
# the tiles in KSP's own heat sums, and whether flaps and wheels can hold the belly to the air
mono "$T/dips.exe" Earth 1 20000 20 track | python3 moon-return/heat.py earth
mono "$T/dips.exe" Kerbin 1 3000 14.5 track | python3 moon-return/heat.py kerbin
F=starship-failures/src
mcs -warn:4 -warnaserror -optimize+ -out:"$T/hold.exe" moon-return/HoldSim.cs $F/Worlds.cs $F/Fault.cs $F/ShipBody.cs \
  $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs
mono "$T/hold.exe" > "$T/hold.txt" || { cat "$T/hold.txt"; exit 1; }
tail -1 "$T/hold.txt"
