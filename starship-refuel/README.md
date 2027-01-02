# Starship tanker, depot and refueling ports for KSP

Unofficial, fan-made, our own models. Needs the StarshipV3 parts, including the steering thrusters (starship-mod/release/rcs-2 or later) and the heat shield.

**State:** the parts load in KSP without errors. Docking, automatic docking and fuel transfer are checked outside the game only.

## Install (KSP closed)
- `out/GameData/StarshipRefuel` goes into `GameData`.
- `out/crafts/*.craft` go into a save's `Ships/VAB`; `out/thumbs/*.png` go into KSP's `thumbs` folder as `<save>_VAB_<name>.png`.
- Real Earth: `out/crafts-real-earth/*.craft`. The stats switch by themselves when Module Manager and Real Solar System are installed.
- Undo: delete `GameData/StarshipRefuel` and the three craft files. Ships in flight that use these parts would be lost.

## Use
1. Launch the Depot, then the Tanker, round the same world, both in a stable orbit clear of the air.
2. Fly the ship that should move. Press "Dock with ..." on the HUD, or "Dock automatically" in a refueling port's right-click menu. It takes the ship you set as target, or else the nearest one with a free port that fits. See "Automatic docking" below.
   By hand: set the other ship's port as target, "Control from here" on yours, RCS and SAS on. The port's menu shows the gap, sideways miss, tilt and whether the noses point the same way (needed: within 8 degrees). Touch at under 0.3 m/s.
3. In the "Refueling" window that opens when two ships are docked, press "Send ... t to ..." (`FuelPanel.cs`). The same button is on the tanker's port: "Send fuel through this port". It settles the liquid, pumps, and stops by itself. "Keep for own use" is the landing fuel left in the main tank, 55 t on Kerbin and 28 t on the real Earth unless you change it. The 12 t in the nose come on top. An empty Starship needs about 65 t in all on Kerbin to be caught by the tower, a loaded one more. The window also has "Undock"; KSP itself shows that on only one of the two ports.
4. Depot to ship works the same, from the depot's probe port on its other side.
Fast time warp works while the fuel settles and flows, up to 100x (`RailsPush.cs`). Physical time warp (Alt + .) works too; there the thrusters really fire and KSP moves the ships.

What is simplified in fast warp: KSP switches thrusters off there. The plugin still counts the settling push and burns the thrusters' fuel for it, but it leaves the orbit exactly as it is. In reality that push, 0.0001 g for the whole transfer, would shift the orbit a little. Left out is at most 1.6 m/s for 100 t and 2.3 m/s for 200 t, at 150 kg/s. That would move the low and high points by up to about 1 km in low Kerbin orbit and 5 to 6 km in low Earth orbit, depending on which way the ships point. The log line at the end of a transfer gives the figure for that transfer. At normal speed and in physical warp nothing is left out. (Up to refuel-17 the plugin changed the orbit by that amount itself.)
"Settling rules: Off" skips settling and moves fuel 20 times faster, for quick tests.

## Launch windows
- On the pad of a world with air, with a ship in orbit set as target (or else the nearest one whose port fits), a refueling port's right-click menu and the HUD show when to launch, e.g. "Launch in 12 min for Starship V3 Refuelable", the heading, and "Skip to the launch window", which warps to 30 s before.
- `Launch.cs` weighs three things: the pad passing under the other ship's orbit, the other ship being the right distance ahead when the climb ends, and the wait (25 minutes count as 1 m/s of fuel). It aims to arrive about 15 km behind.
- How far the ship falls behind during the climb: 27.5 degrees on Kerbin, measured in two recorded autopilot flights (27.2 and 28.0); 17.9 degrees on the real Earth, from the autopilot's simulator only (19 before hud-27's lower climb). The plugin measures each later climb and adjusts (`PluginData/climbs.txt`).
- Check (`LaunchSim.cs`): 90 of 90 met the other ship. Kerbin: about 125 m/s after a window, about 500 m/s after launching due east at a random time.
- In KSP (2026-12-31, Kerbin): lifted off 2 s before the window and reached orbit 241 km from the target, on a plan of 10 m/s to meet it. Lag measured: 27.2 degrees.

