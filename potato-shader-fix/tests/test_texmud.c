#include "enigma_common.h"
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

/* ---- stub GL entry points the resampler queries ------------------------- */
void glGetIntegerv(GLenum pname, GLint *out)
{
    if (!out) return;
    if (pname == GL_UNPACK_ALIGNMENT) *out = 4;     /* GL default */
    else *out = 0;                                  /* no PBO, no custom packing */
}
void glPixelStorei(GLenum pname, GLint value) { (void)pname; (void)value; }

/* ---- externs normally owned by enigma_main.c / enigma_config.c ---------- */
volatile LONG g_texmud_active = 0;
enigma_hook_slot_t g_hooks[ENIGMA_HOOK_COUNT];
enigma_render_stats_t g_stats;
enigma_gl_procs_t g_gl;
GLuint g_tex_scene, g_tex_prev, g_tex_flow_a, g_tex_flow_b,
       g_tex_bloom_a, g_tex_bloom_b, g_tex_watermark;

static enigma_settings_t g_test_settings;
void enigma_snapshot_settings(enigma_settings_t *out) { *out = g_test_settings; }

#include "enigma_tex.c"

/* ---- helpers ------------------------------------------------------------ */
static uint8_t *make_scene(int w, int h, int transparent_percent)
{
    uint8_t *px = (uint8_t *)malloc((size_t)w * h * 4);
    for (int y = 0; y < h; ++y) {
        for (int x = 0; x < w; ++x) {
            uint8_t *p = px + ((size_t)y * w + x) * 4;
            p[0] = (uint8_t)(x * 255 / (w - 1));
            p[1] = (uint8_t)(y * 255 / (h - 1));
            p[2] = (uint8_t)((x ^ y) & 0xFF);
            p[3] = 255;
        }
    }
    /* punch a transparent region so the UI classifier has something to see */
    if (transparent_percent > 0) {
        int rows = h * transparent_percent / 100;
        for (int y = 0; y < rows; ++y)
            for (int x = 0; x < w; ++x)
                px[((size_t)y * w + x) * 4 + 3] = 0;
    }
    return px;
}

static double row_energy(const uint8_t *px, int w, int h)
{
    double sum = 0;
    for (int y = 0; y < h; ++y)
        for (int x = 1; x < w; ++x) {
            const uint8_t *a = px + ((size_t)y * w + x) * 4;
            const uint8_t *b = px + ((size_t)y * w + x - 1) * 4;
            for (int c = 0; c < 3; ++c) sum += abs((int)a[c] - (int)b[c]);
        }
    return sum / (double)w / (double)h;
}

static int fails = 0;
static void check(int ok, const char *what)
{
    printf("  %s  %s\n", ok ? "PASS" : "FAIL", what);
    if (!ok) ++fails;
}

