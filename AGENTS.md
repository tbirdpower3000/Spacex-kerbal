# Instructions for AI agents

This repository is an unofficial, fan-made mod for Kerbal Space Program (KSP) 1.12. It adds SpaceX's Starship at real size, with Starbase, tankers, a depot and a Moon lander. It is not connected to SpaceX, NASA or the makers of KSP.

## Before you start

1. Read [DNA.md](DNA.md): what the mod is, the owner's rules, the real numbers, and what has been flown.
2. Making or changing a model or a KSP part? Follow [MODEL_GUIDE.md](MODEL_GUIDE.md).

## Where things are

| Path | What it holds |
|---|---|
| `ready-to-install/` | The finished mod. Made by `build.sh`, so never edit it by hand |
| `starship-mod/src/` | Starship and Super Heavy: sizes in `spec.py`, weights and thrust in `stats.py`, shapes in `parts.py`, game settings in `kspparts.py`, the autopilot in `autopilot/`. Real re-entry heat: `HEAT.md`; run `heattest.sh` after changing `HeatMath.cs` or `shield.py` |
| `starbase-jsc/`, `starship-refuel/`, `starship-moon/` | Starbase, tanker and depot, Moon lander. Each has a README |
| `starship-trip/` | Autopilot for the trip to the Moon and back, its own plugin. It compiles `Dock.cs` and `Meet.cs` from `starship-refuel/src`, and `Dips.cs`, `Tanks.cs` and the files they need from the autopilot, and the listener from `flight-core/cs`, in unchanged: rebuild it when those change |
| `starship-helm/` | Who has the controls: the shared notice, the list of what the autopilots do and why, and the rules for waits. Compiled unchanged into every autopilot's plugin: rebuild them all when it changes. Run `sh starship-helm/src/check.sh` |
| `starship-crew/` | Crewed Starship that refuels, with a crew port that slides out for the Moon lander's nose (`src/StarshipCrew.cs`), and the tanker flight sums (`src/tankers.js`). Its docking code is in `starship-refuel/src/Docking.cs` |
| `starship-gauge/` | The "Can I make it?" fuel gauge and the autosaves. It compiles the autopilot's and docking's sums in unchanged: rebuild its plugin when those change |
| `starship-failures/` | Failure practice: engines out and jammed flaps, in the game and in our simulator. `src/suggested.patch` holds the changes it suggests for the autopilot |
| `starship-missions/` | The mission bot: launches, docks, refuels and brings home tanker after tanker, every ship really flown. Looks up the autopilot's names in `src/Link.cs`; `src/check.sh` flies missions on a pretend game |
| `starship-sounds/` | Sounds and a spoken voice for the autopilots, its own plugin. It reads the other plugins by the names in `src/Wires.cs`; run `src/check.sh` after renaming anything there |
| `mission-planner/` | Web page that plans Moon trips step by step. Copies its weights from `stats.py`, `figures.py` and `v4.py`; `node check.js` fails when they differ |
| `space-economy/` | Web page that simulates asteroid mining, ships, yards and melting methods over the years. The sums are in `econ.js`, and the Moon city's and its launch track's in `moon.js`; `node check.js` tests them and compares the ships with the Moon planner. Run it after changing ship figures |
| `starship-vr/` | The inside of the crewed Starship (`cabin/`: model and plugin) and the hand panel for a headset (`station-vr/`). The model's scripts need the space station's kits, which aren't in this repository yet, so `build.sh` doesn't make it |
| `f104/` | An F-104 Starfighter jet, and the example for bringing in an existing Blender model |
| `starship-v4/` | Starship V4 beside V3. `src/v4.py` sets V3's shared scripts to V4's figures; V3's parts stay as they are. Fly `sim4.py` again after changing the autopilot. `src/moon4.py` does the same for the Moon lander and depot: fly `landsim4.py` after changing the landing, `docksim4.py` after changing the docking |
| `flight-forecast/` | Forecasts of SpaceX's next flights, made before they fly, and a scorecard of our simulators against the real flights. Never change a saved forecast |
| `moon-return/` | Test flights for the Moon return by dips into the air. The guidance is `starship-mod/src/autopilot/Dips.cs`, and the Moon trip autopilot flies it in the game. `heat.py` checks the heat with KSP's own sums, `HoldSim.cs` whether the flaps hold the belly to the air |
| `flight-standard/` | The rules for the flight code, taken from NASA's published ones, with the requirements, tests and checker. Read it before changing guidance |
| `starship-catch/` | 1,000 simulated booster catches with wind and errors. Fly them again after changing the booster's guidance |
| `starship-measure/` | Accuracy and precision: the flight recorder plugin, the comparison with real flights, and expected against actual drag (`src/drag.py`). `MEASURES.md` defines accuracy, precision and propagated error: every comparison gives all three. `library/conditions.csv` keeps what each flight was flown with |
| `nasa-check/` | Our orbits, dockings and Moon trips worked out again with NASA's JEOD and GMAT, which are only run, never copied. Run it again after changing `Meet.cs`, `Dock.cs` or the Moon planner's sums. `autopilots/` flies our landing and climb next to Apollo's and the Shuttle's guidance: run it after changing `Descent.cs` or `Climb.cs`. `trips/` flies the Moon trip's plans in GMAT: run it after changing `Route.cs` or `Sky.cs` |
| `physics-study/` | KSP's gravity and all worlds pulling at once (as the mod Principia has it) against the real Artemis II flight, and the Moon trip autopilot flown in both. Holds the trial of the rewrite that is now in `starship-trip/src/Heavens.cs` |
| `flight-core/` | Orbit sums in Rust and the bridge to NASA's GMAT, which runs beside the game. Both only listen to the Moon trip's plans. Run `sh flight-core/run.sh` after changing it, `Meet.cs` or the Moon trip's `Sky.cs` |
| `starship-sim/`, `orbital-refueling/` | Checks against real flights, and the refueling study |
| `flight-replay/` | Web page with real flights, KSP flights and our simulator side by side. `build.py` makes `flights.js`, `node check.js` tests it, `live.py` records a real flight from SpaceX's tracker. Run `starship-measure/src/simflight.py` and `build.py` after changing the autopilot |

