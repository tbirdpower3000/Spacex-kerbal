# Making models and getting them to work in KSP

The whole route: real figures, a model built by code, a KSP part, checks, and a test in the game. It is written from what we did for Starship, the Moon lander and the F-104, including what went wrong.

The rules behind it are in [DNA.md](DNA.md). In short: real size, our own shapes, everything made by a script, and an honest line between "checked on paper" and "flown".

## The route in short

1. Collect real figures, with sources.
2. Build the shape in code, in real metres.
3. Render pictures and compare them with photos.
4. Cut it into parts, then write the `.mu` model and the `.cfg` settings.
5. Run checks outside the game.
6. Prove one plain part in KSP before adding detail.
7. Fly it, read the log, fix, repeat.

No Unity is needed. Our scripts write KSP's model format directly.

## 1. Set up

```sh
python3.11 -m venv env && . env/bin/activate
pip install -r requirements.txt     # numpy and scipy: enough to build parts
pip install bpy==4.2.0              # Blender as a Python package: for pictures, or to use a Blender model
```

Compiling a plugin also needs Mono and your own copy of KSP. See the README.

## 2. Figures first

- Find length, width, height and weight before drawing anything. Check the main ones against a second source.
- Put them in one file, like `starship-mod/src/spec.py`. Every other script reads from it.
- Tag each number: `P` published, `E` estimated, `D` our own design. Write the source at the top.
- If a figure can't be found, say so. Never make one up.

## 3. Build the shape

Pick the route that fits.

### Route A: draw it straight from numbers

Best for rockets and buildings. Used for Starship, Starbase and the Moon lander.

The tools are in `starship-mod/src/meshkit.py`:

| Tool | Makes |
|---|---|
| `rev` | A profile turned round an axis: tanks, noses, nozzles |
| `tube`, `torus` | Pipes, struts, rings |
| `hexa`, `rbox` | Boxes, and boxes on the hull at an angle |
| `slab` | Flat panels with rounded edges: flaps, fins |
| `Mesh.join`, `mirror_y` | Copies, turned or mirrored |

Work in real metres with z up. The heat shield side of Starship is +x.

### Route B: start from a Blender model

Best for planes and other curved shapes, or when a model already exists. Used for the F-104, which came from the GEO-VR project. See `f104/src/shape.py`.

1. Run the model's own script to get its geometry. Don't change that script.
2. Give every face to a part: cockpit, body, wing, flap. Cut the body just behind a panel line, where a seam looks natural.
3. Close the open edges the cuts leave.
4. Unwrap all parts onto one texture sheet and paint the materials into it.
5. Save points, normals, texture positions and triangles in one `.npz` file. Later steps need only that, so Blender runs again only when the shape changes.

### For both

- The same input must give the same files. No dates and no unseeded random numbers.
- Keep a part under 65,000 points. The model writers stop above that.
- Few parts beat many. Starship's 33 booster engines are one part, which is easier on the frame rate.
- Any piece that moves needs its own mesh, hinge point and hinge line.

## 4. Look at it

Render the finished pieces, assembled, and open every picture yourself. Compare proportions first, then what people recognise first: windows, flaps, nozzles, colours. Fix the worst two or three things and render again.

`starship-mod/src/render.py` and `f104/src/pictures.py` are examples. Render the files the game will get, not the drawing they came from, so that mistakes in the export show.

Also check size in code. `build.py` stops when a main size is more than 2 % off.

## 5. Turn it into a KSP part

A part is a folder in `GameData` with a model (`.mu`), a texture (`.png`) and settings (`.cfg`).

### Axes

| | Our scripts | KSP (Unity) |
|---|---|---|
| Up | z | y |
| Handedness | right | left |

Swap y and z in every point and normal, and reverse the order of each triangle. `muwrite.py` does both. Because the axes are mirrored, **angles turn the other way in KSP**.

### The model file

`muwrite.build()` takes the mesh and these extras:

| Extra | What it is for | Rule |
|---|---|---|
| Colliders | The solid shape KSP uses for touching | Simple and convex, under 256 triangles, faces outward. Never the detailed mesh |
| `thrustTransform` | Where an engine pushes | Its local +z points along the exhaust. In an engine that steers, it must hang **under** `gimbal` |
| `RCSthruster` | Steering thruster nozzles | Its local **+y** points along the exhaust, not +z |
| Hinges | Flaps, legs, doors | `muwrite.py` turns each piece about its own +y. KSP's own `ModuleControlSurface` turns its piece about +x, so the F-104's are built that way |
| `Airlock`, `Ladder` | Crew hatch | Trigger boxes on layer 21, with +z facing the hull |

`f104/src/mutree.py` is a second writer, for parts with pieces inside pieces.

### The texture

- Colour goes in the RGB channels, shine in the alpha channel. A second file ending in `_NRM` holds the surface bumps.
- KSP has no mirror metal. Paint bare metal a little darker and give it strong shine.
- Textures from `textures.py` keep 16 plain colours in a strip along the bottom. `sw("steel")` points a face at one of them.
- Engines, grid fins, legs and thrusters are different: they are in the `FINE` list in `parts.py`, so every face points at a patch of real texture (`PATCH` in `meshkit.py`, painted by `fine()` in `textures.py`) with its own bumps. The heat colours and soot are our own drawing. To give another small part the same, add its name to `FINE`.
- A part made of many short pieces, like the grid fin, needs an even patch. Strong stains break up at every piece and look like camouflage.

### The settings file

| Setting | Why |
|---|---|
| `scale = 1.0` and `rescaleFactor = 1.0` | Without them KSP makes the part 1.25 times larger |
| `name` without `_` | Rocket files don't allow it there. We use `StarshipV3.shipTank` |
| `node_stack_top`, `node_stack_bottom` | Where parts join: position, direction, size. In KSP's axes |
| `node_attach`, `attachRules` | How it sticks to the side of another part |
| `CoMOffset`, `CoPOffset`, `CoLOffset` | Where weight, drag and lift act, if not at the part's origin |
| `DRAG_CUBE` | How the air sees the part. Write it yourself with `dragcube.py` |
| `RESOURCE` | Fuel. One unit of LiquidFuel or Oxidizer weighs 5 kg |

Real-Earth figures go in a separate patch with `:NEEDS[RealSolarSystem]`, so plain KSP ignores them.

### The ready-made craft

`craft()` in `kspparts.py` writes the `.craft` file. The first part is the root, and every other part hangs from its parent. The script stops if two joined nodes don't meet. Craft files keep their own fuel amounts, so real-Earth craft need their own files.

## 6. A complete small example

This makes a working fuel tank, 2.5 m wide and 4 m tall. Save it as `first_part.py` in the top folder of this repository and run `python first_part.py`. It writes `GameData/MyFirstPart`.

