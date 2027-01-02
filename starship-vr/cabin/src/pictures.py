"""python pictures.py [flight|crew|launch|cutaway|belly]... -> ../pictures. QUICK=1 for a fast small look."""
import time
from cabin import *
Q = bool(os.environ.get("QUICK")); OUT = "/tmp/cab" if Q else os.path.join(HERE, "..", "pictures"); os.makedirs(OUT, exist_ok=True); os.environ["OUT"] = OUT
V = {  # eye, look at, field of view, exposure, what to build
 "flight": ((1.15, -.02, D2 + 2.0), (-1.7, 0, D2 + .62), 88, .9, dict(people2=(1, 2))),
 "pilot": ((.50, .40, D2 + 1.30), (-1.6, .16, D2 + .74), 92, .8, {}),
 "crew": ((-3.75, -1.55, 1.66), (1.3, .55, .86), 88, .8, dict(people1=(2, 5))),
 "room": ((-3.3, -2.3, D2 + 1.66), (.9, .5, D2 + .82), 88, .9, dict(people2=(1, 2))),
 "launch": ((2.3, -2.5, D2 + 1.55), (-.2, .15, D2 + .65), 76, .9, dict(tilt=pi / 2, people2=(1, 2), mid="c_att")),
 "cutaway": ((-4.4, -11.6, 3.9), (0, 0, 1.62), 62, .6, dict(section=(190, 330), people1=(2, 5), people2=(1, 2)))}
def label(path):
    """names on the cutaway"""
    from PIL import Image, ImageDraw; from displays import font; from bpy_extras.object_utils import world_to_camera_view as wc
    bpy.context.view_layer.update(); i = Image.open(path).convert("RGB"); w, h = i.size; d = ImageDraw.Draw(i); k = w / 1600
    L = (("4 seats, 3 screens", (-.55, -1.0, D2 + 1.0), 0), ("11 windows", (*W(141, 3.3)[:2], 3.3), 0), ("Hatch", (*W(180, 1.0)[:2], 1.3), 0), ("12 seats", (-2.1, -1.6, .35), 0), ("Ladder", (3.2, -.2, 1.2), 1), ("Galley", (3.25, -1.5, 1.0), 1), ("Cupboards", (*W(-20, 2.9, .5)[:2], D2 + .6), 1), ("Crew docking port", (*W(126, 1.0)[:2], 1.0), 0))
    for side in (0, 1):
        q = sorted((1 - wc(bpy.context.scene, bpy.context.scene.camera, Vector(p)).y, wc(bpy.context.scene, bpy.context.scene.camera, Vector(p)).x, t) for t, p, s in L if s == side); last = -9
        for y, x, t in q: Y = max(y * h, last + 62 * k); last = Y; X = 30 * k if side == 0 else w - 30 * k; f = font(int(25 * k), "SemiBold"); d.text((X, Y), t, font=f, fill=(235, 240, 244), anchor="lm" if side == 0 else "rm"); tw = d.textlength(t, font=f) + 14 * k; d.line((X + (tw if side == 0 else -tw), Y, x * w, y * h), fill=(245, 140, 60), width=max(1, int(2.5 * k))); r = 5 * k; d.ellipse((x * w - r, y * h - r, x * w + r, y * h + r), fill=(245, 140, 60))
    i.save(path)
if __name__ == "__main__":
    for v in sys.argv[1:]:
        t = time.time(); e, a, f, x, kw = V[v]; S = kit.S; cutaway = v == "cutaway"; S.reset((-.25, -.6, .75) if not cutaway else (-.3, -.9, .55), 4., .01 if not cutaway else .5); cutaway or S.earth((-1, .25, -.62), seed=.3)
        mm = mats(); ms = build(**kw); n = 0
        for i, q in enumerate(ms): n += sum(len(g) - 2 for d in q.d.values() for g in d[1]); q.objs("m%d" % i, mm)
        print(v, "triangles", n, "built", round(time.time() - t), "s", flush=True)
        bpy.app.handlers.render_pre.append(lambda *_: setattr(bpy.context.scene.cycles, "max_bounces", 5 if Q else 7))
        if Q: os.environ["SPP"] = "24"
        S.shoot(v, e, a, f, (800, 450) if Q else (1600, 900), (0, 0, 1), 48, x); os.replace(os.path.join(OUT, "steel_" + v + ".png"), os.path.join(OUT, v + ".png")); cutaway and label(os.path.join(OUT, v + ".png")); print("done", round(time.time() - t), "s", flush=True)
