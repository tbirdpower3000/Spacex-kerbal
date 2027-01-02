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
| Starship V4 Moon Lander | four seats, a lift, landing engines and legs; up to 200 t of cargo on paper. See [Moon lander and depot](#moon-lander-and-depot) |
| Starship V4 Depot | 2,760 t of propellant on the real Earth, 920 t on Kerbin |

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
| Both stages come back | planned | booster caught in all 6 launches, ship in 35 of 37 returns to the tower, the other 2 landed beside it (autopilot build hud-33) |

**Don't trust the 250 t.** Our simulator is generous: it gives V3 about 155 t, against the 100 t SpaceX states. The empty weights are estimates too, and a ship 50 t heavier than ours would bring it down to 200 t. For counting tanker flights, 200 t is the safer figure.

On Kerbin a tanker delivers 420 t, because the planet is small.

## Where it falls short
- Belly flop, on paper: it holds with landing fuel and up to 20 t of cargo. Empty of fuel it doesn't, and with 40 t of cargo only on Kerbin.
- Coming home needs a margin. Landing on the last tonnes went wrong in the simulator: leaning 11 degrees with 17 t (by hand), and 16 m beside the tower with 19 t.
- One Kerbin return with far too much fuel (209 t) and three faults at once landed upright, but 335 m away.
- V4 needs autopilot build 21 or later, and the fuel gauge, recorder and failure practice built with it. Older ones don't know V4's parts.
- The Moon trip planner can count with V4 tankers and the V4 lander, but not with a depot.

## Moon lander and depot
![V3's lander and V4's on the Moon](pictures/landers.png)

Built and checked outside the game only. **Never flown in KSP.** Both are **our own design**: on 1 January 2027 nobody had published a V4 lander or depot, or said which version the real ones will be. [Wikipedia](https://en.wikipedia.org/wiki/Starship_HLS) gives the lander V3's size, and no size for the depot.

They are V3's lander and depot with V4's longer tanks and nine engines. The noses, cabin, landing engine ring and engine sections are V3's own models. The V3 versions are unchanged.

| | V3 lander | V4 lander | V4 depot |
|---|---|---|---|
| Height | 52 m, 56 m on its legs | 70 m, 74 m on its legs | 70 m |
| Fuel, real Earth | 1,600 t | 2,560 t | 2,560 t and 200 t in the upper tank |
| Empty, real Earth (**our estimate**) | 107 t | 142 t | 117 t |
| Empty, Kerbin (ours) | 176 t | 237 t | 205 t |
| Tips over past | 17 degrees | 15 degrees | |

The legs are a quarter larger, and the lift goes down 55 m.

### How many launches
On the real Moon, with V4 tankers that hand over 192 t each, in KSP with Real Solar System. Every launch counts, the lander's and crew ship's too. `src/moontrip.js` does the sums, with the planner's 5 % extra on every burn.

| Trip | V3 lander | V4 lander |
|---|---|---|
| Land, and back to low Moon orbit | 7 | 8 |
| The same, leaving 50 t of cargo there | 9 | 10 |
| The same, leaving 100 t | can't | 11 |
| The same, leaving 200 t | can't | 14 |
| One way with 100 t | 7 | 8 |
| One way with 200 t | can't | 10 |
| Crew to the surface and home to Earth, braking on engines | 15 | 16 |
| The same, braking by dips into the air | 11 | 12 |
| The same with dips, leaving 100 t | can't | 15 |
| The Mun, and back to Mun orbit | 2 | 1 |

- **On the real Moon the V4 lander doesn't save launches on a trip without cargo.** It costs one more, because it is heavier. If it weighed no more than V3's, it would be a tie.
- **What it buys is cargo.** 100 t down and the crew back up takes one trip of 11 launches. V3's lander needs two trips with 50 t each, 18 launches.
- **On the Mun it saves one launch:** it lands and gets back to Mun orbit without a tanker.
- **A new depot saves one launch or none.** Filled first, it fills both the lander and the crew ship: 14 instead of 15 with the engines, no change with the dips. It saves one because it arrives with 254 t of its own. The lander then docks once instead of six or seven times.
- V4's tankers are what cut the launches: 7 instead of 13 for a landing.

### Checked outside the game
- Rocket files, weights, tank room, standing and the gaps between docked hulls: `src/checkmoon4.py`.
- Automatic landing with V4's figures, in our simulator: 1,200 of 1,200 landed (Mun, Minmus, and the Moon with 0 and 200 t of cargo). Stopped halfway without cargo, 899 of 899 got back to orbit. With 200 t of cargo aboard 42 of 299 ran out of fuel on the way back up, because on that trip it only carries fuel for the way down.
- Automatic docking, same way: 300 of 300 docked, at up to 0.08 m/s, with at most 11 t of thruster fuel.

### Before it works in the game
- It needs a Moon lander plugin from moon-8 on, or there is no landing panel and the switch to the landing engines leaves the Raptors running.
- It needs an autopilot and fuel gauge that know both names, which start with build hud-29. With older ones the booster doesn't fly home after it lets go of them, and the gauge stays away.
- Builds before hud-29 have no autopilot for their climb. In our simulator hud-29 takes both to orbit with full tanks and the booster is caught. The mission bot can't launch them, but it can fill them once they are in orbit.
- When a V4 and a V3 ship dock side by side, the lower plates meet and the upper rods miss, because one is 18 m longer. Fuel still flows, since it goes through the lower plates.

## Install (KSP closed)
Copy `StarshipV4`, `StarshipV3`, `StarshipRefuel`, `StarshipGauge`, `StarshipFailures` and `StarshipMeasure` from `ready-to-install/GameData` into `GameData`, and the "Starship V4" rockets into the save's `Ships/VAB` (real Earth: from `Ships-real-Earth/VAB`). Launch from the launch pad's own list: it is too tall for the Vehicle Assembly Building.

The Moon lander also needs `StarshipMoon`.

Undo: delete `GameData/StarshipV4` and the rockets. V4 ships in flight would be lost.

## What the real V4 may do
[flight-forecast](../flight-forecast/README.md) predicts SpaceX's first V4 flight from how V3 flew, dated 31 December 2026, to compare with the real one.

## Rebuild and check
From `src`, after `starship-mod` and `starship-refuel`:
- `python make4.py` makes the parts and rockets.
- `python check.py` checks weights, files, nozzle room, tank room, the catch height, the belly flop and the table above.
- `python sim4.py` flies it again and writes `flights.json` (about 5 minutes, needs Mono). Run it after changing the autopilot or a figure.
- `python pictures.py` makes the pictures (bpy 4.2).
- `python makemoon4.py` makes the Moon lander and depot, after `starship-moon` is built too. `python checkmoon4.py` checks them, `node moontrip.js --write` counts the launches, `python landsim4.py` and `python docksim4.py` fly the landing and docking (need Mono), and `python moonpics4.py` makes their pictures.
