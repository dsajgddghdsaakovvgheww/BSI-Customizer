#ifndef STUB_WINDOWS_H
#define STUB_WINDOWS_H
#include <stddef.h>
#include <stdio.h>
#include <wchar.h>
#include <stdint.h>

#define WINAPI
#define APIENTRY
#define CALLBACK
#define MAX_PATH 260
#define TRUE 1
#define FALSE 0
typedef int BOOL;
typedef int BOOLEAN;
typedef long LONG;
typedef unsigned long DWORD;
typedef unsigned short WORD;
typedef unsigned int UINT;
typedef unsigned char BYTE;
typedef void *HANDLE;
typedef void *HMODULE;
typedef void *HGLRC;
typedef void *HWND;
typedef void *HDC;
typedef void *HICON;
typedef const wchar_t *LPCWSTR;
typedef wchar_t *LPWSTR;

typedef struct { volatile long lock; } SRWLOCK;
#define SRWLOCK_INIT {0}
static inline void AcquireSRWLockExclusive(SRWLOCK *l) { (void)l; }
static inline void ReleaseSRWLockExclusive(SRWLOCK *l) { (void)l; }
static inline void AcquireSRWLockShared(SRWLOCK *l) { (void)l; }
static inline void ReleaseSRWLockShared(SRWLOCK *l) { (void)l; }

typedef struct { int x; } CRITICAL_SECTION;
static inline void InitializeCriticalSection(CRITICAL_SECTION *c) { (void)c; }
static inline void EnterCriticalSection(CRITICAL_SECTION *c) { (void)c; }
static inline void LeaveCriticalSection(CRITICAL_SECTION *c) { (void)c; }

#define InterlockedIncrement(p)  __sync_add_and_fetch((p), 1)
#define InterlockedDecrement(p)  __sync_sub_and_fetch((p), 1)
#define InterlockedExchange(p,v) __sync_lock_test_and_set((p),(v))
#define InterlockedCompareExchange(p,ex,co) __sync_val_compare_and_swap((p),(co),(ex))

/* file / env */
#define GENERIC_WRITE 0x40000000
#define CREATE_ALWAYS 2
#define FILE_ATTRIBUTE_NORMAL 0x80
#define MOVEFILE_REPLACE_EXISTING 0x1
#define MOVEFILE_WRITE_THROUGH 0x8
#define INVALID_HANDLE_VALUE ((HANDLE)(intptr_t)-1)
DWORD GetEnvironmentVariableW(const wchar_t*, wchar_t*, DWORD);
BOOL CreateDirectoryW(const wchar_t*, void*);
HANDLE CreateFileW(const wchar_t*, DWORD, DWORD, void*, DWORD, DWORD, HANDLE);
BOOL WriteFile(HANDLE, const void*, DWORD, DWORD*, void*);
BOOL CloseHandle(HANDLE);
BOOL MoveFileExW(const wchar_t*, const wchar_t*, DWORD);
DWORD GetCurrentProcessId(void);

/* power / input tweaks */
#define ES_CONTINUOUS       0x80000000
#define ES_SYSTEM_REQUIRED  0x1
#define ES_DISPLAY_REQUIRED 0x2
DWORD SetThreadExecutionState(DWORD);
#define SPI_GETMOUSE 0x0003
#define SPI_SETMOUSE 0x0004
BOOL SystemParametersInfoA(UINT, UINT, void*, UINT);

int _snwprintf(wchar_t*, size_t, const wchar_t*, ...);
FILE *_wfopen(const wchar_t*, const wchar_t*);
#endif
/* MSVC keywords used by the sources */
#ifndef __cdecl
#define __cdecl
#endif
#ifndef __declspec
#define __declspec(x)
#endif
#ifndef __stdcall
#define __stdcall
#endif
#define FILE_APPEND_DATA 0x4
#define FILE_SHARE_READ  0x1
#define FILE_SHARE_WRITE 0x2
#define OPEN_ALWAYS 4
#define CREATE_NEW 1
#define FILE_END 2
int _snprintf(char*, size_t, const char*, ...);
int _vsnprintf(char*, size_t, const char*, __builtin_va_list);
unsigned long long GetTickCount64(void);
