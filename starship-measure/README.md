# Accuracy and precision

Measures how close our Starship flights come to the real ones (accuracy) and how alike repeated flights are (precision). It compares three things: real flights, flights in KSP, and our simulator.

State on 2026-12-31: the recorder has saved a day of flights on Kerbin, among them Starship's first catch by the tower, with its place. Its handling of crashes and loose pieces was changed after the first flight and hasn't met a crash in the game since.

## The recorder (`plugin`, installs as `GameData/StarshipMeasure`)

- Records every flight of our craft twice a second into `PluginData/flights`, and every landing, catch and crash into `PluginData/landings.csv`. With autopilot build hud-24 each line also has the measured and the expected drag, and always the path angle and heading.
- Since January 2027 each line also has five things a space agency watches, see "What an agency also watches" below.
- Each of those keeps where it came down (latitude, longitude, height), the miss from its target (long or short, left or right, along the course it flew from 30 km up), the speed, the fuel left and the parts lost. Loose pieces of a tonne or more are kept too, with their place, if they fall within KSP's physics range of the craft being flown.
- A target icon in KSP's toolbar opens "Accuracy and precision". On the real Earth it compares the climb with Flight 16 live.
- Landing accuracy is how far the middle of the landings is from the target. Landing precision is their scatter around that middle. Precision needs three or more flights of the same kind.
- It only watches: it never touches the controls, the craft or the saved game. If something goes wrong it stops itself.
- A craft that breaks up can give no readings for a moment or for good. The recorder then tries again twice a second in the same file, and gives the craft up after 20 failures in a row. The same craft gets no second file within 5 s. `Check.cs` flies such breakups outside the game.
- It reads the autopilot's own `[StarshipAutopilot]` log lines to learn the target and the catch. If those lines change, `Recorder.cs` must change too.
- To uninstall, delete `GameData/StarshipMeasure`.

### What an agency also watches

Checked outside the game, not run in KSP yet. Everything here only reads. The panel shows all five under THIS FLIGHT.

| What | Columns | How |
|---|---|---|
| Fuel margin | `need_t`, `left_t`, `margin_t`, `margin_ms` | Fuel there will be when the way home starts, minus what it needs. During the climb with the booster it is the booster's; after that the autopilot's forecast for orbit; in orbit the fuel aboard. In m/s it is what agencies call delta-v margin |
| Engine health | `engines_on`, `engines_bad`, `push_pct`, `engine_pct`, `felt_push_pct`, `leak_ts` | Each engine's push in percent of what its design gives at that throttle and air pressure. Under 90 % counts as bad (our choice). `engine_pct` lists all of them, in the order of the note `engines`. The last two are the autopilot's: the push that the ship's motion shows, and fuel that disappears unburnt |
| Pointing | `off_aim_deg`, `turn_degs` | The angle between the nose and where the autopilot wants it, and how fast the ship turns |
| Load on the crew | `g_nose`, `g_belly`, `over_3g_s`, `over_4g_s` | The load along the nose and towards the heat shield, and the seconds above 3 and 4 g so far, counted at every physics step. No pass or fail: we have not read NASA's limit tables (NASA-STD-3001 Vol. 2) |
| Drift | `drift_up_m`, `drift_right_m`, `drift_ahead_m`, `will_miss_m` | Distance from the climb as planned at liftoff, at the same second. On the way down: where it will land, from its aim |

- Fuel margin, pointing, drift, `felt_push_pct` and `leak_ts` come from the autopilot, through `Shared.Seen` and `Shared.Drift`. Autopilots up to build hud-31 don't have those, so these columns are empty with them. Engine push, turning and load work with any build.
- `library/conditions.csv` keeps the worst of each for every flight. Time above 3 and 4 g is filled in for older recordings too, from their load twice a second. The rest is unknown for them.
- How good the planned climb is, tried on four flights already recorded (1 on the real Earth, 3 on Kerbin). **Accuracy:** it lets the booster go 1.5 to 2 s too early. At T+75 s on Kerbin its height is within 50 m, and the ships were 2.3 to 2.7 km behind it. Near orbit they were 10.6 to 11.7 km behind, at the right height to 10 m. **Precision:** not enough similar flights (2 of 3). **Propagated error:** not worked out. So a Kerbin flight some 11 km behind its plan is normal. The real-Earth flight was flown by an older climb program, so beyond separation it can't be compared.