```python
import os, sys, numpy as np
from math import cos, sin, pi
sys.path.insert(0, "starship-mod/src")
import meshkit, muwrite, dragcube, textures
from build import png
from kspparts import block

R, H, FUEL = 1.25, 4.0, 1440                      # metres, metres, units of 5 kg
out = "GameData/MyFirstPart"; os.makedirs(out, exist_ok=True)

# 1. shape: a profile turned round the z axis, with a dark band at each end
m = meshkit.rev(meshkit.Mesh(), [(R, 0), (R, .15), (R, H - .15), (R, H)], n=48, uv=["dark", "steel", "dark"], caps=("dark", "dark"))
P, N, U, T = m.arrays()

# 2. texture: 16 plain colours in the bottom strip; alpha is shine
img = np.zeros((256, 256, 4), np.uint8)
for name, i in meshkit.S.items(): img[-16:, i * 16:(i + 1) * 16] = textures.COL[name]
png(out + "/tank_c.png", img)

# 3. collider: a plain 24-sided drum, faces outward
K = 24
C = np.array([(R * cos(2 * pi * i / K), R * sin(2 * pi * i / K), z) for z in (0, H) for i in range(K)])
F = [t for i in range(K) for t in ((i, (i + 1) % K, K + (i + 1) % K), (i, K + (i + 1) % K, K + i))]
F += [(0, i + 1, i) for i in range(1, K - 1)] + [(K, K + i, K + i + 1) for i in range(1, K - 1)]
v = C[np.array(F)]; n = np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0])
assert ((v.mean(1) - C.mean(0)) * n).sum(1).min() > 0 and len(F) < 256

# 4. model file, with the part's origin at its middle
mid = np.array((0, 0, H / 2))
muwrite.build(out + "/tank.mu", "tank", (P, N, U, T), 1.0, mid, ["tank_c"], shader="KSP/Specular", colliders=[(C, F)])

# 5. settings
cfg = [("name", "MyFirstPart.tank"), ("module", "Part"), ("author", "me"), ("MODEL", [("model", "MyFirstPart/tank")]),
    ("scale", 1.0), ("rescaleFactor", 1.0),
    ("node_stack_top", f"0.0, {H / 2}, 0.0, 0.0, 1.0, 0.0, 2"), ("node_stack_bottom", f"0.0, {-H / 2}, 0.0, 0.0, -1.0, 0.0, 2"),
    ("node_attach", f"0.0, 0.0, {-R}, 0.0, 0.0, 1.0"), ("attachRules", "1,1,1,1,0"),
    ("TechRequired", "start"), ("entryCost", 0), ("cost", 2000), ("category", "FuelTank"), ("subcategory", 0),
    ("title", "My First Tank"), ("manufacturer", "Me"), ("description", "A test part."), ("mass", .8),
    ("dragModelType", "default"), ("maximum_drag", .2), ("minimum_drag", .2), ("angularDrag", 2), ("crashTolerance", 10),
    ("breakingForce", 2000), ("breakingTorque", 2000), ("maxTemp", 2000), ("bulkheadProfiles", "size2, srf"),
    ("DRAG_CUBE", [("cube", dragcube.cube("Default", P[T], mid)[0])])]
cfg += [("RESOURCE", [("name", r), ("amount", a), ("maxAmount", a)]) for r, a in (("LiquidFuel", round(FUEL * .45)), ("Oxidizer", round(FUEL * .55)))]
open(out + "/tank.cfg", "w", newline="\n").write(block("PART", cfg, 0) + "\n")
print("made", sorted(os.listdir(out)), len(T), "triangles")
```

This example's files have been checked outside the game, not loaded in KSP. Copy `GameData/MyFirstPart` into KSP's `GameData`, start the game, and look under Fuel Tanks. For a real part of the mod, add it to the scripts in its system's folder instead.

## 7. Moving parts and plugins

Use KSP's own modules where they do the job: engines, gimbals, docking ports, decouplers, ordinary control surfaces. Write a small plugin only when they don't.

| We needed | KSP's own module | What we did |
|---|---|---|
| Plane flaps, ailerons, rudder | `ModuleControlSurface` | Used it, plus a small fix for the opening direction |
| Starship's folding flaps | None that folds like them | `StarshipV3.cs` |
| Belly tiles that shield one side | Heats the whole part evenly | `StarshipTiles.cs` |
| More than two engine sets | `MultiModeEngine` handles two | A third set, lit by our autopilot |
| Legs, lift, solar arrays on the lander | None that fits these shapes | `StarshipMoon.cs` |

- Give the plugin a log tag, such as `[StarshipV3]`, and log the numbers you will want after a test: height, speed, angles, temperatures.
- Put the maths in a file with no KSP code in it, so that a simulator can run it too. The autopilot and the docking are built that way.

## 8. Check outside the game

A game start takes minutes and these take seconds. Run the ones that fit, and write a new one when a mistake gets through.