## Automatic docking
- From another orbit (`Meet.cs`): matches the orbit's tilt, waits for the right moment, burns onto a transfer orbit (Lambert's problem, the same sum real missions solve), makes a small correction, brakes 500 m short of the other ship, on the side it comes from, so the path never leads through it. For a big station it stops further out. With the HUD's "Auto time warp" switch on (or without the HUD) it skips the wait with KSP's own time warp. With it off, warp by hand or press "Skip the wait" in the port's menu; it slows the warp down before each burn. The other ship is never moved.
- Close in (`Dock.cs`): goes round the other ship at a safe distance, stops 30 m out in front of the port, lines up, comes in slower and slower, touches at about 0.08 m/s. If it drifts out of line it backs off and tries again.
- It also docks crew ports: the Moon lander's nose to the port on the side of the [crewed Starship's](../starship-crew/README.md) cabin. It opens the lander's nose cap first. Only our own ships' crew ports are offered. 300 of 300 random dockings of that pair worked in `DockSim.cs` (`mono DockSim.exe 300 1 crew`), and 300 of 300 with a third ship already docked (`both`). Not flown yet.
- Fuel only goes through refueling ports: a ship docked at a crew port keeps its own. The settling push leaves out thrusters that would turn the ships, so it stays centred with three ships docked.
- The tanker's upper rods stay in beside a crew cabin, which has windows where their sockets would be.
- Everything is done with the main engines and the steering thrusters, which burn fuel, and the reaction wheels, which turn the ship. No orbit or position is ever set. The ports' own magnets are turned nearly off meanwhile.
- Docking burns on one set of main engines and switches them off for the last stretch. When it ends, however it ends, every engine is put back as it was before (`Engines.cs`, since refuel-20), at zero throttle. Before that they all stayed off, and the throttle did nothing until each was switched on by hand (seen on the Tanker, 2027-01-01). Checked outside the game only (`EnginesSim.cs`).
- Any flight key (turning, sliding, throttle) hands the ship back at once with SAS on. "Stop docking" does the same.
- Time warp is held while it burns, corrects or docks, because fast warp carries the ship along its orbit without thrust. If it still ends up far off it plans again, and it stops by itself if it uses clearly more fuel than planned.
- A freshly launched ship's port used to catch nothing until the game was saved and loaded once, because our craft files don't list the ports' settings. The plugin now fills those in when the ship loads.
- It refuses when the fuel above "Keep for own use" isn't enough, and drops nothing: separate the booster first.
- In simulation (`DockSim.cs`, `MeetSim.cs`): 300 of 300 random dockings worked. With the current `Meet.cs`, 160 of 160 random meetings worked, and 80 of 80 with five or eight careless time jumps each; none used more than 60 m/s over its plan. The check also fails a flight that comes closer than the two ships' reach: 60 m for two Starships, 360 m for a Starship at the 440 m wheel station. Versions up to refuel-13 could pass closer than that (refuel-13: 4 of 40 within 60 m). The simulation has KSP's thruster rules and gravity but not its joints, collisions or time steps. First KSP flight (2026-12-31): plane, transfer burn and first correction worked; time warp during the next correction carried it past the braking point and it burned its fuel chasing. Fixed since.
- Second KSP flight (2026-12-31, version refuel-11): meeting, lining up, approach and touch all worked by themselves, 13 minutes from orbit to contact with time warp. The ports did not catch until the flight was left and reopened. The cause is fixed (see above), but the fix hasn't been flown yet.

