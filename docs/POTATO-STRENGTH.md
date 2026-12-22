# Graphics degrader strength

The shader Settings page exposes one degrader switch and one 0–100 strength slider. The slider maps directly to the LOD value used by the potato.zip source:

```text
lod = 3.0 × strength / 100
```

So 100% is the reference DLL's exact `3.0` value, 50% is `1.5`, and 0% is a native no-op. Off also bypasses all Potato GL changes. The settings are saved with the existing Save/Discard flow; the source's other visual controls remain independent.

The port uses the source's `GL_TEXTURE_LOD_BIAS` and `GL_TEXTURE_MIN_LOD` operations for up to eight 2D, 3D, and cube-map texture units and bound sampler objects. It also applies the source's five compatibility-profile disables and five `GL_FASTEST` hints. To make the new Off control real, BSI snapshots those values, applies the profile for the native draw, then restores the original texture, sampler, enable, and hint state immediately after the draw.

Only an owned, qualified **desktop OpenGL** game draw receives this profile. GLES, DirectX, Vulkan, unowned/unsupported contexts, and Off/0% remain untouched. The source's WGL hook logic is started from an ordinary `BSIShaders.dll` injection worker, not a `version.dll` proxy. The settings bridge sends its values to the injected module through a local per-process pipe and reports whether that control link is connected.

See [POTATO-DIRECT-INJECTION.md](POTATO-DIRECT-INJECTION.md) for injection/build details. The old upload-resampling and proxy workflows are superseded and are not part of the active degrader.
