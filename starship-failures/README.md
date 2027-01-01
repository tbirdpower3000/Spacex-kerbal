# Failure practice

Switch off an engine or jam a flap in flight, and see whether the autopilot copes. For Starship and Super Heavy in KSP 1.12. Unofficial, fan-made, needs no other mods.

**State, 2026-12-31:** checked outside the game only. Not flown yet.

## In the game

A toolbar button in flight (a flame with a red bar) opens a small window. Nothing can break until its switch is on, and the switch is off again at every flight.

- **Break:** any of Starship's six engines, any flap, or one more of Super Heavy's 33 engines from the center, middle or outer ring. Press a broken engine or flap again to mend it.
- **Won't light for landing:** choose 0 to 8 of Super Heavy's 13 landing engines. They work until then and fail in the moment the landing burn lights, which ones is left to chance. The choice is kept in saves made while it is set. Mending everything or switching off clears it.
- **A flap sticks** where it is, open, or folded.
- **Surprise me:** something fails after 5 to 60 seconds of use. You aren't told what or when. An engine only fails while it burns, a flap only while falling through air.
- **Undo:** "Mend everything", or turn the switch off. Turning it on also saves the game first as "Before failure practice" (Alt+F9), unless KSP forbids saving at that moment. That save is written over each time.
- What is broken stays broken in saves made while it is. Loading an older save brings the ship back as it was then.
- When the flight ends, a message says whether the ship was caught, came down in one piece, broke up or was destroyed.

Nothing is destroyed or added. A dead engine gets no fuel, its neighbors keep the push they had, and a stuck flap stops steering. Starship's autopilot sees a dead engine, because it reads each one's thrust. Super Heavy's 33 engines are one part, so its autopilot has to count the working ones. It does so from build hud-17. Older builds don't notice.

## What the autopilot survives, in our simulator

Return flights to the tower on Kerbin and the real Earth. Each count is a different failure, one flight each, in still air and with perfect readings, so read them as a guide and not as odds. "Before" is build hud-14, which didn't know about broken booster engines. "Now" is build hud-19 and later, last run again with hud-26, which has the changes from `src/suggested.patch` and lands Starship on three engines when it can. Steering that cancels a crooked push was also suggested and is not in it. Not flown in KSP.

| Failures tried | Before | Now |
|---|---|---|
| Starship's return: 22 failures, both worlds, light and heavy (88 flights) | 80 survive | 82 |
| Super Heavy's return: 11 failures, both worlds (22 flights) | 4 survive | 21 |
| Climb to orbit: 7 failures, both worlds (14 flights) | 12 survive | 12 |

- **One dead engine on Starship:** always caught. With a center engine dead it often hovers a meter or two off center.
- **Two of three center engines dead, in the landing burn or before the flip:** caught, except heavy (209 t of fuel) on Kerbin.
- **Jammed flaps:** caught, except when a heavy ship (209 t of fuel) has a rear flap stuck folded (3 of 4 flights lost) or, on the real Earth, a front flap stuck open from entry (1 lost). A ship with a rear flap stuck folded also turns far off its heat shield, and we don't simulate the heat of that.
- **Super Heavy, one or two of the three center engines dead:** always caught. On Kerbin little fuel is left when they die at separation, 2 t in the worst flight. Before, one dead center engine lost it in 6 of 8 flights.
- **Super Heavy, ring of ten:** one dead, or three dead from separation, is caught. Three dying at the landing burn is caught on the real Earth, but not on Kerbin, where it comes down below the arms.
- **Climb:** Kerbin reaches orbit even with 6 of 33 engines out from T+20 s. On the real Earth, 1 out is fine, and 3 or 6 out is not, with 20 t of cargo.

These results rest on our own model of the ship (`ShipBody.cs`: a stiff body, six separate engines, four flaps). Weights and thrust are the mod's. The air's push on the flaps is estimated.

## Files

- `src/Rules.cs`: what is broken, when a surprise comes, how it ended. `Breaker.cs`: breaks and mends KSP parts. `Records.cs`: keeps it in the save. `Practice.cs`: button and window.
- `landings/`: the test with landing engines that don't light: how to fly it, and the prediction made before the first flight.
- `src/Flights.cs`, `ShipFlight.cs`, `BoosterFlight.cs`, `ClimbFlight.cs`, `ShipBody.cs`, `Fault.cs`, `Worlds.cs`: the practice flights outside the game. They fly the autopilot's own source, unchanged.
- `sh src/check.sh`: the rules and 8 flights, half a minute. `full`: all 132. `fixes`: all 132 with the suggested changes.
- `sh src/make_plugin.sh <copy of KSP_x64_Data/Managed>`: builds the plugin.
- It finds parts by name (`StarshipV3.raptorSl`, `raptorVac`, `boostCluster`) and flaps by `ModuleStarshipFlap`. Renaming those breaks it.
- In `KSP.log`, look for `[StarshipFailures]`. To uninstall, mend everything first, then delete `GameData/StarshipFailures`. A flap left stuck in a save keeps its steering off until you turn "Flap steering" back on.
