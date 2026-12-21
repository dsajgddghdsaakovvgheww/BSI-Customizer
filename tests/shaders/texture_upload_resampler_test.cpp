#include "TextureUploadResampler.h"
#include <cassert>
#include <cstdint>
#include <cstdlib>
#include <vector>
using namespace BsiShaders;

int main(){
    constexpr int width=65,height=64,bpp=3,stride=196;
    std::vector<std::uint8_t> source(std::size_t(stride)*height,0xcd);
    for(int y=0;y<height;++y)for(int x=0;x<width;++x){
        auto *p=source.data()+std::size_t(y)*stride+std::size_t(x)*bpp;
        p[0]=std::uint8_t((x/4%2)?240:16);p[1]=std::uint8_t((y/4%2)?220:24);p[2]=std::uint8_t((x+y)%256);
    }
    std::vector<std::uint8_t> full,half,none;
    assert(resampleTextureUpload(source.data(),width,height,bpp,stride,100,&full));
    assert(resampleTextureUpload(source.data(),width,height,bpp,stride,50,&half));
    assert(!resampleTextureUpload(source.data(),width,height,bpp,stride,0,&none));
    assert(full.size()==source.size()&&half.size()==source.size());
    std::uint64_t changed=0;
    for(int y=0;y<height;++y){
        for(int x=0;x<width*bpp;++x){
            const auto i=std::size_t(y)*stride+x;
            if(full[i]!=source[i])++changed;
            const int expected=(int(source[i])+int(full[i])+1)/2;
            assert(std::abs(int(half[i])-expected)<=1);
        }
        for(int x=width*bpp;x<stride;++x){
            const auto i=std::size_t(y)*stride+x;
            assert(full[i]==source[i]&&half[i]==source[i]);
        }
    }
    assert(changed>0);

    // The live uploader refuses translucent images; this helper still preserves
    // alpha exactly when all channels are opaque, including after interpolation.
    constexpr int rgba=4,rgbaStride=64*rgba;
    std::vector<std::uint8_t> opaque(std::size_t(rgbaStride)*64,255),out;
    for(int y=0;y<64;++y)for(int x=0;x<64;++x){auto *p=opaque.data()+std::size_t(y)*rgbaStride+x*rgba;
        p[0]=std::uint8_t(x*4);p[1]=std::uint8_t(y*4);p[2]=std::uint8_t((x^y)*4);}
    assert(resampleTextureUpload(opaque.data(),64,64,rgba,rgbaStride,100,&out));
    for(int y=0;y<64;++y)for(int x=0;x<64;++x)assert(out[std::size_t(y)*rgbaStride+x*rgba+3]==255);

    assert(!resampleTextureUpload(source.data(),63,height,bpp,stride,100,&none));
    assert(!resampleTextureUpload(source.data(),width,height,bpp,width*bpp-1,100,&none));
    assert(!resampleTextureUpload(nullptr,width,height,bpp,stride,100,&none));
    return 0;
}
