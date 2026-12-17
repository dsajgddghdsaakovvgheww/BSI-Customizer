# Potato mode fix — shader DLL

Patched copies of the two sources you uploaded (`enigma_tex.c`, `enigma_config.c`).
File names are kept exactly as they are in the project so they are a drop-in
replacement — no header, ABI or exported-symbol change, and the surrounding
sources link as before.

`potato.patch` is the same change as a unified diff.

## Scope

Two things: **the potato fix**, and **the watermark switch being turned off for
good**. No preset, no licence/verdict, no policy step, no FX/tweaks behaviour is
changed.

## Why potato did nothing

1. **The alpha probe ran before the upload.** `maybe_apply_texmud()` was called
   before `orig()` in `tex_image_2d_impl`, and its "is this a HUD texture?"
   check did `glGetTexImage(GL_TEXTURE_2D, 0, …)` on a texture whose level 0 did
   not exist yet. That raises `GL_INVALID_OPERATION`, leaves the `malloc` buffer
   uninitialised (usually zero pages), so every alpha byte reads `0` → `< 250` →
   "has alpha" → `if (alpha_known == 1) return pixels;`. The verdict was cached
   per texture id, so that texture was skipped for the rest of the session.
   Potato on, zero downscaling.
2. **`texlevel` could be junk.** The initial values mirror `.data`
   (`potatolvl = 50`, `texlevel = 75`) and were only clamped when the INI
   actually contained the key. `1 << 75` is undefined behaviour.
3. **`potatolvl` was dead** — parsed and stored, never read; only `texlevel`
   drove the divisor.
4. **`potato=1` could be contradicted by a leftover `texmud=0`** line, and the
   INI was only read from the hard-coded `C:\ProgramData` path.
5. **Binding tracking went stale** on `bind(0)` and on binds of the DLL's own
   textures, so uploads were attributed to the wrong texture.
6. **Mips and partial updates were resampled individually**, and render-target
   textures had no exclusion.

## What changed

### `enigma_tex.c`

- Removed the GPU readback probe. New `source_is_ui_overlay()` classifies the
  **uploaded pixels** (bpp 4, up to 8192 sampled texels): HUD only when **more
  than 60 %** of samples are non-opaque (`TEXMUD_UI_ALPHA_PERCENT`). Cutouts
  (≈30 % transparent) are still degraded; full-screen HUD panels are not. The
  verdict is never cached.
- `maybe_apply_texmud()` now: level 0 only, `GL_TEXTURE_2D`, `GL_UNSIGNED_BYTE`,
  real pixels; requires `st.potato`; skips textures attached to a tracked FBO
  (new `tex_is_render_target_locked`); divisor from `texmud_divisor()`.
- `texmud_resample_rgba()` takes the divisor, guards `2..16`, caps the source at
  2048×2048 px / 64 MiB, validates `GL_UNPACK_ALIGNMENT` against {1,2,4,8},
  computes the stride in `size_t`, and no longer `memcpy`s the source (it writes
  every channel of every pixel; the old copy could read past a tightly packed
  upload).
- `tex_sub_image_2d_impl()` only resamples when the update covers the whole base
  level (unknown dimensions = `texStorage` path, still allowed).
- `bind_texture_impl()` mirrors the real binding, including `bind(0)`.

### `enigma_config.c`

- Initial `potatolvl`/`texlevel` are `1`/`2` instead of the `50`/`75` sentinels.
- `potatolvl` 1..3 and `texlevel` 1..4 are clamped after parsing, set or not.
- `g_texmud_active` is simply `potato != 0`; a stale `texmud=0` line no longer
  disables the feature.

The INI is still read from exactly the same place as before (no path fallback was
added).

Everything else — presets, FX, tweaks, the licence/verdict path, the policy
step, the INI lookup — is exactly as you had it.

## Watermark removed

`enigma_config.c`:

- `g_watermark_enabled` now starts at **0** instead of 1.
- The `watermark=` INI key is still parsed (so a UI that writes it keeps working)
  but is **ignored** — it can no longer switch anything on.
- Every settings reload forces `g_watermark_enabled` back to **0**, whatever any
  other code path set it to.

The symbol is deliberately kept rather than deleted: `enigma_fx.c` and
`enigma_main.c` reference it (`g_watermark_enabled`, `g_tex_watermark`,
`g_prog_watermark`, `g_watermark_ok`), so removing the declaration would break
the link. While the flag is 0 the FX pass draws nothing.

**If your FX pass ignores the flag** and draws the glyphs unconditionally, the
draw call itself has to be deleted — that code is in `enigma_fx.c`, which was not
part of the upload. Send it and the texture/program creation plus the draw are
removed outright, along with the now-dead symbols.

## Verification

```
gcc -std=c11 -fsyntax-only -Wall -Wextra -Itests/stubs -I. enigma_tex.c      # clean
gcc -std=c11 -fsyntax-only -Wall -Wextra -Itests/stubs -I. enigma_config.c   # clean
gcc -std=c11 -O1 -Wall -Wextra -Itests/stubs -I. tests/test_texmud.c -o t && ./t
```

```
  PASS  potato off keeps the original pixels
  PASS  potato on resamples an opaque scene texture
  PASS  resampled pixels differ from the source
        edge energy: 5.00 -> 3.38
  PASS  output is visibly lower resolution than the source
        texlevel 1: 3.75   texlevel 4: 2.47
  PASS  texlevel 4 is blurrier than texlevel 1
  PASS  texlevel 75 falls back to potatolvl (8x)
  PASS  texlevel 0 falls back to potatolvl (8x)
  PASS  texlevel 2 means a 4x downscale
  PASS  mostly-transparent HUD upload is skipped
  PASS  30%-transparent cutout texture still gets potato treatment
  PASS  texture attached to a tracked FBO is skipped
  PASS  mip levels are left alone
  PASS  bind(0) clears the tracked texture id
ALL PASS
```

## Known limit of this design

The effect happens **on upload**, so textures already resident when potato is
switched on stay sharp until the game re-uploads them, and titles that upload
once at load will barely change. Making it take effect on the next frame needs a
draw-time override — clamping sampler LOD on the qualified game drawable, the way
this repo's `src/shaders/GlTextureOverride.cpp` + `TextureQuality.h` do it —
instead of rewriting pixels.