`sh plugin/make.sh` tests the sums (needs Mono). `sh plugin/make.sh <KSP's Managed folder>` also builds the plugin.
`python src/flights.py <PluginData folder>` scores recorded flights afterwards, and `python src/flights.py test` tests that script.

## Accuracy, precision and propagated error, always together

The owner's rule: every prediction and every comparison carries all three. [MEASURES.md](MEASURES.md) has the definitions and formulas, `src/measures.py` has them as code, and [library/measures.csv](library/measures.csv) has all three for every comparison we have. Where there are too few flights it says so. What it shows now:

| Comparison | Accuracy | Precision | Propagated error | What it means |
|---|---|---|---|---|
| Simulator at full throttle against Flight 16, speed after 2 minutes | +517 km/h (+10.7 %) | n/a, it always gives the same answer | ± 407 km/h | within the uncertainty |
| Simulator at full throttle against Flight 16, height after 1 minute | +2.4 km (+30 %) | n/a | ± 1.0 km | a real difference |
| Simulator against KSP, fuel left in orbit of the real Earth | +6.5 t (+3.6 %) | n/a | ± 16 t | within the uncertainty |
| KSP, refuelable Starship against Flight 16, speed after 2 minutes | -154 km/h (-3.2 %) | not enough flights (1 of 3) | not worked out | not sure yet |
| KSP, tanker against Flight 16, speed after 2 minutes | -386 km/h (-8.0 %) | not enough flights (1 of 3) | not worked out | not sure yet |
| Three similar climbs from Kerbin in KSP, speed after 1 minute | no real flight to compare with | 1.7 km/h, 3 flights | not worked out | repeats are very alike |
| KSP with Principia, three refuelable Starships against Flight 16, speed after 2 minutes | -161 km/h (-3.3 %) | 1.1 km/h, 3 flights | not worked out | a real difference, repeats are very alike |
| Our sums with all worlds pulling against KSP with Principia, place after 66.8 days in low orbit | 818 km off | not enough flights (1 of 3) | not worked out | not sure yet |
| Super Heavy caught by the tower on Kerbin | 0.45 m off | not enough flights (2 of 3) | not worked out | not sure yet |

The biggest gap is repeats on the real Earth in plain KSP: two more launches of the refuelable Starship on autopilot, without cargo, would give the first precision there. With Principia there is one since 1 January 2027.

## The conditions of every flight

[library/conditions.csv](library/conditions.csv) has one row per flight with the same columns for real flights, KSP and the simulator: rocket, fuel, cargo, launch site, pilot, throttle, time warp, failures, wind, builds of our plugins, result and more. [library/columns.csv](library/columns.csv) says what each column means and its unit.

- "unknown" means it happened but nobody noted it. "n/a" means it doesn't apply. Nothing is guessed.
- A value that is there is never changed by the script, and no row is removed.
- The recorder didn't save most conditions during the flights of 31 December 2026, so those rows have gaps that can't be filled. The recorder saves them by itself since that evening, in `PluginData/notes`: the thirteen flights from 22:06 on have them. It only knows Starship's own autopilot, so burns by the docking or Moon trip autopilot count as flown by hand unless `data/known.csv` says otherwise.
- `library/recordings` has the recordings of the KSP flights in full, and `library/notes` what the recorder noted beside them. Craft names and the titles of saves are left out.
- Real flights come from Wikipedia's list of Starship launches, except speed and height, which are webcast readings. SpaceX doesn't publish fuel or weights, so they are unknown.

`python src/library.py add <PluginData folder>` takes new flights in, with their conditions. Then run `python src/measures.py`.

`python src/statspage.py <folder>` then makes the files behind the statistics web page; the page itself is `src/stats.html`.

