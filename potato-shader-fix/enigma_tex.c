#include "enigma_common.h"

#include <stdlib.h>
#include <string.h>

/* ============================================================================
 * Texture & FBO Tracking Tables
 * ============================================================================ */
CRITICAL_SECTION g_tex_cs;
volatile LONG    g_tex_hook_reentry = 0;

static enigma_tex_entry_t g_tex_entries[ENIGMA_MAX_TEX_ENTRIES];
static int                g_tex_buckets[ENIGMA_TEX_HASH_BUCKETS];
static uint32_t           g_tex_tick = 1;

static enigma_fbo_entry_t g_fbo_table[ENIGMA_MAX_FBO_TRACK];
static GLuint             g_bound_draw_fbo = 0;
static GLuint             g_bound_read_fbo = 0;
static GLuint             g_bound_tex_2d   = 0;

static GLuint g_del_queue[ENIGMA_QUEUE_CAP];
static int    g_del_head = 0, g_del_tail = 0;

static GLuint g_mud_queue[ENIGMA_QUEUE_CAP];
static int    g_mud_head = 0, g_mud_tail = 0;

static const GLenum g_unpack_pnames[8] = {
    GL_UNPACK_SWAP_BYTES,
    GL_UNPACK_LSB_FIRST,
    GL_UNPACK_ROW_LENGTH,
    GL_UNPACK_SKIP_ROWS,
    GL_UNPACK_SKIP_PIXELS,
    GL_UNPACK_ALIGNMENT,
    GL_UNPACK_SKIP_IMAGES,
    GL_UNPACK_IMAGE_HEIGHT
};

void enigma_tex_init(void)
{
    InitializeCriticalSection(&g_tex_cs);
    enigma_tex_reset_all();
}

void enigma_tex_reset_all(void)
{
    EnterCriticalSection(&g_tex_cs);
    memset(g_tex_entries, 0, sizeof(g_tex_entries));
    for (int i = 0; i < ENIGMA_TEX_HASH_BUCKETS; ++i) {
        g_tex_buckets[i] = -1;
    }
    memset(g_fbo_table, 0, sizeof(g_fbo_table));
    g_bound_draw_fbo = 0;
    g_bound_read_fbo = 0;
    g_bound_tex_2d   = 0;
    g_del_head = g_del_tail = 0;
    g_mud_head = g_mud_tail = 0;
    g_tex_tick = 1;
    LeaveCriticalSection(&g_tex_cs);
}

/* ============================================================================
 * FUN_352cd2d50: Classify GL internal format category
 * ============================================================================ */
int enigma_classify_internal_fmt(GLenum internal_fmt)
{
    switch (internal_fmt) {
    case 3:
    case 4:
    case GL_RGB:
    case GL_RGBA:
    case GL_RGBA8:
    case GL_RGB8:
    case GL_SRGB8:
    case GL_SRGB8_ALPHA8:
        return 1;
    default:
        return 0;
    }
}

/* ============================================================================
 * FUN_352cd18f0: Identify internal FBO/effect textures so hooks ignore them
 * ============================================================================ */
int enigma_is_own_texture(GLuint tex)
{
    if (tex == 0) {
        return 0;
    }
    return (tex == g_tex_scene ||
            tex == g_tex_prev ||
            tex == g_tex_flow_a ||
            tex == g_tex_flow_b ||
            tex == g_tex_bloom_a ||
            tex == g_tex_bloom_b ||
            tex == g_tex_watermark) ? 1 : 0;
}

static int tex_hash_find_locked(GLuint tex_id)
{
    uint32_t bucket = tex_id % ENIGMA_TEX_HASH_BUCKETS;
    int idx = g_tex_buckets[bucket];
    while (idx >= 0) {
        if (g_tex_entries[idx].used && g_tex_entries[idx].tex_id == tex_id) {
            g_tex_entries[idx].touch_tick = ++g_tex_tick;
            return idx;
        }
        idx = g_tex_entries[idx].bucket_next;
    }
    return -1;
}

