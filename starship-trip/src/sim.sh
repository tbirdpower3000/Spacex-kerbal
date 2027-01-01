#!/bin/sh
# sh sim.sh <trip.exe>             builds the test flights (TripSim.cs). Needs Mono, not KSP.
# sh sim.sh <preview.exe> Preview  builds the pictures of the panel (Preview.cs)
set -e
T=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
cd "$(dirname "$0")"
R=../../starship-refuel/src
A=../../starship-mod/src/autopilot
# Meet.cs is older than the rules and has two unused variables (219).
mcs -warn:4 -warnaserror -nowarn:219 -optimize+ -out:"$T" $R/Dock.cs $R/Meet.cs $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs $A/Dips.cs \
  -main:StarshipTrip.${2:-TripSim} Sky.cs Route.cs Guide.cs Down.cs Skies.cs TripSim.cs Words.cs Board.cs Preview.cs
