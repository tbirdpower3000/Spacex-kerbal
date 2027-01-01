# Starship V4 for KSP

Unofficial, fan-made, our own models. SpaceX's planned Version 4 of Starship and Super Heavy, next to our Version 3: the V3 parts and rockets are unchanged, so nothing in a save changes. Needs the StarshipV3 and StarshipRefuel parts.

**State:** built. The crewed ship was first flown in KSP on the real Earth on 2026-12-31 with autopilot build 21. It reached orbit on autopilot. On the way home it came down 794 km short and crashed, because the autopilot expected too little drag. Build 22 corrected that, and it reached the tower, but was lost there. With build 26 the tower caught an empty V4 from orbit the same day, with 199 t of fuel left. Build 30, now in the mod, hasn't been flown yet. The tanker and the cargo ship have not been flown in KSP. The real V4 hasn't flown either: every published figure here is a plan and can change.

![V3 and V4 side by side](pictures/beside_v3.png)

## The rockets
| Rocket | What it carries |
|---|---|
| Starship V4 Tanker | 200 t of propellant in the cargo section, and the refueling port |
| Starship V4 | 200 t of room in the payload bay |
| Starship V4 Crewed | the V3 crew cabin, 16 seats |

Each comes for Kerbin and for the real Earth.

## Figures
| | V3 | V4 | Where V4's comes from |
|---|---|---|---|
| Ship, booster, stack height | 52.1, 72.3, 124.4 m | 70, 81, 151 m | said by [Elon Musk](https://universemagazine.com/en/higher-and-more-powerful-elon-musk-announced-a-new-version-of-starship/) ("~70m"), [planned](https://en.wikipedia.org/wiki/SpaceX_Starship) |
| Ship's engines | 3 sea-level, 3 vacuum | 3 sea-level, 6 vacuum | Elon Musk |
| Ship fuel, real Earth | 1,600 t | 2,560 t | ours, from Elon Musk's "over 60 % more" |
| Booster fuel, real Earth | 3,650 t | 4,050 t | planned |
| Push of one engine, real Earth | see `stats.py` | 300 tf | [Elon Musk on Raptor 4](https://en.wikipedia.org/wiki/SpaceX_Raptor); for the vacuum engine, worked out from the ship's total |
| Empty ship, real Earth | 100 t | 131 t | **our estimate** |
| Empty booster, real Earth | 275 t | 290 t | **our estimate** |
| Ship and booster fuel, Kerbin | 450, 1,500 t | 720, 1,650 t | ours, the same growth |
| Empty ship and booster, Kerbin | 180, 300 t | 234, 315 t | ours |

- An older plan from August 2025 had a 61 m ship and a 142 m stack. We use the newer one.
- Ours: where the nine engines sit, their 10 degrees of swing (V3 has 15; more would touch the vacuum engines), and keeping V3's nose, bay, flaps, legs and fins. SpaceX hasn't shown the final shape.
- `src/v4.py` has every figure with its source.

## Does it do what SpaceX says?
Flown by the mod's own autopilot in our simulator, real Earth. Nothing was adjusted to reach the stated payload.

| | SpaceX or Elon Musk | Ours, simulated |
|---|---|---|
| Height | about 150 m | 151 m |
| Booster's push | 10,000 tf | 9,900 tf |
| Ship's push | 2,700 tf | 2,700 tf |
| Payload to orbit | 200 t or more | 250 t |
| Fuel a tanker delivers | [more than 200 t](https://aeronaut.media/news-en/space-news-en/en-musk-revealed-starship-v4-specs/) | 250 t |
| Both stages come back | planned | booster caught in all 6 launches, ship in 35 of 37 returns to the tower, the other 2 landed beside it (autopilot build hud-29) |

**Don't trust the 250 t.** Our simulator is generous: it gives V3 about 155 t, against the 100 t SpaceX states. The empty weights are estimates too, and a ship 50 t heavier than ours would bring it down to 200 t. For counting tanker flights, 200 t is the safer figure.

On Kerbin a tanker delivers 420 t, because the planet is small.

## Where it falls short
- Belly flop, on paper: it holds with landing fuel and up to 20 t of cargo. Empty of fuel it doesn't, and with 40 t of cargo only on Kerbin.
- Coming home needs a margin. Landing on the last tonnes went wrong in the simulator: leaning 11 degrees with 17 t (by hand), and 16 m beside the tower with 19 t.
- One Kerbin return with far too much fuel (209 t) and three faults at once landed upright, but 335 m away.
- V4 needs autopilot build 21 or later, and the fuel gauge, recorder and failure practice built with it. Older ones don't know V4's parts.
- The Moon trip planner can count with V4 tankers. There is no V4 Moon lander or depot.

## Install (KSP closed)
Copy `StarshipV4`, `StarshipV3`, `StarshipRefuel`, `StarshipGauge`, `StarshipFailures` and `StarshipMeasure` from `ready-to-install/GameData` into `GameData`, and the three "Starship V4" rockets into the save's `Ships/VAB` (real Earth: from `Ships-real-Earth/VAB`). Launch from the launch pad's own list: it is too tall for the Vehicle Assembly Building.

Undo: delete `GameData/StarshipV4` and the three rockets. V4 ships in flight would be lost.

## What the real V4 may do
[flight-forecast](../flight-forecast/README.md) predicts SpaceX's first V4 flight from how V3 flew, dated 31 December 2026, to compare with the real one.

## Rebuild and check
From `src`, after `starship-mod` and `starship-refuel`:
- `python make4.py` makes the parts and rockets.
- `python check.py` checks weights, files, nozzle room, tank room, the catch height, the belly flop and the table above.
- `python sim4.py` flies it again and writes `flights.json` (about 5 minutes, needs Mono). Run it after changing the autopilot or a figure.
- `python pictures.py` makes the pictures (bpy 4.2).
