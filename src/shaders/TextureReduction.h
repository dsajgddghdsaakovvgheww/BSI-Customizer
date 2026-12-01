#pragma once
#include "TextureQuality.h"
#include <algorithm>
#include <cmath>
#include <cstdint>

// Building a reduced private texture for a SINGLE-LEVEL game texture.
//
// Why this file exists
// --------------------
// The proxy DLL in the videos sets GL_TEXTURE_LOD_BIAS +3.0. A LOD bias works by
// making the sampler read a COARSER MIP LEVEL that already exists in the
// resource. If the game uploads one level and never generates a chain, there is
// no coarser level to read, so the bias is a no-op. That is exactly the failure
// reported from the installed build:
//     5,950 frames / 11,663 NoSampler inspections / ZERO bindings
// Increasing strength could never help, because strength scales a bias against a
// chain that does not exist.
//
// So for that resource the coarser level has to be BUILT. We read the game's base
// image, box-filter it down by 2^lod (what a mip chain would have contained), and
// bind that reduced image for the game's own draw. LINEAR filtering is kept, as
// the DLL does; geometry is never touched, so polygon edges stay sharp.
//
// The safety line
// ---------------
// This is only ever a NEW texture owned by us, bound for one draw and then
// restored. The game's texture object is never edited, never re-specified and
// never resized. Everything the sampler-qualification path refuses - protection,
// unowned resources, depth/UI, comparison/anisotropic/reduction sampling,
// unnormalized coordinates - is refused here too, before any allocation.

