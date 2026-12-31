# Starbase and Johnson Space Center

Unofficial, fan-made. Buildings and plugin are our own and need no other mods. First test 2026-12-31: site, ground and Johnson load in KSP 1.12.4; launching from Starbase failed and is fixed in the next build, not yet confirmed in game.

## What it does
- **Starbase:** a second launch site with tower, catch arms (fixed for now), launch mount, flame trench, tank farm and a Mega Bay (scenery).
- **Johnson Space Center:** KSP's space center is renamed, and gets a Mission Control building and a Saturn V display.
- **Choosing the pad:** a small "Launch from" window in the Vehicle Assembly Building and in the list you get by clicking the launch pad. Starbase is the default.

## Two worlds
| | Kerbin | Real Earth (Real Solar System) |
|---|---|---|
| Starbase | Plugin finds a flat coast near the point with the same bearing and angle from the space center as in real life, then remembers it | 25.9966 N, 97.1542 W |
| Johnson | KSP's own space center | Space center must be moved to Houston (29.558 N, 95.089 W). **Not done.** A KSCSwitcher entry is needed |

## Sizes
- Published: tower 146 m with its rod, mount about 65 ft (a proposal figure), 20 clamps, Saturn V 110.6 m, Building 30 has three storeys and its south wing five.
- Measured from photos by others: ring opening, mount depth, trench length.
- Our estimates: tower width, arm length, tank farm, Mega Bay, all Johnson building footprints. Tags are in `src/figures.py`.

Sources: [FAA figures](https://github.com/shiropai/starship-sim/pull/82), [Guinness](https://www.guinnessworldrecords.com/world-records/694843-tallest-launch-tower), [mount and trench measurements](https://github.com/CBL17/starship-blender/pull/5), [Pad 2](https://www.nasaspaceflight.com/2025/08/starbase-pad-2-advancements-pad-1/), [Building 30](https://npgallery.nps.gov/NRHP/GetAsset/f81e5e7c-fc86-4f60-87c3-42304b8577da), [south wing](https://en.wikipedia.org/wiki/Christopher_C._Kraft_Jr._Mission_Control_Center), [Starbase coordinates](https://gist.github.com/c5ec777ad6322e3b511b9696e4d20fdb).

## Rebuild
1. `python src/build.py` (numpy) makes the models and texture.
2. `sh src/make_mod.sh <KSP_x64_Data/Managed>` compiles the plugin with Mono's `mcs`.
3. `python src/render.py out pictures starbase mount overview jsc` (bpy 4.2) makes the pictures.
4. Copy `out/GameData/StarbaseJSC` into KSP's `GameData`. Delete that folder to uninstall.

The plugin writes lines starting with `[StarbaseJSC]` to `KSP.log`.

## Map marker

Starbase has a marker in map view and the tracking station, the same kind KSP gives its own space center (`Marker` in `src/StarbaseJSC.cs`). Clicking it in flight offers navigation, which puts Starbase on the navball.

## Real Earth (Real Solar System)

Starbase stands at 25.996613, -97.154206, on ground levelled to 4 m above sea level. Real Solar System 20.2's height map gives 1.5 m there and sea from about 3 km east. Its ground has a point only every 330 m, so the level patch is wider there (`flatRadius` 1500, `blendRadius` 4000 in the EARTH part of sites.cfg; Kerbin 420 and 900). Checked against the height map and Kopernicus's code, not yet run in the game. KSP's own space center stays at Cape Canaveral, where Real Solar System puts it.

## Second pad

`Starbase2` is a second pad with its own tower and catch arms, 357 m west and 63 m north of the first and turned 10 degrees counterclockwise. The distance comes from [Launch Library's positions](https://ll.thespacedevs.com/2.3.0/locations/143/). The turn was measured from [NOAA aerial photos of January 2026](https://registry.opendata.aws/noaa-eri/), give or take about 5 degrees; it follows the line from the ring to the tower. Simplified: it reuses the first pad's layout, so its flame trench runs about 45 degrees off the real one. It is a place to catch, not a launch site. The Mega Bay moved to 180 m west, 300 m north to make room. Settings: SECONDPAD in sites.cfg.
