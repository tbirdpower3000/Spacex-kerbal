# Starship tanker, depot and refueling ports for KSP

Unofficial, fan-made, our own models. Needs the StarshipV3 parts, including the steering thrusters (starship-mod/release/rcs-1).

**State:** built, compiled and checked outside the game. Not yet run in KSP.

## Install (KSP closed)
- `out/GameData/StarshipRefuel` goes into `GameData`.
- `out/crafts/*.craft` go into a save's `Ships/VAB`; `out/thumbs/*.png` go into KSP's `thumbs` folder as `<save>_VAB_<name>.png`.
- Real Earth: `out/crafts-real-earth/*.craft`. The stats switch by themselves when Module Manager and Real Solar System are installed.
- Undo: delete `GameData/StarshipRefuel` and the three craft files. Ships in flight that use these parts would be lost.

## Use
1. Launch the Depot, then the Tanker, to the same orbit. Meet within about 100 m.
2. Set the depot's socket port as target, choose "Control from here" on the tanker's port, switch on RCS and SAS. The port's menu shows the gap, sideways miss, tilt and whether the noses point the same way (needed: within 8 degrees). Touch at under 0.3 m/s.
3. On the tanker's port: "Send fuel through this port". It settles the liquid, pumps, and stops by itself. "Keep for own use" is the landing fuel left in the main tank.
4. Depot to ship works the same, from the depot's probe port on its other side.
Physical time warp (Alt + .) works. In fast warp the transfer goes on, the push fuel is charged, and the small change of orbit (about 2 m/s) is left out.
"Settling rules: Off" skips settling and moves fuel 20 times faster, for quick tests.

## What is real and what isn't
Real or from the study (orbital-refueling/): docking back to back, 0.0001 g push, about 16 minutes of settling, 150 and 425 kg/s, 1.1 % lost as pushing gas, flow slowed near empty, boil-off 0.62 t/day insulated and 6.5 t/day bare.
Our choices: port and depot looks, insulation weight (2 t), port weight (0.5 t), the depot being a V3 without flaps, legs and tiles, KSP's two stock fuels standing in for methane and oxygen.

## Rebuild
`sh src/make_plugin.sh <KSP Managed folder>`, `python src/makeparts.py`, `python src/check.py`, `python src/pictures.py docked filling port family plates thumbs` (Python 3.11 with bpy 4.2.0, scipy, numpy<2).
Checks and results: `out/check.json`. Test log lines in KSP.log start with `[StarshipRefuel]`.
