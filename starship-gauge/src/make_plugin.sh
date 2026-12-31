#!/bin/sh
# sh make_plugin.sh <copy of KSP_x64_Data/Managed>  ->  ../out/plugin/StarshipGauge.dll   (Mono's mcs: apt install mono-mcs)
# Compiles the autopilot's and the docking plugin's sums in unchanged. AP and RF: other folders to take them from.
set -e; cd "$(dirname "$0")"; mkdir -p ../out/plugin; AP=${AP:-../../starship-mod/src/autopilot}; RF=${RF:-../../starship-refuel/src}
R=""; for d in mscorlib System System.Core Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.IMGUIModule UnityEngine.TextRenderingModule UnityEngine.UI UnityEngine.AnimationModule; do R="$R|-r:$1/$d.dll"; done
IFS='|'; mcs -target:library -optimize+ -nowarn:0219 -nostdlib -noconfig -out:../out/plugin/StarshipGauge.dll $R Trip.cs Reach.cs Watch.cs Card.cs Gauge.cs "$AP/Core.cs" "$AP/Climb.cs" "$AP/Home.cs" "$AP/Ship.cs" "$RF/Meet.cs" "$RF/Dock.cs"
