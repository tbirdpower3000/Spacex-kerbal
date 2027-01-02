#!/bin/sh
# sh build.sh <work folder>: the worlds' tables trip-nbody.exe (the autopilot as it is) and trip-trial.exe (the trial rewrite). Needs Mono, and Python with numpy, jplephem and naif-de440.
# Needs the sources of trip-5 (pull request 54) in starship-trip/src, or their folder in TRIP.
set -e
W=$(cd "$1" && pwd)
cd "$(dirname "$0")"
R=${REFUEL:-../starship-refuel/src}
A=${AUTOPILOT:-../starship-mod/src/autopilot}
T=${TRIP:-../starship-trip/src}
C=${CORE:-../flight-core/cs}
python3 worlds.py "$W"
mkdir -p "$W/trial"
python3 prototype.py "$T" "$W/trial"
python3 make_tripsim.py "$T/TripSim.cs" "$W/TripSimN.cs"
python3 make_tripsim.py "$T/TripSim.cs" "$W/trial/TripSimN.cs" trial
build() {
  mcs -nowarn:219 -optimize+ -out:"$1" $R/Dock.cs $R/Meet.cs $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs $A/Dips.cs \
    "$C/FlightCore.cs" "$C/Gmat.cs" "$C/RealSky.cs" "$C/Listener.cs" -main:StarshipTrip.TripSim \
    "$2/Sky.cs" "$2/Route.cs" "$2/Guide.cs" "$3/TripSimN.cs" "$T/Ear.cs" "$T/Down.cs" "$T/Skies.cs" "$T/Words.cs" "$T/Board.cs" "$T/Preview.cs" NBody.cs
}
build "$W/trip-nbody.exe" "$T" "$W"
build "$W/trip-trial.exe" "$W/trial" "$W/trial"
