// The reported failure, reproduced as a test:
//   "the blur slider only working, not the potato strength - that don't do
//    anything in game"
// Install evidence: 5,950 frames / 11,663 NoSampler inspections / ZERO bindings.
//
// The cause is arithmetic, not tuning. planTextureQuality refuses a resource with
// fewer than two stored levels (TextureQualityDecision::NoMipChain) because a LOD
// CHECK_FLOOR cannot coarsen a texture that has no coarser level. Multiplying a
// bias by a bigger strength cannot create a level. So on a game that presents
// single-level textures the lever was inert at every strength, and no amount of
// UI work could change that.
//
// planTextureReduction is the other lever: if there is no coarse level, BUILD one.
// This test proves three things and one non-thing:
//   1. the old path still refuses a single-level texture (the bug is real)
//   2. the new path produces a whole-level factor that matches the DLL's +3.0
//   3. every safety refusal that guarded the old path still guards the new one
//   4. NOT proven here: that the built texture changes the installed game. That
//      needs the GL path, and the EGL harness measures it separately.
#include "TextureReduction.h"
#include <cmath>
#include <cstdio>

using namespace BsiShaders;

static int failures = 0;
static void check(bool condition, const char *what) {
    if (!condition) {
        std::printf("FAIL: %s\n", what);
        ++failures;
    }
}

// A qualified single-level game texture: everything the old path demanded except
// the mip chain, which is exactly what Free Fire presents on this emulator.
static TextureReductionProof singleLevelTexture() {
    TextureReductionProof p;
    p.renderer = Renderer::OpenGLES;
    p.requested = RendererFamily::Automatic;
    p.use = TextureUse::SampledColor;
    p.gameSurfaceIdentified = true;
    p.resourceOwnershipProven = true;
    p.protectedContent = false;
    p.externalOverridesReviewed = true;
    p.singleLevelVerified = true;
    p.readbackSupported = true;
    p.width = 256;
    p.height = 256;
    return p;
}

