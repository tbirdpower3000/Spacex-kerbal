# Autopilot and HUD for Starship and Super Heavy

Launch from Starbase and the tower catches the booster. Launch from anywhere else and it lands on its engines where it took off. Unofficial, fan-made, needs no other mods.

## Files
- `Core.cs`: the guidance. Plain maths, no KSP, shared by the game and the test simulator.
- KSP side of Super Heavy: `BoosterReturn.cs` (the part's menu, start and end), `BoosterFlight.cs` (reading and steering), `BoosterAway.cs` (the flight worked out while KSP doesn't simulate it), `ShipCatch.cs` (the arms and Starship), `Records.cs` (flight log), `Autopilot.cs` (towers, grid fins, shared helpers).
- `FlightComputer.cs`: Starship's onboard systems: looks ahead with the real mass, speed, path and fuel, and changes the plan. It uses `Navigator.cs` (are the readings possible), `Health.cs` (engines, leaks), `DragWatch.cs` (expected against actual drag) and `Background.cs` (other processor cores). `Frame.cs`: rotation tensors. `Inertia.cs`: the ship's inertia tensor. `Globe.cs`: spherical coordinates. `Vehicle.cs` reads all this from KSP. Compared with real vehicles in `flight-standard/SPACECRAFT.md`.
- `Guard.cs`: checks every reading before the guidance uses it and every order before the engines get it. A bad one is refused and logged, the last good order is held for up to 0.5 s, then the engines are cut until readings are good; below 100 m it only holds. Since build hud-24 an error inside the guidance itself is handled the same way, and the panel says so. Not yet seen at work in KSP. The rules for this code are in `flight-standard/README.md`.
- `Depart.cs`, `Neighbors.cs`: Fly home with another ship close by. `Balance.cs`, `Tanks.cs`: pumping fuel so the flaps can hold Starship in the fall.
- `Climb.cs`, `Ship.cs`: Starship's guidance: climb, orbit, heat shield first, belly flop, flip, landing burn. The HUD shows it, or the autopilot follows it.
- `Home.cs`: Starship's flight back to Starbase from orbit: when to brake, how hard, and steering all the way down.
- `Panel.cs`: how the HUD looks. `Hud.cs`, `HudText.cs`, `HudDraw.cs`: the HUD in KSP. `ShipPilot.cs`, `ShipHome.cs`, `ShipHands.cs`: Starship's autopilot in KSP. `Links.cs`: other plugins. `Preview.cs`: draws the HUD to a web page without KSP.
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
- Higher landing burn (build 29), a switch in the booster's menu, off by default: plans the landing burn on 9 of the 13 engines, so it lights higher up and still stops when up to 5 of them don't light. Once lit it counts what works and plans with that. It keeps about 25 t more fuel for the way home, so set it before launch. Simulated with wind on the real Earth, 200 landings each: with 5 dead 172 caught, none without the switch; with 3 dead 181 against 80; with all working 194 against 193. Kerbin, 100 each: 90 against 0, 100 against 3, 100 against 100. Not flown in KSP.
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
- Second live Fly home (2026-12-31, hud-15, Kerbin, Tanker, 62 t of fuel at the start): CAUGHT by the second tower at 0.9 m/s, 2.2 m off centre, nothing lost, but with only 3.7 t left. All six engines were lit for the whole landing. Near the ground a vacuum engine burns as much as a sea-level one for a third of the push, and our simulator didn't know that.
- Build 18: Starship lands on the three sea-level engines when they push more than 1.5 times its weight. A heavier ship starts on six and drops to three once three can finish. The simulator now counts each engine's own fuel. In it the same Tanker lands with 7 t left, and the old guidance runs dry. The fuel the HUD asks for grew for heavy ships (Kerbin, 50 t of cargo, into the arms: 74 to 91 t before the button's factor of 1.2). With exactly that much, all eight cases tried on Kerbin landed with 7 to 21 t left. Simulated only, not flown yet.
- Build 19: Super Heavy's catch in wind, from the 1,000-flight study in `starship-catch`: near the end of the burn it leans at most 12 degrees, it waits by the arms until it has stopped drifting, and it corrects a steady wind and a steady error in sinking speed. In that study's simulator 983 of 1,000 real-Earth flights with wind are caught, 890 before (its guidance was build 13 plus these changes). The wind correction only builds up while the booster drifts at less than 1 m/s: without that limit it overshot and used 10 t more in still air. KSP itself has no wind. Simulated only, not flown yet.
- Build 20: the panel knows the building hub (`StationBuild.hub`) as a station, so it doesn't offer Fly home there, and the fuel bar counts the cargo Starship's tank and nose (`StationBuild.cargoTank`, `StationBuild.cargoNose`). Guidance unchanged. Not seen in KSP yet.
- Build 21: flies [Starship V4](../../../starship-v4/README.md) too. It reads V4's parts as V3's, scales the air's force and drag by 1.34 for the longer ship, counts nine engines in three sets, climbs at 40 degrees or steeper on the real Earth so the booster can get back, and takes each engine's swing from the part. One change is for V3 too: the landing engines are picked by gravity on the ground, and three stay chosen while falling unless they are too weak. All V3 tests pass. Simulated only, not flown yet.
- Build 22, after two Starships came down 1,000 km short on the real Earth:
  - Drag: KSP brakes 1.4 to 1.6 times harder above Mach 10 and up to 3 times harder in very thin air (`DRAG_MULTIPLIER`, `DRAG_PSEUDOREYNOLDS` in its Physics.cfg). `Home.Fast` and `Home.Thin` now count that. `Sim.cs` flies in KSP's own curves; `AIR=0` gives the old air. Fuel aboard made no difference: 25 to 650 t are caught in the simulator.
  - Height is the measured distance to the ground, for both ships. The arms count only within 5 km of a tower that will catch it. A ship that can't get there lands softly where it comes down: Starship when it falls flat too far off, Super Heavy when the engines are due and it is over 1 km off, or can't afford to hover across.
  - `Flight.prop` was never filled in by the game, so Starship always believed it had no fuel: it never waited for the arms and gave up any crossing over 60 m.
  - Fly home waits for other ships (`Depart.cs`, `Neighbors.cs`): StarshipRefuel's `Docking.Away` backs it off first, and the braking burn is held if it would pass within 50 m. Without that plugin, or with one before refuel-17, it refuses within 60 m.
  - Balance (`Balance.cs`, `Tanks.cs`): the Tanker's flaps were at 95 % of their travel holding its nose up, then the change to falling flat asked for 15 degrees at once. Now the fuel is pumped down to the main tank, the wanted direction turns at 5 degrees a second at most, and thrusters come on only when the nose strays 10 degrees. Fitted to two falls; the simulator's ship can't tip over.
  - Fly home accepts passes a little further to the side (68 % of what it can steer, before 60 %).
  - Not seen in KSP yet.
