#!/bin/sh
# The Moon trip autopilot against GMAT, all of it.   GMAT=<its folder> sh run.sh <work folder> [trips of each kind, at least 3]
set -e
W=${1:?say where the results go}
N=${2:-100}
mkdir -p "$W/trips" "$W/sky"
W=$(cd "$W" && pwd)
cd "$(dirname "$0")"
sh build.sh "$W/cases.exe"
for k in "Mun out" "Mun flyby" "Mun home" "Minmus out" "Minmus home" "Moon out" "Moon home"; do
  echo "$k"
done | xargs -P 4 -I{} sh -c "mono '$W/cases.exe' $N '$W/trips' {}"
python3 fly.py "$W/trips"
python3 fly.py "$W/trips" 1e-11 plan
python3 fly.py "$W/trips" 1e-13 plan
python3 sky.py "$W/cases.exe" "$W/sky"
python3 stats.py "$W/trips" "$W/sky" "$W/page"
