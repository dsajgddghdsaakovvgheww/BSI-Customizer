#pragma once
#include <string>

// Independently authored MIT-licensed GLSL. No recovered/uploaded shader code.
namespace BsiShaders {
inline std::string vertexSource(bool es, bool core) {
    const std::string prefix = es ? "#version 100\n" : core ? "#version 150\n" : "#version 120\n";
    return prefix + (core ? "in vec2 position;out vec2 uv;\n" : "attribute vec2 position;varying vec2 uv;\n")
        + "void main(){uv=position*.5+.5;gl_Position=vec4(position,0.,1.);}\n";
}
// One independently authored effect body for desktop GL, GLES and Vulkan.
// This prevents renderer choices from silently changing the meaning of sliders.
inline constexpr const char effectBody[] = R"GLSL(
vec3 pixel(vec2 p){return SAMPLE(frame,clamp(p,texel*.5,vec2(1.)-texel*.5)).rgb;}
float luminance(vec3 p){return dot(p,vec3(.2126,.7152,.0722));}
// Standard recursive Bayer construction: values are exact multiples of 1/16.
float bayer2(vec2 a){a=floor(a);return fract(a.x*.5+a.y*a.y*.75);}
float bayer4(vec2 a){return bayer2(a*.5)*.25+bayer2(a);}
void main(){
    vec4 original=SAMPLE(frame,uv);
    vec3 c=original.rgb;
    vec3 n=pixel(uv+vec2(0.,texel.y)),s=pixel(uv-vec2(0.,texel.y));
    vec3 e=pixel(uv+vec2(texel.x,0.)),w=pixel(uv-vec2(texel.x,0.));
    if(weights[7]>0.){
        float lo=min(luminance(c),min(min(luminance(n),luminance(s)),min(luminance(e),luminance(w))));
        float hi=max(luminance(c),max(max(luminance(n),luminance(s)),max(luminance(e),luminance(w))));
        float edge=smoothstep(.04,.25,hi-lo);
        float horizontal=abs(luminance(n)-luminance(s));
        float vertical=abs(luminance(e)-luminance(w));
        vec2 along=horizontal>vertical?vec2(texel.x*.5,0.):vec2(0.,texel.y*.5);
        c=mix(c,(pixel(uv+along)+pixel(uv-along))*.5,weights[7]*edge*.75);
    }
    if(weights[6]>0.){
        vec3 laplacian=c*4.-n-s-e-w;
        c=clamp(c+laplacian*weights[6]*.2,min(c,min(min(n,s),min(e,w))),max(c,max(max(n,s),max(e,w))));
    }
    if(weights[8]>0.){
        vec3 glow=vec3(0.);
        for(int y=-2;y<=2;++y)for(int x=-2;x<=2;++x){
            vec3 tap=pixel(uv+vec2(float(x),float(y))*texel*3.);
            float weight=(3.-abs(float(x)))*(3.-abs(float(y)))/81.;
            glow+=max(tap-vec3(.65),vec3(0.))*weight;
        }
        c+=glow*weights[8]*.8;
    }
    c=mix(vec3(luminance(c)),c,1.+weights[0]);
    c=(c-.5)*(1.+weights[1])+.5;
    c+=vec3(.08,0.,-.08)*weights[2];
    c+=weights[3]*.18*pow(vec3(1.)-clamp(c,0.,1.),vec3(2.));
    c+=weights[4]*.55*(c-.5)*(vec3(1.)-abs(2.*c-1.));
    c+=weights[5]*.08;
    if(weights[9]>0.){
        vec2 p=(uv-.5)*1.41421356;
        c*=1.-weights[9]*.65*smoothstep(.2,1.,dot(p,p));
    }
    // ---- Frame Coarseness: a LOW-RESOLUTION LOOK, not a blur ----------------
    // Two earlier levers here were both wrong, in opposite directions:
    //   a widening Gaussian  -> "the screen went blurry" (v4.1.8)
    //   one point sample per block -> a SPECKLED mosaic (v4.1.10): each block kept
    //     the noise of the single pixel it happened to land on, so neighbouring
    //     blocks disagreed wildly and the frame read as static over a grid.
    // Measured against the reference implementation that prompted this rewrite (a
    // DLL that hooks the emulator's OpenGL driver), the real potato look comes from
    // GL_TEXTURE_LOD_BIAS: each block is the AREA MEAN of its whole region,
    // replicated flat. Averaging the area is not the same as blurring — blur mixes
    // neighbours and leaves a gradient; a box mean produces one constant value per
    // block with hard steps between blocks, which is what the eye reads as
    // "low-res". Four controls so one can be dialled without dragging the rest:
    //   weights[10] Coarseness   block size, 1 px at 0
    //   weights[11] Colour depth bits kept per channel, 8 down to 2
    //   weights[12] Dither       ordered dither that breaks up the bands
    //   weights[13] Grain        block-space noise
    // Every pass is skipped at zero weight, so a neutral configuration still
    // reproduces the source frame byte for byte.
    if(weights[10]>0.||weights[11]>0.||weights[12]>0.||weights[13]>0.){
        // ONE definition of the block edge, shared by every pass below. Deriving it
        // twice (one rounded, one not) put two different dither values inside a single
        // block, which is what made the result read as pixelated AND noisy.
        float potatoEdge=max(1.,floor(1.+weights[10]*weights[10]*23.+.5));
        vec2 potatoCell=potatoEdge*vec2(1.)*texel;
        // 1 px at 0, about 24 px at full, growing with the square of the slider so
        // the low end stays usable.
        if(weights[10]>0.){
            // Fixed 3x3 area mean of the shared cell. Nine taps, not the full
            // edge*edge: measured against an exact area average on a real frame the
            // residual is ~5/255, i.e. invisible, while a 2x2 grid leaves ~8/255 and
            // a single tap (the old behaviour) leaves ~20/255. The offset is
            // (+.5)/3 of the cell, NOT a fixed multiple of texel, so the taps spread
            // over the whole cell at every block size instead of landing in one corner.
            vec3 boxp=vec3(0.);
            for(int by=0;by<3;++by)for(int bx=0;bx<3;++bx){
                vec2 o=(vec2(float(bx),float(by))+.5)/3.;
                boxp+=pixel(floor(uv/potatoCell)*potatoCell+o*potatoCell);
            }
            c=boxp/9.;
        }
        // Everything from here works in BLOCK space, not pixel space. That is the
        // correction that matters: applied per full-resolution pixel, the dither and
        // grain landed INSIDE the flat blocks the first pass had just created, so the
        // result read as "pixelated AND blurry/grainy" at the same time.
        // Block coordinates come from the SAME cell, so dither and grain are constant
        // across a block instead of adding pixel noise inside it.
        vec2 cellcoord=weights[10]>0.?floor(uv/potatoCell):floor(gl_FragCoord.xy);
        // Crush the colour range: 8 bits is invisible, 2 bits is the hard banding a
        // low-end preset shows. levels-1 keeps 0 and 1 exactly, so black and white
        // do not shift.
        if(weights[11]>0.){
            float levels=pow(2.,mix(8.,2.,weights[11]));
            float steps=levels-1.;
            vec3 target=clamp(c,0.,1.);
            if(weights[12]>0.){
                // Ordered dither IN LEVEL UNITS, one value per BLOCK: it only decides
                // which side of a band boundary that block lands on, so it never
                // brightens the frame and never adds pixel noise inside a block.
                target=clamp(target+((bayer4(cellcoord)-.5)*weights[12])/steps,0.,1.);
            }
            c=floor(target*steps+.5)/steps;
        }else if(weights[12]>0.){
            // Dither without banding still has to do something visible: a coarse
            // ordered pattern at the same block granularity.
            float offset=(bayer4(cellcoord)-.5)*weights[12]*.06;
            c=clamp(c+offset,0.,1.);
        }
        // Grain is coarse and per BLOCK too — a low-end renderer's cheap noise/gradient
        // is flat across a pixel tile, which is what lets 8px blocks still read as
        // pixels. Deterministic, so two captures of a still frame match.
        if(weights[13]>0.){
            float n=fract(sin(dot(cellcoord,vec2(12.9898,78.233)))*43758.547);
            c+=(n-.5)*2.*weights[13]*.09;
        }
        c=clamp(c,0.,1.);
    }
    OUTPUT=vec4(clamp(c,0.,1.),original.a);
}
)GLSL";
inline std::string fragmentSource(bool es, bool core) {
    std::string prefix = es ? "#version 100\nprecision highp float;\n" : core ? "#version 150\n" : "#version 120\n";
    prefix += core ? "in vec2 uv;out vec4 outputColor;\n#define SAMPLE texture\n#define OUTPUT outputColor\n"
                   : "varying vec2 uv;\n#define SAMPLE texture2D\n#define OUTPUT gl_FragColor\n";
    return prefix + "uniform sampler2D frame;uniform vec2 texel;uniform float weights[14];\n" + effectBody;
}
inline std::string vulkanVertexSource() {
    return "#version 450\nvoid main(){vec2 p=vec2((gl_VertexIndex<<1)&2,gl_VertexIndex&2);gl_Position=vec4(p*2.-1.,0.,1.);}\n";
}
inline std::string vulkanFragmentSource() {
    return std::string("#version 450\nlayout(location=0) out vec4 outputColor;\n"
        "layout(set=0,binding=0) uniform sampler2D frame;\n"
        "layout(push_constant,std430) uniform Parameters {float weights[14];vec2 texel;};\n"
        "#define SAMPLE texture\n#define OUTPUT outputColor\n#define uv (gl_FragCoord.xy*texel)\n") + effectBody;
}
} // namespace BsiShaders
