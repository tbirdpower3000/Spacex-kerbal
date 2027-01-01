# Autopilot for the Moon trip

Flies a Starship from a low orbit to the Moon and into a low orbit there, and flies it home again. It fills the gap between refueling and the automatic landing.

**State:** simulated only. Compiled against KSP 1.12.4 without errors or warnings. Not flown in KSP. Build trip-3 adds the way home by [dips through the air](../moon-return/README.md).

## Install (KSP closed)
Copy `out/plugin/StarshipTrip.dll` to `GameData/StarshipTrip/Plugins/`. Undo: delete `GameData/StarshipTrip`. Build trip-3 goes with autopilot build hud-28 and docking build refuel-19 or later. It needs no other mod, and works with the Moon lander, the crewed, refuelable and tanker ships, V3 and V4.

## Fly it
![The panel in five states](pictures/panel.png)

The picture is drawn outside the game by the panel's own code (`Board.cs`), with the numbers of simulated trips. The line shows how far the ship is. In the bar, grey is the fuel to get there and teal the fuel to come back. Drag the panel anywhere, and press the dash to fold it.

1. Be in a low orbit with the booster gone and nothing docked. The "Moon trip" panel appears.
2. Press "Plan the trip". After a few seconds it says when the burn is, what fuel the trip takes, and whether enough is left to come back. For another moon, such as Minmus, set it as your target first.
3. Press "Go". It waits, burns, corrects its course and brakes into a 20 km orbit (100 km at the real Moon). Then use the automatic landing.
4. In a low orbit of the Moon the panel offers the way home. A Starship with tiles and flaps brakes in the air, dip by dip, and ends in an orbit about 80 km up at Kerbin or 200 km at the real Earth. Then the panel offers Fly home. The Moon lander has no tiles, so it brakes on its engines into a 101 km or 203 km orbit.
5. "Brake in the air at home" switches the dips off. Then every ship brakes on its engines, which takes more fuel but less time.
6. Any flight key, or "Stop", gives you the ship. "Carry on" takes the trip up again, also after loading a saved game.

On the real Earth the cheapest start can be days away: 4.6 days on average in our simulator, 13 at most. In a low orbit KSP limits how fast time can go, so that wait takes a while.

## Home by dips
At the real Earth the dips save about 2,000 m/s of engine braking, at Kerbin about 600. What to expect:

- At the real Earth it takes about 20 dips over two and a half days, and nearly three hours of that are in the air. At Kerbin it is 4 dips in about 5 hours, 27 minutes of them in the air.
- The ship turns its belly to the air before each dip and holds it there with flaps, wheels and thrusters. It pumps fuel forward or back first when it is out of balance, and brakes on its engines when it can't be balanced.
- In the air KSP allows 4 times normal speed at most. The autopilot uses it only while the belly is square to the air.
- The panel shows the dip, the heat, how hot the hottest part is, and how much the air really brakes. A part above 80 % of its limit makes the next dips shallower.
- "Stop" or a flight key in the air leaves the ship on its path through the air. Press "Carry on" to have it caught again.

