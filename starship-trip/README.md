# Autopilot for the Moon trip

Flies a Starship from a low orbit to the Moon and into a low orbit there, and flies it home again. It fills the gap between refueling and the automatic landing.

**State:** simulated only. Compiled against KSP 1.12.4 without errors or warnings. Not flown in KSP.

## Install (KSP closed)
Copy `out/plugin/StarshipTrip.dll` to `GameData/StarshipTrip/Plugins/`. Undo: delete `GameData/StarshipTrip`. It needs no other mod, and works with the Moon lander, the crewed, refuelable and tanker ships, V3 and V4.

## Fly it
![The panel in four states](pictures/panel.png)

The picture is drawn outside the game by the panel's own code (`Board.cs`), with the numbers of a simulated Mun trip. The line shows how far the ship is. In the bar, grey is the fuel to get there and teal the fuel to come back. Drag the panel anywhere, and press the dash to fold it.

1. Be in a low orbit with the booster gone and nothing docked. The "Moon trip" panel appears.
2. Press "Plan the trip". After a few seconds it says when the burn is, what fuel the trip takes, and whether enough is left to come back. For another moon, such as Minmus, set it as your target first.
3. Press "Go". It waits, burns, corrects its course and brakes into a 20 km orbit (100 km at the real Moon). Then use the automatic landing.
4. In a low orbit of the Moon the panel offers the way home. It ends in orbit, 101 km up at Kerbin or 203 km at the real Earth, where Fly home takes over.
5. Any flight key, or "Stop", gives you the ship. "Carry on" takes the trip up again, also after loading a saved game.

On the real Earth the cheapest start can be days away: 4.6 days on average in our simulator, 13 at most. In a low orbit KSP limits how fast time can go, so that wait takes a while.

## How it works
- `Sky.cs`: where a coasting ship goes. Like KSP it lets one world pull at a time. `Route.cs`: finds the burn (Lambert's problem on the way out) and aims it exactly. `Guide.cs`: steers. `Trip.cs` and `Pilot.cs` connect them to KSP, `Board.cs` and `Words.cs` are the panel, and `Desk.cs` puts it on the screen.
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
- A separate step-by-step calculation puts the lowest point within about 30 m of the plan's, on 144 plans.
- The ship that never brakes isn't safe: most swing back into a high orbit, but some hit the planet.

Not simulated: KSP's own engine and steering behavior, time warp's small errors, fuel sloshing. The real Moon's figures are written from memory of Real Solar System's and only used in these tests. In the game they are read from KSP. Real flights need more than one world's pull at a time, so don't use this for the real sky.

Run them: `sh flight-standard/run.sh`, or see the top of `src/TripSim.cs`. Requirements: FS-60 to FS-64.

## For other plugins
`StarshipTrip.Trip` has static `Offer()`, `Begin()`, `Stop()`, `On`, `Title`, `Detail` and `Ended` (how the last trip ended).

## Rebuild
`sh src/make_plugin.sh <KSP Managed folder>`. Log lines in `KSP.log` start with `[StarshipTrip]`.