### Flights in the game with Principia

The mod Principia lets every world pull at once. Its flights are kept apart from plain KSP: the column `gravity` in `conditions.csv` and `landings.csv` says which it was, and flights with different gravity never count as similar. The recorder's note of the other mods decides it.

- Six recordings of 1 January 2027 are in the library. The first four: three launches of the refuelable Starship on autopilot, and the first ship again from a save, set down on the Indian Ocean at 1.7 m/s. Fly home failed on all three launches, because its sums knew only the Earth's own pull, and the ships were flown by hand afterwards. None of them came back to Starbase.
- **The first catch there** is in the last two: with the corrected Fly home (build hud-34) the first ship was flown again from its save, and the second tower caught it on the first try. **Accuracy:** 0.14 m off the middle, 0.47 m/s down, 127.5 t of fuel left. **Precision:** not enough flights (1 of 3). **Propagated error:** not worked out.
- Nobody had predicted that flight: the saved predictions are for two other saves and stay untested. Our simulator, flown afterwards, came within 0.3 t of fuel and 23 s (`library/predictions/principia-fly-home-hud-34/first-catch-2027-01-02.md`).
- **The climb, accuracy:** the three launches differ from real Flight 16 by 5.6 % in speed, the same ship in plain KSP by 5.4 % (`ksp-d856b54c`, an older autopilot). **Precision, the first on the real Earth:** 1.1 km/h and 12 m after two minutes, 0.9 km/h and 2 m after one (one standard deviation, 3 flights). **Propagated error:** not worked out. So the autopilot repeats itself far more closely than it matches the real flight.
- **No booster catch:** no Super Heavy was caught live. On the second and third launch KSP stopped simulating it 92 km up, and the mod worked out the rest and put it on the tower. For the first launch nobody kept the log, so how its booster ended is unknown.
- **67 days of coasting, and two shorter coasts** (`library/coasts.csv`): how far our sums were from the ship in Principia. Nearly all of the error is along the path.

| Time in low orbit | All worlds pulling, our sums | Only the Earth's pull, as plain KSP has it |
|---|---|---|
| 34 minutes | 0.7 km | 23 km |
| 37 minutes, third launch | 0.8 km | 28 km |
| 22 hours, before the catch | 13 km | 1,133 km |
| 1.9 days, third launch | 24 km | 2,332 km |
| 4.3 days | 45 km | 4,994 km |
| 19.5 days | 219 km | 12,215 km |
| 47.5 days | 570 km | 10,089 km |
| 66.8 days | 818 km | 7,245 km |

**Accuracy:** the table. **Precision:** not enough flights (2 of 3 at about half an hour, 1 later on); several moments of one coast are not repeats. **Propagated error:** not worked out. The right column stops growing because the ship can't be further away than the other side of its orbit.

The next Fly home there is predicted, with the date: `library/predictions/principia-fly-home-hud-34`.

## Results so far

Miss is the root mean square difference in speed. Every real-Earth KSP figure rests on one flight: the three launches so far were three different ships, so there is no precision score yet. The first precision score is for the climb from Kerbin: three launches of the standard and refuelable Starship scatter by 2 km/h and 9 m after one minute, and 3 km/h and 19 m after 80 s (one standard deviation). Against the second of them the Kerbin simulator is 3.7 % off.

| What | Compared with | Speed miss | Altitude miss | Kind |
|---|---|---|---|---|
| KSP launch, real Earth | real Flight 16 | 5.2 % | 8.3 km | flown, first 30 s by hand, no cargo |
| KSP launch, real Earth, refuelable Starship | real Flight 16 | 5.4 % | 2.5 km | flown on autopilot at 95 % push, no cargo |
| KSP launch, real Earth, tanker | real Flight 16 | 11.2 % | 1.4 km | flown on autopilot at 95 % push |
| Simulator launch, real Earth | real Flight 16 | 15.6 % | 5.6 km | prediction, on its own path |
| Simulator launch, real Earth | KSP | 2.2 % | 0.3 km | given the same hand-flown start |
| Simulator launch, Kerbin | KSP | 3.4 % | 0.1 km | prediction |
| Simulator booster return, Kerbin | KSP | 7.3 % | 2.2 km | given the same separation |
| Re-entry model | real Flight 12 | 2.5 % | 1.4 km | prediction; 0.1 degrees of start angle moves it between about 1 and 6 % |
| Re-entry model | real Flight 16 | 4.0 % | 2.2 km | fitted to this flight |

