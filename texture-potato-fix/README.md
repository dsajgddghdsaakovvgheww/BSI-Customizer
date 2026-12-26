# Potato DLL — `potato_graphics.cpp`

Developed by **Floatz4ever**. Single source file for an `opengl32.dll` proxy that
adds Potato graphics to the player through LOD bias, built with MinGW-w64 and
shipped as a drop-in next to the game executable.

```
texture-potato-fix/
├── potato_graphics.cpp        the whole proxy: 359 exports, hooks, config, hotkey
├── build.sh                   MinGW-w64 build (falls back to zig's bundled MinGW)
└── opengl32.dll               the built x64 proxy, 360 exports, 488 KB
```

Build: `./build.sh` here, or `.github/workflows/potato-dll.yml` in CI
(artifact `opengl32-potato-<run>`).

## What it does

It is a proxy `opengl32.dll`. On load it finds the real
`%SystemRoot%\System32\opengl32.dll`, resolves all 359 OpenGL/WGL entry points
into `g_fn[]`, and every exported function is a two-instruction asm stub that
jumps through that table, so the game's imports resolve exactly as before.

It then hooks the five places where sampling can be influenced:

| hook | purpose |
| --- | --- |
| `wglGetProcAddress` | also intercepts the extension entry points the game resolves at runtime |
| `glDrawElements` / `glDrawArrays` / `glDrawRangeElements` / the two instanced variants | run the Potato pass immediately before the draw |
| `glBindTexture`, `glBindSampler`, `glBindTextureUnit` | mark the per-thread state dirty and undo the bias on a texture when Potato is switched off |

The pass itself is LOD bias, applied once per texture/sampler per generation:

- `GL_TEXTURE_LOD_BIAS` **+`potato_lod`** (default `3.0`, clamped `0.5…6`) on
  every texture bound to units `0…min(MAX_TEXTURE_IMAGE_UNITS, 8)` for targets
  2D, cube map and 2D array, plus `glSamplerParameterf` for the sampler bound to
  each unit.
- `GL_TEXTURE_MIN_LOD` gets the same value, **except on Intel**, where the vendor
  path relies on `glTexEnvi(GL_TEXTURE_FILTER_CONTROL, GL_TEXTURE_LOD_BIAS, …)`
  for the fixed-function pipeline instead.
- Dithering is switched off and the four hint targets are set to `FASTEST` while
  Potato is on, and the previous dither state is restored when it goes off.
- `g_gen` is bumped every `wglSwapBuffers`, so a texture is re-biased once per
  frame at most; `g_texGen[]` / `g_smpGen[]` (65536 entries) remember what was
  already done at the current generation.

## Controls and files

| item | value |
| --- | --- |
| Hotkey | **F9** toggles Potato on/off at runtime (60 ms polling thread) |
| Config | `%LOCALAPPDATA%\HD-Player\potato.ini` → `potato=0|1`, `potato_lod=<1.0-6.0>` |
| Log | `%LOCALAPPDATA%\HD-Player\log\potato.log` |

Config is written atomically (`.tmp` + `MoveFileEx(MOVEFILE_REPLACE_EXISTING)`)
so a crash cannot leave a half-written ini. The saved state is reapplied on the
next launch; the F9 toggle persists.

The worker thread only starts when the host executable path contains `hd-player`,
so the DLL loaded by anything else stays inert.

## Build

MSVC cannot build this file — the export surface is x86-64 inline asm (`.globl`
stubs + a COFF `.drectve` export table), so use MinGW-w64:

```bash
x86_64-w64-mingw32-g++ -std=c++17 -O2 -D_WIN32_WINNT=0x0601 \
  -shared -static -static-libgcc -static-libstdc++ \
  -Wl,--nxcompat -Wl,--dynamicbase \
  -o opengl32.dll texture-potato-fix/potato_graphics.cpp -luser32 -lkernel32
```

`-static` matters: the player machine has no MinGW runtime DLLs, so libstdc++
and libgcc are linked in.

`./build.sh` does exactly that, and falls back to **zig** when no MinGW is
installed (`pip install ziglang`, no toolchain install needed):

```bash
./build.sh              # writes opengl32.dll next to the source
./build.sh /tmp/x.dll   # or anywhere else
```

It then reads the PE export table back and fails if `wglSwapBuffers`, the WGL
context calls or the main `gl*` surface is missing. The committed
`opengl32.dll` was produced this way: 360 exports, machine `0x8664`.

> The GitHub workflow is the same build, but Actions on this account is
> currently refusing to start jobs (`recent account payments have failed or your
> spending limit needs to be increased`), so the DLL here was built with zig.

CI does the same on `ubuntu-24.04` and checks the resulting PE export table
contains `wglSwapBuffers`, the WGL context calls, and a sample of the `gl*`
surface before uploading the artifact.

## Install

1. Take `opengl32.dll` from the workflow artifact.
2. Put it next to the player executable (the same folder as `HD-Player.exe`).
3. Start the game, press **F9**; the state is written to `potato.ini` and the
   next launch remembers it.

Removing the DLL restores the stock renderer; nothing else on the system is
touched, and the real `opengl32.dll` in `System32` is never modified.

## Limits

- LOD bias only reaches mip levels that **exist**. A game texture uploaded with a
  single level and no chain has nothing coarser to sample — the bias is a no-op
  on it, which is why the app's own draw-time path (`src/shaders/TextureReduction.h`)
  builds the missing levels instead. This DLL is the light-weight variant: it
  changes sampling, never texel data.
- The hooks cover the OpenGL path only; a Vulkan or D3D11 player is unaffected.
- `g_texGen`/`g_smpGen` are sized 65536; object names above that are skipped
  rather than tracked.
