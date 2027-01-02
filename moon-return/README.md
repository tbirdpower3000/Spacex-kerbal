# Coming home from the Moon by dipping into the air

Starship comes back from the Moon at about 11 km/s. Braking into low orbit on the engines alone takes more than half of its weight in fuel, and that fuel has to be flown up by tankers first. Here the air does most of the braking, a little at a time. Real spacecraft have done this: [Mars Reconnaissance Orbiter shrank its orbit this way in 2006](https://www.jpl.nasa.gov/news/pace-quickens-for-nasa-spacecraft-orbiting-mars/). Starship doing it is **our own idea**, not a plan SpaceX has published.

**State: flown in KSP once, at Kerbin after a Mun flyby: five dips, most heat 6.1 W/cm² ([how it went](../starship-trip/README.md#the-first-flight-in-ksp)). Real Earth: simulated only.** The [Moon trip autopilot](../starship-trip/README.md) flies it since its build trip-3: it comes home this way by itself and then offers Fly home.

## How it flies

1. At the nearest point to the planet the engines brake once, until the far end of the orbit is 20,000 km up (real Earth).
2. At the far end of every orbit a burn of a few m/s or less sets the depth of the next dip. It is as deep as the heat limit allows, but never so deep that half again as much drag would keep the ship in.
3. Belly square to the air, it dips to about 80 to 90 km. It measures how hard the air really brakes, and plans the next dip with that. Every burn is steered by where the ship really is, not by a clock.
4. If a dip turns out too hard, the engines push it out again.
5. When the far end is down to about 250 km, a last burn lifts the near end out of the air. "Fly home" takes over from there.

Every change of orbit that the air doesn't make is paid for with fuel. `starship-mod/src/autopilot/Dips.cs` holds the guidance, in plain maths without KSP.

## Simulated results

Each flight has errors the guidance isn't told about: drag 10 % below to 30 % above plan, air that is 15 % thicker or thinner from one dip to the next (one standard deviation), engines 1 % off, and the first pass 3 km too high or low. The figures are the middle one, with the lowest and highest in brackets.

| | Real Earth, cooler | **Real Earth, used** | Real Earth, too hot | Kerbin, used |
|---|---|---|---|---|
| Most heat allowed, W/cm² | 14.5 | 20 | 30 | 14.5 |
| Ships that reached low orbit | 200 of 200 | 200 of 200 | 200 of 200 | 300 of 300 |
| Dips | 25 (21 to 32) | 16 (14 to 21) | 11 (8 to 13) | 4 (2 to 6) |
| Days | 3.4 (2.8 to 4.2) | 2.1 (1.8 to 2.7) | 1.3 (1.1 to 1.6) | 0.2 (0.2 to 0.3) |
| Minutes in the air, all dips together | 204 (164 to 267) | 156 (124 to 205) | 122 (92 to 160) | 25 (11 to 37) |
| Engines, m/s | 1,126 (1,124 to 1,136) | 1,128 (1,126 to 1,138) | 1,130 (1,128 to 1,139) | 235 (231 to 293) |
| Fuel, t | 81 | 81 | 81 | 20 (20 to 25) |
| Tiles at the hottest, °C | 1,073 (1,045 to 1,098) | 1,182 (1,157 to 1,218) | 1,327 (1,290 to 1,368) | 740 (689 to 776) |

In whole Moon trips it takes a few more, 19 dips and 2.6 days.

## Does the ship survive the heat in KSP?

`heat.py` heats the parts the way KSP does, along a simulated flight without errors, and looks at the belly and the flaps:

- **At 30 W/cm²,** our first choice, the rear flaps burn up 119 of the 120 units of the backup layer under their tiles. So we gave that up, although it is a day faster.
- **At 20 W/cm²** nothing burns. The hottest skin reaches about 2,100 K of the 3,000 K it can take.
- **At 14.5 W/cm²** it is about 1,650 K at the real Earth and 1,400 K at Kerbin.

**Since the real heat** (`starship-mod/src/HeatMath.cs`) these figures are only for Kerbin. At the real Earth the deepest dip now gives 1,588 K at the nose tip at 20 W/cm², and 1,464 K at 14.5. Tiles melt at 1,978 K. At 20 that is 80 % of the limit, just where the autopilot starts to fly shallower dips, so a return can take a few dips more. Worked out with `heattest.sh`, not flown.

In the game the autopilot also reads the parts' real temperatures. If one goes over 80 % of its limit, the next dips are shallower. The heat limit is one number: `heatMost` in `Dips.cs`.

## Can it hold its belly to the air?

`HoldSim.cs` flies the ship's turning through 40 dips, with 20 to 180 t of fuel, using the flaps, wheels and weights from our failure simulator. The belly stays within 1 degree of square while it is hot.

The ship weighs 300 t on arrival at the real Earth and 320 t at Kerbin.

Engines alone need about 3,130 m/s to reach the same low orbit, which is about 175 t of fuel for the same 300 t ship.

Our tanker sums (`starship-crew/src/tankers.js`, with the engine braking cut to 1,130 m/s) come to 4 V4 tankers for the trip home where braking on the engines needs 7, and 7 V3 tankers where it needs 14.

## What it doesn't show

- **The heat is a formula, not a measurement:** Sutton and Graves's for the middle of the belly, with a 4.5 m radius and nothing for edges. `heat.py` works out KSP's own way of heating parts. In the one flight in the game it was compared with, the parts stayed cooler than it says. No dip has been flown to check it.
- **Holding the belly square is checked separately,** in `HoldSim.cs`, not in the flights above.
- **The air has no weather pattern,** only a random change per dip, and the real upper air changes more in a solar storm.
- **It takes time at the screen.** KSP only allows slow time warp (up to 4 times) in the air.
- It was tuned on these same kinds of errors. Only a flight in the game can show whether they are the right ones.

## Run it

Needs Mono. From the repository's main folder:

```sh
sh moon-return/run.sh                                   # the quick check with the heat and the flaps; GitHub runs it too
A=starship-mod/src/autopilot
mcs -optimize+ -out:/tmp/dips.exe moon-return/DipSim.cs $A/Dips.cs $A/Core.cs $A/Climb.cs $A/Guard.cs $A/Home.cs $A/Ship.cs
mono /tmp/dips.exe Earth 60 20000 20                    # planet, flights, far end after braking (km), most heat (W/cm2)
mono /tmp/dips.exe Earth 1 20000 20 trace             # one flight without errors, dip by dip
```
