# Our simulations against SpaceX's real flights

We use our simulator and KSP as a testing ground. Before SpaceX flies, we write down what we think will happen. Afterwards we compare, say what we got wrong, and use the misses to make the simulations better.

This is a fan project. The predictions are our own sums from public information, not from SpaceX.

## The loop

1. **Predict.** Before the launch, work out the flight and give every figure a likely range, not just one number.
2. **Freeze.** Commit the prediction with its date. The commit before the launch is the proof. After that, never change it, not even to fix a mistake: write the mistake beside it.
3. **Fly.** SpaceX flies. We can also fly the same launch in KSP on the real Earth, at least three times on autopilot, before the real one. That is a second, separate prediction.
4. **Compare.** Put the real numbers next to ours. Count how many fall inside the range, and list the misses first. Report accuracy, precision and error propagation.
5. **Fix.** Find out why we missed, then change the simulator, the KSP settings or the method. Test the change on flights it was not fitted to. The next prediction uses the new version, the old one stays as it was.

## Three numbers every time

Every prediction and every comparison reports all three. The definitions, formulas and the script are in [MEASURES.md](starship-measure/MEASURES.md), and all our comparisons so far are in [measures.csv](starship-measure/library/measures.csv).

- **Accuracy:** how close we are to the real flight.
- **Precision:** how alike repeats are. It needs at least three flights of the same kind. With fewer, write "not enough flights" instead of guessing.
- **Error propagation:** how the uncertainty of each input, such as push, weight or drag, adds up in the result. A miss smaller than that is no proof of a fault.

## Keep every flight

Real flights, KSP flights and simulator runs go into one table with the same columns, so that they can be compared directly. Each row keeps the full conditions:

- rocket, fuel and cargo
- launch site and orbit
- autopilot version, and whether it flew on autopilot or by hand
- settings
- result, also when it crashed

Write "unknown" where something isn't known. Nothing gets deleted: a flight that went wrong, or was flown with an old version, stays in the table. The table is [conditions.csv](starship-measure/library/conditions.csv), and [columns.csv](starship-measure/library/columns.csv) says what each column means.

## Scorecard

One line per flight, added when its prediction is frozen and filled in when it has flown.

| Flight | Prediction | Dated | Result |
|---|---|---|---|
| First Starship V4 flight | [v4.json](flight-forecast/v4.json) | 31 December 2026 | Not flown yet |
| Flight 17 | [flight17.json](flight-forecast/flight17.json) | 1 January 2027 | Not flown yet |

No real flight has been predicted in advance and then compared yet. Everything below was worked out after those flights, so it is a check and not a prediction.

## How well we do so far

**Predicting one real flight from others** (the V4 forecast's method, tried on past flights):

| Tried on | Inside the likely range |
|---|---|
| V3's later flights, from the other V3 flights | 65 of 71 numbers |
| V3's first flight, from the later ones | 3 of 14 |
| All V3 flights, from the last V2 flight | 25 of 85 |

These numbers were also used to choose the method, so they flatter it. It is too generous on payload: 158 t for V3, where SpaceX states 100 t.

**A harder test: each V3 flight predicted only from the flights before it.** Typical miss, where 1 is how much a number normally changes between two flights:

| Method | V3's first flight (12) | Flight 13 | Flights 14 to 16 |
|---|---|---|---|
| Our simulation alone | 3.9 | 2.7 | 1.3 to 1.6 |
| "Like the last flight", no simulation | 3.1 | 1.8 | 0.4 to 0.7 |
| Last real flight plus the change we simulate | 3.6 | 1.7 | 0.4 to 0.6 |

So our simulation alone does worse than saying "like the last flight". Started from the last real flight it does about as well, not better. On a new ship's first flight every method misses by a lot, and the V4 forecast is that kind of step. The details are in [flight-forecast](flight-forecast/README.md).

**Our ships against real Flight 16**, as the typical miss in speed during the climb:

| Flight | Miss | Notes |
|---|---|---|
| KSP, first real-Earth launch | 5.2 % | First 30 s by hand, full throttle |
| KSP, refuelable Starship | 5.4 % | Autopilot, 95 % throttle |
| KSP, tanker | 11.2 % | Autopilot, 95 % throttle |
| Simulator, full throttle | 15.6 % | Calculated |
| Simulator, 95 % throttle | 1.6 % | Calculated. The 95 % was chosen from Flights 13 and 14, and held on 15 and 16 |

Each KSP line is one flight of a different ship, so there is no score yet for how alike repeats are.

**What the misses have taught us**
- Our Starship climbed too fast, so the autopilot now throttles to 95 % on the real Earth.
- Three Starships fell 794 to about 1,170 km short in KSP on 31 December 2026. KSP's air brakes up to about twice as hard at orbital speed as our drag figures said. Autopilot build hud-22 corrects that, in the simulator only so far.
- KSP's own drag is not the real thing either: by our sums it is about 2 to 3 times too high for the ship's re-entry and 3 to 4 times too low for the falling booster. A match with KSP is not a match with SpaceX.

## Where the real numbers come from

- **Webcast readings** of Flights 11 to 16, by [Flight Replay](https://github.com/egnaro9/flight-replay) (Erik Hill, MIT licence), in `starship-sim/data`. They are speed and height read off the video each second, not SpaceX data, and some are marked as unsure. We count them as good to about 1.2 % in speed and 1.6 % in height. Event times can differ by a few seconds between sources: Flight 16's separation is at 2:25 in the readings and 2:20 on Wikipedia.
- **SpaceX's live tracker.** A program that records it during a flight is in pull request 31. The tracker's file was empty on 1 January 2027, so this is not proven. It has no stated licence, so recordings are not committed.
- **Stated plans** for thrust, size and fuel. They change often: write the source and the date you read it.

Weights, fuel left and engine settings are not published. Ours are estimates.

## Add a flight

1. **Before launch:** make a folder for the prediction, with the figures, their ranges, the sources and how it was made. Say what would make it useless, such as a different path. Add a line to the scorecard, and get it into `main` before liftoff.
2. **KSP:** fly the same launch on the real Earth with the flight recorder on (`starship-measure`). Keep this apart from the simulator's prediction.
3. **After the flight:** put the readings in `starship-sim/data`, with their licence and source.
4. **Compare:** use the prediction's own comparison, and the side-by-side page in `flight-replay`.
5. **Write it up:** fill in the scorecard, note what was wrong and why, and what we changed. Update DNA.md if a rule or a number changes.

## What this can't tell us

- Lost tiles, a leak, an engine failing or an explosion. We can practise some failures, but not say when they happen.
- Launch dates, weather holds, or a change of plan on the day.
- The first flight of a new design, except roughly.
- Heat and damage on the real ship.
- Whether the real ship is safe. Our results are for learning and play.

## More

- [DNA.md](DNA.md): the project's rules and numbers.
- [starship-measure](starship-measure/README.md): how flights are recorded and scored.
- [starship-sim](starship-sim/README.md): our figures against webcast readings.
- [flight-replay](flight-replay/README.md): real and KSP flights side by side.
