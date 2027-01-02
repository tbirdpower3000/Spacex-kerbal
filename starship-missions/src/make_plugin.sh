#!/bin/sh
# sh make_plugin.sh <copy of KSP_x64_Data/Managed>  ->  ../out/plugin/StarshipMissions.dll   (Mono's mcs: apt install mono-mcs)
# RF: folder with StarshipRefuel.dll, which the bot uses directly. The autopilot is looked up by name when the game runs.
set -e; cd "$(dirname "$0")"; mkdir -p ../out/plugin; RF=${RF:-../../starship-refuel/out/plugin}
R=""
for d in mscorlib System System.Core Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.IMGUIModule \
  UnityEngine.TextRenderingModule UnityEngine.InputLegacyModule UnityEngine.UI UnityEngine.AnimationModule; do R="$R|-r:$1/$d.dll"; done
IFS='|'; mcs -target:library -optimize+ -warnaserror -nostdlib -noconfig -out:../out/plugin/StarshipMissions.dll $R "-r:$RF/StarshipRefuel.dll" Bot.cs Rocket.cs Lapse.cs Panel.cs Link.cs Eyes.cs Hands.cs Mission.cs
