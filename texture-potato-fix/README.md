# Potato mode fix — shader DLL

Nothing in this folder is named after the old project any more: files, symbols,
macros, include guards and runtime paths use the `shader` prefix.

```
shader_tex.c      <- replaces enigma_tex.c      (the potato fix)
shader_config.c   <- replaces enigma_config.c   (divisor values, watermark off)
shader_common.h   <- replaces enigma_common.h   (header only renamed)
potato.patch        same change as a unified diff
rename-project.sh   renames the files that were not uploaded
tests/              behavioral tests + Win32/GL stubs
```

## Adopting it

1. Drop `shader_tex.c`, `shader_config.c`, `shader_common.h` into the project and
   delete the three old files.
2. Run `./rename-project.sh /path/to/project` once. It renames the remaining
   sources (`*_main.c`, `*_fx.c`, `*_s1_license.c`, `*.def`) and rewrites every
   remaining identifier/include so the project still links.
3. Rebuild.

If you would rather not rename the rest of the project, just rename the three
files back and the `.c`/`.h` still compile — only the file names were cosmetic
in that case.

## Scope

Two changes: **the potato fix**, and **the watermark switch turned off for good**.
Nothing else — presets, FX, tweaks, licence/verdict, policy step, INI lookup — is
different from the code you started with.

## Why potato did nothing

1. **The alpha probe ran before the upload.** `maybe_apply_texmud()` was called
   before `orig()` in `tex_image_2d_impl`, and its "is this a HUD texture?" check
   did `glGetTexImage(GL_TEXTURE_2D, 0, …)` on a texture whose level 0 did not
   exist yet. That raises `GL_INVALID_OPERATION`, leaves the `malloc` buffer
   uninitialised (usually zero pages), so every alpha byte reads `0` → `< 250` →
   "has alpha" → `if (alpha_known == 1) return pixels;`. The verdict was cached
   per texture id, so the texture was skipped for the rest of the session.
   Potato on, zero downscaling.
2. **`texlevel` could be junk.** Initial values mirrored `.data`
   (`potatolvl = 50`, `texlevel = 75`) and were only clamped when the INI
   actually contained the key. `1 << 75` is undefined behaviour.
3. **`potatolvl` was dead** — parsed and stored, never read; only `texlevel`
   drove the divisor.
4. **`potato=1` could be contradicted by a leftover `texmud=0`** line.
5. **Binding tracking went stale** on `bind(0)` and on binds of the DLL's own
   textures, so uploads were attributed to the wrong texture.
6. **Mips and partial updates were resampled individually**, and render-target
   textures had no exclusion.

## What changed

### `shader_tex.c`

- Removed the GPU readback probe. New `source_is_ui_overlay()` classifies the
  **uploaded pixels** (bpp 4, up to 8192 sampled texels): HUD only when **more
  than 60 %** of samples are non-opaque (`TEXMUD_UI_ALPHA_PERCENT`). Cutouts
  (≈30 % transparent) are still degraded; full-screen HUD panels are not. The
  verdict is never cached.
- `maybe_apply_texmud()`: level 0 only, `GL_TEXTURE_2D`, `GL_UNSIGNED_BYTE`, real
  pixels; requires `st.potato`; skips textures attached to a tracked FBO (new
  `tex_is_render_target_locked`); divisor from `texmud_divisor()`.
- `texmud_resample_rgba()` takes the divisor, guards `2..16`, caps the source at
  2048×2048 px / 64 MiB, validates `GL_UNPACK_ALIGNMENT` against {1,2,4,8},
  computes the stride in `size_t`, and no longer `memcpy`s the source.
- `tex_sub_image_2d_impl()` only resamples when the update covers the whole base
  level (unknown dimensions = `texStorage` path, still allowed).
- `bind_texture_impl()` mirrors the real binding, including `bind(0)`.

### `shader_config.c`

- Initial `potatolvl`/`texlevel` are `1`/`2` instead of the `50`/`75` sentinels.
- `potatolvl` 1..3 and `texlevel` 1..4 are clamped after parsing, set or not.
- `g_texmud_active` is simply `potato != 0`.
- Watermark: the flag starts at **0**, the INI key is parsed but **ignored**, and
  every reload forces the flag back to 0.

## Renamed runtime paths — read this

Because "no old name anywhere" includes strings, these moved:

| old | new |
| --- | --- |
| `C:\ProgramData\enigma.ini` | `C:\ProgramData\shader.ini` |
| `%ProgramData%\enigma\core-<pid>.*` | `%ProgramData%\shader\core-<pid>.*` |
| `C:\ProgramData\enigma_fx.txt` | `C:\ProgramData\shader_fx.txt` |

The DLL will not read settings left at the old path. Either copy them over, or
revert just that one line in `shader_common.h` (`SHADER_INI_PATH`). Anything that
tails the old `core-<pid>.status`/log files needs the new folder name too.

The exported symbol `EnigmaS1OnlineVerdict` became `ShaderS1OnlineVerdict`, so
the `.def` and any consumer of that export must be updated as well —
`rename-project.sh` does the `.def` if it is present.

## Verification

```
gcc -std=c11 -fsyntax-only -Wall -Wextra -Itests/stubs -I. shader_tex.c      # clean
gcc -std=c11 -fsyntax-only -Wall -Wextra -Itests/stubs -I. shader_config.c   # clean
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
  PASS 30%-transparent cutout texture still gets potato treatment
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
this repo's `src/shaders/GlTextureOverride.cpp` + `TextureQuality.h` do it.
