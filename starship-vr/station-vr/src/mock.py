"""The panel's pages, drawn with the same sizes as Panel.cs.  python3 mock.py -> ../pictures/panel.png   (a drawing, not a screenshot)"""
from PIL import Image, ImageDraw, ImageFont
import os, glob
K = 2600; RowH, Gap, Pad, Head, Body = .030, .005, .008, .013, .0085; F = next(iter(glob.glob('/usr/share/fonts/**/LiberationSans-Regular.ttf', recursive=True) + glob.glob('/usr/share/fonts/**/DejaVuSans.ttf', recursive=True)))
def page(title, small, lines, rows):
    W = .10 if title == '' else .20; line = Body * 1.25; h = Pad + (Head * 1.5 if title else 0) + (lines * line + Gap if lines else 0) + sum(RowH + Gap for r in rows if len(r) < 3) + Pad - Gap
    im = Image.new('RGB', (int(W * K), int(h * K)), (13, 18, 26)); d = ImageDraw.Draw(im); f = lambda s: ImageFont.truetype(F, int(s * K)); y = Pad
    def fit(t, wide): w = d.textlength(t, f(Head)); return f(Head * min(1, wide * K / w))
    if title: d.text((W * K / 2, y * K), title, 'white', fit(title, W - 2 * Pad), 'ma'); y += Head * 1.5
    if lines:
        out, cur = [], ''
        for w in small.split(' '):
            if d.textlength((cur + ' ' + w).strip(), f(Body)) > (W - 2 * Pad) * K: out.append(cur); cur = w
            else: cur = (cur + ' ' + w).strip()
        out.append(cur); assert len(out) <= lines, (small, out)
        for i, t in enumerate(out): d.text((Pad * K, (y + i * line) * K), t, 'white', f(Body))
        y += lines * line + Gap
    full = W - 2 * Pad; half = (full - Gap) / 2
    for r in rows:
        if len(r) == 3: y -= RowH + Gap
        x = Pad + (half + Gap if len(r) == 3 else 0); w = half if len(r) > 1 else full; d.rectangle([x * K, y * K, (x + w) * K, (y + RowH) * K], fill=(26, 71, 117)); d.text(((x + w / 2) * K, (y + RowH / 2) * K), r[0], 'white', fit(r[0], w - .006), 'mm'); y += RowH + Gap
    return im
P = [('Folded up', page('', '', 0, [('Station',)])), ('Near the station', page('Wheel station', '', 0, [('Dock: Small Wheel Station',), ('Go inside',), ('Close',)])),
     ('While docking', page('Coming in', '11.9 m to go, 0.0 m off centre, 0.41 m/s. Press any flight key to take over.', 4, [('Stop docking',)])), ('Docked', page('Wheel station', '', 0, [('Go inside',), ('Undock',), ('Close',)])),
     ('In the rooms', page('Greenhouse', 'Room 17 of 42. You feel 0.17 g', 2, [('< Room', 1), ('Room >', 1, 2), ('Leave the station',), ('Close',)]))]
m = 60; top = 90; S = Image.new('RGB', (sum(i.width for _, i in P) + m * (len(P) + 1), max(i.height for _, i in P) + top + m), (226, 230, 235)); d = ImageDraw.Draw(S); x = m
for n, i in P: d.text((x, 30), n, (30, 35, 45), ImageFont.truetype(F, 34)); S.paste(i, (x, top)); x += i.width + m
S.save(os.path.dirname(os.path.abspath(__file__)) + '/../pictures/panel.png'); print(S.size)
