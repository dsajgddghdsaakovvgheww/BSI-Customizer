#pragma once
#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <cstring>
#include <vector>

namespace BsiShaders {
// ENIGMA's texmud_resample_rgba shape: box-average to the selected mip-like
// scale, then bilinearly restore the upload dimensions. BSI uses fixed level 4
// (the source's default texlevel is 75, clamped to level 4) and adds one new
// control: opacity blends the untouched upload with that exact result.
inline bool resampleTextureUpload(const std::uint8_t *source,int width,int height,int bpp,
                                  int rowStride,int opacity,std::vector<std::uint8_t> *output){
    if(!source||!output||width<64||height<64||width>2048||height>2048
       ||(bpp!=3&&bpp!=4)||opacity<1||opacity>100)return false;
    constexpr int level=4;
    const int divisor=1<<level;
    int smallWidth=width/divisor,smallHeight=height/divisor;
    smallWidth=(std::max)(4,smallWidth);smallHeight=(std::max)(4,smallHeight);
    if(smallWidth>=width||smallHeight>=height||rowStride<width*bpp)return false;
    const auto outputSize=std::size_t(rowStride)*std::size_t(height);
    const auto smallSize=std::size_t(smallWidth)*std::size_t(smallHeight)*std::size_t(bpp);
    if(outputSize>64u*1024u*1024u||smallSize>64u*1024u*1024u)return false;
    try{
        output->resize(outputSize);
        std::memcpy(output->data(),source,outputSize);
        std::vector<std::uint8_t> small(smallSize);
        for(int dy=0;dy<smallHeight;++dy){
            const int y0=(dy*height)/smallHeight,y1=(std::max)(y0+1,((dy+1)*height)/smallHeight);
            for(int dx=0;dx<smallWidth;++dx){
                const int x0=(dx*width)/smallWidth,x1=(std::max)(x0+1,((dx+1)*width)/smallWidth);
                std::uint32_t accum[4]={0,0,0,0},count=0;
                for(int sy=y0;sy<y1;++sy){
                    const auto *row=source+std::size_t(sy)*std::size_t(rowStride);
                    for(int sx=x0;sx<x1;++sx){
                        const auto *pixel=row+std::size_t(sx)*std::size_t(bpp);
                        for(int channel=0;channel<bpp;++channel)accum[channel]+=pixel[channel];
                        ++count;
                    }
                }
                auto *pixel=small.data()+(std::size_t(dy)*smallWidth+dx)*bpp;
                for(int channel=0;channel<bpp;++channel)pixel[channel]=std::uint8_t(accum[channel]/(count?count:1));
            }
        }
        const float amount=float(opacity)/100.f;
        for(int y=0;y<height;++y){
            float gy=(float(y)+.5f)*float(smallHeight)/float(height)-.5f;
            if(gy<0.f)gy=0.f;
            const int iy0=int(gy),iy1=(std::min)(iy0+1,smallHeight-1);const float fy=gy-float(iy0);
            auto *dstRow=output->data()+std::size_t(y)*std::size_t(rowStride);
            const auto *srcRow=source+std::size_t(y)*std::size_t(rowStride);
            for(int x=0;x<width;++x){
                float gx=(float(x)+.5f)*float(smallWidth)/float(width)-.5f;
                if(gx<0.f)gx=0.f;
                const int ix0=int(gx),ix1=(std::min)(ix0+1,smallWidth-1);const float fx=gx-float(ix0);
                for(int channel=0;channel<bpp;++channel){
                    const auto at=[&](int sx,int sy){return float(small[(std::size_t(sy)*smallWidth+sx)*bpp+channel]);};
                    const float top=at(ix0,iy0)*(1.f-fx)+at(ix1,iy0)*fx;
                    const float bottom=at(ix0,iy1)*(1.f-fx)+at(ix1,iy1)*fx;
                    const float filtered=top*(1.f-fy)+bottom*fy;
                    const float original=float(srcRow[std::size_t(x)*bpp+channel]);
                    const int value=int(original*(1.f-amount)+filtered*amount+.5f);
                    dstRow[std::size_t(x)*bpp+channel]=std::uint8_t((std::max)(0,(std::min)(255,value)));
                }
            }
        }
        return true;
    }catch(...){output->clear();return false;}
}
} // namespace BsiShaders
