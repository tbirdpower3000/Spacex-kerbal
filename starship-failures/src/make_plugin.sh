#!/bin/sh
# sh make_plugin.sh <copy of KSP_x64_Data/Managed>  ->  ../out/plugin/StarshipFailures.dll   (Mono's mcs: apt install mono-mcs)
set -e; cd "$(dirname "$0")"; mkdir -p ../out/plugin
R=""; for d in mscorlib System System.Core Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.IMGUIModule UnityEngine.TextRenderingModule UnityEngine.UI UnityEngine.AnimationModule; do R="$R|-r:$1/$d.dll"; done
IFS='|'; mcs -target:library -optimize+ -nostdlib -noconfig -out:../out/plugin/StarshipFailures.dll $R Rules.cs Records.cs Breaker.cs Practice.cs
