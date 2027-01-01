# Our autopilots against NASA's

The same simulated ship, flown from the same start by our guidance and by guidance NASA published: Apollo's Moon landing and the Space Shuttle's climb to orbit. State on 2027-01-01. **All of it is simulated. None of it was flown in KSP**, and NASA never flew its guidance on a Starship.

`Apollo.cs` and `Shuttle.cs` are written by us from the published papers. No NASA code is copied, and neither file is in the game.

## What came out

Averages, with the range that holds 95 % of the flights. The accuracy is the distance from the goal, the precision is the width of that range.

**Moon landing, Starship Moon lander of 627 t, from a round orbit 111 km up. 1,000 flights each, all landed.**

| | Ours | Apollo's method, set up for Starship | Apollo's with Apollo 11's numbers |
|---|---|---|---|
| Lowest point before braking | 5.7 km | 5.7 km | 15.2 km |
| Fuel burned, t | 253.3 (250.4 to 256.3) | 269.9 (267.4 to 272.5) | 278.9 (276.3 to 281.5) |
| From the spot, m | 1.7 (0.1 to 2.9) | 11.8 (10.6 to 12.8) | 11.8 (11.0 to 12.9) |
| Touchdown, m/s | 1.03 (0.91 to 1.16) | 0.90 (0.90 to 0.93) | 0.90 (0.90 to 0.92) |

Flight by flight, ours burns 16.6 t less than Apollo's set up for Starship, with a spread of 0.8 t. Ours drops late and fast and gives a crew about one minute to look at the ground. Apollo's glides in for about three. Apollo's ends 12 m short because its last program (P66) only holds the ship steady: the astronauts picked the spot.

**The same in Apollo's own lander, the Eagle, 15.1 t. 1,000 flights each, all landed:** 7.28 t of fuel for ours, 7.37 t for Apollo's. Ours runs the engine between 65 and 93 % there, which the real one was not allowed to do.

**Climb to orbit, Starship V3 with 100 t of cargo on the real Earth, aiming for 203 km. 300 launches each, all in orbit.** Our autopilot flies the booster both times; the Shuttle's guidance flies the ship.

| | Ours | The Shuttle's |
|---|---|---|
| Fuel left, t | 92.9 (81.7 to 101.9) | 92.8 (81.5 to 101.9) |
| Furthest the orbit is from 203 km, km | 3.9 (2.7 to 5.7) | 0.13 (0.02 to 0.32) |

Flight by flight the fuel differs by 0.10 t, with a spread of 0.07 t. Worth borrowing: the Shuttle's way of planning the whole rest of the burn, where a few kilometers of height matter, as before a docking.

## What one error does to a Starship landing

One thing wrong at a time, at both ends of its range. Change in fuel, t.

| Error | Ours | Apollo's, set up for Starship |
|---|---|---|
| Push 7 % low, 5 % high | +0.7, +0.7 | +0.2, 0.0 |
| Weight 1 % low, high | -2.5, +2.5 | -2.7, +2.7 |
| Speed in orbit 2 m/s low, high | -0.2, +0.2 | -0.2, +0.2 |
| Ground 8 m lower, higher than believed | 0.0, +1.5 | 0.0, 0.0 |
| Engines slow by 0.1 s, 0.8 s | +0.1, 0.0 | 0.0, +0.2 |

None of these moves the landing by more than 3 m for ours. Being wrong about the ship's own place is not in the tests: it moves either landing by the same distance.

## The fault this found

Our landing came in too high when the lowest point of its orbit was far above the spot, as over highlands before a deep basin. It then turned upright while falling fast. 150 flights for each height, `Descent.cs` of pull request 29 and the fixed version that follows it:

| Lowest point above the spot | Landed before the fix | After |
|---|---|---|
| 3 and 5.7 km | 300 of 300 | 300 of 300 |
| 8 km | 150 | 150 |
| 10 km | 96 | 150 |
| 12 km | 66 | 150 |
| 14 km | 116 | 150 |
| 16 km | 150, with 57 burning over 8 t extra | 150 |

To fly one height: `mono duel.exe 150 <folder> starship-ours 10000`.

## Is our copy of NASA's right?

- **Apollo's**, in the Eagle with Apollo 11's loaded numbers: throttles down 6:11 after lighting (planned 6:24), starts the approach 2,350 m up (planned about 2,330), and spends about 2,020 m/s from there to the ground (planned 2,061). So it is about 2 % cheap. Our guesses: how the crew works the last switch, when the engine lights, and how the push is measured.
- **The Shuttle's**: `shoot.py` looks for the best steering by trial, without the Shuttle's sums. It leaves 92.2 t of fuel in the flight without errors; the Shuttle's leaves 92.0 and ours 92.1. The Shuttle's steering is held for the last 8 s, our choice.

Our landing already uses Apollo's braking curve, and our last burn to orbit a law of the same kind, with our own steps around them.

## Run it

`sh run.sh <work folder>` flies everything, about 7 minutes. The figures above come from `Descent.cs` of pull request 29 and `Climb.cs` of pull request 30. `results.json` has them all.

`page/` is the side-by-side replay. `make_data.py <work folder> page` writes its flights. Its ship pictures come from our own models: after `sh build.sh`, `export.py <repository> <folder>`, then `node sprites.js <folder>` with Playwright. Open it from a web server.

## Sources

- A. R. Klumpp, [Apollo Lunar Descent Guidance](https://www.nasa.gov/wp-content/uploads/static/history/alsj/ApolloDescentGuidnce.pdf), R-695, 1971: the law
- [Luminary 099 pad loads](https://ibiblio.org/apollo/Documents/Luminary99PadLoads.pdf): Apollo 11's targets, times and limits
- [Apollo 11 press kit](https://www.nasa.gov/wp-content/uploads/static/history/alsj/a11/A11_PressKit.pdf) and [mission report](https://www.nasa.gov/wp-content/uploads/static/apollo50th/pdf/A11_MissionReport.pdf): what was planned
- Brand, Brown, Higgins, [Unified Powered Flight Guidance](https://ntrs.nasa.gov/citations/19740004402), NASA CR-134149, 1973, and Mahajan, Condon, [Powered Explicit Guidance](https://ntrs.nasa.gov/citations/20250011251), AAS 25-844, 2025. Parts of the 1973 scan can't be read; there we used the method as it is commonly written, and checked the result as above
