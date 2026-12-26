#!/usr/bin/env bash
# Build potato_graphics.cpp into opengl32.dll.
#
# MSVC cannot build this file: the 359 exports are x86-64 inline asm stubs and
# the export table comes from a COFF .drectve section. Use MinGW-w64, or zig's
# bundled MinGW-w64 (no install needed: pip install ziglang).
set -euo pipefail
cd "$(dirname "$0")"

SRC=potato_graphics.cpp
OUT=${1:-opengl32.dll}

if command -v x86_64-w64-mingw32-g++ >/dev/null; then
  CXX=x86_64-w64-mingw32-g++
  echo "using $($CXX --version | head -1)"
  "$CXX" -std=c++17 -O2 -D_WIN32_WINNT=0x0601 -DWIN32_LEAN_AND_MEAN \
    -shared -static -static-libgcc -static-libstdc++ \
    -Wl,--nxcompat -Wl,--dynamicbase \
    -o "$OUT" "$SRC" -luser32 -lkernel32
  command -v x86_64-w64-mingw32-strip >/dev/null && x86_64-w64-mingw32-strip --strip-unneeded "$OUT"
elif python3 -c 'import ziglang' 2>/dev/null; then
  ZIG="$(python3 -c 'import ziglang,os;print(os.path.join(os.path.dirname(ziglang.__file__),"zig"))')"
  echo "using zig $("$ZIG" version)"
  # -Wno-error=date-time: the source logs __DATE__/__TIME__ on purpose.
  "$ZIG" c++ -target x86_64-windows-gnu -std=c++17 -O2 \
    -Wno-error=date-time -D_WIN32_WINNT=0x0601 -DWIN32_LEAN_AND_MEAN \
    -shared -o "$OUT" "$SRC" -luser32
else
  echo "need x86_64-w64-mingw32-g++ (apt install g++-mingw-w64-x86-64)" >&2
  echo "   or zig: python3 -m pip install ziglang" >&2
  exit 1
fi

ls -l "$OUT"
python3 - "$OUT" <<'PY'
import sys
try:
    import pefile
except ImportError:
    print("(pefile not installed, skipping export verification)")
    sys.exit(0)
pe = pefile.PE(sys.argv[1], fast_load=True)
pe.parse_data_directories(directories=[pefile.DIRECTORY_ENTRY['IMAGE_DIRECTORY_ENTRY_EXPORT']])
names = {e.name.decode() for e in pe.DIRECTORY_ENTRY_EXPORT.symbols if e.name}
need = ["wglSwapBuffers", "wglGetProcAddress", "wglCreateContext", "wglMakeCurrent",
        "glBindTexture", "glDrawElements", "glDrawArrays", "glTexImage2D",
        "glTexParameterf", "glGetError", "glGetString", "glGetIntegerv"]
missing = [n for n in need if n not in names]
print(f"{len(names)} exports, machine 0x{pe.FILE_HEADER.Machine:x}")
if missing:
    sys.exit("missing exports: " + ", ".join(missing))
print("all required exports present")
PY
