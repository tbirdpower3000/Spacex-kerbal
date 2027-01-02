#!/bin/sh
# sh test.sh      checks buttons and sticks outside the game (mono-mcs). Takes the two classes out of Panel.cs and StationVR.cs, so it tests the real ones.
cd "$(dirname "$0")"; T=$(mktemp -d); { echo 'using System; namespace StationVR {'; sed -n '/public class Press$/,/^    }$/p' Panel.cs; sed -n '/public class Sticks$/,/^    }$/p' StationVR.cs; echo '}'; } > $T/cut.cs; mcs -out:$T/t.exe PressTest.cs $T/cut.cs && mono $T/t.exe
