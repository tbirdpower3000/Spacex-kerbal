# Our autopilot next to real spacecraft

The owner asked that the autopilot "should mirror all systems on a real space vehicle". This page compares them. SpaceX has not published Starship's guidance, so the real side comes from NASA's papers on the Space Shuttle, Orion and Cygnus, SpaceX's guide for Falcon customers, and news reports.

**State of ours:** everything marked "new" is tested outside KSP only. Nobody has flown it in the game yet.

| Real vehicles | Ours | State |
|---|---|---|
| **Navigation.** The Shuttle and Orion blend three motion sensors with GPS, star trackers, radio beacons and height from air pressure [1, 2] | KSP gives one perfect reading, so there is nothing to blend | not possible in KSP |
| **Throwing out bad measurements.** Orion compares each one with where its own motion says it should be [2] | `Navigator.cs` does the same with KSP's reading, and flies on its own reckoning for up to 1.5 s | new |
| **Three computers that vote.** Falcon has three strings of electronics [4]. Orion had two flight control modules that check themselves [3] | `Guard.cs` refuses impossible readings and orders. One computer: a second copy of the same sums would only agree with the first | partly |
| **Changing the plan by what the ship can still do.** The Shuttle's choices, best first: a lower orbit, landing across the ocean, once around, back to the launch site [5] | `FlightComputer.cs` flies the rest of the climb ahead about once a second with the real mass, speed, path, push and fuel. Its choices: the planned orbit, a lower one, orbit without landing fuel, or coming down on its engines | new |
| **Dumping fuel** to get light enough to land. The Shuttle did it through its engines [5] | the same, 4 t a second (our estimate), only when orbit is out of reach | new |
| **Watching each engine** and going on without a bad one. Falcon 9 does [4] | both ships count which engines still push. `Health.cs` also weighs Starship's real push and looks for leaks | counting: since build 17. Weighing: new |
| **Steering on drag.** The Shuttle controlled how far it glided by the drag it measured [1] | the way home learns the real drag and corrects its aim. `DragWatch.cs` compares it with the expected drag, for the panel and the recordings | learning: flown. Comparison: new |
| **Attitude as a whole rotation,** not separate angles, which every spacecraft uses | `Frame.cs`: the tower's axes as a rotation tensor. Place, speed and pointing error at the tower are worked out in them | new |
| **Coming home in stages:** first a wide corridor, then the landing area, then the runway. The Shuttle had an entry phase, an energy management phase and a landing phase [1] | `Home.cs`: braking and the high fall aim 250 m beside the tower. The tower itself is the aim only once the ship falls flat below 480 m/s | new |
| **Coordinates that suit the job** | `Globe.cs`: spherical coordinates for the place and the flight path, on the panel and in the recordings. The step by step sums stay in x, y, z, and the tower has its own frame | new |
| **Mass properties** that follow the fuel | `Inertia.cs`: the ship's whole inertia tensor, added up from every part, used for turning | new |
| **Planning while flying** | `Background.cs`: several plans at once on other processor cores | new |
| **Stopping a launch when engines don't start.** Starship's Flight 13 did it by itself [6] | nothing: the pilot stops it | not built |
| **Going to the catch only if everything is well.** Without healthy systems and a go from the flight director, Super Heavy defaults to a soft landing in the sea [7] | Starship goes to the bare ground beside the towers when no tower is free, a landing engine is out, its readings are bad, it leaks, or the fuel won't reach. Super Heavy has no other place to go | Starship: new, partly older. Super Heavy: not built |
| **Blowing up a rocket that goes off course** [4] | nothing | left out on purpose: this is a game |

What it does in our simulator:

- A normal climb ends exactly as before, to the last bit. 112 more climbs, with up to 300 t of cargo and as little as 30 % of the fuel, gave no false alarm that cost an orbit.
- Five failures on the real Earth that lost the ship now end in a landing at 2.6 to 3.4 m/s: a third of the fuel, and four sets of dead engines. With only one engine left, or 300 t of cargo and no way to orbit, it is still lost.
- The fuel left in orbit is known 5 s after separation, within 2 t.

- Fly home on the real Earth waits 12 hours in orbit on average instead of 23, over 12 starting positions. Nearly all of that comes from a fault we found: planning again just before the burn skipped the pass it had waited for. Accepting passes further to the side saves less than an hour, and aiming beside the tower saves none. That part is for safety: a ship that fails high up comes down beside the tower, not on it.

The choice of limits, such as 1.5 s without readings or three looks that agree, is ours. We found no published figures for them.

## Sources

1. [Space Shuttle entry handbook](https://ibiblio.org/apollo/Shuttle/JSC-11542,%20Rev.D%20-%20Flight%20Procedures%20Handbook%20-%20Entry.pdf), NASA JSC-11542
2. [Orion's navigation filter](https://ntrs.nasa.gov/api/citations/20230000548/downloads/Orion_EKF_AAS_2023.pdf), NASA, AAS 23-053
3. [Orion's first flight, EFT-1](https://ntrs.nasa.gov/api/citations/20130008930/downloads/20130008930.pdf), NASA. How another ship checks its sensors: [Cygnus](https://sites.utexas.edu/near/files/2022/05/Fault_Management_20110307.pdf)
4. [Falcon User's Guide, 2025](https://www.spacex.com/assets/media/falcon-users-guide-2025-05-09.pdf), SpaceX
5. [Space Shuttle abort modes](https://en.wikipedia.org/wiki/Space_Shuttle_abort_modes), Wikipedia
6. [Flight 13 coverage](https://spaceflightnow.com/2026/07/16/live-coverage-spacex-to-deploy-first-starlink-v3-satellites-on-suborbital-starship-super-heavy-flight/), Spaceflight Now
7. [Flight 5 coverage](https://spaceflightnow.com/2024/10/13/live-coverage-spacex-to-launch-5th-flight-test-of-starship-from-starbase-in-southern-texas/), Spaceflight Now
