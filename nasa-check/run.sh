#!/bin/sh
# Flies our sums again in NASA's programs. Needs Mono, Node, Python 3 with numpy, and the programs from README.md.
#   GMAT=<folder of GMAT R2026a> SIM=<folder built with trick-CP> sh nasa-check/run.sh <work folder>
# Leave GMAT or SIM out to skip that half. The JEOD half takes about 10 minutes on four processors, the GMAT half about 4.
set -e
W=${1:?say where the work files go}
mkdir -p "$W"
W=$(cd "$W" && pwd)
cd "$(dirname "$0")"
if [ -n "$GMAT" ]; then
  node planner_cases.js > "$W/cases.json"
  python3 gmat_check.py "$W/cases.json" "$W/gmat"
fi
if [ -n "$SIM" ]; then
  S=../starship-refuel/src
  python3 dock_copy.py $S/DockSim.cs "$W/DockCopy.cs"
  mcs -nowarn:169,219,414 -main:Ours -out:"$W/ours.exe" ours.cs "$W/DockCopy.cs" $S/Dock.cs $S/Meet.cs
  OURS="$W/ours.exe" python3 jeod_check.py "$W/jeod"
fi
