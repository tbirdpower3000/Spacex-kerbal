#!/bin/sh
# Rebuilds the mod into ready-to-install/.
#   sh build.sh                                   models, textures, settings and rockets; keeps the plugins already in the repository
#   sh build.sh "<KSP folder>/KSP_x64_Data/Managed"   also compiles the plugins (needs Mono) against your own copy of KSP
# PYTHON=... picks the Python to use (3.11, with requirements.txt installed).
set -e; cd "$(dirname "$0")"; PY=${PYTHON:-python3}
if [ -n "$1" ]; then
  M=$(cd "$1" && pwd); [ -f "$M/Assembly-CSharp.dll" ] || { echo "No Assembly-CSharp.dll in $M"; exit 1; }
  sh starship-mod/src/make_plugin.sh "$M"; sh starship-mod/src/autopilot/make.sh "$M"; sh starship-refuel/src/make_plugin.sh "$M"; sh starship-moon/src/make_plugin.sh "$M"; sh starship-trip/src/make_plugin.sh "$M"; sh starship-crew/src/make_plugin.sh "$M"; sh starship-gauge/src/make_plugin.sh "$M"; sh starship-failures/src/make_plugin.sh "$M"; sh starship-missions/src/make_plugin.sh "$M"; sh starship-sounds/src/make_plugin.sh "$M"; sh starship-measure/plugin/make.sh "$M"; sh f104/src/make_plugin.sh "$M"; sh starbase-jsc/src/make_mod.sh "$M"
fi
run() { "$@" > "$T/$n.log" 2>&1 || { echo "FAILED: $*"; tail -20 "$T/$n.log"; return 1; }; echo "done: $*"; }
T=$(mktemp -d); pids=""; n=0
for s in starship-mod/src/build.py starship-mod/src/kspparts.py starbase-jsc/src/build.py starship-refuel/src/makeparts.py starship-v4/src/make4.py starship-moon/src/mission.py starship-moon/src/makelander.py f104/src/makeparts.py; do n=$((n+1)); run "$PY" $s & pids="$pids $!"; done
for p in $pids; do wait $p; done
n=$((n+1)); run "$PY" starship-crew/src/makecrew.py & p=$!; n=$((n+1)); run "$PY" starship-v4/src/makemoon4.py; wait $p      # reads the lander's and the refueling parts' scripts
cp starbase-jsc/src/sites.cfg starbase-jsc/out/GameData/StarbaseJSC/
pids=""; for s in tools/assemble.py starship-mod/src/balance.py starship-mod/src/rcscheck.py starship-mod/src/gimbalcheck.py starship-mod/src/turncheck.py starship-v4/src/check.py starship-v4/src/checkmoon4.py flight-forecast/check.py starship-moon/src/check.py starship-crew/src/check.py f104/src/check.py; do n=$((n+1)); run "$PY" $s & pids="$pids $!"; done
if command -v mcs >/dev/null && command -v mono >/dev/null; then n=$((n+1)); run "$PY" starship-refuel/src/check.py & pids="$pids $!"; n=$((n+1)); run env PYTHON="$PY" sh starship-mod/src/heattest.sh & pids="$pids $!"; n=$((n+1)); run sh starship-gauge/src/check.sh & pids="$pids $!"; n=$((n+1)); run sh starship-failures/src/check.sh & pids="$pids $!"; n=$((n+1)); run sh starship-measure/plugin/make.sh & pids="$pids $!"; else echo "skipped: starship-refuel/src/check.py, starship-mod/src/heattest.sh, starship-gauge/src/check.sh, starship-failures/src/check.sh and starship-measure/plugin/make.sh (need Mono)"; fi
if command -v mcs >/dev/null && command -v mono >/dev/null; then n=$((n+1)); run sh starship-missions/src/check.sh & pids="$pids $!"; else echo "skipped: starship-missions/src/check.sh (needs Mono)"; fi
if command -v mcs >/dev/null && command -v mono >/dev/null; then n=$((n+1)); run env PYTHON="$PY" sh starship-sounds/src/check.sh & pids="$pids $!"; else echo "skipped: starship-sounds/src/check.sh (needs Mono)"; fi
for s in conditions library measures; do n=$((n+1)); run "$PY" starship-measure/src/$s.py test & pids="$pids $!"; done
if command -v node >/dev/null; then n=$((n+1)); run node flight-replay/check.js & pids="$pids $!"; n=$((n+1)); run "$PY" flight-replay/livecheck.py & pids="$pids $!"; n=$((n+1)); run env PYTHON="$PY" node mission-planner/check.js & pids="$pids $!"; n=$((n+1)); run node space-economy/check.js & pids="$pids $!"; n=$((n+1)); run env PYTHON="$PY" node starship-v4/src/moontrip.js & pids="$pids $!"; else echo "skipped: flight-replay/check.js, mission-planner/check.js, space-economy/check.js and starship-v4/src/moontrip.js (need Node)"; fi
for p in $pids; do wait $p; done
rm -rf "$T"
