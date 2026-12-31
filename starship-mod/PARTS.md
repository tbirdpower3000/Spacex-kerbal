# Starship parts list

Every part is our own model, built from code. In-game sizes are the real sizes: the hull is 9 m wide.

| # | Part | Vehicle | Used on the stack | Longest side in game | Based on |
|---|---|---|---|---|---|
| 1 | Nose cone | Starship | 1 | 13.7 m | real V3 |
| 2 | Payload bay | Starship | 1 | 9.1 m | real V3 |
| 3 | Crew cabin (swaps with the payload bay) | Starship | optional | 9.2 m | our own design |
| 4 | Main tank | Starship | 1 | 25.6 m | real V3 |
| 5 | Engine section | Starship | 1 | 9.3 m | real V3 |
| 6 | Forward flap, left | Starship | 1 | 6.4 m | real V3 |
| 7 | Forward flap, right | Starship | 1 | 6.4 m | real V3 |
| 8 | Rear flap | Starship | 2 | 16.2 m | real V3 |
| 9 | Sea-level Raptor 3 | Starship | 3 | 2.9 m | real V3 |
| 10 | Vacuum Raptor 3 | Starship | 3 | 4.4 m | real V3 |
| 11 | Fold-out landing leg | Starship | 4 | 5.9 m | our own design |
| 12 | Top section with hot-staging truss | Super Heavy | 1 | 10.3 m | real V3 |
| 13 | Main tank with chines | Super Heavy | 1 | 57.0 m | real V3 |
| 14 | Engine section | Super Heavy | 1 | 9.3 m | real V3 |
| 15 | 33-Raptor cluster | Super Heavy | 1 | 10.0 m | real V3 |
| 16 | Grid fin | Super Heavy | 3 | 4.2 m | real V3 |
| 17 | Fold-out landing leg | Super Heavy | 4 | 10.0 m | our own design |
| 18 | Steering thruster | Both | 12 | 1.1 m | our own design |

## What's accurate and what isn't

- Overall height, hull width, flap span and engine counts use published figures, and the model matches them.
- Smaller details, such as fin, flap and nose shapes, are estimates measured from photos (most within 0.1 to 0.8 m).
- The legs, crew cabin and steering thruster don't exist on the real V3. We designed them for KSP.

Figures: https://github.com/spacecraft-models/starship/blob/main/dimensions.md, main sizes cross-checked with https://en.wikipedia.org/wiki/SpaceX_Starship

## Rebuild it

1. Python 3.11: `pip install bpy==4.2.0` (Blender, which also brings numpy).
2. `python src/build.py` makes every model and texture in `out/`.
3. `python src/testpart.py` makes the test tank for KSP in `out/test/`.
4. `python src/partslist.py` rewrites this list.
5. `python src/render.py out pictures stack sheet engines landed` makes the pictures.

To change the in-game size, edit `GAME_DIAMETER` in `src/spec.py` and run the steps again.
