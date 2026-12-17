#include "shader_common.h"

#include <mmsystem.h>
#include <stdio.h>
#include <stdlib.h>
#include <stdarg.h>
#include <string.h>
#include <ctype.h>

/* ============================================================================
 * Global Settings & Telemetry State
 * ============================================================================ */
SRWLOCK g_settings_lock = SRWLOCK_INIT;

shader_settings_t g_settings = {
    .preset         = 0,
    .sat            = 1.3f,
    .con            = 1.1f,
    .shp            = 0.3f,
    .warm           = 0.004f,
    .bloom          = 0.1f,
    .lift           = 0.1f,
    .tweaks         = 1,
    .smooth         = 0,
    .sensi          = 0,
    .reserved_28    = 0,
    .reserved_2c    = 0,
    .vig            = 0.5f,
    .hdr            = 0.3f,
    .amb            = 0.2f,
    .aa             = 0,
    .potatolvl      = 1,
    .potato         = 0,
    .texlevel       = 2,
    .motion         = 0,
    .motion_quality = 1,
    .motion_amt     = 0.35f,
    .adaptive       = 0,
    .fx_budget      = 2.0f
};

char          g_preset_name[32]   = "COMPETITIVE";
volatile LONG g_unload_requested  = 0;
volatile LONG g_shaders_enabled   = 1;
/* Watermark removed: the switch exists only for link compatibility and
   is forced off by shader_reload_ini(). */
volatile LONG g_watermark_enabled = 0;
volatile LONG g_fxdump_enabled    = 0;
volatile LONG g_texmud_active     = 0;
volatile LONG g_tweaks_applied    = 0;

CRITICAL_SECTION      g_log_cs;
shader_render_stats_t g_stats = {0};

static int g_saved_mouse[3]     = {0};
static int g_has_saved_mouse    = 0;
static int g_timer_period_set   = 0;
static int g_tweaks_need_restore = 0;

static float clampf(float v, float lo, float hi)
{
    if (v < lo) return lo;
    if (v > hi) return hi;
    return v;
}

static int clampi(int v, int lo, int hi)
{
    if (v < lo) return lo;
    if (v > hi) return hi;
    return v;
}

/* ============================================================================
 * FUN_352cd31c0: Build path %ProgramData%\shader\core-<pid>.<ext>
 * ============================================================================ */
BOOL shader_build_data_path(wchar_t *out_path, size_t cch, const wchar_t *ext)
{
    wchar_t prog_data[MAX_PATH];
    DWORD n;

    if (!out_path || cch == 0 || !ext) {
        return FALSE;
    }

    n = GetEnvironmentVariableW(L"ProgramData", prog_data, MAX_PATH);
    if (n == 0 || n >= MAX_PATH) {
        wcscpy(prog_data, L"C:\\ProgramData");
    }

    wchar_t dir_path[MAX_PATH];
    _snwprintf(dir_path, MAX_PATH, L"%ls\\shader", prog_data);
    dir_path[MAX_PATH - 1] = L'\0';
    CreateDirectoryW(dir_path, NULL);

    _snwprintf(out_path, cch, L"%ls\\shader\\core-%lu.%ls",
               prog_data, (unsigned long)GetCurrentProcessId(), ext);
    out_path[cch - 1] = L'\0';
    return TRUE;
}

/* ============================================================================
 * FUN_352cd3280: Atomic write of core-<pid>.status via .tmp + MoveFileExW
 * ============================================================================ */
