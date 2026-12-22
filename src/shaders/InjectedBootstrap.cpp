// Ordinary-DLL injection bootstrap for the potato graphics path.
// DllMain only starts a worker; window discovery, Runtime setup and hook scans
// all happen after loader-lock callbacks have returned. This is intentionally
// not a version.dll proxy and exports/forwards no Windows version APIs.
#include "Runtime.h"
#include "PotatoControlProtocol.h"

#ifdef _WIN32
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <windows.h>
#include <algorithm>
#include <cwchar>

namespace {
using namespace BsiShaders;
struct WindowChoice { HWND hwnd=nullptr; long long area=0; };
BOOL CALLBACK considerWindow(HWND hwnd,LPARAM parameter){
    auto *choice=reinterpret_cast<WindowChoice*>(parameter);
    DWORD process=0;GetWindowThreadProcessId(hwnd,&process);
    if(process!=GetCurrentProcessId()||!IsWindowVisible(hwnd)||GetWindow(hwnd,GW_OWNER))return TRUE;
    RECT rectangle{};if(!GetWindowRect(hwnd,&rectangle))return TRUE;
    const long long width=std::max<LONG>(0,rectangle.right-rectangle.left);
    const long long height=std::max<LONG>(0,rectangle.bottom-rectangle.top);
    const long long area=width*height;
    if(area>choice->area){choice->hwnd=hwnd;choice->area=area;}
    return TRUE;
}
HWND playerWindow(){
    WindowChoice choice;EnumWindows(considerWindow,reinterpret_cast<LPARAM>(&choice));
    return choice.hwnd;
}
DWORD WINAPI controlPipeWorker(void*){
    wchar_t name[96]{};
    if(std::swprintf(name,sizeof(name)/sizeof(name[0]),L"\\.\pipe\BSI-Potato-%lu",GetCurrentProcessId())<0)return 0;
    for(;;){
        HANDLE pipe=CreateNamedPipeW(name,PIPE_ACCESS_DUPLEX,
            PIPE_TYPE_BYTE|PIPE_READMODE_BYTE|PIPE_WAIT|PIPE_REJECT_REMOTE_CLIENTS,
            1,DWORD(sizeof(PotatoControlPacket)),DWORD(sizeof(std::uint32_t)),5000,nullptr);
        if(pipe==INVALID_HANDLE_VALUE){Sleep(250);continue;}
        const BOOL connected=ConnectNamedPipe(pipe,nullptr)||GetLastError()==ERROR_PIPE_CONNECTED;
        PotatoControlPacket packet{};DWORD total=0;const DWORD packetSize=DWORD(sizeof(packet));
        std::uint32_t acknowledgement=0;
        if(connected){
            while(total<packetSize){
                DWORD received=0;
                if(!ReadFile(pipe,reinterpret_cast<unsigned char*>(&packet)+total,
                             packetSize-total,&received,nullptr)||!received)break;
                total+=received;
            }
        }
        if(total==packetSize&&packet.magic==potatoControlMagic&&packet.version==potatoControlVersion
           &&packet.bytes==std::uint16_t(sizeof(packet))&&packet.enabled<=1&&packet.reviewed<=1
           &&packet.strength>=0&&packet.strength<=100){
            auto &runtime=Runtime::instance();auto settings=runtime.texture();
            settings.enabled=packet.enabled!=0;settings.externalOverridesReviewed=packet.reviewed!=0;
            settings.strength=packet.strength;
            settings.drawPolicy=TextureDrawPolicy::OwnedMipCompatibility;
            runtime.setTexture(settings);acknowledgement=1;
        }
        if(connected){DWORD written=0;WriteFile(pipe,&acknowledgement,DWORD(sizeof(acknowledgement)),&written,nullptr);}
        DisconnectNamedPipe(pipe);CloseHandle(pipe);
    }
}
bool isHdPlayer(){
    wchar_t path[32768]{};const DWORD length=GetModuleFileNameW(nullptr,path,DWORD(sizeof(path)/sizeof(path[0])));
    if(!length||length>=sizeof(path)/sizeof(path[0]))return false;
    const wchar_t *base=path;
    for(const wchar_t *p=path;*p;++p)if(*p==L'\\'||*p==L'/')base=p+1;
    return _wcsicmp(base,L"HD-Player.exe")==0;
}
DWORD WINAPI bootstrapInjectedModule(void*){
    if(!isHdPlayer())return 0;
    HANDLE control=CreateThread(nullptr,0,&controlPipeWorker,nullptr,0,nullptr);
    if(control)CloseHandle(control);
    auto &runtime=BsiShaders::Runtime::instance();
    runtime.configureRenderer(BsiShaders::RendererFamily::Automatic);
    // Runtime defaults to Off. The UI's validated local-pipe packet applies
    // saved on/off and strength values once the settings page attaches.
    HWND last=nullptr;
    for(;;){
        const HWND found=playerWindow();
        if(found){
            if(found!=last){last=found;runtime.start(std::uintptr_t(found));}
            Sleep(1000);
            const HWND current=playerWindow();
            if(current&&current!=last){last=current;runtime.setWindow(std::uintptr_t(current));}
        }else{
            runtime.waiting(false,"Injected Potato module is waiting for the HD-Player window; effects remain off.");
            Sleep(500);
        }
    }
    return 0;
}
}

extern "C" BOOL WINAPI DllMain(HINSTANCE instance,DWORD reason,LPVOID){
    if(reason==DLL_PROCESS_ATTACH){
        DisableThreadLibraryCalls(instance);
        HANDLE worker=CreateThread(nullptr,0,&bootstrapInjectedModule,nullptr,0,nullptr);
        if(worker)CloseHandle(worker);
    }
    return TRUE;
}
#endif
