#!/usr/bin/env python3
"""Nightweb UI patcher for HD-Player.exe (scan, backup, in-place replace, verify).

Scope: only the resources listed in TARGETS, for the build whose SHA-256 is in
EXPECTED_SHA256. Each replacement must fit in the zlib slot of the original
resource; the EXE never grows and the original file is never modified.

Commands:
  scan     <exe>                     list targets and their slot sizes
  backup   <exe>                     make a verified backup next to the EXE
  patch    <exe> <replacements_dir>  write <exe-stem>.patched.exe and verify it
  restore  <backup> <exe>            copy a verified backup back over the EXE
"""
import hashlib
import os
import shutil
import struct
import sys
import time
import zlib

EXPECTED_SHA256 = "b373ad8ce5dbc6b1e605b3c153d20b69bf5769b7ff82f896291e4844ab418efd"

# name -> (zlib data offset in the EXE, original decoded size). From resource-index.txt.
TARGETS = {
    "UiButton.qml": (14542242, 4418),
    "UiSlider.qml": (15027528, 3727),
    "UiComboBox.qml": (15028485, 4939),
    "UiImageComboBox.qml": (14900657, 5861),
    "UiMultiTextComboBox.qml": (15014619, 6795),
}


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def slot_length(data, off):
    """Compressed length of the zlib stream at off (its own end, not the header)."""
    d = zlib.decompressobj()
    d.decompress(data[off:off + 4000000])
    if not d.eof:
        raise ValueError("zlib stream at %d did not end" % off)
    return (min(4000000, len(data) - off)) - len(d.unused_data)


def check_pe(data):
    if data[:2] != b"MZ":
        raise ValueError("not an MZ file")
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    if data[pe:pe + 4] != b"PE\0\0":
        raise ValueError("PE signature missing")


def cmd_scan(exe):
    data = open(exe, "rb").read()
    check_pe(data)
    print("sha256", sha256_file(exe), "(expected)" if sha256_file(exe) == EXPECTED_SHA256 else "(DIFFERENT build)")
    for name, (off, size) in TARGETS.items():
        hdr = struct.unpack(">I", data[off - 4:off])[0]
        slot = slot_length(data, off)
        ok = "ok" if hdr == size else "HEADER MISMATCH"
        print("%-26s off=%d decoded=%d slot=%d %s" % (name, off, size, slot, ok))


def cmd_backup(exe):
    stamp = time.strftime("%Y%m%d-%H%M%S")
    target = "%s.bak-%s" % (exe, stamp)
    if os.path.exists(target):
        raise SystemExit("backup exists, refusing to overwrite: " + target)
    shutil.copy2(exe, target)
    if sha256_file(target) != sha256_file(exe):
        os.remove(target)
        raise SystemExit("backup does not match original; removed")
    print("backup:", target)
    return target


def cmd_restore(backup, exe):
    if sha256_file(backup) == "":
        raise SystemExit("backup unreadable")
    shutil.copy2(backup, exe)
    if sha256_file(exe) != sha256_file(backup):
        raise SystemExit("restore verification failed")
    print("restored", exe)


def cmd_patch(exe, rep_dir):
    if sha256_file(exe) != EXPECTED_SHA256:
        raise SystemExit("EXE is not the expected build; refusing to patch")
    data = bytearray(open(exe, "rb").read())
    check_pe(data)
    plan = []
    for name, (off, size) in TARGETS.items():
        src = os.path.join(rep_dir, name)
        if not os.path.exists(src):
            print("skip (no replacement):", name)
            continue
        new = open(src, "rb").read()
        packed = zlib.compress(new, 9)
        slot = slot_length(bytes(data), off)
        if len(packed) > slot:
            raise SystemExit("%s does not fit its slot (%d > %d); no growth allowed" % (name, len(packed), slot))
        plan.append((name, off, len(new), packed, slot, new))

    out = bytearray(data)
    for name, off, newsize, packed, slot, _ in plan:
        out[off - 4:off] = struct.pack(">I", newsize)
        out[off:off + slot] = packed + b"\0" * (slot - len(packed))

    base, ext = os.path.splitext(exe)
    patched = base + ".patched" + ext
    tmp = patched + ".tmp"
    with open(tmp, "wb") as f:
        f.write(out)
    # Verify the copy before it is accepted.
    check = open(tmp, "rb").read()
    check_pe(check)
    for name, off, newsize, packed, slot, new in plan:
        if struct.unpack(">I", check[off - 4:off])[0] != newsize:
            os.remove(tmp)
            raise SystemExit("header check failed for " + name)
        d = zlib.decompressobj()
        if d.decompress(check[off:off + slot]) != new:
            os.remove(tmp)
            raise SystemExit("content check failed for " + name)
    os.replace(tmp, patched)
    print("patched copy:", patched)
    for name, *_ in plan:
        print("  replaced", name)
    print("original untouched; Authenticode signature will NOT validate on the copy")


if __name__ == "__main__":
    if len(sys.argv) < 3:
        print(__doc__)
        sys.exit(2)
    cmd, args = sys.argv[1], sys.argv[2:]
    if cmd == "scan":
        cmd_scan(args[0])
    elif cmd == "backup":
        cmd_backup(args[0])
    elif cmd == "patch":
        cmd_patch(args[0], args[1])
    elif cmd == "restore":
        cmd_restore(args[0], args[1])
    else:
        print(__doc__)
        sys.exit(2)
