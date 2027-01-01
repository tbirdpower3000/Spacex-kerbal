# Forecasts of SpaceX's Starship flights

A testing ground for our simulators: predict each real flight before it flies, compare afterwards, and learn from the misses. Open `index.html` in a browser.

| Forecast | Made | File |
|---|---|---|
| Flight 17, a V3, January or February 2027 | 1 January 2027 (UTC) | `flight17.json` |
| First Starship V4 | 31 December 2026 | `v4.json` |

**A saved forecast is never changed.** The scripts refuse to overwrite one. The date of its commit is its proof.

## The loop

1. Before a flight: make its forecast. `python flight17.py` is the one to copy for Flight 18.
2. After it: put Flight Replay's readings in `starship-sim/data/flight17.csv`, then `python compare.py 17 ../starship-sim/data/flight17.csv`. A few typed numbers in a `.json` file work too, and so does the page.
3. Add the flight to `FLIGHTS` in `scorecard.py`, its cargo to `CARGO` in `model.py`, and run `python scorecard.py`.
4. New KSP launches: run `python ksp.py` after `flight-replay/build.py`, then the scorecard.
5. `python -c "import forecast; forecast.page_data()"` updates the page's data, and `python check.py` tests it.

## What the scorecard says

Each V3 flight predicted from only the flights before it. Typical miss, where 1 is how much a number normally changes between two flights:

| Flight | Last real flight plus the simulated change | Simulation alone | "Like the last flight" |
|---|---|---|---|
| 12 (first V3, predicted from V2) | 3.6 | 3.9 | 3.1 |
| 13 | 1.7 | 2.7 | 1.8 |
| 14 | 0.6 | 1.4 | 0.7 |
| 15 | 0.6 | 1.6 | 0.6 |
| 16 | 0.4 | 1.3 | 0.4 |

- The simulation alone is worse than no simulation. Started from the last real flight it does about as well, not better: little changed between those flights.
- At the one big change, V2 to V3, every method missed by a lot. The V4 forecast is that kind of step and was made with the simulation alone, so treat its likely range as optimistic.
- KSP (two real-Earth V3 launches, no cargo) against Flights 13 to 16: engines stop at 203 km instead of 148 to 164 km, the hardest air is a fifth weaker, and the booster lets go 6 s sooner.

## Flight 17

Flight 16's own numbers, plus what the simulation says 34 to 46 t of cargo changes. The booster lets go at T+2:19 (2:18 to 2:20) at 55 km and 5,800 km/h, and the ship's engines stop at T+8:06 (7:45 to 8:27).

- The likely range comes from this method's misses on Flights 14 to 16. Checked on Flights 15 and 16 with only what was known before each, it held 27 of 34 numbers, where 8 of 10 is the aim.
- The wide range is as far as it missed Flight 13.
- The project's three measures are in `flight17-measures.json`, made by `measures17.py`, which lists every input with its uncertainty. ± is one standard deviation. Accuracy stays open until the flight: ours minus real.

| | Forecast ± propagated error | 95 % range | Precision: scatter of real Flights 13 to 16 |
|---|---|---|---|
| Speed at T+120 s | 4,827 ± 72 km/h | 4,683 to 4,971 km/h | 19 km/h (4 flights) |
| Separation, time | 139 ± 1.3 s | 136.4 to 141.6 s | 0.6 s (4 flights) |
| Separation, speed | 5,798 ± 92 km/h | 5,614 to 5,982 km/h | 58 km/h (4 flights) |
| Separation, height | 55 ± 2.8 km | 49.4 to 60.6 km | 2.6 km (4 flights) |
| Ship's engines cut | 486 ± 9 s | 468 to 504 s | 9 s (4 flights) |