static int tex_hash_upsert_locked(GLuint tex_id)
{
    int existing = tex_hash_find_locked(tex_id);
    if (existing >= 0) {
        return existing;
    }

    int slot = -1;
    int lru_slot = 0;
    uint32_t lru_tick = 0xFFFFFFFFu;

    for (int i = 0; i < ENIGMA_MAX_TEX_ENTRIES; ++i) {
        if (!g_tex_entries[i].used) {
            slot = i;
            break;
        }
        if (g_tex_entries[i].touch_tick < lru_tick) {
            lru_tick = g_tex_entries[i].touch_tick;
            lru_slot = i;
        }
    }

    if (slot < 0) {
        slot = lru_slot;
        /* Unlink evicted slot from its bucket chain */
        uint32_t old_bucket = g_tex_entries[slot].tex_id % ENIGMA_TEX_HASH_BUCKETS;
        int *pp = &g_tex_buckets[old_bucket];
        while (*pp >= 0) {
            if (*pp == slot) {
                *pp = g_tex_entries[slot].bucket_next;
                break;
            }
            pp = &g_tex_entries[*pp].bucket_next;
        }
    }

    uint32_t bucket = tex_id % ENIGMA_TEX_HASH_BUCKETS;
    memset(&g_tex_entries[slot], 0, sizeof(g_tex_entries[slot]));
    g_tex_entries[slot].tex_id      = tex_id;
    g_tex_entries[slot].used        = 1;
    g_tex_entries[slot].alpha_probe = -1;
    g_tex_entries[slot].touch_tick  = ++g_tex_tick;
    g_tex_entries[slot].bucket_next = g_tex_buckets[bucket];
    g_tex_buckets[bucket]           = slot;
    return slot;
}

static void tex_hash_remove_locked(GLuint tex_id)
{
    uint32_t bucket = tex_id % ENIGMA_TEX_HASH_BUCKETS;
    int *pp = &g_tex_buckets[bucket];
    while (*pp >= 0) {
        int idx = *pp;
        if (g_tex_entries[idx].used && g_tex_entries[idx].tex_id == tex_id) {
            *pp = g_tex_entries[idx].bucket_next;
            g_tex_entries[idx].used = 0;
            g_tex_entries[idx].tex_id = 0;
            return;
        }
        pp = &g_tex_entries[idx].bucket_next;
    }
}

void enigma_enqueue_deleted_tex(GLuint tex)
{
    if (tex == 0) {
        return;
    }
    EnterCriticalSection(&g_tex_cs);
    int next = (g_del_tail + 1) % ENIGMA_QUEUE_CAP;
    if (next != g_del_head) {
        g_del_queue[g_del_tail] = tex;
        g_del_tail = next;
    }
    tex_hash_remove_locked(tex);
    LeaveCriticalSection(&g_tex_cs);
}

void enigma_flush_tex_queues(void)
{
    EnterCriticalSection(&g_tex_cs);
    while (g_del_head != g_del_tail) {
        GLuint tex = g_del_queue[g_del_head];
        g_del_head = (g_del_head + 1) % ENIGMA_QUEUE_CAP;
        tex_hash_remove_locked(tex);
    }
    while (g_mud_head != g_mud_tail) {
        (void)g_mud_queue[g_mud_head];
        g_mud_head = (g_mud_head + 1) % ENIGMA_QUEUE_CAP;
    }
    LeaveCriticalSection(&g_tex_cs);
}

/* ============================================================================
 * FUN_352cd52b0 / 54d0: Track FBO & attached color/depth textures
 * ============================================================================ */
void enigma_track_bound_fbo_tex(GLenum target, GLenum attachment, GLuint tex)
{
    if (enigma_is_own_texture(tex)) {
        return;
    }

    EnterCriticalSection(&g_tex_cs);
    GLuint fbo = (target == GL_READ_FRAMEBUFFER) ? g_bound_read_fbo : g_bound_draw_fbo;
    if (fbo != 0) {
        int slot = -1;
        for (int i = 0; i < ENIGMA_MAX_FBO_TRACK; ++i) {
            if (g_fbo_table[i].used && g_fbo_table[i].fbo == fbo) {
                slot = i;
                break;
            }
            if (!g_fbo_table[i].used && slot < 0) {
                slot = i;
            }
        }
        if (slot >= 0) {
            g_fbo_table[slot].used = 1;
            g_fbo_table[slot].fbo  = fbo;
            if (attachment == GL_COLOR_ATTACHMENT0) {
                g_fbo_table[slot].color0_tex = tex;
            } else if (attachment == GL_DEPTH_ATTACHMENT ||
                       attachment == GL_DEPTH_STENCIL_ATTACHMENT ||
                       attachment == GL_STENCIL_ATTACHMENT) {
                g_fbo_table[slot].depth_tex = tex;
            }
            ++g_stats.fbo_tracked;
        }
    }
    LeaveCriticalSection(&g_tex_cs);
}

