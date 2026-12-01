# Path A: making "Potato strength" actually reduce textures

## The reported bug, reproduced

`tests/shaders/texture_reduction_test.cpp` reproduces it exactly:

    REPRODUCED: planTextureQuality refuses a single-level texture at every
    strength (NoMipChain) - the reported 'does nothing in game'.

Install evidence from `docs/POTATO-STRENGTH.md`: 5,950 frames / 11,663 NoSampler
inspections / **zero bindings**.

The cause is arithmetic. The DLL sets `GL_TEXTURE_LOD_BIAS +3.0`, which works by
making the sampler read a **coarser mip level that already exists**. Free Fire on
this emulator uploads one level and never builds a chain, so there is no coarser
level to read. `planTextureQuality` correctly refuses that resource with
`NoMipChain`. Strength scales a bias against a chain that does not exist, so no
strength value could ever have worked.

## What was added

`src/shaders/TextureReduction.h` — `planTextureReduction()`.

For a verified single-level texture it decides to **build** the coarser level
instead of biasing to it: box-filter the game's base image by `2^lod`, where
`lod = floor((Light 1.5 | Strong 3.0) x strength/100)`. Strong at 100% gives
**1/8 texels — the DLL's own +3.0**, which is the point.

Every safety refusal that guarded the sampler path guards this one too:
protection, ownership, UI draws, unreviewed driver overrides, comparison /
anisotropic / reduction / unnormalized sampling, tiny images, and a renderer that
cannot read the level back. It is refused rather than faked when the requested
level is under one whole halving, because a fractional level cannot exist as
stored image data.

## What is NOT done

The GL half. `begin()` in `GlTextureOverride.cpp` still only biases samplers; the
code that would allocate the reduced copy, blit the base image into it and
substitute it for one draw is **not written**. An early stub was deleted rather
than shipped half-built.

That half cannot be validated without a driver, and this sandbox has no EGL by
default. **This is the honest state: the decision is proven, the pixels are not.**
Do not tell the user the strength slider works until the emulated-game harness
binds a single-level texture and shows the presented frame changing.

## Path B: the slider

Also changed. The bilateral's tap stride was pinned at ±2 px at every strength,
which is why it read as a blur controller: turning it up only made the same 4-px
neighbourhood vote differently. The stride now grows 2 → 4 px and the colour
tolerance widens with strength.

Measured on a real gameplay frame against the DLL's own +3.0 LOD result:

| version | mean abs error vs DLL |
|---|---|
| fixed ±2 px | 7.32 |
| growing ±4 px | **4.37** (−40%) |
| the DLL itself | 0.00 |

See `slider-improvement.png`. A wider stride is a quarter of the 8× reduction the
DLL gets. It is still an average and still invents blended colours; it flattens
much harder than before, but it will never be the mip lever.
