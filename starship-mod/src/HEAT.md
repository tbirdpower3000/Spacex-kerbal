# Real re-entry heat

On the real Earth our own sums replace KSP's heat on Starship's hull and flaps. **Checked outside the game only.**

## The math, and where the calculus is

1. **How squarely a spot faces the air: a surface normal.** `s = n · v`, the dot product of the way the skin faces and the way the ship moves. Heat at the spot: `q = 0.75 · 1.7415e-4 · sqrt(air density) · speed³ · C · (0.02 + 0.98 · s^1.2)`. `C` is the shape: `1/sqrt(radius)`, times 0.72 on the long body.
2. **The average over the skin: a surface integral.** The rounded nose tip is done in spherical coordinates, `dA = R² sin φ dφ dθ`, and the rest in cylindrical ones, `dA = r dθ ds`. They meet where the tip runs into the nose cone.
3. **Heat going through a tile: the heat equation.** The flow follows the gradient, `-k ∂T/∂x`, so `ρ c ∂T/∂t = ∂/∂x (k ∂T/∂x)`. Outside, the skin also glows: `0.88 σ T⁴`. Inside sits 4 mm of steel.

## What makes it light

- The shape never changes, so `shield.py` does step 2 once, when the mod is built. It picks eight spots on the tiles of each hull part and gives each a weight. In the game the integral is a sum of a few numbers, like Gauss's rule.
- Only the direction through the tile counts, because a tile is far wider than its heat travels sideways. That leaves one dimension and 12 layers.
- One part takes about 5 microseconds for a step, on another processor thread. All patches of the nose's reference mesh take over 1,000.

## How good it is

- **Eight spots against every patch of the nose**, on two flights: hottest within 3 K, average within 9 K. Turned other ways: the hottest within about 15 K. Eight spread evenly over the whole ship miss the hottest tile by up to 354 K.
- **Against reality:** a Starship V3 peaked at [about 1,450 °C on Flight 12](https://gizmodo.com/starship-v3s-heat-shield-was-the-real-star-of-flight-12-2000763407) (1,723 K), said by Chris Hadfield without naming the spot or how it was measured. On Flight 12's own path we get 1,733 K at the nose tip (1,719 to 1,746 K with the ship leaning 70 to 50 degrees), so 10 K more. One number of unknown error, so it fits, but it can't give an accuracy figure. The webcast readings have gaps of 20 s high up.
- **Error, carried through:** the coating's share (0.6 to 1) moves the hottest figure by about -100 to +130 K, and a nose tip radius of 0.5 to 1 m by about +75 to -80 K. Together about 150 K either way at 1,841 K. Repeated runs give the same number, so precision says little here.

## Where the figures come from

| Figure | Kind |
|---|---|
| Heating constant 1.7415e-4 | Published, Sutton and Graves |
| Tile: glow 0.88, 144 kg/m³, melts at 1,978 K, softens above 1,644 K | Published for the Shuttle's [LI-900](https://tpsx.arc.nasa.gov/Material?id=1). Starship's own aren't |
| Coating 0.75 | [NASA computed](https://ntrs.nasa.gov/citations/19840002085) 34 to 40 % less heat near the Shuttle's nose and 25 % less further back. We take 25 % everywhere |
| Steel melts at 1,670 K | Textbook, 304 steel |
| Tile thickness 50 mm, nose tip radius 0.7 m, flaps, heat on the lee side, glow in space, link behind the steel | Our estimates |

## What SpaceX seems to aim for (our estimate)

| | Hottest nose tip, our sums | Heat |
|---|---|---|
| Flight 12, real path | 1,733 K | 49.7 W/cm² |
| Flight 16, real path | 1,699 K | 46.1 W/cm² |
| Our Fly home of 1 January 2027, 281 t | 1,841 K | 63.7 W/cm² |

- Only these two real re-entries are recorded all the way down, so they are the whole sample. Both come in near 1,700 K, and errors in the sums shift all three rows alike.
- **Reusable up to about 1,850 K** is our guess for the tiles. SpaceX flies them at 1,700 K, and NASA's best published reusable tile, [TUFROC](https://www.nasa.gov/general/thermal-protection-materials-branch-reusable-materials), takes 2,900 °F (1,866 K), and [at least 3,600 °F](https://ntrs.nasa.gov/citations/20190030273) (2,255 K) once. Nobody has said that Starship uses it. The limit in the game stays the Shuttle tile's 1,978 K, which lies between the two.
- Heat goes with the square root of the weight, since a heavier ship slows down in thicker air. At 165 t instead of 281 t our flight would reach about 1,720 K by that rule, not simulated.

## Files

`HeatMath.cs` the sums and the other thread. `StarshipTiles.cs` the part of it that talks to KSP. `shield.py` picks the points. `sh heattest.sh` tests it, `heatflights/` holds the three flights (seconds, m/s, kg/m³, degrees from nose to motion): ours from KSP, and Flights 12 and 16 from [Flight Replay](https://github.com/egnaro9/flight-replay) (MIT, Erik Hill).
A melted spot comes back when the game is loaded again.
