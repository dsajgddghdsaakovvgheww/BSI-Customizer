# FORGE X — BSI Customizer (WPF frontend)

FORGE X is the replacement frontend for BSI Customizer: a native
**C# / .NET 10 / WPF** desktop app (MVVM) that drives the existing
`forge-shell.exe` C++ engine. No Electron, WebView2, Chromium, Python or
Qt frontend is involved.

- Location: `frontend/ForgeX` (app), `frontend/ForgeX.Tests` (offline tests)
- Target: `net10.0-windows`, `UseWPF`, MVVM via CommunityToolkit.Mvvm,
  DI via Microsoft.Extensions.Hosting
- Backend: `forge-shell\forge-shell.exe` (unchanged C++ engine)

## Build & run

Requires the **.NET 10 SDK**. If the SDK is not on `PATH`, point
`DOTNET_ROOT` at it (e.g. `%LOCALAPPDATA%\Microsoft\dotnet`).

```powershell
cd frontend\ForgeX
.\build.ps1              # debug build
.\build.ps1 -Test        # build + offline test harness
.\build.ps1 -Run         # build + launch in --preview mode (no login)
.\build.ps1 -Publish     # framework-dependent win-x64 publish + staged engine
```

`-Publish` writes `frontend\ForgeX\publish\` and stages the engine next to
`ForgeX.exe`: `forge-shell.exe` plus its delay-loaded `AppCore.dll`,
`Ultralight.dll`, `UltralightCore.dll` and `WebCore.dll`. Publishing only
the exe makes Windows fail to load the engine dependencies, which surfaces
as "engine returned no result" / no target detected. `EngineLocator` also
finds the engine in the repo layout or via `FORGEX_ENGINE`.

Manual build:

```powershell
dotnet build frontend\ForgeX\ForgeX.csproj -c Debug
frontend\ForgeX\bin\Debug\net10.0-windows\ForgeX.exe --preview
```

## Authentication

Discord PKCE (authorization code + S256) with the **built-in public
client config** — the same flow as the C++ `AuthManager`. There is no
client secret in the frontend, no simulated login, and the app never
renders as authenticated without a real token exchange:

- `Auth/ DiscordAuthService.cs` — PKCE, loopback redirect
  (`http://127.0.0.1:37113/auth/discord/callback`), token refresh, DPAPI
  session file shared with previous builds
  (`%LOCALAPPDATA%\BSI\Customizer\forge-session.bin`).
- `Auth/AuthConfig.cs` — public client ID / scopes / redirect; no secrets.
- `--preview` is the only bypass and is clearly labelled "Preview" /
  "AUTH Preview" everywhere.

## Engine protocol (native seam)

Every backend operation goes through one process boundary:

```
forge-shell.exe --engine-file <req.json> --out <res.json>
req.json  = { "command": "...", "payload": { ... } }
res.json  = { "ok": bool, "out": json-string, "err": string }
```

- Resource reads run unelevated.
- Writes self-elevate via UAC inside the engine, create a backup and
  verify by re-reading the resource.
- Commands used by this frontend: `engine.installs`, `engine.resources`
  (`scan` / `read` / `write`), `engine.theme` (`read` / `apply`),
  `engine.backup` / `engine.backupRestore` (Recovery), `engine.rpcid`
  (`find` / `status` / `replace` / `undo`). The Color Studio dry run
  validates locally before calling `apply` — the engine has no separate
  dry-run op, and this doc previously over-claimed `engine.restore` and a
  `theme dryrun` action.
- Integrity, Debloat, Boot Experience, Skins, Player Interface and the DLL
  Patcher are native C# engines and do not go through this seam; privileged
  ones re-launch the app as `ForgeX.exe --native-op <job> --native-result
  <res>` with UAC (see below). Their ops are `integrity.*`, `debloat.*`,
  `boot.*`, `skin.apply`, `appearance.apply`, `dll.apply` / `dll.restore`.
  Skin and appearance batch runs execute every engine read/write inside
  **one** elevated helper so the whole batch needs a single UAC prompt.
- `NativeEngine` (Core/NativeEngine.cs) is the only place that spawns the
  engine; view models never invent results. If the engine or a command
  is unavailable, the UI says so (`ENGINE OFFLINE`, "backend unavailable"
  badges, disabled controls).

## App structure

```
ForgeX/
  App.xaml(.cs)            DI host, theme resources, window creation
  MainWindow.xaml(.cs)     custom chrome, status bar, capture mode
  Views/                   Shell + 17 pages (View × ViewModel DataTemplates)
  ViewModels/              MVVM state, commands, engine calls
  Controls/                ColorPicker (HSV/alpha), AvalonEdit tweaks
  Design/                  Colors, Typography, Dimensions, control styles
  Core/                    AppState, NativeEngine, EngineLocator, settings
  Core/Patchers/           Integrity, Debloat, conf parser, PE reader, UAC ops
  Auth/                    Discord PKCE service + config
  Boot/                    native boot-screen patcher (see below)
  Interop/                 dark chrome, DPI helpers
```

