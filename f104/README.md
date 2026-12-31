# F-104 Starfighter for KSP 1.12

A real-size Lockheed F-104 Starfighter: 16.6 m long and 6.7 m wide over the tip tanks. It comes as 13 parts and a ready-made plane, `F-104 Starfighter`, and needs no other mods. The same figures are used on Kerbin and on the real Earth.

![F-104](pictures/quarter.png)

**Not tried in the game yet.** Everything below was worked out and checked outside KSP.

## Fly it

Open `F-104 Starfighter` in the Spaceplane Hangar. Full throttle, afterburner on, and pull up gently at about 100 m/s. Land at about 100 m/s. The wheels are close together, so avoid sharp turns on the ground.

| Key | What it does |
|---|---|
| 1 | Afterburner on or off |
| 2 | Flaps down or up |
| 3 | Drop the tip tanks |
| G | Wheels |
| B | Wheel brakes and air brakes |

## How close it is

| | This plane, calculated | Real F-104A, published |
|---|---|---|
| Ready to fly | 9.95 t | 10.26 t |
| Top speed, afterburner | Mach 2.1 | Mach 2.0 to 2.2 |
| Best climb | about 150 m/s | 244 m/s |
| Highest level flight | about 14 km, on Kerbin | 17.7 km |
| Slowest level flight | about 40 m/s | 88.5 m/s |

- The shape follows photos and published sizes, not factory drawings. It has no markings.
- The real plane's leading-edge flaps don't move here.
- The wheels and the view from inside are KSP's own.
- Fuel burn is set from memory of the J79 engine and has no source.

Published figures and their sources are in [f104_figures.json](src/f104_figures.json).

## Files

| File | What it does |
|---|---|
| `src/f104_geovr.py` | The GEO-VR project's model script; its code is unchanged ([Apache 2.0](src/LICENSE-geo-vr.txt)) |
| `src/shape.py` | Cuts that model into parts and paints its texture, into `shape/`. Needs `bpy` 4.2 and `scipy`. Only needed when the shape changes |
| `src/makeparts.py` | Writes the game's models, part settings and the plane file |
| `src/mutree.py` | Writes KSP's model format |
| `src/F104.cs`, `src/make_plugin.sh` | A small plugin that makes the flaps and air brakes open the right way |
| `src/check.py` | Checks the finished files. Give it the path of KSP's `Physics.cfg` and it also flies the plane on paper |
| `src/pictures.py` | Makes the pictures. Needs `bpy` 4.2 |