### Drag on the way home: expected and actual

On 31 December 2026 three Starships flew home from orbit of the real Earth on autopilot (build hud-21) and were lost: the refuelable one hit the ground 972 km short of the tower, the tanker came down about 1,170 km short, and a crewed V4 794 km short. `python src/drag.py` compares how hard the air slowed them with what the autopilot's own drag table says at the recorded air pressure, speed and weight.

| Height | Refuelable, expected | Actual | Times | Tanker, expected | Actual | Times | V4, expected | Actual | Times |
|---|---|---|---|---|---|---|---|---|---|
| 80 km | 0.025 g | 0.059 g | 2.3 | 0.070 g | 0.16 g | 2.2 | 0.033 g | 0.070 g | 2.2 |
| 70 km | 0.11 g | 0.21 g | 1.9 | 0.23 g | 0.42 g | 1.8 | 0.14 g | 0.26 g | 1.8 |
| 60 km | 0.30 g | 0.54 g | 1.8 | 0.51 g | 0.92 g | 1.8 | 0.37 g | 0.64 g | 1.7 |
| 50 km | 0.53 g | 0.92 g | 1.7 | 0.72 g | 1.18 g | 1.6 | 0.60 g | 1.00 g | 1.7 |
| 40 km | 0.72 g | 1.07 g | 1.5 | 0.79 g | 0.94 g | 1.2 | 0.74 g | 0.99 g | 1.3 |
| 30 km | 0.78 g | 0.90 g | 1.2 | 0.98 g | 1.07 g | 1.1 | 0.79 g | 0.86 g | 1.1 |

- The table was fitted to Kerbin, where the ship comes in about three times slower. The autopilot corrects itself in flight, and its correction agrees with ours to within a few percent, but the ship had already fallen short.
- Below 25 km the tanker no longer flew belly first, because its flaps couldn't hold the nose of a nearly empty ship, so its comparison stops there.
- The V4's figures count its longer body (1.34 times V3's). Its climb isn't scored against Flight 16, which was a V3.
- Autopilot build hud-22 has corrected figures. The crewed V4 flew home with them the same evening (`ksp-a56aa998`): the air braked it 1.16 times as hard as expected at 80 km, 1.08 at 70 and 60 km, 1.05 at 50 km, 1.04 at 40 km and 1.02 at 30 km.
- **Accuracy** of hud-22's table between 70 and 50 km: 7 % too low, where the old table was 42 % too low on the same craft. **Precision:** not enough flights (1 of 3). **Propagated error:** not worked out.
- That flight reached the second tower but wasn't caught: its tail touched the arms while it waited, KSP took the contact for a landing, and the engines were cut 152 m up. The recorder noted "3 m from the target" at that moment. The ship hadn't come down yet, so `landings.csv` keeps the line but it counts as no landing miss.

### Error against real Flight 16, first two minutes

Error is ours minus real. The steady part (bias) and the changing part (scatter) combine into the total. The real numbers are webcast readings, good to about 1.2 % in speed and 1.6 % in altitude.

| | Steady | Changing | Total | Total, % | Times the uncertainty |
|---|---|---|---|---|---|
| KSP speed | +82 km/h | 64 km/h | 104 km/h | 5.2 % | 4.3 |
| KSP altitude | +6.1 km | 5.5 km | 8.3 km | 58.4 % | 36 |
| Simulator speed | +270 km/h | 155 km/h | 311 km/h | 15.6 % | 13 |
| Simulator altitude | +4.3 km | 3.5 km | 5.6 km | 39.3 % | 24 |

`python src/error.py` also gives it at 30, 60, 90 and 120 seconds.

