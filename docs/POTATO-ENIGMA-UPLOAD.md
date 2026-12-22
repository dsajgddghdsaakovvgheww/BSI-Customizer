# Historical texture-upload degrader (superseded)

This document described an ENIGMA-style CPU upload-resampling implementation. That implementation is no longer part of the active graphics-degrader path.

The current requested path is based on `potato.zip`: ordinary injection of the existing `BSIShaders.dll`, draw-time OpenGL texture/sampler LOD bias and minimum-LOD changes, the source's compatibility-profile disables and FASTEST hints, and the Settings on/off plus strength controls. BSI restores previous GL state after each draw so Off works immediately. See [POTATO-DIRECT-INJECTION.md](POTATO-DIRECT-INJECTION.md).
