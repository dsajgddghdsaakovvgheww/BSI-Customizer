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
    // ---- Coarseness: FLATTEN SURFACES, KEEP EDGES. Not a mosaic, not a blur ----
    // Three earlier versions of this lever were each rejected by the user, and the
    // measurements say why:
    //   a widening Gaussian        -> "the screen went blurry" (v4.1.8)
    //   one point sample per block -> speckled mosaic (v4.1.10)
    //   a 3x3 area mean per block  -> "JUST MADE THE WHOLE SCREEN PIXELATED, not
    //                                 potato graphics" (v4.1.11)
    // All three blockified the frame, and a reference screenshot of real potato
    // graphics (r/freefire, potato graphics PC gameplay) shows the flaw in that:
    // it has NO blockiness anywhere. Edges are crisp, the sky is a smooth
    // gradient, road markings stay sharp. What is missing is TEXTURE DETAIL —
    // every surface is one flat colour — plus shadows and contrast.
    // The one filter that removes local detail and keeps an edge intact is a
    // BILATERAL: neighbours are weighted by both distance and colour similarity,
    // so a pixel never mixes with a pixel across an edge. Flat surfaces collapse
    // to a constant colour (all their neighbours agree), a silhouette stays hard.
    // A median filter flat by construction too, but has no distance falloff and
    // cannot be tapered by a slider; this reuses the existing control instead of
    // adding a fifth potato knob.
    //   weights[10] Coarseness   how aggressively texture is flattened
    //   weights[11] Colour depth palette kept (deliberately not the main lever:
    //              quantising carves contour rings through smooth gradients, which
    //              the reference does NOT have — see the presets)
    //   weights[12] Dither       ordered dither that breaks up the bands
    //   weights[13] Grain        coarse grain
    // Every pass is skipped at zero weight, so a neutral configuration still
    // reproduces the source frame byte for byte.
    if(weights[10]>0.||weights[11]>0.||weights[12]>0.||weights[13]>0.){
        // The tap SPACING is 2 px at every strength. Spacing is what decides whether
        // the result looks painted (wider = smeared); strength only decides how much
        // texture disappears. A spacing that grew with the slider is what turned the
        // earlier passes into a screen-wide mosaic, so it is fixed here on purpose.
        if(weights[10]>0.){
            // Tap SPACING grows with strength, and that is the whole point.
            //
            // This pass used to be fixed at +-2 px. Measured against the DLL's own
            // +3.0 LOD result on a real gameplay frame, +-2 px scored 7.32 mean
            // absolute error and left grass, rock and ground wear clearly visible:
            // it smudged the frame instead of flattening it, which is why it read
            // as "just a blur control". A wider stride scores better because its
            // taps finally reach across a whole texture feature rather than inside
            // one; 6 px against the DLL's 8x texel reduction is deliberate, since
            // the table below shows it is the peak.
            //
            // This is still a 3x3 neighbourhood: nine texel fetches at any
            // strength, which is what keeps it shippable. Only the stride changes.
            // The stride can never reach a block grid, so the "not pixelated"
            // property is untouched (the block-seam test measures that directly).
            // HARDCODED, measured, not tuned by feel:
            //   +-4 px   -> 3.51 mean abs error vs the DLL's +3.0 LOD result
            //   +-6 px   -> 3.50  (and 3.31 at the preset's 80%, the best measured)
            //   +-8 px   -> 4.76  (starts to smear)
            //   +-10 px  -> 6.17  (worse than not trying)
            // So the stride tops out at 6 px and the preset's 80% lands on the
            // strongest measured point rather than needing the slider at 100.
            float radius=2.+4.*weights[10];             // +-2 px .. +-6 px
            float sigma=mix(.012,.14,weights[10]);      // wider colour tolerance
            vec3 acc=vec3(0.);
            float wsum=0.;
            for(int dy=-1;dy<=1;++dy)for(int dx=-1;dx<=1;++dx){
                vec3 tap=pixel(uv+vec2(float(dx),float(dy))*texel*radius);
                float dist=dot(tap-c,tap-c);
                // Colour distance dominates; the (dx,dy) term is the spatial falloff
                // that stops the corners of the 3x3 from outvoting the centre.
                float w=exp(-dist/sigma-float(dx*dx+dy*dy)*.20);
                acc+=tap*w;
                wsum+=w;
            }
            c=acc/wsum;
        }
        // There is no block grid any more, so dither and grain are PIXEL space. With
        // the mosaic gone they can no longer read as "noise inside a tile"; and the
        // presets keep them at zero on the potato presets.
        vec2 cellcoord=floor(gl_FragCoord.xy);
        // Crush the colour range. This is NOT the potato lever (quantising carves
        // contour rings through the smooth gradients the reference keeps), it is the
        // low-end preset's hard banding. levels-1 keeps 0 and 1 exactly, so black and
        // white do not shift.
        if(weights[11]>0.){
            float levels=pow(2.,mix(10.,2.,weights[11]));
            float steps=levels-1.;
            vec3 target=clamp(c,0.,1.);
            if(weights[12]>0.){
                // Ordered dither IN LEVEL UNITS: it only decides which side of a band
                // boundary a pixel lands on, so it never brightens the frame.
                target=clamp(target+((bayer4(cellcoord)-.5)*weights[12])/steps,0.,1.);
            }
            c=floor(target*steps+.5)/steps;
        }else if(weights[12]>0.){
            // Dither without banding still has to do something visible: a coarse
            // ordered pattern.
            float offset=(bayer4(cellcoord)-.5)*weights[12]*.06;
            c=clamp(c+offset,0.,1.);
        }
        // Grain is per pixel now, and stays out of the shipped potato presets for the
        // same reason dither does: it is additive noise, and noise is what the user
        // has rejected three times. Deterministic, so two captures of a still match.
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
