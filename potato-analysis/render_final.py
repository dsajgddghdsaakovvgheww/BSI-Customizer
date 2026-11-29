#!/usr/bin/env python3
"""Render the FINAL shader exactly as src/shaders/ShaderSources.h computes it.

3x3 area mean per block, then block-space colour crush, dither and grain, all on
the one shared potatoEdge. Produces the before/after pair used to check the look.
"""
import math
from PIL import Image

def bayer2(x, y):
    x, y = math.floor(x), math.floor(y)
    f = x * 0.5 + y * y * 0.75
    return f - math.floor(f)

def bayer4(x, y):
    return bayer2(x * 0.5, y * 0.5) * 0.25 + bayer2(x, y)

def potato(img, coarse, crush, dither, grain, mode="box"):
    src = img.convert("RGB")
    W, H = src.size
    sp = src.load()
    out = Image.new("RGB", (W, H))
    op = out.load()
    edge = max(1, int(math.floor(1.0 + coarse * coarse * 23.0 + 0.5)))
    tx, ty = 1.0 / W, 1.0 / H
    gx, gy = (W + edge - 1) // edge, (H + edge - 1) // edge
    cells = {}

    for j in range(gy):
        for i in range(gx):
            if mode == "box":
                r = g = b = 0
                for by in range(3):
                    for bx in range(3):
                        sx = int((i * edge + ((bx + 0.5) / 3.0) * edge))
                        sy = int((j * edge + ((by + 0.5) / 3.0) * edge))
                        sx = max(0, min(W - 1, sx)); sy = max(0, min(H - 1, sy))
                        c = sp[sx, sy]; r += c[0]; g += c[1]; b += c[2]
                cells[(i, j)] = (r / 9.0, g / 9.0, b / 9.0)
            else:  # the old point sample, centre of the cell
                sx = max(0, min(W - 1, i * edge + edge // 2))
                sy = max(0, min(H - 1, j * edge + edge // 2))
                cells[(i, j)] = tuple(sp[sx, sy])

    for y in range(H):
        j = min(gy - 1, y // edge)
        for x in range(W):
            i = min(gx - 1, x // edge)
            r, g, b = cells[(i, j)]
            c = [r / 255.0, g / 255.0, b / 255.0]
            if crush > 0:
                levels = 2.0 ** (8.0 + (2.0 - 8.0) * crush)
                steps = levels - 1.0
                t = [max(0.0, min(1.0, q)) for q in c]
                if dither > 0:
                    d = ((bayer4(float(i), float(j)) - 0.5) * dither) / steps
                    t = [max(0.0, min(1.0, q + d)) for q in t]
                c = [math.floor(q * steps + 0.5) / steps for q in t]
            elif dither > 0:
                d = (bayer4(float(i), float(j)) - 0.5) * dither * 0.06
                c = [max(0.0, min(1.0, q + d)) for q in c]
            if grain > 0:
                n = math.fmod(math.sin(i * 12.9898 + j * 78.233) * 43758.547, 1.0)
                c = [max(0.0, min(1.0, q + (n - 0.5) * 2.0 * grain * 0.09)) for q in c]
            op[x, y] = tuple(int(max(0.0, min(1.0, q)) * 255 + 0.5) for q in c)
    return out

if __name__ == "__main__":
    im = Image.open("image-search/free-fire-gameplay-screenshot-2024-mobil-3.webp")
    im = im.crop((70, 110, 960, 490)).convert("RGB")
    big = im.resize((1920, int(im.height * 1920 / im.width)), Image.LANCZOS)
    big.save("potato-analysis/final-0-source.png")

    old = potato(big, 0.40, 0.35, 0.00, 0.08, mode="point")
    old.save("potato-analysis/final-1-old-40-35-0-8.png")

    new = potato(big, 0.70, 0.55, 0.00, 0.00, mode="box")
    new.save("potato-analysis/final-2-potato-70-55-0-0.png")

    low = potato(big, 0.55, 0.62, 0.35, 0.12, mode="box")
    low.save("potato-analysis/final-3-lowend-55-62-35-12.png")

    # Side-by-side strip, cropped to a detail region, for an honest comparison.
    box = (520, 150, 1320, 610)
    tiles = [t.crop(box) for t in (big, old, new, low)]
    w, h = tiles[0].size
    strip = Image.new("RGB", (w * 2 + 10, h * 2 + 10), (16, 16, 16))
    for n, t in enumerate(tiles):
        strip.paste(t, ((n % 2) * (w + 10), (n // 2) * (h + 10)))
    strip.save("potato-analysis/final-compare.png")
    print("edge:", max(1, int(math.floor(1.0 + 0.70 ** 2 * 23 + 0.5))), "px at coarseness 70")
    print("wrote final-0..3 and final-compare.png")
