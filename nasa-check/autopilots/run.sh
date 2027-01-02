#!/bin/sh
# Flies our autopilots and NASA's published ones in the same simulated ships. Needs Mono, and Python 3 with numpy and scipy.
#   sh nasa-check/autopilots/run.sh <work folder> [landings] [launches]
# About 11 minutes on four processors with 1,000 landings and 300 launches.
set -e
W=${1:?say where the results go}
N=${2:-1000}
L=$((${3:-300} / 4))
mkdir -p "$W/out" "$W/many"
W=$(cd "$W" && pwd)
cd "$(dirname "$0")"
M=../../starship-moon/src
S=../../starship-mod/src/autopilot
METER=$(ls $M/Meter.cs 2>/dev/null || true)
mcs -nowarn:169,219,414 -out:"$W/duel.exe" $M/Descent.cs $METER Apollo.cs Duel.cs
mcs -nowarn:169,219,414 -out:"$W/race.exe" $S/Core.cs $S/Climb.cs $S/Home.cs $S/Ship.cs Shuttle.cs Race.cs
cd "$W"
for n in eagle-apollo eagle-ours starship-apollo starship-apollo-tuned starship-ours; do
  mono duel.exe "$N" out $n > out/$n.txt &
done
wait
for n in climb-ours climb-shuttle climb-shuttle-direct; do
  for s in 1 2 3 4; do
    mono race.exe "$L" many $n $s > many/$n-$s.txt &
  done
  wait
done
for n in climb-ours climb-shuttle climb-shuttle-direct; do
  mono race.exe 0 "" $n > many/$n-one.txt &
done
wait
cd - > /dev/null
python3 stats.py "$W"
python3 shoot.py "$W"
