# Separate GraphicsDegrader.dll runtime module

`GraphicsDegrader.dll` is a standalone, non-proxy companion built from `src/shaders/GraphicsDegrader.cpp`. It owns the Potato profile's GL state implementation and exposes only the pinned `BSI_GRAPHICS_DEGRADER_V1` C ABI. It forwards no Windows API exports and does not install a second set of graphics hooks.

The normal Qt `BSIShaders.dll` plugin is loaded by the player's native QML Settings import. That module remains the one presentation/hook coordinator and loads the adjacent `GraphicsDegrader.dll` by an explicit full path from its own module directory. The reviewed shader package contains both binaries; its hash, PE/export contract, dependency closure and five-file installation tree cover both. The regular shader effects and the degrader remain separately configured. The shared draw coordinator brackets calls into the separate degrader module and restores its GL state immediately after the original draw.

No `version.dll` proxy, system-DLL replacement, arbitrary PATH search, second hook engine, or external injector is part of this design. The native GL and routing tests exercise the profile and the companion's C ABI with public-API doubles; they are not installed-player or physical-GPU certification. A real player/driver test is still required to claim visible in-game results.
