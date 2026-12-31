#!/bin/sh
# Checks the fuel gauge's sums and the saving rules without KSP (needs Mono).
#   sh check.sh                about 20 seconds
#   sh check.sh <page.html>    only draws the gauge to a page
# AP and RF: folders with the autopilot's and the docking plugin's source.
set -e; case "$1" in ''|/*) out=$1;; *) out=$PWD/$1;; esac
cd "$(dirname "$0")"; AP=${AP:-../../starship-mod/src/autopilot}; RF=${RF:-../../starship-refuel/src}; T=$(mktemp -d)
if [ -n "$out" ]; then mcs -out:"$T/p.exe" Trip.cs Card.cs Preview.cs && mono "$T/p.exe" "$out"; rm -rf "$T"; exit; fi
mcs -nowarn:0219 -out:"$T/check.exe" Trip.cs Reach.cs Watch.cs Check.cs "$AP/Core.cs" "$AP/Climb.cs" "$AP/Home.cs" "$AP/Ship.cs" "$RF/Meet.cs" "$RF/Dock.cs"
mono "$T/check.exe" > "$T/0" & P=$!
for s in 1 2 3; do mono "$T/check.exe" 24 $s > "$T/$s" & P="$P $!"; done
bad=0; for p in $P; do wait $p || bad=1; done; cat "$T"/[0-3]; rm -rf "$T"; exit $bad
