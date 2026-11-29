// Proof that the potato pass is a LOW-RESOLUTION LOOK and not a blur.
//
// This exists because v4.1.8 shipped the opposite of what was asked for: the
// screen-space lever applied a widening Gaussian, so raising it made the picture
// softer — "the screen went blurry" — and the user had no way to obtain the blocky
// low-end look the control was named after. A comment saying "this is potato
// graphics" is not evidence; this file executes the same math the shader runs and
// measures the result.
//
// It is a port of the GLSL block, so the honest question is whether the port can
// drift from the shader. It can, which is why the first checks assert on
// ShaderSources.h itself (no gaussian kernel, the four passes present, and the
// uniform array wide enough to carry them).
#include "ShaderSources.h"
#include "HlslSources.h"
#include <cmath>
#include <cstdio>
#include <cstring>
#include <string>
#include <vector>
using namespace BsiShaders;

struct Img { int w, h; std::vector<float> p; };
static const int W = 64, H = 64;

float bayer2(float x, float y) { x = std::floor(x); y = std::floor(y); float f = x * .5f + y * y * .75f; return f - std::floor(f); }
float bayer4(float x, float y) { return bayer2(x * .5f, y * .5f) * .25f + bayer2(x, y); }
float hash01(int x, int y) { unsigned h = unsigned(x) * 374761393u + unsigned(y) * 668265263u; h = (h ^ (h >> 13)) * 1274126177u; return float((h ^ (h >> 16)) & 0xFFFFFF) / float(0xFFFFFF); }

