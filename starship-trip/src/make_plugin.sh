#!/bin/sh
# sh make_plugin.sh <copy of KSP_x64_Data/Managed>  ->  ../out/plugin/StarshipTrip.dll   (Mono's mcs: apt install mono-mcs)
set -e
cd "$(dirname "$0")"
mkdir -p ../out/plugin
R=../../starship-refuel/src
REFS=""
for d in mscorlib System System.Core Assembly-CSharp UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.UI UnityEngine.IMGUIModule \
  UnityEngine.TextRenderingModule; do REFS="$REFS|-r:$1/$d.dll"; done
IFS='|'
mcs -target:library -optimize+ -warn:4 -warnaserror -nowarn:219 -nostdlib -noconfig -out:../out/plugin/StarshipTrip.dll $REFS \
  $R/Dock.cs $R/Meet.cs Sky.cs Route.cs Guide.cs Words.cs Board.cs Trip.cs Desk.cs Pilot.cs
