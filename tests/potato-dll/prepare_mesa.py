"""Prepare only the hash-pinned Mesa software WGL provider as test data."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import sys

import prepare


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--work", required=True, type=Path)
    parser.add_argument("--sevenzip", default=shutil.which("7z") or "7z")
    args = parser.parse_args()
    work = args.work
    work.mkdir(parents=True, exist_ok=False)
    archive = work / "mesa.7z"
    prepare.download(prepare.MESA_URL, archive, prepare.MESA_BYTES, prepare.MESA_SHA256)
    mesa_dir = work / "mesa"
    mesa_dir.mkdir()
    subprocess.run([args.sevenzip, "x", "-y", "-o" + str(mesa_dir), str(archive), "x64/*"],
                   check=True, timeout=90, stdout=subprocess.DEVNULL)
    candidates = list(mesa_dir.rglob("opengl32.dll"))
    if len(candidates) != 1 or "x64" not in candidates[0].parts:
        raise RuntimeError("pinned Mesa package lacks a unique x64 opengl32 provider")
    provider = candidates[0].parent
    dlls = [{"name": p.name, "sha256": prepare.sha(p.read_bytes())}
            for p in sorted(provider.glob("*.dll"))]
    if not any(x["name"].lower() == "opengl32.dll" for x in dlls):
        raise RuntimeError("pinned Mesa provider inventory is incomplete")
    manifest = {
        "mesaArchiveSha256": prepare.MESA_SHA256,
        "mesaProviderDirectory": str(provider.resolve()),
        "mesaDlls": dlls,
        "execution": "none; provider prepared as data only",
    }
    (work / "manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    archive.unlink()
    print("PASS: pinned Mesa llvmpipe WGL provider verified and prepared as data only")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as error:
        # Do not report source paths, URLs, or downloaded bytes.
        print("Mesa preparation failed: " + type(error).__name__, file=sys.stderr)
        raise SystemExit(1)
