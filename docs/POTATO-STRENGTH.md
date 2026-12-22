# Graphics degrader strength: actual processing, not a weaker-success indicator

## Current requirement and installed status

The user explicitly selected **live Settings On/Off + 0–100 strength**, retaining
native Save/Discard. The unchanged tutorial DLL has no supported live-control
ABI; manual fixed-strength swapping/restarts do not meet this requirement. The
independent controls below are retained. [Current draw-write-footprint work](POTATO-DRAW-WRITE-FOOTPRINT.md)
fixes a separately reproduced tracking defect, **not proven game acceptance**.
The latest installed v6 result remains **5,950 frames / 11,663 NoSampler
inspections / zero bindings**, as [recorded separately](POTATO-PENDING-COPY-LEDGER.md).

The historical snapshots used during slider work had **3,145 and 856 NoSampler inspections,
zero linked producer inspections and zero prepared draws/private bindings**, at
saved **100%**. That is **no applied Potato texture reduction**, not a small/weak
effect. Their 1,577 and 2,993 processed frames refer to independent presentation
grading. Neither those frames nor an armed/saved switch establishes changed
textures. In those reports, the inspected mutable RGB 256x256 consumer specifically
reports legal **GL_LINEAR 0x2601**, not missing required mip 1. That legal
descriptor used to be fatal; [the base-only repair](POTATO-BASE-ONLY-FILTER.md)
now admits it when the resource really stores a chain, and still refuses a
single-level resource.

The [immutable mip/view repair](POTATO-MIP-QUALIFICATION.md),
[native image links](POTATO-NATIVE-IMAGE-BINDINGS.md) and
[resource-only route follow-up](POTATO-RESOURCE-ONLY-ROUTES.md) independently
repair demonstrated gaps and pass authored sampling tests. None diagnoses the
unseen game material path or proves installed-game success. Increasing strength
cannot make a rejected resource eligible.

## Control and saved behavior

- **Potato strength** uses the player's stock `UiSlider`, from **0 to 100%** in
  integer steps, beneath the independent graphics degrader switch. Its native
  pointer/keyboard/theme behavior is retained; it is not a hand-painted control.
- **0% leaves uploads untouched**, **50% blends half of the degraded result**,
  and **100% applies the full level-4 ENIGMA-style resample**. Intermediate
  values control the visual amount of degradation, not a promised FPS gain.
- Changes remain a **draft until native Save changes**. Native No/Discard
  restores the saved percentage. Visual presets, Enhance and Reset visuals
  preserve it. The visual-effects checkbox and optional native Display size
  do not control the texture slider.
- A texture-only strength Save does not write Display, request a restart,
  generate mipmaps, resize a frame, reset a driver profile or edit a source
  texture/sampler. The driver-override review is automatic: entering the tab
  and Save both stamp the saved Potato switch's review flag (the page can never
  turn Potato on by itself), and the runtime still checks every sampler before
  replacing it. The preference schema keeps requiring the flag, so an old
  `bsi.shaders.v3` file with Potato on and no review still loads as native.
- The UI calls the control **Graphics degradation strength** and the copied
  status distinguishes saved strength, zero/native pass-through and eligible
  upload counts. A resampled upload count is not a measurement of changed
  in-game pixels, memory savings or FPS.

## Render-thread implementation

The saved integer reaches `TextureConfiguration` and the mutex-consistent
upload route. For eligible OpenGL/GLES 2D client-memory uploads, BSI box-averages
the incoming RGB/RGBA pixels to a fixed level-4 (1/16 linear-dimension) image,
then bilinearly restores the original upload size. The saved strength is the
blend amount between the untouched pixels and this resampled result: 0% bypasses
processing, 50% mixes equally, and 100% uses the full degraded result. No source
texture, sampler or existing resident image is edited.

This is deliberately not the supplied `version.dll` proxy: it does not replace
Windows version APIs, install a system-wide DLL, or add the archive's global GL
state toggles. Only owned game drawables and supported uploads qualify;
translucent RGBA, PBOs, custom unpack layouts, protected content, unsupported
formats, DirectX and Vulkan pass through unchanged. The independent visual frame
shader and optional render-resolution setting are not controlled by this slider.
Unsupported resources stay native regardless of strength; the percentage is not
an FPS or memory-reduction promise.

## Preferences and migration

`bsi.shaders.v4` added `potatoStrength` (integer 0..100) to saved values,
including durable native Display transactions. `bsi.shaders.v5` then added the
frame `smoothness` weight (0..100), because the player's inspected game frame is
a single-level 256x256 RGB texture copied from a renderbuffer: it has no mip
level for any sampler plan to select, so the only honest coarsening lever is a
screen-space filter on the presented frame. Schemas v1-v4 remain readable and are
decoded against their own exact key count; a missing `smoothness` becomes 0,
which is byte-identical native rendering. A v4 file that carries a v5 key is
refused instead of guessed.
missing legacy strength becomes 100 **in memory**, preserving previous On/Off
and native-resolution recovery. Opening does not rewrite preferences. Explicit
Save writes v4 atomically with the existing external-edit/lock/journal checks.
Invalid, fractional, nonfinite, string, boolean or out-of-range percentages are
refused rather than coerced/clamped. Older binaries that cannot read v4 must not
be used to overwrite its retained native Display recovery evidence.

