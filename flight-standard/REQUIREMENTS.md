# What the autopilot must do

Each requirement has a number, where it comes from, how it is checked, and what is known today. `trace.py` fails if a requirement marked "test" has no test, or a test names no requirement.

- **test**: `src/Tests.cs`. **flights**: the simulated flights in `starship-mod/src/autopilot/Sim.cs`. **reading**: someone read the code. **flown**: seen in KSP's own log.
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
| FS-60 | On its own, a Starship flies from a low orbit to a low orbit of the moon and back to one round the planet, by burning fuel only. With the push 7 % weak to 5 % strong or half the engines out, late and crooked thrust, and slow turning, both orbits end within 10 % of the height asked for. | owner | flights | met in simulation, not yet flown |
| FS-61 | It offers a trip only when the fuel covers it with 3 % and 20 m/s to spare, and says what is left for the way back. | ours | flights, reading | met in simulation, not yet flown |
| FS-62 | On the trip, a reading that cannot be true holds the last order and stops time warp, and after 0.5 s the engines are cut. | NASA g, j, l | flights | met in simulation for a quarter of a second, not yet flown |
| FS-63 | A trip that was interrupted, by the pilot or by loading a saved game, can be taken up again from where the ship is. | ours | flights | met in simulation while coasting, not yet flown |
| FS-64 | A burn that takes clearly more than planned is stopped. | NASA h | reading | written, not seen to be needed |

The numbers from FS-60 on are the Moon trip's (`starship-trip/src`: `Sky.cs`, `Route.cs`, `Guide.cs`, `TripSim.cs`).
The numbers from FS-30 on are the Moon landing's (`starship-moon/src`: `Descent.cs`, `Planner.cs`, `LandSim.cs`).

## The guard

`Guard.cs` is wired in for both ships since build hud-13 and tested in the simulator. It has not been flown in KSP yet. A refused reading is written to `KSP.log` once, as "refused a bad ...".
