# Crewed Starship that can be refueled, for KSP

Unofficial, fan-made, our own models. The crewed Starship, plus the tanker's refueling socket, plus one new part: a crew docking port on the side of the nose cone that fits the Moon lander's nose. Needs the StarshipV3 and StarshipRefuel parts.

**State:** built and checked outside the game only. It has not been loaded, flown, refueled or docked in KSP yet.

![The Moon lander docked to it](pictures/docked.png)

## Install (KSP closed)
- `out/GameData/StarshipCrew` goes into `GameData`, with the StarshipRefuel and StarshipMoon folders from the same build.
- `out/crafts/*.craft` goes into a save's `Ships/VAB`. Real Earth: `out/crafts-real-earth/*.craft`.
- Undo: delete `GameData/StarshipCrew` and the craft file. Ships in flight that use the port would be lost.

## Use
1. Launch "Starship V3 Crewed Refuelable" with its crew and fill it from the tanker or depot, as in [starship-refuel](../starship-refuel/README.md).
2. Fly it to low orbit round the Moon, where the lander is, by hand.
3. Press "Dock with ..." on the display, from either ship. The lander's nose cap opens by itself.
4. Click a cabin, choose "Transfer crew", then the other ship's cabin. No spacewalk needed. "Undock" is in a port's right-click menu.
5. Going home: burn for home, **brake into low orbit on the engines**, then press Fly home.

Don't refuel while the lander is docked: both ships use the same side.

## Why it must brake first
Fly home only starts from a low orbit, and `heat_cases.py` in `starship-mod/src` says why on the real Earth: from low orbit the steel reaches about 2,550 K of its 3,000 K, and straight from the Moon about 7,350 K. On Kerbin even the straight return stays at about 1,550 K. These are our heat sums, not a flight. The one flight they were compared with ran cooler than they said.

## Tanker flights for the real Moon
Real-Earth figures, 5 % extra on every burn, from `src/tankers.js`. "V4" is SpaceX's planned 200 t to orbit against 100 t for Version 3 ([Wikipedia](https://en.wikipedia.org/wiki/SpaceX_Starship)). It hasn't flown. [Our own V4](../starship-v4/README.md) delivers 250 t in our simulator, which is generous, so this table stays with 200 t.

| Trip | V3 tankers | V4 tankers |
|---|---|---|
| Land and climb back to low Moon orbit | 12 | **6** |
| The same, with the lander 17 t lighter (90 t) | 10 | 5 |
| Land from the 100 by 6,500 km orbit [Artemis IV may use](https://en.wikipedia.org/wiki/Artemis_IV) | 14 | 7 |
| Land from the halo orbit first planned for Orion | 19, more than its tanks hold | 10, more than its tanks hold |
| Bring the crew home in this ship | 14 | 7 |
| The same, letting the air do the last 600 m/s of braking | 11 | 6 |

- Elon Musk said "more like 6 to 8" when a NASA adviser said about 22 ([Tesla North](https://teslanorth.com/2026/10/22/elon-starship-moon-refueling-estimate/)). He gave no fuel per flight. With our weights, 8 flights need tankers that hand over about 137 t each, and 6 need about 183 t. A V3 tanker here hands over 96 t.
- His number is for a mission where NASA's Orion takes the crew home. Bringing them home in a second Starship is extra.
- The lander waits for the second ship in the full plan and loses some fuel meanwhile, so the [planner](../mission-planner/README.md) counts 13 + 14 = 27 with V3.
- Topping up in a higher orbit saves nothing here. The tanker has to climb there too, so the best case came out level (13.1 flights against 13.0). It helps only when a ship's tanks are too small for the trip, as in the halo orbit row.
- Letting the air do part of the braking needs an autopilot for it. That isn't built.

## Published or ours
- Published: SpaceX is to fit a standard Version 3 with a docking assembly on its nose cone for Artemis III, and the lander's port is on its nose ([NASA, IAC 2026, section 4.1.2](https://ntrs.nasa.gov/api/citations/20260008717/downloads/HLS%20IAC%202026%20FINAL.pdf)).
- Ours: the port's place on the cone (40.4 m up, on the bare steel side), its shape and weight (0.5 t), the cabin, and using this ship to carry a Moon crew. We found no published plan for that.

## Checks
`python src/check.py`: every part hangs from one other, weights and liftoff push, the port faces out, 0.39 m between the docked hulls at the nearest place, and 300 of 300 simulated dockings of the lander's nose to this port with the game's own docking code, either ship flying. The simulation has KSP's thruster rules but not its joints or collisions.

## Rebuild
From `src`, after `starship-mod`, `starship-refuel` and `starship-moon`: `python makecrew.py`, `python check.py`, `node tankers.js`, `python pictures.py docked touch port ship thumbs` (pictures need bpy 4.2). No plugin of its own: the docking is in `starship-refuel/src/Docking.cs`.
