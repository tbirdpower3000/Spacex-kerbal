# NASA's GMAT against a game where every world pulls

The mod [Principia](https://github.com/mockingbirdnest/Principia) lets every world pull at once. Here [GMAT](https://sourceforge.net/projects/gmat/) flies two real coasts from such a game again, and then the Moon trip autopilot's plans for it. The coasts were flown in the game on 1 January 2027 (Real Solar System with Principia). Everything else is calculated outside the game.

"Our sums' pulls" are the ones the Moon trip autopilot knows (`Heavens.cs`): the flattened Earth (J2), the Moon and the Sun. GMAT works them all out here. That it gives the same as our own sums shows below: the game's log had ours 570 km off after 47.5 days, GMAT with the same pulls has 587 km.

## The real coasts

The start is fitted to the recording's first rows (3 rows over 20 s, and 7 over 70 s). Nothing later is used. Distance from where the ship really was:

| What pulls | After 46 h | After 47.5 days |
|---|---|---|
| One world, as in plain KSP | 2,345 km | 10,487 km |
| Our sums' pulls | 25 km | 587 km |
| The Earth's gravity to degree 10, without the terms that depend on longitude | 26 km | 653 km |
| To degree and order 2 | 7.7 km | 167 km |
| To degree and order 4 | 4.8 km | 128 km |
| To degree and order 8 | 1.0 km | 15 km |
| **To degree and order 10** | **0.2 km** | **8.7 km** |
| To degree and order 10, without Moon and Sun | 0.2 km | 9.6 km |
| To degree and order 20 | 1.3 km | 24 km |
| Propagated error: what the recording's rounding does to the start (one standard deviation) | 1.1 km | 7.5 km |

- **Accuracy:** to degree and order 10 both misses are about as large as the rounding explains. Our sums miss by 22 and 79 times that, so their error is real.
- **Precision:** two coasts are too few for a spread.
- **Why:** the lumps that depend on longitude change how long an orbit takes that starts with a given speed. That fits best at 10, so Principia seems to stop near there. That is our reading of the numbers, not taken from its files.
- **Two more starts don't fit.** From rows just after a time warp GMAT is 1.8 km off after 11.8 h and 29 km after 19.3 days, where rounding explains 0.02 and 1.8 km. Small pushes on the ship near those starts would do that. This is a guess. So don't expect the first table's accuracy from any start.

## The Moon trip's plans

20 plans out and 20 home, each flown by GMAT exactly as planned, with no correction on the way. How far the lowest point at the other end moves, mean ± standard deviation:

| GMAT's sky | Out, burn within 6 h (7) | Out, longer waits (13) | Home, within 6 h (7) | Home, longer waits (13) |
|---|---|---|---|---|
| The plan's own pulls | 0.8 ± 0.5 km | 0.5 ± 2.3 km | 0.0 ± 0.0 km | -0.3 ± 0.2 km |
| And the Earth's lumps | -65 ± 83 km | 875 ± 1,577 km | -0.1 ± 0.0 km | -0.3 ± 0.2 km |
| And the Moon's lumps and the planets | -66 ± 83 km | 1,097 ± 1,419 km (12) | 5 ± 57 km | 3,897 ± 8,004 km |

- **The sums are right:** with the same pulls GMAT agrees within 5.1 km at worst.
- **The pulls they leave out matter:** most of all while the ship waits in a low orbit for days. GMAT gave no answer for one plan, which is left out.
- **The autopilot repairs it by itself.** It works the burn out again shortly before it starts, and corrects on the way. Flown in the test flights with the same lumps in the sky and only the old sums on board (`testsky.patch`, seed 21):

| | Without lumps | With lumps |
|---|---|---|
| There and back, home on the engines | 40 of 40 | 40 of 40 |
| There and back, home by dips | not flown again | 40 of 40 |
| Flyby, home by dips | not flown again | 20 of 20 |
| Burnt above the plan, out | 15.7 ± 2.5 m/s | 15.8 ± 2.6 m/s |
| Burnt above the plan, home on the engines | 9.6 ± 1.5 m/s | 9.7 ± 1.5 m/s |
| Low point at home, on the engines | 208.5 ± 1.2 km | 208.5 ± 1.8 km |

So nothing here calls for GMAT to steer. Our own sums would gain from the lumps where a ship waits for days in a low orbit. `Lumps.cs` has them ready. Against GMAT it is 54 m off after a day in low orbit.

## Files

| File | What it does |
|---|---|
| `sky.py` | Runs GMAT with chosen pulls |
| `coasts.py` | The real coasts. Needs the flight recordings, which aren't in this repository |
| `Plans.cs`, `build.sh`, `trips.py` | The autopilot's plans, and GMAT's flights of them. Needs `Heavens.cs`, which comes with build trip-8 |
| `table.py`, `Lumps.cs` | The gravity of the real Earth (EGM96) and Moon (LP165P) to degree and order 10 in C#, from GMAT's public files |
| `testsky.patch` | Puts the lumps in the test flights' sky, switched on by `TRIP_LUMPS=1`. Copy `Lumps.cs` to `starship-trip/src` first |
| `results.json` | Every number behind the tables from GMAT |

```sh
export GMAT=<GMAT R2026a's folder>
python3 coasts.py <recordings> work          # 4 minutes on 4 cores
sh build.sh plans.exe
python3 trips.py plans.exe work 20           # 2 minutes
TRIP_LUMPS=1 mono trip.exe 10 MoonAll 21 0   # after the patch: see starship-trip/src/sim.sh
```
