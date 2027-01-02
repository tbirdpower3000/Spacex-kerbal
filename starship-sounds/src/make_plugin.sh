#!/bin/sh
# sh make_plugin.sh <copy of KSP_x64_Data/Managed>  ->  ../out/plugin/StarshipSounds.dll   (Mono's mcs: apt install mono-mcs)
# The other plugins are looked up by name when the game runs, so this one needs none of them to build,
# only the notice they share (starship-helm/src/Helm.cs).
set -e; cd "$(dirname "$0")"; mkdir -p ../out/plugin
R=""
for d in mscorlib System System.Core Assembly-CSharp Assembly-CSharp-firstpass UnityEngine UnityEngine.CoreModule UnityEngine.AudioModule; do R="$R|-r:$1/$d.dll"; done
IFS='|'; mcs -target:library -optimize+ -warn:4 -warnaserror -nostdlib -noconfig -out:../out/plugin/StarshipSounds.dll $R ../../starship-helm/src/Helm.cs Callouts.cs Wires.cs Watch.cs Speaker.cs
