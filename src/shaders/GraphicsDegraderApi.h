#pragma once

#include "GlPipeline.h"
#include <cstddef>
#include <cstdint>

#if defined(_WIN32) && defined(BSI_GRAPHICS_DEGRADER_BUILD)
#  define BSI_GD_EXPORT __declspec(dllexport)
#else
#  define BSI_GD_EXPORT
#endif

// Stable C ABI between BSIShaders' single GL hook owner and the separate
// GraphicsDegrader.dll state/profile implementation. The companion DLL never
// installs hooks or proxies Windows APIs; callers bracket the original draw.
extern "C" {
struct BsiGraphicsDegraderApi {
    using CreateFn = void *(*)(BsiShaders::ResolveGl, void *, int, char *, std::size_t);
    using BeginFn = unsigned (*)(void *, int);
    using EndFn = void (*)(void *);
    using DestroyFn = void (*)(void *);
    CreateFn create;
    BeginFn begin;
    EndFn end;
    DestroyFn destroy;
};

extern BSI_GD_EXPORT const char GraphicsDegraderDescriptor[];
BSI_GD_EXPORT void *GraphicsDegraderCreate(BsiShaders::ResolveGl resolve, void *user,
                                           int externalProtectionPossible,
                                           char *error, std::size_t errorCapacity);
BSI_GD_EXPORT unsigned GraphicsDegraderBegin(void *context, int strength);
BSI_GD_EXPORT void GraphicsDegraderEnd(void *context);
BSI_GD_EXPORT void GraphicsDegraderDestroy(void *context);
}
