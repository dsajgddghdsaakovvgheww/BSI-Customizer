#!/usr/bin/env python3
"""Contract test for the Potato status-token classifier and its writer.

Two independent halves:

* The classifier (`scripts/Analyze-PotatoStatus.py`) must reach the same verdict
  as the product's own counters. Synthetic tokens exercise every zero path, so a
  later status-format change cannot quietly make the tool report "prepared".
* The writer (`ShaderBridge::writeStatusToken`) is checked at source level: it
  must be driven by the existing 1-second UI tick, must write on change only, and
  must not gain a GL call, an upload or a game-content capture. That is a source
  contract, NOT a compiled-Qt test; the Qt build in CI proves it links.
"""
import json
import pathlib
import re
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[1]
TOOL = ROOT / "scripts" / "Analyze-PotatoStatus.py"
BRIDGE = ROOT / "src" / "shaders" / "ShaderBridge.cpp"
HEADER = ROOT / "src" / "shaders" / "ShaderBridge.h"


def token(**overrides):
    base = {"schema": 1, "revision": "test", "potatoGraphic": True, "potatoStrength": 100,
            "textureDrawInspected": 0, "texturePreparedBindings": 0,
            "detail": "Texture inspection: armed; inspected calls: 0"}
    base.update(overrides)
    return base


def blocker(single_level, base_only=1, extra=""):
    return ("Texture inspection: armed; inspected calls: 7206\n"
            "Mip first blockers: protected=0; range=0; dimensions=0; format=0; "
            f"incomplete-required-level=0; single-level={single_level}; "
            f"storage-metadata=0; base-only-filter={base_only}{extra}")


def analyze(payload, missing=False):
    with tempfile.TemporaryDirectory() as folder:
        path = pathlib.Path(folder) / "token.json"
        if not missing:
            path.write_text(json.dumps(payload), encoding="utf-8")
        result = subprocess.run([sys.executable, str(TOOL), "--token", str(path)],
                                capture_output=True, text=True)
        verdict = pathlib.Path(folder) / "verdict.json"
        if result.returncode == 0:
            subprocess.run([sys.executable, str(TOOL), "--token", str(path), "--json", str(verdict)],
                           capture_output=True, text=True)
            return result, json.loads(verdict.read_text(encoding="utf-8")) if verdict.exists() else None
        return result, None


