#!/bin/sh
# sh make.sh <copy of KSP_x64_Data/Managed>  ->  ../GameData/StarshipMeasure and ../out/plugin, after testing the sums (Mono: apt install mono-mcs mono-runtime)
cd "$(dirname "$0")" && set -e; O=../GameData/StarshipMeasure; T=$(mktemp -d); python3 ../src/flight16.py $T
mcs -out:$T/check.exe Stats.cs Systems.cs Check.cs; mono $T/check.exe $T/flight16.csv; rm -r $T
[ -n "$1" ] || { echo "sums checked; give KSP's Managed folder to build the plugin"; exit 0; }
R=""; for d in mscorlib System System.Core Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.IMGUIModule UnityEngine.TextRenderingModule UnityEngine.UI UnityEngine.AnimationModule; do R="$R|-r:$1/$d.dll"; done
python3 ../src/flight16.py $O/PluginData; mkdir -p $O/Plugins ../out/plugin; IFS='|'; mcs -target:library -optimize+ -nostdlib -noconfig -out:$O/Plugins/StarshipMeasure.dll $R Stats.cs Systems.cs Reader.cs Conditions.cs Recorder.cs; cp $O/Plugins/StarshipMeasure.dll ../out/plugin/
