# Autopilot for the Moon trip

Flies a Starship from a low orbit to the Moon and into a low orbit there, and flies it home again. It fills the gap between refueling and the automatic landing.

**State:** one flyby of the Mun flown in KSP, on 2027-01-01 with build trip-5, and it came home ([how it went](#the-first-flight-in-ksp)). Everything else, such as stopping at the Mun or going to the real Moon, is simulated only. Compiled against KSP 1.12.4 without errors or warnings. Build trip-7 should fix what that flight showed: time warp that stuttered between the dips, no word that the ship was too heavy for Fly home, and "Carry on" taking the ship from the main autopilot while it was landing. It is simulated only. Build trip-3 adds the way home by [dips through the air](../moon-return/README.md), and trip-5 the [flyby](#fly-past-without-stopping).

## Install (KSP closed)
Copy `out/plugin/StarshipTrip.dll` to `GameData/StarshipTrip/Plugins/`. Undo: delete `GameData/StarshipTrip`. Build trip-7 goes with autopilot build hud-32 and docking build refuel-21 or later. It needs no other mod, and works with the Moon lander, the crewed, refuelable and tanker ships, V3 and V4.

## Fly it
![The panel in five states](pictures/panel.png)

The picture is drawn outside the game by the panel's own code (`Board.cs`), with the numbers of simulated trips. The line shows how far the ship is. In the bar, grey is the fuel to get there and teal the fuel to come back. Drag the panel anywhere, and press the dash to fold it.

1. Be in a low orbit with the booster gone and nothing docked. The "Moon trip" panel appears.
2. Press "Plan the trip". After a few seconds it says when the burn is, what fuel the trip takes, and whether enough is left to come back. For another moon, such as Minmus, set it as your target first.
3. Press "Go". It waits, burns, corrects its course and brakes into a 20 km orbit (100 km at the real Moon). Then use the automatic landing.
4. In a low orbit of the Moon the panel offers the way home. A Starship with tiles and flaps brakes in the air, dip by dip, and ends in an orbit about 80 km up at Kerbin or 200 km at the real Earth. Then the panel offers Fly home, or says how much fuel to burn first when the ship is too heavy to land. The Moon lander has no tiles, so it brakes on its engines into a 101 km or 203 km orbit.
5. "Brake in the air at home" switches the dips off. Then every ship brakes on its engines, which takes more fuel but less time.
6. Long waits run in fast time when the flight display's "Auto time warp" is on, up to 45 s before the engines start. The ship turns to the burn first. Stop the warp to look around, and "Skip to the burn" takes you on.
7. Any flight key, or "Stop", gives you the ship. "Carry on" takes the trip up again, also after loading a saved game.

On the real Earth the cheapest start can be days away: 4.6 days on average in our simulator, 13 at most. In a low orbit KSP limits how fast time can go, so that wait takes a while.

## Fly past, without stopping
![The panel on a flyby, in five states](pictures/panel-flyby.png)

Switch on "Fly past, don't stop" before you press "Go". The ship swings round the back of the Mun 100 km up (2,000 km at the real Moon), and the Mun's pull sends it home. There is no burn at the Mun. A good first trip: if the engines never light again at the Mun, the ship still comes back to Kerbin.

- The height is our own pick: high enough that a small mistake doesn't hit the ground. The autopilot picks the flying time so that this height also leads home.
- On the way it corrects its course, with both the height over the Mun and the height at home in mind.
- At home it brakes as after any trip: in the air with tiles and flaps, on the engines without.
- The switch is for a trip that hasn't begun. It can't be changed on the way. "Carry on" stays a flyby, also after loading a saved game: the ship's id is kept in `GameData/StarshipTrip/PluginData/flyby.cfg`.
- At Minmus and the real Moon the ship would also come back without corrections, but it could hit the planet. So we call it a free return only at the Mun.

## Home by dips
At the real Earth the dips save about 2,000 m/s of engine braking, at Kerbin about 600. What to expect:

- At the real Earth it takes about 20 dips over two and a half days, and nearly three hours of that are in the air. At Kerbin it is 4 dips in about 5 hours, 27 minutes of them in the air.
- The ship turns its belly to the air before each dip and holds it there with flaps, wheels and thrusters. It pumps fuel forward or back first when it is out of balance, and brakes on its engines when it can't be balanced.
- In the air KSP allows 4 times normal speed at most. The autopilot uses it only while the belly is square to the air.
- The panel shows the dip, the heat, how hot the hottest part is, and how much the air really brakes. A part above 80 % of its limit makes the next dips shallower.
- "Stop" or a flight key in the air leaves the ship on its path through the air. Press "Carry on" to have it caught again. It isn't offered while the main autopilot lands the ship, or once the trip has ended in orbit at home: falling after that is a landing.
- Fly home takes only so much fuel. Before a flyby the panel says if the ship will come home with more. It reads the limit from the main autopilot, so for a trip home from a moon it can only tell on arrival.

## How it works
- `Sky.cs`: where a coasting ship goes. Like KSP it lets one world pull at a time, except [with Principia](#with-principia-every-world-pulls-at-once). `Route.cs`: finds the burn (Lambert's problem on the way out) and aims it exactly. `Guide.cs`: steers. `Trip.cs` and `Pilot.cs` connect them to KSP, `Board.cs` and `Words.cs` are the panel, and `Desk.cs` puts it on the screen. `Down.cs` runs the dips with the autopilot's own `Dips.cs`, and `Shield.cs` reads KSP's air and heat and holds the belly to the air.
- It aims like real Moon missions do: at a point beside the Moon, in the plane across the path (the "B-plane"), with up to three checks on each leg and a small burn when the lowest point has moved too far.
- During a burn it works out the speed still to be gained, points there and burns until nothing is left. Every two seconds it works out the path again from where it is, so a weak engine corrects itself.
- In space it burns the vacuum Raptors only, starts when half the speed will be gained at the planned moment, and turns its nose along during the burn: see "Cheaper burns".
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

Flybys, whole trips again with the same errors. The last two columns brake on the engines at home, as the Moon lander does:

| | Mun, 1,000 | Minmus, 500 | Real Moon, 250 | Mun, engines, 300 | Real Moon, engines, 200 |
|---|---|---|---|---|---|
| Past it and home | 1,000 | 500 | 250 | 300 | 200 |
| **Accuracy and precision:** lowest point over the moon (wanted 100, 100, 2,000, 100, 2,000 km) | 100.0 ± 0.8 km | 179 ± 302 km | 2,016 ± 56 km | 100.1 ± 0.9 km | 2,016 ± 54 km |
| Orbit at home, lowest point (wanted 80, 80, 200, 101.3, 203 km) | 80.0 ± 0.2 km | 80.0 ± 0.2 km | 201.2 ± 5.3 km | 101.8 ± 0.5 km | 208.4 ± 2.6 km |
| Orbit at home, highest point | 94 ± 6 km | 94 ± 6 km | 258 ± 15 km | 101.8 ± 0.5 km | 208.7 ± 2.6 km |
| All burns, planned | 1,131 ± 17 m/s | 1,278 ± 73 m/s | 4,382 ± 123 m/s | 1,687 ± 17 m/s | 6,349 ± 127 m/s |
| Burnt above the plan | -2.2 ± 0.7 % | -2.9 ± 1.4 % | 0.8 ± 0.8 % | 1.3 ± 0.4 % | 1.5 ± 0.6 % |
| Days, after the wait for the burn | 0.65 | 4.2 | 10.4 | 0.44 | 6.5 |
| **Error growth:** 1 m/s too much in the burn out moves the lowest point at home by | 229 ± 7 km | 2,518 ± 373 km | 7,296 ± 1,082 km | 236 ± 8 km | 7,342 ± 1,079 km |
| With no correction after the burn: lowest point over the moon | 100 ± 1 km (98 at least) | 206 ± 331 km (8 at least) | 2,026 ± 51 km | 100 ± 1 km | 2,030 ± 59 km |
| The same, lowest point at home | 80 ± 7 km (34 to 92) | 147 ± 129 km (-36 to 1,139) | 114 ± 348 km (-1,437 to 618) | 100 ± 8 km (59 to 112) | 131 ± 424 km (-2,445 to 671) |

- Earlier rounds lost four ships, at Minmus and the real Moon: the burn or a correction held the point beside the moon too strictly. Now it gives way when that is cheaper, and those flights come home. That is why Minmus is sometimes passed much higher than 100 km. It is never passed below 92 km.
- In a few flights the orbit at home is tilted more than usual: up to 30 degrees from the Mun, where 5.5 is normal, and up to 63 from the real Moon, where 29.5 is.
- The step-by-step calculation agrees within 60 m at the Mun and the real Moon with dips, 700 m at the real Moon with engines, and 2.1 km at Minmus (12 plans each).
- Trips that stop at the moon fly exactly as before: 96 of them came out the same to the last digit as with build trip-4.

Not simulated: KSP's own engine and steering behavior, time warp's small errors, fuel sloshing. The real Moon's figures are written from memory of Real Solar System's and only used in these tests. In the game they are read from KSP. Real flights need more than one world's pull at a time, so don't use plain KSP's sums for the real sky.

Run them: `sh flight-standard/run.sh`, or see the top of `src/TripSim.cs`. Requirements: FS-60 to FS-67, and FS-70 to FS-74 for the dips.

## Cheaper burns
The owner asked for studies on the most efficient burns, and for the right engines on each. What they say, and what we did with it:

| Question | Studies | Here |
|---|---|---|
| When to start | Before the node, with the middle of the burn on it: [Singleton, MIT 1971](https://ntrs.nasa.gov/api/citations/19710026702/downloads/19710026702.pdf) centers each burn on the low point | When half the speed will be gained at the node. That is a bit earlier than half the time, because a ship gets lighter and pushes harder |
| Where to point | A fixed direction is the worst of three ways, along the flight path nearly the best: [Confraria, Lisbon 2020](https://fenix.tecnico.ulisboa.pt/downloadFile/1689244997261336/79157_resumo.pdf) | The nose turns along with the path and still ends on the planned one |
| One burn or several | Several passes waste less: Confraria 2020 and [Johnson and Rom, NASA](https://ntrs.nasa.gov/api/citations/20190002217/downloads/20190002217.pdf), mostly for weak engines | One burn. Two would save about 2.5 t of 1,600 on the real Earth and cost 3.6 hours |
| Which engines | Vacuum Raptors get more speed from each tonne (our figures: 380 s against 350 s) but push half as hard | Vacuum only in space. All of them in the air, or when a vacuum engine is out, because only the sea-level ones swivel |

Our test flights with all three changes against the same flights before them, engines all healthy, mean and one standard deviation:

| The trip out | Mun, 171 | Minmus, 171 | Real Moon, 171 |
|---|---|---|---|
| Fuel left on arrival, before | 234.7 ± 23.6 t | 238.0 ± 24.3 t | 390.5 ± 39.0 t |
| Fuel left on arrival, now | 239.4 ± 23.9 t | 242.4 ± 24.6 t | 413.4 ± 40.9 t |
| Saved on each flight | 4.6 ± 0.3 t | 4.4 ± 0.5 t | 22.9 ± 1.9 t |
| Burnt above the plan, before | 2.6 ± 2.6 m/s | 3.3 ± 2.4 m/s | 20.1 ± 4.1 m/s |
| Burnt above the plan, now | 2.1 ± 3.9 m/s | 4.2 ± 5.3 m/s | 15.6 ± 3.2 m/s |

- On the real Earth about 15 t come from the engines with the new start, 8 t from turning the nose.
- All 720 flights went there and back: 200 to each moon, and 40 each of the Mun by dips, the real Moon by dips and the real Moon flyby.
- A burn on the vacuum engines takes about twice as long: 7.4 minutes instead of 3.8 on the real Earth with full tanks.
- The tables above were flown before these changes, on every engine.
- `burns/burns.py` works out what a burn costs by when it starts, how it points and how often it is split, apart from the autopilot's code. It finds the cheapest nose turning .71 times as fast as the path. The autopilot's .7 (`Behind` in `Guide.cs`) is a different measure, picked from test flights: .6 and .75 do as well, .5 and 1 worse.
- Only simulated, not flown: the flight below was with the build before.

## The first flight in KSP
Starship V3 Refuelable from a 100 km orbit round Kerbin with 428 t of fuel, past the Mun and home by dips, on 2027-01-01 with build trip-5. The prediction was saved before the flight and not changed.

| | Predicted | Flown |
|---|---|---|
| Fuel left in Kerbin orbit | 254.0 ± 0.9 t | 253.9 t |
| Lowest point over the Mun | 100.0 ± 0.8 km | 99.0 km |
| Orbit at home | 80.1 ± 0.4 by 94.5 ± 5.2 km | 80 by 96 km |
| Burns planned | 1,154 ± 6 m/s | 1,153 m/s |
| Burnt above the plan | -1.8 ± 0.6 % | -2.2 % |
| Corrections | 1 or 2 | 1 |
| Dips, minutes in the air | 3.8 ± 0.9, 27 ± 6 | 5, 34 |
| Most heat on the belly, worked out from speed and air pressure | 6.0 ± 0.4 W/cm² | 6.1 W/cm² |
| Most the crew would feel from the air | 0.44 ± 0.08 g | 0.34 g |
| Time after the wait | 0.65 ± 0.02 days | 0.68 days |

- **Accuracy:** every figure within 1.4 standard deviations. **Precision:** one flight can't tell; the ± is the simulator's. **Error growth:** 1 m/s too much in the burn out moves the lowest point at home by 242 km, simulated and not measured here.
- KSP's air braked the ship 7 to 9 % less than our drag figures in the first four dips. That fits the extra dip.
- The pilot took over once on the way out and pressed "Carry on", and it stayed a flyby.
- What went wrong: the trip ended with "Fly home can take it from here", but on Kerbin Fly home lands a ship with 225 t of fuel at most, and refused. The pilot burnt fuel by hand, which brought the ship down early. The main autopilot then landed it on its engines, 124 km from Starbase, at 2.3 m/s with 22 t left. That landing had no prediction and is not in the table.
- Since build trip-7 the panel says before a flyby and on arrival when the ship is too heavy for Fly home. That part is not flown yet.

## Rust and GMAT listen along
From build trip-4, each finished plan also goes to the [flight core](../flight-core/README.md): the same sums in Rust, and NASA's GMAT if it is installed. They only write how far they are from our plan to `KSP.log`, on lines that start with `[FlightCore]`. Nothing comes back to the autopilot, and the flight is the same without them. This is there to prove them in the game first.

- The Rust sums need `GameData/StarshipCore`. Without it the log says so, and the trip flies as before.
- Settings go in `GameData/StarshipTrip/PluginData/listen.cfg`, which you make yourself: `gmat = <path of GMAT's console program>`, and `listen = false` to switch both off.
- In 45 simulated trips out and home (Mun, Minmus, real Moon) the flights came out exactly the same with and without the Rust sums. Those were within 0.00002 mm/s of the planned burns. With the real GMAT, 30 more trips: all 60 plans within 0.0000013 m/s. First run in KSP on 2027-01-01, one plan for a flyby of the Mun: both within 0.00000001 m/s of the planned 856.01 m/s, and GMAT took 1.5 s. That checks the plan, not how well it was flown.

## With Principia: every world pulls at once
For a separate copy of the game with the mod [Principia](https://github.com/mockingbirdnest/Principia) in it. Plain KSP stays enough: there none of this runs, and trips come out as before, digit for digit.

- The autopilot looks whether Principia is loaded. `gravity = one` or `gravity = all` in `listen.cfg` (see above) overrules that. `KSP.log` says which one it uses, on a line with "gravity:".
- Principia tells other mods nothing about the time to come. So the autopilot reads where the planet, its moons and the star are now, and moves them and the ship on step by step (`Heavens.cs`). The real Earth is flattened too. Left out: the other planets, and the finer bumps in the gravity of Earth and Moon.
- The guidance stays the same: the same aims, burns and checks. Only the sums under it change. Lambert's problem knows one world, so in a burn it finds the speed still to gain by trying instead.
- Planning takes up to a minute, on another core, so the game doesn't stop. The Rust sums and GMAT don't listen along here, because they work with one world at a time.
- Tested in a sky that knows more than the guidance (`Truth.cs`): finer steps, more bumps, and for the real Moon and Sun NASA's DE440 places (`physics-study/worlds.py` writes the table, `TRIP_TABLE=<moon.txt>` reads it). Put `All` behind a name, such as `MoonDipsAll`.

20 random trips each, with the same troubles as above (seed 21). "Real" here is that fuller sky, still outside KSP:

| | Mun | Minmus | Real Moon |
|---|---|---|---|
| There and back, home on the engines | 20 of 20 | 20 of 20 | 20 of 20 |
| There and back, home by dips | 20 of 20 | 20 of 20 | 20 of 20 |
| Flyby, home by dips | 20 of 20 | **17 of 20**: two found no way and never left, one stopped in the burn | 20 of 20 |
| Low point at home, on the engines (aim 101.5 and 203 km) | 101.6 ± 0.7 km | 102.1 ± 0.7 km | 208.6 ± 1.3 km |
| Burnt above the plan, way home on the engines | 0.36 ± 0.14 % | 0.55 ± 0.27 % | 0.24 ± 0.03 % |

- **Accuracy** is how far the mean is from the aim: 5.6 km high at the real Earth, where its flattening moves the low point while the ship brakes. **Precision** is the ±, over 20 trips. **Error growth:** as in plain KSP, a small error in the burn grows on the way, so the checks on the way stay needed.
- Flybys that brake on the engines at home: 20 of 20 at the Mun. Don't fly past Minmus in this gravity. Trips that stop there work.

- **First test in the game: a parked ship.** A ship that coasts is compared with these sums every 30 minutes of game time, in `KSP.log` on lines with "parked". **It fits** (KSP with Principia, 2027-01-02): 12.6 km off after 22 hours, where one world's pull alone was 1,133 km off, and 23.7 km after 46 hours. No trip has been flown there yet.

## For other plugins
`StarshipTrip.Trip` has static `Offer()`, `Begin()`, `Stop()`, `On`, `Title`, `Detail` and `Ended` (how the last trip ended).

## Rebuild
`sh src/make_plugin.sh <KSP Managed folder>`. It compiles the docking's and the autopilot's own sums in, so do it again when `Dock.cs`, `Meet.cs`, `Dips.cs`, `Tanks.cs` or `flight-core/cs` change. `sh src/sim.sh <file.exe>` builds the test flights. Log lines in `KSP.log` start with `[StarshipTrip]`.