- On Flights 14 to 16 this method was off on average by +9 km/h at T+120 s, -0.4 s and +17 km/h at separation, and +0.8 s at the ship's cutoff.
- Known: Booster 24, Ship 44, Starlink satellites, pad 39A in Florida ([Wikipedia](https://en.wikipedia.org/wiki/Starship_flight_17), [Flight Atlas](https://www.flightatlas.org/launches/25392-starlink-group-30-1-starship-flight-17), read 1 January 2027).
- Not published: date, cargo mass, path, whether the booster or the ship will be caught. We assume a flight like Flight 16. A booster that lands at sea makes its numbers on the way home useless.

# The first V4

## What the V4 forecast says

| | V4, middle | Likely range | Flight 16 (a V3) |
|---|---|---|---|
| Push at liftoff | 9,900 t | 9,260 to 10,540 t | |
| Hardest air (max Q) | 34 kPa at T+1:10 | 27 to 41 kPa | 40 kPa at T+1:06 |
| Booster engines cut | T+2:09, 40 km, 4,560 km/h | T+2:00 to 2:20 | T+2:19, 55 km, 5,800 km/h |
| Booster caught or down | T+6:00 | T+5:29 to 6:32 | T+6:32 |
| Ship's engines cut | T+8:12, 154 km | T+7:32 to 9:14 | T+8:06, 162 km |
| Ship slows to 10,000 km/h on its way home | 43 km | 42 to 45 km | 43 km |

All 24 figures are in `v4.json`. "Likely" holds 8 of 10 simulated flights. The wide range adds a surprise as big as V3 was, compared with a prediction made from V2.

## How it works

1. `model.py` reads the webcast readings of Flights 12 to 16: how steeply V3 climbed at each speed, how hard it pushed, how much fuel the booster kept, how it flew home, and at what height and climb the ship's engines stopped.
2. `forecast.py` gives those habits to a rocket with V4's figures and flies it 4,000 times. Each time it draws push, fuel, empty weight, cargo and habits from their uncertainty.
3. The ship's fall through the air is not simulated. V4 weighs about as much for its size as V3, so it gets the heights of Flights 12 and 16.

## How far to trust it

- V3's later flights, each predicted from the other V3 flights: 65 of 71 numbers inside the likely range.
- V3's first flight, predicted from the later ones: 3 of 14. It lost engines and climbed more slowly.
- All V3 flights predicted from Flight 11, the last V2: 25 of 85. V3 to V4 is the same kind of step, which is why there is a wide range.
- These numbers were used to choose the method, so they are a check, not proof.
- The method is generous on payload: it gives V3 158 t, where SpaceX states 100 t. Taking the same 58 t off gives V4 about 156 t (114 to 189), below the 200 t SpaceX aims for.
- A booster that lands at sea, or a flight with a different path, makes the numbers for that part useless.

## What went in

- **Stated plans, which can change:** 70 m ship, 81 m booster, 33 engines of 300 t, 2,700 t of push for the ship, 4,050 t of booster fuel. Sources: [Wikipedia](https://en.wikipedia.org/wiki/SpaceX_Starship), [Universe Magazine](https://universemagazine.com/en/higher-and-more-powerful-elon-musk-announced-a-new-version-of-starship/), read 31 December 2026.
- **Estimates:** empty weights (131 t and 290 t), 2,560 t of ship fuel from "over 60 % more", 0 to 100 t of cargo, all drag figures.
- **Not published:** launch date, path, cargo, separation time.
- **Readings:** [Flight Replay](https://github.com/egnaro9/flight-replay) by Erik Hill, [MIT licence](../../flight-replay/LICENSE-flight-replay.txt). Not SpaceX data.

## Our V4 in the game is a separate prediction

`ingame.py` flies the mod's V4 with the autopilot, in the autopilot's own simulator, on the real Earth, and writes `ingame.json`. With 50 t of cargo it separates at T+2:07, 45 km and 4,670 km/h, and stops its engines at T+7:23. These are simulator figures: a crewed V4 has flown once in the game, on the real Earth, and crashed on its way home. The ship's flight home is left out: on 31 December 2026 the game's drag at orbital speed was up to 1.9 times our simulator's.

To set V4's real numbers against our V4 in the simulator: `python compare.py v4 readings.csv --against ingame`.
