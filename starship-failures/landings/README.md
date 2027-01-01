# 18 booster landings with engines that don't light

On real Starship flights some of Super Heavy's 13 landing engines have failed to light. This test asks KSP whether lighting them earlier helps. The normal landing burn counts on all 13. The higher one, a switch in the booster's menu from autopilot build hud-29 on, counts on 9 and starts about twice as high.

**State, 2027-01-01:** predicted, not flown. hud-29 isn't in this repository yet. The prediction holds for hud-29, hud-30, and hud-31 with "Tower: straight in": all 1,200 simulated landings, flown again with hud-31, came out identical.

## Prediction

Made 2027-01-01 03:59 UTC, before any of these flights, and never changed afterwards. KSP with the real Earth, no wind, Starship V3, 200 simulated landings each. Full figures: `prediction.json`, every landing: `flights.csv`.

| Engines that don't light | Landing burn | Caught of 200 | So of 3 landings in KSP |
|---|---|---|---|
| 0 | normal | 200 | 3.0 |
| 3 | normal | 138 | 2.1 |
| 5 | normal | 0 | 0.0 |
| 0 | higher | 200 | 3.0 |
| 3 | higher | 200 | 3.0 |
| 5 | higher | 189 | 2.8 |

| When caught (middle, 95 % range) | Normal, all lit | Higher, all lit | Higher, 5 dead |
|---|---|---|---|
| Fuel kept at separation, t | 540 (528 to 552) | 561 (550 to 574) | 561 (550 to 574) |
| Landing burn lights, km above the arms | 4.5 (1.9 to 8.4) | 9.2 (4.1 to 15.0) | 9.1 (4.1 to 15.1) |
| Landing burn, s | 29 (25 to 35) | 38 (32 to 45) | 45 (33 to 64) |
| Fuel left, t | 75 (45 to 105) | 72 (40 to 105) | 64 (24 to 102) |

- **Accuracy:** not known until flown. Error will be predicted minus flown.
- **Precision:** the spread of the 3 landings of each kind. All landings of one kind start from the same save, so it shows only which engines fail, not a new launch each time.
- **Propagated error:** fuel left is good to 17 to 20 t (one standard deviation). Air drag makes up 14 to 16 t of it, the air's sideways push 6 to 7 t, and with dead engines mostly which ones they are, 8 to 9 t. We took drag as known to 25 %, which is our judgement.

Left out: the steering's own swing in KSP, heating, and touching the tower other than by simple shapes. A simpler simulator, without errors in drag, gives the normal burn with 3 dead a better chance (29 of 30), so that row is the least certain. KSP's booster has never been caught live on the real Earth, so the landings with all engines are the check on everything else.

With wind and sensor errors, as in reality, 200 landings each gave with the normal burn 193, 80 and 0 caught (0, 3, 5 dead), and with the higher one 194, 181 and 172.

## How to fly it

Two launches in the real-Earth game, each giving 9 landings.

1. In the assembly building, load the V3 stack. Right-click Super Heavy's engines and set "Landing burn" to Normal (first launch) or Higher (second).
2. Launch from Starbase with Starship on autopilot. At separation press "Ride Super Heavy". From build hud-31 on, set the switch on the HUD to "Tower: straight in" before the landing burn and leave it there: the prediction is for that way. With "beside first" the booster often lands on the ground on purpose when engines are dead, which is another test.
3. On the way down, when it is 30 to 35 km up and the HUD says "Falling, steering with the grid fins", press F5. Not earlier: loaded above the air, the autopilot would start its burn back again.
4. Fly the landing, all engines working. Hold F9 to load again, 3 landings in all.
5. Load again, press Esc to pause, open the failure window (flame with a red bar), switch it on, and set "Won't light for landing" to 3. Go on. Repeat for 3 landings, then 3 more with 5. Set the number again after every load.
6. Touch nothing else, and keep time at normal speed.

If a landing with all engines working is lost, stop there: then something else is wrong, and the rest would tell us nothing.

Results are in `KSP.log`: `[StarshipFailures] 5 of 13 landing engines didn't light at ...`, and the autopilot's `CAUGHT`. The flight recorder keeps each landing.
