#!/usr/bin/env python3
"""Is our slider the SAME KIND of effect as the youtuber's proxy DLL?

DLL, from docs/POTATO-GRAPHICS-RAR-ANALYSIS.md:
    glTexParameterf(target, GL_TEXTURE_LOD_BIAS, +3.0)   <- the big one
    glHint(..., GL_FASTEST)                              <- affine/wobbly textures
    glDisable(POINT/LINE/POLYGON_SMOOTH, DITHER, FOG)    <- no AA, no dither, no fog

A positive LOD bias makes the sampler read a COARSER MIP. That is the mechanism,
and it has a side effect that matters for the comparison: a mip bias changes
which *texel* is read, it does NOT touch *geometry*. So inside a surface the
texture goes smooth and low-resolution, while the polygon silhouette stays as
sharp as rasterization makes it. Blurring the whole frame (what a naive model
does) would be wrong: it smears the silhouettes too, which the real DLL does not.

So the DLL model here is:
  1. box-down to 1/8 then bilinear up   -> the +3 LOD mip level, LINEAR sampled
  2. re-sharpen the *silhouette lines only* from the native frame
  3. a small affine "swim" on the flat (textured) interiors, GL_FASTEST

Our slider is a fragment-shader bilateral: it is edge-*aware*, so it flattens
weakly-supported detail and keeps the strong gradients - at full resolution,
inside the drawable only.

The question "same type?" is answered two ways:
  * does the result look the same?          -> d3-compare.png
  * does it have the same SIGNATURE?        -> d4-signature.png (octave detail)

An edge-preserving flatten and a mip crush both remove fine detail, but they
leave different footprints across scales. That is measurable, so we measure it.
"""
import numpy as np
from PIL import Image, ImageDraw

SRC = "image-search/free-fire-max-gameplay-screenshot-town-b-1.jpg"
W_OUT = 760


# ---------------------------------------------------------------- input / basic

def load(w=W_OUT):
    im = Image.open(SRC).convert("RGB")
    im = im.crop((160, 55, 660, 300))          # drop facecam + title band
    im = im.resize((w, int(im.height * w / im.width)), Image.LANCZOS)
    return np.asarray(im).astype(np.float32)


def save(a, path):
    Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8)).save(path)


def gradient(a):
    """Per-pixel max of |d/dx|, |d/dy| in mean-RGB units."""
    gx = np.abs(np.diff(a, axis=1, prepend=a[:, :1]))
    gy = np.abs(np.diff(a, axis=0, prepend=a[:1]))
    return np.maximum(gx, gy).mean(2)


def box3(a):
    p = np.pad(a, ((1, 1), (1, 1), (0, 0)), mode="edge")
    return sum(p[dy:dy + a.shape[0], dx:dx + a.shape[1]] for dy in range(3)
               for dx in range(3)) / 9.0


# ------------------------------------------------------- model A: the proxy DLL

def mip_level(a, lod):
    """A LOD bias of N on a 1:1-sampled texture reads mip level N, i.e. 2^N fewer
    texels per axis. A mip level is a box average of the level above and LINEAR
    filtering interpolates between levels, so a fractional N is allowed: down to
    1/2^floor(N), then blend with the next coarser level by the fraction. That is
    the same arithmetic the hardware does, which is why our LOD bias can be
    expressed directly in the frame a driver would produce."""
    def box(a, f):
        im = Image.fromarray(np.clip(a + .5, 0, 255).astype(np.uint8))
        s = im.resize((max(1, round(im.width / f)), max(1, round(im.height / f))),
                      Image.BOX)
        return np.asarray(s.resize(im.size, Image.BILINEAR)).astype(np.float32)
    lo = int(np.floor(lod)); frac = lod - lo
    a0 = box(a, 2.0 ** lo)
    if frac <= 1e-6:
        return a0
    return a0 * (1 - frac) + box(a, 2.0 ** (lo + 1)) * frac


