# Proxy DLL vs our Potato levers — measured comparison

`same_or_not.py` renders one Free Fire frame four ways and measures where each
method removes detail. Run: `python3 potato-analysis/same_or_not.py` (needs
numpy + pillow).

Images:

| file | what it is |
|---|---|
| `d0-native.png` | the source frame, untouched |
| `d1-proxy-dll.png` | the youtuber's DLL, modelled |
| `d1c-our-potato-strength-100.png` | **our** existing mip lever at 100% |
| `d2-our-slider-80.png` / `d2b-our-slider-100.png` | the strength slider |
| `d3-compare.png` | all four, full frame |
| `d5-zoom.png` | all four, 3x pixel zoom — the decisive image |
| `d4-signature.png` | detail energy per octave |
| `d6-proposal.png` | mip + slider combinations |

## The DLL, modelled honestly

From `docs/POTATO-GRAPHICS-RAR-ANALYSIS.md` the DLL sets
`GL_TEXTURE_LOD_BIAS +3.0` and `GL_PERSPECTIVE_CORRECTION_HINT GL_FASTEST`.

A LOD bias changes which **texel** is read. It does not change geometry, so the
model is: box-down to 1/8 and bilinear back up (the mip level and its sampler),
re-impose the native frame along the strongest structural lines (silhouettes are
rasterized, not sampled, so they stay hard), then a small affine swim confined to
flat interiors. Blurring the whole frame would overstate the DLL — it would smear
silhouettes, which the real DLL does not.

**This is a model, not a capture.** A real capture needs the DLL running, which
we will not do.

## Result

Detail energy remaining per octave, % of native:

| | 1-2px | 2-4px | 4-8px | 8-16px | 16-32px |
|---|---|---|---|---|---|
| proxy DLL +3 LOD | 91% | 48% | 42% | 70% | 87% |
| our Potato strength 100 | 26% | 24% | 33% | 67% | 87% |
| our strength slider 80 | 74% | 83% | 94% | 98% | 99% |
| our strength slider 100 | 72% | 83% | 93% | 98% | 99% |

Mean absolute difference from native: DLL 8.61, our mip lever 9.58, slider 1.55.
DLL vs our mip lever: **1.69**. DLL vs our slider: **7.74**.

## Verdict

1. **"Potato graphic" + "Potato strength" is the same effect as the DLL.**
   `TextureQuality.h` requests `(Light 1.5 / Strong 3.0) * strength/100` mip
   levels. At 100% that is +3.0 — the DLL's own number. Same lever, same
   quantity, applied to a private sampler per eligible texture.
2. **The strength slider is not the same effect**, and is not meant to be. It is
   an edge-preserving bilateral in the fragment shader: it flattens surfaces and
   keeps edges, and it never touches texture sampling at all.
3. **Where ours differs, ours is the safer one.** The DLL biases *every* sampler
   globally and leaves texels wobbly (`GL_FASTEST` affine swim). Our mip lever is
   refused on protected, blended or already-overridden samplers, and never adds
   its bias to an existing LOD policy. Our slider leaves geometry bit-exact and
   has no side effects outside the drawable.
4. **What the DLL has that we do not:** the global `glDisable` group — no AA, no
   dither, no fog — and the affine swim. We do not reproduce those, on purpose:
   they are the "mushy and wobbly" part of panels 2 and 3, and they are what
   makes an emulator's frame look broken rather than low-end.

## What is verified, and where verification stops

Measured, and re-run before this was written:

    PASS: neutral byte-identical; texture energy falls 4903 -> 2073
          silhouette step kept 0.696 -> 0.697
          no tile size is uniformly flat and no block seam stands out
          colour crush 5322 -> 7 colours; grain deterministic

| claim | how it is checked |
|---|---|
| the slider changes real pixels | software GLES game loop in CI |
| the same on a second driver | ANGLE/SwiftShader in CI |
| Off restores the frame byte for byte | asserted in that loop |
| each strength is a distinct frame | asserted in that loop |
| UI draws stay native | asserted at every strength |
| the tests can actually fail | CI re-runs them against neutered Potato and requires red |
| the look is not pixelated | block-seam ratio, 0.95-1.00 shipped vs 1.19-1.46 mosaic |

The last row was added after a 4-px one-point-per-block mosaic was found to PASS
the earlier guard, which counted only perfectly uniform tiles. A block pass that
samples one point per block makes every block a single colour but leaves no tile
uniform, so it scored 0% and slipped through. `blockSeamRatio` measures the
discontinuity at block boundaries instead of flatness inside tiles.

Where it stops: the shader math is executed on CPU in `potato_look_test.cpp` and
on software GLES/ANGLE in CI. There is no automated test against the real game
on a real emulator, and the proxy-DLL side above is a model of its documented GL
calls, not a capture of it running. The in-match look rests on the user's own
confirmation.