## How it works
- `Sky.cs`: where a coasting ship goes. Like KSP it lets one world pull at a time. `Route.cs`: finds the burn (Lambert's problem on the way out) and aims it exactly. `Guide.cs`: steers. `Trip.cs` and `Pilot.cs` connect them to KSP, `Board.cs` and `Words.cs` are the panel, and `Desk.cs` puts it on the screen. `Down.cs` runs the dips with the autopilot's own `Dips.cs`, and `Shield.cs` reads KSP's air and heat and holds the belly to the air.
- It aims like real Moon missions do: at a point beside the Moon, in the plane across the path (the "B-plane"), with up to three checks on each leg and a small burn when the lowest point has moved too far.
- During a burn it works out the speed still to be gained, points there and burns until nothing is left. Every two seconds it works out the path again from where it is, so a weak engine corrects itself.
- Readings that can't be true are refused. A burn that takes over 15 % and 40 m/s more than planned is stopped.

Textbook methods, our own limits. SpaceX hasn't published its guidance.

## Test flights
Outside KSP, there and back, from random orbits and dates. Each has errors the guidance isn't told: push 7 % weak to 5 % strong, late and crooked thrust, and slow turning. A seventh flies with half its engines, a quarter gets impossible readings, and a fifth starts afresh on the way, as after loading a saved game. Mean and one standard deviation:

| | Mun, 1,000 | Minmus, 1,000 | Real Moon, 1,000 |
|---|---|---|---|
| There and back | 1,000 | 1,000 | 1,000 |
| **Accuracy and precision:** orbit there, lowest point (wanted 20, 20, 100 km) | 20.0 ± 0.2 km | 19.9 ± 0.1 km | 99.9 ± 0.7 km |
| Orbit at home, lowest point (wanted 101.3, 101.3, 203 km) | 101.4 ± 0.7 km | 101.6 ± 0.7 km | 208.0 ± 1.6 km |
| Burns out, planned | 1,097 ± 18 m/s | 1,067 ± 47 m/s | 3,945 ± 61 m/s |
| Burns home, planned | 1,115 m/s | 1,064 m/s | 3,940 ± 13 m/s |
| Burnt above the plan, out | 0.3 ± 0.3 % | 0.4 ± 0.3 % | 0.7 ± 0.5 % |
| **Error growth:** 1 m/s too much in the burn out moves the lowest point by | 163 ± 51 km | 2,019 ± 989 km | 3,903 ± 1,152 km |
| The same for the burn home | 18 km | 41 km | 134 ± 49 km |

The error growth rows are why it corrects on the way. These flights came after a round of 1,500 in which one ship was lost: its best moment to leave was so close that the long burn should already have begun. The plan now counts the burn's own length, and that flight arrives.

- The real Earth's orbit ends 5 km high, because the long braking burn starts above the lowest point.
- This table is for coming home on the engines: the Moon lander's way, or with the dips switched off.

Coming home by dips, whole trips again. On top of the errors above, drag is 10 % below to 30 % above plan, and the air changes by 15 % (one standard deviation) from one dip to the next:

| | Mun, 1,000 | Minmus, 1,000 | Real Moon, 501 |
|---|---|---|---|
| There and back | 1,000 | 1,000 | 501 |
| **Accuracy and precision:** orbit at home, lowest point (wanted 80, 80, 200 km) | 80.0 ± 0.4 km | 80.0 ± 0.3 km | 201.3 ± 5.4 km |
| Orbit at home, highest point | 94 ± 6 km | 94 ± 6 km | 259 ± 16 km |
| Burns home, from Moon orbit to the last | 515 ± 6 m/s | 465 ± 6 m/s | 1,928 ± 14 m/s |
| Dips | 3.9 ± 0.8 | 3.9 ± 0.9 | 19.3 ± 2.4 |
| Minutes in the air, at normal speed | 27 ± 5 | 27 ± 5 | 170 ± 20 |
| Days from arriving to the low orbit | 0.22 ± 0.02 | 0.22 ± 0.02 | 2.6 ± 0.3 |
| Most heat on the belly (limit 14.5, 14.5, 20 W/cm²) | 5.5 ± 0.4 | 5.6 ± 0.4 | 22.3 ± 0.7 |
| That is, on real tiles | 762 ± 17 °C | 765 ± 17 °C | 1,194 ± 12 °C |
| Most the crew feels in the air | 0.44 g, 0.67 at most | 0.44 g, 0.66 at most | 0.14 g, 0.21 at most |
| **Error growth:** 1 m/s too much in the burn home moves the first dip by | 18 km | 40 km | 134 ± 48 km |

- The heat goes over its limit by about a tenth at the real Earth, because it can't know the air of the next dip. That margin is counted in: see the heat check in [moon-return](../moon-return/README.md).
- In a handful of the Mun and Minmus flights the highest point ended up to 142 km up, after a first dip that was much harder than planned. That costs a little fuel and is safe.
- A separate step-by-step calculation puts the lowest point within about 30 m of the plan's, on 144 plans.
- The ship that never brakes isn't safe: most swing back into a high orbit, but some hit the planet.

Not simulated: KSP's own engine and steering behavior, time warp's small errors, fuel sloshing. The real Moon's figures are written from memory of Real Solar System's and only used in these tests. In the game they are read from KSP. Real flights need more than one world's pull at a time, so don't use this for the real sky.

Run them: `sh flight-standard/run.sh`, or see the top of `src/TripSim.cs`. Requirements: FS-60 to FS-64, and FS-70 to FS-74 for the dips.

## Rust and GMAT listen along
From build trip-4, each finished plan also goes to the [flight core](../flight-core/README.md): the same sums in Rust, and NASA's GMAT if it is installed. They only write how far they are from our plan to `KSP.log`, on lines that start with `[FlightCore]`. Nothing comes back to the autopilot, and the flight is the same without them. This is there to prove them in the game first.

- The Rust sums need `GameData/StarshipCore`. Without it the log says so, and the trip flies as before.
- Settings go in `GameData/StarshipTrip/PluginData/listen.cfg`, which you make yourself: `gmat = <path of GMAT's console program>`, and `listen = false` to switch both off.
- In 45 simulated trips out and home (Mun, Minmus, real Moon) the flights came out exactly the same with and without the Rust sums. Those were within 0.00002 mm/s of the planned burns. Not run in KSP, and not tried with the real GMAT from this plugin.

## For other plugins
`StarshipTrip.Trip` has static `Offer()`, `Begin()`, `Stop()`, `On`, `Title`, `Detail` and `Ended` (how the last trip ended).

## Rebuild
`sh src/make_plugin.sh <KSP Managed folder>`. It compiles the docking's and the autopilot's own sums in, so do it again when `Dock.cs`, `Meet.cs`, `Dips.cs`, `Tanks.cs` or `flight-core/cs` change. `sh src/sim.sh <file.exe>` builds the test flights. Log lines in `KSP.log` start with `[StarshipTrip]`.