/* ============================================================================
 * Potato helpers
 *
 * The old alpha probe read texture level 0 back from the GPU BEFORE the upload
 * had happened. On a newly created texture that level does not exist yet, so
 * glGetTexImage raised GL_INVALID_OPERATION and the caller classified the
 * uninitialised heap as "transparent", which permanently skipped the texture
 * (alpha_probe was cached per texture id). That is why potato never showed up.
 *
 * Classification now happens on the SOURCE pixels that are being uploaded, and
 * the result is never cached: a texture can stop being a HUD overlay later.
 * ============================================================================ */
#define TEXMUD_UI_ALPHA_PERCENT 60   /* mostly-clear uploads stay sharp */
#define TEXMUD_MAX_PIXELS       (2048u * 2048u)
#define TEXMUD_MAX_BYTES        (64u * 1024u * 1024u)

/* 1 = mostly transparent (HUD/overlay), 0 = scene/opaque/cutout. */
static int source_is_ui_overlay(const uint8_t *px, int w, int h, int bpp)
{
    if (!px || bpp != 4 || w <= 0 || h <= 0) {
        return 0;
    }
    size_t total = (size_t)w * (size_t)h;
    if (!total) {
        return 0;
    }
    size_t step = (total > 8192u) ? (total / 8192u) : 1u;
    size_t seen = 0, clear = 0;
    for (size_t i = 0; i < total; i += step) {
        ++seen;
        if (px[i * 4u + 3u] < 250u) {
            ++clear;
        }
    }
    if (!seen) {
        return 0;
    }
    return ((clear * 100u) / seen) > TEXMUD_UI_ALPHA_PERCENT;
}

/* Downscale divisor: texlevel (1..4) wins, potatolvl (1..3) is the fallback. */
static int texmud_divisor(const enigma_settings_t *st)
{
    int level;
    if (st->texlevel >= 1 && st->texlevel <= 4) {
        level = st->texlevel;
    } else if (st->potatolvl >= 1 && st->potatolvl <= 3) {
        level = st->potatolvl;
    } else {
        level = 2;
    }
    return 1 << level;   /* 2, 4, 8, 16 */
}

/* Caller holds g_tex_cs. */
static int tex_is_render_target_locked(GLuint tex)
{
    if (tex == 0) {
        return 0;
    }
    for (int i = 0; i < ENIGMA_MAX_FBO_TRACK; ++i) {
        if (!g_fbo_table[i].used) {
            continue;
        }
        if (g_fbo_table[i].color0_tex == tex || g_fbo_table[i].depth_tex == tex) {
            return 1;
        }
    }
    return 0;
}

/* ============================================================================
 * FUN_352cd5ef0: CPU Texture Mudifier (box downsample + bilinear upsample)
 *
 * When potato=1 & texlevel>=1, degrades diffuse world textures to low-res
 * stylized colors and re-uploads to original texture dimensions cleanly.
 * ============================================================================ */
