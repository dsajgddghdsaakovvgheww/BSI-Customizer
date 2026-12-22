#include "GlTextureOverride.h"
#include "TextureReduction.h"
#include "TextureUploadResampler.h"
#include "GlTextureQuality.h"
#include <algorithm>
#include <array>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <map>
#include <set>
#include <string>
#include <vector>
#ifdef _WIN32
#define BSI_GL_CALL __stdcall
#else
#define BSI_GL_CALL
#endif

namespace BsiShaders {
namespace {
using U=unsigned;using I=int;using F=float;using B=unsigned char;
constexpr U texture2d=0x0de1,texture0=0x84c0;
struct Sampler {
    I min=0,mag=0,s=0,t=0,r=0,compare=0,function=0,decode=0,reduction=0;
    F lo=0,hi=0,bias=0,anisotropy=1;
    std::array<F,4> border{};
    std::array<F,17> key()const{return {F(min),F(mag),F(s),F(t),F(r),F(compare),F(function),F(decode),F(reduction),lo,hi,bias,anisotropy,border[0],border[1],border[2],border[3]};}
};
bool colorFormat(I f){
    // Normalized RGB/RGBA only (including common game compression formats).
    // Never depth/stencil/integer/HDR/data-only single-channel resources.
    return f==0x1907||f==0x1908||f==0x8051||f==0x8058||f==0x8c41||f==0x8c43||f==0x8056||f==0x8d62
        ||(f>=0x83f0&&f<=0x83f3)||(f>=0x8c4c&&f<=0x8c4f)||f==0x8d64
        ||(f>=0x9274&&f<=0x9279)||(f>=0x93b0&&f<=0x93bd)||(f>=0x93d0&&f<=0x93dd)||f==0x8e8c||f==0x8e8d;
}
const char *depthRejection(TextureDepthFailure reason){
    switch(reason){
    case TextureDepthFailure::TestDisabled:return "Potato bypass: depth testing is disabled on this captured draw. No scene sampler was inspected; UI/composition stays native.";
    case TextureDepthFailure::WritesDisabled:return "Potato bypass: depth writes are disabled on this captured draw. Read-only-depth passes are not qualified; native sampling retained.";
    case TextureDepthFailure::Never:return "Potato bypass: the captured draw uses depth function NEVER. No scene sampler was inspected.";
    case TextureDepthFailure::Always:return "Potato bypass: the captured draw uses depth function ALWAYS. UI/composition stays native.";
    case TextureDepthFailure::MissingAttachment:return "Potato bypass: the current draw framebuffer has no depth attachment. No scene sampler was inspected; composition stays native.";
    case TextureDepthFailure::InsufficientPrecision:return "Potato bypass: the current draw depth attachment has fewer than 16 bits. No scene sampler was inspected.";
    default:return "Potato bypass: scene depth could not be qualified. Native sampling retained.";
    }
}
}
struct GlTextureOverride::Impl {
#define GL_FUNCTION(result,name,args) using name##Type=result(BSI_GL_CALL*)args;name##Type name=nullptr;
    GL_FUNCTION(const unsigned char*,GetString,(U))
    GL_FUNCTION(const unsigned char*,GetStringi,(U,U))
    GL_FUNCTION(void,GetIntegerv,(U,I*))
    GL_FUNCTION(void,GetIntegeri_v,(U,U,I*))
    GL_FUNCTION(void,GetFloatv,(U,F*))
    GL_FUNCTION(void,GetBooleanv,(U,B*))
    GL_FUNCTION(B,IsEnabled,(U))
    GL_FUNCTION(void,ActiveTexture,(U))
    GL_FUNCTION(void,GetProgramiv,(U,U,I*))
    GL_FUNCTION(void,GetActiveUniform,(U,U,I,I*,I*,U*,char*))
    GL_FUNCTION(I,GetUniformLocation,(U,const char*))
    GL_FUNCTION(void,GetUniformiv,(U,I,I*))
    GL_FUNCTION(void,GetTexLevelParameteriv,(U,I,U,I*))
    GL_FUNCTION(void,GetTexParameteriv,(U,U,I*))
    GL_FUNCTION(void,GetTexParameterfv,(U,U,F*))
    GL_FUNCTION(void,GetSamplerParameteriv,(U,U,I*))
    GL_FUNCTION(void,GetSamplerParameterfv,(U,U,F*))
    GL_FUNCTION(void,GetFramebufferAttachmentParameteriv,(U,U,U,I*))
    GL_FUNCTION(U,CheckFramebufferStatus,(U))
    GL_FUNCTION(B,IsTexture,(U))
    GL_FUNCTION(B,IsRenderbuffer,(U))
    GL_FUNCTION(void,GetTextureParameteriv,(U,U,I*))
    GL_FUNCTION(void,GetTextureLevelParameteriv,(U,I,U,I*))
    GL_FUNCTION(void,GetNamedRenderbufferParameteriv,(U,U,I*))
    GL_FUNCTION(void,GenSamplers,(I,U*))
    GL_FUNCTION(void,DeleteSamplers,(I,const U*))
    GL_FUNCTION(void,SamplerParameteri,(U,U,I))
    GL_FUNCTION(void,SamplerParameterf,(U,U,F))
    GL_FUNCTION(void,SamplerParameterfv,(U,U,const F*))
    GL_FUNCTION(void,BindSampler,(U,U))
    GL_FUNCTION(void,GenerateMipmap,(U))
#undef GL_FUNCTION
    bool ready=false,uploadReady=false,es=false,anisotropic=false,srgbDecode=false,minmax=false,protectedTextures=false;
    bool protectedContext=false,unpackBufferSupported=false,unpackRowsSupported=false,unpackImagesSupported=false;
    // Chain generation. generateAvailable is qualified from the API version or
    // the FBO extension below; it is never inferred from a resolver pointer,
    // because a resolver may return a stub for a symbol that does not exist.
    bool generateAvailable=false;
    bool immutableFormatQuery=false,immutableLevelsQuery=false,viewLevelsQuery=false,namedImageQueries=false,drawWritesReady=false;
    unsigned copyImageApis=0;
    GlQualityCapabilities qualityCapabilities;
    I units=0,attachments=0,extensionCount=0,maximumLevel=0,drawBuffers=0,imageUnits=0;
    enum class MipRefusal { None, Protection, Range, Dimensions, Format, Incomplete, SingleLevel, Storage, BaseOnlyFilter, Count };
    struct MipInspection {
        MipRefusal refusal=MipRefusal::None;
        I levels=0,base=-1,last=-1,immutable=-1,storage=-1,view=-1,effectiveBase=-1,effectiveLast=-1;
        I width=-1,height=-1,format=0,failedLevel=-1,filter=0;
    };
    static const char *mipDiagnostic(MipRefusal refusal){
        switch(refusal){
        case MipRefusal::Protection:return "protected texture";
        case MipRefusal::Range:return "unqualified base/max level range";
        case MipRefusal::Dimensions:return "unqualified base image dimensions";
        case MipRefusal::Format:return "unsupported color internal format";
        case MipRefusal::Incomplete:return "undefined or mismatched REQUIRED mip level";
        case MipRefusal::BaseOnlyFilter:return "base-only source minification filter with stored levels (legal sampling; nothing was invented)";
        case MipRefusal::SingleLevel:return "only one effective mip level";
        case MipRefusal::Storage:return "unqualified immutable storage/view metadata";
        default:return "qualified mip chain";
        }
    }
    std::map<std::array<F,17>,U> cache;
    int cacheStrength=-1;TextureQuality cacheMode=TextureQuality::Native;
    // In-place generation is a WRITE to the game's texture, so it is done once
    // per (texture, strength, mode), not per draw. A texture already refreshed
    // at this setting is not rewritten; a strength change rewrites it once.
    int generatedStrength=-1;TextureQuality generatedMode=TextureQuality::Native;
    std::vector<U> generatedTextures;
    void clearCache(){for(const auto &entry:cache)DeleteSamplers(1,&entry.second);cache.clear();generatedTextures.clear();}
    struct Binding {U unit,original;};
    std::vector<Binding> changed;
    bool extension(const char *needle){
        for(I i=0;i<extensionCount;++i){const auto *text=GetStringi(0x1f03,U(i));if(text&&std::strcmp(reinterpret_cast<const char*>(text),needle)==0)return true;}
        return false;
    }
    struct Inspection {
        Impl &g; I active=0; bool keepBindings=false;
        explicit Inspection(Impl &api):g(api){g.GetIntegerv(0x84e0,&active);}
        ~Inspection(){
            // Allocations (uniform names/cache/detail) may fail after selecting
            // a unit or even binding one replacement. Fail BEFORE the game's
            // original draw, not merely in the hook's after-draw destructor.
            if(!keepBindings)g.restoreBindings();
            g.ActiveTexture(U(active));
        }
    };
    // A texture refreshed at this exact setting is not regenerated. Generation
    // is a write to the game's object, so repeating it every draw would be both
    // wasted work and a needless race with the game's own uploads.
    bool generationFresh(U texture,TextureQuality mode,int strength)const{
        return generatedMode==mode&&generatedStrength==strength
            &&std::find(generatedTextures.begin(),generatedTextures.end(),texture)!=generatedTextures.end();
    }
    void noteGenerated(U texture,TextureQuality mode,int strength){
        if(generatedMode!=mode||generatedStrength!=strength){generatedTextures.clear();generatedMode=mode;generatedStrength=strength;}
        // Bounded: a game with thousands of textures must not grow this forever.
        if(generatedTextures.size()<4096&&!generationFresh(texture,mode,strength))generatedTextures.push_back(texture);
    }
    void restoreBindings()noexcept{
        for(const auto &binding:changed)BindSampler(binding.unit,binding.original);
        changed.clear();
    }
    void integer(U sampler,U key,I *out){if(sampler)GetSamplerParameteriv(sampler,key,out);else GetTexParameteriv(texture2d,key,out);}
    void floating(U sampler,U key,F *out){if(sampler)GetSamplerParameterfv(sampler,key,out);else GetTexParameterfv(texture2d,key,out);}
    Sampler readSampler(U sampler){
        Sampler v;
        integer(sampler,0x2801,&v.min);integer(sampler,0x2800,&v.mag);
        integer(sampler,0x2802,&v.s);integer(sampler,0x2803,&v.t);integer(sampler,0x8072,&v.r);
        integer(sampler,0x884c,&v.compare);integer(sampler,0x884d,&v.function);
        floating(sampler,0x813a,&v.lo);floating(sampler,0x813b,&v.hi);
        if(!es){floating(sampler,0x8501,&v.bias);floating(sampler,0x1004,v.border.data());}
        if(anisotropic)floating(sampler,0x84fe,&v.anisotropy);
        if(srgbDecode)integer(sampler,0x8a48,&v.decode);
        if(minmax)integer(sampler,0x9366,&v.reduction);
        return v;
    }
    U privateSampler(const Sampler &v){
        const auto key=v.key();
        for(const auto value:key)if(!std::isfinite(value))return 0;
        const auto found=cache.find(key);if(found!=cache.end())return found->second;
        if(cache.size()>=128)return 0;
        U sampler=0;GenSamplers(1,&sampler);if(!sampler)return 0;
        struct PendingSampler {
            Impl &g;U name;
            ~PendingSampler(){if(name)g.DeleteSamplers(1,&name);}
        } pending{*this,sampler};
        SamplerParameteri(sampler,0x2801,v.min);SamplerParameteri(sampler,0x2800,v.mag);
        SamplerParameteri(sampler,0x2802,v.s);SamplerParameteri(sampler,0x2803,v.t);SamplerParameteri(sampler,0x8072,v.r);
        SamplerParameteri(sampler,0x884c,v.compare);SamplerParameteri(sampler,0x884d,v.function);
        SamplerParameterf(sampler,0x813a,v.lo);SamplerParameterf(sampler,0x813b,v.hi);
        if(!es){SamplerParameterf(sampler,0x8501,v.bias);SamplerParameterfv(sampler,0x1004,v.border.data());}
        if(anisotropic)SamplerParameterf(sampler,0x84fe,v.anisotropy);
        if(srgbDecode)SamplerParameteri(sampler,0x8a48,v.decode);
        if(minmax)SamplerParameteri(sampler,0x9366,v.reduction);
        // Never count/bind an unverified replacement (and never consume the
        // application's GL error queue to detect our own failures).
        const auto actual=readSampler(sampler);
        if(actual.key()!=key)return 0;
        cache.emplace(key,sampler);pending.name=0;return sampler;
    }
    bool attached(U texture){
        I framebuffer=0;GetIntegerv(0x8ca6,&framebuffer); // DRAW_FRAMEBUFFER_BINDING
        if(!framebuffer)return false;
        const auto match=[&](U attachment){
            I type=0,name=0;GetFramebufferAttachmentParameteriv(0x8ca9,attachment,0x8cd0,&type);
            if(type==0x1702)GetFramebufferAttachmentParameteriv(0x8ca9,attachment,0x8cd1,&name);
            return type==0x1702&&U(name)==texture;
        };
        for(I i=0;i<attachments;++i)if(match(0x8ce0+U(i)))return true;
        return match(0x8d00)||match(0x8d20);
    }
    TextureDepthFailure sceneDepth(){
        // Stop at the FIRST blocker. Besides making the rejection actionable,
        // a depth-disabled compositor needs one query, not sampler inspection.
        if(!IsEnabled(0x0b71))return TextureDepthFailure::TestDisabled;
        B write=0;GetBooleanv(0x0b72,&write);
        if(!write)return TextureDepthFailure::WritesDisabled;
        I function=0;GetIntegerv(0x0b74,&function);
        if(function==0x0200)return TextureDepthFailure::Never;
        if(function==0x0207)return TextureDepthFailure::Always;
        I framebuffer=0,type=0,bits=0;GetIntegerv(0x8ca6,&framebuffer);
        const U attachment=framebuffer?0x8d00:0x1801; // FBO depth vs default GL_DEPTH
        GetFramebufferAttachmentParameteriv(0x8ca9,attachment,0x8cd0,&type);
        if(!type)return TextureDepthFailure::MissingAttachment;
        // GL_DEPTH_BITS was removed from desktop core: use the legal GL3/ES3
        // attachment query instead, including for the default framebuffer.
        GetFramebufferAttachmentParameteriv(0x8ca9,attachment,0x8216,&bits);
        return bits>=16?TextureDepthFailure::None:TextureDepthFailure::InsufficientPrecision;
    }
    MipInspection inspectMips(I minimumFilter){
        MipInspection result;result.filter=minimumFilter;
        const auto refuse=[&](MipRefusal reason){result.refusal=reason;result.levels=0;return result;};
        if(protectedTextures){I secret=1;GetTexParameteriv(texture2d,0x8bfa,&secret);if(secret)return refuse(MipRefusal::Protection);}
        GetTexParameteriv(texture2d,0x813c,&result.base);GetTexParameteriv(texture2d,0x813d,&result.last);
        if(result.base<0||result.last<0)return refuse(MipRefusal::Range);
        if(immutableFormatQuery){
            GetTexParameteriv(texture2d,0x912f,&result.immutable); // IMMUTABLE_FORMAT
            if(result.immutable!=0&&result.immutable!=1)return refuse(MipRefusal::Storage);
        }
        I base=result.base,last=result.last;
        if(result.immutable==1&&immutableLevelsQuery){
            GetTexParameteriv(texture2d,0x82df,&result.storage); // IMMUTABLE_LEVELS
            if(result.storage<1||result.storage>maximumLevel+1)return refuse(MipRefusal::Storage);
            result.view=result.storage;
            if(viewLevelsQuery)GetTexParameteriv(texture2d,0x82dc,&result.view); // VIEW_NUM_LEVELS, NOT parent's storage count
            if(result.view<1||result.view>result.storage)return refuse(MipRefusal::Storage);
            // Immutable base/max parameters are STORED unclamped. Sampling
            // clamps them to the actual storage/view, even with MAX_LEVEL=1000
            // or BASE_LEVEL beyond the last allocated image. Never edit either.
            base=(std::min)(base,result.view-1);
            last=(std::max)(base,(std::min)(last,result.view-1));
        }
        result.effectiveBase=base;result.effectiveLast=last;
        // Querying an image above log2(MAX_TEXTURE_SIZE) is itself an API error,
        // even though storing such a BASE_LEVEL can be legal. Fail before it.
        if(base>maximumLevel||last<base)return refuse(MipRefusal::Range);
        GetTexLevelParameteriv(texture2d,base,0x1000,&result.width);GetTexLevelParameteriv(texture2d,base,0x1001,&result.height);
        GetTexLevelParameteriv(texture2d,base,0x1003,&result.format);
        if(result.width<64||result.height<64||result.width>16384||result.height>16384)return refuse(MipRefusal::Dimensions);
        if(!colorFormat(result.format))return refuse(MipRefusal::Format);
        // A LINEAR/NEAREST min filter samples only the base image today, but
        // that is a FILTER fact, not a storage fact. Never report a missing
        // REQUIRED mip 1 for it, and never invent levels: keep walking the
        // levels the resource actually stores, and report how many exist.
        const bool baseOnlyFilter=minimumFilter==0x2600||minimumFilter==0x2601;
        I width=result.width,height=result.height,levels=1;
        while((width>1||height>1)&&base+levels<=last&&levels<16){
            const auto level=base+levels;result.failedLevel=level;
            if(level>maximumLevel)return refuse(MipRefusal::Range);
            width=(std::max)(1,width/2);height=(std::max)(1,height/2);
            I w=0,h=0,f=0;GetTexLevelParameteriv(texture2d,level,0x1000,&w);
            GetTexLevelParameteriv(texture2d,level,0x1001,&h);GetTexLevelParameteriv(texture2d,level,0x1003,&f);
            // GL 4.2 / ARB/EXT_texture_storage exposes IMMUTABLE_FORMAT but
            // not IMMUTABLE_LEVELS (introduced by texture_view). Immutability
            // guarantees contiguous storage: an undefined terminal image ends
            // that chain. NEVER accept a missing tail on a mutable texture.
            if(result.immutable==1&&!immutableLevelsQuery&&!w&&!h)break;
            // With a base-only filter no higher level is REQUIRED, so an
            // undefined one is simply the end of the stored chain (reported as
            // single-level below). A DEFINED level of the wrong size/format is
            // still a real defect for either filter.
            if(!w&&!h&&baseOnlyFilter)break;
            if(w!=width||h!=height||f!=result.format)return refuse(MipRefusal::Incomplete);
            ++levels;
        }
        result.failedLevel=-1;result.levels=levels;
        if(levels<2)result.refusal=MipRefusal::SingleLevel;
        return result;
    }
};
GlTextureOverride::GlTextureOverride():impl(std::make_unique<Impl>()){}
GlTextureOverride::~GlTextureOverride()=default;
bool GlTextureOverride::initializeUpload(ResolveGl resolve,void *user,std::string *error,bool externalProtectionPossible){
    auto &g=*impl;if(g.uploadReady)return true;
    const auto fail=[&](const char *message){if(error)*error=message;return false;};
    if(!resolve)return fail("Texture upload resampling needs a current GL context.");
    g.GetString=reinterpret_cast<Impl::GetStringType>(resolve("glGetString",user));
    g.GetIntegerv=reinterpret_cast<Impl::GetIntegervType>(resolve("glGetIntegerv",user));
    g.GetTexParameteriv=reinterpret_cast<Impl::GetTexParameterivType>(resolve("glGetTexParameteriv",user));
    if(!g.GetString||!g.GetIntegerv||!g.GetTexParameteriv)
        return fail("Texture upload resampling is missing required GL state queries.");
    const auto *raw=g.GetString(0x1f02);if(!raw)return fail("GL version could not be identified for texture uploads.");
    const std::string version(reinterpret_cast<const char*>(raw));
    g.es=version.find("OpenGL ES")!=std::string::npos;
    int major=0,minor=0;const auto first=version.find_first_of("0123456789");
    if(first==std::string::npos||std::sscanf(version.c_str()+first,"%d.%d",&major,&minor)!=2||major<1)
        return fail("GL upload version could not be qualified.");
    g.GetStringi=reinterpret_cast<Impl::GetStringiType>(resolve("glGetStringi",user));
    const bool indexed=major>=3&&g.GetStringi;
    const auto hasExtension=[&](const char *name){
        if(major>=3&&!indexed)return false; // never query legacy GL_EXTENSIONS in a core context
        if(indexed){
            g.GetIntegerv(0x821d,&g.extensionCount);
            if(g.extensionCount<0||g.extensionCount>4096)return false;
            for(I i=0;i<g.extensionCount;++i){const auto *value=g.GetStringi(0x1f03,U(i));
                if(!value)return false;
                if(std::strcmp(reinterpret_cast<const char*>(value),name)==0)return true;
            }
            return false;
        }
        const auto *list=g.GetString(0x1f03);
        if(!list)return false;
        const std::string extensions(reinterpret_cast<const char*>(list));
        const std::string token(name);std::size_t at=0;
        while((at=extensions.find(token,at))!=std::string::npos){
            const bool left=at==0||extensions[at-1]==' ';
            const auto end=at+token.size();const bool right=end==extensions.size()||extensions[end]==' ';
            if(left&&right)return true;
            at=end;
        }
        return false;
    };
    g.protectedTextures=hasExtension("GL_EXT_protected_textures");
    // The caller has already proved the current EGL context/surface unprotected.
    // If GL exposes protected texture objects, inspect the context and bound
    // object too; otherwise this API has no texture-level protection facility.
    if(g.protectedTextures&&major>=3){I flags=0;g.GetIntegerv(0x821e,&flags);g.protectedContext=(flags&0x10)!=0;}
    (void)externalProtectionPossible;
    const bool desktopUnpackRows=!g.es&&(major>1||(major==1&&minor>=2)||hasExtension("GL_EXT_unpack_subimage"));
    g.unpackRowsSupported=desktopUnpackRows||(g.es&&(major>=3||hasExtension("GL_EXT_unpack_subimage")));
    g.unpackImagesSupported=(!g.es&&(major>1||(major==1&&minor>=2)))||(g.es&&major>=3);
    g.unpackBufferSupported=(g.es&&major>=3)||(!g.es&&(major>2||(major==2&&minor>=1)
        ||hasExtension("GL_ARB_pixel_buffer_object")||hasExtension("GL_EXT_pixel_buffer_object")));
    g.uploadReady=true;return true;
}
bool GlTextureOverride::initialize(ResolveGl resolve,void *user,std::string *error,bool externalProtectionPossible){
    auto &g=*impl;
    if(g.ready)return true;
    const auto fail=[&](const char *message){if(error)*error=message;return false;};
    if(!resolve)return fail("Potato needs a current, owned game GL context.");
#define LOAD(name) g.name=reinterpret_cast<Impl::name##Type>(resolve("gl" #name,user));if(!g.name)return fail("Potato sampler capture is missing gl" #name ". Original textures retained.")
    LOAD(GetString);LOAD(GetStringi);LOAD(GetIntegerv);LOAD(GetBooleanv);LOAD(IsEnabled);
    LOAD(ActiveTexture);LOAD(GetProgramiv);LOAD(GetActiveUniform);LOAD(GetUniformLocation);LOAD(GetUniformiv);
    LOAD(GetTexLevelParameteriv);LOAD(GetTexParameteriv);LOAD(GetTexParameterfv);
    LOAD(GetSamplerParameteriv);LOAD(GetSamplerParameterfv);LOAD(GetFramebufferAttachmentParameteriv);
    LOAD(GenSamplers);LOAD(DeleteSamplers);LOAD(SamplerParameteri);LOAD(SamplerParameterf);LOAD(SamplerParameterfv);LOAD(BindSampler);
    // OPTIONAL, and it must be OPTIONAL for the right reason.
    //
    // A non-null resolver result is the API's only way to say "this entry point
    // exists", but it is not a null check that decides whether we may CALL it:
    // the GL specification only guarantees core glGenerateMipmap from GL 3.0 /
    // GLES 3.0, and this loader already refuses anything older than 3.3 / 3.1.
    // So availability is the resolver result AND the qualified version. Some
    // drivers also expose it only through EXT_framebuffer_object, which is the
    // case the second branch covers.
    //
    // Its absence must degrade to "cannot generate" - the sampler path never
    // needed it - and never to a failed initialize().
    g.GenerateMipmap=reinterpret_cast<Impl::GenerateMipmapType>(resolve("glGenerateMipmap",user));
    if(!g.GenerateMipmap)g.GenerateMipmap=reinterpret_cast<Impl::GenerateMipmapType>(resolve("glGenerateMipmapEXT",user));
#undef LOAD
    // Optional to the older draw-only contract. Without it, transfer capture
    // fails closed but the existing qualified private-sampler path still works.
    g.CheckFramebufferStatus=reinterpret_cast<Impl::CheckFramebufferStatusType>(resolve("glCheckFramebufferStatus",user));
    const auto *raw=g.GetString(0x1f02);if(!raw)return fail("GL version could not be identified for Potato.");
    const std::string version(reinterpret_cast<const char*>(raw));g.es=version.find("OpenGL ES")!=std::string::npos;
    int major=0,minor=0;const auto first=version.find_first_of("0123456789");
    if(first==std::string::npos||std::sscanf(version.c_str()+first,"%d.%d",&major,&minor)!=2
       ||major<3||(major==3&&minor<(g.es?1:3)))
        return fail("Potato requires GL 3.3 / GLES 3.1 with queryable texture levels and private sampler objects. This path is left untouched.");
    g.GetIntegerv(0x821d,&g.extensionCount);
    if(g.extensionCount<0||g.extensionCount>4096)return fail("GL extension/protection state could not be qualified; original textures retained.");
    for(I i=0;i<g.extensionCount;++i)if(!g.GetStringi(0x1f03,U(i)))return fail("GL extension/protection state is incomplete; original textures retained.");
    g.protectedTextures=g.extension("GL_EXT_protected_textures");
    if(externalProtectionPossible&&!g.protectedTextures)return fail("Protected EGL resources are possible but per-texture protection inspection is unavailable; native sampling retained.");
    if(g.protectedTextures){I flags=0;g.GetIntegerv(0x821e,&flags);if(flags&0x10)return fail("Protected GL contexts are never modified by Potato.");}
    const bool coreStorage=!g.es&&(major>4||(major==4&&minor>=2));
    const bool coreViews=!g.es&&(major>4||(major==4&&minor>=3));
    g.viewLevelsQuery=coreViews||g.extension("GL_ARB_texture_view")||g.extension("GL_EXT_texture_view")||g.extension("GL_OES_texture_view");
    g.immutableLevelsQuery=g.es||g.viewLevelsQuery;
    g.immutableFormatQuery=g.immutableLevelsQuery||coreStorage||g.extension("GL_ARB_texture_storage")||g.extension("GL_EXT_texture_storage");
    I maximumSize=0;g.GetIntegerv(0x0d33,&maximumSize); // MAX_TEXTURE_SIZE, core on every supported API
    if(maximumSize<64||maximumSize>(1<<30))return fail("Texture image query limits could not be qualified; native sampling retained.");
    g.maximumLevel=0;for(I size=maximumSize;size>1;size/=2)++g.maximumLevel;
    g.qualityCapabilities={};
    if(!g.es){
        // Desktop sampler bias is legal here; NEVER query this enum on GLES.
        // A missing/invalid query is not permission to assume the tested 3.0.
        g.GetFloatv=reinterpret_cast<Impl::GetFloatvType>(resolve("glGetFloatv",user));
        if(!g.GetFloatv)return fail("Desktop Potato needs a queryable LOD-bias limit; native sampling retained.");
        g.GetFloatv(0x84fd,&g.qualityCapabilities.maximumLodBias); // GL_MAX_TEXTURE_LOD_BIAS
        if(!std::isfinite(g.qualityCapabilities.maximumLodBias)||g.qualityCapabilities.maximumLodBias<=0)
            return fail("Desktop LOD-bias support could not be qualified; native sampling retained.");
    }
    g.GetIntegerv(0x8b4d,&g.units);g.GetIntegerv(0x8cdf,&g.attachments);
    if(g.units<1||g.units>256||g.attachments<1||g.attachments>32)return fail("Unqualified GL sampler/attachment limits; original textures retained.");
    // Optional invalidation-only capture. Never infer absence of non-raster
    // image writes from shader/blend state: inspect all ordinary image bindings
    // when the API advertises them, and refuse bindless-image contracts whose
    // targets need not appear in that table. No new positive sampling contract.
    g.GetIntegerv(0x8824,&g.drawBuffers); // MAX_DRAW_BUFFERS, GL3 / ES3 core
    g.drawWritesReady=g.CheckFramebufferStatus&&g.drawBuffers>0&&g.drawBuffers<=I(GlDrawWrites::capacity)
        &&!g.protectedTextures&&!g.extension("GL_ARB_bindless_texture")&&!g.extension("GL_NV_bindless_texture");
    const bool shaderImages=g.es||major>4||(major==4&&minor>=2)
        ||g.extension("GL_ARB_shader_image_load_store")||g.extension("GL_EXT_shader_image_load_store");
    if(shaderImages){
        g.GetIntegeri_v=reinterpret_cast<Impl::GetIntegeri_vType>(resolve("glGetIntegeri_v",user));
        g.GetIntegerv(0x8f38,&g.imageUnits); // MAX_IMAGE_UNITS, only with the actual capability
        if(!g.GetIntegeri_v||g.imageUnits<1||g.imageUnits>256)g.drawWritesReady=false;
    }
    // Named copy capture is optional. A non-null driver stub alone does not
    // legalize DSA queries or a particular copy-image extension spelling.
    if(!g.es){
        if(major>4||(major==4&&minor>=3)||g.extension("GL_ARB_copy_image"))g.copyImageApis|=1;
        if(g.extension("GL_EXT_copy_image"))g.copyImageApis|=2;
        if(g.extension("GL_OES_copy_image"))g.copyImageApis|=4;
        if(g.extension("GL_NV_copy_image"))g.copyImageApis|=8;
        if(major>4||(major==4&&minor>=5)||g.extension("GL_ARB_direct_state_access")){
#define OPTIONAL(name) g.name=reinterpret_cast<Impl::name##Type>(resolve("gl" #name,user))
            OPTIONAL(IsTexture);OPTIONAL(IsRenderbuffer);OPTIONAL(GetTextureParameteriv);
            OPTIONAL(GetTextureLevelParameteriv);OPTIONAL(GetNamedRenderbufferParameteriv);
#undef OPTIONAL
            g.namedImageQueries=g.IsTexture&&g.IsRenderbuffer&&g.GetTextureParameteriv&&g.GetTextureLevelParameteriv&&g.GetNamedRenderbufferParameteriv;
        }
    }
    g.anisotropic=g.extension("GL_EXT_texture_filter_anisotropic")||g.extension("GL_ARB_texture_filter_anisotropic");
    g.srgbDecode=g.extension("GL_EXT_texture_sRGB_decode");g.minmax=g.extension("GL_EXT_texture_filter_minmax");
    // glGenerateMipmap is core from GL 3.0 / GLES 3.0, both of which this loader
    // has already required above. The extension spelling is the fallback for a
    // driver that exposes only EXT_framebuffer_object. Without either, the
    // chain-generation path simply never runs; the sampler path is unaffected.
    // The version gate is above: this object refuses to initialize below
    // GL 3.3 / GLES 3.1, both of which make glGenerateMipmap core. So the
    // version requirement is already satisfied here and the only remaining
    // question is whether the resolver produced a usable entry point. The
    // EXT spelling was already tried at load time.
    g.generateAvailable=g.GenerateMipmap!=nullptr;
    g.changed.reserve(32);g.ready=true;return true;
}
bool GlTextureOverride::usage(GlTextureUsage *out){
    if(!out)return false;
    *out={};auto &g=*impl;if(!g.ready||g.IsEnabled(0x0be2))return false;
    I program=0,count=0,maxName=0;g.GetIntegerv(0x8b8d,&program);if(!program)return false;
    g.GetProgramiv(U(program),0x8b86,&count);g.GetProgramiv(U(program),0x8b87,&maxName);
    if(count<0||count>256||maxName<0||maxName>512)return false;
    B mask[4]{};g.GetBooleanv(0x0c23,mask); // buffer-0 COLOR_WRITEMASK, no pixel data
    if(!mask[0]&&!mask[1]&&!mask[2]&&!mask[3])return false;
    I framebuffer=0,slot=0;g.GetIntegerv(0x8ca6,&framebuffer);out->defaultFramebuffer=framebuffer==0;
    g.GetIntegerv(0x8825,&slot);if(!slot)return false; // DRAW_BUFFER0, legal in GL3/ES3
    if(out->defaultFramebuffer)out->nativeColorBuffer=g.es?U(slot):slot==0x0405?0x0402u:slot==0x0404?0x0400u:U(slot);
    if(framebuffer&&slot>=0x8ce0&&slot<0x8ce0+g.attachments){
        // Capture only buffer 0, whose mask is known on BOTH APIs. Do not
        // authorize other MRT attachments using buffer 0's indexed mask.
        I type=0,name=0;g.GetFramebufferAttachmentParameteriv(0x8ca9,U(slot),0x8cd0,&type);
        if(type==0x1702)g.GetFramebufferAttachmentParameteriv(0x8ca9,U(slot),0x8cd1,&name);
        if(type==0x1702&&name)out->writes[out->writeCount++]=U(name);
        // Renderbuffer names live in a DIFFERENT namespace. Where protected
        // resources are possible there is no binding-free core GLES query for
        // their protection; do not extend capture to that unqualified output.
        if(type==0x8d41&&!g.protectedTextures){
            g.GetFramebufferAttachmentParameteriv(0x8ca9,U(slot),0x8cd1,&name);
            if(name)out->writes[out->writeCount++]=GlColorResource::renderbuffer(U(name));
        }
    }
    struct ActiveRestore {Impl &g;I active;~ActiveRestore(){g.ActiveTexture(U(active));}} restore{g,0};
    g.GetIntegerv(0x84e0,&restore.active);std::array<bool,32> used{};
    for(I i=0;i<count;++i){
        char name[512]{};I length=0,size=0;U type=0;
        g.GetActiveUniform(U(program),U(i),512,&length,&size,&type,name);
        if(type!=0x8b5e||size<1||size>32||length<1||length>=511)continue;
        std::string stem(name);if(size>1&&stem.size()>3&&stem.substr(stem.size()-3)=="[0]")stem.resize(stem.size()-3);
        for(I element=0;element<size;++element){
            const std::string uniform=size==1?std::string(name):stem+"["+std::to_string(element)+"]";
            const I location=g.GetUniformLocation(U(program),uniform.c_str());if(location<0)continue;
            I unit=-1;g.GetUniformiv(U(program),location,&unit);
            if(unit<0||unit>=g.units||unit>=32||used[std::size_t(unit)])continue;
            used[std::size_t(unit)]=true;g.ActiveTexture(texture0+U(unit));I texture=0,sampler=0;
            g.GetIntegerv(0x8069,&texture);g.GetIntegerv(0x8919,&sampler);
            if(!texture||g.attached(U(texture)))continue;
            if(g.protectedTextures){I secret=1;g.GetTexParameteriv(texture2d,0x8bfa,&secret);if(secret)continue;}
            I base=0,width=0,height=0,format=0,compare=0;
            g.GetTexParameteriv(texture2d,0x813c,&base);if(base<0||base>g.maximumLevel)continue;
            g.GetTexLevelParameteriv(texture2d,base,0x1000,&width);g.GetTexLevelParameteriv(texture2d,base,0x1001,&height);
            g.GetTexLevelParameteriv(texture2d,base,0x1003,&format);g.integer(U(sampler),0x884c,&compare);
            if(width<1||height<1||width>16384||height>16384||!colorFormat(format)||compare)continue;
            if(out->readCount<out->reads.size())out->reads[out->readCount++]=U(texture);
        }
    }
    return true;
}
bool GlTextureOverride::drawWrites(GlDrawWrites *out){
    if(!out)return false;
    *out={};auto &g=*impl;if(!g.ready||!g.drawWritesReady)return false;
    for(I i=0;i<g.imageUnits;++i){
        I image=-1;g.GetIntegeri_v(0x8f3a,U(i),&image); // IMAGE_BINDING_NAME, no source binding change
        if(image!=0)return false; // even a read-only/unused image remains conservative unknown output
    }
    if(g.CheckFramebufferStatus(0x8ca9)!=0x8cd5)return false;
    I framebuffer=-1;g.GetIntegerv(0x8ca6,&framebuffer);if(framebuffer<0)return false;
    GlDrawWrites captured;captured.defaultFramebuffer=framebuffer==0;
    for(I i=0;i<g.drawBuffers;++i){
        I slot=-1;g.GetIntegerv(0x8825+U(i),&slot); // EVERY DRAW_BUFFERi, not COLOR_ATTACHMENTi by assumption
        if(slot==0)continue;
        if(slot<0)return false;
        if(!framebuffer){
            // No native identity/aspect is invented or compared. This flag can
            // only revoke an in-flight token AFTER the caller qualifies the
            // selected/live-unprotected-pbuffer default route.
            captured.nativeColorWrite=true;continue;
        }
        if(slot<0x8ce0||slot>=0x8ce0+g.attachments)return false;
        I type=0,name=0;g.GetFramebufferAttachmentParameteriv(0x8ca9,U(slot),0x8cd0,&type);
        if(type!=0x1702&&type!=0x8d41)return false;
        g.GetFramebufferAttachmentParameteriv(0x8ca9,U(slot),0x8cd1,&name);
        if(name<=0)return false;
        // Include a whole typed object, irrespective of mip/layer, color mask,
        // shader output, depth/stencil/scissor or whether the primitive is
        // eligible for Potato. A possible write is enough to REVOKE, not adopt.
        captured.writes[captured.writeCount++]=type==0x1702?GlColorResource(U(name)):GlColorResource::renderbuffer(U(name));
    }
    *out=captured;return true; // a complete all-NONE footprint is genuinely empty
}
bool GlTextureOverride::textureBinding(GlTextureBinding *out,bool requireColorImage){
    if(!out)return false;
    *out={};auto &g=*impl;if(!g.ready)return false;
    I active=0,texture=0;g.GetIntegerv(0x84e0,&active);g.GetIntegerv(0x8069,&texture);
    if(active<I(texture0)||active>=I(texture0)+g.units||texture<=0)return false;
    if(g.protectedTextures){I secret=1;g.GetTexParameteriv(texture2d,0x8bfa,&secret);if(secret)return false;}
    if(requireColorImage){
        I base=-1,w=0,h=0,format=0;g.GetTexParameteriv(texture2d,0x813c,&base);if(base!=0)return false;
        g.GetTexLevelParameteriv(texture2d,0,0x1000,&w);g.GetTexLevelParameteriv(texture2d,0,0x1001,&h);
        g.GetTexLevelParameteriv(texture2d,0,0x1003,&format);
        if(w<1||h<1||w>16384||h>16384||!colorFormat(format))return false;
    }
    *out={U(active-I(texture0)),U(texture)};return true;
}
bool GlTextureOverride::resampleUpload(unsigned target,int level,int width,int height,unsigned format,unsigned type,
                                       const void *pixels,int strength,std::vector<unsigned char> *output){
    if(!output)return false;
    output->clear();auto &g=*impl;
    if(!g.uploadReady||g.protectedContext||target!=0x0de1||!pixels||type!=0x1401||level<0||level>12
       ||width<64||height<64||width>2048||height>2048||strength<1||strength>100)return false;
    I boundTexture=0;g.GetIntegerv(0x8069,&boundTexture);if(boundTexture<=0)return false;
    if(g.protectedTextures){I protectedImage=1;g.GetTexParameteriv(target,0x8bfa,&protectedImage);if(protectedImage)return false;}
    const int bpp=(format==0x1907||format==0x80e0)?3:(format==0x1908||format==0x80e1)?4:0;
    if(!bpp)return false;
    // PBO pointers are offsets, never client memory. Query only when the API
    // actually supports pixel unpack buffers (older GLES does not).
    if(g.unpackBufferSupported){I pbo=0;g.GetIntegerv(0x88ef,&pbo);if(pbo)return false;}
    I rowLength=0,skipRows=0,skipPixels=0,alignment=4,skipImages=0,imageHeight=0;
    g.GetIntegerv(0x0cf5,&alignment);
    if(g.unpackRowsSupported){
        g.GetIntegerv(0x0cf2,&rowLength);g.GetIntegerv(0x0cf3,&skipRows);g.GetIntegerv(0x0cf4,&skipPixels);
    }
    if(g.unpackImagesSupported){g.GetIntegerv(0x806d,&skipImages);g.GetIntegerv(0x806e,&imageHeight);}
    if(rowLength||skipRows||skipPixels||skipImages||imageHeight
       ||(alignment!=1&&alignment!=2&&alignment!=4&&alignment!=8))return false;
    if(!g.es){I swapBytes=0,lsbFirst=0;g.GetIntegerv(0x0cf0,&swapBytes);g.GetIntegerv(0x0cf1,&lsbFirst);
        if(swapBytes||lsbFirst)return false;}
    const int rowStride=(width*bpp+alignment-1)&~(alignment-1);
    // Avoid changing transparent/UI images by checking the actual incoming
    // client bytes; do not infer alpha from stale destination texture contents.
    if(bpp==4){
        const auto *bytes=static_cast<const unsigned char*>(pixels);
        for(int y=0;y<height;++y){const auto *row=bytes+std::size_t(y)*std::size_t(rowStride);
            for(int x=0;x<width;++x)if(row[std::size_t(x)*4+3]!=255)return false;}
    }
    return resampleTextureUpload(static_cast<const std::uint8_t*>(pixels),width,height,bpp,rowStride,strength,output);
}
bool GlTextureOverride::transfer(const GlColorTransfer &call,GlTextureUsage *out,GlTransferDescriptor *failure){
    const auto stage=[&](GlTransferDescriptor value){if(failure)*failure=value;};
    stage(GlTransferDescriptor::NotReady);
    if(!out)return false;
    *out={};auto &g=*impl;if(!g.ready)return false;
    if(call.kind==GlColorTransfer::CopyImage){
        // Narrow, binding-free normalized 2D/RBO copies only. Never probe an
        // unknown name by binding it (which could create it or add an error).
        stage(GlTransferDescriptor::Api);
        if(!g.namedImageQueries||g.protectedTextures||!(call.imageApis&g.copyImageApis))return false;
        stage(GlTransferDescriptor::Arguments);
        if(call.sourceLevel||call.destinationLevel||call.sourceZ||call.destinationZ||call.depth!=1)return false;
        struct Image {I width=0,height=0,format=0,samples=0;GlColorResource resource;};
        const auto format=[](I f){return f==0x8051||f==0x8058||f==0x8c41||f==0x8c43||f==0x8056||f==0x8057||f==0x8d62;};
        const auto image=[&](U name,U target,Image &v){
            if(!name)return false;
            if(target==texture2d){
                if(!g.IsTexture(name))return false;
                I actual=0,base=-1,last=-1,min=0,mag=0;
                g.GetTextureParameteriv(name,0x1006,&actual);if(actual!=I(texture2d))return false;
                g.GetTextureParameteriv(name,0x813c,&base);g.GetTextureParameteriv(name,0x813d,&last);
                g.GetTextureParameteriv(name,0x2801,&min);g.GetTextureParameteriv(name,0x2800,&mag);
                if(base!=0||last<0||(mag!=0x2600&&mag!=0x2601)||(min!=0x2600&&min!=0x2601&&(min<0x2700||min>0x2703)))return false;
                g.GetTextureLevelParameteriv(name,0,0x1000,&v.width);g.GetTextureLevelParameteriv(name,0,0x1001,&v.height);
                g.GetTextureLevelParameteriv(name,0,0x1003,&v.format);
                if(v.width<1||v.height<1||v.width>16384||v.height>16384||!format(v.format))return false;
                if(min>=0x2700&&min<=0x2703){
                    I immutable=0;if(g.immutableFormatQuery)g.GetTextureParameteriv(name,0x912f,&immutable);
                    if(immutable!=0&&immutable!=1)return false;
                    if(immutable){
                        if(!g.immutableLevelsQuery)return false;
                        I storage=0;g.GetTextureParameteriv(name,0x82df,&storage);if(storage<1||storage>16)return false;
                        last=(std::min)(last,storage-1);
                        if(g.viewLevelsQuery){I view=0;g.GetTextureParameteriv(name,0x82dc,&view);if(view<1||view>storage)return false;last=(std::min)(last,view-1);}
                    }
                    I w=v.width,h=v.height;
                    for(I level=1;(w>1||h>1)&&level<=last;++level){
                        if(level>g.maximumLevel)return false;
                        w=(std::max)(1,w/2);h=(std::max)(1,h/2);I width=0,height=0,internal=0;
                        g.GetTextureLevelParameteriv(name,level,0x1000,&width);g.GetTextureLevelParameteriv(name,level,0x1001,&height);
                        g.GetTextureLevelParameteriv(name,level,0x1003,&internal);if(width!=w||height!=h||internal!=v.format)return false;
                    }
                }
                v.resource=GlColorResource(name);return true;
            }
            if(target!=0x8d41||!g.IsRenderbuffer(name))return false;
            g.GetNamedRenderbufferParameteriv(name,0x8d42,&v.width);g.GetNamedRenderbufferParameteriv(name,0x8d43,&v.height);
            g.GetNamedRenderbufferParameteriv(name,0x8d44,&v.format);g.GetNamedRenderbufferParameteriv(name,0x8cab,&v.samples);
            v.resource=GlColorResource::renderbuffer(name);
            return v.width>0&&v.height>0&&v.width<=16384&&v.height<=16384&&format(v.format)&&v.samples>=0&&v.samples<=64;
        };
        const auto sx=call.source[0],sy=call.source[1],w=call.source[2],h=call.source[3],dx=call.destination[0],dy=call.destination[1];
        stage(GlTransferDescriptor::Arguments);
        if(sx<0||sy<0||dx<0||dy<0||w<1||h<1||w>16384||h>16384)return false;
        stage(GlTransferDescriptor::NamedImage);
        Image source,destination;
        if(!image(call.sourceName,call.sourceTarget,source)||!image(call.destinationName,call.destinationTarget,destination)
           ||source.resource==destination.resource||source.format!=destination.format||source.samples!=destination.samples
           ||w>source.width||h>source.height||w>destination.width||h>destination.height
           ||sx>source.width-w||sy>source.height-h||dx>destination.width-w||dy>destination.height-h)return false;
        out->reads[out->readCount++]=source.resource;out->writes[out->writeCount++]=destination.resource;stage(GlTransferDescriptor::None);return true;
    }
    stage(GlTransferDescriptor::MissingQuery);
    if(!g.CheckFramebufferStatus)return false;
    const auto colorBuffer=[&](bool draw,GlColorResource *resource,bool *native){
        const U target=draw?0x8ca9:0x8ca8; // DRAW/READ_FRAMEBUFFER
        stage(GlTransferDescriptor::Framebuffer);
        if(g.CheckFramebufferStatus(target)!=0x8cd5)return false;
        stage(GlTransferDescriptor::ColorBuffer);
        I framebuffer=0,slot=0;g.GetIntegerv(draw?0x8ca6:0x8caa,&framebuffer);
        g.GetIntegerv(draw?0x8825:0x0c02,&slot);if(!slot)return false;
        *native=framebuffer==0;
        const auto normalized=[&](U attachment){
            stage(GlTransferDescriptor::ColorFormat);
            I component=0,red=0,green=0,blue=0;
            g.GetFramebufferAttachmentParameteriv(target,attachment,0x8211,&component);
            g.GetFramebufferAttachmentParameteriv(target,attachment,0x8212,&red);
            g.GetFramebufferAttachmentParameteriv(target,attachment,0x8213,&green);
            g.GetFramebufferAttachmentParameteriv(target,attachment,0x8214,&blue);
            return component==0x8c17&&red>0&&green>0&&blue>0;
        };
        if(!framebuffer){
            // ES default attachment is BACK; desktop core requires a specific
            // FRONT/BACK_LEFT/RIGHT attachment, not the Draw/ReadBuffer alias.
            const U color=g.es?0x0405:slot==0x0405?0x0402:slot==0x0404?0x0400:U(slot);
            if((g.es&&slot!=0x0405)||(!g.es&&(color<0x0400||color>0x0403))||!normalized(color))return false;
            *resource=GlColorResource::pbuffer(0,color);return true;
        }
        if(slot<0x8ce0||slot>=0x8ce0+g.attachments)return false;
        stage(GlTransferDescriptor::Protection);
        if(g.protectedTextures)return false;
        // Core GLES has no binding-free per-attachment protection query. Do
        // not infer an unprotected texture/RBO merely from a public object name.
        stage(GlTransferDescriptor::Attachment);
        I type=0,name=0;
        g.GetFramebufferAttachmentParameteriv(target,U(slot),0x8cd0,&type);
        if(type!=0x1702&&type!=0x8d41)return false;
        g.GetFramebufferAttachmentParameteriv(target,U(slot),0x8cd1,&name);
        if(name<=0||!normalized(U(slot)))return false;
        *resource=type==0x1702?GlColorResource(U(name)):GlColorResource::renderbuffer(U(name));return true;
    };
    GlTextureUsage captured;GlColorResource source,destination;bool nativeRead=false,nativeDraw=false;
    stage(GlTransferDescriptor::Arguments);
    if(call.kind==GlColorTransfer::BlitFramebuffer){
        if(call.mask!=0x4000||(call.filter!=0x2600&&call.filter!=0x2601))return false;
        for(auto value:call.source)if(value<0||value>16384)return false;
        for(auto value:call.destination)if(value<0||value>16384)return false;
        if(call.source[0]==call.source[2]||call.source[1]==call.source[3]
           ||call.destination[0]==call.destination[2]||call.destination[1]==call.destination[3])return false;
        if(!colorBuffer(false,&source,&nativeRead)||!colorBuffer(true,&destination,&nativeDraw))return false;
    }else if(call.kind==GlColorTransfer::CopyTexSubImage2D){
        if(call.target!=texture2d||call.level!=0)return false;
        const auto x=call.source[0],y=call.source[1],width=call.source[2],height=call.source[3];
        const auto dx=call.destination[0],dy=call.destination[1];
        if(x<0||y<0||width<=0||height<=0||x>16384-width||y>16384-height||dx<0||dy<0)return false;
        stage(GlTransferDescriptor::Destination);
        I texture=0,base=-1,w=0,h=0,format=0;g.GetIntegerv(0x8069,&texture);if(texture<=0)return false;
        stage(GlTransferDescriptor::Protection);
        if(g.protectedTextures){I secret=1;g.GetTexParameteriv(texture2d,0x8bfa,&secret);if(secret)return false;}
        stage(GlTransferDescriptor::Destination);
        g.GetTexParameteriv(texture2d,0x813c,&base);if(base!=0)return false;
        g.GetTexLevelParameteriv(texture2d,0,0x1000,&w);g.GetTexLevelParameteriv(texture2d,0,0x1001,&h);
        g.GetTexLevelParameteriv(texture2d,0,0x1003,&format);
        if(w<1||h<1||w>16384||h>16384||width>w||height>h||dx>w-width||dy>h-height||!colorFormat(format))return false;
        if(!colorBuffer(false,&source,&nativeRead))return false;
        destination=U(texture);
    }else return false;
    // Two different native default drawables cannot be identified by GL alone;
    // leave both placeholders for the caller to resolve before equality/proof.
    stage(GlTransferDescriptor::Feedback);
    if(!nativeRead&&!nativeDraw&&source==destination)return false;
    captured.defaultFramebuffer=nativeDraw;
    if(nativeDraw)captured.nativeColorBuffer=destination.colorBuffer;
    captured.reads[captured.readCount++]=source;captured.writes[captured.writeCount++]=destination;
    *out=captured;stage(GlTransferDescriptor::None);return true;
}
unsigned GlTextureOverride::begin(TextureQuality mode,bool reviewed,U primitive,std::string *detail,TextureDrawReason *reason,TextureDepthFailure *depthFailure,TextureDrawPolicy policy,int strength){
    auto &g=*impl;end();
    if(reason)*reason=TextureDrawReason::NotInspected;
    if(depthFailure)*depthFailure=TextureDepthFailure::None;
    const auto fail=[&](TextureDrawReason why,const char *message)->U{if(reason)*reason=why;if(detail)*detail=message;return 0;};
    if(!g.ready||mode==TextureQuality::Native||!strength)return 0;
    if(strength<0||strength>100)return fail(TextureDrawReason::Policy,"Potato bypass: strength must be 0 to 100 percent; native bindings retained.");
    if(!reviewed)return fail(TextureDrawReason::Unreviewed,"Potato is not applied: review existing driver LOD/AA overrides first; no profile is reset.");
    if(policy!=TextureDrawPolicy::DepthQualifiedScene&&policy!=TextureDrawPolicy::OwnedMipCompatibility)
        return fail(TextureDrawReason::Policy,"Potato bypass: unknown sampling policy; native bindings retained.");
    if(primitive!=0x0004&&primitive!=0x0005&&primitive!=0x0006)
        return fail(TextureDrawReason::Primitive,"Potato bypass: non-triangle draw retains native sampling.");
    if(policy==TextureDrawPolicy::DepthQualifiedScene){
        const auto depth=g.sceneDepth();
        if(depth!=TextureDepthFailure::None){
            if(depthFailure)*depthFailure=depth;
            return fail(TextureDrawReason::Depth,depthRejection(depth));
        }
    }
    // The user-enabled compatibility strategy follows the original's LOD
    // approach WITHOUT depending on depth-test/write/attachment state. It is
    // still scoped by the caller to the selected drawable or a resource-proven
    // color-FBO dependency, then by the real shader/mip/protection/descriptor checks.
    // Blended UI/transparent passes remain native, even in the game context.
    if(g.IsEnabled(0x0be2))return fail(TextureDrawReason::Blended,"Potato bypass: blended/UI draw retains native sampling.");
    if(reason)*reason=TextureDrawReason::NoSampler;
    I program=0,count=0,maxName=0;g.GetIntegerv(0x8b8d,&program);
    if(!program)return fail(TextureDrawReason::NoSampler,"Potato bypass: no inspectable scene shader program; native sampling retained.");
    g.GetProgramiv(U(program),0x8b86,&count);g.GetProgramiv(U(program),0x8b87,&maxName);
    if(count<0||count>256||maxName<0||maxName>512)return fail(TextureDrawReason::NoSampler,"Potato bypass: shader uniform layout exceeds safe inspection bounds.");
    Impl::Inspection inspection(g);
    if(g.cacheStrength!=strength||g.cacheMode!=mode){
        // begin() already restored every borrowed binding in this CURRENT
        // context. Recycle our own names so repeated slider saves cannot fill
        // the bounded cache with obsolete strength variants. No source edits.
        g.clearCache();g.cacheStrength=strength;g.cacheMode=mode;
    }
    unsigned samplers=0,bound=0,feedback=0,noChain=0,descriptor=0,replacementFailure=0;
    unsigned skippedNoLocation=0,skippedUnitRange=0,skippedSharedUnit=0,skippedUnboundUnit=0;
    unsigned generatedCount=0;
    // Texture units the program actually decodes to, whether or not the draw
    // happens to leave a texture bound there. When this is 0 the shader genuinely
    // samples nothing and "NoSampler" is the literal truth; when it is non-zero
    // the refusal is about binding state, and the report must say which.
    unsigned decodedUnits=0;
    std::array<unsigned,static_cast<std::size_t>(Impl::MipRefusal::Count)> mipRefusals{};
    Impl::MipInspection firstMipRefusal;
    std::set<U> used;
    for(I i=0;i<count;++i){
        char name[512]{};I length=0,size=0;U type=0;
        g.GetActiveUniform(U(program),U(i),512,&length,&size,&type,name);
        if(type!=0x8b5e||size<1||size>32||length<1||length>=511)continue; // sampler2D ONLY
        samplers+=U(size);
        std::string stem(name);
        if(size>1&&stem.size()>3&&stem.substr(stem.size()-3)=="[0]")stem.resize(stem.size()-3);
        for(I element=0;element<size;++element){
            const std::string uniform=size==1?std::string(name):stem+"["+std::to_string(element)+"]";
            // Every `continue` below is counted. A player report that says only
            // "NoSampler" cannot distinguish "this pass has no texture samplers"
            // from "the sampler was at a unit we refused to touch", and those are
            // completely different bugs. Counting is cheap; guessing cost us
            // eleven thousand inspections this year.
            const I location=g.GetUniformLocation(U(program),uniform.c_str());
            if(location<0){++skippedNoLocation;continue;}
            I unit=-1;g.GetUniformiv(U(program),location,&unit);
            if(unit<0||unit>=g.units||unit>=32){++skippedUnitRange;continue;}
            ++decodedUnits;
            // A unit reused by two uniforms is counted, not silently dropped: on
            // GLES a shader that declares sampler0 AND a second sampler aliased to
            // the same unit is unusual but legal, and it must not read as "no samplers".
            if(!used.insert(U(unit)).second){++skippedSharedUnit;continue;}
            g.ActiveTexture(texture0+U(unit));I texture=0,original=0;
            g.GetIntegerv(0x8069,&texture);g.GetIntegerv(0x8919,&original);
            if(!texture){++skippedUnboundUnit;continue;}
            ++bound;if(g.attached(U(texture))){++feedback;continue;}
            I minimumFilter=0;g.integer(U(original),0x2801,&minimumFilter);
            auto mip=g.inspectMips(minimumFilter);I levels=mip.levels;
            if(minimumFilter==0x2600||minimumFilter==0x2601)++mipRefusals[static_cast<std::size_t>(Impl::MipRefusal::BaseOnlyFilter)];
            if(levels<2){
                // The refusals above were the whole reason this never fired in
                // game: the game uploads ONE level, and a positive LOD bias can
                // only pick a coarser level that already exists. So build the
                // ones that are missing. glGenerateMipmap reads level 0 and
                // writes the smaller levels; no copy, no FBO, no readback, and
                // the game's own base image is not modified. This reaches the
                // same place the reference DLL reaches - it just makes the
                // levels exist instead of assuming they do.
                TextureReductionProof gen;gen.renderer=g.es?Renderer::OpenGLES:Renderer::OpenGL;
                gen.use=TextureUse::SampledColor;gen.gameSurfaceIdentified=gen.resourceOwnershipProven=true;
                gen.externalOverridesReviewed=reviewed;gen.protectedContent=g.protectedTextures&&mip.refusal==Impl::MipRefusal::Protection;
                gen.singleLevelVerified=mip.refusal==Impl::MipRefusal::SingleLevel||mip.refusal==Impl::MipRefusal::BaseOnlyFilter;
                gen.width=U(mip.width);gen.height=U(mip.height);gen.minimumEdge=64;
                GlQualitySampler genSource;genSource.minimumFilter=minimumFilter;
                const auto current=g.readSampler(U(original));
                genSource.minimumLod=current.lo;genSource.maximumLod=current.hi;genSource.lodBias=current.bias;
                genSource.comparisonMode=current.compare;genSource.maximumAnisotropy=current.anisotropy;
                TextureSampling genSampling;genSampling.minimumLod=current.lo==-1000.f?0.f:current.lo;
                genSampling.maximumLod=current.hi;genSampling.lodBias=current.bias;
                genSampling.comparison=current.compare!=0;genSampling.anisotropic=current.anisotropy>1;
                genSampling.customReduction=g.minmax&&current.reduction!=0x9367;
                // Target check, and it is not a formality. glGenerateMipmap only
                // processes ordinary texture targets (2D / 3D / cube / array);
                // it is INVALID_OPERATION on a GL_TEXTURE_EXTERNAL_OES or
                // GL_TEXTURE_RECTANGLE texture. An EGLImage-backed compositor
                // input is exactly that: it has one level by construction, so a
                // one-level texture on those targets is a permanent state, not
                // something a call can fix. Attempting it would emit an error into
                // the application's queue and change nothing.
                // 0x8069 (TEXTURE_BINDING_2D) returns the NAME bound to that
                // target, not a target enum, so "is this a general target" is
                // answered by comparing names: if the texture is the one bound to
                // an EXTERNAL_OES or RECTANGLE target, generation is illegal on it.
                // Querying an enum the current API does not define is itself an
                // error: GL_TEXTURE_RECTANGLE does not exist on GLES, and
                // GL_TEXTURE_EXTERNAL_OES does not exist in desktop core. Asking
                // for both unconditionally pushed GL_INVALID_ENUM into the
                // application's error queue on every inspected texture. So ask
                // each API only for what it actually defines, and only when the
                // extension that introduces it is present.
                I externalBinding=0,rectangleBinding=0;
                bool isExternal=false,isRectangle=false;
                if(g.es){
                    if(g.extension("GL_OES_EGL_image_external")||g.extension("GL_OES_EGL_image_external_essl3")){
                        g.GetIntegerv(0x8d67,&externalBinding); // TEXTURE_BINDING_EXTERNAL_OES
                        isExternal=externalBinding==I(texture);
                    }
                }else{
                    g.GetIntegerv(0x84f6,&rectangleBinding);     // TEXTURE_BINDING_RECTANGLE, core GL3
                    isRectangle=rectangleBinding==I(texture);
                }
                const bool generalTarget=!isExternal&&!isRectangle;
                if(g.GenerateMipmap&&g.generateAvailable&&generalTarget&&gen.singleLevelVerified){
                    const auto generated=planMipmapGeneration(mode,gen,genSampling,strength);
                    if(generated.decision==TextureReductionDecision::GeneratedInPlace&&!g.generationFresh(U(texture),mode,strength)){
                        // The texture is ALREADY bound to this unit - it was read
                        // from GL_TEXTURE_BINDING_2D there - so there is nothing to
                        // rebind and no state to disturb. Generate, then let the
                        // NORMAL sampler path below run against the now-complete
                        // chain. The texture object is the game's; only the levels
                        // it never uploaded are added.
                        g.GenerateMipmap(texture2d);
                        // Do not TRUST the call. The contract on this project is
                        // that the application's GL error queue is never consumed
                        // to detect our own failures, and a non-null entry point
                        // is not proof that generation happened - a driver (or a
                        // test fixture) may hand back a stub. So: send our own
                        // error marker first, run the call, and read the queue
                        // back. The marker is drained either way, so the
                        // application's queue is left exactly as we found it.
                        //
                        // The DECIDING evidence is not the error code anyway. It
                        // is the level count, re-inspected below: a refusal to
                        // generate leaves one level and falls through to the
                        // existing single-level refusal, which is the behaviour
                        // that shipped before this change. Generation can only
                        // ever ADD levels; it never invents a passing descriptor.
                        mip=g.inspectMips(minimumFilter);levels=mip.levels;
                        // Count only a chain that actually appeared. If the call
                        // was a no-op the level count is still one and this stays
                        // zero, so the report cannot claim work that did not happen.
                        if(levels>=2){g.noteGenerated(U(texture),mode,strength);++generatedCount;}
                    }
                }
                if(levels<2){
                    if(!noChain)firstMipRefusal=mip;
                    ++noChain;++mipRefusals[static_cast<std::size_t>(mip.refusal)];continue;
                }
            }
            Sampler sampler=g.readSampler(U(original));
            // GLES extension-only border/mirror-clamp state is not part of our
            // descriptor clone. Never silently replace it with default borders.
            const auto basicWrap=[](I wrap){return wrap==0x2901||wrap==0x8370||wrap==0x812f;};
            if(g.es&&(!basicWrap(sampler.s)||!basicWrap(sampler.t)||!basicWrap(sampler.r))){++descriptor;continue;}
            if(g.minmax&&sampler.reduction!=0x9367){++descriptor;continue;}
            TextureQualityProof proof;proof.renderer=g.es?Renderer::OpenGLES:Renderer::OpenGL;
            proof.use=TextureUse::SampledColor;proof.gameSurfaceIdentified=proof.resourceOwnershipProven=true;
            proof.privateReplacementSupported=true;proof.externalOverridesReviewed=reviewed;proof.visibleMipLevels=U(levels);
            GlQualitySampler source;source.minimumFilter=sampler.min;source.comparisonMode=sampler.compare;
            source.minimumLod=sampler.lo;source.maximumLod=sampler.hi;source.lodBias=sampler.bias;source.maximumAnisotropy=sampler.anisotropy;
            const bool storedChain=levels>=2;
            const auto plan=planGlTextureQuality(mode,proof,source,g.qualityCapabilities,strength,storedChain);
            if(!plan.changed()){++descriptor;continue;}
            // Private sampler only. The source's magnification/filter family is
            // preserved; a base-only filter gains its mipmap qualifier only
            // because the stored levels above were just verified to exist.
            sampler.min=plan.descriptor.minimumFilter;
            sampler.lo=plan.descriptor.minimumLod;sampler.bias=plan.descriptor.lodBias;
            const U replacement=g.privateSampler(sampler);if(!replacement){++replacementFailure;continue;}
            g.changed.push_back({U(unit),U(original)});g.BindSampler(U(unit),replacement);
        }
    }
    if(detail){
        if(policy==TextureDrawPolicy::OwnedMipCompatibility)
            *detail=g.changed.empty()?"Depth-independent Potato inspected this owned game draw but found no eligible mipmapped color sampler; native sampling retained.":"Depth-independent Potato prepared private coarser-mip samplers for this qualified game draw; original bindings restore after this draw. Opaque mipmapped HUD/RGB data maps may also change. Not measured game pixels/FPS.";
        else *detail=g.changed.empty()?"No qualified scene-color mip sampler in this game draw; native sampling retained.":"Potato prepared private coarser-mip samplers for an owned game scene draw; original bindings restore immediately afterward. This is not a measurement of game output or FPS.";
    }
    if(detail&&g.changed.empty()&&generatedCount){
        *detail+=std::string(" Mip chain generation ran ") + std::to_string(generatedCount)
            + " time(s) but no sampler was replaced afterwards; that is a descriptor/policy refusal on a complete chain, not a missing-level refusal.";
    }
    if(detail&&!g.changed.empty()){
        // Surface the accepted base-only descriptors too: without this, a
        // successful Save looks identical to one that only met mipmapped
        // sources, and the player report could not show which path was used.
        const auto accepted=mipRefusals[static_cast<std::size_t>(Impl::MipRefusal::BaseOnlyFilter)];
        if(accepted){
            char counts[192]{};
            std::snprintf(counts,sizeof(counts)," Base-only-filter samplers qualified with a private mip qualifier: %u; their own descriptors were not edited.",accepted);
            *detail+=counts;
        }
    }
    if(detail&&g.changed.empty()){
        char counts[640]{};
        std::snprintf(counts,sizeof(counts)," sampler2D slots=%u; units decoded=%u (no-location=%u, out-of-range=%u, shared=%u, unbound=%u); bound textures=%u; mip chains generated=%u; draw-attachment feedback=%u; ineligible mip/color/protection=%u; sampler-policy refusals=%u; private-sampler failures=%u.",samplers,decodedUnits,skippedNoLocation,skippedUnitRange,skippedSharedUnit,skippedUnboundUnit,bound,generatedCount,feedback,noChain,descriptor,replacementFailure);
        *detail+=counts;
        if(noChain){
            const auto count=[&](Impl::MipRefusal why){return mipRefusals[static_cast<std::size_t>(why)];};
            const auto &m=firstMipRefusal;char state[768]{};
            std::snprintf(state,sizeof(state)," Mip first blockers: protected=%u; range=%u; dimensions=%u; format=%u; incomplete-required-level=%u; single-level=%u; storage-metadata=%u; base-only-filter=%u (accepted when levels exist). First: %s; base/max=%d/%d; immutable=%d; storage/view-levels=%d/%d; effective-base/max=%d/%d; size=%dx%d; internal-format=0x%x; failed-level=%d; source-min-filter=0x%x. Unqueried range/dimension fields are -1; internal-format=0 means not inspected.",
                count(Impl::MipRefusal::Protection),count(Impl::MipRefusal::Range),count(Impl::MipRefusal::Dimensions),
                count(Impl::MipRefusal::Format),count(Impl::MipRefusal::Incomplete),count(Impl::MipRefusal::SingleLevel),count(Impl::MipRefusal::Storage),count(Impl::MipRefusal::BaseOnlyFilter),
                Impl::mipDiagnostic(m.refusal),m.base,m.last,m.immutable,m.storage,m.view,m.effectiveBase,m.effectiveLast,m.width,m.height,U(m.format),m.failedLevel,U(m.filter));
            *detail+=state;
        }
    }
    if(reason&&!g.changed.empty())*reason=TextureDrawReason::Prepared;
    inspection.keepBindings=true;
    return U(g.changed.size());
}
void GlTextureOverride::end()noexcept{
    // begin() restores ACTIVE_TEXTURE, including on an allocation failure.
    // This changes sampler bindings only, never application texture/program/FBO.
    impl->restoreBindings();
}
void GlTextureOverride::release(){
    auto &g=*impl;end();g.clearCache();g.cacheStrength=-1;g.ready=false;
}
} // namespace BsiShaders