## Validation and limits

Executed locally for the slider:

- Native **8/8 CTest** and ASan/UBSan/leaks **8/8**, including actual SwiftShader
  Vulkan controls. Policy tests cover every integer percentage, zero, invalid
  values, old defaults, view/device limits and unchanged source descriptors.
- Actual production sampler doubles sweep **three complete 0..100 ranges** on
  each API, with bounded live private samplers, exact source/binding restoration
  and explicit release. Runtime tests reject stale old-strength evidence.
- Actual GLES 3.1 ANGLE/SwiftShader **0/25/50/75/100% pixels**, both source modes
  and native gradients 0/4, with full-frame exact Off, unchanged source LOD and
  preserved pending application error. At native gradient 0 all five outputs
  differ. Existing immutable/direct/transfer/material and grading pixels pass.
- Physical native Qt slider, keyboard, Save/Discard, zero, invalid bridge input,
  visual-reset independence, v1/v2/v3 migration/reopen/journal and actual Windows
  hook-to-original percentage assertions are added to the exact-head CI tests.
  Their execution conclusions and candidate package verification are recorded
  on [draft PR121](https://github.com/dsajgddghdsaakovvgheww/BSI-Customizer/pull/121),
  not inferred from source or a local cross-compile.

These are authored software/resources/contracts, not installed Free Fire or
physical-GPU acceptance. DirectX/Vulkan game texture replacement is still not
implemented. Opaque mipmapped HUD/RGB data maps may also change. No allocated-
memory, FPS, universal GPU/API or account-safety promise; no original DLL/code
redistribution, public release, merge or tag.

## Frame Smoothness (v4.1.8) → the potato passes (v4.1.9): what went wrong

v4.1.8 shipped one screen-space lever named "Smoothness" that applied a widening
Gaussian, and the in-game evidence showed why that was wrong: `processedFrames` reached
9763 with the pass unambiguously running, and the visible result was a blurred game, not
a low-end one. A blur averages neighbours, which is what a display already does; "potato
graphics" means the opposite — fewer, bigger pixels, a crushed palette, banding and
grain. v4.1.9 replaces that lever with four passes and adds
`potatoAltersFrame`/`coarseness`/`colordepth`/`dither`/`grain` to the status token so
"the pass rendered" can no longer be confused with "the picture changed".

v4.1.8's own verification, kept for the record:

The status token settles the question the mip plans kept failing: the inspected
game resource is a **256x256 `GL_RGB` texture with `single-level=1`, immutable=0,
base/max 0/1000**, and the copy ledger attributes 2198 `copy-subimage` edges to
`renderbuffer` sources awaited by a single output. That is the game's own final
frame, copied out of a renderbuffer into a one-level texture. There is no coarser
level to select, so no sampler/mip plan can ever make it look softer.

`smoothness` therefore acts on the **presented frame** in the existing post-process
pass: it reads a widening 7x7 kernel of final pixels (`radius = 1 + 2s`,
`max(0, 1 - d/(1.25r))^2` weights, `mix(c, taps, .92s)`). Measured through the
production GLES pipeline on ANGLE/SwiftShader, detail energy for 0/25/50/75/100 is
`1312629 / 1267277 / 1074794 / 886955 / 719836` on a textured frame: monotonic,
distinct, and byte-identical to the native frame at 0.

Honest limits:

* It removes visible detail from the final image. It does **not** make the game
  sample coarser mips, because the frame it samples has none.
* It is not a resolution change, an FPS claim, or evidence about the user's GPU.
* It always goes through the existing single post-process pass; a Smoothness-only
  profile does not add a second pass, a readback or a resolution change.

## What shipped, and how it was verified

`v4.1.7` (branch `arena/d3aece89-bsi-customizer`, commit `398b3c5`) is the first
release that contains the Smoothness control. Verification actually executed:

* Production GLES pipeline on ANGLE/SwiftShader: the detail curve above, plus a
  neutral byte-identity check, reference colour math, source alpha, host-state
  restoration and pending-error preservation (`tests/shaders_gpu_test.py`).
* Windows WARP DirectX and native Vulkan pixel tests now drive every spatial index
  including Smoothness, each asserting byte-exact native at 0, strict monotonic
  decrease, alpha preservation and <62% detail at full strength.
* The Vulkan push-constant layout is derived from `controls.size()`; the earlier
  hand-written offsets were rejected by Khronos validation in CI, and the pixel job
  now runs with validation on.
* Schema: v1-v4 files decode against their own exact key count, v5 is the only
  writer, the interrupt journal accepts every readable schema, and the live Save
  path normalises a draft that predates the newest control instead of refusing it.
* `tests/potato_status_token_test.py` guards the layout, the schema list and the
  detail metrics at source level, each with a negative control that was run.

Not verified: any of this inside the user's installed player, their GPU, or their
game. The status token and its classifier remain the only in-game evidence channel;
a new token from a run with Smoothness above 0 is what would close that gap.
