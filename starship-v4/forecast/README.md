# Forecast of the first Starship V4 flight

A dated prediction of SpaceX's first V4 flight, made on 31 December 2026, before it has flown. When it flies, the real numbers can be put next to it. Open `index.html` in a browser.

**Don't run `forecast.py` again after V4 has flown.** `prediction.json` is the prediction, and its date is the date of its commit.

## What it says

| | V4, middle | Likely range | Flight 16 (a V3) |
|---|---|---|---|
| Push at liftoff | 9,900 t | 9,260 to 10,540 t | |
| Hardest air (max Q) | 34 kPa at T+1:10 | 27 to 41 kPa | 40 kPa at T+1:06 |
| Booster engines cut | T+2:09, 40 km, 4,560 km/h | T+2:00 to 2:20 | T+2:19, 55 km, 5,800 km/h |
| Booster caught or down | T+6:00 | T+5:29 to 6:32 | T+6:32 |
| Ship's engines cut | T+8:12, 154 km | T+7:32 to 9:14 | T+8:06, 162 km |
| Ship slows to 10,000 km/h on its way home | 43 km | 42 to 45 km | 43 km |

All 24 figures are in `prediction.json`. "Likely" holds 8 of 10 simulated flights. The wide range adds a surprise as big as V3 was, compared with a prediction made from V2.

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

## When V4 has flown

- On the page: type the numbers from the webcast, or open a readings file.
- Or `python compare.py readings.csv` (columns as in `starship-sim/data/flight16.csv`), or `python compare.py numbers.json` with a few typed numbers. Add `--against ingame` to set them against our V4 in the simulator.

`python check.py` tests the ranges, the page's data and the comparison in a second or two. `build.sh` runs it.
