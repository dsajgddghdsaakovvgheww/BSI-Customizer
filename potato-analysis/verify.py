#!/usr/bin/env python3
"""Render EXACTLY what the new shader Block does, including the slider mapping.

weights[10] = coarseness/100 as a 0..1 float
sigma = w*w*.09 + .012
3x3 taps at +-2 texels, weight = exp(-|tap-c|^2/sigma - (dx^2+dy^2)*.35)
"""
import math
from PIL import Image

SRC = "image-search/free-fire-max-gameplay-screenshot-pc-emu-1.jpg"


def load(w=700):
    im = Image.open(SRC).convert("RGB")
    return im.resize((w, int(im.height * w / im.width)), Image.LANCZOS)


def shader_bilateral(im, coarseness_pct):
    w = coarseness_pct / 100.0
    sigma = w * w * 0.09 + 0.012
    Wd, Hd = im.size
    px = im.load()
    out = Image.new("RGB", (Wd, Hd))
    op = out.load()
    for y in range(Hd):
        for x in range(Wd):
            cr, cg, cb = px[x, y]
            ar = ag = ab = ws = 0.0
            for dy in range(-1, 2):
                sy = max(0, min(Hd - 1, y + dy * 2))
                for dx in range(-1, 2):
                    sx = max(0, min(Wd - 1, x + dx * 2))
                    r, g, b = px[sx, sy]
                    d = ((r - cr) ** 2 + (g - cg) ** 2 + (b - cb) ** 2) / (255.0 ** 2 * 3)
                    wt = math.exp(-d / sigma - (dx * dx + dy * dy) * 0.20)
                    ar += r * wt; ag += g * wt; ab += b * wt; ws += wt
            op[x, y] = (int(ar / ws + .5), int(ag / ws + .5), int(ab / ws + .5))
    return out


def crush(im, colordepth_pct, dither_pct):
    w = colordepth_pct / 100.0
    levels = 2.0 ** (10.0 + (2.0 - 10.0) * w)
    steps = levels - 1.0
    px = im.load()
    out = Image.new("RGB", im.size)
    op = out.load()

    def b2(a, b):
        a, b = math.floor(a), math.floor(b)
        f = a * 0.5 + b * b * 0.75
        return f - math.floor(f)

    for y in range(im.height):
        for x in range(im.width):
            c = [v / 255.0 for v in px[x, y]]
            if dither_pct:
                bw = b2(x * 0.5, y * 0.5) * 0.25 + b2(x, y)
                d = ((bw - 0.5) * (dither_pct / 100.0)) / steps
                c = [max(0.0, min(1.0, v + d)) for v in c]
            c = [math.floor(max(0.0, min(1.0, v)) * steps + 0.5) / steps for v in c]
            op[x, y] = tuple(int(v * 255 + .5) for v in c)
    return out


if __name__ == "__main__":
    src = load()
    src.save("potato-analysis/v0-src.png")
    ref = Image.open("image-search/free-fire-potato-graphics-gameplay-low-e-1.jpg").convert("RGB")
    ref = ref.resize((src.width, int(ref.height * src.width / ref.width)), Image.LANCZOS)

    tiles = [("SOURCE", src), ("REFERENCE (target)", ref)]
    for name, c, cd, di in (("potato 80/20/0", 80, 20, 0), ("lowend 100/55/40", 100, 55, 40)):
        im = shader_bilateral(src, c)
        im = crush(im, cd, di)
        im.save(f"potato-analysis/v1-{name.replace('/', '-').replace(' ', '_')}.png")
        tiles.append((name, im))
        print("wrote", name)

    crop = (40, 20, 640, 400)
    tw, th = crop[2] - crop[0], crop[3] - crop[1]
    sheet = Image.new("RGB", (tw * 2 + 8, (th + 8) * 2), (20, 20, 20))
    for i, (n, im) in enumerate(tiles):
        sheet.paste(im.crop(crop), ((i % 2) * (tw + 8), (i // 2) * (th + 8)))
    sheet.save("potato-analysis/v2-sheet.png")
    print("order:", [t[0] for t in tiles])
