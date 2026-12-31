#!/bin/sh
# sh make_plugin.sh <copy of KSP_x64_Data/Managed>  ->  ../out/plugin/StarshipRefuel.dll   (Mono's mcs: apt install mono-mcs)
cd "$(dirname "$0")" && mkdir -p ../out/plugin && mcs -target:library -out:../out/plugin/StarshipRefuel.dll -nostdlib -noconfig -r:"$1/mscorlib.dll" -r:"$1/System.dll" -r:"$1/System.Core.dll" -r:"$1/Assembly-CSharp.dll" -r:"$1/UnityEngine.dll" -r:"$1/UnityEngine.CoreModule.dll" -r:"$1/UnityEngine.PhysicsModule.dll" -r:"$1/UnityEngine.UI.dll" StarshipRefuel.cs Physics.cs Dock.cs Meet.cs Docking.cs Launch.cs LaunchWindow.cs