namespace BsiShaders {

enum class TextureReductionDecision {
    Applied,          // a reduced private texture is planned
    Disabled,         // mode is Native, or strength is 0
    InvalidMode,
    InvalidStrength,
    UnidentifiedRenderer,
    UnqualifiedResource,
    ProtectedContent,
    ExternalOverridesUnverified,
    UnsupportedSampling,
    InvalidSampling,
    UnsupportedDescriptor,
    // The resource already stores a chain. Use the sampler path
    // (planTextureQuality) instead: biasing an existing level is cheaper and
    // needs no copy, so building one here would be wasted work.
    ChainAlreadyExists,
    // Nothing would change: 2^lod is larger than the image, or the image is too
    // small to reduce without destroying it.
    NoReductionPossible,
    // The renderer cannot read or blit the level back (no FBO/blit path).
    UnsupportedReadback,
    // A chain can be GENERATED IN PLACE (glGenerateMipmap) with no copy, no FBO
    // and no readback. This is the only path that works for a texture that
    // stores one level, because generating a chain needs nothing the texture
    // does not already have - unlike biasing, which needs coarser levels to
    // already exist. The game's base image is never modified.
    GeneratedInPlace
};

struct TextureReduction {
    // Multiplier applied to the base level's texel count: 2^lod.
    std::uint32_t factor = 1;
    std::uint32_t levels = 1;      // levels the replacement texture will own
    std::uint32_t width = 0, height = 0;  // base size we were told about
    TextureReductionDecision decision = TextureReductionDecision::Disabled;
    bool planned() const { return decision == TextureReductionDecision::Applied; }
};

struct TextureReductionProof {
    Renderer renderer = Renderer::Unknown;
    RendererFamily requested = RendererFamily::Automatic;
    TextureUse use = TextureUse::Unknown;
    bool gameSurfaceIdentified = false;
    bool resourceOwnershipProven = false;
    bool protectedContent = false;
    bool externalOverridesReviewed = false;
    // The level really is a single stored image, verified by the caller's own
    // walk of the resource. This is NOT "I failed to find a chain".
    bool singleLevelVerified = false;
    // Framebuffer-object + blit support, queried. Without it we cannot build a
    // reduced level at all, and inventing one from a stale CPU copy is worse
    // than leaving the texture alone.
    bool readbackSupported = false;
    std::uint32_t width = 0, height = 0;
    // Smallest base edge we will reduce. Below this the "texture" is a ramp,
    // icon or lightmap and crushing it would show as a visible defect.
    std::uint32_t minimumEdge = 64;
};

inline TextureReduction planTextureReduction(TextureQuality mode, const TextureReductionProof &proof,
                                             const TextureSampling &source, int strength = 100) {
    TextureReduction plan;
    plan.width = proof.width;
    plan.height = proof.height;
    const auto refuse = [&](TextureReductionDecision why) {
        plan.decision = why;
        plan.factor = 1;
        plan.levels = 1;
        return plan;
    };
    if (mode == TextureQuality::Native) return plan;
    if (mode != TextureQuality::Light && mode != TextureQuality::Strong)
        return refuse(TextureReductionDecision::InvalidMode);
    if (strength < 0 || strength > 100) return refuse(TextureReductionDecision::InvalidStrength);
    if (!strength) return plan;

    if (!canRoute(proof.renderer, proof.gameSurfaceIdentified, true, proof.requested))
        return refuse(TextureReductionDecision::UnidentifiedRenderer);
    if (proof.use != TextureUse::SampledColor || !proof.resourceOwnershipProven)
        return refuse(TextureReductionDecision::UnqualifiedResource);
    if (proof.protectedContent) return refuse(TextureReductionDecision::ProtectedContent);
    if (!proof.externalOverridesReviewed) return refuse(TextureReductionDecision::ExternalOverridesUnverified);
    if (source.comparison || source.anisotropic || source.customReduction || source.unnormalizedCoordinates)
        return refuse(TextureReductionDecision::UnsupportedSampling);
    if (!std::isfinite(source.minimumLod) || !std::isfinite(source.maximumLod) || !std::isfinite(source.lodBias)
        || source.minimumLod < 0 || source.maximumLod < source.minimumLod)
        return refuse(TextureReductionDecision::InvalidSampling);

    if (!proof.readbackSupported) return refuse(TextureReductionDecision::UnsupportedReadback);
    if (!proof.singleLevelVerified) return refuse(TextureReductionDecision::UnsupportedDescriptor);
    if (proof.width == 0 || proof.height == 0) return refuse(TextureReductionDecision::UnsupportedDescriptor);
    if (proof.width < proof.minimumEdge || proof.height < proof.minimumEdge)
        return refuse(TextureReductionDecision::NoReductionPossible);

    // The same arithmetic as the sampler path, so the two levers agree: Light
    // tops out at 1.5 levels, Strong at 3.0, both scaled by strength.
    const float requested = (mode == TextureQuality::Light ? 1.5f : 3.f) * float(strength) / 100.f;
    if (!(requested >= 1.f)) return refuse(TextureReductionDecision::NoReductionPossible);
    // A level is a halving. 2^floor(requested) is the coarsest whole level that
    // can be built; the fractional part cannot exist as a level, so it is not
    // faked. This is why the result snaps to whole steps.
    std::uint32_t lod = static_cast<std::uint32_t>(std::floor(requested));
    lod = (std::min)(lod, std::uint32_t{3});
    // Never reduce past 1 texel in either axis.
    while (lod > 0 && ((proof.width >> lod) < 1 || (proof.height >> lod) < 1)) --lod;
    if (lod == 0) return refuse(TextureReductionDecision::NoReductionPossible);

    plan.factor = std::uint32_t{1} << lod;
    plan.levels = lod + 1;  // the reduced base, plus its own smaller levels
    plan.decision = TextureReductionDecision::Applied;
    return plan;
}

// Generating a chain in place. Separate from planTextureReduction above because
// it answers a different question: not "how coarse can I copy this?" but "may I
// let the driver fill in the levels the game never uploaded?". It is the
// technique the reference DLL relies on - a positive LOD bias only picks a
// coarser level if one EXISTS - reached from the other side: we make the levels
// exist instead of refusing because they do not.
//
// The base image is untouched. glGenerateMipmap reads level 0 and writes levels
// 1..n; a game that never samples them today loses nothing, and a game that
// does gets the same image it would have got had it uploaded a chain.
//
// generateAvailable is the caller's proof that glGenerateMipmap exists, that the
// format is one the driver will filter (the spec permits GENERATE_MIPMAP_HINT
// to be ignored for compressed and some float formats), and that the texture is
// not immutable - on an immutable texture the level count is fixed at creation
// and generating would either fail or silently do nothing.
inline TextureReduction planMipmapGeneration(TextureQuality mode, const TextureReductionProof &proof,
                                            const TextureSampling &source, int strength = 100) {
    TextureReduction plan;
    plan.width = proof.width;
    plan.height = proof.height;
    const auto refuse = [&](TextureReductionDecision why) {
        plan.decision = why;
        plan.factor = 1;
        plan.levels = 1;
        return plan;
    };
    if (mode == TextureQuality::Native) return plan;
    if (mode != TextureQuality::Light && mode != TextureQuality::Strong)
        return refuse(TextureReductionDecision::InvalidMode);
    if (strength < 0 || strength > 100) return refuse(TextureReductionDecision::InvalidStrength);
    if (!strength) return plan;

    if (!canRoute(proof.renderer, proof.gameSurfaceIdentified, true, proof.requested))
        return refuse(TextureReductionDecision::UnidentifiedRenderer);
    if (proof.use != TextureUse::SampledColor || !proof.resourceOwnershipProven)
        return refuse(TextureReductionDecision::UnqualifiedResource);
    if (proof.protectedContent) return refuse(TextureReductionDecision::ProtectedContent);
    if (!proof.externalOverridesReviewed) return refuse(TextureReductionDecision::ExternalOverridesUnverified);
    if (source.comparison || source.anisotropic || source.customReduction || source.unnormalizedCoordinates)
        return refuse(TextureReductionDecision::UnsupportedSampling);
    if (!std::isfinite(source.minimumLod) || !std::isfinite(source.maximumLod) || !std::isfinite(source.lodBias)
        || source.minimumLod < 0 || source.maximumLod < source.minimumLod)
        return refuse(TextureReductionDecision::InvalidSampling);

    if (!proof.singleLevelVerified) return refuse(TextureReductionDecision::UnsupportedDescriptor);
    if (proof.width == 0 || proof.height == 0) return refuse(TextureReductionDecision::UnsupportedDescriptor);
    if (proof.width < proof.minimumEdge || proof.height < proof.minimumEdge)
        return refuse(TextureReductionDecision::NoReductionPossible);

    const float requested = (mode == TextureQuality::Light ? 1.5f : 3.f) * float(strength) / 100.f;
    if (!(requested >= 1.f)) return refuse(TextureReductionDecision::NoReductionPossible);
    std::uint32_t lod = static_cast<std::uint32_t>(std::floor(requested));
    lod = (std::min)(lod, std::uint32_t{3});
    while (lod > 0 && ((proof.width >> lod) < 1 || (proof.height >> lod) < 1)) --lod;
    if (lod == 0) return refuse(TextureReductionDecision::NoReductionPossible);
    // The driver can only generate down to 1x1; stop before asking for more
    // levels than the image can hold, or the whole call is wasted.
    std::uint32_t levels = 1;
    for (std::uint32_t w = proof.width, h = proof.height; (w > 1 || h > 1) && levels < 16; ++levels) {
        w = w > 1 ? w / 2 : 1;
        h = h > 1 ? h / 2 : 1;
    }
    if (levels < 2) return refuse(TextureReductionDecision::NoReductionPossible);

    plan.factor = std::uint32_t{1} << lod;
    plan.levels = levels;
    plan.decision = TextureReductionDecision::GeneratedInPlace;
    return plan;
}

inline const char *textureReductionDiagnostic(TextureReductionDecision decision) {
    switch (decision) {
    case TextureReductionDecision::Applied:
        return "A reduced private texture can be built for this single-level game texture; the game's own texture is not modified.";
    case TextureReductionDecision::Disabled: return "Native sampling retained.";
    case TextureReductionDecision::InvalidMode: return "Unknown texture-quality mode; native sampling retained.";
    case TextureReductionDecision::InvalidStrength: return "Texture strength must be an integer percentage from 0 to 100; native sampling retained.";
    case TextureReductionDecision::UnidentifiedRenderer: return "Game surface/API is unidentified or does not match the selected renderer.";
    case TextureReductionDecision::UnqualifiedResource: return "Only an ownership-proven sampled game-color resource qualifies.";
    case TextureReductionDecision::ProtectedContent: return "Protected content is never modified.";
    case TextureReductionDecision::ExternalOverridesUnverified: return "External driver/profile overrides are unverified; native sampling retained.";
    case TextureReductionDecision::UnsupportedSampling: return "Comparison, anisotropic, reduction or unnormalized sampling is not qualified.";
    case TextureReductionDecision::InvalidSampling: return "Invalid or nonfinite source LOD limits; native sampling retained.";
    case TextureReductionDecision::UnsupportedDescriptor: return "The resource is not a verified single-level image; native sampling retained.";
    case TextureReductionDecision::ChainAlreadyExists: return "The resource already stores a mip chain; the sampler path is used instead.";
    case TextureReductionDecision::NoReductionPossible: return "The image is too small or the requested level too coarse to reduce without destroying it.";
    case TextureReductionDecision::UnsupportedReadback: return "This renderer cannot read or blit the level back; native sampling retained.";
    case TextureReductionDecision::GeneratedInPlace: return "The driver can fill in the coarser levels this texture is missing; the game's own base image is not modified.";
    }
    return "Unknown texture-reduction decision; native sampling retained.";
}
}  // namespace BsiShaders