Sidebar: WORKSPACE (Overview, Color Studio, Resource Explorer) ·
PATCHING (Performance, Player Interface, Boot Experience, DLL Patcher,
Discord Presence) · TOOLS (Integrity, Debloat & Android, Skins,
Collection, Recovery) · SYSTEM (Settings, Logs, About). Every nav item
resolves to a real page with a real native path; where a backend cannot be
connected the page says so explicitly, never with fake controls.

## Boot Experience (native patcher)

`Views/BootExperienceView` is the WPF port of the "Boot Wallpaper
Patcher" script: profile detection (MSI vs BlueStacks), static boot
wallpaper, live boot video, clean look and boot-ad removal. It does **not**
go through the engine — the pipeline is native C# in `Boot/`:

- `BootQrc` — byte-exact qrc (zlib) stream scan/replace, Qt 5.15 compiled
  `qv4cdata` unit patching (`overlayPrimary` → transparent, unit
  invalidation), classic QML clean-look regexes, Qt 6 5.22+ boot item
  rebuilt from the checked template (interface diff guard), boot-ad
  stripping and in-app ad patches.
- `BootJpeg` — finds the boot wallpaper JPEG slots inside the exe and
  refits the chosen image at each slot's exact resolution (WPF imaging,
  quality ladder, zero-padded same-size write).
- `BootPatcher` — `.bak` baseline + `.patchinfo` SHA-256, atomic
  same-size write, video copy to `assets\boot.<ext>`, cache clearing,
  restore.
- `BootElevation` — if the app is not elevated, it re-launches itself as
  `ForgeX.exe --boot-patch <job> --boot-result <res>` with UAC; the
  helper runs `BootCli` and reports logs/results as JSON. A cancelled UAC
  prompt is reported as a cancelled patch, never as success.
- The script's anti-tamper / integrity-guard / debugger-detection code is
  deliberately **not** ported; only the patcher behaviour is.

## Integrity & Debloat (native patchers)

Both are C# ports of the retired Qt modules (`src/core/IntegrityPatcher.cpp`,
`DebloatConfig.cpp`, `DebloatPatcher.cpp`) and live in `Core/Patchers/`:

- `PeImage` — minimal PE32+ reader (sections, RVA↔raw mapping).
- `IntegrityPatcher` — finds the `E8 .. 84 C0 74` JZ on "failed to verify"
  and the RIP-relative LEA near the integrity strings, requires exactly one
  verified site, keeps a `.bak` once, writes two `90 90` bytes with a
  same-size verified write and rollback, restores from the backup when the
  backup proves the patch. Analysis is read-only and always allowed; patch,
  dry run and restore run elevated and refuse while `HD-Player` is running.
- `ConfFile` + `DebloatPatcher` — byte-preserving `bluestacks.conf` edits
  (BOM, quoted spans, comments, duplicate-key refusal), ads/telemetry/
  download/cloud/ADB flips, per-instance `notifications`, `enable_high_fps`,
  `max_fps`, `enable_vsync`, `split_ad_enabled`, tagged hosts ad block,
  cloud folders parked as `.bsi-disabled`, and `HKCU\...\GpuPreference=2;`
  with the exact before-value recorded. A JSON state file under
  `%APPDATA%\ForgeX\debloat\` enables a restore that only rewrites values
  this app actually wrote.
- `NativeOps` — unprivileged work runs inline; privileged work re-launches
  `ForgeX.exe --native-op … --native-result …` with `runas`. Win32 1223 is
  reported as "Administrator approval was cancelled — nothing was changed."
- The real 5.22.75 install currently analyzes as **AMBIGUOUS · NO WRITE**
  (1604 clean candidates, no unique verified site): the legacy anchor
  strings differ in this build, so the patcher refuses instead of writing.
  Debloat detects the `Pie64` instance and shows which switches are already
  in place. Neither was applied to the real player in this session.

## Design system

- Six runtime themes (`Core/Theme.cs`): **Rose Noir** (default, warm rose
  glass over ink), Midnight Snow, Emerald Haze, Amethyst Fog, Ember Dusk and
  Platinum. Each palette supplies every brush key (backgrounds, text,
  accent, success/warning/error, glass, backdrop, snow tint) and they swap
  live through `DynamicResource`; the choice persists in
  `%APPDATA%\ForgeX\settings.json`.
- Falling snow + glass morphism: a snow particle layer drifts behind every
  page, tinted by the active theme (`Snow` brush), over frosted cards with
  translucent gradients and hairline borders. The Settings → APPEARANCE
  switch (and Windows reduced-motion) stops both snow and decorative motion.
- Static fallback palette (`Design/Colors.xaml`) is Platinum for design
  time: bg `#090A0C`, sidebar `#0D0F13`, workspace `#0B0D10`; elevated
  `#1C2126`, border `#2B3239` / `#1D2228`; text `#F1F3F6` / `#A9B0BA` /
  `#747E89`; silver `#C3CBD5`, platinum `#E8ECF2`; success `#70D6A0`,
  warning `#E5B86C`, error `#EF8290`.
