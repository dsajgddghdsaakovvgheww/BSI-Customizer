#!/usr/bin/env bash
# Rename the remaining "enigma" names in a shader-DLL checkout so it matches
# shader_common.h / shader_tex.c / shader_config.c.
#
#   ./rename-project.sh [/path/to/shader-dll]
#
# Run it ONCE at the project root, after dropping in the three files from this
# folder. It renames the remaining source files and rewrites identifiers,
# include guards and the build list.
set -euo pipefail

ROOT="${1:-.}"
cd "$ROOT"

say() { printf '  %s\n' "$1"; }

# 1. rename the files that still carry the old name -------------------------
for pair in \
    enigma_main.c:shader_main.c \
    enigma_fx.c:shader_fx.c \
    enigma_s1_license.c:shader_license.c \
    enigma.def:shader.def
do
    old="${pair%%:*}"; new="${pair##*:}"
    if [ -f "$old" ]; then
        mv -v "$old" "$new"
        say "$old -> $new"
    fi
done

# 2. rewrite identifiers/strings in every remaining source ------------------
FILES=$(grep -rIl -i 'enigma' \
        --include='*.c' --include='*.h' --include='*.def' \
        --include='CMakeLists.txt' --include='*.rc' --include='*.qml' . || true)

if [ -n "$FILES" ]; then
    # ENIGMA_ first, then Enigma (PascalCase symbols), then enigma_/enigma.
    # Order matters: the case-insensitive pass alone would flatten the macros.
    #
    # shellcheck disable=SC2086
    sed -i \
        -e 's/ENIGMA_/SHADER_/g' \
        -e 's/Enigma/Shader/g' \
        -e 's/enigma_/shader_/g' \
        -e 's/enigma/shader/g' \
        $FILES
    say "rewrote identifiers in:"
    printf '    %s\n' $FILES
fi

# 3. report anything left ---------------------------------------------------
LEFT=$(grep -rIn -i 'enigma' . --exclude-dir=.git || true)
if [ -n "$LEFT" ]; then
    echo
    echo "Still mentions the old name (review by hand):"
    echo "$LEFT"
fi

echo
echo "Done. Rebuild with your normal CMake command."
echo "NOTE: the DLL now reads %ProgramData%\\shader.ini and writes its status/log"
echo "      files under %ProgramData%\\shader\\. Existing settings in the old"
echo "      location are not picked up — copy them over, or change SHADER_INI_PATH"
echo "      back to the old file name."
