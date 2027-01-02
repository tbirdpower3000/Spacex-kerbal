# Our autopilots against NASA's

The same simulated ship, flown from the same start by our guidance and by guidance NASA published: Apollo's Moon landing and the Space Shuttle's climb to orbit. State on 2027-01-02, autopilot build hud-33. **All of it is simulated. None of it was flown in KSP**, and NASA never flew its guidance on a Starship.

`Apollo.cs` and `Shuttle.cs` are written by us from the published papers. No NASA code is copied, and neither file is in the game.

## What came out

Averages, with the range that holds 95 % of the flights. The accuracy is the distance from the goal, the precision is the width of that range.

**Moon landing, Starship Moon lander of 627 t, from a round orbit 111 km up. 1,000 flights each, all landed.**

| | Ours | Apollo's method, set up for Starship | Apollo's with Apollo 11's numbers |
|---|---|---|---|
| Lowest point before braking | 5.7 km | 5.7 km | 15.2 km |
| Fuel burned, t | 253.3 (250.7 to 256.1) | 269.9 (267.4 to 272.5) | 278.9 (276.3 to 281.5) |
| From the spot, m | 2.0 (0.2 to 2.9) | 11.8 (10.7 to 12.8) | 11.8 (11.0 to 12.9) |
| Touchdown, m/s | 1.01 (0.98 to 1.06) | 0.90 (0.90 to 0.92) | 0.90 (0.90 to 0.92) |

Flight by flight, ours burns 16.6 t less than Apollo's set up for Starship, with a spread of 0.6 t. Ours drops late and fast and gives a crew about one minute to look at the ground. Apollo's glides in for about three. Apollo's ends 12 m short because its last program (P66) only holds the ship steady: the astronauts picked the spot.

**The same in Apollo's own lander, the Eagle, 15.1 t. 1,000 flights each, all landed:** 7.28 t of fuel for ours, 7.37 t for Apollo's. Ours runs the engine between 65 and 93 % there, which the real one was not allowed to do.

**Climb to orbit, Starship V3 with 100 t of cargo on the real Earth, for a round orbit at 203 km. 300 launches each, all in orbit.** Since autopilot build hud-27 ours holds the ship under 4 g, stops its engines at 160 km and rises to 203 km without them, where a short burn makes the orbit round. Our autopilot flies the booster all three times.

| | Ours | The Shuttle's, same path | The Shuttle's, straight to 203 km |
|---|---|---|---|
| Fuel left, t | 100.0 (91.1 to 107.4) | 100.1 (91.0 to 107.6) | 92.3 (80.5 to 101.6) |
| Furthest the orbit is from 203 km, km | 0.94 (0.76 to 1.12) | 0.76 (0.57 to 0.93) | 0.13 (0.03 to 0.33) |
| Hardest push on the crew, g | 4.00 (3.97 to 4.04) | 4.00 (3.97 to 4.04) | 5.52 (5.32 to 5.74) |
| Time to the round orbit, minutes | 51.6 | 52.1 | 7.9 |

- On the same path, flight by flight, the Shuttle's leaves 0.12 t more, with a spread of 0.13 t. That is a tie.
- The lower path leaves 7.6 t more than going straight up, with a spread of 1.8 t. The path saves that, not the guidance.
- Before, going straight up, our orbit was 3.9 km off. Now it is 0.94 km. What is left is the short burn: it stops up to 0.3 m/s early, which is worth 1 km of height on the other side of the Earth. Our short burn finishes both flights on this path, so the Shuttle's has that error too.

## What one error does to a Starship landing

One thing wrong at a time, at both ends of its range. Change in fuel, t.

