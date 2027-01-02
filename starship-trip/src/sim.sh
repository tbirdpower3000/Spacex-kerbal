#!/bin/sh
# sh sim.sh <trip.exe>             builds the test flights (TripSim.cs). Needs Mono, not KSP.
# sh sim.sh <preview.exe> Preview  builds the pictures of the panel (Preview.cs)
set -e
T=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
cd "$(dirname "$0")"
R=../../starship-refuel/src
A=../../starship-mod/src/autopilot
C=../../flight-core/cs
# Meet.cs is older than the rules and has two unused variables (219).
mcs -warn:4 -warnaserror -nowarn:219 -optimize+ -out:"$T" $R/Dock.cs $R/Meet.cs $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs $A/Dips.cs \
  $C/FlightCore.cs $C/Gmat.cs $C/RealSky.cs $C/Listener.cs \
  -main:StarshipTrip.${2:-TripSim} Sky.cs Heavens.cs Route.cs Ear.cs Guide.cs Down.cs Skies.cs Truth.cs TripSim.cs Words.cs Board.cs Preview.cs
