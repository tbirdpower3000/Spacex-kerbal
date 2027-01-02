#!/bin/sh
# sh make_plugin.sh <copy of KSP_x64_Data/Managed>  ->  ../out/plugin/StarshipTrip.dll   (Mono's mcs: apt install mono-mcs)
set -e
cd "$(dirname "$0")"
mkdir -p ../out/plugin
R=../../starship-refuel/src
A=../../starship-mod/src/autopilot
C=../../flight-core/cs
REFS=""
for d in mscorlib System System.Core Assembly-CSharp UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.UI UnityEngine.IMGUIModule \
  UnityEngine.TextRenderingModule; do REFS="$REFS|-r:$1/$d.dll"; done
IFS='|'
mcs -target:library -optimize+ -warn:4 -warnaserror -nowarn:219 -nostdlib -noconfig -out:../out/plugin/StarshipTrip.dll $REFS \
  $R/Dock.cs $R/Meet.cs $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs $A/Balance.cs $A/Tanks.cs $A/Dips.cs $C/FlightCore.cs $C/Gmat.cs $C/RealSky.cs $C/Listener.cs \
  ../../starship-helm/src/Helm.cs ../../starship-helm/src/AutoWarp.cs Sky.cs Heavens.cs Route.cs Ear.cs Guide.cs Down.cs Words.cs Board.cs Trip.cs Shield.cs Desk.cs Sums.cs Pilot.cs