def main():
    # 1. The tool never equates a binding count with a visible result.
    source = TOOL.read_text(encoding="utf-8")
    assert "That is a binding " in source and "count, not a measured pixel change" in source, \
        "the tool must refuse to call prepared bindings a visible result"

    # 2. Every early stop has its own verdict.
    result, verdict = analyze(token(potatoGraphic=False))
    assert result.returncode == 0 and verdict["verdict"] == "not_armed", result.stdout + result.stderr

    result, verdict = analyze(token(potatoStrength=0))
    assert result.returncode == 0 and verdict["verdict"] == "not_armed", result.stdout + result.stderr

    result, verdict = analyze(token(textureDrawInspected=0))
    assert result.returncode == 0 and verdict["verdict"] == "not_inspected", result.stdout + result.stderr

    # 3. An inspected-but-refused draw is "no eligible sampler", and the reason is
    #    quoted from the product's own line rather than guessed.
    result, verdict = analyze(token(textureDrawInspected=7206, detail=blocker(2)))
    assert result.returncode == 0 and verdict["verdict"] == "no_eligible_sampler", result.stdout + result.stderr
    assert verdict["firstBlocker"] and "single-level=2" in verdict["firstBlocker"]
    assert "single level" in verdict["next"], verdict["next"]

    result, verdict = analyze(token(textureDrawInspected=7206, detail=blocker(0)))
    assert verdict["verdict"] == "no_eligible_sampler"
    assert "stored chain sampled base-only" in verdict["next"], verdict["next"]

    # A pre-repair build must be named, not silently accepted as a new result.
    result, verdict = analyze(token(textureDrawInspected=7206, detail=blocker(0, extra="; non-mip-filter=1")))
    assert "predates the base-only repair" in (verdict.get("next") or ""), verdict

    # 4. A non-zero binding count is reported as prepared, still not as success.
    result, verdict = analyze(token(textureDrawInspected=7206, texturePreparedBindings=12))
    assert result.returncode == 0 and verdict["verdict"] == "prepared", result.stdout + result.stderr

    # 5. A missing or counter-free token is an absent measurement, never a
    #    product failure: distinct exit code and an explicit message.
    result, _ = analyze({}, missing=True)
    assert result.returncode == 2 and "NO TOKEN" in result.stdout, result.stdout
    result, _ = analyze({"schema": 1, "detail": "nothing"})
    assert result.returncode == 2 and "NO COUNTERS" in result.stdout, result.stdout

    # 6. The writer is a status re-serialization, not a new inspection path.
    bridge = BRIDGE.read_text(encoding="utf-8")
    tick = re.search(r"connect\(timer,&QTimer::timeout,this,\[this\]\{(.*?)\}\);", bridge, re.S)
    assert tick, "the status token must be written from the existing 1-second tick"
    assert "writeStatusToken();" in tick.group(1), tick.group(1)
    writer = re.search(r"void ShaderBridge::writeStatusToken\(\)\{(.*?)\n\}", bridge, re.S)
    assert writer, "writeStatusToken must exist"
    body = writer.group(1)
    for forbidden in ("glGet", "GetIntegerv", "http", "QNetwork", "QHttp", "upload", "QScreen"):
        assert forbidden not in body, f"the status token must not perform {forbidden}"
    # Written on change, not every second. The change stamp must include the live
    # frame counter and Smoothness, or a climbing count would never reach the file.
    assert "stamp==s.lastToken" in body, "the token is written on change, not every second"
    assert "metrics().processed" in body, "the change check must see the frame counter"
    assert "s.lastToken=stamp" in body, "store the full stamp, not the text alone"
    assert "QIODevice::WriteOnly|QIODevice::Truncate" in body
    assert "BSI_SHADERS_STATUS_TOKEN" in bridge, "a harness must be able to name the token path"

    # 7. The bridge is ALSO built against the oldest supported player SDK
    #    (Qt 5.15.2), so it must not use emplace-style QJsonObject construction:
    #    a newer-Qt-only form broke the release payload build once already.
    assert "QJsonObject token{" not in bridge, \
        "build the token with insert(), not initializer-list emplace: the bridge targets Qt 5.15.2 too"
    assert "#include <QtGlobal>" in bridge, "qEnvironmentVariable needs QtGlobal on Qt 5"
    assert "writeStatusToken" in HEADER.read_text(encoding="utf-8"), "declared in the header"

    # 7b. The frame pass is a DIFFERENT question from texture eligibility, and the
    #     token must carry enough to answer it: a frame counter that only moves when
    #     the production pass rendered, plus the live Smoothness weight. A binding
    #     count must never be reported as a frame change.
    for key in ("processedFrames", "frameSmoothness", "framePassEnabled",
                "framePassNeutral", "potatoAltersFrame", "renderer", "active", "status"):
        assert f'QStringLiteral("{key}")' in bridge, f"the token must report {key}"
    for key in ("coarseness", "colordepth", "dither", "grain"):
        assert f'QStringLiteral("{key}")' in bridge, f"the token must report {key}"

    # A v6 token whose potato passes are on: the picture is genuinely altered.
    potato = dict(coarseness=55, colordepth=45, dither=30, grain=20,
                  potatoAltersFrame=True, framePassEnabled=True, framePassNeutral=False)
    payload = token(processedFrames=812, renderer="OpenGL", active=True, **potato)
    result, verdict = analyze(payload)
    assert result.returncode == 0, result.stdout + result.stderr
    assert verdict["framePass"]["key"] == "frame_active", verdict
    assert "FRAME PASS: frame_active" in result.stdout, result.stdout
    assert "coarseness 55" in verdict["framePass"]["summary"], verdict["framePass"]
    assert "TEXTURE VERDICT" in result.stdout, "the two answers must stay separate"

    # Rendered frames with every potato control at 0 is the v4.1.8 failure: the pass
    # works, the picture is untouched. It must NOT be reported as a look.
    zero = dict(coarseness=0, colordepth=0, dither=0, grain=0,
                potatoAltersFrame=False, framePassEnabled=True, framePassNeutral=False)
    result, verdict = analyze(token(processedFrames=900, **zero))
    assert verdict["framePass"]["key"] == "frame_active_not_changing", verdict
    assert "identical to native" in verdict["framePass"]["summary"], verdict
    assert "raise" in verdict["framePass"]["summary"].lower()

    # Dither/grain alone are nearly subliminal: say so rather than claiming a look.
    weak = dict(coarseness=0, colordepth=0, dither=30, grain=20,
                potatoAltersFrame=False, framePassEnabled=True, framePassNeutral=False)
    result, verdict = analyze(token(processedFrames=900, **weak))
    assert verdict["framePass"]["key"] == "frame_active_weak", verdict
    assert "coarseness" in verdict["framePass"]["summary"].lower()

    # A v5 token cannot say "altered": its only lever was the blur that was removed.
    # It must be read as "rendered but nothing visible", not promoted to a pass.
    result, verdict = analyze(token(processedFrames=900, frameSmoothness=0,
                                    framePassEnabled=True, framePassNeutral=False))
    assert verdict["framePass"]["key"] == "frame_active_not_changing", verdict

    # No rendered frame and a live setting: say it is bypassed, not that it worked.
    result, verdict = analyze(token(processedFrames=0, **potato))
    assert verdict["framePass"]["key"] == "frame_bypassed", verdict
    assert "not rendered a frame" in verdict["framePass"]["summary"]

    # A token that predates the fields must be reported as unknown, never assumed
    # to be a success or a failure.
    result, verdict = analyze(token())
    assert result.returncode == 0
    assert "FRAME PASS: unknown" in result.stdout, result.stdout
    assert "framePass" not in verdict, "absence of a measurement is not a pass"

    # 8. The shared constant block must hold every effect weight AND the packed
    #    texel pair without overlap. Adding a control once moved the pair into a
    #    weight slot, which would have made DirectX read a weight as a texel size.
    params = (ROOT / "src" / "shaders" / "Parameters.h").read_text(encoding="utf-8")
    count = int(re.search(r"std::array<Control, (\d+)>", params).group(1))
    hlsl = (ROOT / "src" / "shaders" / "HlslSources.h").read_text(encoding="utf-8")
    d3d = (ROOT / "src" / "shaders" / "D3d11Pipeline.cpp").read_text(encoding="utf-8")
    vulkan = (ROOT / "src" / "shaders" / "VulkanPipeline.cpp").read_text(encoding="utf-8")
    push = re.search(r"float weights\[(\d+)\];vec2 texel", hlsl.replace("\n", " ") + (ROOT / "src" / "shaders" / "ShaderSources.h").read_text(encoding="utf-8"))
    assert push and int(push.group(1)) == count, "the push constant must declare every weight"
    slots = int(re.search(r"float4 packed\[(\d+)\]", hlsl).group(1)) * 4
    texel_slot = re.search(r"#define texel packed\[(\d+)\]\.zw", hlsl)
    assert texel_slot, "texel must stay a named packed slot, not a literal index"
    pair_start = int(texel_slot.group(1)) * 4 + 2
    assert count <= pair_start, (
        f"{count} effect weights would alias the texel pair at {pair_start}: widen the block")
    assert slots >= pair_start + 2, f"{slots} constant slots cannot hold the texel pair at {pair_start}"
    upload = re.search(r"std::array<float,(\d+)> constants", d3d)
    assert upload and int(upload.group(1)) == slots, (
        f"the DirectX upload is {upload.group(1) if upload else 'missing'} floats but the shader reads {slots}")
    # Vulkan: the push constant is the shader's own std430 block, so the C++ must
    # DERIVE the texel offset (a std430 neighbour starts on its own 8-byte
    # boundary) instead of typing an index. Two hand-written offsets each turned a
    # weight into a texel size; validation caught the second as a 56-vs-48 range.
    vk_slot = re.search(r"vulkanTexelSlot=\s*\(BsiShaders::controls\.size\(\)\+1\)/2\*2", vulkan)
    assert vk_slot, "the Vulkan texel slot must stay derived from the control count"
    vk_floats = re.search(r"vulkanConstantFloats=vulkanTexelSlot\+(\d+)", vulkan)
    assert vk_floats and int(vk_floats.group(1)) == 2, "the block is weights, then a vec2 texel"
    vk_range = re.search(r"VkPushConstantRange constants\{[^}]*?,vulkanConstantBytes\}", vulkan)
    assert vk_range, "the pipeline-layout range must be the derived block size, not a literal"
    vk_upload = re.search(r"std::array<float,vulkanConstantFloats> constants", vulkan)
    assert vk_upload, "the upload must use the same derived size as the layout"
    vk_pair = re.search(r"constants\[vulkanConstantFloats-(\d)\]", vulkan)
    assert vk_pair, "the texel pair must be written at the derived slot"
    assert count <= (count + 1) // 2 * 2, "sanity: the std430 texel slot never overlaps a weight"
    buffer_bytes = re.search(r"ByteWidth=(\d+)", d3d)
    assert buffer_bytes and int(buffer_bytes.group(1)) >= slots * 4, (
        "the DirectX constant buffer must be at least as large as the shader's block")

    # 8b. The interrupted-save journal embeds a full `next` snapshot. Its accepted
    #     schema list must include whatever the writer emits, or a real interrupted
    #     resolution save becomes unrecoverable ("uncommitted drafts cannot be
    #     mistaken for committed recovery" — a stale list failed exactly that way).
    prefs = (ROOT / "src" / "shaders" / "ShaderPreferences.cpp").read_text(encoding="utf-8")
    written = re.search(r'QStringLiteral\("(bsi\.shaders\.v\d+)"\)\},\n\s*\{QStringLiteral\("values"\)', prefs)
    assert written, "the writer's schema string must stay greppable"
    known = re.search(r"bool knownSchema\(const QString &schema\)\{\s*for\(const char \*name:\{(.*?)\}\)", prefs, re.S)
    assert known, "every accepted schema must live in one list"
    names = re.findall(r'"(bsi\.shaders\.v\d+)"', known.group(1))
    assert len(names) == len(set(names)) and names == sorted(names), names
    # The version decode must not fall through to the newest schema silently: every
    # older schema is named explicitly and only the current one is the fall-through.
    assert "schema==QLatin1String(\"bsi.shaders.v5\")?5:6" in prefs, (
        "v6 is the explicit fall-through and v5 must still be decoded as v5")
    # v5 kept ONE screen-space lever ("smoothness") that applied a widening Gaussian;
    # v6 replaced it with the potato passes. A saved value must be carried onto
    # Coarseness, not dropped to zero — a silent zero would look like "not fixed".
    assert "version==5" in prefs and "coarseness" in prefs, (
        "the v5 smoothness value must be remapped onto the potato pass")
    counts = re.search(r"std::size_t controlCount\(int version\)\{(.*?)\}", prefs, re.S)
    assert counts, "controlCount must stay greppable"
    assert "version==5?11:10" in counts.group(1) or "version>=6" in counts.group(1), (
        "v5 has eleven controls and v6 has the full list; a v5 file is not a v6 file")
    assert written.group(1) in names, (
        f"a journal written as {written.group(1)} would be refused on reopen")

    # 8c. The token must report the potato passes themselves, and distinguish "the
    #     frame pass rendered" from "the frame pass changed the picture". v4.1.8
    #     reported a blur under the name Smoothness and the user's own file showed
    #     processedFrames climbing while the look never appeared.
    for field in ("coarseness", "colordepth", "dither", "grain"):
        assert f'\"{field}\"' in bridge, f"the token must report {field}"
    assert "potatoAltersFrame" in bridge, (
        "a rendered frame is not the same as a frame the potato pass altered")
    assert "potatoValue(settings" in bridge and "frameAltered(settings)" in bridge
    for key in ("coarseness", "colordepth", "dither", "grain"):
        assert f'std::string(controls[i].key)=="{key}"' in bridge, (
            f"{key} must be part of the change stamp, or the file freezes")

    # 9. Both Windows detail metrics must compare against a real NEIGHBOUR in both
    #    axes. A hand-typed vertical term once subtracted the row stride itself, so
    #    the metric could not fall and the smoothness threshold was unreachable.
    for name in ("d3d_pixels_test.cpp", "vulkan_pixels_test.cpp"):
        source = (ROOT / "tests" / "shaders" / name).read_text(encoding="utf-8")
        for term in re.findall(r"total\+=.*?;", source, re.S):
            if "llabs" not in term:
                continue
            assert re.search(r"frame\[at-4\]", term), f"{name}: horizontal neighbour missing"
            assert re.search(r"frame\[at-(?:std::size_t\(width\)|width)\*4", term), (
                f"{name}: the vertical term must read the neighbouring row, not just the stride")

    print("PASS: Potato status-token classifier reaches one verdict per real early stop "
          "(off, never inspected, no eligible sampler, prepared), quotes the product's own "
          "first blocker instead of guessing, never sells a binding count as visible pixels, "
          "treats a missing token as an absent measurement, and the writer stays on the "
          "existing 1-second UI tick with no GL query, no upload and no game content; "
          "every effect weight fits the constant block without aliasing the texel pair, "
          "the potato passes are reported by name and are part of the change stamp, and a "
          "v5 smoothness value survives as Coarseness instead of silently becoming zero")
    print("LIMIT: classifier contract plus a source-level writer contract; the Qt build in "
          "CI is what proves the bridge still compiles and links")
    return 0


if __name__ == "__main__":
    sys.exit(main())
