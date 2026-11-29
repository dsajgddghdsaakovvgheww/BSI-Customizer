# Static analysis: `FF POTATO GRAPHICS BY OPTIMA.rar`

Research note. The payload was **downloaded, listed, extracted and disassembled on Linux**.
It was **never executed, loaded, or installed** into any emulator or game.

## 1. Provenance

| field | value |
|---|---|
| Google Drive file | `FF POTATO GRAPHICS BY OPTIMA.rar` (id `1pK0pDl55Dfv0e7pf18Y_CPLxoNxcUs7d`) |
| owner | `aswinbabu756089@gmail.com` |
| size | 344,557 B |
| sha256 | `4ef00147fdb99bc61732160d7855cbaedda510427f48878fa00e32aab2a60a26` |
| format | RAR 5, `m3` compression, encryption record present; password `777` (as stated in the video) |
| payload total | 1,465,344 B over 6 DLLs |

It is the archive linked in the description of
"Free Fire PC Lag Fix 🔥 Potato Graphics Setup for MSI App Player".

## 2. Contents

```
FF POTATO GRAPHICS BY OPTIMA/
├── Intel/
│   ├── forte/dinput8.dll        243,712 B
│   └── leve/dinput8.dll         243,712 B
└── Nvidia e AMD/
    ├── bs4/forte/dinput8.dll    243,712 B
    ├── bs4/leve/dinput8.dll     243,712 B
    └── bs5/
        ├── forte/version.dll    245,248 B
        └── leve/version.dll     245,248 B
```

`forte` / `leve` is Portuguese for *strong* / *light* — two intensity presets, not vendor
variants. `Intel/forte` and `Nvidia e AMD/bs4/forte` are byte-identical
(sha256 `c956f2bd…3554`), so there are really **four distinct payloads**:

| distinct DLL | sha256 (prefix) | LOD bias |
|---|---|---|
| dinput8.dll `forte` | `c956f2bd04b2…` | **+3.0** |
| dinput8.dll `leve` | `25da83f0c7f5…` (`Intel/leve`) | **+1.5** |
| version.dll `forte` | `7440db72c09a…` | **+3.0** |
| version.dll `leve` | `b68e5b3586ff…` | **+1.5** |

## 3. What they are: DLL-proxy wrappers around OpenGL

Both proxy names are standard Windows "load-me-instead" slots
(`dinput8.dll` for the DirectInput loader, `version.dll` for the version-check loader).
Each DLL forwards the full export table and adds a `proxy_` duplicate of every export —
the textbook shim layout:

* `version.dll`: 17 real exports (`GetFileVersionInfo*`, `VerQueryValue*`, `VerLanguageName*`, …) **plus 17 `proxy_` twins**.
* `dinput8.dll`: 6 real exports (`DirectInput8Create`, `DllGetClassObject`, …) **plus 6 `proxy_` twins**.

PE32+ x64, image base `0x180000000`, MSVC 14.44, `.text` = 119 KB.
Version resource is a builder default: **`geanswag massinha`, FileVersion 1.0.0.0** — no
vendor branding, no PDB path, no source strings.

Imports are minimal and tell the whole story:

```
OPENGL32.dll : glGetString  glGetIntegerv  glHint  glDisable  glTexParameterf
               wglGetCurrentDC  wglGetProcAddress
KERNEL32.dll : LoadLibraryA GetProcAddress GetSystemDirectoryA CreateThread
               SuspendThread ResumeThread GetThreadContext SetThreadContext
               VirtualProtect VirtualAlloc FlushInstructionCache
               CreateToolhelp32Snapshot Thread32First Thread32Next
```

That kernel32 set (`SuspendThread` + `Get/SetThreadContext` + `VirtualProtect` +
`FlushInstructionCache` + thread enumeration) is an **inline-hook trampoline engine**:
it walks every thread, suspends it, patches the prologue of a GL function, and resumes.
`wglGetProcAddress` is used to resolve the rest of the ~2,700 GL entry points that appear
as strings in `.rdata`.

**No file, network, registry, or process-spawn API is imported at all** — zero matches for
`CreateFile`/`WriteFile`, `RegOpenKey`/`RegSetValue`, `WS2_32`/`WinHttp`/`InternetOpen`,
`WinExec`/`ShellExecute`/`CreateProcess`. It has no infrastructure to install anything,
phone home, or persist. That is not a safety guarantee (a hook engine can still crash the
game or fight the driver), but it rules out the usual malware behaviours.

## 4. What it actually changes — the exact operations

There is no config file, no INI, no environment variable. The settings are compiled in,
which is why there are six DLLs instead of one DLL plus a `.ini`.

