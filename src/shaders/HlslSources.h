#pragma once
#include "Parameters.h"
#include "ShaderSources.h"
#include <string>

namespace BsiShaders {
inline std::string hlslVertexSource(){
    return "float4 main(uint id:SV_VertexID):SV_Position{float2 p=float2((id<<1)&2,id&2);return float4(p*2.-1.,0.,1.);}";
}
inline std::string hlslFragmentSource(){
    std::string body=effectBody;
    const auto replace=[&](const std::string &from,const std::string &to){
        for(std::size_t i=0;(i=body.find(from,i))!=std::string::npos;i+=to.size())body.replace(i,from.size(),to);
    };
    // HLSL constant-buffer arrays have different packing from GLSL push
    // constants. Explicit packed float4s preserve the same wire data: four
    // float4s hold the fourteen effect weights, and the texel pair rides the last
    // float4's zw so no weight index can ever alias it.
    for(std::size_t i=0;i<14;++i)replace("weights["+std::to_string(i)+"]","packed["+std::to_string(i/4)+"]["+std::to_string(i%4)+"]");
    replace("void main()","float4 main(float4 position:SV_Position):SV_Target");
    replace("OUTPUT=","return ");
    replace("vec3(luminance(c))","float3(luminance(c),luminance(c),luminance(c))");
    for(const std::string scalar:{"0.","1.","2.",".65"}){
        replace("vec3("+scalar+")","float3("+scalar+","+scalar+","+scalar+")");
        replace("vec2("+scalar+")","float2("+scalar+","+scalar+")");
    }
    return std::string("Texture2D frame:register(t0);SamplerState sourceSampler:register(s0);\n"
        "cbuffer Parameters:register(b0){float4 packed[4];};\n"
        "#define texel packed[3].zw\n#define uv (position.xy*texel)\n"
        // The potato passes need the pixel coordinate for ordered dither and grain.
        // HLSL has no gl_FragCoord, so map it onto the pixel-shader input. `fract` is
        // also GLSL-only; `pow`, `floor`, `sin`, `dot` and `clamp` exist in both, so
        // nothing else needs translating — redefining a builtin like `exp2` here would
        // be a redefinition error in HLSL.
        "#define gl_FragCoord position\n"
        // HLSL has no `fract`; the shared body uses it for the ordered-dither and
        // grain hashes. (The first version of this shim mapped gl_FragCoord but not
        // fract, and the WARP tests caught it: X3004 undeclared identifier 'fract'.)
        "float fract(float x){return x-floor(x);}\n"
        "#define vec2 float2\n#define vec3 float3\n#define vec4 float4\n#define mix lerp\n"
        "#define SAMPLE(t,p) t.Sample(sourceSampler,p)\n")+body;
}
} // namespace BsiShaders
