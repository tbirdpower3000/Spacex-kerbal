#!/bin/sh
# Compiles the plugin and lays out GameData/StarbaseJSC. $1 = folder with KSP's KSP_x64_Data/Managed DLLs (not included, they belong to the game)
set -e; cd "$(dirname "$0")"; O=../out/GameData/StarbaseJSC; mkdir -p $O/Plugins; R=""; for d in Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.IMGUIModule UnityEngine.TextRenderingModule UnityEngine.UI UnityEngine.UIModule UnityEngine.AnimationModule UnityEngine.InputLegacyModule mscorlib System System.Core; do R="$R -r:$1/$d.dll"; done
mcs -nostdlib -noconfig -target:library -optimize+ -out:$O/Plugins/StarbaseJSC.dll $R StarbaseJSC.cs; cp sites.cfg $O/sites.cfg; ls -lR $O