- Build 24, the systems of a real spacecraft:
  - After separation Starship looks ahead about once a second with its real mass, speed, path and fuel. If the planned orbit won't leave the fuel to land it takes a lower one, and if orbit is out of reach it gets light enough and lands on its engines.
  - The panel shows mass, path angle, heading, and expected against actual drag. Over 30 % apart it turns orange. The recorder saves the drag.
  - Fly home aims 250 m beside the tower until the ship falls flat below 480 m/s, then at the tower. It no longer skips the pass it waited for: in simulation the average wait on the real Earth falls from 23 to 12 hours. It plans with 8 % more drag and 15 % less lift than expected, because coming up short is worse than having height to spare.
  - A ship that comes in on the tower's side stays above the tower's top until it is past it. In the simulator two V4 flights would have brushed the tower without this.
  - Starship goes to the bare ground beside the towers if a landing engine is out, its readings are bad or it leaks.
  - Super Heavy still aims at the tower from its boostback burn on. Only Starship's way home is in stages.
  - Several cores do not raise the frame rate: the autopilots took under 1 ms of most steps before.
  - The files that talk to KSP were split. Simulated only, not flown yet.
- Build 25, a lower path home for Super Heavy:
  - After a steep climb, the normal case, the boostback burn points slightly down instead of slightly up. V3 on the real Earth then turns at 90 km instead of 116 km, as on Flight 16, and falls at 1,227 m/s at most instead of 1,356. In our simulator that is 26 % less peak heating, and Starship loses at most 3 t of fuel.
  - After a flat climb it still points up. Pointing down there used up the fuel or never got home.
  - The owner chose to leave the moment of release as it was. Letting go 4 or 7 s earlier would lower the air's push by 11 or 21 %, and cost Starship about 12 or 21 t.
  - Simulated only, not flown yet.
