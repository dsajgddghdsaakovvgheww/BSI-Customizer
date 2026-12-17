#ifndef ENIGMA_COMMON_H
#define ENIGMA_COMMON_H

#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif

#include <windows.h>
#include <GL/gl.h>
#include <stdint.h>
#include <stddef.h>
#include <stdbool.h>

#ifdef __cplusplus
extern "C" {
#endif

/* ============================================================================
 * Build & Protocol Identity
 * ============================================================================ */
#define ENIGMA_PROTOCOL_VERSION   2
#define ENIGMA_BUILD_TAG          "R100"
#define ENIGMA_INI_PATH           "C:\\ProgramData\\enigma.ini"
#define ENIGMA_FXDUMP_PATH        "C:\\ProgramData\\enigma_fx.txt"
#define ENIGMA_EXCLUSIVE_DLL      "Exclusive_44bfafa8.dll"
#define ENIGMA_MAX_TEX_ENTRIES    512
#define ENIGMA_TEX_HASH_BUCKETS   256
#define ENIGMA_MAX_FBO_TRACK      128
#define ENIGMA_QUEUE_CAP          128
#define ENIGMA_MAX_LOG_DEDUP      128
#define ENIGMA_HOOK_COUNT         17
#define ENIGMA_GPU_TIMER_RING     8

/* ============================================================================
 * OpenGL Extension Constants (not in Win32 GL/gl.h 1.1)
 * ============================================================================ */
#ifndef GL_ARRAY_BUFFER
#define GL_ARRAY_BUFFER                 0x8892
#endif
#ifndef GL_PIXEL_PACK_BUFFER_BINDING
#define GL_PIXEL_PACK_BUFFER_BINDING    0x88ED
#endif
#ifndef GL_PIXEL_UNPACK_BUFFER_BINDING
#define GL_PIXEL_UNPACK_BUFFER_BINDING  0x88EF
#endif
#ifndef GL_STATIC_DRAW
#define GL_STATIC_DRAW                  0x88E4
#endif
#ifndef GL_FRAGMENT_SHADER
#define GL_FRAGMENT_SHADER              0x8B30
#endif
#ifndef GL_VERTEX_SHADER
#define GL_VERTEX_SHADER                0x8B31
#endif
#ifndef GL_COMPILE_STATUS
#define GL_COMPILE_STATUS               0x8B81
#endif
#ifndef GL_LINK_STATUS
#define GL_LINK_STATUS                  0x8B82
#endif
#ifndef GL_CURRENT_PROGRAM
#define GL_CURRENT_PROGRAM              0x8B8D
#endif
#ifndef GL_ACTIVE_TEXTURE
#define GL_ACTIVE_TEXTURE               0x84E0
#endif
#ifndef GL_TEXTURE0
#define GL_TEXTURE0                     0x84C0
#endif
#ifndef GL_TEXTURE1
#define GL_TEXTURE1                     0x84C1
#endif
#ifndef GL_TEXTURE2
#define GL_TEXTURE2                     0x84C2
#endif
#ifndef GL_CLAMP_TO_EDGE
#define GL_CLAMP_TO_EDGE                0x812F
#endif
#ifndef GL_BGRA
#define GL_BGRA                         0x80E1
#endif
#ifndef GL_BGR
#define GL_BGR                          0x80E0
#endif
#ifndef GL_RGBA8
#define GL_RGBA8                        0x8058
#endif
#ifndef GL_RGB8
#define GL_RGB8                         0x8051
#endif
#ifndef GL_SRGB8_ALPHA8
#define GL_SRGB8_ALPHA8                 0x8C43
#endif
#ifndef GL_SRGB8
#define GL_SRGB8                        0x8C41
#endif
#ifndef GL_FRAMEBUFFER
#define GL_FRAMEBUFFER                  0x8D40
#endif
#ifndef GL_READ_FRAMEBUFFER
#define GL_READ_FRAMEBUFFER             0x8CA8
#endif
#ifndef GL_DRAW_FRAMEBUFFER
#define GL_DRAW_FRAMEBUFFER             0x8CA9
#endif
#ifndef GL_FRAMEBUFFER_BINDING
#define GL_FRAMEBUFFER_BINDING          0x8CA6
#endif
#ifndef GL_READ_FRAMEBUFFER_BINDING
#define GL_READ_FRAMEBUFFER_BINDING     0x8CAA
#endif
#ifndef GL_COLOR_ATTACHMENT0
#define GL_COLOR_ATTACHMENT0            0x8CE0
#endif
#ifndef GL_FRAMEBUFFER_COMPLETE
#define GL_FRAMEBUFFER_COMPLETE         0x8CD5
#endif
#ifndef GL_VERTEX_ARRAY_BINDING
#define GL_VERTEX_ARRAY_BINDING         0x85B5
#endif
#ifndef GL_ARRAY_BUFFER_BINDING
#define GL_ARRAY_BUFFER_BINDING         0x8894
#endif
#ifndef GL_ELEMENT_ARRAY_BUFFER_BINDING
#define GL_ELEMENT_ARRAY_BUFFER_BINDING 0x8895
#endif
#ifndef GL_SAMPLER_BINDING
#define GL_SAMPLER_BINDING              0x8919
#endif
#ifndef GL_TIME_ELAPSED
#define GL_TIME_ELAPSED                 0x88BF
#endif
#ifndef GL_QUERY_RESULT
#define GL_QUERY_RESULT                 0x8866
#endif
#ifndef GL_QUERY_RESULT_AVAILABLE
#define GL_QUERY_RESULT_AVAILABLE       0x8867
#endif
#ifndef GL_UNPACK_SWAP_BYTES
#define GL_UNPACK_SWAP_BYTES            0x0CF0
#endif
#ifndef GL_UNPACK_LSB_FIRST
#define GL_UNPACK_LSB_FIRST             0x0CF1
#endif
#ifndef GL_UNPACK_ROW_LENGTH
#define GL_UNPACK_ROW_LENGTH            0x0CF2
#endif
#ifndef GL_UNPACK_SKIP_ROWS
#define GL_UNPACK_SKIP_ROWS             0x0CF3
#endif
#ifndef GL_UNPACK_SKIP_PIXELS
#define GL_UNPACK_SKIP_PIXELS           0x0CF4
#endif
#ifndef GL_UNPACK_ALIGNMENT
#define GL_UNPACK_ALIGNMENT             0x0CF5
#endif
#ifndef GL_UNPACK_SKIP_IMAGES
#define GL_UNPACK_SKIP_IMAGES           0x806D
#endif
#ifndef GL_UNPACK_IMAGE_HEIGHT
#define GL_UNPACK_IMAGE_HEIGHT          0x806E
#endif
#ifndef GL_TEXTURE_BINDING_2D
#define GL_TEXTURE_BINDING_2D           0x8069
#endif
#ifndef GL_TEXTURE_WIDTH
#define GL_TEXTURE_WIDTH                0x1000
#endif
#ifndef GL_TEXTURE_HEIGHT
#define GL_TEXTURE_HEIGHT               0x1001
#endif
#ifndef GL_TEXTURE_INTERNAL_FORMAT
#define GL_TEXTURE_INTERNAL_FORMAT      0x1003
#endif
#ifndef GL_DEPTH_STENCIL_ATTACHMENT
#define GL_DEPTH_STENCIL_ATTACHMENT     0x821A
#endif
#ifndef GL_DEPTH_ATTACHMENT
#define GL_DEPTH_ATTACHMENT             0x8D00
#endif
#ifndef GL_STENCIL_ATTACHMENT
#define GL_STENCIL_ATTACHMENT           0x8D20
#endif
#ifndef GL_INVALID_INDEX
#define GL_INVALID_INDEX                0xFFFFFFFFu
#endif

typedef ptrdiff_t GLintptr;
typedef ptrdiff_t GLsizeiptr;
typedef char      GLchar;

/* ============================================================================
 * Settings Struct (matches 0x352cee0a0..0x352cee0fc, 96 bytes)
 * ============================================================================ */
typedef struct enigma_settings_s {
    int   preset;           /* +0x00: 0..6 (0=COMPETITIVE,1=CINEMATIC,2=VIBRANT,3=NIGHT,4=CLEAN,5=FILMIC,6=CUSTOM) */
    float sat;              /* +0x04: [0.50, 2.00] default 1.30 */
    float con;              /* +0x08: [0.50, 2.00] default 1.10 */
    float shp;              /* +0x0c: [0.00, 1.50] default 0.30 */
    float warm;             /* +0x10: [-0.08, 0.08] default 0.004 */
    float bloom;            /* +0x14: [0.00, 1.00] default 0.10 */
    float lift;             /* +0x18: [0.00, 0.60] default 0.10 */
    int   tweaks;           /* +0x1c: 0/1 default 1 */
    int   smooth;           /* +0x20: 0/1 default 0 */
    int   sensi;            /* +0x24: 0..100 default 0 */
    int   reserved_28;      /* +0x28: reset 0 on reload */
    int   reserved_2c;      /* +0x2c: reset 0 on reload */
    float vig;              /* +0x30: [0.00, 1.00] default 0.50 */
    float hdr;              /* +0x34: [0.00, 1.00] default 0.30 */
    float amb;              /* +0x38: [0.00, 1.00] default 0.20 */
    int   aa;               /* +0x3c: reset 0 on reload */
    int   potatolvl;        /* +0x40: 1..3 (50 initial in .data) */
    int   potato;           /* +0x44: 0/1 */
    int   texlevel;         /* +0x48: 1..4 (75 initial in .data) */
    int   motion;           /* +0x4c: 0/1 */
    int   motion_quality;   /* +0x50: 0..2 */
    float motion_amt;       /* +0x54: [0.00, 1.00] default 0.35 */
    int   adaptive;         /* +0x58: 0/1 */
    float fx_budget;        /* +0x5c: [0.25, 8.00] default 2.00 */
} enigma_settings_t;

/* ============================================================================
 * Hook Table Slot (matches 0x352cee1a0, stride 0x50 bytes)
 * ============================================================================ */
typedef struct enigma_hook_slot_s {
    void       *target;
    const char *module_name;
    const char *proc_name;
    void       *detour;
    void       *original;
    int         enabled;
} enigma_hook_slot_t;

/* ============================================================================
 * Texture & FBO Tracking Structs
 * ============================================================================ */
typedef struct enigma_tex_entry_s {
    GLuint   tex_id;
    int      bucket_next;
    int      used;
    int      role;          /* 0=unknown, 1=ui/hud, 2=scene/world */
    int      alpha_probe;   /* -1=unprobed, 0=opaque, 1=transparent */
    GLsizei  width;
    GLsizei  height;
    GLenum   internal_fmt;
    uint32_t touch_tick;
} enigma_tex_entry_t;

typedef struct enigma_fbo_entry_s {
    int    used;
    GLuint fbo;
    GLuint color0_tex;
    GLuint depth_tex;
    int    flags;
} enigma_fbo_entry_t;

/* ============================================================================
 * Exclusive Policy DLL Interop (Exclusive_44bfafa8.dll)
 * ============================================================================ */
typedef struct enigma_policy_state_s {
    uint32_t size;        /* 0x20 */
    int32_t  tier;        /* 0..3 */
    int32_t  over_streak;
    int32_t  ok_streak;
    int32_t  samples;
    int32_t  reserved;
    double   ema_us;
} enigma_policy_state_t;

typedef int (__cdecl *pfn_EnigmaPolicyVersion)(void);
typedef int (__cdecl *pfn_EnigmaPolicyStep)(
    enigma_policy_state_t *state,
    int elapsed_us,
    int budget_us,
    int enable
);

/* ============================================================================
 * Resolved OpenGL Function Pointer Table
 * ============================================================================ */
typedef GLuint (APIENTRY *PFN_glCreateShader)(GLenum type);
typedef void   (APIENTRY *PFN_glShaderSource)(GLuint shader, GLsizei count, const GLchar **string, const GLint *length);
typedef void   (APIENTRY *PFN_glCompileShader)(GLuint shader);
typedef void   (APIENTRY *PFN_glGetShaderiv)(GLuint shader, GLenum pname, GLint *params);
typedef void   (APIENTRY *PFN_glGetShaderInfoLog)(GLuint shader, GLsizei maxLength, GLsizei *length, GLchar *infoLog);
typedef GLuint (APIENTRY *PFN_glCreateProgram)(void);
typedef void   (APIENTRY *PFN_glAttachShader)(GLuint program, GLuint shader);
typedef void   (APIENTRY *PFN_glLinkProgram)(GLuint program);
typedef void   (APIENTRY *PFN_glGetProgramiv)(GLuint program, GLenum pname, GLint *params);
typedef void   (APIENTRY *PFN_glGetProgramInfoLog)(GLuint program, GLsizei maxLength, GLsizei *length, GLchar *infoLog);
typedef void   (APIENTRY *PFN_glDeleteShader)(GLuint shader);
typedef void   (APIENTRY *PFN_glDeleteProgram)(GLuint program);
typedef void   (APIENTRY *PFN_glUseProgram)(GLuint program);
typedef GLint  (APIENTRY *PFN_glGetAttribLocation)(GLuint program, const GLchar *name);
typedef GLint  (APIENTRY *PFN_glGetUniformLocation)(GLuint program, const GLchar *name);
typedef void   (APIENTRY *PFN_glUniform1i)(GLint location, GLint v0);
typedef void   (APIENTRY *PFN_glUniform1f)(GLint location, GLfloat v0);
typedef void   (APIENTRY *PFN_glUniform2f)(GLint location, GLfloat v0, GLfloat v1);
typedef void   (APIENTRY *PFN_glUniform4f)(GLint location, GLfloat v0, GLfloat v1, GLfloat v2, GLfloat v3);
typedef void   (APIENTRY *PFN_glGenBuffers)(GLsizei n, GLuint *buffers);
typedef void   (APIENTRY *PFN_glDeleteBuffers)(GLsizei n, const GLuint *buffers);
typedef void   (APIENTRY *PFN_glBindBuffer)(GLenum target, GLuint buffer);
typedef void   (APIENTRY *PFN_glBufferData)(GLenum target, GLsizeiptr size, const void *data, GLenum usage);
typedef void   (APIENTRY *PFN_glGetBufferSubData)(GLenum target, GLintptr offset, GLsizeiptr size, void *data);
typedef void   (APIENTRY *PFN_glGetBufferParameteriv)(GLenum target, GLenum value, GLint *data);
typedef GLboolean (APIENTRY *PFN_glIsBuffer)(GLuint buffer);
typedef void   (APIENTRY *PFN_glEnableVertexAttribArray)(GLuint index);
typedef void   (APIENTRY *PFN_glDisableVertexAttribArray)(GLuint index);
typedef void   (APIENTRY *PFN_glVertexAttribPointer)(GLuint index, GLint size, GLenum type, GLboolean normalized, GLsizei stride, const void *pointer);
typedef void   (APIENTRY *PFN_glGenVertexArrays)(GLsizei n, GLuint *arrays);
typedef void   (APIENTRY *PFN_glDeleteVertexArrays)(GLsizei n, const GLuint *arrays);
typedef void   (APIENTRY *PFN_glBindVertexArray)(GLuint array);
typedef void   (APIENTRY *PFN_glActiveTexture)(GLenum texture);
typedef void   (APIENTRY *PFN_glBindSampler)(GLuint unit, GLuint sampler);
typedef void   (APIENTRY *PFN_glGenFramebuffers)(GLsizei n, GLuint *ids);
typedef void   (APIENTRY *PFN_glDeleteFramebuffers)(GLsizei n, const GLuint *ids);
typedef void   (APIENTRY *PFN_glBindFramebuffer)(GLenum target, GLuint framebuffer);
typedef void   (APIENTRY *PFN_glFramebufferTexture2D)(GLenum target, GLenum attachment, GLenum textarget, GLuint texture, GLint level);
typedef GLenum (APIENTRY *PFN_glCheckFramebufferStatus)(GLenum target);
typedef void   (APIENTRY *PFN_glBlitFramebuffer)(GLint srcX0, GLint srcY0, GLint srcX1, GLint srcY1, GLint dstX0, GLint dstY0, GLint dstX1, GLint dstY1, GLbitfield mask, GLenum filter);
typedef void   (APIENTRY *PFN_glGenQueries)(GLsizei n, GLuint *ids);
typedef void   (APIENTRY *PFN_glDeleteQueries)(GLsizei n, const GLuint *ids);
typedef void   (APIENTRY *PFN_glBeginQuery)(GLenum target, GLuint id);
typedef void   (APIENTRY *PFN_glEndQuery)(GLenum target);
typedef void   (APIENTRY *PFN_glGetQueryObjectui64v)(GLuint id, GLenum pname, uint64_t *params);
typedef void   (APIENTRY *PFN_glGetQueryObjectiv)(GLuint id, GLenum pname, GLint *params);
typedef void   (APIENTRY *PFN_glGetTexImage)(GLenum target, GLint level, GLenum format, GLenum type, void *pixels);
typedef void   (APIENTRY *PFN_glGetnTexImage)(GLenum target, GLint level, GLenum format, GLenum type, GLsizei bufSize, void *pixels);
typedef void   (APIENTRY *PFN_glTexSubImage2D_fn)(GLenum target, GLint level, GLint xoffset, GLint yoffset, GLsizei width, GLsizei height, GLenum format, GLenum type, const void *pixels);
typedef void   (APIENTRY *PFN_glTexImage2D_fn)(GLenum target, GLint level, GLint internalformat, GLsizei width, GLsizei height, GLint border, GLenum format, GLenum type, const void *pixels);
typedef void   (APIENTRY *PFN_glBindTexture_fn)(GLenum target, GLuint texture);
typedef void   (APIENTRY *PFN_glDeleteTextures_fn)(GLsizei n, const GLuint *textures);
typedef void   (APIENTRY *PFN_glCompressedTexImage2D_fn)(GLenum target, GLint level, GLenum internalformat, GLsizei width, GLsizei height, GLint border, GLsizei imageSize, const void *data);
typedef void   (APIENTRY *PFN_glCompressedTexSubImage2D_fn)(GLenum target, GLint level, GLint xoffset, GLint yoffset, GLsizei width, GLsizei height, GLenum format, GLsizei imageSize, const void *data);
typedef void   (APIENTRY *PFN_glFramebufferTextureLayer_fn)(GLenum target, GLenum attachment, GLuint texture, GLint level, GLint layer);
typedef void   (APIENTRY *PFN_glFramebufferTexture_fn)(GLenum target, GLenum attachment, GLuint texture, GLint level);
typedef BOOL   (WINAPI   *PFN_wglSwapBuffers_fn)(HDC hdc);
typedef BOOL   (WINAPI   *PFN_wglDeleteContext_fn)(HGLRC hglrc);

typedef struct enigma_gl_procs_s {
    PFN_glCreateShader          CreateShader;
    PFN_glShaderSource          ShaderSource;
    PFN_glCompileShader         CompileShader;
    PFN_glGetShaderiv           GetShaderiv;
    PFN_glGetShaderInfoLog      GetShaderInfoLog;
    PFN_glCreateProgram         CreateProgram;
    PFN_glAttachShader          AttachShader;
    PFN_glLinkProgram           LinkProgram;
    PFN_glGetProgramiv          GetProgramiv;
    PFN_glGetProgramInfoLog     GetProgramInfoLog;
    PFN_glDeleteShader          DeleteShader;
    PFN_glDeleteProgram         DeleteProgram;
    PFN_glUseProgram            UseProgram;
    PFN_glGetAttribLocation     GetAttribLocation;
    PFN_glGetUniformLocation    GetUniformLocation;
    PFN_glUniform1i             Uniform1i;
    PFN_glUniform1f             Uniform1f;
    PFN_glUniform2f             Uniform2f;
    PFN_glUniform4f             Uniform4f;
    PFN_glGenBuffers            GenBuffers;
    PFN_glDeleteBuffers         DeleteBuffers;
    PFN_glBindBuffer            BindBuffer;
    PFN_glBufferData            BufferData;
    PFN_glGetBufferSubData      GetBufferSubData;
    PFN_glGetBufferParameteriv  GetBufferParameteriv;
    PFN_glIsBuffer              IsBuffer;
    PFN_glEnableVertexAttribArray  EnableVertexAttribArray;
    PFN_glDisableVertexAttribArray DisableVertexAttribArray;
    PFN_glVertexAttribPointer   VertexAttribPointer;
    PFN_glGenVertexArrays       GenVertexArrays;
    PFN_glDeleteVertexArrays    DeleteVertexArrays;
    PFN_glBindVertexArray       BindVertexArray;
    PFN_glActiveTexture         ActiveTexture;
    PFN_glBindSampler           BindSampler;
    PFN_glGenFramebuffers       GenFramebuffers;
    PFN_glDeleteFramebuffers    DeleteFramebuffers;
    PFN_glBindFramebuffer       BindFramebuffer;
    PFN_glFramebufferTexture2D  FramebufferTexture2D;
    PFN_glCheckFramebufferStatus CheckFramebufferStatus;
    PFN_glBlitFramebuffer       BlitFramebuffer;
    PFN_glGenQueries            GenQueries;
    PFN_glDeleteQueries         DeleteQueries;
    PFN_glBeginQuery            BeginQuery;
    PFN_glEndQuery              EndQuery;
    PFN_glGetQueryObjectui64v   GetQueryObjectui64v;
    PFN_glGetQueryObjectiv      GetQueryObjectiv;
    PFN_glGetTexImage           GetTexImage;
    PFN_glGetnTexImage          GetnTexImage;
} enigma_gl_procs_t;

/* ============================================================================
 * Saved GL State Snapshot (for non-destructive FBO/post-FX pass)
 * ============================================================================ */
typedef struct enigma_gl_state_s {
    GLint     prog;
    GLint     vao;
    GLint     vbo;
    GLint     ebo;
    GLint     fbo_draw;
    GLint     fbo_read;
    GLint     active_tex;
    GLint     tex2d_0;
    GLint     tex2d_1;
    GLint     tex2d_2;
    GLint     sampler_0;
    GLint     sampler_1;
    GLint     sampler_2;
    GLint     viewport[4];
    GLboolean blend_enabled;
    GLint     blend_src;
    GLint     blend_dst;
    GLboolean depth_enabled;
    GLboolean cull_enabled;
    GLboolean scissor_enabled;
    GLboolean stencil_enabled;
    GLboolean srgb_enabled;
    GLboolean dither_enabled;
} enigma_gl_state_t;

/* ============================================================================
 * Render Telemetry Counters
 * ============================================================================ */
typedef struct enigma_render_stats_s {
    uint64_t callbacks;
    uint64_t tex_hooked;
    uint64_t tex_mudded;
    uint64_t fbo_tracked;
    uint64_t flow_draws;
    uint64_t fx_draws;
    uint64_t fx_skipped;
    double   last_frame_ms;
    double   last_gpu_ms;
    int      cur_width;
    int      cur_height;
    int      active_quality;
    int      policy_active;
    int      policy_version;
    float    eff_flow_scale;
    float    eff_bloom_scale;
    int      shaders_ready;
    int      gpu_timer_ready;
} enigma_render_stats_t;

/* ============================================================================
 * Global State (extern declarations)
 * ============================================================================ */
extern HMODULE               g_self_module;
extern SRWLOCK               g_settings_lock;
extern enigma_settings_t     g_settings;
extern char                  g_preset_name[32];
extern volatile LONG         g_unload_requested;
extern volatile LONG         g_shaders_enabled;
extern volatile LONG         g_watermark_enabled;
extern volatile LONG         g_fxdump_enabled;
extern volatile LONG         g_texmud_active;
extern volatile LONG         g_running;
extern volatile LONG         g_init_done;
extern volatile LONG         g_fx_initialized;
extern volatile LONG         g_gl_failed;
extern volatile LONG         g_tweaks_applied;
extern volatile LONG         g_tex_hook_reentry;
extern HGLRC                 g_active_hglrc;
extern HWND                  g_target_hwnd;

extern HANDLE                g_init_thread;
extern HANDLE                g_settings_thread;
extern CRITICAL_SECTION      g_log_cs;
extern CRITICAL_SECTION      g_tex_cs;

extern enigma_gl_procs_t     g_gl;
extern enigma_hook_slot_t    g_hooks[ENIGMA_HOOK_COUNT];
extern enigma_render_stats_t g_stats;

/* Policy module */
extern HMODULE                 g_policy_dll;
extern pfn_EnigmaPolicyVersion g_policy_version_fn;
extern pfn_EnigmaPolicyStep    g_policy_step_fn;

/* Shader programs, FBOs, textures, VAOs/VBOs, uniforms */
extern GLuint g_quad_vbo;
extern GLuint g_quad_vao;
extern GLuint g_fbo_work;
extern GLuint g_fbo_flow;
extern GLuint g_fbo_bloom_a;
extern GLuint g_fbo_bloom_b;
extern GLuint g_tex_scene;
extern GLuint g_tex_prev;
extern GLuint g_tex_flow_a;
extern GLuint g_tex_flow_b;
extern GLuint g_tex_bloom_a;
extern GLuint g_tex_bloom_b;
extern GLuint g_tex_watermark;

extern int    g_scene_w;
extern int    g_scene_h;
extern int    g_flow_w;
extern int    g_flow_h;
extern int    g_bloom_w;
extern int    g_bloom_h;

extern GLuint g_prog_enh;
extern GLuint g_prog_bright;
extern GLuint g_prog_blur;
extern GLuint g_prog_flow;
extern GLuint g_prog_gather;
extern GLuint g_prog_watermark;

extern int    g_bloom_ok;
extern int    g_motion_ok;
extern int    g_watermark_ok;
extern int    g_timer_ok;
extern int    g_share_proof_ok;

extern GLint  g_enh_a_pos, g_enh_a_uv;
extern GLint  g_enh_u_frame, g_enh_u_bloomT;
extern GLint  g_enh_u_sat, g_enh_u_con, g_enh_u_shp, g_enh_u_warm;
extern GLint  g_enh_u_blm, g_enh_u_lift, g_enh_u_vig, g_enh_u_hdr, g_enh_u_amb, g_enh_u_texel;

extern GLint  g_bright_a_pos, g_bright_a_uv, g_bright_u_t;
extern GLint  g_blur_a_pos, g_blur_a_uv, g_blur_u_t, g_blur_u_dir;
extern GLint  g_flow_a_pos, g_flow_a_uv, g_flow_u_curr, g_flow_u_prev, g_flow_u_texel;
extern GLint  g_gather_a_pos, g_gather_a_uv, g_gather_u_curr, g_gather_u_flow, g_gather_u_texel, g_gather_u_flowTexel, g_gather_u_amt, g_gather_u_samples;
extern GLint  g_wm_a_pos, g_wm_a_uv, g_wm_u_tex, g_wm_u_rect, g_wm_u_quad, g_wm_u_time, g_wm_u_alpha;

/* GPU timer ring */
extern GLuint   g_gpu_queries[ENIGMA_GPU_TIMER_RING];
extern int      g_gpu_query_head;
extern int      g_gpu_query_active;
extern uint64_t g_last_gpu_ns;

/* ============================================================================
 * Module APIs
 * ============================================================================ */

/* enigma_config.c */
BOOL enigma_build_data_path(wchar_t *out_path, size_t cch, const wchar_t *ext);
void enigma_write_status(const char *state_str);
void enigma_log(const char *fmt, ...);
void enigma_write_render(void);
void enigma_reload_ini(void);
void enigma_snapshot_settings(enigma_settings_t *out);
void enigma_apply_tweaks(int sensi, int smooth);
void enigma_restore_tweaks(void);

/* enigma_s1_license.c */
__declspec(dllexport) int __cdecl EnigmaS1OnlineVerdict(void);
void        enigma_s1_init(void);
void        enigma_s1_shutdown(void);
int         enigma_s1_is_active(void);
const char *enigma_s1_state_str(void);

/* enigma_tex.c */
void enigma_tex_init(void);
void enigma_tex_reset_all(void);
int  enigma_classify_internal_fmt(GLenum internal_fmt);
int  enigma_is_own_texture(GLuint tex);
void enigma_enqueue_deleted_tex(GLuint tex);
void enigma_flush_tex_queues(void);
void enigma_track_bound_fbo_tex(GLenum target, GLenum attachment, GLuint tex);

void APIENTRY hook_glTexImage2D_0(GLenum target, GLint level, GLint internalformat, GLsizei width, GLsizei height, GLint border, GLenum format, GLenum type, const void *pixels);
void APIENTRY hook_glTexImage2D_1(GLenum target, GLint level, GLint internalformat, GLsizei width, GLsizei height, GLint border, GLenum format, GLenum type, const void *pixels);
void APIENTRY hook_glTexSubImage2D_0(GLenum target, GLint level, GLint xoffset, GLint yoffset, GLsizei width, GLsizei height, GLenum format, GLenum type, const void *pixels);
void APIENTRY hook_glTexSubImage2D_1(GLenum target, GLint level, GLint xoffset, GLint yoffset, GLsizei width, GLsizei height, GLenum format, GLenum type, const void *pixels);
void APIENTRY hook_glBindTexture_0(GLenum target, GLuint texture);
void APIENTRY hook_glBindTexture_1(GLenum target, GLuint texture);
void APIENTRY hook_glDeleteTextures_0(GLsizei n, const GLuint *textures);
void APIENTRY hook_glDeleteTextures_1(GLsizei n, const GLuint *textures);
void APIENTRY hook_glBindFramebuffer(GLenum target, GLuint framebuffer);
void APIENTRY hook_glFramebufferTexture2D(GLenum target, GLenum attachment, GLenum textarget, GLuint texture, GLint level);
void APIENTRY hook_glFramebufferTextureLayer(GLenum target, GLenum attachment, GLuint texture, GLint level, GLint layer);
void APIENTRY hook_glFramebufferTexture(GLenum target, GLenum attachment, GLuint texture, GLint level);
void APIENTRY hook_glCompressedTexImage2D(GLenum target, GLint level, GLenum internalformat, GLsizei width, GLsizei height, GLint border, GLsizei imageSize, const void *data);
void APIENTRY hook_glCompressedTexSubImage2D(GLenum target, GLint level, GLint xoffset, GLint yoffset, GLsizei width, GLsizei height, GLenum format, GLsizei imageSize, const void *data);

/* enigma_fx.c */
void  *enigma_resolve_gl_proc(const char *name);
GLuint enigma_compile_program(const char *tag, const char *vs_src, const char *fs_src);
BOOL   enigma_alloc_fbo_tex(GLuint *fbo, GLuint *tex, int w, int h);
void   enigma_draw_quad(GLint a_pos, GLint a_uv);
void   enigma_save_gl_state(enigma_gl_state_t *st);
void   enigma_restore_gl_state(const enigma_gl_state_t *st);
void   enigma_destroy_gl_resources(void);
void   enigma_init_gl_pipeline(HDC hdc, HGLRC ctx);
void   enigma_render_fx_pass(HDC hdc, HGLRC ctx);

/* enigma_main.c */
int  enigma_install_hook(int slot, void *target, const char *mod_name, const char *proc_name, void *detour);
void enigma_remove_all_hooks(void);

#ifdef __cplusplus
}
#endif

#endif /* ENIGMA_COMMON_H */
