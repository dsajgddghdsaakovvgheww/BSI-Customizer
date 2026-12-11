# FORGE X — Feature matrix

Status legend:

- **Verified** — exercised against the real local engine (MSI App Player
  5.22.75.6322 / Qt 6) from this UI build or its capture run.
- **Verified (synthetic)** — the native code path runs end-to-end in the
  offline harness against synthetic exe fixtures; it has not been applied to
  the real player in this session (that needs the player closed + UAC).
- **Engine-verified** — the backend operation was proven earlier at the
  engine protocol level; the UI path is wired, but the write was not
  repeated in this session (writes need the player closed + UAC).
- **Unavailable** — no engine operation exists; the page is an explicit
  placeholder, nothing is simulated.
- **Planned** — roadmap only; controls are disabled or absent.

| Area | Feature | Status | Evidence / notes |
| --- | --- | --- | --- |
| Auth | Discord PKCE sign-in, refresh, DPAPI session file | Verified | Same service/protocol as C++ AuthManager (loopback `:37113`); user confirmed login works. Preview mode is labelled everywhere. |
| Auth | Sign-out / forget saved session | Verified | Settings page, session file `%LOCALAPPDATA%\BSI\Customizer\forge-session.bin`. |
| Detection | Install detection (`engine.installs`) | Verified | "MSI App Player — C:\Program Files\BlueStacks_msi5\HD-Player.exe · Qt 6" in UI; numeric `qt_major` parse fixed + regression-tested. |
| Detection | Player process running state | Verified | Process check shown on Overview/Performance ("Not running"). |
| Shell | Custom chrome, drag/snap, min/max/close, dark title bar | Verified | Visual capture of 17 pages incl. gate. |
| Shell | Sidebar navigation, breadcrumbs, log drawer, status bar | Verified | Capture traverses every nav item; log shows real engine lines. |
| Shell | Design system: graphite/silver/platinum glass, ambient bands | Verified | 17-page capture from the published build; palette and glass tokens in `Design/`. |
| Shell | Six themes: Rose Noir (default), Midnight Snow, Emerald Haze, Amethyst Fog, Ember Dusk, Platinum | Verified | Settings → APPEARANCE; `Core/Theme.cs` palettes swap every `DynamicResource` brush at runtime and persist in settings. |
| Shell | Falling snow + glass morphism | Verified | Snow particle layer and frosted card gradients run on every page; snow tint follows the active theme; disabled with decorative motion. |
| Shell | Motion: entrance, page fade/rise, nav indicator, switches, busy line, log slide-in, error shake, success pop, button ripple, card spotlight | Verified (capture) | Central `Core/Motion.cs` gate skips decorative motion when Windows reduced-motion is on or the Settings switch is off. Hover/ripple/spotlight were not click-tested in capture mode (it never uses the pointer); code attaches via styles and the app ran all pages without error. |
| Settings | Decorative motion toggle (persisted) | Verified | APPEARANCE card; `DecorativeMotion` in `%APPDATA%\ForgeX\settings.json`; system reduced-motion always wins. |
| Resources | RCC scan (`engine.resources` scan) | Verified | 736 resources, pools P1:149 · P2:17 · P3:570. |
| Resources | Resource read (`read`) | Verified | Real `KmmEditorDontForwardKeys.qml` text in AvalonEdit (unelevated). |
| Resources | Editor: line numbers, current line, Ctrl+F search, dirty guard | Implemented | Not exercised in the capture run (interactive only). |
| Resources | Save to EXE (`write`) + backup + re-inflate verification | Engine-verified | Engine writes self-elevate (UAC), back up and verify by re-read. Not re-run this session. |
| Resources | Extract single resource | Implemented | Reads via engine and saves bytes; not exercised this session. |
| Color Studio | Palette read (`engine.theme` read) | Verified | 94 tokens from `:/UiThemeObject.qml` (compressed). |
| Color Studio | Staging, shared-name detection, dry run | Implemented | UI staging works; dry run calls engine validation. |
| Color Studio | Apply palette (`engine.theme` apply) | Engine-verified | ARGB patch with backup + post-write re-read of in-EXE values; requires player closed + UAC. |
| Color Studio | HSV/alpha picker, hex/RGBA fields, presets | Verified | Captured live (primary100 selected, presets visible). |
| Presence | RPC status (`engine.rpcid` status) | Verified | Current app ID `821361671729709086` read from the player. |
| Presence | RPC find (candidate scan) | Implemented | Engine command wired; not executed in this session. |
| Presence | RPC replace / undo | Engine-verified | Rewrites shipped copies, keeps `.rpcid-bak`; writes need player closed + UAC. |
| Performance | Graphics / FPS DLL detection | Verified | `HD-Opengl-Native.dll` 5.22.75.6322, `Qt6QuickTemplates2.dll` 6.7.2.0. |
| Performance | High frame-rate mode | Available via player setting | Points at the real `enable_high_fps` / `max_fps=240` / VSync-off switches on Debloat & Android; the game and GPU still decide what is drawn. The Qt in-dialog slider detour (`FpsPatcher`) is not ported, and the page says so. |
| Recovery | Backup listing | Verified | 4 real backup folders under `%LOCALAPPDATA%\BSI\Customizer\backups`. |
| Recovery | Create backup now | Implemented | `engine.backup`; not run this session. |
| Recovery | Restore selected | Engine-verified | `engine.backupRestore` copies files back; destructive, not run this session. |
| Player Interface | Layout/widget presets | Unavailable | Placeholder: only resource editing exists today. |
| Boot Experience | Target detection (MSI/BlueStacks profile, version, Qt 5/Qt 6 mode) | Verified | Capture read the real install: `C:\Program Files\BlueStacks_msi5\HD-Player.exe`, 5.22.75.6322 → "QT6 · LIVE", badge "MSI 5.22.75". |
| Boot Experience | Static wallpaper (JPEG slot refit) | Verified (synthetic) | Native C#: every boot JPEG slot found (>15 KB, 1.5–2.2 ratio), refit at the slot's exact resolution, zero-padded same-size write. |
| Boot Experience | Live wallpaper (boot video) | Verified (synthetic) | Video copied to `assets\boot.<ext>`; Qt5 host QML injected after the boot `Image`, Qt6 boot item rebuilt from the checked template. |
| Boot Experience | Clean look + ad removal | Verified (synthetic) | Overlay `overlayPrimary` → transparent (compiled unit + QML), solid fallback removed, wallpaper shown, "Loading…" cleared; BlueStacks profile also strips promo grid/banner/Click/"exit promotions" (classic: side ads). |
| Boot Experience | `.bak` baseline, `.patchinfo` SHA, atomic same-size write, cache clear, restore | Verified (synthetic) | Harness: first patch creates the backup, re-patch starts from `.bak`, restore returns byte-identical exe; cache folder deleted; elevation helper path reports UAC cancellation honestly. |
| Boot Experience | Patch the real player | Not run | Requires closing the player and UAC approval; the pipeline was only exercised on synthetic fixtures in this session. |
| DLL Patcher | Named DLL patches | Unavailable (Planned) | Detection only; no verified patch targets exist for this build. |
| Integrity | Disk-integrity check analysis, patch, dry run, restore | Verified (synthetic) | C# port of the native patcher: PE32+ `.text` JZ→NOP with unique anchor site, `.bak` preserve-once, same-size verified write, rollback. Real 5.22.75 install reports "AMBIGUOUS · NO WRITE — 1604 candidates, no unique verified site" and writes nothing; patching a real EXE needs it closed + UAC. |
| Integrity | Per-operation UAC elevation | Verified (synthetic) | Self-relaunch `--native-op`/`--native-result` with runas; Win32 1223 is reported as "Administrator approval was cancelled — nothing was changed." |
| Debloat & Android | Byte-preserving `bluestacks.conf` switch flips | Verified (synthetic) | BOM/quotes/comments/duplicate-key refusal preserved; ads, telemetry, download, cloud, ADB and per-instance (notifications, high-FPS, max_fps, VSync, split ads) flips covered by harness. Detection verified on the real install (Pie64 instance). |
| Debloat & Android | Hosts ad block, cloud folder park, HKCU GPU preference | Verified (synthetic) | Tagged hosts block with two ad domains, cloud dirs renamed `.bsi-disabled`, `GpuPreference=2;` captured before write; state JSON keeps exact before/after per key for restore. Apply to the real conf needs the player closed + UAC — not run this session. |
| Skins | Skin bundles | Unavailable (Planned) | Palette presets exist in Color Studio. |
| Collection | Saved collections | Unavailable (Planned) | Presets live in Color Studio. |
| Settings | Engine location, session, folder shortcuts | Verified | Shows real engine path; sign-out & forget session wired. |
| Logs | Session log (engine output) | Verified | Entries written by real operations (scan/theme/detection). |
| About | Backend contract, versions | Verified | Lists actual engine commands and connection state. |
| Tests | Offline harness | Verified | `dotnet run --project frontend/ForgeX.Tests` → ALL TESTS PASSED (qrc round-trip, modern/classic boot patches, JPEG slot refit, conf parser, debloat/hosts plans, full synthetic integrity patch/dry-run/restore). CI reruns it on every push. |

## What is deliberately NOT present

- No simulated login, no client secret in the frontend, no hardcoded
  tokens, no bypass checks.
- No fake progress bars or invented success messages: Integrity refuses with
  "AMBIGUOUS · NO WRITE" when the installed build has no unique site, and
  Debloat lists exactly which keys it saw before applying.
- Skins (QML skin compiler + player resource mapping), Collection and Player
  Interface (layout/widget injection) and DLL Patcher (verified detour
  targets) stay honest placeholders: porting them needs a working Qt 6.5
  toolchain or verified per-build patch sites, which this machine and
  player version do not provide. Painting them as done would be simulated
  results.
- No WebView2/Electron/Chromium layer; the old C++ engine remains the
  single source of truth for install detection, RCC and palette operations.