def keep_silhouettes(crushed, native, pct=90):
    """The DLL lowers texture resolution, not polygon count: geometry edges stay
    hard. Re-impose the native frame along the strongest structural lines."""
    g = gradient(box3(native))
    thr = np.percentile(g, pct)
    m = np.clip((g - thr) / (thr * 0.6 + 1e-6), 0, 1)[..., None]
    return crushed * (1 - m) + native * m


def swim(a, amp_px=1.1):
    """GL_PERSPECTIVE_CORRECTION_HINT = GL_FASTEST: screen-space (affine) texture
    interpolation makes a quad's texture wobble. Anchored at structural edges so
    only flat textured interiors drift, as in the videos."""
    h, w, _ = a.shape
    flat = 1.0 - np.clip(gradient(box3(a)) / 40.0, 0, 1)
    ys, xs = np.mgrid[0:h, 0:w]
    dx = amp_px * (ys / h) ** 2 * np.sin(ys * 0.055) * 2.0 * flat
    sx = np.clip(xs + dx, 0, w - 1)
    x0 = np.floor(sx).astype(int); x1 = np.minimum(x0 + 1, w - 1)
    f = (sx - x0)[..., None]
    return np.take_along_axis(a, x0[..., None].repeat(3, 2), 1) * (1 - f) + \
           np.take_along_axis(a, x1[..., None].repeat(3, 2), 1) * f


# ------------------------------------------------------- model B: our slider

def bilateral(a, coarse):
    """The shader's 8-neighbour edge-aware flatten, same weight form as
    BsiShadersSetting.qml / potato.frag."""
    sigma = coarse * coarse * 0.09 + 0.012
    acc = np.zeros_like(a); ws = np.zeros(a.shape[:2] + (1,), np.float32)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            s = np.roll(np.roll(a, dy, 0), dx, 1)
            d = ((s - a) ** 2).sum(2, keepdims=True) / (255.0 ** 2 * 3)
            w = np.exp(-d / sigma - (dx * dx + dy * dy) * 0.20)
            acc += s * w; ws += w
    return acc / ws


# ------------------------------------------------------------- measurement

