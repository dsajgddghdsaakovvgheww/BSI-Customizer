#!/usr/bin/env python3
"""Find the potato look that is NOT pixelated and NOT a painting.

Facts from the reference screenshot (r/freefire "potato graphics pc gameplay"):
  * NO blockiness anywhere - edges are crisp, the sky is a smooth gradient.
  * Surfaces are FLAT COLOUR: road, walls, crates have no texture detail.
  * Very few distinct tones, low contrast, slightly washed out.
  * No soft look either - nothing is blurred.

So the pass has to kill FINE TEXTURE while leaving EDGES hard. Two filters do
that and neither is a blur:
  median   - replaces the pixel with the median of its window; an edge survives
             because the median sits on one side of it, while speckle/texture
             that is smaller than the window disappears.
  kuwahara - measured above; it flattens too but pulls colours into soft blobs
             (a painting), so it is not used for the shipped path.

Then posterisation supplies the "cheap renderer" flat-shaded banding.
"""
import math
from PIL import Image, ImageFilter, ImageChops

SRC = "image-search/free-fire-max-gameplay-screenshot-pc-emu-1.jpg"
WORK_W = 900


def load():
    im = Image.open(SRC).convert("RGB")
    return im.resize((WORK_W, int(im.height * WORK_W / im.width)), Image.LANCZOS)


def posterise(im, levels):
    step = 255.0 / (levels - 1)
    lut = [int(round(round(v / step) * step)) for v in range(256)]
    return im.point(lut * 3)


def flatten(im, desat, contrast):
    px = im.load()
    out = Image.new("RGB", im.size)
    op = out.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b = px[x, y]
            lum = 0.2126 * r + 0.7152 * g + 0.0722 * b
            c = [lum + (v - lum) * (1 - desat) for v in (r, g, b)]
            c = [(v - 128) * (1 - contrast) + 128 for v in c]
            op[x, y] = tuple(int(max(0, min(255, v + 0.5))) for v in c)
    return out


def edge_sharpen(im, amount):
    """The reference does NOT look soft, so edges get a little push back after
    the median has eaten the texture."""
    sharp = im.filter(ImageFilter.UnsharpMask(radius=2, percent=int(amount * 100), threshold=2))
    return sharp


VARIANTS = [
    # name,                      median, levels, desat, contrast, sharpen
    ("m5-l16",                      5, 16, 0.30, 0.25, 0.0),
    ("m5-l10",                      5, 10, 0.35, 0.30, 0.0),
    ("m7-l10",                      7, 10, 0.35, 0.30, 0.0),
    ("m5-l6",                       5, 6, 0.40, 0.35, 0.0),
    ("m7-l10-sharp",                7, 10, 0.35, 0.30, 0.6),
    ("m3-l12-sharp",                3, 12, 0.30, 0.25, 0.8),
]

if __name__ == "__main__":
    src = load()
    src.save("potato-analysis/p0-source.png")
    ref = Image.open("image-search/free-fire-potato-graphics-gameplay-low-e-1.jpg").convert("RGB")
    ref = ref.resize((WORK_W, int(ref.height * WORK_W / ref.width)), Image.LANCZOS)
    ref.save("potato-analysis/p9-reference.png")
    print("reference is", ref.size, "distinct colours:", len(set(ref.getdata())))

    tiles = [("SOURCE", src), ("REFERENCE (target)", ref)]
    for name, med, levels, desat, contrast, sharp in VARIANTS:
        im = src.filter(ImageFilter.MedianFilter(size=med)) if med else src
        im = flatten(im, desat, contrast)
        im = posterise(im, levels)
        if sharp:
            im = edge_sharpen(im, sharp)
        im.save(f"potato-analysis/p1-{name}.png")
        tiles.append((name, im))
        print("wrote", name)

    crop = (60, 40, 760, 500)
    tw, th = (crop[2] - crop[0]), (crop[3] - crop[1])
    cols = 2
    rows = (len(tiles) + 1) // 2
    sheet = Image.new("RGB", (tw * cols + 8, th * rows + 8 * rows), (20, 20, 20))
    for i, (name, im) in enumerate(tiles):
        sheet.paste(im.crop(crop), ((i % 2) * (tw + 8), (i // 2) * (th + 8)))
    sheet.save("potato-analysis/p2-sheet.png")
    print("sheet:", sheet.size, "order:", [t[0] for t in tiles])
