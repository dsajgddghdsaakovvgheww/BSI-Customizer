#include "GraphicsDegraderApi.h"
#include "GlTextureOverride.h"

#include <algorithm>
#include <cstring>
#include <new>
#include <string>

namespace {
struct Context {
    BsiShaders::GlTextureOverride gl;
    bool ready = false;
};
void copyError(char *out, std::size_t capacity, const std::string &message) noexcept
{
    if (!out || !capacity) return;
    const auto count = std::min(capacity - 1, message.size());
    std::memcpy(out, message.data(), count);
    out[count] = '\0';
}
}

extern "C" {
#if defined(_WIN32)
__declspec(dllexport)
#endif
const char GraphicsDegraderDescriptor[] = "BSI_GRAPHICS_DEGRADER_V1;ARCH=x64;ABI=msvc;BUILD=release;END;";

void *GraphicsDegraderCreate(BsiShaders::ResolveGl resolve, void *user,
                             int externalProtectionPossible, char *error,
                             std::size_t errorCapacity)
{
    try {
        auto context = new Context;
        std::string detail;
        context->ready = context->gl.initialize(resolve, user, &detail, externalProtectionPossible != 0);
        if (!context->ready) {
            copyError(error, errorCapacity, detail.empty() ? "Graphics degrader GL profile initialization failed." : detail);
            delete context;
            return nullptr;
        }
        copyError(error, errorCapacity, {});
        return context;
    } catch (...) {
        copyError(error, errorCapacity, "Graphics degrader initialization failed safely.");
        return nullptr;
    }
}

unsigned GraphicsDegraderBegin(void *opaque, int strength)
{
    auto *context = static_cast<Context *>(opaque);
    if (!context || !context->ready) return 0;
    try { return context->gl.beginPotatoLod(strength); }
    catch (...) { context->gl.end(); return 0; }
}

void GraphicsDegraderEnd(void *opaque)
{
    auto *context = static_cast<Context *>(opaque);
    if (context) context->gl.end();
}

void GraphicsDegraderDestroy(void *opaque)
{
    delete static_cast<Context *>(opaque);
}
}
