"""The flight deck's three touchscreens, drawn by code. The readings are an example: a coast at 200 km. Our own layout, no agency's or company's."""
import os, sys
from math import *
from PIL import Image, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(HERE, "..", "..", "..", "station-interior", "src"))
from screens import font, earth
W, H = 1600, 1020; BG, FG, DIM, LN, CY, GR, OR = (7, 10, 15), (234, 239, 243), (118, 133, 148), (34, 46, 58), (92, 190, 240), (96, 214, 140), (245, 140, 60)
def new(t, tabs, on):
    i = Image.new("RGB", (W, H), BG); d = ImageDraw.Draw(i); d.text((44, 34), t, font=font(44, "SemiBold"), fill=FG); d.text((W - 44, 40), "T+ 00:51:20", font=font(36), fill=DIM, anchor="ra"); d.line((0, 104, W, 104), fill=LN, width=2); w = W / len(tabs)
    for k, n in enumerate(tabs): d.rectangle((w * k + 6, H - 104, w * (k + 1) - 6, H - 8), fill=(26, 52, 70) if k == on else (16, 23, 31)); d.text((w * (k + .5), H - 56), n, font=font(34, "SemiBold"), fill=FG if k == on else DIM, anchor="mm")
    return i, d
def num(d, x, y, a, b, c, col=FG, s=82): d.text((x, y), a, font=font(30), fill=DIM); d.text((x, y + 36), b, font=font(s, "SemiBold"), fill=col); d.text((x + d.textlength(b, font=font(s, "SemiBold")) + 14, y + 36 + s * .58), c, font=font(32), fill=DIM)
def orbit():
    i, d = new("Flight path", ("Orbit", "Landing", "Docking", "Map"), 0); cx, cy, R = 560, 510, 255
    d.ellipse((cx - R, cy - R, cx + R, cy + R), fill=(18, 56, 92)); [d.arc((cx - R * k, cy - R, cx + R * k, cy + R), 0, 360, fill=(38, 84, 124), width=2) for k in (.35, .72)]; [d.line((cx - sqrt(R * R - y * y), cy + y, cx + sqrt(R * R - y * y), cy + y), fill=(38, 84, 124), width=2) for y in (-130, 0, 130)]
    r = R + 62; d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=CY, width=6); [(d.ellipse((cx + r * cos(a) - q, cy + r * sin(a) - q, cx + r * cos(a) + q, cy + r * sin(a) + q), fill=c), d.text((cx + (r + 34) * cos(a), cy + (r + 34) * sin(a)), t, font=font(30, "SemiBold"), fill=c, anchor="lm" if cos(a) > 0 else "rm")) for a, c, q, t in ((-.9, FG, 15, "Starship"), (2.5, OR, 12, "Burn"))]
    for k, q in enumerate((("Highest point", "203", "km"), ("Lowest point", "200", "km"), ("Speed", "7.79", "km/s"), ("Next burn in", "31:04", "min", OR))): num(d, 1110, 140 + 188 * k, *q)
    return i
def attitude():
    i, d = new("Flight", ("Attitude", "Belly camera", "Autopilot", "By hand"), 0); cx, cy, R = W // 2, 500, 320; b = Image.new("RGB", (2 * R, 2 * R), BG); e = ImageDraw.Draw(b); a = radians(-9); up = (sin(a), -cos(a)); rt = (cos(a), sin(a)); P = lambda u, v: (R + u * rt[0] + v * up[0], R + u * rt[1] + v * up[1]); o = -46
    e.polygon([P(-900, o), P(900, o), P(900, 900), P(-900, 900)], fill=(40, 104, 158)); e.polygon([P(-900, o), P(900, o), P(900, -900), P(-900, -900)], fill=(112, 78, 46)); e.line([P(-900, o), P(900, o)], fill=FG, width=6)
    for k in range(-5, 6):
        if k: q = o + 74 * k; w = 92 if k % 2 == 0 else 48; e.line([P(-w, q), P(w, q)], fill=FG, width=4); k % 2 == 0 and e.text(P(w + 40, q), str(abs(15 * k)), font=font(28), fill=FG, anchor="mm")
    m = Image.new("L", b.size, 0); ImageDraw.Draw(m).ellipse((0, 0, 2 * R, 2 * R), fill=255); i.paste(b, (cx - R, cy - R), m); d.ellipse((cx - R, cy - R, cx + R, cy + R), outline=LN, width=8)
    d.line((cx - 150, cy, cx - 50, cy, cx, cy + 40, cx + 50, cy, cx + 150, cy), fill=OR, width=10); d.ellipse((cx - 7, cy - 7, cx + 7, cy + 7), fill=OR)
    for k, q in enumerate((("Speed", "7,790", "m/s"), ("Height", "201.4", "km"), ("Push felt", "0.00", "g"))): num(d, 50, 160 + 220 * k, *q)
    for k, q in enumerate((("Mode", "AUTO", "", GR), ("Turning", "0.1", "deg/s"), ("Off target", "0.4", "deg"))): num(d, 1215, 160 + 220 * k, *q)
    return i
def systems():
    i, d = new("Ship", ("Overview", "Air", "Power", "Engines"), 0)
    for k, (a, v, t, c) in enumerate((("Methane", .11, "38 t", CY), ("Oxygen", .11, "137 t", CY), ("Batteries", .93, "93 %", GR), ("Drinking water", .84, "84 %", CY))): y = 150 + 92 * k; d.text((50, y), a, font=font(36), fill=FG); d.rounded_rectangle((390, y + 6, 1330, y + 42), 9, fill=(24, 33, 43)); d.rounded_rectangle((390, y + 6, 390 + 940 * v, y + 42), 9, fill=c); d.text((1550, y), t, font=font(36, "SemiBold"), fill=FG, anchor="ra")
    for k, q in enumerate((("Cabin pressure", "101.3", "kPa"), ("Oxygen", "21.0", "%"), ("Temperature", "22", "C"))): num(d, 50 + 520 * k, 545, *q)
    for k, t in enumerate(("Hatch closed", "Port closed", "Heat shield", "Flaps", "Landing legs", "Radio")): x, y = 50 + 250 * k, 740; d.rounded_rectangle((x, y, x + 236, y + 130), 12, fill=(15, 36, 26)); d.ellipse((x + 20, y + 22, x + 44, y + 46), fill=GR); d.text((x + 20, y + 72), t, font=font(29, "SemiBold"), fill=FG)
    return i
def belly():
    """the belly camera, as it would look from 200 km. Stands for a live picture"""
    i, d = new("Flight", ("Attitude", "Belly camera", "Autopilot", "By hand"), 1); i.paste(earth(W, 806), (0, 106)); ImageDraw.Draw(i).text((44, 140), "Camera under the heat shield side", font=font(34, "SemiBold"), fill=FG); return i
def make(out):
    r = {}
    for n, g in dict(c_orbit=orbit, c_att=attitude, c_sys=systems, c_belly=belly).items(): p = os.path.join(out, n + ".png"); g().save(p); r[n] = p
    return r
if __name__ == "__main__": make(sys.argv[1])
