# Autopilot and HUD for Starship and Super Heavy

Launch from Starbase and the tower catches the booster. Launch from anywhere else and it lands on its engines where it took off. Unofficial, fan-made, needs no other mods.

## Files
- `Core.cs`: the guidance. Plain maths, no KSP, shared by the game and the test simulator.
- `Autopilot.cs`: the KSP side of Super Heavy: engines, grid fins, catch arms, saving.
- `Guard.cs`: checks every reading before the guidance uses it and every order before the engines get it. A bad one is refused and logged, the last good order is held for up to 0.5 s, then the engines are cut until readings are good; below 100 m it only holds. Not yet seen at work in KSP. The rules for this code are in `flight-standard/README.md`.
- `Climb.cs`, `Ship.cs`: Starship's guidance: climb, orbit, heat shield first, belly flop, flip, landing burn. The HUD shows it, or the autopilot follows it.
- `Home.cs`: Starship's flight back to Starbase from orbit: when to brake, how hard, and steering all the way down.
- `Panel.cs`: how the HUD looks. `Hud.cs`: the HUD in KSP and Starship's autopilot. `Preview.cs`: draws the HUD to a web page without KSP.
- `Sim.cs`: test flights. `sh make.sh <copy of KSP_x64_Data/Managed>` flies them all, then builds the plugin. Then run `python ../kspparts.py`.
- Flight log in the game: `GameData/StarshipV3/PluginData/booster-flight.csv` (twice a second). KSP.log lines start with `[StarshipAutopilot]`.
- To undo: put back the same five part/patch files from `release/flaps-1` and delete `Plugins/StarshipAutopilot.dll`.

## Two switches
- Each ship has Autopilot or Manual on the HUD, changeable in flight. Starship starts on Manual, Super Heavy on Autopilot.
- Starship: pressing any turning or throttle key hands it back. The autopilot flies the climb (and separates), and on the way down holds heat shield first, flips and lands where it falls.
- Fly home, a button in orbit on both: it checks fuel and weight, waits for Starbase to pass close enough (up to about a day), brakes, steers belly first by leaning around the direction of travel, and comes down between the catch arms. It takes the first tower if nothing is on it or on its way there, then the second (`Starbase2`), then the bare ground 270 m from the first. Skip ahead warps time to the braking burn. It learns the ship's real drag and lift on the way down.
- Starship's catch: `ModuleShipCatch` on the engine section (added by `../kspparts.py`) watches whoever is flying, so it works by hand too. The arms close when the ship is over the middle, under 25 m up, and take it just under the forward flaps at up to 4 m/s, 9 degrees and 2.2 m off centre. The layout and arm names must be the same on every tower.
- Auto time warp, a switch at the bottom left of the HUD, off at first and remembered: while Starship's autopilot flies, it speeds up time in long waits above the air (the coast before the last burn, waiting for the braking burn, falling to the air) and is back at normal speed 45-95 s before anything happens. It warps once for each wait; stop it with KSP's keys and that wait is yours. It waits until Super Heavy is home, because KSP stops simulating it in time warp. `Hud.AutoWarp` tells other plugins the setting.
- A vessel in orbit with a space station part (a name starting `WheelStation.`) is left alone: no Starship panel, no Fly home, also while a Starship is docked to it. On the way up it is flown as cargo.
- On the real Earth the autopilot climbs the first stage at 95 % throttle, because at full power our climb ran ahead of the real flights (why: `starship-measure/README.md`). By hand, on the ship's own burn and on Kerbin nothing changes.
- Super Heavy by hand: at separation press Fly Super Heavy. The game is saved there first, and Back to ship returns to that moment with the booster's result kept. The arms still close and catch. Left alone, the autopilot flies it even on Manual, because KSP flies one craft at a time.
- On the dial, pull the nose towards the dot. The mark beside it is the throttle to aim for.
- Separation is by hand unless Starship is on autopilot, or "Separate when it's time" is on in the booster's menu.
- Broken engines (build 17): Super Heavy counts every step how many nozzles of each engine set still push, and plans its burns with what is left. Starship lights all six engines when the center three no longer hold it up, and corrects a steady sideways error while settling. Tested with starship-failures' flights (perfect readings, still air): booster 21 of 24 caught, 6 before; Starship 86 of 92, 84 before; none got worse. Still lost: 3 of the ring of ten dying at the landing burn, 2 dead center engines from separation on Kerbin, a rear flap stuck folded with a heavy ship.
- Launch window (build 15): on the pad with a ship in orbit as target, the HUD counts down to the best moment, worked out by StarshipRefuel. "Wait for the window" makes the autopilot lift off by itself then, "Skip ahead" warps to 30 s before, "Lift off now" ignores it. The climb follows the target's plane and steers out the sideways drift from the planet's turning. Without StarshipRefuel or a target nothing changes: it climbs due east. Test: `mono sim.exe plane`, tilted 10 and 40 degrees either way on both planets, ends within 0.25 degrees.
- Room after separation (build 14): on autopilot Starship burns flat out, straight ahead, until it has gained 45 m/s, however high its path already is. Super Heavy waits for 60 m of room before it turns, at most 15 s because waiting costs fuel. Flown by hand, Starship has to light its own engines: if it just drifts, the booster still turns after 15 s and can touch it. Before this, a heavy ship whose path was already high enough coasted right in front of the booster and was knocked (Refuelable, 631 t, 2026-12-31). Test: `mono sim.exe apart`, ships of 160 to 1,700 t on both planets; the old code fails 15 of its 20 cases.
- The HUD can be dragged; the place is kept in `PluginData/hud.txt`.

