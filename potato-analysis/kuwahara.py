#!/usr/bin/env python3
"""Potato graphics, matched against a REAL reference screenshot.

Everything shipped so far blockified the frame, and every blockify attempt was
rejected as "pixelated". The reference (r/freefire potato graphics PC gameplay)
shows why: it has NO pixelation. Edges are smooth, the sky is a smooth gradient,
road markings stay crisp. What is missing is TEXTURE DETAIL, SHADOWS and
CONTRAST - every surface reads as one flat colour.

So the pass has to REMOVE LOCAL DETAIL while KEEPING EDGES. A blur softens edges
(wrong). A block mosaic quantises the whole screen to a grid (wrong, and what the
user keeps seeing). The filter that does exactly "flatten regions, preserve
edges" is the KUWAHARA filter: for each window take the mean of whichever
quadrant has the LOWEST variance. Flat areas become perfectly flat; an edge is
preserved because the low-variance quadrant lies entirely on one side of it.
"""
import math
from PIL import Image

REF = "image-search/free-fire-potato-graphics-gameplay-low-e-1.jpg"
SRC = "image-search/free-fire-max-gameplay-screenshot-pc-emu-1.jpg"


def load_frame():
    im = Image.open(SRC).convert("RGB")
    return im.resize((1600, int(im.height * 1600 / im.width)), Image.LANCZOS)


def kuwahara(im, radius):
    """Mean of the lowest-variance quadrant, per pixel. O(r) per pixel here,
    which is fine for a Python experiment."""
    W, H = im.size
    px = im.load()
    out = Image.new("RGB", (W, H))
    op = out.load()
    r = radius
    for y in range(H):
        y0, y1 = max(0, y - r), min(H - 1, y + r)
        for x in range(W):
            x0, x1 = max(0, x - r), min(W - 1, x + r)
            best = None
            for (ax, bx, ay, by) in ((x0, x, y0, y), (x, x1, y0, y), (x0, x, y, y1), (x, x1, y, y1)):
                n = 0
                s = [0, 0, 0]
                s2 = 0.0
                for yy in range(ay, by + 1, max(1, r // 2 or 1)):
                    for xx in range(ax, bx + 1, max(1, r // 2 or 1)):
                        c = px[xx, yy]
                        s[0] += c[0]; s[1] += c[1]; s[2] += c[2]
                        s2 += c[0] * c[0] + c[1] * c[1] + c[2] * c[2]
                        n += 1
                if not n:
                    continue
                m = [v / n for v in s]
                var = s2 / n - sum(v * v for v in m)
                if best is None or var < best[0]:
                    best = (var, m)
            op[x, y] = tuple(int(max(0, min(255, v + 0.5))) for v in best[1])
    return out


def potato_finish(im, desat, contrast, levels):
    """The parts of the reference that are not about detail: it is washed out,
    low contrast, and has very few colours."""
    W, H = im.size
    px = im.load()
    out = Image.new("RGB", (W, H))
    op = out.load()
    for y in range(H):
        for x in range(W):
            r, g, b = px[x, y]
            lum = 0.2126 * r + 0.7152 * g + 0.0722 * b
            c = [lum + (v - lum) * (1 - desat) for v in (r, g, b)]
            c = [(v - 128) * (1 - contrast) + 128 for v in c]
            if levels:
                step = 255.0 / (levels - 1)
                c = [round(v / step) * step for v in c]
            op[x, y] = tuple(int(max(0, min(255, v + 0.5))) for v in c)
    return out


if __name__ == "__main__":
    ref = Image.open(REF).convert("RGB")
    # Quantise the reference itself: how many colours does it actually use, and is
    # there any blockiness to speak of? This is the evidence for the design.
    colours = len(set(ref.getdata()))
    print(f"reference: {ref.size}, {colours} distinct colours")

    src = load_frame()
    src.save("potato-analysis/k0-source.png")

    for radius in (3, 6, 10):
        k = kuwahara(src, radius)
        k.save(f"potato-analysis/k1-kuwahara-r{radius}.png")
        print("kuwahara r", radius, "done")

    k = kuwahara(src, 6)
    fin = potato_finish(k, desat=0.35, contrast=0.30, levels=24)
    fin.save("potato-analysis/k2-kuwahara+finish.png")
    print("finish done")

    # Side by side against the reference, same crop shape.
    crop = (150, 60, 1150, 600)
    a = src.crop(crop)
    b = fin.crop(crop)
    w, h = a.size
    strip = Image.new("RGB", (w, h * 2 + 8), (16, 16, 16))
    strip.paste(a, (0, 0)); strip.paste(b, (0, h + 8))
    strip.save("potato-analysis/k3-compare.png")
