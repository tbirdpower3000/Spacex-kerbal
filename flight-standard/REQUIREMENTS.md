# What the autopilot must do

Each requirement has a number, where it comes from, how it is checked, and what is known today. `trace.py` fails if a requirement marked "test" has no test, or a test names no requirement.

- **test**: `src/Tests.cs`, `src/Systems.cs` and `src/Way.cs`. **flights**: the simulated flights in `starship-mod/src/autopilot/Sim.cs`. **reading**: someone read the code. **flown**: seen in KSP's own log.
- NASA letters are the items of [SWE-134](https://swehb.nasa.gov/display/SWEHBVC/SWE-134+-+Safety+Critical+Software+Design+Requirements), NASA's list for safety-critical software.

| Number | Requirement | From | Checked by | State |
|---|---|---|---|---|
| FS-01 | It starts in a known safe state: no engine lights before the first good reading. | NASA a | test | met |
| FS-02 | Flight phases only follow the planned order. | NASA b, e | test | met |
| FS-03 | When it gives up, it says why and shuts the engines down. | NASA c, k | test | met |
| FS-04 | Without good readings it holds the last good order for up to 0.5 s, then cuts the engines until readings return. In the last 100 m it holds and never cuts. | NASA j, l | test | met in simulation, not yet flown |
| FS-05 | It refuses readings that cannot be true, and a quarter second of them never loses the booster. Real jumps at engine start and separation are not refused. | NASA g | test | met in simulation, not yet flown |
| FS-06 | Every order is in range: throttle 0 to 1, a real direction, an engine set that exists. | NASA g | test | met |
| FS-07 | After a separation with enough fuel, the booster is caught by the tower. | owner | test, flights, flown | met in simulation, flown twice on Kerbin |
| FS-08 | The arms take a ship at up to 4 m/s and stop it without a jolt: under 14 m/s2. | owner | test | met |
| FS-09 | The fuel worked out at separation is enough to get home. | ours | test, flights | met |
| FS-10 | The maths gives the known answer where one exists: orbits, falls, the rocket equation, the damper, turning. | NASA-STD-7009 | test | met |
| FS-11 | The same start gives exactly the same flight. | ours | test | met |
| FS-12 | The automatic climb reaches orbit with 0, 20 and 100 t of cargo on both worlds. | owner | flights, flown | met in simulation, flown on Kerbin |
| FS-13 | Starship lands upright at under 5 m/s, or warns beforehand that it is too heavy. | owner | flights | met in simulation, not yet flown to touchdown |
| FS-14 | Starship flies home from orbit into the arms with drag 20 to 25 % off and lift 25 % under to 50 % over. | owner | flights, flown | met in simulation, caught once on Kerbin with 3.7 t of fuel left |
| FS-15 | Ships move only by burning fuel. | owner | flights, reading | met. The one exception is written down: past 55 km KSP stops simulating the booster, so its flight is calculated and it is placed on the tower |
| FS-16 | The pilot can take over at any moment, and nothing takes over Starship unasked. | owner | reading, flown | met |
| FS-17 | It does not separate until height, climb, fuel and staging are all right. | NASA h | reading, flown | met |
| FS-18 | Every calculation ends: each look-ahead loop has a limit on time or steps. | Power of Ten 2 | reading | met for a world that turns. On one that does not, the search for a pass over the tower would take far too long |
| FS-19 | Every flight leaves a record good enough to explain what happened. | owner | reading, flown | met |
| FS-20 | After separation neither ship touches the other: Starship burns straight ahead until it is clear, and the booster waits for 60 m of room, or 15 s at most, before it turns. | a collision in flight, 2026-12-31 | flights, flown | met in simulation on autopilot since build hud-14, flown once on Kerbin with 61 m of room. Flown by hand, Starship must light its own engines, or the booster can still touch it |
| FS-21 | With a ship in orbit as target, the climb ends within 0.3 degrees of that ship's plane. Without one it climbs due east. | ours | flights, flown | met in simulation since build hud-15. Flown once on Kerbin; the angle to the plane was not measured there |
| FS-22 | With broken engines, both ships plan their burns with the push that is left. | NASA i, j | flights with failures, kept in the `starship-failures` folder | partly met in simulation since build hud-17. Some failures still lose the ship: see the autopilot's README |
| FS-23 | Height is the measured distance to the ground below the ship. The tower's arms count only near a tower that will catch it. A ship that can't reach its place says so and lands softly where it is, on ground of any height. | a crash on the real Earth, 2026-12-31 | test, flights | met in simulation since build hud-22, not yet flown |
| FS-24 | The way home is planned with the game's own drag at every speed up to orbital, and in thin air, with 25 to 650 t of fuel aboard. | a crash on the real Earth, 2026-12-31 | test, flights | met in simulation since build hud-22, not yet flown |
| FS-25 | Fly home does not turn, warp or burn while another ship is too close. It backs away on its thrusters first, and starts by itself when it is clear. Before the braking burn it checks that the burn keeps 50 m from any other ship for ten minutes. | a collision in orbit, 2026-12-31 | test, reading | the order of events is tested since build hud-22; the thrusters and the gap can only be tested in KSP, not yet flown |
| FS-26 | On the way down the flaps keep some of their travel. The ship pumps its fuel down to where they can hold it, asks for no sudden turns, and uses its thrusters when the nose strays. Fly home warns when the cargo makes the nose too heavy. | a Tanker that tipped over at 22 km, 2026-12-31 | test | the sums are tested since build hud-22 and fitted to two falls. The simulator's ship can't tip over, so holding it is not yet proven |
| FS-30 | On its own, the Moon lander stands upright on flat ground: under 2.5 m/s down, 1 m/s aside and 4 degrees of lean, with the push up to 7 % weak, late engines, weak controls and the ground 8 m from where it was thought to be. | owner | flights | met in simulation, not yet flown |
| FS-31 | It offers a Moon landing only after flying it ahead to the ground with 10 % of the fuel to spare, and says why when it refuses. | ours | flights | met in simulation, not yet flown |
| FS-32 | In the Moon landing, a reading that cannot be true holds the last good order and stops time warp. Above the last kilometre the engines are cut after 0.5 s; below it they never are. | NASA g, j, l | flights | met in simulation for a quarter of a second, not yet flown |
| FS-33 | In the Moon landing, a height that jumps by more than 15 m and an eighth of the height is not used for up to 2 s. The height is carried on from the speed instead. | Apollo 11, Luminary 099 | flights | met in simulation, not yet flown |
| FS-34 | The Moon lander never turns faster than its reaction wheels alone can stop. | ours, a tumble in simulation | flights | met in simulation, not yet flown |
| FS-35 | A Moon landing can be stopped at any moment, and the ship then flies back to an orbit clear of the highest ground. It is refused when the fuel isn't enough. | Apollo 11, P70 and P71 | flights | met in simulation, not yet flown |
| FS-36 | The Moon lander lands and goes back to orbit with up to half the Raptors' push and 70 % of the landing engines' push missing without being told. | owner, Apollo 11 | flights | met in simulation, not yet flown |
| FS-37 | The player can move the landing spot until the last 100 m. The ship goes there only if the rest of the landing, flown ahead, ends in a landing with 10 % of the fuel to spare. Otherwise it keeps its spot and says why: too steep, out of reach, too little fuel or too late. | owner, Apollo's landing point redesignation (P64) | flights | met in simulation, not yet flown |
| FS-38 | A landing whose spot is never moved flies exactly as it did before moving was possible. | owner | the same flights with the old and the new program | met in simulation |
| FS-39 | On the way back to orbit the path chosen is checked again every 3 s while the ship falls or is low, and another is chosen if it no longer clears the ground. | ours, one abort lost in simulation | flights | met in simulation, not yet flown |
| FS-40 | After separation the flight computer looks ahead once a second with the ship's real mass, speed, flight path and push. On a normal climb it changes nothing, and it foresees the fuel left in orbit within 4 t. | owner | test | met in simulation, not yet flown |
| FS-41 | If the planned orbit would not leave the fuel to land, it takes a lower one that does. If none does, it still goes to orbit and says that a tanker has to come first. | owner, after the Space Shuttle's abort to orbit | test | met in simulation, not yet flown |
| FS-42 | If orbit is out of reach, it gets light enough by burning and dumping fuel, and lands on its engines at under 8 m/s. | owner, after the Shuttle's aborts | test | met in simulation for five failures that lost the ship before. With four or more of the six engines dead it is still lost. Not yet flown |
| FS-43 | A place or speed that doesn't fit the ship's own motion is not used: it flies on its own reckoning for up to 1.5 s. A ship that really was moved is believed after 5 readings. | NASA g, i | test | met in simulation, not yet flown |
| FS-44 | It knows the real push of its engines within 1 %, and notices a fuel leak. | NASA i | test | met in simulation, not yet flown |
| FS-45 | The ship's place, speed and pointing error at the tower are worked out in the tower's own axes, with a rotation tensor. | owner | test | met |
| FS-46 | How hard the ship is to turn comes from its whole inertia tensor, added up from every part and its fuel. | owner | test | met |
| FS-47 | Expected and actual drag are compared all the way through the air, within 2 %. | owner | test | met in simulation, not yet flown |
| FS-48 | Looking ahead runs on other processor cores and never holds the game up. The answers are used 0.5 s of flight after the question, so the flight is the same on any computer. A late or broken calculation leaves the last good plan flying. | owner | test | met in simulation, not yet flown |
| FS-49 | Starship only comes to a tower with all landing engines working, trusted readings and no leak. Otherwise it lands on the bare ground beside the towers. | after SpaceX's rule for catching the booster | test | the decision is tested. Not yet flown |
| FS-50 | Places and flight paths are also worked out in spherical coordinates (distance from the planet's centre, latitude, longitude, speed, path angle, heading). Changing there and back loses nothing, also at the poles, at the date line, in vertical flight and with the planet turning. | owner | test | met |
| FS-51 | On the way home it first aims beside the tower, 250 m to the side, and at the tower itself only once the ship falls flat below 480 m/s. | owner | test, flights | met in simulation, not yet flown |
| FS-52 | Once Fly home has chosen a pass over the tower, planning again does not skip it. | found in simulation, 2026-12-31 | test | met in simulation, not yet flown |
| FS-53 | A Starship that comes in on the tower's own side stays above the tower's top until it is past it. | found in simulation, 2026-12-31 | flights | met in simulation, not yet flown |
| FS-54 | An error inside the guidance itself is treated like a bad reading: the last good order is held for up to 0.5 s, then the engines are cut until it works again. It is logged and shown. Starship also flies on if the onboard checks fail. | NASA j, k, after NASA's Health and Safety app | test, reading | met in the tests, not yet flown |
| FS-55 | After a steep climb Super Heavy burns back pointing slightly down, so that it rises less high and comes back slower, as on Flight 16. After a flat climb it points slightly up, because pointing down could use up its fuel. | owner, 2027-01-01 | test, flights | met in simulation, not yet flown |
| FS-56 | Starship goes into a tower's arms without touching the arms or the tower, in normal and fast physics, whatever its length. It waits above the arms with its whole tail clear of them and steers the point that the swivelling engines don't shove. | a Starship V4 lost at the tower, 2026-12-31 | test | met in simulation, not yet flown |
| FS-57 | It does not hover at the arms until the tanks are dry. If they haven't taken it after 9 s, or it couldn't settle above them for 60 s, it goes out between them and lands on the ground in front of the tower. | the same crash | test | met in simulation, not yet flown |
| FS-58 | Touching something high above the ground is not a landing: the engines stay on. | the same crash | test | met in the tests, not yet flown |
| FS-59 | Landing burns run at normal time speed. | the same crash | reading | in the code, can only be tested in KSP, not yet flown |
| FS-60 | On its own, a Starship flies from a low orbit to a low orbit of the moon and back to one round the planet, by burning fuel only. With the push 7 % weak to 5 % strong or half the engines out, late and crooked thrust, and slow turning, both orbits end within 10 % of the height asked for. | owner | flights | met in simulation, not yet flown |
| FS-61 | It offers a trip only when the fuel covers it with 3 % and 20 m/s to spare, and says what is left for the way back. | ours | flights, reading | met in simulation, not yet flown |
| FS-62 | On the trip, a reading that cannot be true holds the last order and stops time warp, and after 0.5 s the engines are cut. | NASA g, j, l | flights | met in simulation for a quarter of a second, not yet flown |
| FS-63 | A trip that was interrupted, by the pilot or by loading a saved game, can be taken up again from where the ship is. | ours | flights | met in simulation while coasting, not yet flown |
| FS-64 | A burn that takes clearly more than planned is stopped. | NASA h | reading | written, not seen to be needed |
| FS-65 | On a flyby the ship swings past the moon without stopping, at least half as high as planned, and reaches a low orbit at home, with the errors of FS-60. | owner | flights | met in simulation, not yet flown |
| FS-66 | A flyby is aimed so that the moon's pull sends the ship back to the planet. The test flights say where it would end with no corrections after the burn. | ours | flights | met at the Mun in simulation; at Minmus and the real Moon it comes back, but may hit the planet |
| FS-67 | A flyby that was interrupted before the moon is taken up again as a flyby, also after loading a saved game. | ours | flights, reading | met in simulation while coasting, not yet flown |
| FS-70 | Coming back from the Moon by dips into the air, it reaches low orbit without going over the heat limit it planned with by more than a tenth in degrees, with drag 10 % under to 30 % over plan. | owner | flights | met in simulation, not yet flown |
| FS-71 | A dip that would keep the ship in the air is broken off: the engines push it out again. | ours | flights | met in simulation, not yet flown |
| FS-72 | Only a ship with tiles and flaps comes home by dips, and only when the flaps can hold it flat. Any other ship brakes on its engines. | ours | reading | written, not yet flown |
| FS-73 | In the dips KSP's own heat sums leave the backup layer under the tiles unused, and a part above 80 % of its limit makes the next dips shallower. | owner | flights, reading | met in simulation, not yet flown |
| FS-74 | In the air the ship holds its belly square to the flow with flaps and wheels, within 15 degrees while it is hot. Time runs faster than normal only while it does. | ours | flights | met in simulation, not yet flown |
| FS-75 | In space the Moon trip burns the vacuum engines only. In the air, or with a vacuum engine out, it burns every engine that works. | owner | flights, reading | met in simulation, not yet flown |
| FS-76 | A burn starts so that half its speed is gained at the planned moment, and the nose turns along with the flight path. | owner | flights | met in simulation, not yet flown |
| FS-77 | A landed Moon lander flies itself back to a low orbit, into the plane of a target ship if that is asked for. The fuel said before is right within 5 % with whole engines, and it isn't offered without 10 % more than that. | owner | flights | met in simulation, not yet flown |
| FS-80 | The flight core gives the same answers as the C# sums it is to replace, within 1 mm in 1,000 km and 1 mm/s, from any number of threads at once. | owner | flight-core | met outside the game, not used in flight |
| FS-81 | The flight core can't stop the game: every loop has a fixed limit, and the build fails if a stop is possible. | owner, Power of Ten 1 and 2 | flight-core | met |
| FS-82 | If the flight core is missing, of another version or wrong about a known question, the C# sums work instead. | NASA a, k | flight-core | met outside the game |
| FS-83 | The game never waits for GMAT. | owner | flight-core | met outside the game |
| FS-84 | A GMAT plan is used only if our own sums fly it to its goal, its burn is still ahead and the ship is still on the path it was made for. Three bad answers in a row and GMAT is left alone. | NASA g, h | flight-core | met outside the game |
| FS-85 | While listening only, the flight core and GMAT give nothing to the autopilot, and no fault of theirs gets out. | owner | flight-core | met outside the game |

The numbers FS-30 to FS-39 and FS-77 are the Moon landing's (`starship-moon/src`: `Descent.cs`, `Meter.cs`, `Ascent.cs`, `Planner.cs`, `Redirect.cs`, `LandSim.cs`). FS-40 to FS-49 are the onboard systems': `FlightComputer.cs`, `Background.cs`, `Navigator.cs`, `Health.cs`, `Frame.cs`, `Inertia.cs` and `DragWatch.cs`, tested in `src/Systems.cs`. FS-50 to FS-53 are the way home's (`Globe.cs`, `Home.cs`, `Ship.cs`), tested in `src/Way.cs`.
The numbers FS-60 to FS-67, FS-75 and FS-76 are the Moon trip's (`starship-trip/src`: `Sky.cs`, `Route.cs`, `Guide.cs`, `TripSim.cs`). FS-70 to FS-74 are the Moon return's by dips: `Dips.cs`, `Down.cs` and `Shield.cs`, flown by `moon-return/DipSim.cs`, `moon-return/HoldSim.cs`, `moon-return/heat.py` and `TripSim.cs`. FS-80 to FS-85 are checked by `flight-core/run.sh`.

## The guard

`Guard.cs` is wired in for both ships since build hud-13 and tested in the simulator. It has not been flown in KSP yet. A refused reading is written to `KSP.log` once, as "refused a bad ...".
