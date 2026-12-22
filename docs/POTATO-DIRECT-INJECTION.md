# Potato graphics through ordinary DLL injection

The shader payload `BSIShaders.dll` is also an ordinary x64 DLL. Its process-attach entry point starts workers; it does not install hooks or call graphics APIs under the Windows loader lock. One worker accepts only `HD-Player.exe`, finds a visible top-level player window, and starts the existing BSI presentation discovery. Another receives a small validated on/off/strength packet over a local per-process named pipe. No `version.dll` proxy, export forwarding, or startup-import patch is used.

## Using the shader settings UI

The existing Graphics degrader switch and strength slider send their saved values to the injected module's local pipe. Inject `BSIShaders.dll` into `HD-Player.exe`; use the same installed build/Qt baseline as the player's shader settings plugin. Using the same file path is recommended so Windows shares the module image rather than installing two copies of the presentation hooks. The module starts Off; saved UI values are retried until the pipe connects. The settings page shows when the injection control link is offline.

The slider maps linearly to the potato.zip LOD constant: `lod = 3.0 * strength / 100`. Thus 100% is the source's exact 3.0 LOD value; 50% is 1.5; 0% or Off leaves the game unchanged. The port retains the source's per-draw behavior across up to eight bound units and its texture targets (2D, 3D, cube map), including both texture-object and sampler-object `GL_TEXTURE_LOD_BIAS` / `GL_TEXTURE_MIN_LOD` calls. In compatibility-profile desktop GL it also applies the five source `glDisable` calls and five `GL_FASTEST` hints.

The reconstructed source permanently overwrites texture/sampler parameters and compatibility state. This integration snapshots those values and restores them after the native draw, so Off and slider changes take effect without leaving the player's objects or context poisoned. It keeps BSI's existing owned-presentation/protection checks; unsupported or unowned contexts remain native. This exact source path is desktop OpenGL/WGL; GLES, DirectX and Vulkan are not given the potato.zip LOD effect. No supplied DLL is needed or executed.

## Build and verify

Build the shader bundle with `scripts/Build-ShaderBundle.ps1` as documented in `docs/PORTABLE.md`. Use the matching Qt baseline that the player already loads. Inject the packaged `BSIShaders.dll` from that exact baseline into `HD-Player.exe`; use the existing BSI shader settings page to toggle the degrader and change its quantity. This repository can validate code and packaging, but confirming the visual result still requires the user's normal injector and a real player/driver. Do not inject a debug DLL into a running player.
