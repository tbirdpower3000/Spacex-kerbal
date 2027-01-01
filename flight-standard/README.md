# Flight code standard

How we write and check the code that flies our ships: the autopilot, its test flights and the simulator. It takes the parts of NASA's and SpaceX's published practice that make sense for a game mod.

**This is not a NASA or SpaceX certification.** Nobody from either has looked at this code. NASA's rules are written for teams with managers, independent reviewers and lives at stake. We follow the ones below because they catch real mistakes, and we say plainly where we fall short.

Run the checks with `sh flight-standard/run.sh`, or add `full` to fly every simulated flight too. GitHub runs the full set on every pull request.

## Where the rules come from

| Source | What we take from it |
|---|---|
| [NPR 7150.2D](https://soma.larc.nasa.gov/STP/DYNAMIC/pdf_files/NPR_7150.2D%20SW%20Eng.pdf), NASA software engineering. In force until 8 March 2027, so look for a newer one | Numbered requirements traced to tests, a coding standard, automatic code checks, tests repeated on every change |
| [SWE-134](https://swehb.nasa.gov/display/SWEHBVC/SWE-134+-+Safety+Critical+Software+Design+Requirements), NASA's list for safety-critical software | Safe start, safe stop, checked inputs and outputs, reaction in time |
| [NASA's code quality page](https://swehb.nasa.gov/display/SWEHBVD/8.56+-+Source+Code+Quality+Analysis) | Complexity of 15 or lower for each function |
| [NASA-STD-7009B](https://standards.nasa.gov/sites/default/files/standards/NASA/B/1/NASA-STD-7009B-Final-3-5-2024.pdf), models and simulations | Saying how far a simulation can be trusted |
| [The Power of Ten](https://www.cs.otago.ac.nz/cosc345/resources/nasa-10-rules.pdf), Gerard Holzmann of NASA's Jet Propulsion Laboratory | Short functions, loops that must end, no compiler warnings |
| What SpaceX people have said in public, such as [this 2021 interview](https://stackoverflow.blog/2021/05/11/testing-software-so-its-reliable-enough-for-space/) with Erin Ishimoticha | Tests on every change, checks before merging, a reviewer for each change. SpaceX has not published a coding standard, so nobody outside can say they meet it |

NASA sorts software into classes A (carries people in space) to F (office use). A game mod is in none of them. By its nature it is closest to class E, "design concept, research, technology, and general purpose software". We use some class A ideas anyway.

## The rules

1. **Requirements first.** What the autopilot must do is in [REQUIREMENTS.md](REQUIREMENTS.md). A new behavior gets a number and a check.
2. **Guidance is plain maths.** `Core.cs`, `Climb.cs`, `Home.cs` and `Ship.cs` never touch KSP, so the code that is tested is the code that flies.
3. **Short and simple.** One statement to a line, functions of at most 60 lines and a complexity of at most 15.
4. **Units are written down.** Every number that is kept says what it is and its unit. Metres, seconds, tonnes, kN and kPa everywhere.
5. **Nothing unchecked goes in or out.** Readings and orders pass through `Guard.cs`.
6. **Every loop ends.** Look-ahead calculations have a limit on time or steps.
7. **No warnings.** The guidance and its tests compile with all warnings on, and a warning stops the build.
8. **No silent failures.** A caught error is logged.
9. **A tidy-up must not change a flight.** Compare the old and new code step by step, to the last bit, over all simulated flights.
10. **Never worse.** `codecheck.py` compares each file with `baseline.json`. Old files may keep their old faults but not gain any. New files must meet every rule.

## Where we stand, 2026-12-31

`python flight-standard/codecheck.py --table` prints this for every file.

| Code | Highest complexity before | Now | State |
|---|---|---|---|
| Booster guidance, `Core.cs` | 75 | 15 | meets the rules |
| Climb, `Climb.cs` | 22 | 11 | meets the rules |
| Way home, `Home.cs` | 35 | 11 | meets the rules |
| Starship, `Ship.cs` | 67 | 15 | meets the rules |
| KSP side, `Autopilot.cs` and `Hud.cs`, now 12 files | 46 and 96 | 15 | meets the rules since build hud-24. It can only be tested inside KSP, and it has not been flown since the split |
| Onboard systems (`FlightComputer.cs` and the files in [SPACECRAFT.md](SPACECRAFT.md)) | new | 15 | meet the rules. Not flown in KSP |
| Moon landing, `starship-moon/src`: `Descent.cs`, `Meter.cs`, `Ascent.cs`, `Planner.cs`, `Redirect.cs`, `LandSim.cs`, `Landing.cs`, `Choosing.cs`, `Lifting.cs` | new | 14 | meets them. Not flown in KSP |
| Test flights, `Sim.cs` | 71 | same | does not meet them. The accuracy tools read this file, so both change together |
| Docking and launch windows, `starship-refuel/src` | 75 | same | do not meet them. Written before this standard, so their state on the day it started is the baseline |

The complexity counts agree with Microsoft's own C# analyzer (rule CA1502) on all seven functions it reported.

The split changed no flight. At the split, before any later fix, all 14 groups of simulated flights, booster and Starship on both worlds, gave the same ship state and the same orders at every step, to the last bit.

**What it found:** one unusable reading during the fall, such as a speed that is not a number, could lose the booster. 4 of 16 such cases did in our simulator. It has never been seen in KSP. `Guard.cs` catches all 30 cases we tried, each a quarter of a second long, and leaves a normal flight alone. It is in the plugin since build hud-13, which has not been flown in KSP.

### NASA's list for safety-critical software (SWE-134)

| Item | Ours |
|---|---|
| a. Starts in a known safe state | met, FS-01 |
| b. Moves safely between states | met, FS-02 |
| c. Stops in a known safe state | met, FS-03 |
| d. Overriding needs two separate actions | **left out on purpose.** One key hands Starship back to the pilot, because this is a game. Super Heavy's switch must be clicked |
| e. Refuses commands out of order | met, FS-02 and FS-17 |
| f. Notices changed memory | left out: a home computer has no space radiation to flip bits |
| g. Checks inputs and outputs | met, FS-05 and FS-06 |
| h. Checks conditions before acting | met, FS-17 |
| i. No single event may start a hazard | partly: one bad reading no longer can. One broken engine has not been tested |
| j. Reacts in time | met, FS-04 |
| k. Handles errors | met, two silent catches in the display's saved settings remain |
| l. Can reach a safe state | met, FS-04 |

### The Power of Ten

| Rule | Ours |
|---|---|
| 1. Simple flow, no recursion | met in the guidance |
| 2. Every loop has a limit | met by reading, not proven by a tool |
| 3. No new memory after start | not met: C# cleans up memory by itself, and KSP does too |
| 4. Functions of about 60 lines | met in the guidance |
| 5. Two checks per function | not met: `Guard.cs` checks at the border instead |
| 6. Smallest scope for data | partly: many guidance fields are public because the display reads them |
| 7. Check what functions return | partly, by reading |
| 8 and 9. Preprocessor and pointers | do not apply to our C# |
| 10. No warnings, checked daily | met for the guidance, on every pull request |

### How far the simulator can be trusted

NASA scores a simulation from 0 (not enough evidence) to 4 on eight points, and does not let a strong point hide a weak one. We use the scale from the [2008 edition](https://ntrs.nasa.gov/api/citations/20200003344/downloads/20200003344.pdf), because we could not read the level tables of the 2024 edition. These are our own scores. The evidence is in the `starship-measure` and `starship-sim` folders and the tests here.

| Point | Climb and booster | Starship's way home | Why |
|---|---|---|---|
| Is the maths right? | 2 | 2 | Tests against exact answers, and repeated tests |
| Does it match reality? | 2 | 1 | The climb and the booster's return are compared with real flights and KSP. The landing has one KSP recording behind it |
| Where do the inputs come from? | 1 | 1 | Sizes and thrust are published, but empty masses are estimates |
| How uncertain is it? | 3 | 1 | 400 climbs with random inputs, but nothing like it for the way home |
| What matters most? | 2 | 1 | Known for the climb: engine push makes 85 % of the uncertainty in speed |
| Has it been right before? | 1 | 0 | Two catches in KSP went as predicted. The first landing did not |
| Is the work managed? | 1 | 1 | Everything is in Git and goes through pull requests |
| Are the people qualified? | not scored | not scored | A hobby project written with an AI |

So trust the simulator for comparing two designs or finding faults. Do not trust it for a promise that a landing will work.

## What we don't do

- Independent review by people. The owner merges, and an AI writes the code.
- Full test coverage of every decision (MC/DC), which NASA asks of safety-critical code. The tests and six of the flight groups reach 91 % of the guidance's lines and 81 % of its branches, measured on 2026-12-31 with coverlet.
- Tests on real flight hardware. KSP itself is our nearest thing to it.

## Next, in order

1. Fly build hud-22 on the real Earth, where three flights home crashed with hud-21. It has the corrected drag and ground height, the guard, the broken-engine handling and the new landing and catch, and look for "refused a bad" in `KSP.log`.
2. Fly build hud-24, whose KSP side was split into smaller files, and compare its log with hud-22's.
3. Test engine failures: one engine out in the landing burn, for the booster and for Starship.
4. Score the way home again after three recorded landings.