static uint8_t *texmud_resample_rgba(const uint8_t *src, int w, int h,
                                     int bpp, int factor)
{
    if (!src || w < 64 || h < 64 || w > 2048 || h > 2048) {
        return NULL;
    }
    if (bpp != 3 && bpp != 4) {
        return NULL;
    }
    if (factor < 2 || factor > 16) {
        return NULL;
    }
    if ((size_t)w * (size_t)h > TEXMUD_MAX_PIXELS) {
        return NULL;
    }

    /* Check unpack PBO and non-default unpack parameters */
    GLint pbo = 0;
    glGetIntegerv(GL_PIXEL_UNPACK_BUFFER_BINDING, &pbo);
    if (pbo != 0) {
        return NULL;
    }

    GLint unpack_vals[8] = {0};
    for (int i = 0; i < 8; ++i) {
        glGetIntegerv(g_unpack_pnames[i], &unpack_vals[i]);
    }
    /* Skip if custom row_length / skip_rows / skip_pixels / swap_bytes are set */
    if (unpack_vals[0] != 0 || unpack_vals[2] != 0 ||
        unpack_vals[3] != 0 || unpack_vals[4] != 0) {
        return NULL;
    }

    int dw = w / factor;
    int dh = h / factor;
    if (dw < 4) dw = 4;
    if (dh < 4) dh = 4;
    if (dw >= w || dh >= h) {
        return NULL;
    }

    /* GL only allows 1/2/4/8; anything else is treated as the default 4. */
    int align = unpack_vals[5];
    if (align != 1 && align != 2 && align != 4 && align != 8) {
        align = 4;
    }
    size_t row_stride = (((size_t)w * (size_t)bpp) + (size_t)align - 1u)
                        & ~((size_t)align - 1u);
    if (row_stride * (size_t)h > TEXMUD_MAX_BYTES) {
        return NULL;
    }

    uint8_t *small_buf = (uint8_t *)malloc((size_t)dw * (size_t)dh * (size_t)bpp);
    uint8_t *out_buf   = (uint8_t *)malloc(row_stride * (size_t)h);
    if (!small_buf || !out_buf) {
        free(small_buf);
        free(out_buf);
        return NULL;
    }

    /* Pass 1: Box-average downsample into small_buf */
    for (int dy = 0; dy < dh; ++dy) {
        int y0 = (dy * h) / dh;
        int y1 = ((dy + 1) * h) / dh;
        if (y1 <= y0) y1 = y0 + 1;
        for (int dx = 0; dx < dw; ++dx) {
            int x0 = (dx * w) / dw;
            int x1 = ((dx + 1) * w) / dw;
            if (x1 <= x0) x1 = x0 + 1;

            uint32_t acc[4] = {0, 0, 0, 0};
            uint32_t cnt = 0;
            for (int sy = y0; sy < y1; ++sy) {
                const uint8_t *row = src + (size_t)sy * (size_t)row_stride;
                for (int sx = x0; sx < x1; ++sx) {
                    const uint8_t *px = row + (size_t)sx * (size_t)bpp;
                    for (int c = 0; c < bpp; ++c) {
                        acc[c] += px[c];
                    }
                    ++cnt;
                }
            }
            uint8_t *dst_px = small_buf + ((size_t)dy * (size_t)dw + (size_t)dx) * (size_t)bpp;
            for (int c = 0; c < bpp; ++c) {
                dst_px[c] = (uint8_t)(acc[c] / (cnt ? cnt : 1));
            }
        }
    }

    /* Pass 2: Bilinear upsample back to the original w x h.
       Every pixel and every colour channel is written, so the source buffer is
       never copied (the old memcpy could read past a tightly packed upload). */
    for (int y = 0; y < h; ++y) {
        float gy = ((float)y + 0.5f) * (float)dh / (float)h - 0.5f;
        if (gy < 0.0f) gy = 0.0f;
        int iy0 = (int)gy;
        int iy1 = (iy0 + 1 < dh) ? iy0 + 1 : dh - 1;
        float fy = gy - (float)iy0;

        uint8_t *dst_row = out_buf + (size_t)y * (size_t)row_stride;
        for (int x = 0; x < w; ++x) {
            float gx = ((float)x + 0.5f) * (float)dw / (float)w - 0.5f;
            if (gx < 0.0f) gx = 0.0f;
            int ix0 = (int)gx;
            int ix1 = (ix0 + 1 < dw) ? ix0 + 1 : dw - 1;
            float fx = gx - (float)ix0;

            const uint8_t *p00 = small_buf + ((size_t)iy0 * (size_t)dw + (size_t)ix0) * (size_t)bpp;
            const uint8_t *p10 = small_buf + ((size_t)iy0 * (size_t)dw + (size_t)ix1) * (size_t)bpp;
            const uint8_t *p01 = small_buf + ((size_t)iy1 * (size_t)dw + (size_t)ix0) * (size_t)bpp;
            const uint8_t *p11 = small_buf + ((size_t)iy1 * (size_t)dw + (size_t)ix1) * (size_t)bpp;

            uint8_t *dst_px = dst_row + (size_t)x * (size_t)bpp;
            for (int c = 0; c < bpp; ++c) {
                float top = (float)p00[c] * (1.0f - fx) + (float)p10[c] * fx;
                float bot = (float)p01[c] * (1.0f - fx) + (float)p11[c] * fx;
                float val = top * (1.0f - fy) + bot * fy;
                int ival = (int)(val + 0.5f);
                if (ival < 0) ival = 0;
                if (ival > 255) ival = 255;
                dst_px[c] = (uint8_t)ival;
            }
        }
    }

    free(small_buf);
    return out_buf;
}