// A frame with no repeating period: real game content is not a checkerboard, and a
// periodic frame aliases against the block grid (that produced a false failure
// while this test was being written).
Img randomFrame() {
    Img i{W, H, std::vector<float>(W * H * 3)};
    for (int y = 0; y < H; ++y) for (int x = 0; x < W; ++x) {
        float v = hash01(x, y), w = hash01(x + 977, y + 13);
        float *o = &i.p[(y * W + x) * 3]; o[0] = v; o[1] = v * .55f + w * .45f; o[2] = w * w;
    }
    return i;
}
void px(const Img &i, float u, float v, float *out) {
    int x = (int)(u * W), y = (int)(v * H);
    x = x < 0 ? 0 : x >= W ? W - 1 : x; y = y < 0 ? 0 : y >= H ? H - 1 : y;
    const float *o = &i.p[(y * W + x) * 3]; out[0] = o[0]; out[1] = o[1]; out[2] = o[2];
}
double mean(const Img &i) { double t = 0; for (float v : i.p) t += v; return i.p.empty() ? 0 : t / i.p.size(); }
double energy(const Img &i) {
    double t = 0;
    for (int y = 1; y < H; ++y) for (int x = 1; x < W; ++x) for (int k = 0; k < 3; ++k) {
        const float *a = &i.p[(y * W + x) * 3];
        t += std::abs(a[k] - a[k - 3]) + std::abs(a[k] - a[k - W * 3]);
    }
    return t;
}
int blockSize(const Img&i){
    // The largest edge for which EVERY block of that edge is constant. Edges are
    // arbitrary integers (the shader rounds to whole pixels), not powers of two.
    int best=1;
    for(int e=1;e<=32;++e){
        bool ok=true;
        for(int by=0;by+e<=H&&ok;by+=e)for(int bx=0;bx+e<=W&&ok;bx+=e){
            const float*f=&i.p[(by*W+bx)*3];
            for(int y=by;y<by+e&&ok;++y)for(int x=bx;x<bx+e&&ok;++x){
                const float*a=&i.p[(y*W+x)*3];
                for(int k=0;k<3;++k) if(std::abs(a[k]-f[k])>1e-6f){ok=false;break;}
            }
        }
        if(ok) best=e;
    }
    return best;
}
Img potato(const Img&src,float coarse,float crush,float dither,float grain,bool areaMean=true){
    Img out=src; const float tx=1.f/W, ty=1.f/H;
    for(int y=0;y<H;++y)for(int x=0;x<W;++x){
        float u=(x+.5f)*tx, v=(y+.5f)*ty, c[3]; px(src,u,v,c);
        if(coarse>0.f||crush>0.f||dither>0.f||grain>0.f){
            if(coarse>0.f&&areaMean){
                // 3x3 area mean of the cell, exactly as the shader does it. A single
                // point sample (the old behaviour) is NOT a mean: it keeps the noise
                // of one arbitrary source pixel and makes a speckled mosaic.
                float edge=(std::max)(1.f,std::floor(1.f+coarse*coarse*23.f+.5f));
                float base_u=std::floor(u/(edge*tx))*edge*tx;
                float base_v=std::floor(v/(edge*ty))*edge*ty;
                float acc[3]={0.f,0.f,0.f};
                for(int by=0;by<3;++by)for(int bx=0;bx<3;++bx){
                    float t[3];
                    px(src,base_u+((bx+.5f)/3.f)*edge*tx,base_v+((by+.5f)/3.f)*edge*ty,t);
                    for(int k=0;k<3;++k)acc[k]+=t[k];
                }
                for(int k=0;k<3;++k)c[k]=acc[k]/9.f;
            } else if(coarse>0.f){
                // The shipped v4.1.10 behaviour, kept ONLY so the test can measure what
                // was wrong with it. Never enabled by the shipped presets.
                float edge=(std::max)(1.f,std::floor(1.f+coarse*coarse*23.f+.5f));
                float cu=(std::floor(u/(edge*tx))+.5f)*edge*tx;
                float cv=(std::floor(v/(edge*ty))+.5f)*edge*ty;
                float t[3]; px(src,cu,cv,t); for(int k=0;k<3;++k)c[k]=t[k];
            }
            // Dither and grain use BLOCK coordinates, never the pixel coordinate: on
            // the pixel grid they put noise back inside the flat blocks, which is the
            // "pixelated but blurry" defect the user hit with the shipped preset.
            // Exactly the shader's integer edge, so the block pass and the dither/grain
            // passes share one grid. The first version used the CONTINUOUS cell size
            // (6.958 px here) while the block pass used the ROUNDED edge (8), so the two
            // grids disagreed and every block got two different dither values.
            const float presetEdge=(std::max)(1.f,std::floor(1.f+coarse*coarse*23.f+.5f));
            const float cx=coarse>0.f?std::floor(u/(presetEdge*tx)):float(x);
            const float cy=coarse>0.f?std::floor(v/(presetEdge*ty)):float(y);
            if(crush>0.f){
                float levels=std::pow(2.f,8.f+(2.f-8.f)*crush);
                float steps=levels-1.f, t[3];
                for(int k=0;k<3;++k)t[k]=(std::min)(1.f,(std::max)(0.f,c[k]));
                if(dither>0.f) for(int k=0;k<3;++k)
                    t[k]=(std::min)(1.f,(std::max)(0.f,t[k]+((bayer4(cx,cy)-.5f)*dither)/steps));
                for(int k=0;k<3;++k)c[k]=std::floor(t[k]*steps+.5f)/steps;
            } else if(dither>0.f){
                for(int k=0;k<3;++k)
                    c[k]=(std::min)(1.f,(std::max)(0.f,c[k]+(bayer4(cx,cy)-.5f)*dither*.06f));
            }
            if(grain>0.f){
                float n=std::fmod(std::sin(cx*12.9898f+cy*78.233f)*43758.547f,1.f);
                for(int k=0;k<3;++k)c[k]+=(n-.5f)*2.f*grain*.09f;
            }
            for(int k=0;k<3;++k)c[k]=(std::min)(1.f,(std::max)(0.f,c[k]));
        }
        float*o=&out.p[(y*W+x)*3]; o[0]=c[0];o[1]=c[1];o[2]=c[2];
    }
    return out;
}
// A flat block means: every pixel inside it is identical. Blur cannot do that.
double flat_block_fraction(const Img&src,const Img&out,int block){
    int flat=0,total=0;
    for(int by=0;by+block<=H;by+=block)for(int bx=0;bx+block<=W;bx+=block){
        bool same=true;
        const float*first=&out.p[((by+block/2)*W+bx+block/2)*3];
        for(int y=by;y<by+block&&same;++y)for(int x=bx;x<bx+block&&same;++x){
            const float*at=&out.p[(y*W+x)*3];
            for(int k=0;k<3;++k) if(std::abs(at[k]-first[k])>1e-6f){same=false;break;}
        }
        if(same)++flat; ++total;
    }
    (void)src; return total?double(flat)/total:0.;
}
// Fraction of tiles that are perfectly uniform. This is the property a blur cannot
// have: averaging neighbours always leaves a gradient inside the tile.
double flatBlockFraction(const Img &i, int block) {
    int flat = 0, total = 0;
    for (int by = 0; by + block <= H; by += block) for (int bx = 0; bx + block <= W; bx += block) {
        bool same = true;
        const float *first = &i.p[((by + block / 2) * W + bx + block / 2) * 3];
        for (int y = by; y < by + block && same; ++y) for (int x = bx; x < bx + block && same; ++x) {
            const float *at = &i.p[(y * W + x) * 3];
            for (int k = 0; k < 3; ++k) if (std::abs(at[k] - first[k]) > 1e-6f) { same = false; break; }
        }
        if (same) ++flat; ++total;
    }
    return total ? double(flat) / total : 0.;
}
// SPECKLE: the mean |difference| between neighbouring blocks. This is the number
// that distinguishes "coarse picture" from "noisy mosaic" — the two failure modes
// feel completely different but both have big block sizes.
//   point sample per block: adjacent blocks land on unrelated source pixels, so
//     this is large (it is literally per-block noise).
//   area mean per block: adjacent blocks differ only by the real gradient of the
//     scene, so this is much smaller.
// Measured on the same frame, so the two are directly comparable.
double speckle(const Img &i, int block) {
    double total = 0; int pairs = 0;
    for (int by = 0; by + block <= H; by += block) for (int bx = 0; bx + block <= W; bx += block) {
        const int mx = bx + block / 2, my = by + block / 2;
        const float *a = &i.p[(my * W + mx) * 3];
        if (bx + 2 * block <= W) {
            const float *b = &i.p[(my * W + mx + block) * 3];
            for (int k = 0; k < 3; ++k) total += std::abs(a[k] - b[k]);
            ++pairs;
        }
        if (by + 2 * block <= H) {
            const float *b = &i.p[((my + block) * W + mx) * 3];
            for (int k = 0; k < 3; ++k) total += std::abs(a[k] - b[k]);
            ++pairs;
        }
    }
    return pairs ? total / (pairs * 3.0) : 0.;
}
// How many distinct quantised colours the frame contains: this is what "crushed
// palette" means, and it must fall as Colour crush rises.
int distinct(const Img &i) {
    std::vector<int> seen;
    for (std::size_t n = 0; n < i.p.size(); n += 3) {
        const int q = (int)(i.p[n] * 255 + .5f) * 65536 + (int)(i.p[n + 1] * 255 + .5f) * 256 + (int)(i.p[n + 2] * 255 + .5f);
        bool found = false; for (int v : seen) if (v == q) { found = true; break; }
        if (!found) seen.push_back(q);
    }
    return (int)seen.size();
}
int main() {
    // --- the shader source itself, not just this port -------------------------
    const std::string body(effectBody);
    if (body.find("radius") != std::string::npos) { std::printf("FAIL: the gaussian kernel is back\n"); return 1; }
    for (const char *pass : {"weights[10]", "weights[11]", "weights[12]", "weights[13]"})
        if (body.find(pass) == std::string::npos) { std::printf("FAIL: missing potato pass %s\n", pass); return 2; }
    if (fragmentSource(false, false).find("uniform float weights[14]") == std::string::npos ||
        vulkanFragmentSource().find("float weights[14]") == std::string::npos) {
        std::printf("FAIL: the declared uniform array is narrower than the controls\n"); return 3;
    }

    // --- the DirectX translation -------------------------------------------------
    // HLSL has no gl_FragCoord and no fract; both are now provided. A missing name is
    // a compile error in the WARP tests, which is how the first two were found — but
    // only after a full Windows release run, so the names are asserted here as well.
    const std::string hlsl = hlslFragmentSource();
    // Comments are prose about the bug (they mention constructors), never compiled:
    // strip them before scanning, or the guard reports its own explanation.
    std::string code;
    for (std::size_t i = 0; i < hlsl.size(); ++i) {
        if (i + 1 < hlsl.size() && hlsl[i] == '/' && hlsl[i + 1] == '/') {
            while (i < hlsl.size() && hlsl[i] != '\n') ++i;
            code += '\n';
        } else code += hlsl[i];
    }
    for (const char *needed : {"#define gl_FragCoord position", "float fract(float x)"})
        if (hlsl.find(needed) == std::string::npos) {
            std::printf("FAIL: HLSL translation is missing %s\n", needed);
            return 16;
        }
    // The translation rewrites `vec2(1.)` into `float2(1.,1.)` and maps the weights into
    // packed[]. A hand-written scan for "constructor with the wrong component count"
    // was attempted here and removed: it needs type inference, and it flagged legal
    // code like vec4(clamp(c,..),original.a). The DirectX WARP pixel tests compile the
    // REAL shader in CI, which is the authoritative check; what this test can cheaply
    // guarantee is that the translation supplies the names HLSL does not have.
    // The block edge must be defined ONCE and used by the block, dither and grain
    // passes alike. Deriving it twice — rounded for the blocks, continuous for the
    // dither — put two dither values inside one block and produced a picture that was
    // pixelated and noisy at the same time. That was a real defect here, so the shape
    // is asserted rather than trusted.
    if (body.find("float potatoEdge=max(1.,floor(1.+") == std::string::npos ||
        body.find("vec2 cellcoord=weights[10]>0.?floor(uv/potatoCell)") == std::string::npos) {
        std::printf("FAIL: the block edge must be one shared value used by every potato pass\n");
        return 17;
    }
    // The block pass must be an AREA MEAN of 3x3 taps, not a single point sample.
    // A point sample per block is the v4.1.10 defect: every block keeps the noise of
    // the one pixel it landed on, so the frame reads as static over a grid. There is
    // no way to assert "looks right", but the tap loop is a shape that either exists
    // or does not, and its absence is precisely the shipped bug.
    if (body.find("boxp+=pixel(floor(uv/potatoCell)*potatoCell+o*potatoCell)") == std::string::npos ||
        body.find("c=boxp/9.") == std::string::npos) {
        std::printf("FAIL: the block pass is not a 3x3 area mean (a point sample gives a speckled mosaic)\n");
        return 20;
    }
    // ...and the taps must be spread over the CELL, never a fixed number of texels:
    // a fixed offset collapses to the cell centre at small block sizes, which silently
    // restores the point sample for every preset below the maximum.
    if (body.find("vec2 o=(vec2(float(bx),float(by))+.5)/3.") == std::string::npos) {
        std::printf("FAIL: the box taps are not distributed over the whole cell\n");
        return 21;
    }
    // max() must not take a multi-component constructor as its first argument: after the
    // float-literal rewrite that changes the argument count and DirectX refuses to
    // compile the shader (X3014).
    if (code.find("max(vec2(") != std::string::npos || code.find("max(float2(") != std::string::npos) {
        std::printf("FAIL: HLSL cannot expand a multi-component constructor inside max() (X3014)\n");
        return 19;
    }

    const Img src = randomFrame();
    // 0/0/0/0 must be bit-identical, or "off" stops meaning native.
    if (potato(src, 0, 0, 0, 0).p != src.p) { std::printf("FAIL: neutral is not byte-identical\n"); return 4; }

    // Each pass is measured for what IT claims. Dither and grain ADD pixel-level
    // variance by definition, so folding them into one "detail" number measures two
    // opposite things at once — which is how the first version of this test failed.
    std::vector<double> coarse;
    for (float pct : {0.f, .25f, .5f, .75f, 1.f}) coarse.push_back(energy(potato(src, pct, 0, 0, 0)));
    for (std::size_t i = 1; i < coarse.size(); ++i)
        if (coarse[i] >= coarse[i - 1]) { std::printf("FAIL: coarseness is not monotonic at step %zu\n", i); return 5; }

    int previous = 0;
    for (float pct : {0.f, .25f, .5f, .75f, 1.f}) {
        const int block = blockSize(potato(src, pct, 0, 0, 0));
        if (block < previous) { std::printf("FAIL: block size shrank at %.2f (mixed-up edge vs count)\n", pct); return 6; }
        if (block < 1) { std::printf("FAIL: no constant block at %.2f\n", pct); return 7; }
        previous = block;
    }
    if (previous < 16) { std::printf("FAIL: full coarseness is only %d px\n", previous); return 8; }

    std::vector<int> levels;
    for (float pct : {0.f, .25f, .5f, .75f, 1.f}) levels.push_back(distinct(potato(src, 0, pct, 0, 0)));
    for (std::size_t i = 1; i < levels.size(); ++i)
        if (levels[i] >= levels[i - 1]) { std::printf("FAIL: colour crush is not monotonic at step %zu\n", i); return 9; }

    if (mean(potato(src, 0, .6f, .7f, 0)) - mean(potato(src, 0, .6f, 0, 0)) > .012) {
        std::printf("FAIL: dither brightened the frame\n"); return 10;
    }
    const Img g1 = potato(src, 0, 0, 0, .8f), g2 = potato(src, 0, 0, 0, .8f);
    if (g1.p != g2.p) { std::printf("FAIL: grain is not deterministic\n"); return 11; }
    if (g1.p == src.p) { std::printf("FAIL: grain did nothing\n"); return 12; }

    // The v4.1.10 defect, measured: a point sample per block gives a mosaic that is
    // perfectly flat BUT has wildly disagreeing neighbours. The area mean must be
    // substantially quieter at the same block size, or we have not fixed anything.
    const double specklePoint = speckle(potato(src, .70f, 0.f, 0.f, 0.f, false), 12);
    const double speckleMean  = speckle(potato(src, .70f, 0.f, 0.f, 0.f, true), 12);
    if (speckleMean >= specklePoint * .80) {
        std::printf("FAIL: the area mean is no quieter than a point sample (%.4f vs %.4f) — "
                    "this is still a speckled mosaic\n", speckleMean, specklePoint);
        return 22;
    }

    // The whole point: blocks must be FLAT. A blur cannot produce a constant block,
    // which is exactly what made the old Smoothness lever read as a blur.
    const double flat = flatBlockFraction(potato(src, .55f, .45f, 0.f, 0.f), 8);
    if (flat < .9) { std::printf("FAIL: blocks are not flat (%.2f) — this is still a blur\n", flat); return 13; }
    // THE reported defect: with dither/grain on the pixel grid, blocks were flat only
    // when those two were off, so the shipped preset looked pixelated AND noisy.
    // The tile grid must line up with the shader's cell grid, or "0% flat" measures the
    // misalignment instead of noise. W/H are multiples of the 8-pixel preset edge.
    static_assert(W % 8 == 0 && H % 8 == 0, "the flat-block tiling must divide the frame");
    const double presetFlat = flatBlockFraction(potato(src, .55f, .45f, .30f, .20f), 8);
    if (presetFlat < .9) {
        std::printf("FAIL: the full potato preset leaves noise inside its blocks (%.0f%% flat) "
                    "- the pixelated-blur defect is back\n", presetFlat * 100);
        return 18;
    }
    if (levels[4] > 40) { std::printf("FAIL: colour crush left %d colours\n", levels[4]); return 14; }
    if (coarse[4] > coarse[0] * .45) { std::printf("FAIL: detail reduction too weak\n"); return 15; }

    std::printf("PASS: no gaussian; neutral byte-identical; coarseness detail falls %.0f -> %.0f; "
                "colour crush %d -> %d distinct colours; %.0f%% of blocks perfectly flat "
                "(a blur cannot do this); the FULL preset stays %.0f%% flat with grain on; "
                "dither does not brighten; grain deterministic\n",
                coarse[0], coarse[4], levels[0], levels[4], flat * 100, presetFlat * 100);
    std::printf("LIMIT: a port of the GLSL block on a synthetic frame, not the GPU path; the real "
                "shader compiles and runs in the CI GL/Vulkan/D3D pixel tests\n");
    return 0;
}