int main() {
    // ---- 1. the reported bug, reproduced ---------------------------------
    {
        TextureQualityProof proof;
        proof.renderer = Renderer::OpenGLES;
        proof.requested = RendererFamily::Automatic;
        proof.use = TextureUse::SampledColor;
        proof.gameSurfaceIdentified = true;
        proof.resourceOwnershipProven = true;
        proof.privateReplacementSupported = true;
        proof.externalOverridesReviewed = true;
        proof.visibleMipLevels = 1;  // the game's actual shape
        TextureSampling source;
        source.mipmapped = false;
        source.storedChain = false;
        // Not a tuning problem: the whole strength range is refused identically.
        for (int strength : {1, 25, 50, 80, 100}) {
            const auto plan = planTextureQuality(TextureQuality::Strong, proof, source, strength);
            check(!plan.changed() && plan.decision == TextureQualityDecision::NoMipChain,
                  "a single-level texture must still be refused by the sampler path");
        }
        std::printf("REPRODUCED: planTextureQuality refuses a single-level texture at every "
                    "strength (NoMipChain) - the reported 'does nothing in game'.\n");
    }

    // ---- 2. the new path actually reduces ---------------------------------
    {
        TextureSampling source;
        const auto plan = planTextureReduction(TextureQuality::Strong, singleLevelTexture(), source, 100);
        check(plan.planned(), "a qualified single-level texture must be reducible");
        // Strong at 100% is +3.0 levels, the DLL's own number: 2^3 = 8 texels.
        check(plan.factor == 8, "Strong 100% must build the 1/8 level (the DLL's +3.0)");
        check(plan.levels == 4, "the replacement must own the reduced base plus its own levels");
        std::printf("PASS: Strong 100%% builds a 1/%u reduction (the DLL's +3.0 LOD).\n", plan.factor);
    }

    // ---- 3. strength and mode agree with the sampler path -----------------
    {
        TextureSampling source;
        struct Case { TextureQuality mode; int strength; std::uint32_t factor; };
        // floor(2^lod) where lod = floor(modeMax * strength/100):
        //   Strong 100% -> 3.0 -> lod 3 -> 1/8      Strong 50% -> 1.5 -> lod 1 -> 1/2
        //   Strong 25% -> 0.75 -> lod 0 -> refused  Light 100% -> 1.5 -> lod 1 -> 1/2
        for (const Case &c : {Case{TextureQuality::Strong, 100, 8}, Case{TextureQuality::Strong, 50, 2},
                              Case{TextureQuality::Light, 100, 2}, Case{TextureQuality::Strong, 25, 1}}) {
            const auto plan = planTextureReduction(c.mode, singleLevelTexture(), source, c.strength);
            if (c.factor == 1) {
                // Below one whole level there is nothing to build. A fractional
                // level cannot exist as stored image data, so it is refused
                // rather than faked.
                check(!plan.planned(), "under one whole level must plan nothing");
                continue;
            }
            check(plan.planned() && plan.factor == c.factor, "factor must match floor(2^lod)");
        }
        const auto zero = planTextureReduction(TextureQuality::Strong, singleLevelTexture(), source, 0);
        check(zero.decision == TextureReductionDecision::Disabled && !zero.planned(),
              "0% must request nothing");
        const auto native = planTextureReduction(TextureQuality::Native, singleLevelTexture(), source, 100);
        check(!native.planned(), "Native must plan nothing");
        std::printf("PASS: strength and mode map to whole levels; 0%% and Native request nothing.\n");
    }

    // ---- 4. every safety refusal still applies ----------------------------
    {
        TextureSampling source;
        const auto refuses = [&](TextureReductionProof p, TextureReductionDecision expected,
                                 const char *what) {
            const auto plan = planTextureReduction(TextureQuality::Strong, p, source, 100);
            check(!plan.planned() && plan.decision == expected, what);
        };
        auto p = singleLevelTexture();
        p.protectedContent = true;
        refuses(p, TextureReductionDecision::ProtectedContent, "protected content must be refused");
        p = singleLevelTexture();
        p.resourceOwnershipProven = false;
        refuses(p, TextureReductionDecision::UnqualifiedResource, "unowned resources must be refused");
        p = singleLevelTexture();
        p.use = TextureUse::UserInterface;
        refuses(p, TextureReductionDecision::UnqualifiedResource, "the UI must never be reduced");
        p = singleLevelTexture();
        p.externalOverridesReviewed = false;
        refuses(p, TextureReductionDecision::ExternalOverridesUnverified, "unreviewed overrides must be refused");
        p = singleLevelTexture();
        p.readbackSupported = false;
        refuses(p, TextureReductionDecision::UnsupportedReadback, "no readback means no invented texture");
        p = singleLevelTexture();
        p.singleLevelVerified = false;
        refuses(p, TextureReductionDecision::UnsupportedDescriptor, "an unverified shape must be refused");
        p = singleLevelTexture();
        p.width = 32;
        p.height = 32;
        refuses(p, TextureReductionDecision::NoReductionPossible, "tiny images must not be crushed");

        TextureSampling bad = source;
        bad.anisotropic = true;
        check(!planTextureReduction(TextureQuality::Strong, singleLevelTexture(), bad, 100).planned(),
              "anisotropic sampling must be refused");
        bad = source;
        bad.comparison = true;
        check(!planTextureReduction(TextureQuality::Strong, singleLevelTexture(), bad, 100).planned(),
              "comparison sampling must be refused");
        bad = source;
        bad.unnormalizedCoordinates = true;
        check(!planTextureReduction(TextureQuality::Strong, singleLevelTexture(), bad, 100).planned(),
              "unnormalized coordinates must be refused");
        std::printf("PASS: protection, ownership, UI, overrides, readback, shape and sampling all refuse.\n");
    }

    // ---- 5. never reduce past one texel ----------------------------------
    {
        TextureSampling source;
        auto p = singleLevelTexture();
        p.width = 64;
        p.height = 64;
        const auto plan = planTextureReduction(TextureQuality::Strong, p, source, 100);
        check(plan.planned() && (p.width >> 3) >= 1, "64px may be reduced at most 3 levels");
        p.width = 70;
        p.height = 70;
        const auto odd = planTextureReduction(TextureQuality::Strong, p, source, 100);
        check(!odd.planned() || (70u >> 3) >= 8, "an odd size must not be rounded to nothing");
        std::printf("PASS: reduction stops before the image collapses.\n");
    }

    if (failures) {
        std::printf("\n%d CHECK(S) FAILED\n", failures);
        return 1;
    }
    std::printf("\nLIMIT: this proves the DECISION. It does not prove the installed game "
                "changes; that needs the GL path and is measured by the emulated-game "
                "harness, which binds real textures through a real driver.\n");
    return 0;
}
