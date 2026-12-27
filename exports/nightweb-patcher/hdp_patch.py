#!/usr/bin/env python3
"""Nightweb UI patcher for HD-Player.exe (scan, backup, in-place replace, verify).

Scope: only the resources listed in TARGETS, for the build whose SHA-256 is in
EXPECTED_SHA256. Each replacement must fit in the zlib slot of the original
resource; the EXE never grows.

Commands:
  scan     <exe>                     list targets and their slot sizes
  backup   <exe>                     make one verified backup next to the EXE
  apply    <exe> <replacements_dir>  patch the EXE IN PLACE (one backup kept)
  restore  <backup> <exe>            copy a verified backup back over the EXE

`apply` makes a backup only if none exists yet. If a backup already exists it
is reused, so you never end up with more than one backup from this tool.
Close the player before running `apply`, or Windows will refuse the write.
"""
import glob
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
    window = data[off:off + 4000000]
    d.decompress(window)
    if not d.eof:
        raise ValueError("zlib stream at %d did not end" % off)
    return len(window) - len(d.unused_data)


def check_pe(data):
    if data[:2] != b"MZ":
        raise ValueError("not an MZ file")
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    if data[pe:pe + 4] != b"PE\0\0":
        raise ValueError("PE signature missing")


def existing_backups(exe):
    return sorted(glob.glob(exe + ".bak-*"))


def make_backup(exe):
    stamp = time.strftime("%Y%m%d-%H%M%S")
    target = "%s.bak-%s" % (exe, stamp)
    if os.path.exists(target):
        raise SystemExit("backup exists, refusing to overwrite: " + target)
    shutil.copy2(exe, target)
    if sha256_file(target) != sha256_file(exe):
        os.remove(target)
        raise SystemExit("backup does not match original; removed")
    return target


def build_patched(data, rep_dir):
    """Return (patched bytes, list of replaced names). Raises on any problem."""
    check_pe(data)
    plan = []
    for name, (off, size) in TARGETS.items():
        src = os.path.join(rep_dir, name)
        if not os.path.exists(src):
            print("skip (no replacement):", name)
            continue
        new = open(src, "rb").read()
        packed = zlib.compress(new, 9)
        slot = slot_length(data, off)
        if len(packed) > slot:
            raise SystemExit("%s does not fit its slot (%d > %d); no growth allowed" % (name, len(packed), slot))
        plan.append((name, off, len(new), packed, slot, new))
    if not plan:
        raise SystemExit("no replacement files found in " + rep_dir)

    out = bytearray(data)
    for name, off, newsize, packed, slot, _ in plan:
        out[off - 4:off] = struct.pack(">I", newsize)
        out[off:off + slot] = packed + b"\0" * (slot - len(packed))

    check = bytes(out)
    check_pe(check)
    for name, off, newsize, packed, slot, new in plan:
        if struct.unpack(">I", check[off - 4:off])[0] != newsize:
            raise SystemExit("header check failed for " + name)
        if zlib.decompressobj().decompress(check[off:off + slot]) != new:
            raise SystemExit("content check failed for " + name)
    return check, [p[0] for p in plan]


def cmd_scan(exe):
    data = open(exe, "rb").read()
    check_pe(data)
    actual = sha256_file(exe)
    print("sha256", actual, "(expected)" if actual == EXPECTED_SHA256 else "(DIFFERENT build)")
    for name, (off, size) in TARGETS.items():
        hdr = struct.unpack(">I", data[off - 4:off])[0]
        slot = slot_length(data, off)
        ok = "ok" if hdr == size else "HEADER MISMATCH"
        print("%-26s off=%d decoded=%d slot=%d %s" % (name, off, size, slot, ok))


def cmd_backup(exe):
    target = make_backup(exe)
    print("backup:", target)


def cmd_apply(exe, rep_dir):
    if sha256_file(exe) != EXPECTED_SHA256:
        raise SystemExit("EXE is not the expected build; refusing to patch")
    data = open(exe, "rb").read()
    patched, names = build_patched(data, rep_dir)

    backups = existing_backups(exe)
    if backups:
        print("using existing backup:", backups[-1])
    else:
        print("backup:", make_backup(exe))

    tmp = exe + ".writing"
    with open(tmp, "wb") as f:
        f.write(patched)
    if sha256_file(tmp) != sha256_file_bytes(patched):
        os.remove(tmp)
        raise SystemExit("temp file did not verify; EXE not changed")
    try:
        os.replace(tmp, exe)
    except OSError as err:
        os.remove(tmp)
        raise SystemExit("could not write the EXE (is the player still running?): %s" % err)

    if sha256_file(exe) != sha256_file_bytes(patched):
        raise SystemExit("EXE read-back did not verify; restore the backup")
    print("patched in place:", exe)
    for n in names:
        print("  replaced", n)
    print("NOTE: the signature no longer validates; the player may ask to repair or update.")


def sha256_file_bytes(b):
    return hashlib.sha256(b).hexdigest()


def cmd_restore(backup, exe):
    shutil.copy2(backup, exe)
    if sha256_file(exe) != sha256_file(backup):
        raise SystemExit("restore verification failed")
    print("restored", exe)


if __name__ == "__main__":
    if len(sys.argv) < 3:
        print(__doc__)
        sys.exit(2)
    cmd, args = sys.argv[1], sys.argv[2:]
    if cmd == "scan":
        cmd_scan(args[0])
    elif cmd == "backup":
        cmd_backup(args[0])
    elif cmd == "apply" and len(args) == 2:
        cmd_apply(args[0], args[1])
    elif cmd == "restore" and len(args) == 2:
        cmd_restore(args[0], args[1])
    else:
        print(__doc__)
        sys.exit(2)