### How sure we are (propagation of uncertainty)

`python src/uncertainty.py` moves each input by its uncertainty, runs the simulator again and adds the changes as the root of the sum of squares. 400 runs with every input drawn at random agree with it to within 4 %. The input uncertainties are our own judgement. With 44 t of cargo (our estimate for Flight 16), two minutes after liftoff:

- Simulator speed: 5,342 ± 407 km/h, real 4,825 ± 35 km/h. The error, +517 ± 409 km/h, is 1.3 times its uncertainty.
- Simulator altitude: 49.9 ± 5.1 km, real 39.8 ± 0.4 km. The error is 2.0 times its uncertainty.
- 85 % of the speed uncertainty comes from the engine push (3 %), 9 % from the booster's fuel load (55 t).
- Re-entry of Flight 12, 15 minutes in: good to 1,336 km/h either way, off by 976. A single degree of belly tilt makes 93 % of that.

### What the data suggests (`python src/improve.py`)

Suggestions only. No ship, autopilot or simulator has been changed.

- **5 % less engine push during the climb, with a limit of 2.68 g.** Fitted on Flights 13 and 14 only. On Flights 15 and 16, which the fit never saw, the typical speed miss falls from 238 and 263 to 49 and 37 km/h. On Flight 12 it falls from 500 to 231. The real engines may be as strong as ours and throttled lower.
- In the automatic simulator the same push brings the error at two minutes from +517 to -58 km/h and from +10.1 to +1.3 km.
- The owner chose to have the autopilot throttle to 95 % on the real-Earth climb. In the simulator it still reaches orbit, with about 4 t less ship fuel. It is in the autopilot since build hud-10 and flew on the real Earth twice on 31 December 2026 (the two autopilot rows above). With it, the simulator's own launch is 1.6 % off Flight 16 in speed instead of 15.6 %. The tables here still describe the simulator from before that change, because the KSP flight they are compared with flew at full power.
- **Fuel margin for a real-Earth mission:** in a 200 km orbit the simulator has 190, 146 and 99 t left with 0, 50 and 100 t of cargo, each ± 16 t. Plan on 164, 120 and 73 t. The first two automatic flights to that orbit in KSP, without cargo, arrived with 182 t (refuelable Starship) and 190 t (tanker).

### Other findings

- Real Flights 13 to 16 are within about 8 to 23 km/h of each other (one standard deviation, first two minutes). That is less than the webcast can be read to, 12 to 35 km/h. Flight 12 flew a slower climb.
- On the real flights' own paths at full power, our Starship ends up 8 to 17 % too fast. The real one probably throttles back more.
- From Flight 16's real separation, the simulator's landing burn lasts 47 s. The real one lasted 16 s.
- The tower has caught Super Heavy twice in KSP: 0.44 and 0.46 m off centre, both at 0.6 m/s. A third catch gives a precision score.
- Starship's first full flight home (2026-12-31, hud-9) came down short of the second tower, hovered at about 135 m until its fuel ran out, and crashed 330 m short at about 30 m/s. Its line in `landings.csv` was added by hand from the recording.
- Starship's next flight home, a tanker with build hud-15 on the same day, was caught by the second tower at 0.75 m/s, 2.0 m short and 1.3 m left, with 3.7 t of fuel left. The arms accept up to 2.2 m by the autopilot's own measure, which read 2.2 m.

## Scored against a range saved beforehand (`src/ranges.py`)

NASA compared Perseverance's landing on Mars with 8,001 simulated ones and looked at what fell outside ([paper](https://ntrs.nasa.gov/citations/20210024480)). `ranges.py` does the same for our flights home from orbit, on a smaller scale.

