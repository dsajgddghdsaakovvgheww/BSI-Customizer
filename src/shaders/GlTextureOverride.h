#pragma once
#include "GlPipeline.h"
#include "TextureQuality.h"
#include "GlTextureProvenance.h"
#include "GlTransferAudit.h"
#include <memory>
#include <vector>

namespace BsiShaders {
// Draw-scoped PRIVATE sampler substitution, not a final-image blur. The caller
// must first prove the CURRENT drawable belongs to the selected owned game
// presentation, OR prove the current color-FBO/known-native-pbuffer output is a
// recent presentation dependency (possibly via an observed copy/resolve) in
// the same/explicitly shared object namespace. A named FBO attachment needs no
// native DEFAULT-image identity, even on a no-HWND DC/surfaceless context;
// unknown DEFAULT outputs and foreign window routes remain excluded.
// Alternatively, prove its exact native pbuffer lifetime/color buffer is
// linked by a successful native image binding/copy.
// That native output does not merge GL object namespaces.
// Sharing, a loaded provider or equal numeric texture names alone never prove
// ownership. Foreign window routes remain excluded. No source object is edited.
// GL 3.3 / GLES 3.1, opaque triangle draws, ordinary sampler2D uniforms and
// complete normalized-color mip chains. The legacy policy additionally needs
// qualified depth; explicit owned-mip compatibility does NOT require depth.
// Compatibility can affect opaque mipmapped in-game HUD; it is not semantic
// scene classification. Blended draws, separate Qt surfaces, protected/foreign
// routes and unsupported depth/integer/HDR formats stay native. Normalized RGB
// data maps cannot be distinguished from albedo by format alone.
// Desktop GL uses a queried, bounded private LOD bias plus floor; GLES retains
// its floor-only policy and never queries/writes desktop bias.
struct GlTextureBinding {
    unsigned unit=0,texture=0;
    bool operator==(const GlTextureBinding &other)const{return unit==other.unit&&texture==other.texture;}
};
class GlTextureOverride {
public:
    GlTextureOverride();
    ~GlTextureOverride();
    GlTextureOverride(const GlTextureOverride &) = delete;
    GlTextureOverride &operator=(const GlTextureOverride &) = delete;
    bool initialize(ResolveGl resolve,void *user,std::string *error,bool externalProtectionPossible=false);
    // Lightweight ENIGMA-style upload path. It needs only the current GL
    // context's format/unpack queries, not the private-sampler API/version gate.
    bool initializeUpload(ResolveGl resolve,void *user,std::string *error,bool externalProtectionPossible=false);
    // Read-only dependency capture, including single-level compositor inputs.
    // No sampler replacement, texture binding, pixel readback or GL error read.
    // Restores ACTIVE_TEXTURE on every path; caller still proves the route.
    bool usage(GlTextureUsage *out);
    // Invalidation ONLY, not usage()/producer evidence. Enumerates EVERY enabled
    // draw-buffer slot, conservatively ignoring color masks/depth/blend/program/
    // primitive eligibility. No reads/ownership, allocation, binding or error
    // queue change. Incomplete/unknown/protection-possible outputs, bound shader
    // images, bindless-image capability or unavailable queries fail closed;
    // never substitute the partial buffer-zero usage() capture on failure.
    // The caller must still qualify the current native route and resource epoch.
    bool drawWrites(GlDrawWrites *out);
    // Read-only color-copy/resolve observation. No shader/depth/blend/color-mask
    // requirements (those do not control blits/copies), no bindings/objects
    // changed, and no GetError. Default framebuffer entries contain a zero-name
    // Pbuffer placeholder which MUST be natively qualified before observation.
    // No proof is published until AFTER the unmodified original returns.
    // Optional failure classification reuses the existing checks; no extra GL
    // query, resource adoption, state change or success inference is added.
    bool transfer(const GlColorTransfer &call,GlTextureUsage *out,GlTransferDescriptor *failure=nullptr);
    // Native render-to-texture defines the CURRENT ordinary 2D binding. Capture
    // its name/unit before the native call (the image can still be undefined),
    // then require the SAME binding and a defined unprotected normalized color
    // image after native SUCCESS. No binding, parameter, pixel or error change.
    bool textureBinding(GlTextureBinding *out,bool requireColorImage=false);
    // Prepare an ENIGMA-style CPU resampled upload only for ordinary 2D client
    // memory with an opaque source image and default row/skip state. The returned
    // vector is temporary input to the original upload call; unsupported layouts,
    // PBOs, protected images and translucent data are passed through unchanged.
    bool resampleUpload(unsigned target,int level,int width,int height,unsigned format,unsigned type,
                        const void *pixels,int strength,std::vector<unsigned char> *output);
    // Returns the number of bindings temporarily replaced for this draw.
    // Call end() AFTER the original draw; begin() already restores ACTIVE_TEXTURE
    // and rolls back every binding before propagating an inspection exception.
    unsigned begin(TextureQuality mode,bool externalOverridesReviewed,unsigned primitive,std::string *detail,
                   TextureDrawReason *reason=nullptr,TextureDepthFailure *depthFailure=nullptr,
                   TextureDrawPolicy policy=TextureDrawPolicy::DepthQualifiedScene,int strength=100);
    void end()noexcept;
    // Only with the owning context CURRENT. Destruction otherwise abandons
    // names to that context's driver teardown, never deletes in another context.
    void release();
private:
    struct Impl;
    std::unique_ptr<Impl> impl;
};
} // namespace BsiShaders