int main(void)
{
    const int W = 256, H = 256;

    /* 1. potato off -> passthrough */
    g_test_settings.potato = 0; g_test_settings.texlevel = 2; g_test_settings.potatolvl = 1;
    InterlockedExchange(&g_texmud_active, 0);
    g_bound_tex_2d = 42;
    uint8_t *src = make_scene(W, H, 0);
    void *alloc = (void *)1;
    const void *out = maybe_apply_texmud(GL_TEXTURE_2D, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE, src, &alloc);
    check(out == src && alloc == NULL, "potato off keeps the original pixels");

    /* 2. potato on, opaque scene texture -> actually resampled */
    g_test_settings.potato = 1;
    InterlockedExchange(&g_texmud_active, 1);
    alloc = NULL;
    out = maybe_apply_texmud(GL_TEXTURE_2D, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE, src, &alloc);
    check(out != src && alloc != NULL, "potato on resamples an opaque scene texture");
    check(out && memcmp(out, src, (size_t)W * H * 4) != 0, "resampled pixels differ from the source");
    if (alloc) {
        double before = row_energy(src, W, H);
        double after  = row_energy((const uint8_t *)out, W, H);
        printf("        edge energy: %.2f -> %.2f\n", before, after);
        check(after < before * 0.75, "output is visibly lower resolution than the source");
        free(alloc);
    }

    /* 3. stronger level -> stronger reduction */
    g_test_settings.texlevel = 4;
    alloc = NULL;
    out = maybe_apply_texmud(GL_TEXTURE_2D, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE, src, &alloc);
    if (alloc) {
        double strong = row_energy((const uint8_t *)out, W, H);
        g_test_settings.texlevel = 1;
        void *alloc2 = NULL;
        const void *out2 = maybe_apply_texmud(GL_TEXTURE_2D, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE, src, &alloc2);
        double weak = alloc2 ? row_energy((const uint8_t *)out2, W, H) : -1;
        printf("        texlevel 1: %.2f   texlevel 4: %.2f\n", weak, strong);
        check(weak > strong, "texlevel 4 is blurrier than texlevel 1");
        free(alloc2);
        free(alloc);
    } else {
        check(0, "texlevel 4 produced a resampled buffer");
    }

    /* 4. out-of-range texlevel falls back to potatolvl instead of a UB shift */
    g_test_settings.potatolvl = 3;
    g_test_settings.texlevel = 75;
    check(texmud_divisor(&g_test_settings) == 8, "texlevel 75 falls back to potatolvl (8x)");
    g_test_settings.texlevel = 0;
    check(texmud_divisor(&g_test_settings) == 8, "texlevel 0 falls back to potatolvl (8x)");
    g_test_settings.potatolvl = 1;
    g_test_settings.texlevel = 2;
    check(texmud_divisor(&g_test_settings) == 4, "texlevel 2 means a 4x downscale");

    /* 5. HUD / overlay textures stay sharp */
    uint8_t *ui = make_scene(W, H, 80);
    alloc = NULL;
    out = maybe_apply_texmud(GL_TEXTURE_2D, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE, ui, &alloc);
    check(out == ui && alloc == NULL, "mostly-transparent HUD upload is skipped");

    /* 6. cutout foliage-ish texture (30% transparent) is still degraded */
    uint8_t *cutout = make_scene(W, H, 30);
    alloc = NULL;
    out = maybe_apply_texmud(GL_TEXTURE_2D, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE, cutout, &alloc);
    check(alloc != NULL, "30%-transparent cutout texture still gets potato treatment");
    free(alloc);

    /* 7. render targets are never touched */
    EnterCriticalSection(&g_tex_cs);
    g_fbo_table[0].used = 1; g_fbo_table[0].fbo = 7; g_fbo_table[0].color0_tex = 42;
    LeaveCriticalSection(&g_tex_cs);
    alloc = NULL;
    out = maybe_apply_texmud(GL_TEXTURE_2D, 0, W, H, GL_RGBA, GL_UNSIGNED_BYTE, src, &alloc);
    check(out == src && alloc == NULL, "texture attached to a tracked FBO is skipped");

    /* 8. mip uploads untouched */
    EnterCriticalSection(&g_tex_cs);
    g_fbo_table[0].used = 0;
    LeaveCriticalSection(&g_tex_cs);
    alloc = NULL;
    out = maybe_apply_texmud(GL_TEXTURE_2D, 1, W / 2, H / 2, GL_RGBA, GL_UNSIGNED_BYTE, src, &alloc);
    check(out == src && alloc == NULL, "mip levels are left alone");

    /* 9. unbind clears the tracked texture, so nothing is attributed to it */
    g_hooks[4].original = NULL;
    bind_texture_impl(4, GL_TEXTURE_2D, 0);
    check(g_bound_tex_2d == 0, "bind(0) clears the tracked texture id");

    free(src); free(ui); free(cutout);
    printf("%s\n", fails ? "FAILURES" : "ALL PASS");
    return fails ? 1 : 0;
}