## With Principia: the real pull of the Earth
For a separate copy of the game with the mod [Principia](https://github.com/mockingbirdnest/Principia). In plain KSP none of this runs: test flights and launches come out the same as before, digit for digit.

- There the Earth is flattened, as it really is. That turns a low orbit's plane by several degrees a day, by different amounts for ships at different heights, and moves each ship along its orbit. Principia doesn't tell other mods where a ship will be, so `Meet.cs` works it out step by step (`Drift`) and aims beside by as much (`Bend`). Each plan is flown ahead before it counts, so that it doesn't dip into the air.
- The launch window (`Launch.cs`) moves the other ship's orbit the same way until the launch and during the climb.
- The search takes some seconds there. It runs on another core (`Ready`), and time warp is held until it is done.
- Left out: the finer bumps, the Moon and the Sun. They move a low orbit by about 40 m in 12 hours (Moon and Sun); the plan is corrected on the way.
- Simulated round an Earth with two more bumps (J3, J4) that the guidance isn't told of (`Bumpy.cs`): **500 of 500 met**.

| Meetings round the flattened Earth | Told of the shape | Not told, as before |
|---|---|---|
| Met safely | 500 of 500 | 59 of 60; one dipped 4.6 km into the air |
| Fuel, mean ± spread | 370 ± 223 m/s | 418 ± 229 m/s |
| Most fuel | 1,085 m/s | 1,029 m/s |
| Launch windows, met | 30 of 30 | 30 of 30 |
| Fuel to meet after a window, median of 10 (three sets) | 155, 196, 127 m/s | 424, 504, 500 m/s |

- **Accuracy:** not known until it is flown in the game. **Precision:** the ± above is the spread over random orbits. **Error growth:** a plan left alone drifts off, so it is worked out again in every burn and correction.
- Not run in KSP. In the game the same kind of sums fits a parked ship within 12.6 km after 22 hours, and 1,133 km without them.

## Leaving after undocking
- When two ships undock at our ports, the one you fly backs away by itself (`Leave.cs`, `Leaving.cs`): straight out from the port on its thrusters, without turning, until neither ship can reach the other by turning (about 90 m between the centres of two Starships). Then a push of 0.5 m/s or a little more puts it on an orbit that keeps the ships apart for at least three orbits. It takes 2 to 3 minutes. Any flight key takes over, and "Stop docking" on the HUD stops it. Time warp is held meanwhile.
- Why: docked back to back, the hulls are about a metre apart. In a real-Earth flight on 2026-12-31 the ports' own push, 20 m from the ships' middles, tipped the noses together to about 0.1 m in 45 seconds. Then the autopilot began to turn one ship for its flight home and pushed the other away at 0.6 m/s. The ports' push is now off.
- For other plugins, in `StarshipRefuel.Docking`: `Away()` backs away if another loaded ship is too close and says whether it does, `Leaving`, `Near()` (which ship is too close, or null) and `Room(dv, seconds)` (the smallest gap to any loaded ship after a burn of dv).
- In simulation (`LeaveSim.cs`): 300 of 300 undockings got clear without touching, starting with the noses tipped together by up to 2.2 degrees, with about 0.7 t of thruster fuel (1.6 t at most). A ship that turned at once, as before, touched in 20 of 20. A braking burn of 60 m/s at a random time in the next three orbits passed the other ship's centre at 55 m or more; `Room` is there to check that before the burn. Not flown in KSP yet.

## Automatic parking
- For ships that work beside another one without docking, such as cargo ships at the growing station (`Park.cs`, `Parking.cs`). Another plugin starts it: `StarshipRefuel.Docking.Park(ship, doors)`. `ship` may be null: then it takes the set target, or else the nearest ship with a `StationBuild.hub` part. `doors` is the direction that should face the other ship, in the frame of the part the ship is controlled from. `Docking.On` is true while it flies, `Docking.Parked` once it ended well.
- It meets the other ship as for docking, then goes round it on thrusters to a spot 150 m ahead or behind on the other ship's own orbit, on the side it came from. For big ships it is both ships' reach plus 20 m. Those are the only places where a ship stays put without thrust: above, below or beside, it would drift off in time warp.
- There it turns its doors to the other ship and trims its speed until both orbits take equally long, with about 1 mm/s left over so that it drifts slowly away and never closer. Then SAS on, RCS off, and the ship is yours. Leave RCS off while parked: thrusters that hold the ship's direction also push it out of its orbit.
- KSP keeps a ship's direction fixed against the stars, so in time warp the doors stop facing the other ship as both go round the planet. Park again to turn back.
- In simulation (`ParkSim.cs`): 300 of 300 random starts parked, beside ships reaching 30 to 450 m, in 3 to 6 minutes for most and 13 at most, with about 2 t of thruster fuel (10 t at most). In three hours without thrust they drifted 24 to 46 m further away, never closer than they needed to be. The simulation has KSP's thruster rules and gravity but not its joints, collisions or time steps. Not flown in KSP yet.

## Tried in KSP so far
- 2026-12-31: 208 t went from the Tanker to the Refuelable ship with "Settling rules: Off", and the ships undocked. With the real rules the push held and settling began, but it was not run to the end.
- Not yet tried in KSP: the "Refueling" window, fast time warp during a transfer, the Depot.

## What is real and what isn't
Real or from the study (orbital-refueling/): docking back to back, 0.0001 g push, about 16 minutes of settling, 150 and 425 kg/s, 1.1 % lost as pushing gas, flow slowed near empty, boil-off 0.62 t/day insulated and 6.5 t/day bare.
Our choices: port and depot looks, insulation weight (2 t), port weight (0.5 t), the depot being a V3 without flaps, legs and tiles, KSP's two stock fuels standing in for methane and oxygen.

## Rebuild
`sh src/make_plugin.sh <KSP Managed folder>`, `python src/makeparts.py`, `python src/check.py`, `python src/pictures.py docked filling port family plates thumbs` (Python 3.11 with bpy 4.2.0, scipy, numpy<2).
Checks and results: `out/check.json`. Test log lines in KSP.log start with `[StarshipRefuel]`.
