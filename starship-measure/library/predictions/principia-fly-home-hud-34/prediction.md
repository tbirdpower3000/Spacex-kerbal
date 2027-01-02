# Prediction: Fly home in the KSP Principia game with hud-34

Saved 2027-01-02 02:17 UTC, before the flight. Never change this file: put the comparison beside it.

Ship: Starship V3 Refuelable Earth. Autopilot hud-34 (828e4e35). Load the save, press Fly home, touch nothing.

| Save | Ends | Tries | Hours from the save to the arms | Fuel left |
|---|---|---|---|---|
| "Auto before coming home ..., Y1 D68 11h14" (flight of 2027-01-02 01:24 UTC) | caught at Starbase | first try, no climb back to orbit | 22.46 | 128 t |
| "Auto before coming home ..., Y1 D67 20h41" | caught at Starbase | first try, no climb back to orbit | 10.83 | 128 t |

- Method: the autopilot's own code flown in our simulator (starship-failures/src) round an Earth flattened as in EGM2008 (J2), from the positions in the flight recordings.
- Precision: each flown 10 times with the start varied by a normal error: 0.001 degrees in latitude and longitude, 100 m in height, 0.1 m/s in two speeds, 0.5 t of fuel. Caught 10 of 10 each time. Hours 10.83 in all ten, and 22.46 to 22.47. Fuel left 127 to 128 t (written in whole tonnes).
- Error growth from that start to the end: at most 0.01 h and about 1 t.
- Not in the spread: what our simulator has wrong about KSP's air, the bumps beyond J2, the Moon and the Sun. Over the 11 minutes of the fall the sums with J2 were 146 m from the real flight.
- The older autopilot (hud-32), same start, simulated: still in orbit after 92 h.
- Accuracy: only the real flight can tell.