## What follows the real flights
- Order of events and engine counts: flip, 13-engine boostback ending on 3, tail-first fall on the grid fins, landing burn on 13 then 3, catch between the arms. Sources: https://en.wikipedia.org/wiki/Starship_flight_test_5 and https://www.nasaspaceflight.com/2024/10/spacex-aces-flight-5-flight-6/

## What is our estimate
- The steering rules themselves. SpaceX has not published its guidance.
- Grid fin force, catch pin height, arm speed, reaction wheels standing in for the cold gas thrusters.
- Fuel kept for the way back: about 380-435 t on Kerbin and 475-530 t on the real Earth in simulated launches. The booster works out the figure during each climb and separates when it is reached.
- Simulated landing burns last 45-68 s, against about 24 s on Flight 5, and use part throttle: gentler than the real one.

## Fins and arms
- The grid fins stay open the whole flight, like the real ones (https://www.teslarati.com/spacex-starship-new-simplicity-extremes/). A button and three actions fold and open them by hand: hinge 0.4 m outside the hull, folded tip at 69.2 m, just under the truss at 69.3 m.
- The arms take a booster moving at up to 4 m/s, leaning up to 9 degrees and up to 2.2 m off centre, then bring it to rest in about 7 s, sinking up to 0.6 m (`Damper` in Core.cs). Our numbers: we found no published ones.
- Turning by swinging the engines also shoves the booster sideways the wrong way. The first game flight swayed in a circle because of this. The guidance now steers the point that doesn't feel the shove (`pivot`).

## Limits
- KSP simulates only craft near the one being watched. Past 55 km the same guidance finishes the flight as a calculation, and the booster appears on the tower at its arrival time.
- Game flight 4, 2026-12-31 (HUD build 3): Starship's autopilot flew the climb and separated, the booster flew all the way back and was CAUGHT live by the arms at 0.6 m/s with 40 t of fuel left, and Starship's autopilot finished the climb to orbit. After separation Starship tumbled: it turned level while there was still thin air, with only its wheels to steer. The next build waits until the air is gone.
- Fly home in our simulator: 28 of 28 returns caught by the arms and 28 of 28 landed on the ground spot, on Kerbin and the real Earth, with 60 to 209 t of fuel, drag 15-25 % off, lift 25 % under to 50 % over, and the tail-first side force 30 % off. The simulator turns the ship as one stiff body and leaves out how the flaps balance it.
- First live Fly home (2026-12-31, hud-9, Kerbin, 209 t of fuel): orbit, second tower chosen, braking and entry were on target down to 5 km. Then the landing burn came down 1.4 km short, the ship crept to within 311 m of the tower, ran dry at about 130 m and hit the ground at 29.5 m/s. Cause: tail first at speed, the air pushes a leaning ship back harder than its engines push it forward (about 330 sin 2b + 80 sin b m2 of side force, b the lean from tail first), and our simulator had almost none of that. Measured from that flight's recording and used since hud-11, in both the guidance and the simulator.
- Since hud-11 the flip and the landing burn are flown ahead in the maths (`Burner.Carry`), the ship leans the other way while the air is stronger than the engines, it crosses to a tower at up to 25 m/s instead of 6, and if the fuel won't reach the tower it lands on the ground where it is.
- Not yet proven in KSP: the hud-11 landing burn, Starship's catch, Starship's soft landing on autopilot, and flying the booster by hand. Our simulator says nothing about how the flaps balance the ship in KSP.