- Build 26, after a Starship V4 came home from orbit to 9 m of its aim on the real Earth, hovered over two minutes at the tower and was lost there. It holds build 25 too:
  - It waits above the arms with its whole tail clear of them. Build 22 waited at V3's height, where V4's tail, 18 m longer, already hung between the arms and hit them.
  - Starship now also steers the point that the swivelling engines don't shove (`pivot`), as the booster does. Before, V4 swung by up to 19 degrees in flight and 18 in our simulator. Now it is under 1 degree over the arms.
  - If the arms haven't taken it after 9 s, or it can't settle above them for 60 s, it goes out between them and lands on the ground 80 m in front of the tower. That costs about 23 s of hovering. With too little fuel for that it stays.
  - Touching an arm high up no longer counts as a landing, so the engines stay on, and the arms go on looking for the ship.
  - Landing burns of both ships run at normal time speed. The lost flight ran at four times the speed, in steps four times as long.
  - The height above the ground is counted from the ship's foot. KSP gives it from the nose part, so it was 20 to 30 m too much, and a landing on the ground would have been too fast.
  - Super Heavy's landing burn is shorter: it uses the engines' push more fully.
  - `flight-standard/src/Hover.cs` flies the last 700 m with the real steering law and solid arms: V3 and V4, normal and fast physics. Simulated only, not flown yet.
- Build 27, a gentler and lower climb for Starship on the real Earth, the owner's choice:
  - Starship's own burn stays under 4 g (before: 5.6 g for V3, 6.6 g for V4) and stops the engines at 160 km, 20 km above the air, as on real Flights 13 to 16. The ship coasts up to 203 km and makes the orbit round there with about 13 m/s. The climb ends about 51 minutes after liftoff instead of 8.
  - It saves 5 to 14 t of fuel in simulation. If the last burn doesn't come, the ship stays in the safe, uneven orbit it has.
  - Kerbin is unchanged. So are the first stage and the moment Super Heavy lets go.
  - The launch window for meeting a ship waits for the round orbit, so it needs refuel-19. Simulated only, not flown yet.
- Build 28, after the first catch on the real Earth (build 26, V3 Tanker, 13.5 t left). It had stopped twice above the arms and climbed back 14 m in between:
  - Once it has started down between the arms it only stops again when it is more than 2.5 m off, and while waiting it no longer climbs back up if it is high enough already.
  - It comes in 12 m on the open side of the tower instead of 8, so it is less often held up above the tower's top.
  - It waits until the foot is over the gap too, not only the top: a lean of 3 degrees swings a V4's foot 2 m.
  - In simulation that leaves V4's tail 0.7 m of room instead of almost none. It saves V3 about 1 t with little fuel aboard and 3 t with much; V4 uses about what it did. Not flown yet.
  - Fly home asks for about 4 t more for a catch: it had said 19 t, and the flight used 26.5 t.
  - The panel shows the same speed as KSP, over the ground or round the planet, and says which.
  - After a catch the log no longer says that somebody took over.
- Build 29, the climb to orbit for the Moon lander and the depot, V3 and V4, asked for by the owner:
  - On Super Heavy they get Starship's climb, with separation and the booster's return, on Kerbin and the real Earth. Until now only a crewed or cargo Starship was recognized.
  - They have no flaps or heat shield, so they never turn back to land: with an engine or fuel problem they make the best orbit they can, and no fuel is kept for a landing. There is no Fly home button, and the panel says why.
  - Once in orbit the panel makes room for the Moon trip, the Moon landing or the docking. Lifting off from the Moon is not part of it.
  - Found by name: the engine section is called "Starship", then ".lander" or ".depot", with "Engine" in it. V4 by "V4" in the name or by more than three vacuum Raptors.
  - Also in this build: the higher landing burn for dead engines, see above. Simulated only, not flown yet.
- Build 30: near another ship KSP's nav ball can switch to "Target", the speed between the two. The panel still showed the speed over the ground then, thousands of m/s against a few. It now shows the nav ball's own speed in all three settings and names it. The steering never used this number.
- Not yet proven in KSP: the hud-11 landing burn, Starship's soft landing on autopilot, and flying the booster by hand. Our simulator says nothing about how the flaps balance the ship in KSP.
