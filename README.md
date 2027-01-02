# SpaceX craft for Kerbal Space Program

An unofficial, fan-made mod for KSP 1.12 that adds Starship and Super Heavy at real size (9 m wide, about 124 m tall), a Starbase launch site, a tanker and depot for refueling in orbit, a Moon lander, a crewed Starship that can be refueled to bring its crew home, and the planned Version 4 beside Version 3. An F-104 Starfighter jet comes with it. Not affiliated with or endorsed by SpaceX, NASA, Lockheed Martin or the makers of KSP.

All models, textures and plugins are our own, and all of it is built from the code in this repository.

![Starship and Super Heavy](starship-mod/pictures/stack.png)

**Status: work in progress.** Flown in KSP so far: orbit and a trip to the Mun, launches from Starbase, re-entry on the heat shield, two booster catches and four Starship catches by the tower (three of them on the real Earth), refueling between two Starships in orbit, and launches, docking and refueling on the real Earth. Checked outside the game only: the Moon lander's automatic landing, the crewed Starship that refuels, Starship V4's tanker and cargo ship, the lights and the F-104. Starship's own flight back from orbit crashed near the tower the first time and was caught the second time, with little fuel left. On the real Earth three flights home came down about 1,000 km short and crashed. Build hud-22 fixed that: a crewed V4 flew back to the tower. But the arms didn't catch it, the autopilot took a touch for a landing and cut the engines about 150 m up, and the ship was lost. **Don't use Fly home with builds before hud-26.** Hud-26 corrects it: with it the tower caught a V3 tanker and an empty V4, both from orbit on the real Earth. With build hud-31 one V4 tanker landed on the ground beside the towers and the next was caught. This mod now has build hud-35, which comes down beside the tower first, finds its way back when it misses it, and corrects the fault that sent the first tanker to the ground. The build before it, hud-34, flew home once, in a game with the mod Principia, and the tower caught it. Hud-35 corrects one fault of that flight and hasn't been flown yet. Automatic docking ran out of fuel the first time. The second time, after a launch at the right moment, it reached the port by itself, but the ports caught only after the game was loaded again. That is fixed since, and it docked on the real Earth. The Moon lander loads in the game but hasn't flown. [What has really been tried](DNA.md#5-what-has-really-been-tried).

## How the models are made

- Every Starship part is drawn at true size by Python code from one [file of measurements](starship-mod/src/spec.py): 18 parts, about 149,000 triangles for the whole rocket. The textures, with their heat tiles, weld lines, rivets and heat-stained engine bells, are drawn by code too.
- Our own scripts write KSP's model files directly, so Unity isn't needed. Blender makes the pictures. The F-104 is the exception: its shape was built by code in Blender, then cut into parts.
- Overall height, hull width and flap span match the published figures. The build stops if one is more than 2 % off.
- Smaller shapes, such as the fins, flaps and nose, are measured from photos.

[MODEL_GUIDE.md](MODEL_GUIDE.md) shows every step, with an example you can run.

## The real SpaceX vehicles behind it

