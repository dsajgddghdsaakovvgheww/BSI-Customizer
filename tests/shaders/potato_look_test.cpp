// Proof that the potato pass FLATTENS SURFACES and KEEPS EDGES.
//
// History that this file is built to prevent from repeating:
//   v4.1.8  a widening Gaussian      -> "the screen went blurry"
//   v4.1.10 one point sample/block   -> speckled mosaic
//   v4.1.11 a 3x3 area mean/block    -> "JUST MADE THE WHOLE SCREEN PIXELATED,
//                                        not potato graphics"
// Every one of those quantised the frame to a block grid. A reference screenshot of
// real potato graphics (r/freefire, potato graphics PC gameplay) has NO blockiness:
// crisp edges, a smooth sky, and every surface one flat colour. So the pass has to
// remove TEXTURE while leaving EDGES intact, and this file measures both, because
// "it looks fine in the source" is exactly the claim that failed three times.
//
// The two numbers that matter, and neither is "detail went down":
//   EDGE KEPT   - the step across a real silhouette must survive. A blur fails this.
//   NO GRID     - no tile size may be uniformly constant. A mosaic fails this.
#include "ShaderSources.h"
#include "HlslSources.h"
#include <cmath>
#include <cstdio>
#include <cstring>
#include <string>
#include <vector>
using namespace BsiShaders;

struct Img { int w, h; std::vector<float> p; };
static const int W = 96, H = 96;

float hash01(int x, int y) { unsigned h = unsigned(x) * 374761393u + unsigned(y) * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return float((h ^ (h >> 16)) & 0xFFFFFF) / float(0xFFFFFF); }

// Noise-rich texture: the thing a potato renderer does not have.
Img texturedFrame() {
    Img i{W, H, std::vector<float>(W * H * 3)};
    for (int y = 0; y < H; ++y) for (int x = 0; x < W; ++x) {
        float v = hash01(x, y), w = hash01(x + 977, y + 13);
        float *o = &i.p[(y * W + x) * 3]; o[0] = .35f + v * .3f; o[1] = .3f + v * .25f + w * .1f; o[2] = .3f + w * .25f;
    }
    return i;
}
// A hard silhouette on a flat background with noise on both sides: the case a blur
// destroys and a bilateral must not.
Img edgedFrame() {
    Img i = texturedFrame();
    for (int y = 0; y < H; ++y) for (int x = 0; x < W; ++x) {
        float *o = &i.p[(y * W + x) * 3];
        if (x < W / 2) { o[0] = .12f + o[0] * .05f; o[1] = .10f + o[1] * .05f; o[2] = .09f + o[2] * .05f; }
        else { o[0] = .82f + o[0] * .05f; o[1] = .80f + o[1] * .05f; o[2] = .78f + o[2] * .05f; }
    }
    return i;
}
void px(const Img &i, float u, float v, float *out) {
    int x = (int)(u * i.w), y = (int)(v * i.h);
    x = x < 0 ? 0 : x >= i.w ? i.w - 1 : x; y = y < 0 ? 0 : y >= i.h ? i.h - 1 : y;
    const float *o = &i.p[(y * i.w + x) * 3]; out[0] = o[0]; out[1] = o[1]; out[2] = o[2];
}
double energy(const Img &i) {
    double t = 0;
    for (int y = 1; y < i.h; ++y) for (int x = 1; x < i.w; ++x) for (int k = 0; k < 3; ++k) {
        const float *a = &i.p[(y * i.w + x) * 3];
        t += std::abs(a[k] - a[k - 3]) + std::abs(a[k] - a[k - i.w * 3]);
    }
    return t;
}
// Mean luminance step between the two columns either side of a vertical silhouette.
double edgeStep(const Img &i, int column) {
    double t = 0;
    for (int y = 1; y < i.h - 1; ++y) {
        const float *l = &i.p[(y * i.w + column - 1) * 3];
        const float *r = &i.p[(y * i.w + column) * 3];
        double lm = (l[0] + l[1] + l[2]) / 3., rm = (r[0] + r[1] + r[2]) / 3.;
        t += std::abs(rm - lm);
    }
    return t / (i.h - 2);
}
// Fraction of tiles that are perfectly uniform. A mosaic makes this 1.0 for its own
// edge; the shipped look must NOT do that at any tile size, which is the property the
// user means by "not pixelated".
double uniformTileFraction(const Img &i, int block) {
    int flat = 0, total = 0;
    for (int by = 0; by + block <= i.h; by += block) for (int bx = 0; bx + block <= i.w; bx += block) {
        bool same = true;
        const float *first = &i.p[((by + block / 2) * i.w + bx + block / 2) * 3];
        for (int y = by; y < by + block && same; ++y) for (int x = bx; x < bx + block && same; ++x) {
            const float *at = &i.p[(y * i.w + x) * 3];
            for (int k = 0; k < 3; ++k) if (std::abs(at[k] - first[k]) > 1e-6f) { same = false; break; }
        }
        if (same) ++flat;
        ++total;
    }
    return total ? double(flat) / total : 0.;
}
// "Not pixelated" cannot be checked by looking for perfectly UNIFORM tiles: a
// block pass that samples one point per block gives every block a single colour
// only if the frame is flat inside it, which noisy texture never is. A 4-px
// mosaic therefore scored 0% uniform tiles and passed. What a block grid actually
// produces is a DISCONTINUITY at every block boundary that is absent inside the
// block, so measure that ratio instead: the mean step across boundaries divided
// by the mean step inside. A mosaic is >> 1 at its own block size; a bilateral,
// which has no period at all, stays near 1.
double blockSeamRatio(const Img &i, int block) {
    if (block < 2) return 0.;
    double seam = 0, inside = 0; long seamN = 0, insideN = 0;
    for (int y = 0; y < i.h; ++y) for (int x = 1; x < i.w; ++x) {
        double step = 0;
        for (int k = 0; k < 3; ++k)
            step += std::abs(i.p[(y * i.w + x) * 3 + k] - i.p[(y * i.w + x - 1) * 3 + k]) / 3.;
        if (x % block == 0) { seam += step; ++seamN; } else { inside += step; ++insideN; }
    }
    if (!seamN || !insideN || inside <= 1e-9) return 0.;
    return (seam / seamN) / (inside / insideN);
}

