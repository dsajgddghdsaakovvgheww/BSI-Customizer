#!/usr/bin/env python3
"""Bilateral: flatten texture, keep edges hard, keep natural colour.

The reference (top-right of the last sheet) has:
  * crisp geometry edges            -> so no blur, no downsample
  * completely flat surfaces        -> so all high-frequency texture must go
  * NATURAL colours, smooth sky     -> so no posterisation, no heavy desaturation
  * flat lighting                   -> shadows are lifted, contrast is low

The previous sheet proved a median filter gets the flatness right but that
posterising afterwards ruins it: quantising RGB to N levels carves CONTOUR RINGS
through the smooth gradients (the green/magenta blobs) that the reference does
not have at all. Colour depth is NOT the lever here - detail removal is.

A bilateral filter is the one operation that removes local texture and keeps an
edge intact: it averages neighbours weighted by BOTH distance and colour
similarity, so a pixel never mixes with a pixel across an edge.
"""
import math
from PIL import Image

SRC = "image-search/free-fire-max-gameplay-screenshot-pc-emu-1.jpg"
W = 640


def load():
    im = Image.open(SRC).convert("RGB")
    return im.resize((W, int(im.height * W / im.width)), Image.LANCZOS)


def bilateral(im, radius, sigma_range, step=1):
    Wd, Hd = im.size
    px = im.load()
    out = Image.new("RGB", (Wd, Hd))
    op = out.load()
    inv2r = 1.0 / (2.0 * sigma_range * sigma_range)
    # Precompute spatial weights once.
    sw = {}
    for dy in range(-radius, radius + 1, step):
        for dx in range(-radius, radius + 1, step):
            d2 = dx * dx + dy * dy
            sw[(dx, dy)] = math.exp(-d2 / (2.0 * radius * radius))
    for y in range(Hd):
        for x in range(Wd):
            cr, cg, cb = px[x, y]
            ar = ag = ab = 0.0
            ws = 0.0
            for (dx, dy), wsp in sw.items():
                sx, sy = x + dx, y + dy
                if sx < 0 or sy < 0 or sx >= Wd or sy >= Hd:
                    continue
                r, g, b = px[sx, sy]
                d2 = (r - cr) ** 2 + (g - cg) ** 2 + (b - cb) ** 2
                w = wsp * math.exp(-d2 * inv2r)
                ar += r * w; ag += g * w; ab += b * w
                ws += w
            op[x, y] = (int(ar / ws + .5), int(ag / ws + .5), int(ab / ws + .5))
    return out


def lift_shadows(im, amount, contrast_drop):
    """The reference has almost no shadowing: everything is evenly lit. Lifting
    the floor is the post-process stand-in for a renderer with no AO/shadows."""
    px = im.load()
    out = Image.new("RGB", im.size)
    op = out.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b = px[x, y]
            c = [(v / 255.0) ** (1.0 - amount) * 255 * (255 / 255) for v in (r, g, b)]
            c = [(v - 128) * (1 - contrast_drop) + 128 for v in c]
            op[x, y] = tuple(int(max(0, min(255, v + .5))) for v in c)
    return out


if __name__ == "__main__":
    src = load()
    ref = Image.open("image-search/free-fire-potato-graphics-gameplay-low-e-1.jpg").convert("RGB")
    ref = ref.resize((W, int(ref.height * W / ref.width)), Image.LANCZOS)
    src.save("potato-analysis/b0-source.png")

    configs = [
        ("b1-r3-s28", 3, 28, 1, 0.0),
        ("b2-r4-s22", 4, 22, 1, 0.0),
        ("b3-r5-s18", 5, 18, 2, 0.0),
    ]
    tiles = [("SOURCE", src), ("REFERENCE", ref)]
    for name, radius, sigma, step, lift in configs:
        out = bilateral(src, radius, sigma, step)
        if lift:
            out = lift_shadows(out, lift, 0.15)
        out.save(f"potato-analysis/{name}.png")
        tiles.append((name, out))
        print("wrote", name)

    crop = (40, 30, 560, 400)
    tw, th = crop[2] - crop[0], crop[3] - crop[1]
    cols = 2
    rows = (len(tiles) + 1) // 2
    sheet = Image.new("RGB", (tw * cols + 8, (th + 8) * rows), (20, 20, 20))
    for i, (n, im) in enumerate(tiles):
        sheet.paste(im.crop(crop), ((i % 2) * (tw + 8), (i // 2) * (th + 8)))
    sheet.save("potato-analysis/b4-sheet.png")
    print("sheet order:", [t[0] for t in tiles])
