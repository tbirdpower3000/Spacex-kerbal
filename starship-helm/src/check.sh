#!/bin/sh
# sh check.sh   tests Helm.cs with two plugins that each have their own copy of it. Needs Mono, not KSP.
set -e
cd "$(dirname "$0")"
T=$(mktemp -d)
trap 'rm -rf "$T"' EXIT
mcs -warn:4 -warnaserror -nowarn:436 -target:library -out:"$T/Other.dll" Helm.cs Other.cs
mcs -warn:4 -warnaserror -nowarn:436 -out:"$T/check.exe" -r:"$T/Other.dll" Helm.cs Check.cs
mono "$T/check.exe"
