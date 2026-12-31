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
3. On the tanker's port: "Send fuel through this port". It settles the liquid, pumps, and stops by itself. "Keep for own use" is the landing fuel left in the main tank.
4. Depot to ship works the same, from the depot's probe port on its other side.
Physical time warp (Alt + .) works. In fast warp the transfer pauses, because KSP can't push the ships there and the liquid would float off.
"Settling rules: Off" skips settling and moves fuel 20 times faster, for quick tests.

## Automatic docking
- From another orbit (`Meet.cs`): matches the orbit's tilt, waits for the right moment, burns onto a transfer orbit (Lambert's problem, the same sum real missions solve), makes a small correction, brakes 500 m behind the other ship. With the HUD's "Auto time warp" switch on (or without the HUD) it skips the wait with KSP's own time warp. With it off, warp by hand or press "Skip the wait" in the port's menu; it slows the warp down before each burn. The other ship is never moved.
- Close in (`Dock.cs`): goes round the other ship at a safe distance, stops 30 m out in front of the port, lines up, comes in slower and slower, touches at about 0.08 m/s. If it drifts out of line it backs off and tries again.
- Everything is done with the main engines and the steering thrusters, which burn fuel, and the reaction wheels, which turn the ship. No orbit or position is ever set. The ports' own magnets are turned nearly off meanwhile.
- Any flight key (turning, sliding, throttle) hands the ship back at once with SAS on. "Stop docking" does the same.
- It refuses when the fuel above "Keep for own use" isn't enough, and drops nothing: separate the booster first.
- In simulation (`DockSim.cs`, `MeetSim.cs`): 300 of 300 random dockings and 200 of 200 random meetings worked. The simulation has KSP's thruster rules and gravity but not its joints, collisions or time steps. Not yet flown in KSP.

## What is real and what isn't
Real or from the study (orbital-refueling/): docking back to back, 0.0001 g push, about 16 minutes of settling, 150 and 425 kg/s, 1.1 % lost as pushing gas, flow slowed near empty, boil-off 0.62 t/day insulated and 6.5 t/day bare.
Our choices: port and depot looks, insulation weight (2 t), port weight (0.5 t), the depot being a V3 without flaps, legs and tiles, KSP's two stock fuels standing in for methane and oxygen.

## Rebuild
`sh src/make_plugin.sh <KSP Managed folder>`, `python src/makeparts.py`, `python src/check.py`, `python src/pictures.py docked filling port family plates thumbs` (Python 3.11 with bpy 4.2.0, scipy, numpy<2).
Checks and results: `out/check.json`. Test log lines in KSP.log start with `[StarshipRefuel]`.
