# SpaceX craft for Kerbal Space Program

An unofficial, fan-made mod for KSP 1.12 that adds Starship and Super Heavy at real size (9 m wide, about 124 m tall), a Starbase launch site, a tanker and depot for refueling in orbit, and a Moon lander. An F-104 Starfighter jet comes with it. Not affiliated with or endorsed by SpaceX, NASA, Lockheed Martin or the makers of KSP.

All models, textures and plugins are our own, and all of it is built from the code in this repository.

![Starship and Super Heavy](starship-mod/pictures/stack.png)

**Status: work in progress.** Starship has flown to orbit and to the Mun in KSP, and launches from Starbase work. The newest parts have only been checked outside the game: the heat shield, the flight display, Starship's autopilot, a live tower catch, the tanker and depot, automatic docking, the Moon lander, the flight recorder, and the F-104.

## Install

1. Close KSP.
2. Copy the folders inside `ready-to-install/GameData` into KSP's `GameData`.
3. Copy the files in `ready-to-install/Ships/VAB` into your save's `Ships/VAB`, and the one in `ready-to-install/Ships/SPH` into its `Ships/SPH`.
4. Start KSP and launch from the launch pad's own list. The full rocket is too tall for the Vehicle Assembly Building. The F-104 opens in the Spaceplane Hangar as usual.

No other mods are needed. With Real Solar System and Module Manager installed, the parts switch to real-Earth figures (not tested in the game yet). For that, the tanker, depot, refuelable and Moon lander rockets are in `ready-to-install/Ships-real-Earth`.

To uninstall, delete `StarshipV3`, `StarbaseJSC`, `StarshipRefuel`, `StarshipMoon`, `StarshipMeasure` and `F104` from `GameData`. Craft in flight that use the parts are lost.

## What's here

| Folder | What it is |
|---|---|
| `ready-to-install` | The finished mod |
| `starship-mod` | Starship and Super Heavy: models, part settings, flaps, heat shield, [autopilot and flight display](starship-mod/src/autopilot/README.md). [Parts list](starship-mod/PARTS.md) |
| `starbase-jsc` | [Starbase, and the space center as Johnson Space Center](starbase-jsc/README.md) |
| `starship-refuel` | [Tanker, depot and refueling ports](starship-refuel/README.md) |
| `starship-moon` | [Moon lander](starship-moon/README.md), not tried in the game yet |
| `f104` | [F-104 Starfighter](f104/README.md), not tried in the game yet |
| `starship-measure` | [Accuracy and precision](starship-measure/README.md): a flight recorder, and flights in KSP and the simulator compared with real ones. The recorder has not been tried in the game yet |
| `starship-sim` | [Checks against telemetry of real flights, and a test bot](starship-sim/README.md) |
| `orbital-refueling` | [The study behind the refueling method](orbital-refueling/README.md) |

Some notes mention a `release/` folder. Those are older test builds and aren't kept here.

## Rebuild it

New here? [DNA.md](DNA.md) says what the mod is, its rules and its numbers. [MODEL_GUIDE.md](MODEL_GUIDE.md) shows how to make a model and get it working in KSP. AI agents start with [AGENTS.md](AGENTS.md), and [llms.txt](llms.txt) is a short summary for AI tools and web crawlers.

You need Python 3.11 on Linux, macOS or WSL.

```sh
pip install -r requirements.txt
sh build.sh
```

This remakes every model, texture, part setting and rocket, then runs the checks. It takes about a minute and keeps the compiled plugins that are already here.

To compile the plugins too, install Mono (`apt install mono-mcs mono-runtime`) and point the script at your own copy of KSP. KSP's files belong to the game and aren't included.

```sh
sh build.sh "<KSP folder>/KSP_x64_Data/Managed"
```

The pictures need Blender's Python package, `bpy` 4.2. Each folder's notes give the command.

## Credits

- Flight telemetry in `starship-sim/data`, `starship-measure` and the flight recorder: [Flight Replay](https://github.com/egnaro9/flight-replay) by Erik Hill, [MIT licence](starship-sim/data/LICENSE-flight-replay.txt).
- Starship sizes: [spacecraft-models/starship](https://github.com/spacecraft-models/starship/blob/main/dimensions.md). The F-104's shape comes from the GEO-VR project by the same owner, [Apache 2.0 licence](f104/src/LICENSE-geo-vr.txt). Other sources are named in each folder's notes.

No licence has been chosen for the mod yet.