void shader_write_status(const char *state_str)
{
    wchar_t final_path[MAX_PATH];
    wchar_t tmp_path[MAX_PATH];
    char    buf[256];
    int     len;

    if (!state_str) {
        state_str = "unknown";
    }
    if (!shader_build_data_path(final_path, MAX_PATH, L"status")) {
        return;
    }
    _snwprintf(tmp_path, MAX_PATH, L"%ls.tmp", final_path);
    tmp_path[MAX_PATH - 1] = L'\0';

    len = _snprintf(buf, sizeof(buf),
                    "protocol=%d\nbuild=%s\nfx=%d\npid=%lu\nstate=%s\n",
                    SHADER_PROTOCOL_VERSION,
                    SHADER_BUILD_TAG,
                    g_shaders_enabled ? 1 : 0,
                    (unsigned long)GetCurrentProcessId(),
                    state_str);
    if (len <= 0 || len >= (int)sizeof(buf)) {
        return;
    }

    HANDLE hFile = CreateFileW(tmp_path, GENERIC_WRITE, 0, NULL,
                               CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (hFile != INVALID_HANDLE_VALUE) {
        DWORD written = 0;
        WriteFile(hFile, buf, (DWORD)len, &written, NULL);
        CloseHandle(hFile);
        MoveFileExW(tmp_path, final_path,
                    MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH);
    }
}

/* ============================================================================
 * FUN_352cd33d0: Timestamped line logger to core-<pid>.log
 * ============================================================================ */
void shader_log(const char *fmt, ...)
{
    char    msg[768];
    char    line[832];
    wchar_t log_path[MAX_PATH];
    va_list ap;

    if (!fmt) {
        return;
    }

    va_start(ap, fmt);
    _vsnprintf(msg, sizeof(msg), fmt, ap);
    msg[sizeof(msg) - 1] = '\0';
    va_end(ap);

    int len = _snprintf(line, sizeof(line), "[%llu] %s\r\n",
                        (unsigned long long)GetTickCount64(), msg);
    if (len <= 0 || len >= (int)sizeof(line)) {
        return;
    }

    EnterCriticalSection(&g_log_cs);
    if (shader_build_data_path(log_path, MAX_PATH, L"log")) {
        HANDLE hFile = CreateFileW(log_path, FILE_APPEND_DATA,
                                   FILE_SHARE_READ | FILE_SHARE_WRITE,
                                   NULL, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
        if (hFile != INVALID_HANDLE_VALUE) {
            DWORD written = 0;
            WriteFile(hFile, line, (DWORD)len, &written, NULL);
            CloseHandle(hFile);
        }
    }
    LeaveCriticalSection(&g_log_cs);
}

/* ============================================================================
 * FUN_352cd3c30: Atomic write of core-<pid>.render telemetry
 * ============================================================================ */
void shader_write_render(void)
{
    wchar_t final_path[MAX_PATH];
    wchar_t tmp_path[MAX_PATH];
    char    buf[1024];

    if (!shader_build_data_path(final_path, MAX_PATH, L"render")) {
        return;
    }
    _snwprintf(tmp_path, MAX_PATH, L"%ls.tmp", final_path);
    tmp_path[MAX_PATH - 1] = L'\0';

    int len = _snprintf(
        buf, sizeof(buf),
        "callbacks=%llu\n"
        "tex_hooked=%llu\n"
        "tex_mudded=%llu\n"
        "fbo_tracked=%llu\n"
        "flow_draws=%llu\n"
        "fx_draws=%llu\n"
        "fx_skipped=%llu\n"
        "last_frame_ms=%.3f\n"
        "last_gpu_ms=%.3f\n"
        "width=%d\n"
        "height=%d\n"
        "active_quality=%d\n"
        "policy_active=%d\n"
        "policy_version=%d\n"
        "eff_flow=%.3f\n"
        "eff_bloom=%.3f\n"
        "shaders_ready=%d\n"
        "gpu_timer_ready=%d\n"
        "share_proof_ok=%d\n",
        (unsigned long long)g_stats.callbacks,
        (unsigned long long)g_stats.tex_hooked,
        (unsigned long long)g_stats.tex_mudded,
        (unsigned long long)g_stats.fbo_tracked,
        (unsigned long long)g_stats.flow_draws,
        (unsigned long long)g_stats.fx_draws,
        (unsigned long long)g_stats.fx_skipped,
        g_stats.last_frame_ms,
        g_stats.last_gpu_ms,
        g_stats.cur_width,
        g_stats.cur_height,
        g_stats.active_quality,
        g_stats.policy_active,
        g_stats.policy_version,
        g_stats.eff_flow_scale,
        g_stats.eff_bloom_scale,
        g_stats.shaders_ready,
        g_stats.gpu_timer_ready,
        g_share_proof_ok
    );
    if (len <= 0 || len >= (int)sizeof(buf)) {
        return;
    }

    HANDLE hFile = CreateFileW(tmp_path, GENERIC_WRITE, 0, NULL,
                               CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
    if (hFile != INVALID_HANDLE_VALUE) {
        DWORD written = 0;
        WriteFile(hFile, buf, (DWORD)len, &written, NULL);
        CloseHandle(hFile);
        MoveFileExW(tmp_path, final_path,
                    MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH);
    }
}

/* ============================================================================
 * FUN_352cd1a80: Lock-guarded thread-safe snapshot of g_settings
 * ============================================================================ */
void shader_snapshot_settings(shader_settings_t *out)
{
    if (!out) {
        return;
    }
    AcquireSRWLockShared(&g_settings_lock);
    *out = g_settings;
    ReleaseSRWLockShared(&g_settings_lock);
}

/* ============================================================================
 * FUN_352cd1ff0: Reload configuration & presets from C:\ProgramData\shader.ini
 * ============================================================================ */
void shader_reload_ini(void)
{
    shader_settings_t cur;
    shader_snapshot_settings(&cur);

    FILE *fp = fopen(SHADER_INI_PATH, "r");
    if (!fp) {
        return;
    }

    int   preset         = cur.preset;
    float sat            = cur.sat;
    float con            = cur.con;
    float shp            = cur.shp;
    float warm           = cur.warm;
    float bloom          = cur.bloom;
    float lift           = cur.lift;
    int   tweaks         = cur.tweaks;
    int   smooth         = cur.smooth;
    int   sensi          = cur.sensi;
    float vig            = cur.vig;
    float hdr            = cur.hdr;
    float amb            = cur.amb;
    int   potatolvl      = cur.potatolvl;
    int   potato         = cur.potato;
    int   texlevel       = cur.texlevel;
    int   motion         = cur.motion;
    int   motion_quality = cur.motion_quality;
    float motion_amt     = cur.motion_amt;
    int   adaptive       = cur.adaptive;
    float fx_budget      = cur.fx_budget;
    int   texmud         = (InterlockedCompareExchange(&g_texmud_active, 0, 0) != 0);

    char line[256];
    while (fgets(line, sizeof(line), fp) != NULL) {
        /* Strip trailing whitespace/newlines */
        size_t slen = strlen(line);
        while (slen > 0 && (line[slen - 1] == '\r' || line[slen - 1] == '\n' ||
                            line[slen - 1] == ' '  || line[slen - 1] == '\t')) {
            line[--slen] = '\0';
        }
        if (slen == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') {
            continue;
        }

        int   iv = 0;
        float fv = 0.0f;
        if (strncmp(line, "preset_name=", 12) == 0) {
            const char *name = line + 12;
            char clean[32];
            size_t i = 0;
            for (; i < sizeof(clean) - 1 && name[i]; ++i) {
                clean[i] = (char)toupper((unsigned char)name[i]);
            }
            clean[i] = '\0';
            if (clean[0] != '\0') {
                memcpy(g_preset_name, clean, sizeof(g_preset_name));
                g_preset_name[sizeof(g_preset_name) - 1] = '\0';
            }
        } else if (sscanf(line, "preset=%d", &iv) == 1) {
            preset = clampi(iv, 0, 6);
        } else if (sscanf(line, "sat=%f", &fv) == 1) {
            sat = clampf(fv, 0.50f, 2.00f);
        } else if (sscanf(line, "con=%f", &fv) == 1) {
            con = clampf(fv, 0.50f, 2.00f);
        } else if (sscanf(line, "shp=%f", &fv) == 1) {
            shp = clampf(fv, 0.00f, 1.50f);
        } else if (sscanf(line, "warm=%f", &fv) == 1) {
            warm = clampf(fv, -0.08f, 0.08f);
        } else if (sscanf(line, "bloom=%f", &fv) == 1) {
            bloom = clampf(fv, 0.00f, 1.00f);
        } else if (sscanf(line, "texmud=%d", &iv) == 1) {
            texmud = (iv != 0) ? 1 : 0;
        } else if (sscanf(line, "texlevel=%d", &iv) == 1) {
            texlevel = clampi(iv, 1, 4);
        } else if (sscanf(line, "adaptive=%d", &iv) == 1) {
            adaptive = (iv != 0) ? 1 : 0;
        } else if (sscanf(line, "fx_budget=%f", &fv) == 1) {
            fx_budget = clampf(fv, 0.25f, 8.00f);
        } else if (sscanf(line, "motion=%d", &iv) == 1) {
            motion = (iv != 0) ? 1 : 0;
        } else if (sscanf(line, "motion_quality=%d", &iv) == 1) {
            motion_quality = clampi(iv, 0, 2);
        } else if (sscanf(line, "motion_amt=%f", &fv) == 1) {
            motion_amt = clampf(fv, 0.00f, 1.00f);
        } else if (sscanf(line, "vig=%f", &fv) == 1) {
            vig = clampf(fv, 0.00f, 1.00f);
        } else if (sscanf(line, "hdr=%f", &fv) == 1) {
            hdr = clampf(fv, 0.00f, 1.00f);
        } else if (sscanf(line, "amb=%f", &fv) == 1) {
            amb = clampf(fv, 0.00f, 1.00f);
        } else if (sscanf(line, "aa=%d", &iv) == 1) {
            (void)iv;
        } else if (sscanf(line, "aamt=%f", &fv) == 1) {
            (void)fv;
        } else if (sscanf(line, "lift=%f", &fv) == 1) {
            lift = clampf(fv, 0.00f, 0.60f);
        } else if (sscanf(line, "unload=%d", &iv) == 1) {
            InterlockedExchange(&g_unload_requested, (iv != 0) ? 1 : 0);
        } else if (sscanf(line, "shaders=%d", &iv) == 1) {
            InterlockedExchange(&g_shaders_enabled, (iv != 0) ? 1 : 0);
        } else if (sscanf(line, "watermark=%d", &iv) == 1) {
            /* Watermark removed: the key is parsed so the UI can keep writing it,
               but it can no longer switch anything on. */
            (void)iv;
        } else if (sscanf(line, "fxdump=%d", &iv) == 1) {
            InterlockedExchange(&g_fxdump_enabled, (iv != 0) ? 1 : 0);
        } else if (sscanf(line, "tweaks=%d", &iv) == 1) {
            tweaks = (iv != 0) ? 1 : 0;
        } else if (sscanf(line, "smooth=%d", &iv) == 1) {
            smooth = (iv != 0) ? 1 : 0;
        } else if (sscanf(line, "sensi=%d", &iv) == 1) {
            sensi = clampi(iv, 0, 100);
        } else if (sscanf(line, "potato=%d", &iv) == 1) {
            potato = (iv != 0) ? 1 : 0;
        } else if (sscanf(line, "potatolvl=%d", &iv) == 1) {
            potatolvl = clampi(iv, 1, 3);
        }
    }

    fclose(fp);

    AcquireSRWLockExclusive(&g_settings_lock);
    g_settings.preset         = preset;
    g_settings.sat            = sat;
    g_settings.con            = con;
    g_settings.shp            = shp;
    g_settings.warm           = warm;
    g_settings.bloom          = bloom;
    g_settings.lift           = lift;
    g_settings.tweaks         = tweaks;
    g_settings.smooth         = smooth;
    g_settings.sensi          = sensi;
    g_settings.reserved_28    = 0;
    g_settings.reserved_2c    = 0;
    g_settings.vig            = vig;
    g_settings.hdr            = hdr;
    g_settings.amb            = amb;
    g_settings.aa             = 0;
    /* Clamp whatever the file (or the initial defaults) held: potatolvl 1..3,
       texlevel 1..4. Out-of-range values used to reach the resampler verbatim,
       where "75" became a 16x downscale or an out-of-bounds shift. */
    potatolvl = clampi(potatolvl, 1, 3);
    texlevel  = clampi(texlevel, 1, 4);

    g_settings.potatolvl      = potatolvl;
    g_settings.potato         = potato;
    g_settings.texlevel       = texlevel;
    g_settings.motion         = motion;
    g_settings.motion_quality = motion_quality;
    g_settings.motion_amt     = motion_amt;
    g_settings.adaptive       = adaptive;
    g_settings.fx_budget      = fx_budget;

    /* Potato alone decides whether the mudifier runs. texlevel is clamped above
       so it can never disable the feature, and a leftover texmud=0 line no
       longer contradicts an enabled potato switch. */
    (void)texmud;
    InterlockedExchange(&g_texmud_active, (potato != 0) ? 1 : 0);
    /* Watermark removed: never enabled, regardless of the INI or any other
       writer. The FX pass in shader_fx.c draws nothing while this is 0. */
    InterlockedExchange(&g_watermark_enabled, 0);
    ReleaseSRWLockExclusive(&g_settings_lock);
}

/* ============================================================================
 * FUN_352cd4050 & FUN_352cd4150 helpers: Win32 power, timer & mouse tweaks
 * ============================================================================ */
void shader_apply_tweaks(int sensi, int smooth)
{
    SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED);

    if (!g_timer_period_set) {
        if (timeBeginPeriod(1) == TIMERR_NOERROR) {
            g_timer_period_set = 1;
        }
    }

    if (!g_has_saved_mouse) {
        if (SystemParametersInfoA(SPI_GETMOUSE, 0, g_saved_mouse, 0)) {
            g_has_saved_mouse = 1;
        }
    }

    if (g_has_saved_mouse) {
        int new_mouse[3];
        if (sensi > 0 && smooth) {
            new_mouse[0] = 0;
            new_mouse[1] = 0;
            new_mouse[2] = 0;
        } else {
            new_mouse[0] = g_saved_mouse[0];
            new_mouse[1] = g_saved_mouse[1];
            new_mouse[2] = g_saved_mouse[2];
        }
        SystemParametersInfoA(SPI_SETMOUSE, 0, new_mouse, 0);
    }

    g_tweaks_need_restore = 1;
    InterlockedExchange(&g_tweaks_applied, 1);
}

void shader_restore_tweaks(void)
{
    if (!g_tweaks_need_restore) {
        return;
    }
    if (g_has_saved_mouse) {
        SystemParametersInfoA(SPI_SETMOUSE, 0, g_saved_mouse, 0);
        g_has_saved_mouse = 0;
    }
    if (g_timer_period_set) {
        timeEndPeriod(1);
        g_timer_period_set = 0;
    }
    SetThreadExecutionState(ES_CONTINUOUS);
    g_tweaks_need_restore = 0;
    InterlockedExchange(&g_tweaks_applied, 0);
}
