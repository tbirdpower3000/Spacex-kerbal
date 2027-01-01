# Our flight sums, checked with NASA's programs

NASA flies its own missions on programs whose source code is public. This folder gives them the same problems as our sums and compares the answers. They are a check from outside: nothing of NASA's is in the mod, and nothing here runs in the game. Unofficial fan project, not connected to NASA.

State on 2027-01-01. Everything here is calculated. None of it was flown in KSP.

## What came out

| Our sum | Checked with | Result |
|---|---|---|
| Orbits, `Meet.cs` | JEOD | the same within 0.003 mm after one orbit, round and oval, Kerbin and Earth |
| Whole dockings, `DockSim.cs`: both ships, every thruster push | JEOD | 60 of 60 end within 12 m of ours without anyone correcting, half of them within 0.7 m, after 3 to 11 minutes. The cause is our simulator's step, see below |
| Weight and turning inertia of two docked ships, `Inertia.cs` (pull request 30) | JEOD | the same to the last digits |
| Where the Moon is, `mission-planner/plan.js` | GMAT with the DE405 tables | within 0.08 degrees and 490 km over 2027 |
| Where Starbase is among the stars | GMAT | within 0.002 degrees |
| The path from the Earth to the Moon, Earth's pull only | GMAT | arrives within 1.5 km after about 385,000 km, for all 12 trips |
| How the parked ship's orbit turns | GMAT, Earth's bulge | within 0.02 degrees a day |
| **Speed of a parked ship on the real Earth** | GMAT | **wrong: about 26 m/s too fast** for its height, so the burn for the Moon looks 26 m/s too cheap |
| **Place of a parked ship along that orbit** | GMAT | **drifts 2.3 degrees a day** ahead of the real one |
| Fuel for 12 whole Moon trips in 2027 | GMAT, all real pulls | our plan is 29 to 56 m/s too cheap of about 3,930, or 1.4 % at most. The 5 % the planner adds covers it |
| Fuel for the way home | GMAT, all real pulls | 18 to 23 m/s too cheap of about 800, or 2.9 % at most |

The two faults in bold are both in `orbit()` and `at()` of `mission-planner/plan.js`. They touch the real Earth only: Kerbin has no bulge. The speed there is the radius times a turning rate that already has the bulge's extra turning in it. With the right speed the burn for the Moon agrees with GMAT within 7 m/s. The rest, 9 to 24 m/s at the Moon and the 18 to 23 on the way home, probably comes from `capture()`: it counts the speed near the Moon from the edge of the Moon's reach, as KSP does, and the real one has no edge. That also is right for the Mun and only off for the real Moon. None of this is changed here.

**Fixed since**, in pull request 35. GMAT run again on that version: the parked ship is within 0.32 degrees after 7 days, and the 12 trips cost between 25 m/s less and 1 m/s more than planned.

### What KSP leaves out

KSP pulls every ship towards one point, also in the real-Earth copy. Our sums do the same, which is right for the game. This is what the real Earth would add:

| Effect | Size, from JEOD |
|---|---|
| Lumpy Earth, Moon and Sun, at 203 km | the ship is 60 km from where a round Earth puts it after 45 minutes, 220 km after 3 hours |
| The same, on two ships 2 km apart | 0.3 m after 5 minutes, 3 m after 15, up to about 43 m within 3 hours. Too little to matter for the last approach |
| Thin air at 203 km | a parked ship sinks about 0.7 km a day nose first, 5 km a day broadside. Ten times less at 300 km |
| The planet's own twist on a docked pair of 950 t | at most 0.4 kN m on the Earth, 2.8 on Kerbin. Our simulated docking uses 2,000 to turn |

The planner turns the orbit by the bulge, as the real Earth does. KSP's real-Earth copy doesn't, so a launch time from the planner's real-Earth page can't be used in the game as it is: the plane is about 8 degrees out after a day. `LaunchWindow.cs` works the time out in the game itself and is not affected.

### The docking differences, explained

`DockSim.cs` moves the ships in plain steps of 0.02 s. Flown again with the same pushes, but nobody correcting, that alone adds up to the differences in the table. With a finer kind of step (Runge-Kutta) our sums and JEOD agree within a thousandth of a millimetre. In a real docking the autopilot looks where it is at every step, so these don't add up.

We also flew 3,000 new random dockings with `DockSim.cs` itself: all docked. That means fewer than about 1 in 1,000 fail in the simulator (95 % sure).

## Trick: how NASA tests many flights

JEOD runs on Trick, NASA's simulation program. We compared its way of flying a case many times (its Monte Carlo guides) with ours in `starship-catch`, `DockSim.cs`, `LandSim.cs` and `flight-standard`.

