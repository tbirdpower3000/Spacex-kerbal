"""Writes PARTS.md from out/parts.csv, so the list always matches the build."""
import csv, os, sys
sys.path.insert(0, os.path.dirname(__file__)); import spec
root = os.path.join(os.path.dirname(__file__), ".."); R = list(csv.DictReader(open(os.path.join(root, "out", "parts.csv"))))
same = abs(spec.SCALE - 1) < 1e-9
o = ["# Starship parts list", "", "Every part is our own model, built from code. " + ("In-game sizes are the real sizes: the hull is 9 m wide." if same else f"The hull is {spec.GAME_DIAMETER:g} m wide in game."),
     "", "| # | Part | Vehicle | Used on the stack | Longest side in game | Based on |", "|---|---|---|---|---|---|"]
for i, r in enumerate(R, 1):
    g = max(float(r[f"game {a} m"]) for a in "xyz"); n = r["used on full stack"]
    o.append(f"| {i} | {r['name']} | {r['vehicle']} | {n if n != '0' else 'optional'} | {g:.1f} m | {'real V3' if r['basis'] == 'V3' else 'our own design'} |")
o += ["", "## What's accurate and what isn't", "", "- Overall height, hull width, flap span and engine counts use published figures, and the model matches them.",
      "- Smaller details, such as fin, flap and nose shapes, are estimates measured from photos (most within 0.1 to 0.8 m).", "- The legs, crew cabin and steering thruster don't exist on the real V3. We designed them for KSP.", "",
      "Figures: https://github.com/spacecraft-models/starship/blob/main/dimensions.md, main sizes cross-checked with https://en.wikipedia.org/wiki/SpaceX_Starship", "",
      "## Rebuild it", "", "1. Python 3.11: `pip install bpy==4.2.0` (Blender, which also brings numpy).", "2. `python src/build.py` makes every model and texture in `out/`.", "3. `python src/testpart.py` makes the test tank for KSP in `out/test/`.",
      "4. `python src/partslist.py` rewrites this list.", "5. `python src/render.py out pictures stack sheet engines landed` makes the pictures.", "", "To change the in-game size, edit `GAME_DIAMETER` in `src/spec.py` and run the steps again."]
open(os.path.join(root, "PARTS.md"), "w").write("\n".join(o) + "\n")