1. `python src/ranges.py predict <name>` flies `library/predictions/<name>/plan.json` 300 times in the autopilot's own simulator. It starts from the orbit in the saved game, with KSP's air as measured on earlier flights. Each flight draws its own drag, lift, engine push, fuel and waiting time.
2. It keeps a 95 % range for 24 figures: speed at ten heights, distance to go, times, hardest air, fuel, the miss. `ranges.csv` has them, `flights.csv` has every simulated flight and `made.json` the time and the sources used. It refuses to run twice for one name.
3. After the flight, `python src/ranges.py score <name> <flight id> <recording.csv> <landings.csv>` says which figures were inside, outside, or beyond every simulated flight, and adds them to `library/range_scores.csv`.

What falls outside shows which part of the model to look at. With a good model about 1 figure in 20 is outside by chance, but the figures hang together, so one wrong input can push several out at once. The spreads in `plan.json` are our own judgement.

Two checks of the scoring itself: 11 of 12 fresh simulated flights were inside on every figure, and the twelfth, with unusual drag and lift, on 13 of 24. V4's crash with the older autopilot is inside on only 8 of 22, and wrong from 60 km down.

**First prediction scored:** `v4-fly-home-hud-22`, saved 2027-01-01 00:47 UTC. The flight (`ksp-a56aa998`) lifted off at 00:50 UTC and its way home began about half an hour later. The saved game couldn't be loaded, so the ship was launched again. It came home from the same orbit within about 1 km, with the same fuel. 11 of 24 figures were inside (one flight, so this says nothing about precision).

| Part of the flight | Predicted, 95 % range | Flown | |
|---|---|---|---|
| Speed at 100, 90, 80 and 70 km | 7,246 m/s at 70 km (7,229 to 7,262) | 7,262 m/s | inside, all four |
| Speed at 60 km | 5,970 m/s (5,920 to 6,021) | 6,024 m/s | just outside |
| Speed at 40 km | 2,676 m/s (2,604 to 2,747) | 2,883 m/s | beyond all 300, as at 50, 30, 20 and 10 km |
| Hardest air | 17.6 kPa (16.4 to 18.8) | 21.9 kPa | beyond all 300 |
| Landing burn starts | 2,924 m (2,637 to 3,205) | 2,863 m | inside |
| Caught by the tower | 300 of 300 | no, lost | **missed** |
| Fuel left | 194 t (192 to 203) | 36 t, after two minutes of hovering | beyond all 300 |

- **The speeds:** KSP's air braked the ship about 10 % less than `plan.json` says, and lifted it 10 to 50 % less. Those figures came from V4's crash, where the ship flew very differently. With this flight's own air figures the same simulator gives every speed within 2 %, and the hardest air within 3 %. That run was made after the flight, so it explains the miss but isn't a prediction.
- **The catch:** the simulator can't touch the tower. V4's longer tail hung between the arms while it waited, and KSP took the contact for a landing. All 300 catches were therefore worth less than they looked.
- **Not explained:** 60 to 20 km took 380 s, not 400, and the ship was 18 km closer to the tower at 80 km. The flown air figures don't change either.

**Waiting for its flight:** `v4-fly-home-hud-32`, for the crewed V4 in the saved game, saved 2027-01-01 23:38 UTC from that build's own code. 120 of 120 were caught, with 166 to 192 t left, and pass 40 km at 2,819 to 3,042 m/s. It comes down beside the tower first, as that build does when the switch for it is on. That's `"beside": true` in `plan.json`, and builds from hud-31 need it. The simulator still can't touch the tower.

**Not flown:** `v4-fly-home-hud-26` and `v4-fly-home-hud-28`, for the same ship. Newer builds replaced both in the game before it came home. They stay as they were made.

**Second prediction scored:** `v4-empty-fly-home-hud-26`, for a V4 without crew or cargo. It was saved 2027-01-01 03:28 UTC while that ship was still climbing, and Fly home was pressed at 03:29. To be in time it had 120 simulated flights instead of 300, and its fuel was estimated from the climb: 278 t, and it had 277 t. 19 of 24 figures were inside (`ksp-50e2513e`, one flight, so again no precision).

