"""Potato graphic page contract: declared controls, no dangling ids, safe Save.

Regression for the shipped defect where the Potato switch, strength slider and
driver-review checkbox were removed from src/shaders/BsiShadersSetting.qml while
`save()` still called `reveal(potatoReview)` inside a Qt.callLater callback.
`potatoReview` no longer had an `id:`, so the first resolution-gated Save raised

    ReferenceError: potatoReview is not defined

and the page could not be saved. The page also silently dropped
`potatoGraphic`, `potatoStrength` and `textureOverridesReviewed` (no control wrote
them any more) even though the C++ runtime, the v5 preference schema and
Runtime::setTexture() still consume all three.

This is a source contract check: it needs no Qt, GPU, player or network, so it
runs with the other portable tests. The Qt-level behavioural tests remain
tests/shaders_plugin_ui_test.py and tests/shaders_native_settings_test.py.
"""
import re
from pathlib import Path

PAGE = Path(__file__).resolve().parents[1] / "src/shaders/BsiShadersSetting.qml"

failures = []


def check(condition, message):
    if not condition:
        failures.append(message)


def main():
    source = PAGE.read_text(encoding="utf-8")
    ids = set(re.findall(r"^\s*id:\s*(\w+)", source, re.M))
    object_names = set(re.findall(r'objectName:\s*"([^"]+)"', source))

    # 1. Every reveal() target must exist. reveal(control) is reveal's own
    #    parameter, not a page id.
    reveal_targets = set(re.findall(r"\breveal\(\s*(\w+)\s*\)", source))
    for target in sorted(reveal_targets - {"control"}):
        check(target in ids, f"reveal({target}) refers to an id the page never declares")

    # 2. reveal() must tolerate an absent/undefined control instead of throwing
    #    out of its deferred callback.
    body = re.search(r"function reveal\(control\)\s*\{(.*?)\n    \}", source, re.S)
    check(body is not None, "reveal() is missing")
    if body:
        check("if (!control" in body.group(1), "reveal() must no-op on an absent control")

    # 3. The Potato controls the runtime settings need must be reachable.
    for name in ("shaderPotatoGraphic", "shaderPotatoStrength",
                 "shaderPotatoStrengthValue", "shaderPotatoTextureStatus"):
        check(name in object_names, f"Potato control is not in the page: {name}")

    # 4. Every config key the page writes must be a key the C++ schema accepts.
    #    setValue() is generic: it also writes the fourteen visual controls by name
    #    (saturation, contrast, ... coarseness), which are not top-level preference
    #    keys, they are the entries of the "visual" array. The check used to accept
    #    only the five top-level keys, which was true only while no slider was wired
    #    to setValue directly - so it would have rejected the very sliders that make
    #    the effect reachable. Both key spaces are accepted here, and the control list
    #    is cross-checked against Parameters.h so it cannot silently drift.
    top_level = {"enabled", "potatoMode", "potatoGraphic",
                 "potatoStrength", "textureOverridesReviewed"}
    parameters = (PAGE.parent / "Parameters.h").read_text()
    visual = set(re.findall(r'\{"(\w+)",\s*"[^"]*",\s*-?\d+,\s*\d+\}', parameters))
    assert visual, "could not read the control list from Parameters.h"
    written = set(re.findall(r'setValue\(\s*"(\w+)"', source))
    for key in sorted(written - top_level - visual):
        check(False, f"page writes '{key}', which is neither a preference key nor a control in Parameters.h")
    # The Potato knob must drive the flattening control specifically.
    check("coarseness" in visual, "Coarseness must be a control in Parameters.h")
    check("coarseness" in written, "the page must be able to set Coarseness")

    # 5. The three Potato keys must actually be writable again (they were not).
    for key in ("potatoGraphic", "potatoStrength", "textureOverridesReviewed"):
        check(key in written, f"no control writes '{key}' any more")

    # 6. Automatic mode replaces the manual driver-review checkbox. The schema
    #    still requires the flag for an enabled Potato, so the page must stamp it
    #    itself (visitPotatoOverrides) from fInitUi/save, never from a control.
    check("function visitPotatoOverrides" in source,
          "the automatic driver-override review helper is missing")
    for caller in ("fInitUi", "save"):
        block = re.search(r"function " + caller + r"\(\)\s*\{(.*?)\n    \}", source, re.S)
        check(block is not None, f"{caller}() is missing")
        if block:
            check(re.search(r"visitPotatoOverrides\((true|false)\)", block.group(1)),
                  f"{caller}() must apply the automatic driver-override review")
    check(not re.search(r'I reviewed driver LOD', source),
          "the manual driver-review checkbox should be gone in automatic mode")
    check("needsTextureReview: false" in source,
          "needsTextureReview must not re-introduce a manual save gate")

    # 7. Automatic mode must never enable Potato by itself.
    helper = re.search(r"function visitPotatoOverrides\((.*?)\)\s*\{(.*?)\n    \}", source, re.S)
    check(helper is not None, "visitPotatoOverrides() is missing its body")
    if helper:
        body = helper.group(2)
        check("Engine.saved.potatoGraphic" in body,
              "the automatic review must consider the SAVED Potato switch")
        check('setValue("potatoGraphic"' not in body,
              "the automatic review must never switch Potato on")
        # A first-ever save ("Off -> On") must also be reviewable, or the schema
        # would refuse the draft. That is why Save passes includeDraft = true,
        # while fInitUi passes false and can never fabricate a review.
        check("includeDraft" in body,
              "Save must be able to review a draft that is turning Potato on")
        save_block = re.search(r"function save\(\)\s*\{(.*?)\n    \}", source, re.S)
        if save_block:
            check("visitPotatoOverrides(true)" in save_block.group(1),
                  "save() must review the DRAFT Potato switch it is about to write")
        init_block = re.search(r"function fInitUi\(\)\s*\{(.*?)\n    \}", source, re.S)
        if init_block:
            check("visitPotatoOverrides(false)" in init_block.group(1),
                  "opening the page may only review an already SAVED Potato setting")

    # 8. No leftover reference to the deleted control.
    check("potatoReview" not in source, "a reference to the removed potatoReview id remains")

    if failures:
        print("FAIL: Potato graphic page contract")
        for message in failures:
            print("  - " + message)
        return 1

    # The presets live in the page's real JS, so their VALUES are part of the contract:
    # a preset that drifts back to a mosaic-plus-noise mix is the defect the user
    # reported ("totally pixelated blur").
    #
    # The guard used to cap coarseness at 45 and dither at 20, on the reasoning that
    # big blocks plus dither reads as noise on a mosaic. That was true while the block
    # pass was a single POINT SAMPLE per block (v4.1.10) — every block carried one
    # pixel's noise, so dither and large blocks compounded it. The block pass is now a
    # 3x3 AREA MEAN, which is a flat tile carrying the average colour of its region;
    # large blocks are exactly what makes the look read as low-resolution instead of
    # undersampled. Capping coarseness now works against the look, so the guard tests
    # the property instead of a number: the DEFAULT preset must not add noise on top
    # of its blocks, because that is the failure the user reported twice.
    assert dict(re.findall(r"next\.(coarseness|colordepth|dither|grain) = (\d+)", source)), \
        "the potato presets must set the four potato passes"
    for mode in ("Surface flattening", "Low-end preset"):
        assert mode in source, f"the {mode} preset must exist"
    assert 'qsTr("Surface flattening"), qsTr("Low-end preset")' in source, \
        "the combo model must list both presets in the same order as presetValues()"
    assert "index <= 6" in source, "the preset loop must cover the newer presets"
    blocks = re.findall(
        r"next\.coarseness = (\d+); next\.colordepth = (\d+)\s*\n\s*"
        r"next\.dither = (\d+); next\.grain = (\d+)", source)
    assert blocks, "each potato preset must set all four passes on contiguous lines"
    assert len(blocks) == 2, f"expected the two potato presets, found {len(blocks)}"
    # The DEFAULT preset is the one that was rejected three times, so the contract is
    # about the properties it must hold rather than about block sizes:
    #   * no dither and no grain - they are additive noise, and noise on top of the
    #     picture is what "pixelated"/"not potato" complaints were actually about;
    #   * colour crush LOW - quantising carves contour rings through smooth gradients,
    #     which a reference potato screenshot does not show at all;
    #   * coarseness HIGH - it is now the texture-flattening strength, so the default
    #     must actually flatten. A low value would leave the game looking stock.
    graphic, lowend = blocks[0], blocks[1]
    assert graphic[2] == "0" and graphic[3] == "0", (
        "the Potato graphic preset must leave dither and grain at 0: additive noise on "
        "top of the picture is the 'pixelated' defect the user reported three times")
    assert int(graphic[1]) <= 35, (
        "the Potato graphic preset must keep colour crush low; heavy quantisation carves "
        "contour rings through gradients that real potato graphics keeps smooth")
    assert int(graphic[0]) >= 60, (
        "the Potato graphic preset must flatten texture hard enough to be visible; "
        "coarseness below 60 leaves the game looking close to stock")
    # The low-end preset is allowed banding and noise, but must still flatten first.
    assert int(lowend[0]) >= int(graphic[0]), (
        "the low-end preset must flatten at least as hard as the normal potato preset")
    assert int(lowend[1]) > int(graphic[1]), (
        "the low-end preset must crush more colour than the normal potato preset")
    # ONE SLIDER PER SETTING. The generic control list must be FILTERED, or the page
    # draws Coarseness twice (once as "Potato strength" and again as "Coarseness"),
    # which is exactly what shipped for one release. The logic test proves the filter
    # function is correct; this proves the page actually USES it - a distinction that
    # a negative control caught, because reverting the Repeater model alone changed
    # nothing in the runtime check.
    assert "model: page.genericControls()" in source, \
        "the generic slider list must use the filtered model, not Engine.controls"
    assert "model: Engine.controls" not in source, \
        "an unfiltered Engine.controls list would draw Coarseness a second time"
    assert 'function dedicatedControlKey() { return "coarseness" }' in source, \
        "the dedicated control must be named in one place"

    # The Potato knob must be a REAL slider bound to the same value as the
    # per-control one, not a decorative duplicate: a second setting would let the
    # page show two different strengths at once.
    assert 'objectName: "shaderPotatoCoarseness"' in source, \
        "the page must expose the frame slider next to the presets"

    # The former frame-shader control is explicitly named for that separate
    # effect. Upload resampling has its own switch and degradation-strength slider.
    assert 'text: qsTr("Frame flattening")' in source, \
        "the frame pass must be named for what it does"
    assert 'text: qsTr("Graphics degrader")' in source, \
        "the texture switch keeps its own name"
    assert 'text: qsTr("Graphics degradation strength")' in source, \
        "the upload-strength row must not be confused with frame flattening"
    assert 'Accessible.name: qsTr("Graphics degradation strength")' in source, \
        "the degradation-strength slider needs an accessible label"
    assert 'qsTr("Potato graphic")' not in source and 'qsTr("Potato strength")' not in source, \
        "the visible feature name must be graphics degrader; keep frame flattening distinct"
    assert 'qsTr("Surface flattening")' in source and 'text: qsTr("Graphics degrader")' in source, \
        "the frame preset and upload-time degrader must remain clearly separate"
    assert 'objectName: "shaderPotatoStrengthRow"' in source and \
        'visible: !!page.draft.potatoGraphic' in source, \
        "the upload-strength row must hide while Potato graphic is off"
    assert 'onMoved: page.setValue("potatoStrength", Math.round(value))' in source, \
        "the strength slider must write the upload blend value"
    assert "value: page.textureStrength(page.draft)" in source, \
        "the strength slider must read the upload blend value"
    # The dedicated row uses the SAME naming scheme as the generic rows, so the page
    # has one convention and the Qt UI test can inspect it the same way. It also needs
    # its own Reset, which the generic rows get from the Repeater.
    assert 'objectName: "shaderValueLabel-" + page.dedicatedControlKey()' in source, \
        "the Potato slider needs its value readout named for its control"
    assert 'objectName: "shaderControlReset-" + page.dedicatedControlKey()' in source, \
        "the Potato slider needs its own Reset, like every other control row"

    print("LIMIT: source contract only; Qt behaviour, GPU pixels and the installed player "
          "are covered by the separate shader tests")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