| Trick | Ours |
|---|---|
| Random inputs from even, bell-shaped or cut-off bell-shaped ranges | the same in `starship-catch`. Docking and landing use even ranges only |
| Every run keeps its inputs in a file, so that one can be flown again | `starship-catch` keeps them. Docking and landing keep the seed, which breaks when the code draws one more number |
| Says many thousands of runs are often needed, and that most failures sit at the edges | landing 3,000, docking 300 until now, 3,000 here. We don't look for the edges on purpose |
| Compares each run's record with a saved one, to answer "has my simulation changed?" | `flight-standard/run.sh` checks that flights end well, not that they are the same as before |
| Can stop at the first impossible number (divide by zero and the like) | `Guard.cs` refuses such readings in flight. The simulators don't stop for them |

Worth taking over, our choice: save the inputs of docking and landing runs, and keep one record of each kind of flight to compare with.

## Core Flight System: how NASA's flight software watches itself

NASA's reusable flight software. We read its Health and Safety and Limit Checker apps and compared them with `Guard.cs`, `Navigator.cs`, `Health.cs` and `FlightComputer.cs` of pull request 30 (see `flight-standard/SPACECRAFT.md` there).

| Core Flight System | Ours |
|---|---|
| A limit must be broken several times in a row before anything happens | the same: three looks for the plan and for leaks |
| A limit that has acted once goes quiet until someone arms it again | the same idea: a plan only ever gets more careful |
| An old reading counts as "stale", not as good or bad | the same for plans older than 3 s (`Background.cs`) |
| **Every program must show a sign of life. One that stops is started again, a limited number of times** | **was missing.** If the guidance itself broke with an error, nothing caught it, and Starship would have kept its last throttle. The autopilot's thread fixed that in build hud-24 (pull request 30), tested outside the game |
| **A new limit can run "passive": it writes down what it would have done, but does nothing** | **missing.** Useful for the new failure checks: fly them passive in KSP first and count false alarms |
| Warns when the processor is too busy for too long | missing, small use: ours takes well under 1 ms of most steps |

## Run it

- **GMAT R2026a**, Apache 2.0: [sourceforge.net/projects/gmat](https://sourceforge.net/projects/gmat/). Unpack it. Its console program needs no screen.
- **JEOD 5.4** ([github.com/nasa/jeod](https://github.com/nasa/jeod), commit a7068ca) and **Trick** ([github.com/nasa/trick](https://github.com/nasa/trick), commit b9b0585), both under the NASA Open Source Agreement 1.3. Build Trick (`./configure --disable-java && make`), then copy `jeod/S_define` and `jeod/S_overrides.mk` into an empty folder and run `trick-CP` there with `JEOD_HOME`, `TRICK_HOME` and `MAKEFLAGS=-j4` set. About half an hour.
- **Core Flight System**, Apache 2.0, was only read: [github.com/nasa/cFS](https://github.com/nasa/cFS), [HS](https://github.com/nasa/HS), [LC](https://github.com/nasa/LC).
- Then `GMAT=<its folder> SIM=<the built folder> sh run.sh <work folder>`.

These programs are only run. No NASA code is copied into this repository: `jeod/S_define` names JEOD's own building blocks and adds our two ships.

## Files

- `planner_cases.js`: writes down what the Moon trip planner works out. `gmat_check.py`: GMAT works out the same.
- `ours.cs`, `dock_copy.py`: our orbits and dockings with every step written down. `jeod/`: the two ships in JEOD. `jeod_check.py`: flies them and compares.
- `results.json`: all the figures above.
- `replay/`: the [3D replay](replay/index.html) of one simulated docking, made from our own ship models: `models.py` (after `sh build.sh`) and `path.py` make the files the page loads, and it has to be opened from a web server.
- `autopilots/`: our Moon landing and climb next to Apollo's and the Space Shuttle's guidance.
- `trips/`: 700 whole Moon trips by the autopilot and by GMAT, with accuracy, precision and error propagation. See [its README](trips/README.md).

## Limits

- Ship weights, inertia and air drag (drag figure 2.2 times 64 m2 nose first, 450 m2 broadside) are our estimates. The Sun's activity, which sets the thin air, is an average year's.
- In the whole trips GMAT looks through burn times within minutes of the planner's and trips within 3 % of its length, and takes the cheapest. There may be a slightly cheaper one.
- Landing and climb are compared with NASA's published guidance in [`autopilots`](autopilots/README.md), not with JEOD or GMAT, which know nothing of Starship's engines and shape. They and re-entry are compared with real flights in `starship-sim` and `starship-measure`.