| Error | Ours | Apollo's, set up for Starship |
|---|---|---|
| Push 7 % low, 5 % high | 0.0, 0.0 | +0.2, 0.0 |
| Weight 1 % low, high | -2.5, +2.5 | -2.7, +2.7 |
| Speed in orbit 2 m/s low, high | -0.2, +0.2 | -0.2, +0.2 |
| Ground 8 m lower, higher than believed | 0.0, +1.5 | 0.0, 0.0 |
| Engines slow by 0.1 s, 0.8 s | +0.1, -0.4 | 0.0, +0.2 |

None of these moves the landing by more than 3 m for ours. Being wrong about the ship's own place is not in the tests: it moves either landing by the same distance.

## What one error does to a climb

Change in fuel left, t, from a flight without errors.

| Error | Ours | The Shuttle's, same path | The Shuttle's, straight up |
|---|---|---|---|
| Booster's push 3 % low, high | -4.3, +3.2 | -4.5, +3.4 | -8.6, +5.5 |
| Ship's push 3 % low, high | -1.9, +1.7 | -1.9, +1.7 | -1.9, +1.6 |
| Ship's engines 1 % less, more efficient | -5.8, +5.8 | -5.8, +5.8 | -5.8, +5.8 |
| Ship's weight 1 % low, high | +1.8, -1.9 | +1.7, -1.9 | +1.8, -1.9 |
| Engines slow by 0.1 s, 0.8 s | +0.2, -0.6 | +0.2, -0.5 | 0.0, -0.1 |
| Air drag 30 % low, high | 0.0, 0.0 | 0.0, 0.0 | +0.1, -0.1 |
| Air 15 degrees colder, warmer | +0.7, +2.3 | +0.7, +2.3 | +0.3, +2.8 |

None of these moves the orbit's lowest or highest point by more than 0.5 km.

## The fault this found

Our landing came in too high when the lowest point of its orbit was far above the spot, as over highlands before a deep basin. It then turned upright while falling fast. 150 flights for each height, `Descent.cs` of pull request 29 and the fixed version, which pull request 39 brought:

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
- **The Shuttle's**: `shoot.py` looks for the best steering by trial, without the Shuttle's sums. On the lower path it leaves 99.7 t of fuel in the flight without errors; the Shuttle's leaves 99.6 and ours 99.5. Straight up it leaves 92.2 and the Shuttle's 92.0. The Shuttle's steering is held for the last 8 s, our choice. It knows the 4 g limit ahead, as the Shuttle's knew its 3 g.

Our landing already uses Apollo's braking curve, and our last burn to orbit a law of the same kind, with our own steps around them.

## Run it

`sh run.sh <work folder>` flies everything, about 11 minutes. The figures above come from `Descent.cs` and `Climb.cs` in `main` with autopilot build hud-33. `results.json` has them all.

`page/` is the side-by-side replay. `make_data.py <work folder> page` writes its flights. Its ship pictures come from our own models: after `sh build.sh`, `export.py <repository> <folder>`, then `node sprites.js <folder>` with Playwright. Open it from a web server.

## Sources

- A. R. Klumpp, [Apollo Lunar Descent Guidance](https://www.nasa.gov/wp-content/uploads/static/history/alsj/ApolloDescentGuidnce.pdf), R-695, 1971: the law
- [Luminary 099 pad loads](https://ibiblio.org/apollo/Documents/Luminary99PadLoads.pdf): Apollo 11's targets, times and limits
- [Apollo 11 press kit](https://www.nasa.gov/wp-content/uploads/static/history/alsj/a11/A11_PressKit.pdf) and [mission report](https://www.nasa.gov/wp-content/uploads/static/apollo50th/pdf/A11_MissionReport.pdf): what was planned
- Brand, Brown, Higgins, [Unified Powered Flight Guidance](https://ntrs.nasa.gov/citations/19740004402), NASA CR-134149, 1973, and Mahajan, Condon, [Powered Explicit Guidance](https://ntrs.nasa.gov/citations/20250011251), AAS 25-844, 2025. Parts of the 1973 scan can't be read; there we used the method as it is commonly written, and checked the result as above
