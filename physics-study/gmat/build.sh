#!/bin/sh
# Builds plans.exe from the autopilot's own files. Needs Mono, not KSP, and the Moon trip autopilot with Heavens.cs in it (trip-8 or newer).
#   sh build.sh <plans.exe>
set -e
T=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
cd "$(dirname "$0")"
R=../../starship-refuel/src
A=../../starship-mod/src/autopilot
X=../../starship-trip/src
# Meet.cs is older than the rules and has two unused variables (219).
mcs -warn:4 -warnaserror -nowarn:219 -optimize+ -out:"$T" $R/Dock.cs $R/Meet.cs $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs $A/Dips.cs \
  $X/Sky.cs $X/Heavens.cs $X/Route.cs $X/Guide.cs $X/Down.cs $X/Words.cs Plans.cs
