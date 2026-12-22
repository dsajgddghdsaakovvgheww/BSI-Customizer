#!/usr/bin/env python3
"""Contract test for scripts/Find-PotatoStatus.cmd (the "where is that file" helper).

The user asked what "the app prints one line at launch" means. It is a stderr line,
and a Windows GUI app has no console, so the helper — not the line — is the usable
answer. This test pins the parts that actually matter:

* it reads the folder Qt really uses (%LOCALAPPDATA%\\BSICustomizer\\Shaders);
* it picks the NEWEST *.json.token, which is the one the running instance updates;
* it never writes, deletes, renames or launches anything;
* it refuses honestly when the folder or the file is missing, instead of printing
  an empty verdict;
* it still shows the raw JSON if Python is absent, so the evidence is never lost.
"""
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
HELPER = ROOT / "scripts" / "Find-PotatoStatus.cmd"


def main():
    text = HELPER.read_text(encoding="utf-8")
    lowered = text.lower()

    # 1. The path must match what the bridge actually uses:
    #    QStandardPaths::GenericConfigLocation + "BSICustomizer/Shaders" + hash + ".json.token"
    assert "%LOCALAPPDATA%\\BSICustomizer\\Shaders" in text, "wrong config folder"
    bridge = (ROOT / "src" / "shaders" / "ShaderBridge.cpp").read_text(encoding="utf-8")
    assert 'QStringLiteral("BSICustomizer/Shaders/")' in bridge
    assert '.json")' in bridge and 'QStringLiteral(".token")' in bridge, \
        "the bridge names the file <hash>.json.token"
    assert ".json.token" in text, "the helper must glob the real suffix"

    # 2. Newest wins: several instances leave several tokens.
    assert re.search(r"dir /b /o-d", lowered), "must sort by date, descending"
    assert "if not defined NEWEST set \"NEWEST=%%F\"" in text, "must take only the first"

    # 3. Read-only. No writes, deletes, renames or player launches anywhere.
    for forbidden in ("del ", "rd ", "rmdir", "move ", "copy ", "ren ", "start ",
                      ">\"%filedir%", "mkdir", "hd-player"):
        assert forbidden not in lowered, f"the helper must stay read-only: {forbidden}"

    # 4. Honest zero paths: missing folder and missing file each say so.
    assert "NO FOLDER" in text and "NO TOKEN FILE" in text
    assert "goto :end" in lowered

    # 5. Python is optional; the raw JSON is printed before it is needed.
    type_index = text.index("type \"%FILEDIR%\\%NEWEST%\"")
    python_index = text.index("Analyze-PotatoStatus.py")
    assert type_index < python_index, "print the evidence before asking for Python"
    assert "the json above is already the evidence" in lowered, "say so if Python is missing"

    # 6. It must not invent a verdict of its own.
    for word in ("works", "success", "fixed", "verified"):
        assert word not in lowered, f"the helper must not claim '{word}' itself"

    print("PASS: the status-file helper looks in the folder the bridge really writes to, "
          "takes the newest token, stays strictly read-only, explains a missing folder or "
          "file instead of printing an empty verdict, shows the raw JSON when Python is "
          "absent, and claims nothing on its own")
    print("LIMIT: source contract only; it cannot be executed here, and the verdict it "
          "prints comes from Analyze-PotatoStatus.py, not from this script")
    return 0


if __name__ == "__main__":
    sys.exit(main())