## The models and SpaceX, in brief

- **Models:** true size, drawn by Python code (`meshkit.py`, `parts.py`), textured by code (`textures.py`), and written straight to KSP's `.mu` format (`muwrite.py`). No Unity and no hand modeling. Blender only renders pictures, except for the F-104, whose shape was built by code in Blender.
- **SpaceX:** based on Starship Version 3, Starbase, the refueling plans and the Starship HLS Moon lander. Flight 16 is the flight to follow. The README has a table of what is published, estimated or our own design, with sources.
- SpaceX's designs change often. Look up the current facts before you change a real-world figure, and write the source next to it.

## Build and check

Python 3.11, on Linux, macOS or WSL:

```sh
pip install -r requirements.txt
sh build.sh        # remakes the mod and runs the checks, about a minute
```

Changed the autopilot or the simulator? Also run `sh flight-standard/run.sh full`. GitHub runs it on every pull request.

Without Mono it skips the docking check and says so. Compiling the plugins also needs Mono and your own copy of KSP: see [README.md](README.md).

## Rules

- Change the scripts, never the files they make.
- Plain KSP must be enough. Other mods are optional.
- Ships move by burning fuel. No teleporting and no edited orbits.
- Say which figures are published, estimated or our own design.
- "Checked outside the game" is not "flown in the game". Never claim the second without a flight that shows it.
- Never commit KSP's own files, saves, logs, names, emails or computer paths. This repository is public.
- No logos and no art from other mods.
- Predict a SpaceX flight before it launches, with the date. Never change a prediction afterwards: compare it, say what was wrong, and improve the simulator. Always report accuracy, precision and error propagation. Follow [REAL_FLIGHTS.md](REAL_FLIGHTS.md).
- Changes go to `main` as pull requests, and the owner merges them.

## Keep the pages true

- A change to a rule, a number, how something works, or what has been flown updates DNA.md in the same pull request. If it changes the short summary in [llms.txt](llms.txt), update that too.
- A new mistake that costs time while making a part goes in the table in MODEL_GUIDE.md.
