# Potato upload resampling

The graphics degrader uses an ENIGMA-style texture-upload path, not a
full-screen shader effect or the archive's `version.dll` proxy. On eligible
uploads, BSI box-averages the source to a level-4 reduced image and bilinearly
restores it to the original dimensions. The saved `potatoStrength` slider is the
degradation amount: 0% passes the original upload through, 50% blends halfway,
and 100% uses the full resampled result. This remains true with the toggle on;
zero is a valid native pass-through setting.

The hook is deliberately narrow. It considers only ordinary `glTexImage2D`
full-image uploads on the selected, owned OpenGL/GLES game drawable, for
normalized RGB/RGBA unsigned-byte data with dimensions from 64 to 2048 pixels.
The input must be client memory (not a pixel-unpack buffer), unpack row/skip
state must be default, and RGBA alpha must be fully opaque. Protected content is
excluded. Subimage/copy uploads, translucent images, unsupported formats and
layouts, and DirectX/Vulkan paths are forwarded unchanged. The original native
upload is called once; source memory and texture/sampler state are not retained
or edited. The existing visual frame shader remains separate.

## Validation scope

No dedicated test asserts that the graphics degrader changes rendered game pixels;
that behavior is intentionally not being certified in this change. The existing
native Windows and OpenGL/GLES integration checks are separate project checks,
not a claim of successful in-player behavior.