static const void *maybe_apply_texmud(GLenum target, GLint level, GLsizei w, GLsizei h,
                                      GLenum format, GLenum type, const void *pixels,
                                      void **out_alloc)
{
    *out_alloc = NULL;
    if (InterlockedCompareExchange(&g_texmud_active, 0, 0) == 0) {
        return pixels;
    }
    /* Only the base level is resampled: mudding each mip separately destroys
       the chain and costs more than the effect is worth. */
    if (target != GL_TEXTURE_2D || level != 0 || !pixels || type != GL_UNSIGNED_BYTE) {
        return pixels;
    }
    if (g_bound_tex_2d == 0 || enigma_is_own_texture(g_bound_tex_2d)) {
        return pixels;
    }

    int bpp = 0;
    if (format == GL_RGB || format == GL_BGR) {
        bpp = 3;
    } else if (format == GL_RGBA || format == GL_BGRA) {
        bpp = 4;
    } else {
        return pixels;
    }

    enigma_settings_t st;
    enigma_snapshot_settings(&st);
    if (!st.potato) {
        return pixels;
    }

    /* Never resample a texture the game renders into (post-FX / render targets). */
    int render_target;
    EnterCriticalSection(&g_tex_cs);
    render_target = tex_is_render_target_locked(g_bound_tex_2d);
    LeaveCriticalSection(&g_tex_cs);
    if (render_target) {
        return pixels;
    }

    /* HUD/overlay uploads stay sharp. Classified from the source pixels, never
       from a readback of a mip that has not been uploaded yet, and never cached. */
    if (source_is_ui_overlay((const uint8_t *)pixels, w, h, bpp)) {
        return pixels;
    }

    uint8_t *mudded = texmud_resample_rgba((const uint8_t *)pixels, w, h, bpp,
                                           texmud_divisor(&st));
    if (mudded) {
        *out_alloc = mudded;
        ++g_stats.tex_mudded;
        return mudded;
    }
    return pixels;
}

/* ============================================================================
 * Detour Implementations
 * ============================================================================ */
static void tex_image_2d_impl(int slot, GLenum target, GLint level, GLint internalformat,
                              GLsizei width, GLsizei height, GLint border,
                              GLenum format, GLenum type, const void *pixels)
{
    PFN_glTexImage2D_fn orig = (PFN_glTexImage2D_fn)g_hooks[slot].original;
    if (!orig) {
        return;
    }
    if (InterlockedIncrement(&g_tex_hook_reentry) == 1 && target == GL_TEXTURE_2D && level == 0) {
        ++g_stats.tex_hooked;
        if (!enigma_is_own_texture(g_bound_tex_2d) && g_bound_tex_2d != 0) {
            EnterCriticalSection(&g_tex_cs);
            int idx = tex_hash_upsert_locked(g_bound_tex_2d);
            g_tex_entries[idx].width        = width;
            g_tex_entries[idx].height       = height;
            g_tex_entries[idx].internal_fmt = (GLenum)internalformat;
            LeaveCriticalSection(&g_tex_cs);
        }
    }

    void *tmp_alloc = NULL;
    const void *use_pixels = maybe_apply_texmud(target, level, width, height,
                                                format, type, pixels, &tmp_alloc);
    InterlockedDecrement(&g_tex_hook_reentry);

    orig(target, level, internalformat, width, height, border, format, type, use_pixels);
    if (tmp_alloc) {
        free(tmp_alloc);
    }
}