- Glass surfaces: cards use a translucent black gradient over the ambient
  layer with a `#17FFFFFF` hairline; hover lifts the border to `#33FFFFFF`.
  Buttons: platinum gradient primary with a clipped sheen sweep, 1 px hover
  lift, 2.5 % press scale; ghost buttons are glass. Switches animate the
  knob (36×20, white track when on); nav rows animate a silver selection
  bar + gradient pill.
- Motion (`Core/Motion.cs`): ambient diagonal bands drift on a 46 s
  sine loop; shell/header/page stagger on entrance; page changes fade/rise;
  log rows slide in; a 2 px silver sweep runs while `AppState.Busy`; gate
  errors shake; boot success pops in. All decorative motion is skipped when
  `SystemParameters.ClientAreaAnimation` is false or the Settings →
  Appearance switch is off (persisted as `DecorativeMotion` in
  `%APPDATA%\ForgeX\settings.json`). No custom cursor, keyboard focus
  visuals are untouched.
- Type: Segoe UI Variable (Text/Display), Cascadia Code for mono, Segoe
  Fluent Icons for glyphs.
- Density: 4 px spacing grid, 6–10 px radii, IDE-like row heights.

## Verification (this build)

- `dotnet build` clean; offline harness green (`frontend\ForgeX.Tests`:
  engine JSON parsing incl. the numeric `qt_major` regression, RPC/theme/
  scan models, hex/color utilities, boot engine qrc round-trip and
  modern/classic/JPEG boot patches, byte-preserving conf parsing, debloat
  and hosts plans, and a full synthetic integrity analyze → dry run →
  patch → re-analyze → restore).
- CI: `.github/workflows/forgex-ci.yml` restores, builds, runs the harness
  and publishes the app as an artifact on `windows-latest` for pushes and
  pull requests touching `frontend/`.
- Live analysis of the installed 5.22.75 player: Integrity reports
  "AMBIGUOUS · NO WRITE — 1604 candidates, no unique verified site" and
  writes nothing; Debloat detects `Pie64`, already-on switches, hosts/cloud
  state. Nothing was written to the real player in this session.
- Live run against the local engine (MSI App Player 5.22.75.6322):
  installs detection, 736-resource scan (P1:149, P2:17, P3:570), 94
  theme tokens from `UiThemeObject.qml`, real QML resource read into the
  editor, real RPC app ID (`821361671729709086`), backups list.
- Boot Experience captured live: detection resolved
  `C:\Program Files\BlueStacks_msi5\HD-Player.exe`, version
  5.22.75.6322 → `QT6 · LIVE` mode. The patch itself was exercised only
  on synthetic fixtures this session; the real player was not modified.
- Screenshots: `artifacts/screenshots/00-gate … 16-about` (1440×900,
  captured with `--preview --capture <dir>` from the **published**
  `publish/ForgeX.exe`, which proves the staged engine works outside the
  repo: MSI App Player detected, 736 resources scanned, 94 tokens read).

See `FORGE-X-FEATURE-MATRIX.md` for per-feature status and
`FORGE-X-MIGRATION.md` for rollout/rollback notes.

## Limitations

- Writes need the player closed and trigger UAC via the engine.
- The Boot Experience patcher writes with UAC via its own elevated helper;
  it has not been run against the real player in this session. Classic
  5.15 compiled-unit patching and the 5.22+ template are covered by
  synthetic fixtures, but unusual builds can be rejected by the
  interface guard ("different boot screen" message).
- The Qt in-dialog FPS-slider detour (`FpsPatcher`) is not ported; the
  player's own `enable_high_fps` / `max_fps=240` / VSync-off switches on
  Debloat & Android are the supported path, and Performance says so.
- Skins, Collection, Player Interface and DLL Patcher now have real native
  paths (QML skin compiler + icon SVGs, local skin library, literal design
  tokens over `UiThemeObject.qml` / `plr.qml`, PE startup-import injection
  with hash-bound backup/journal/rollback). None has been applied to the
  real player in this session; the harness exercises them on synthetic
  fixtures only. Real applies need the player closed + UAC, and the DLL
  Patcher states that changing the EXE invalidates its Authenticode
  signature and never calls the exported function.
- Paper Light is the first light palette; it inverts hover/pressed/selection
  sheens and ambient bands, but a handful of page-level XAML overlays that
  hardcode white alphas may still need a readability pass on real captures.
- Integrity on 5.22.75 currently refuses with "AMBIGUOUS · NO WRITE":
  the legacy anchor strings are absent, so no unique site exists. Fixing
  this needs per-build anchors; the safe refusal is intentional.
