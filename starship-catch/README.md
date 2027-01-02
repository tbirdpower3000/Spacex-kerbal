# 1,000 booster catches

Flies Super Heavy's return and tower catch many times outside KSP, with real weather above Starbase and small errors in weight, engines, air drag and sensors, to see how often the catch works and why it misses. Unofficial fan project, not for real hardware.

State on 2026-12-31, autopilot build hud-13:

| Flights | Caught | 95 % range |
|---|---|---|
| 1,000 on the real Earth | 890 | 86.9 to 90.9 % |
| the same 1,000 with `suggested-changes.patch` | 983 | 97.3 to 99.0 % |
| 1,000 on Kerbin as KSP simulates it: no wind, exact weights | 997 | 99.1 to 99.9 % |

The same 1,000 real-Earth flights with newer builds, flown on 2027-01-01 (simulated, not flown in KSP):

| Autopilot build | Caught | 95 % range | Fuel left, middle of the caught ones |
|---|---|---|---|
| hud-24 | 983 | 97.3 to 99.0 % | 62 t |
| hud-25, lower path home | 984 | 97.4 to 99.1 % | 63 t |
| hud-26, shorter landing burn too | 985 | 97.5 to 99.2 % | 75 t |
| hud-33, straight in | 985 | 97.5 to 99.2 % | 75 t |
| hud-33, beside the tower first (the default) | 986 | 97.7 to 99.2 % | 73 t |

hud-26 misses none that the other two caught. hud-29, with its higher landing burn switched off, gives the same counts. 300 of 300 were caught on Kerbin. The rest of this page is about hud-13.

- 95 of the 110 misses ran out of fuel close to the tower: waiting beside it to line up (75), hovering just above the shut arms (18), or earlier (2). 9 touched an arm or the tower, 2 came down below the arms, 4 never let go of Starship.
- Alone, only wind (3.8 % missed) and engine errors (2.9 %) cause misses. All together: 7.9 % of the same 240 flights.
- One line of the changes, `if (lined || off.Mag < 15)` in `LineUp`, costs 10 to 13 t of fuel in still air in the autopilot's own tests. With `if (lined || off.Mag < 15 && drift.Mag < .5)` the same 1,000 Earth flights give 981 caught, still breaking none, and with `drift.Mag < 1` 983. Fuel left is then about 3 t higher than with the first version. Use one of these instead.
- The changes are a trial. They haven't been flown in KSP. They fixed 93 flights and broke none, but don't help the 4 that never let go, or the 3 Kerbin misses, where the landing burn started too late.

## Run it
Needs Python with numpy, scipy and numcodecs, and Mono (`mcs`, `mono`).
- `python src/catch.py check`: our program against the autopilot's own test simulator, and against the catch flown in KSP.
- `python src/catch.py fresh` (about 25 minutes on 4 cores), `run` (Kerbin), `why` (one kind of error at a time), `size` (worse sensors, more drag).
- `python src/strands.py`, then `python src/page.py`: the picture and the page.
- `python src/dead.py 200 0,3,5 13,9`: the same world with 0, 3 or 5 landing engines that don't light, normal (13) and higher (9) landing burn, flown by the autopilot in `starship-mod`. Add `kerbin` for Kerbin. Results: `out/dead-earth.csv`, `dead-kerbin.csv`.
- `python src/landings.py 200 <new folder>`: the prediction for the 18 landings in KSP. It never writes over one.
- `python src/winds.py` fetches the weather again.

## Files
- `src/Catch.cs`: the flight. What is true and what the autopilot believes are kept apart. `src/catch.py`: every range with its basis, the dice and the counting.
- `autopilot/`: a frozen copy of build hud-13, so that the results can be repeated. The real one is in `starship-mod/src/autopilot`. `autopilot-try/Core.cs`: the copy with the changes.
- `out/`: every flight with its inputs and how it ended (`fresh-autopilot.csv`, `fresh-autopilot-try.csv`, `kerbin.csv`) and `results.json`.
- `data/weather.json`: 2,000 records from ERA5, 2003 to 2022 (WeatherBench 2 copy). Contains modified Copernicus Climate Change Service information. `data/ksp-kerbin-booster.csv`: the catch flown in KSP.

## Limits
- Published: the weather, the launch wind limit (NASA's for Falcon 9), the gust model. Ranges for weight, push and drag are the project's own judgement (`starship-measure/src/uncertainty.py`). Sensor, fin, fuel gauge and engine response ranges are assumed. SpaceX publishes none.
- Left out: engines that fail to light, stuck fins, loads, heating, sloshing, wind on the climb.
