# Potato upload resampling

The Potato texture switch uses the texture-upload path from `ENIGMA.zip`, not a
full-screen shader effect. On eligible uploads, BSI box-averages the source to a
level-4 reduced image and bilinearly restores it to the original dimensions.
The saved `potatoStrength` percentage is used as opacity: zero passes the
original upload through, and 100 uses the full resampled result.

The hook is deliberately narrow. It considers only ordinary `glTexImage2D`
full-image uploads on the selected, owned OpenGL/GLES game drawable, for
normalized RGB/RGBA unsigned-byte data with dimensions from 64 to 2048 pixels.
The input must be client memory (not a pixel-unpack buffer), unpack row/skip
state must be default, and RGBA alpha must be fully opaque. Protected content is
excluded. Subimage/copy uploads, translucent images, unsupported formats and
layouts, and DirectX/Vulkan paths are forwarded unchanged. The original native
upload is called once; source memory and texture/sampler state are not retained
or edited. The existing visual frame shader remains separate.

## Verification

`tests/shaders/texture_upload_resampler_test.cpp` checks the full effect, a
50-percent blend, opaque alpha preservation, row padding, and invalid inputs.
This CPU test does not prove that a live game texture upload is intercepted or
that a game image changes. The Windows OpenGL/GLES hook and actual in-player
behavior still require the Windows CI build and an installed-player test.