| Check | Question |
|---|---|
| `build.py` | Do the main sizes match the published ones? |
| `stats.py` | Can the rocket lift off, reach orbit and land? |
| `gimbalcheck.py` | Does each steering engine really steer? |
| `turncheck.py`, `rcscheck.py` | Does it turn and slide at a sensible rate? |
| `balance.py` | Can the flaps hold the belly flop? |
| `heatcheck.py` | How hot does it get coming home, in KSP's own sums? |
| `heattest.sh` | And with our real heat, on recorded flights? |
| `f104/src/check.py` | Do all faces look outward, are left and right mirrored, do the wheels touch together, does it fly? |

`sh build.sh` runs the ones that need nothing but the repository.

## 9. Test in KSP

1. **Close KSP**, then copy the folder into `GameData`. KSP reads parts only at start.
2. **Start with one plain part.** We put a single tank in the game first. It showed that the format works and how large 9 m looks.
3. Start the game and search `KSP.log` for your part's name, your plugin's tag, and errors. A part that fails to load is simply missing from the list.
4. Look at it: size, texture, seams, and whether it joins where it should.
5. Put it on the pad and wait 10 seconds. Does anything fall off or shake?
6. Fly it, changing one thing at a time. Then read the log again.
7. Write down what was flown and what wasn't, in the table in [DNA.md](DNA.md).

The full Starship doesn't fit in the Vehicle Assembly Building. Launch it from the launch pad's own list.

## 10. Mistakes we made, and the fix

| What happened | Why | Fix |
|---|---|---|
| Starship's engines never steered | `thrustTransform` sat beside `gimbal`, not under it | Hang it under `gimbal`. `gimbalcheck.py` tests this |
| Thrusters fell off on the pad | They were strutted. KSP gives such small parts (`PhysicsSignificance = 1`) no body of their own, so the strut sat on the root part and broke when KSP let go of the ground. Found in KSP's code; the cure is not yet confirmed in the game | Never autostrut a part with `PhysicsSignificance = 1` |
| A changed part still flew like the old one | KSP keeps old drag figures in `PartDatabase.cfg` | Write `DRAG_CUBE` in the settings |
| The ship was very hard to roll | The engine fault above, and weak reaction wheels for its weight | Fix the engines, raise the wheels, check with `turncheck.py` |
| The ship nearly overheated coming home | KSP doesn't know that one side is tiled | Our tile plugin |
| Batteries ran flat on a long trip | Nothing made power | A steady power supply in the nose |
| Launching from Starbase failed | KSP finds a site by `facilityName`, but wants `name` to be `LaunchPad` | Set both |
| The booster swayed in a circle while landing | Swinging the engines to turn it also pushes it sideways | Steer the point that doesn't feel the push |
| The booster bounced off the catch arms | Stiff arms, heavy booster | Arms that give way and slow it down |
| Flaps or air brakes may open the wrong way on one side (F-104) | The same part is turned over for the other side | A small plugin checks and flips them. Not yet seen in the game |
| Dark wedges on the F-104's cut edges | The hole was closed with triangles to one middle point, and the cut turns a corner | Join one skin straight to the other |
| Copying files failed | KSP was running | Copy only while it is closed |

Add a row when a new one costs you time.

## Before you call it done

- [ ] Every figure has a tag and a source
- [ ] One command remakes it, and gives the same files twice
- [ ] Main sizes within 2 % of the published ones
- [ ] Pictures of the finished files looked at, against photos
- [ ] `rescaleFactor = 1.0`, simple colliders, `DRAG_CUBE` in the settings
- [ ] The checks pass
- [ ] Loaded in KSP with no errors in the log
- [ ] No logos, no art from others, "unofficial and fan-made" in the description
- [ ] `build.sh`, `tools/assemble.py`, `.gitignore` and the README know about any new folder
- [ ] DNA.md says what it is, its numbers, and whether it has been flown