static void tex_sub_image_2d_impl(int slot, GLenum target, GLint level,
                                  GLint xoffset, GLint yoffset,
                                  GLsizei width, GLsizei height,
                                  GLenum format, GLenum type, const void *pixels)
{
    PFN_glTexSubImage2D_fn orig = (PFN_glTexSubImage2D_fn)g_hooks[slot].original;
    if (!orig) {
        return;
    }
    if (InterlockedIncrement(&g_tex_hook_reentry) == 1 && target == GL_TEXTURE_2D && level == 0) {
        ++g_stats.tex_hooked;
    }

    void *tmp_alloc = NULL;
    const void *use_pixels = pixels;
    if (xoffset == 0 && yoffset == 0) {
        /* A partial update of an already-created texture would paste a mudded
           block into sharp content. Only resample when this upload really is
           the whole base level; unknown dimensions (texStorage path) are
           trusted because the game is defining them right now. */
        int covers_all = 1;
        EnterCriticalSection(&g_tex_cs);
        int idx = tex_hash_find_locked(g_bound_tex_2d);
        if (idx >= 0 && g_tex_entries[idx].width > 0 && g_tex_entries[idx].height > 0) {
            covers_all = (g_tex_entries[idx].width == width &&
                          g_tex_entries[idx].height == height);
        }
        LeaveCriticalSection(&g_tex_cs);

        if (covers_all) {
            use_pixels = maybe_apply_texmud(target, level, width, height,
                                            format, type, pixels, &tmp_alloc);
        }
    }
    InterlockedDecrement(&g_tex_hook_reentry);

    orig(target, level, xoffset, yoffset, width, height, format, type, use_pixels);
    if (tmp_alloc) {
        free(tmp_alloc);
    }
}

void APIENTRY hook_glTexImage2D_0(GLenum target, GLint level, GLint internalformat, GLsizei width, GLsizei height, GLint border, GLenum format, GLenum type, const void *pixels)
{
    tex_image_2d_impl(2, target, level, internalformat, width, height, border, format, type, pixels);
}

void APIENTRY hook_glTexImage2D_1(GLenum target, GLint level, GLint internalformat, GLsizei width, GLsizei height, GLint border, GLenum format, GLenum type, const void *pixels)
{
    tex_image_2d_impl(13, target, level, internalformat, width, height, border, format, type, pixels);
}

void APIENTRY hook_glTexSubImage2D_0(GLenum target, GLint level, GLint xoffset, GLint yoffset, GLsizei width, GLsizei height, GLenum format, GLenum type, const void *pixels)
{
    tex_sub_image_2d_impl(3, target, level, xoffset, yoffset, width, height, format, type, pixels);
}

void APIENTRY hook_glTexSubImage2D_1(GLenum target, GLint level, GLint xoffset, GLint yoffset, GLsizei width, GLsizei height, GLenum format, GLenum type, const void *pixels)
{
    tex_sub_image_2d_impl(14, target, level, xoffset, yoffset, width, height, format, type, pixels);
}

static void bind_texture_impl(int slot, GLenum target, GLuint texture)
{
    if (target == GL_TEXTURE_2D) {
        /* Mirror the actual binding, including unbind(0). Leaving the previous
           id in place attributed later uploads (and their dimensions) to the
           wrong texture, which corrupted both the hash and the potato gates. */
        g_bound_tex_2d = texture;
    }
    PFN_glBindTexture_fn orig = (PFN_glBindTexture_fn)g_hooks[slot].original;
    if (orig) {
        orig(target, texture);
    }
}

void APIENTRY hook_glBindTexture_0(GLenum target, GLuint texture)
{
    bind_texture_impl(4, target, texture);
}

void APIENTRY hook_glBindTexture_1(GLenum target, GLuint texture)
{
    bind_texture_impl(15, target, texture);
}

