# Coming home from the Moon by dipping into the air

Starship comes back from the Moon at about 11 km/s. Braking into low orbit on the engines alone takes more than half of its weight in fuel, and that fuel has to be flown up by tankers first. Here the air does most of the braking, a little at a time. Real spacecraft have done this: [Mars Reconnaissance Orbiter shrank its orbit this way in 2006](https://www.jpl.nasa.gov/news/pace-quickens-for-nasa-spacecraft-orbiting-mars/). Starship doing it is **our own idea**, not a plan SpaceX has published.

**State: flown in our simulator only. It isn't in the game: no button calls it yet.**

## How it flies

1. At the nearest point to the planet the engines brake once, until the far end of the orbit is 20,000 km up (real Earth).
2. At the far end of every orbit a burn of a few m/s or less sets the depth of the next dip. It is as deep as the heat limit allows, but never so deep that half again as much drag would keep the ship in.
3. Belly square to the air, it dips to about 80 to 90 km. It measures how hard the air really brakes, and plans the next dip with that.
4. If a dip turns out too hard, the engines push it out again.
5. When the far end is down to about 250 km, a last burn lifts the near end out of the air. "Fly home" takes over from there.

Every change of orbit that the air doesn't make is paid for with fuel. `starship-mod/src/autopilot/Dips.cs` holds the guidance, in plain maths without KSP.

## Simulated results

Each flight has errors the guidance isn't told about: drag 10 % below to 30 % above plan, air that is 15 % thicker or thinner from one dip to the next (one standard deviation), engines 1 % off, and the first pass 3 km too high or low. The figures are the middle one, with the lowest and highest in brackets.

| | Real Earth, cooler | Real Earth, faster | Kerbin |
|---|---|---|---|
| Most heat allowed, W/cm² | 14.5 | 30 | 14.5 |
| Ships that reached low orbit | 200 of 200 | 200 of 200 | 300 of 300 |
| Dips | 25 (21 to 31) | 11 (9 to 14) | 4 (2 to 6) |
| Days | 3.3 (2.7 to 4.2) | 1.3 (1.1 to 1.7) | 0.2 (0.2 to 0.3) |
| Minutes in the air, all dips together | 206 (166 to 256) | 123 (85 to 158) | 25 (11 to 38) |
| Engines, m/s | 1,126 (1,124 to 1,127) | 1,130 (1,128 to 1,131) | 233 (229 to 292) |
| Fuel, t | 81 | 81 to 82 | 20 (20 to 25) |
| Tiles at the hottest, °C | 1,074 (1,047 to 1,101) | 1,329 (1,286 to 1,373) | 739 (685 to 778) |

The faster one is the default, because it takes half the time at the screen. The cooler one is one number: `heatMost` in `Dips.cs`.

The ship weighs 300 t on arrival at the real Earth and 320 t at Kerbin.

Engines alone need about 3,130 m/s to reach the same low orbit, which is about 175 t of fuel for the same 300 t ship.

Our tanker sums (`starship-crew/src/tankers.js`, with the engine braking cut to 1,130 m/s) come to 4 V4 tankers for the trip home where braking on the engines needs 7, and 7 V3 tankers where it needs 14.

## What it doesn't show

- **The heat is a formula, not a measurement:** Sutton and Graves's for the middle of the belly, with a 4.5 m radius and nothing for edges, flaps or KSP's own way of heating parts.
- **Holding the belly square is assumed.** The flaps and thrusters that must do it aren't in this simulator.
- **The air has no weather pattern,** only a random change per dip, and the real upper air changes more in a solar storm.
- **It takes time at the screen.** KSP only allows slow time warp (up to 4 times) in the air.
- It was tuned on these same kinds of errors. Only a flight in the game can show whether they are the right ones.

## Run it

Needs Mono. From the repository's main folder:

```sh
sh moon-return/run.sh                                   # the quick check, under half a minute; GitHub runs it too
A=starship-mod/src/autopilot
mcs -optimize+ -out:/tmp/dips.exe moon-return/DipSim.cs $A/Dips.cs $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs
mono /tmp/dips.exe Earth 60 20000 14.5                  # planet, flights, far end after braking (km), most heat (W/cm2)
mono /tmp/dips.exe Earth 1 20000 14.5 trace             # one flight without errors, dip by dip
```
