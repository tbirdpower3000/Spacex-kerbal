#!/bin/sh
# sh check.sh [<copy of KSP_x64_Data/Managed>]   Flies pretend flights past the callouts, and checks that every line has its file
# and the other way round. With KSP's own files it also looks up every name in the real plugins. A few seconds, needs Mono.
set -e; M=$1; cd "$(dirname "$0")"; T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
PY=${PYTHON:-python3}; G=../out/GameData/StarshipSounds
$PY -c "import lines; print('\n'.join(sorted(lines.LINES)))" > "$T/lines"
ls $G/Voice | sed 's/\.ogg$//' | LC_ALL=C sort | diff "$T/lines" - || { echo "The voice files and lines.py differ: run voice.py"; exit 1; }
for t in $($PY -c "import tones; print(' '.join(tones.TONES))"); do [ -s "$G/Tones/$t.ogg" ] || { echo "no tone $t"; exit 1; }; done
mcs -warnaserror -out:"$T/t.exe" Callouts.cs Wires.cs SoundsTest.cs
mono "$T/t.exe" words "$T/lines"
[ -z "$M" ] && exit 0
cp "$M"/Assembly*.dll "$M"/Unity*.dll ../../starship-mod/out/plugin/StarshipAutopilot.dll ../../starship-refuel/out/plugin/StarshipRefuel.dll \
  ../../starship-trip/out/plugin/StarshipTrip.dll ../../starship-moon/out/plugin/StarshipMoon.dll ../../starship-gauge/out/plugin/StarshipGauge.dll "$T"
mono "$T/t.exe" names "$T/StarshipGauge.dll" "$T"/Starship[!G]*.dll
