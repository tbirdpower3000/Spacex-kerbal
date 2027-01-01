"""How moving the landing spot will look: the lander over made-up ground, with the markers and the panel that Choosing.cs draws.
A drawing, not a screenshot of the game.  python spotpic.py  (Python 3.11 with bpy and Pillow)  ->  ../pictures/spot.png"""
import math
import sys

import numpy as np

SMALL = "small" in sys.argv
sys.argv = ["pictures.py"]
import pictures as pic  # noqa: E402
import bpy  # noqa: E402
from bpy_extras.object_utils import world_to_camera_view  # noqa: E402
from mathutils import Vector  # noqa: E402
from PIL import Image, ImageDraw, ImageFont  # noqa: E402

W, H = 1600, 900
UP = 300  # m of air under the soles
NOW, NEW = (12, 10), (152, 79)  # m: where it was going, and where it is sent
GREEN, YELLOW = (89, 255, 115), (255, 217, 51)
FONT = "/usr/share/fonts/truetype/liberation/LiberationSans-%s.ttf"


def height(x, y):
    """m: made-up ground with craters, smooth where the two spots are."""
    rng = np.random.default_rng(8)
    h = -UP + 9 * np.sin(x / 190 + 1) * np.cos(y / 230) 
    far = np.hypot(x, y)
    h = h + np.clip((far - 900) / 2200, 0, 1) ** 1.4 * 420 * (.55 + .45 * np.sin(x / 520 + 1) * np.cos(y / 610))
    for _ in range(900):
        reach = rng.choice([250, 700, 2400])
        cx, cy = rng.uniform(-1, 1, 2) * reach
        c = reach / 250 * rng.pareto(2.2) * 4 + 2
        c = min(c, 130)
        if min(math.hypot(cx - a, cy - b) for a, b in (NOW, NEW)) < c * 1.5 + 22:
            continue
        d = np.hypot(x - cx, y - cy) / c
        h = h + c * .17 * np.where(d < 1, d * d - .75, .25 * np.exp(-(d - 1) * 3.5))
    return h


def ground():
    """The mesh of that ground, finest in the middle."""
    n = 640
    g = np.linspace(-1, 1, n)
    g = np.sign(g) * (.12 * np.abs(g) + .88 * np.abs(g) ** 2.6) * 4000
    x, y = np.meshgrid(g, g)
    points = np.column_stack([x.ravel(), y.ravel(), height(x, y).ravel()])
    i = (np.arange(n - 1)[:, None] * n + np.arange(n - 1)).ravel()
    mesh = bpy.data.meshes.new("spots")
    mesh.from_pydata(points.tolist(), [], np.column_stack([i, i + 1, i + n + 1, i + n]).tolist())
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    old = bpy.data.objects["moon"]
    mesh.materials.append(old.data.materials[0])
    bpy.data.objects.remove(old)
    bpy.context.collection.objects.link(bpy.data.objects.new("spots", mesh))


def seen(x, y, z):
    """Where a place is in the picture, in pixels."""
    at = world_to_camera_view(bpy.context.scene, bpy.context.scene.camera, Vector((x, y, z)))
    return at.x * W, (1 - at.y) * H


def mark(draw, place, colour, words):
    """The ring and the post, as Choosing.cs draws them: 15 m wide, and never under 14 pixels."""
    x, y = place
    z = float(height(np.float64(x), np.float64(y)))
    far = (Vector((x, y, z)) - bpy.context.scene.camera.location).length
    size = max(15, 14 * far * 2 * math.tan(bpy.context.scene.camera.data.angle_y / 2) / H)
    ring = [seen(x + math.cos(a) * size, y + math.sin(a) * size, z) for a in np.linspace(0, 2 * math.pi, 33)]
    top = seen(x, y, z + 2 * size)
    draw.line(ring, fill=colour, width=3, joint="curve")
    draw.line([seen(x, y, z), top], fill=colour, width=2)
    draw.text((top[0] + 6, top[1] - 10), words, fill=colour, font=ImageFont.truetype(FONT % "Regular", 20))


def panel(draw, lines):
    """The panel, with the words of Landing.cs and Choosing.cs."""
    left, top, wide = W - 430, 200, 380
    text, bold = ImageFont.truetype(FONT % "Regular", 17), ImageFont.truetype(FONT % "Bold", 17)
    draw.rounded_rectangle((left, top, left + wide, top + 74 + 23 * len(lines) + 128), 8, fill=(38, 43, 48, 235), outline=(95, 105, 112), width=2)
    draw.text((left + wide / 2, top + 16), "Automatic landing", fill=(190, 225, 90), font=bold, anchor="mm")
    y = top + 38
    for kind, line in lines:
        colour = {"asked": YELLOW, "said": GREEN}.get(kind, (225, 228, 230))
        draw.text((left + 16, y), line, fill=colour, font=bold if kind == "bold" else text)
        y += 23
    y += 6
    for box, words in ((True, "Pick it with the mouse"), (True, "Skip the waits with time warp")):
        draw.rectangle((left + 18, y + 3, left + 32, y + 17), outline=(170, 175, 180), width=2)
        draw.text((left + 42, y), words, fill=(225, 228, 230), font=text)
        y += 26
    for words in ("Abort: back to orbit (about 73 t of 139 t)", "Stop"):
        draw.rounded_rectangle((left + 14, y + 4, left + wide - 14, y + 34), 5, fill=(70, 78, 84), outline=(110, 120, 128))
        draw.text((left + wide / 2, y + 19), words, fill=(235, 238, 240), font=text, anchor="mm")
        y += 36


def words(to_go, left, kind, last):
    """Numbers from one simulated move on the Mun, 381 m up."""
    return [
        ("bold", "Coming down"),
        ("", f"381 m up, {to_go} m to go, 24.0 m/s down,"),
        ("", "1 m/s along. Any flight key gives you the ship."),
        ("bold", "Landing spot: slope 0 degrees"),
        ("", f"You can move it for about {left} s more."),
        ("", "Keys I, J, K, L: 20 m a press."),
        (kind, last),
    ]


def main():
    small = SMALL
    pic.r.PICS = pic.PICS
    pic.moon(-UP, (66, 0, 35))
    ground()
    pic.ship(1, 1)
    res = (W // 2, H // 2) if small else (W, H)
    pic.r.shoot("spot", (-95, -165, 150), (48, 30, -122), 58, res)
    picture = Image.open(pic.PICS + "/spot.png").convert("RGB").resize((W, H))
    both = Image.new("RGB", (W, 2 * H + 10), (255, 255, 255))
    for k, moved in enumerate((False, True)):
        half = picture.copy()
        draw = ImageDraw.Draw(half, "RGBA")
        mark(draw, NEW if moved else NOW, GREEN, "156 m" if moved else "16 m")
        if not moved:
            mark(draw, NEW, YELLOW, "")
        panel(draw, words(156, 50, "said", "Moved 156 m: 5.3 t of fuel more.") if moved else words(16, 19, "asked", "Working out the way there"))
        draw.text((20, H - 32), "A drawing, not a screenshot of the game", fill=(200, 200, 200), font=ImageFont.truetype(FONT % "Regular", 18))
        title = "2. The ship goes there" if moved else "1. You move the spot"
        draw.text((20, 16), title, fill=(255, 255, 255), font=ImageFont.truetype(FONT % "Bold", 30))
        both.paste(half, (0, k * (H + 10)))
    both.save(pic.PICS + "/spot.png")


if __name__ == "__main__":
    main()