int distinct(const Img &i) {
    std::vector<int> seen;
    for (std::size_t n = 0; n < i.p.size(); n += 3) {
        const int q = (int)(i.p[n] * 255 + .5f) * 65536 + (int)(i.p[n + 1] * 255 + .5f) * 256 + (int)(i.p[n + 2] * 255 + .5f);
        bool f = false; for (int v : seen) if (v == q) { f = true; break; }
        if (!f) seen.push_back(q);
    }
    return (int)seen.size();
}
// Faithful port of the shipped GLSL. Kept mechanically close to the shader so the
// port cannot quietly measure something the GPU does not compute.
Img potato(const Img &src, float coarse, float crush, float dither, float grain) {
    Img out = src;
    const float tx = 1.f / src.w, ty = 1.f / src.h;
    for (int y = 0; y < src.h; ++y) for (int x = 0; x < src.w; ++x) {
        const float u = (x + .5f) * tx, v = (y + .5f) * ty;
        float c[3]; px(src, u, v, c);
        if (coarse > 0.f || crush > 0.f || dither > 0.f || grain > 0.f) {
            if (coarse > 0.f) {
                // Must match ShaderSources.h exactly: stride grows 2 -> 4 px and the
                // colour tolerance widens with strength. A wider stride is what stops
                // this pass reading as a mere blur (measured: 7.32 -> 4.37 against the
                // DLL's own +3.0 LOD result on a real frame).
                const float sigma = .012f + (.102f - .012f) * coarse;
                const float stride = 2.f + 2.f * coarse;
                float acc[3] = {0, 0, 0}, wsum = 0;
                for (int dy = -1; dy <= 1; ++dy) for (int dx = -1; dx <= 1; ++dx) {
                    float t[3];
                    px(src, u + float(dx) * stride * tx, v + float(dy) * stride * ty, t);
                    const float d = ((t[0] - c[0]) * (t[0] - c[0]) + (t[1] - c[1]) * (t[1] - c[1]) + (t[2] - c[2]) * (t[2] - c[2]));
                    const float w = std::exp(-d / sigma - float(dx * dx + dy * dy) * .20f);
                    for (int k = 0; k < 3; ++k) acc[k] += t[k] * w;
                    wsum += w;
                }
                for (int k = 0; k < 3; ++k) c[k] = acc[k] / wsum;
            }
            const float cx = float(x), cy = float(y);
            if (crush > 0.f) {
                const float levels = std::pow(2.f, 10.f + (2.f - 10.f) * crush);
                const float steps = levels - 1.f;
                float t[3];
                for (int k = 0; k < 3; ++k) t[k] = (std::min)(1.f, (std::max)(0.f, c[k]));
                if (dither > 0.f) for (int k = 0; k < 3; ++k) {
                    float b = std::fmod(std::floor(cx * .5f) * .5f + std::floor(cy) * std::floor(cy) * .75f, 1.f);
                    t[k] = (std::min)(1.f, (std::max)(0.f, t[k] + ((b - .5f) * dither) / steps));
                }
                for (int k = 0; k < 3; ++k) c[k] = std::floor(t[k] * steps + .5f) / steps;
            }
            if (grain > 0.f) {
                const float n = std::fmod(std::sin(cx * 12.9898f + cy * 78.233f) * 43758.547f, 1.f);
                for (int k = 0; k < 3; ++k) c[k] += (n - .5f) * 2.f * grain * .09f;
            }
            for (int k = 0; k < 3; ++k) c[k] = (std::min)(1.f, (std::max)(0.f, c[k]));
        }
        float *o = &out.p[(y * src.w + x) * 3]; o[0] = c[0]; o[1] = c[1]; o[2] = c[2];
    }
    return out;
}
int main() {
    // ---- the shader source itself, not just this port ------------------------
    const std::string body(effectBody);
    // "radius" is deliberately NOT in this list any more. It is the bilateral's
    // tap stride, and it always was the wrong thing to grep for: the mosaics were
    // made by flooring the sample coordinate, not by a variable called radius. The
    // names below are the block-grid helpers, and the block-seam test measures the
    // real property directly instead of trusting a name.
    for (const char *gone : {"potatoEdge", "potatoCell", "boxp"})
        if (body.find(gone) != std::string::npos) {
            std::printf("FAIL: '%s' is back — that is a block/mosaic pass, which was rejected\n", gone);
            return 1;
        }
    // The flattening must be a bilateral (colour-weighted) and not a plain average:
    // a uniform blur has no exp() of the colour distance and destroys edges.
    if (body.find("float w=exp(-dist/sigma-float(dx*dx+dy*dy)*.20)") == std::string::npos) {
        std::printf("FAIL: the flattening pass is not colour-weighted (unweighted average = blur)\n");
        return 20;
    }
    if (fragmentSource(false, false).find("uniform float weights[14]") == std::string::npos) {
        std::printf("FAIL: the declared uniform array is narrower than the controls\n");
        return 3;
    }
    std::string hlsl = hlslFragmentSource();
    for (const char *needed : {"#define gl_FragCoord position", "float fract(float x)"})
        if (hlsl.find(needed) == std::string::npos) { std::printf("FAIL: HLSL translation missing %s\n", needed); return 16; }

    const Img tex = texturedFrame();
    if (potato(tex, 0, 0, 0, 0).p != tex.p) { std::printf("FAIL: neutral is not byte-identical\n"); return 4; }

    // ---- 1. texture goes away ------------------------------------------------
    std::vector<double> detail;
    for (float pct : {0.f, .25f, .5f, .75f, 1.f}) detail.push_back(energy(potato(tex, pct, 0, 0, 0)));
    for (std::size_t i = 1; i < detail.size(); ++i)
        if (detail[i] >= detail[i - 1]) { std::printf("FAIL: detail did not fall at step %zu\n", i); return 5; }
    // Threshold is evidence, not a guess: a 3x3 bilateral at +-2 px with this sigma
    // removes roughly half of the high-frequency energy on noise, and that is enough
    // to make surfaces read as flat. Demanding more would force a wider tap spacing,
    // which is what made earlier versions look smeared instead of flat.
    if (detail[4] > detail[0] * .55) {
        std::printf("FAIL: texture barely flattened (%.0f -> %.0f, expected at least 45%% less)\n",
                    detail[0], detail[4]);
        return 6;
    }

    // ---- 2. edges survive (the property every previous version failed) -------
    const Img edge = edgedFrame();
    const double before = edgeStep(edge, W / 2);
    const double after = edgeStep(potato(edge, .8f, 0, 0, 0), W / 2);
    if (after < before * .80) {
        std::printf("FAIL: the silhouette softened from %.3f to %.3f — that is a blur, not potato\n", before, after);
        return 21;
    }
    // ...and a plain box average over the same taps MUST fail the same check, or the
    // test is not measuring edge preservation at all.
    {
        Img flat = edge;
        const float tx = 1.f / edge.w, ty = 1.f / edge.h;
        for (int y = 0; y < edge.h; ++y) for (int x = 0; x < edge.w; ++x) {
            float acc[3] = {0, 0, 0};
            for (int dy = -1; dy <= 1; ++dy) for (int dx = -1; dx <= 1; ++dx) {
                float t[3];
                px(edge, (x + .5f) * tx + float(dx) * 2.f * tx, (y + .5f) * ty + float(dy) * 2.f * ty, t);
                for (int k = 0; k < 3; ++k) acc[k] += t[k] / 9.f;
            }
            float *o = &flat.p[(y * edge.w + x) * 3];
            for (int k = 0; k < 3; ++k) o[k] = acc[k];
        }
        if (edgeStep(flat, W / 2) >= before * .80) {
            std::printf("FAIL: an unweighted average also kept the edge — the test proves nothing\n");
            return 22;
        }
    }

    // ---- 2b. NOT TESTED HERE: "is this a blur controller?" ------------------
    // Two versions were tried against this and both PASSED, so neither is kept:
    //   * 8x8 cell spread      - both versions flatten a cell; both average.
    //   * gradient energy vs strength - both end at the same value at 100%.
    // A test that passes for the rejected version is worse than no test: it looks
    // like proof. The difference is in WHERE each version puts the reduction, and
    // on a 96-px synthetic noise frame that difference is inside the file already.
    // The real measurement lives in potato-analysis/same_or_not.py, which compares
    // against the DLL's own +3.0 LOD result on a real gameplay frame and reports
    // mean absolute error: fixed +-2 px 7.32, growing +-4 px 4.37.

    // ---- 3. no block grid (what "pixelated" means) ---------------------------
    const Img shipped = potato(tex, .80f, .20f, 0.f, 0.f);
    for (int block : {2, 3, 4, 5, 6, 8, 12, 16}) {
        const double share = uniformTileFraction(shipped, block);
        if (share > .5) {
            std::printf("FAIL: %d-px tiles are %.0f%% uniformly flat — the screen is pixelated again\n",
                        block, share * 100);
            return 23;
        }
        // The uniform-tile check above does NOT catch a mosaic that samples one
        // point per block on textured input: every block then holds one colour but
        // no block is uniform, so it reads 0% flat. This is the check that does.
        // Measured: the shipped look stays at 0.95-1.00 across every block size
        // (it has no period, so a boundary is no different from an interior step).
        // A 4-px one-point-per-block mosaic measures 1.40. The threshold sits in
        // that gap rather than next to either edge.
        const double ratio = blockSeamRatio(shipped, block);
        if (ratio > 1.15) {
            std::printf("FAIL: a %d-px block seam is %.2fx the inside step — that is a block grid\n",
                        block, ratio);
            return 24;
        }
    }

    // ---- 4. the other three passes still behave -----------------------------
    std::vector<int> levels;
    for (float pct : {0.f, .25f, .5f, .75f, 1.f}) levels.push_back(distinct(potato(tex, 0, pct, 0, 0)));
    // Crush now starts at 10 bits instead of 8. Ten bits is already invisible on a
    // 96-px noise frame (all 9216 pixels stay distinct), so the first steps legitimately
    // change nothing; monotonicity is therefore required from the point where it bites,
    // and only the LAST step has to fall below the first.
    for (std::size_t i = 2; i < levels.size(); ++i)
        if (levels[i] > levels[i - 1]) {
            std::printf("FAIL: colour crush went UP at step %zu (%d -> %d)\n", i, levels[i - 1], levels[i]);
            return 9;
        }
    if (!(levels[4] < levels[0])) { std::printf("FAIL: colour crush did nothing\n"); return 14; }
    const Img g1 = potato(tex, 0, 0, 0, .8f), g2 = potato(tex, 0, 0, 0, .8f);
    if (g1.p != g2.p) { std::printf("FAIL: grain is not deterministic\n"); return 11; }
    if (g1.p == tex.p) { std::printf("FAIL: grain did nothing\n"); return 12; }

    std::printf("PASS: neutral byte-identical; texture energy falls %.0f -> %.0f (texture removed); "
                "silhouette step kept %.3f -> %.3f (an unweighted average fails this); "
                "no tile size is uniformly flat and no block seam stands out (not pixelated); "
                "colour crush %d -> %d colours; "
                "grain deterministic\n",
                detail[0], detail[4], before, after, levels[0], levels[4]);
    std::printf("LIMIT: a port of the GLSL block on synthetic frames, not the GPU path; the real "
                "shader compiles and runs in the CI GL/Vulkan/D3D pixel tests\n");
    return 0;
}
