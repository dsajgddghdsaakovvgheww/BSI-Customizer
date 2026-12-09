#!/usr/bin/env bash
# Build BSI Customizer on Linux and run its built-in self-test headless.
#
# Usage:
#   scripts/linux-build-and-selftest.sh [build-dir]
#
# Point it at a Qt 6.5+ SDK (Core, Gui, Network, Qml, Quick, QuickControls2,
# Svg and Multimedia) with CMAKE_PREFIX_PATH or QT_ROOT_DIR, for example:
#
#   CMAKE_PREFIX_PATH=/opt/Qt/6.8.3/gcc_64 scripts/linux-build-and-selftest.sh
#
# With neither variable set it configures against whatever Qt6 the system
# CMake package registry provides. The self-test needs no player EXE, no
# network and no display; it runs under the offscreen QPA platform.
set -euo pipefail

repo_dir="$(cd "$(dirname "$0")/.." && pwd)"
build_dir="${1:-$repo_dir/build-linux}"
prefix="${CMAKE_PREFIX_PATH:-${QT_ROOT_DIR:-}}"

cd "$repo_dir"
cmake_args=(-S . -B "$build_dir" -DCMAKE_BUILD_TYPE=Release)
if [ -n "$prefix" ]; then
    cmake_args+=("-DCMAKE_PREFIX_PATH=$prefix")
fi
cmake "${cmake_args[@]}"
cmake --build "$build_dir" --parallel

run_dir="$build_dir/selftest"
mkdir -p "$run_dir"
cd "$run_dir"

qt_env=()
if [ -n "$prefix" ] && [ -d "$prefix/qml" ]; then
    qt_env=("env" "QML_IMPORT_PATH=$prefix/qml" "QML2_IMPORT_PATH=$prefix/qml")
fi

"${qt_env[@]}" \
    QT_QPA_PLATFORM=offscreen \
    QSG_RHI_BACKEND=software \
    BSI_NO_UPDATER=1 \
    "$build_dir/BSI-Customizer" --selftest