| Part of the flight | Predicted, 95 % range | Flown | |
|---|---|---|---|
| Speed at ten heights, 100 to 10 km | 2,935 m/s at 40 km (2,824 to 3,055) | 3,002 m/s | all ten inside, at most 3.5 % off |
| Caught by the tower | 120 of 120 | yes, at 1.3 m/s | as predicted |
| Fuel left | 198.3 t (182.5 to 203.8) | 198.6 t | inside |
| Hardest air | 22.2 kPa (20.5 to 24.1) | 23.5 kPa | inside |
| Landing burn starts | 3,293 m (3,157 to 3,358) | 3,090 m | outside |
| Off centre at the catch | 0 m (0 to 0) | 0.5 m | outside: the simulator rounds to whole metres |
| Distance to go at 80 km | 3,540 km (3,534 to 3,548) | 3,522 km | beyond all 120 |
| 60 to 20 km | 375 s (369 to 384) | 360 s | beyond all 120 |
| Hardest braking | 2.08 g (2.08 to 2.10) | 2.29 g | beyond all 120 |

- **Distance at 80 km:** every simulated flight started from the same orbit. Braking from another point of that orbit moves this figure by up to 11 km, which is more than half the miss. The next plan should vary the orbit too.
- **Time and braking:** not explained. The gap builds up mostly between 40 and 25 km, where the real ship falls faster than ours. It was there on all three flights compared so far.

**Compared afterwards, not a prediction:** the V3 Tanker came home with hud-26 on 2026-12-31 (22:18 on the game PC's clock) and was caught. No range had been saved for that ship, so it isn't in `range_scores.csv`. Flown again in the simulator from its saved orbit with 40 t of fuel and the autopilot's own air figures, it was caught in 31 of 31.

- Speed is about 1 % off down to 40 km, then 5 % at 30 km and 12 % at 20 and 10 km.
- It had 13.5 t left. The simulator says 16.2 t (15.9 to 21.1). The real one paused twice above the arms, which the simulator doesn't do.
- From 60 to 20 km it took 300 s, not 320. V4's flights were 20 and 15 s quicker there too. Three flights with the same gap point to a fault in the simulator, not chance. Measured air doesn't close it, and the cause isn't found yet.

Limits: the simulator has no tower contact, no flaps that reach their stops, no heating and no wind. Only the way home from orbit is covered. Inside the range means the simulator matches KSP, not the real Starship.

## The flight library (`library`)

`library/drag` holds the expected and actual drag of the flights home that have it. Add one with `src/drag.py add`.

Keeps every flight, real, in KSP or simulated: `flights.csv` (one line each, with the plugin build), `tracks` (speed and height), `scores.csv` (error against Flight 16) and `landings.csv`. It only grows, and adding a flight twice changes nothing. The recorder notes which plugin builds flew in `PluginData/builds.csv`.

`python src/library.py aim` groups the misses by craft and autopilot build, for correcting the autopilot, and writes `out/aim.json`.

After flying, `python src/library.py add <GameData/StarshipMeasure/PluginData>` takes the new flights in. Vessel names are replaced, since the repository is public. `python src/library.py test` tests it. Real tracks are Flight Replay's readings under its [MIT licence](library/LICENSE-flight-replay.txt).

## Files

- `src/logs.py` takes flights out of KSP's log into `data`. `src/simtrace.py` runs the autopilot's own test simulator and saves what it flew. `src/simflight.py` does that for three whole flights, launch to both catches, second by second, into `library/simulated` (the replay page shows them).
- `src/measure.py` makes `out/results.json` and `results.txt` (needs numpy, scipy, Mono and Node). It also uses `starship-heat` and an older autopilot build, `starship-mod/release/hud-3`, which are not in the repository, so the re-entry rows and `uncertainty.py` can only be remade in the shared project folder.
- `src/drag.py` compares expected and actual drag from a recording and KSP's log.
- `src/error.py` works out the errors above into `out/error.json`. `src/flight16.py` writes the Flight 16 table for the plugin. `src/page.py` writes the files behind the scoreboard page, and `src/page.html` is that page.

Real figures are readings of SpaceX's webcasts by [Flight Replay](https://github.com/egnaro9/flight-replay) (Erik Hill, MIT licence). They are not SpaceX data.