static void delete_textures_impl(int slot, GLsizei n, const GLuint *textures)
{
    if (textures && n > 0) {
        for (GLsizei i = 0; i < n; ++i) {
            enigma_enqueue_deleted_tex(textures[i]);
        }
    }
    PFN_glDeleteTextures_fn orig = (PFN_glDeleteTextures_fn)g_hooks[slot].original;
    if (orig) {
        orig(n, textures);
    }
}

void APIENTRY hook_glDeleteTextures_0(GLsizei n, const GLuint *textures)
{
    delete_textures_impl(5, n, textures);
}

void APIENTRY hook_glDeleteTextures_1(GLsizei n, const GLuint *textures)
{
    delete_textures_impl(16, n, textures);
}

void APIENTRY hook_glBindFramebuffer(GLenum target, GLuint framebuffer)
{
    if (target == GL_FRAMEBUFFER) {
        g_bound_draw_fbo = framebuffer;
        g_bound_read_fbo = framebuffer;
    } else if (target == GL_DRAW_FRAMEBUFFER) {
        g_bound_draw_fbo = framebuffer;
    } else if (target == GL_READ_FRAMEBUFFER) {
        g_bound_read_fbo = framebuffer;
    }

    PFN_glBindFramebuffer orig = (PFN_glBindFramebuffer)g_hooks[7].original;
    if (orig) {
        orig(target, framebuffer);
    }
}

void APIENTRY hook_glFramebufferTexture2D(GLenum target, GLenum attachment, GLenum textarget, GLuint texture, GLint level)
{
    if (textarget == GL_TEXTURE_2D && level == 0) {
        enigma_track_bound_fbo_tex(target, attachment, texture);
    }
    PFN_glFramebufferTexture2D orig = (PFN_glFramebufferTexture2D)g_hooks[8].original;
    if (orig) {
        orig(target, attachment, textarget, texture, level);
    }
}

void APIENTRY hook_glFramebufferTextureLayer(GLenum target, GLenum attachment, GLuint texture, GLint level, GLint layer)
{
    if (level == 0 && layer == 0) {
        enigma_track_bound_fbo_tex(target, attachment, texture);
    }
    PFN_glFramebufferTextureLayer_fn orig = (PFN_glFramebufferTextureLayer_fn)g_hooks[9].original;
    if (orig) {
        orig(target, attachment, texture, level, layer);
    }
}

void APIENTRY hook_glFramebufferTexture(GLenum target, GLenum attachment, GLuint texture, GLint level)
{
    if (level == 0) {
        enigma_track_bound_fbo_tex(target, attachment, texture);
    }
    PFN_glFramebufferTexture_fn orig = (PFN_glFramebufferTexture_fn)g_hooks[10].original;
    if (orig) {
        orig(target, attachment, texture, level);
    }
}

void APIENTRY hook_glCompressedTexImage2D(GLenum target, GLint level, GLenum internalformat, GLsizei width, GLsizei height, GLint border, GLsizei imageSize, const void *data)
{
    if (target == GL_TEXTURE_2D && level == 0 && g_bound_tex_2d != 0) {
        ++g_stats.tex_hooked;
        EnterCriticalSection(&g_tex_cs);
        int idx = tex_hash_upsert_locked(g_bound_tex_2d);
        g_tex_entries[idx].width        = width;
        g_tex_entries[idx].height       = height;
        g_tex_entries[idx].internal_fmt = internalformat;
        LeaveCriticalSection(&g_tex_cs);
    }
    PFN_glCompressedTexImage2D_fn orig = (PFN_glCompressedTexImage2D_fn)g_hooks[11].original;
    if (orig) {
        orig(target, level, internalformat, width, height, border, imageSize, data);
    }
}

void APIENTRY hook_glCompressedTexSubImage2D(GLenum target, GLint level, GLint xoffset, GLint yoffset, GLsizei width, GLsizei height, GLenum format, GLsizei imageSize, const void *data)
{
    if (target == GL_TEXTURE_2D && level == 0) {
        ++g_stats.tex_hooked;
    }
    PFN_glCompressedTexSubImage2D_fn orig = (PFN_glCompressedTexSubImage2D_fn)g_hooks[12].original;
    if (orig) {
        orig(target, level, xoffset, yoffset, width, height, format, imageSize, data);
    }
}