| Here | Based on | How close |
|---|---|---|
| Starship and Super Heavy | Version 3, which [first flew on Flight 12](https://spacepolicyonline.com/news/spacex-launches-new-starship-v3-for-first-time/) in May 2026 | Main sizes, engine counts and fuel loads are [published](https://en.wikipedia.org/wiki/SpaceX_Starship). Empty weights are estimates |
| [Starship V4](starship-v4/README.md) | SpaceX's plan for a bigger Version 4, which hasn't flown | Heights, engine count, push and booster fuel are stated plans that can change. Empty weights and the engines' places are estimates |
| Flight plan and booster catch | The real order of events, up to [Flight 16](https://en.wikipedia.org/wiki/List_of_Starship_launches) in December 2026, where the tower caught both ships | SpaceX hasn't published its guidance, so the steering is our own |
| Starbase | The launch site in Texas | Tower height is [published](https://www.guinnessworldrecords.com/world-records/694843-tallest-launch-tower). The tank farm and Mega Bay are estimates |
| Tanker and depot | SpaceX's plan to refuel in orbit | A [study](orbital-refueling/README.md) of our own. The ports are our design |
| Moon lander | [Starship HLS](https://en.wikipedia.org/wiki/Starship_HLS), the lander for NASA | Main facts are published, some details come from unconfirmed renders, the legs and lift are our design |
| Crewed Starship for Moon trips | SpaceX's plan to put a docking assembly on a Version 3's nose cone for [Artemis III](https://ntrs.nasa.gov/api/citations/20260008717/downloads/HLS%20IAC%202026%20FINAL.pdf) | The port's place and shape, how it slides out, the cabin, and carrying Moon crews in it are our design |

The real-Earth figures are compared with [webcast readings](starship-sim/README.md) of Flights 11 to 16. The crew cabin, landing legs and steering thrusters don't exist on the real Version 3. On Kerbin, weights and thrust are tuned for play.

## Install

1. Close KSP.
2. Copy the folders inside `ready-to-install/GameData` into KSP's `GameData`.
3. Copy the files in `ready-to-install/Ships/VAB` into your save's `Ships/VAB`, and the one in `ready-to-install/Ships/SPH` into its `Ships/SPH`.
4. Start KSP and launch from the launch pad's own list. The full rocket is too tall for the Vehicle Assembly Building. The F-104 opens in the Spaceplane Hangar as usual.

No other mods are needed. With Real Solar System and Module Manager installed, the parts switch to real-Earth figures (launches, docking, refueling and Starship's catch flown so far; don't use Fly home with builds before hud-26, see above). For that, the tanker, depot, refuelable, crewed refuelable, V4 and Moon lander rockets are in `ready-to-install/Ships-real-Earth`.

To uninstall, delete `StarshipV3`, `StarshipV4`, `StarbaseJSC`, `StarshipRefuel`, `StarshipMoon`, `StarshipTrip`, `StarshipCrew`, `StarshipGauge`, `StarshipFailures`, `StarshipMeasure` and `F104` from `GameData`. Craft in flight that use the parts are lost.

## What's here

| Folder | What it is |
|---|---|
| `ready-to-install` | The finished mod |
| `starship-mod` | Starship and Super Heavy: models, part settings, flaps, heat shield, [autopilot and flight display](starship-mod/src/autopilot/README.md). [Parts list](starship-mod/PARTS.md) |
| `starbase-jsc` | [Starbase, and the space center as Johnson Space Center](starbase-jsc/README.md) |
| `starship-refuel` | [Tanker, depot and refueling ports](starship-refuel/README.md) |
| `starship-v4` | [Starship V4: bigger tanker, cargo and crewed ships, a Moon lander and a depot beside V3](starship-v4/README.md). Only the crewed one has flown in the game |
| `flight-forecast` | [Forecasts of SpaceX's Flight 17 and first V4 flight](flight-forecast/README.md), a page to put the real numbers next to them, and how our simulators do against real flights |
| `starship-moon` | [Moon lander](starship-moon/README.md), not tried in the game yet |
| `starship-helm` | [How the autopilots hand over to each other and share their waits](starship-helm/README.md), not tried in the game yet |
| `starship-trip` | [Autopilot for the trip to the Moon and back](starship-trip/README.md), not tried in the game yet |
| `starship-crew` | [Crewed Starship that can be refueled and docks with the Moon lander](starship-crew/README.md), not tried in the game yet |
| `starship-gauge` | [Fuel gauge ("Can I make it?") and autosaves before risky steps](starship-gauge/README.md), both used in the game |
| `starship-failures` | [Failure practice: switch off an engine or jam a flap in flight](starship-failures/README.md), off by default, not tried in the game yet |
| `starship-missions` | [Mission bot: flies tanker after tanker by itself, as a time lapse](starship-missions/README.md). Its first run in the game lost the ship it was filling; the fix isn't flown yet |
| `starship-sounds` | [Sounds and a spoken voice for the autopilots](starship-sounds/README.md). Silent in its first flight, fixed since, and heard in the game from launch to the booster turning back |
| `mission-planner` | [Moon trip planner](mission-planner/README.md): a web page with every burn, tanker flight and launch window in order, and the fuel left after each |
| `space-economy` | [Space economy simulator](space-economy/README.md): a web page that compares building a station from Earth with building it from asteroid iron, and seven ways to melt the iron out. On paper only |
| `starship-vr` | [The inside of the crewed Starship, with working screens, also for a VR headset](starship-vr/cabin/README.md), not tried in the game yet |
| `f104` | [F-104 Starfighter](f104/README.md), not tried in the game yet |
| `moon-return` | [Coming home from the Moon by dipping into the air](moon-return/README.md), part of the Moon trip autopilot, not tried in the game yet |
| `flight-standard` | [The rules for the flight code, from NASA's published ones, with tests and a scorecard](flight-standard/README.md) |
| `starship-measure` | [Accuracy and precision](starship-measure/README.md): a flight recorder, and flights in KSP and the simulator compared with real ones. The recorder has saved a day of flights in the game |
| `starship-sim` | [Checks against telemetry of real flights, and a test bot](starship-sim/README.md) |
| `starship-catch` | [1,000 simulated booster catches with real weather: how often it works and why it misses](starship-catch/README.md) |
| `flight-replay` | [Web page with telemetry of real Starship flights, KSP flights and our simulator side by side](flight-replay/README.md) |
| `flight-core` | [Orbit sums in Rust and the bridge to NASA's GMAT](flight-core/README.md). In the game they only check the Moon trip's plans |
| `nasa-check` | [Our flight sums checked with NASA's own programs](nasa-check/README.md) |
| `orbital-refueling` | [The study behind the refueling method](orbital-refueling/README.md) |

Some notes mention a `release/` folder. Those are older test builds and aren't kept here.

## Rebuild it

New here? [DNA.md](DNA.md) says what the mod is, its rules and its numbers. [MODEL_GUIDE.md](MODEL_GUIDE.md) shows how to make a model and get it working in KSP. [REAL_FLIGHTS.md](REAL_FLIGHTS.md) says how we test our simulations against SpaceX's real flights. AI agents start with [AGENTS.md](AGENTS.md), and [llms.txt](llms.txt) is a short summary for AI tools and web crawlers.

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

- Flight telemetry in `starship-sim/data`, `flight-replay/flights.js`, `starship-measure` and the flight recorder: [Flight Replay](https://github.com/egnaro9/flight-replay) by Erik Hill, [MIT licence](starship-sim/data/LICENSE-flight-replay.txt).
- Starship sizes: [spacecraft-models/starship](https://github.com/spacecraft-models/starship/blob/main/dimensions.md). The F-104's shape comes from the GEO-VR project by the same owner, [Apache 2.0 licence](f104/src/LICENSE-geo-vr.txt). Other sources are named in each folder's notes.
- The spoken lines were made with the open speech model [Kokoro-82M](https://huggingface.co/hexgrad/Kokoro-82M), Apache 2.0 licence. The model itself is not in the mod.

No licence has been chosen for the mod yet.