def octaves(a, levels=5):
    """RMS energy per octave of a Laplacian pyramid, mean over channels.
    Octave 0 = 1-2 px (texture grain), octave 4 = 16-32 px (large structure)."""
    out = []
    cur = a
    for _ in range(levels):
        im = Image.fromarray(np.clip(cur + .5, 0, 255).astype(np.uint8))
        lo_im = im.resize((max(1, im.width // 2), max(1, im.height // 2)), Image.BOX)
        lo = np.asarray(lo_im).astype(np.float32)
        up = np.asarray(lo_im.resize(im.size, Image.BILINEAR)).astype(np.float32)
        out.append(float(np.sqrt(((cur - up) ** 2).mean())))
        cur = lo
    return out


COLORS = [(90, 170, 255), (255, 140, 90), (110, 220, 140), (230, 220, 110),
          (200, 140, 235)]


def chart(series, path, title="Where each method removes detail"):
    pad, hgt, wdt = 46, 300, 100
    img = Image.new("RGB", (pad * 2 + wdt * len(series[0][1]) + 250,
                            hgt + 130), (24, 24, 26))
    d = ImageDraw.Draw(img)
    d.text((pad, 14), title, fill=(235, 235, 235))
    bw = min(24, (wdt - 16) // max(1, len(series)) - 4)
    top = max(v for _, rows in series for v in rows) or 1.0
    for gi in range(len(series[0][1])):
        x0 = pad + gi * wdt
        d.text((x0 + 6, 40), f"{1 << gi}-{2 << gi} px", fill=(150, 150, 150))
        for si, (name, rows) in enumerate(series):
            v = rows[gi] / top
            x = x0 + 8 + si * (bw + 5)
            y0 = hgt + 80
            d.rectangle([x, y0 - int(v * hgt), x + bw, y0], fill=COLORS[si])
            d.text((x, y0 - int(v * hgt) - 13), f"{rows[gi]:.0%}",
                   fill=(225, 225, 225))
    lx = pad + wdt * len(series[0][1]) + 14
    d.text((lx, 40), "of native detail left", fill=(150, 150, 150))
    for si, (name, _) in enumerate(series):
        y = 64 + si * 26
        d.rectangle([lx, y, lx + 14, y + 14], fill=COLORS[si])
        d.text((lx + 22, y + 2), name, fill=(225, 225, 225))
    img.save(path)


if __name__ == "__main__":
    native = load()
    save(native, "potato-analysis/d0-native.png")

    # --- the proxy DLL, +3.0 LOD (an 8x texel reduction), GL_FASTEST swim
    crushed = mip_level(native, 3.0)
    dll = swim(keep_silhouettes(crushed, native, pct=90))
    save(dll, "potato-analysis/d1-proxy-dll.png")

    # --- "Potato graphic" + "Potato strength" 100%, which we ALREADY ship:
    # TextureQuality.h requests (Light 1.5 / Strong 3.0) * strength/100 mip levels
    # as a minimum-LOD floor on a private sampler. At 100% that is exactly +3.0,
    # the DLL's number. This is our own mip lever, not a metaphor.
    ours_lod = mip_level(native, 3.0)
    save(ours_lod, "potato-analysis/d1c-our-potato-strength-100.png")

    # --- our slider
    ours80 = bilateral(native, 0.80)
    ours100 = bilateral(native, 1.00)
    save(ours80, "potato-analysis/d2-our-slider-80.png")
    save(ours100, "potato-analysis/d2b-our-slider-100.png")

    # --- the look
    crop = (30, 10, 550, 300)
    tw, th = crop[2] - crop[0], crop[3] - crop[1]
    sheet = Image.new("RGB", (tw * 2 + 8, (th + 22) * 3 + 16), (18, 18, 18))
    sd = ImageDraw.Draw(sheet)
    panels = [("1  FREE FIRE, UNTOUCHED", native),
              ("2  PROXY DLL  +3 LOD", dll),
              ("3  OURS: POTATO STRENGTH 100", ours_lod),
              ("4  OURS: POTATO STRENGTH SLIDER 80", ours80),
              ("5  OURS: SLIDER 100", ours100)]
    for i, (name, a) in enumerate(panels):
        px, py = (i % 2) * (tw + 8), (i // 2) * (th + 22)
        im = Image.fromarray(np.clip(a + .5, 0, 255).astype(np.uint8)).crop(crop)
        sheet.paste(im, (px, py + 20))
        sd.text((px + 4, py + 4), name, fill=(240, 240, 240))
    sheet.save("potato-analysis/d3-compare.png")

    # --- the signature
    base = octaves(native)
    sig = [("native", [1.0] * len(base))]
    for name, a in (("proxy DLL +3 LOD", dll),
                    ("our potato strength 100", ours_lod),
                    ("our slider 80", ours80),
                    ("our slider 100", ours100)):
        rows = octaves(a)
        sig.append((name, [r / b if b else 0.0 for r, b in zip(rows, base)]))
    chart(sig, "potato-analysis/d4-signature.png")

    print(f"{'':26}" + "".join(f"{(1 << i)}-{2 << i}px".rjust(11) for i in range(len(base))))
    for name, rows in sig:
        print(f"{name:26}" + "".join(f"{v*100:10.0f}%" for v in rows))
    print("\n(% of the native frame's detail energy surviving in each octave)")

    # --- how much do the two RESULTS differ from each other?
    for name, a in (("proxy DLL", dll), ("our LOD 100", ours_lod),
                    ("ours 80", ours80), ("ours 100", ours100)):
        print(f"{name:14} mean |delta| vs native: {np.abs(a - native).mean():5.2f}")
    print(f"{'DLL vs our LOD':14} mean |delta|: "
          f"{np.abs(dll - ours_lod).mean():5.2f}   "
          f"(DLL vs our slider: {np.abs(dll - ours80).mean():5.2f})")