### 4.1 `glHint` → `GL_FASTEST` (the cost lever)

One routine sets five hints:

```
glHint(GL_PERSPECTIVE_CORRECTION_HINT,        GL_FASTEST);
glHint(GL_FOG_HINT,                           GL_FASTEST);
glHint(GL_GENERATE_MIPMAP_HINT,               GL_FASTEST);
glHint(GL_TEXTURE_COMPRESSION_HINT,           GL_FASTEST);
glHint(GL_FRAGMENT_SHADER_DERIVATIVE_HINT,    GL_FASTEST);
```

`GL_PERSPECTIVE_CORRECTION_HINT = GL_FASTEST` is the visually significant one: it tells the
driver it may use **affine (screen-linear) texture mapping instead of correct perspective
interpolation** — the classic PS1 / "wobbly, swimming texture" look.

### 4.2 Switch anti-aliasing and dithering off

```
glDisable(GL_POINT_SMOOTH);    // 0x0B10
glDisable(GL_LINE_SMOOTH);     // 0x0B20
glDisable(GL_POLYGON_SMOOTH);  // 0x0B41
glDisable(GL_DITHER);          // 0x0BD0
glDisable(GL_FOG);             // 0x0B60
```

### 4.3 `glTexParameterf` with a texture LOD bias (the "potato" lever)

The hooked texture-parameter path forces the LOD bias on every texture:

```
glTexParameterf(target, GL_TEXTURE_LOD_BIAS, bias);      // 0x8501
glTexParameterf(target, GL_TEXTURE_MIN_LOD,  bias);      // 0x813A
```

with `bias` = **+3.0** (`forte`) or **+1.5** (`leve`). A positive LOD bias makes the sampler
pick **coarser mip levels**: a texture that would be sampled at 256×256 is sampled at 32×32
(`2³`) or 90×90 (`2^1.5`). This is literally "lower texture resolution", applied per draw
call, without touching any asset.

This also explains the two spellings: the Intel/`bs4` builds use `dinput8.dll`, the
BlueStacks 5 build uses `version.dll` — same payload, different proxy slot, because BS5
loads a different set of the emulator's own DLLs.

### 4.4 What it does **not** do

* No `GL_NEAREST` / `GL_LINEAR` / mipmap-filter override. `0x2600` and `0x2601`
  (`GL_NEAREST`, `GL_LINEAR`) and `0x2800`/`0x2801` (the filter enums) never appear as
  operands — the single `0x2800` occurrence is a baked constant in `.rdata`, unreferenced by
  any code path.
  **It deliberately keeps linear filtering.** The blockiness in the video comes from
  mip-crushing the textures, not from nearest-neighbour sampling.
* No `GL_TEXTURE_MAX_LEVEL` clamp (it would be the cleaner "kill mipmaps" lever; it is absent).
* No shader replacement (`#version`, `precision`, `gl_FragColor` — none present).
* No resolution or viewport change (`GL_VIEWPORT` is not touched).

## 5. Ground truth this gives us for BSI Customizer

Two findings matter for our own "Potato graphic" mode:

1. **The reference look is confirmed as a resolution/texture-space effect, not a blur.**
   "Low-res textures + no AA + no dither + affine warp." Coarse *quantisation*, never a
   smoothing pass. This is the same conclusion our 4.1.10 rewrite arrived at empirically —
   the block pass must be nearest-sampled and the dither must be constant per block.
2. **We cannot replicate §4.3.** A screen-space post pass cannot reduce the input texture
   resolution: once the frame reaches our shader, the texels are already sampled. What we
   *can* do is what 4.1.10 does — snap the frame to a coarse cell grid with nearest sampling
   and flatten the palette — which produces the same visual signature (flat, blocky, banded)
   from the other direction. The gap is the sub-texel wobble of affine mapping, which would
   require intercepting the game's GL draw calls, not a post process.

Our texture-stat path is inert on this emulator anyway (1338/1338 draws refused,
`single-level=1`), so the LOD route is closed to us.

## 6. Recommendation

Do not install these DLLs. They are not malicious by construction, but they are unsigned
MSVC binaries that patch a third-party OpenGL driver's code pages inside the emulator
process; a driver-version mismatch means a crash, and the author's own video states
Windows Defender flags the archive and that the FPS gain "might not" happen.

The analysis above is enough: the technique is understood, quantified (+1.5 / +3.0 LOD
bias, 5 hints to `GL_FASTEST`, 5 AA/dither switches off), and the part we cannot copy is
identified. Nothing further is needed from the payload.
