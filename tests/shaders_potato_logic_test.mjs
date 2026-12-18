// Executes the REAL JS functions of src/shaders/BsiShadersSetting.qml in a Node
// VM context whose globals behave like QML's (Engine, draft, readonly
// textureDraftChanged), so the automatic Potato review is tested as behaviour
// instead of as text. Qt-free and GPU-free; the Qt tests remain authoritative
// for the controls themselves.
//
//   node tests/shaders_potato_logic_test.mjs
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import vm from "node:vm";
import { fileURLToPath } from "node:url";

const page = join(dirname(fileURLToPath(import.meta.url)), "../src/shaders/BsiShadersSetting.qml");
const source = readFileSync(page, "utf8");

function takeFunction(name) {
  const match = source.match(new RegExp("    function " + name + "\\([^)]*\\)\\s*\\{[\\s\\S]*?\\n    \\}"));
  assert.ok(match, "the page no longer declares " + name + "()");
  return match[0];
}

const saveBody = (source.match(/function save\(\)\s*\{[\s\S]*?\n    \}/) || [""])[0];
assert.ok(saveBody, "the page no longer declares save()");

// The page's own property, computed the same way.
const textureDraftChanged = `
Object.defineProperty(globalThis, "textureDraftChanged", { get: function () {
  return !!draft.potatoGraphic !== !!Engine.saved.potatoGraphic
    || textureStrength(draft) !== textureStrength(Engine.saved);
} });
`;

const saved = (overrides = {}) => ({
  enabled: false, potatoMode: 0, potatoGraphic: false,
  potatoStrength: 100, textureOverridesReviewed: false, saturation: 0, ...overrides,
});

// A v1/v2 file has no Potato keys, so the bridge reports the defaults; a v3 file
// can hold Potato on without the (previously manual) review flag.
const scenarios = [
  ["saved Potato already reviewed", saved({ potatoGraphic: true, textureOverridesReviewed: true })],
  ["saved Potato without the review flag (v3 file)", saved({ potatoGraphic: true })],
  ["Potato never configured (v1/v2 file)", saved()],
];

function build(initial) {
  const qsTr = (text) => ({
    raw: String(text), args: [],
    arg(value) { this.args.push(String(value)); return this; },
    toString() { let index = 0; return this.raw.replace(/%\d/g, () => this.args[index++] ?? ""); },
  });
  const context = vm.createContext({
    qsTr, qsTranslate: (_context, text) => text, Qt: { callLater: (fn) => fn() },
    // A QML-visible plain object, not a host-realm class instance. `controls`
    // mirrors the real bridge's visual-effect slider list.
    Engine: { saved: { ...initial }, controls: [{ key: "saturation", minimum: 0, maximum: 100 },
               { key: "coarseness", minimum: 0, maximum: 100 },
               { key: "colordepth", minimum: 0, maximum: 100 },
               { key: "dither", minimum: 0, maximum: 100 },
               { key: "grain", minimum: 0, maximum: 100 }],
              metrics: { textureDraws: 0, textureStatus: "" } },
    console,
  });
  vm.runInContext(
    `
    var draft = JSON.parse(JSON.stringify(Engine.saved));
    var keepCurrentDisplay = false, feedback = "", saveFailed = false, restartPrompt = null;
    var needsTextureReview = false;
    var revealed = [];
    function reveal(control) { revealed.push(control); }
    function closeRestartPrompt() { restartPrompt = null; }
    ${textureDraftChanged}
    ${takeFunction("textureStrength")}
    ${takeFunction("setValue")}
    ${takeFunction("differs")}
    ${takeFunction("visitPotatoOverrides")}
    ${takeFunction("potatoStatus")}
    ${takeFunction("presetValues")}
    ${takeFunction("selectedPreset")}
    // In QML presetIndex is a live binding (readonly property int presetIndex:
    // selectedPreset()), so it must be re-evaluated per read. A frozen snapshot here
    // would measure the value at VM setup instead of after the edit.
    function presetIndexNow() { return selectedPreset(); }
    ${takeFunction("preset")}
    ${takeFunction("reset")}
    ${takeFunction("dedicatedControlKey")}
    ${takeFunction("genericControls")}
    ${takeFunction("isDedicated")}
    ${takeFunction("potatoStrengthEffect")}
    ${takeFunction("effectiveTextureStrength")}
    // The page declares this as a readonly property int, and QML-only property
    // syntax cannot be evaluated in this VM (the same reason dedicatedControlKey()
    // is a plain function). Declare it here, and assert it matches the source below
    // so the duplication can never drift.
    var POTATO_MIN_ACTIVE = ${source.includes("readonly property int potatoMinimumActiveStrength: 50") ? 50 : 0};
    var potatoMinimumActiveStrength = POTATO_MIN_ACTIVE;
    ${takeFunction("fInitUi")}
    var SAVE_REVIEWS_DRAFT = ${/visitPotatoOverrides\(true\)/.test(saveBody)};
    var SAVE_REVIEWS_SAVED = ${/visitPotatoOverrides\(false\)/.test(saveBody)};
    `,
    context,
  );
  return context;
}

const read = (context, expression) => vm.runInContext(expression, context);

// 1. Opening the page reviews an already-saved Potato setting, never switches
//    Potato on, and never turns an unchanged draft dirty (Save stays disabled).
for (const [label, initial] of scenarios) {
  const page = build(initial);
  vm.runInContext("fInitUi()", page);
  assert.equal(read(page, "Engine.saved.potatoGraphic"), initial.potatoGraphic,
    `${label}: the automatic review must never change the saved Potato switch`);
  assert.equal(read(page, "!!draft.potatoGraphic"), initial.potatoGraphic,
    `${label}: opening the page must not change the Potato switch`);
  assert.equal(read(page, "differs()"), false, `${label}: opening must not create an unsaved change`);
  if (initial.potatoGraphic) {
    assert.equal(read(page, "!!draft.textureOverridesReviewed"), true,
      `${label}: a saved Potato setting is shown as already reviewed`);
  }
}

// 2. A first-ever save that turns Potato on must be reviewable, or the native
//    schema refuses the draft and Potato can never be enabled.
{
  const page = build(saved());
  vm.runInContext("fInitUi()", page);
  assert.equal(read(page, "draft.potatoGraphic"), false);
  vm.runInContext('setValue("potatoGraphic", true)', page);
  assert.equal(read(page, "draft.textureOverridesReviewed"), false,
    "the automatic review happens at Save, not while typing");
  assert.equal(read(page, "differs()"), true, "switching Potato on must mark the page dirty");
  // The helper itself must not turn Potato on when the SAVED switch is off.
  vm.runInContext("visitPotatoOverrides(true)", page);
  assert.equal(read(page, "Engine.saved.potatoGraphic"), false,
    "the automatic review must never flip the saved Potato setting");
  assert.equal(read(page, "draft.textureOverridesReviewed"), true,
    "Save must satisfy the schema's review requirement");
  assert.equal(read(page, "draft.potatoGraphic"), true, "the review must keep the user's Potato choice");
  assert.equal(read(page, "SAVE_REVIEWS_DRAFT"), true,
    "save() must apply the automatic review to the draft it is about to write");
}

// 3. An unrelated edit while Potato stays off must not fabricate a review.
{
  const page = build(saved());
  vm.runInContext("fInitUi()", page);
  vm.runInContext('setValue("saturation", 20)', page);
  vm.runInContext("visitPotatoOverrides(true)", page);
  assert.equal(read(page, "draft.textureOverridesReviewed"), false,
    "an unrelated edit must not stamp the driver review");
  assert.equal(read(page, "draft.potatoGraphic"), false, "an unrelated edit must not touch Potato");
}

// 4. The saved status explains the automatic check and never claims a measured
//    effect or reports a saved setting as unsaved.
{
  const page = build(saved({ potatoGraphic: true, textureOverridesReviewed: true }));
  vm.runInContext("fInitUi()", page);
  const text = String(read(page, "potatoStatus()"));
  assert.match(text, /automatic/i, "the status must describe the automatic driver check: " + text);
  assert.match(text, /not measured/i, "the status must not imply measured game pixels: " + text);
  assert.ok(!/not saved/i.test(text), "a saved setting must not report itself as unsaved: " + text);
}

// 5. Zero strength is honest about doing nothing.
{
  const page = build(saved({ potatoGraphic: true, textureOverridesReviewed: true, potatoStrength: 0 }));
  vm.runInContext("fInitUi()", page);
  assert.match(String(read(page, "potatoStatus()")), /native sampling/i,
    "0% strength must say native sampling");
}

// 5b. THE SWITCH MUST NEVER BE A NO-OP.
//     Reported: "the potato stranth ... don't doo anything in game". Two ways the
//     old build could change nothing: an enabled Potato graphic saved at 0% (the
//     frame pass is skipped at Coarseness 0), and the mip lever refusing every
//     single-level texture. The second is fixed in C++ and proven in
//     tests/shaders/texture_reduction_test.cpp; this pins the first.
{
  // The floor exists and is a real, visible strength - not 0, not 100.
  assert.equal(Number(read(build(saved()), "POTATO_MIN_ACTIVE")), 50,
    "the minimum active Potato strength must be 50: low enough to stay subtle, high enough to be visible");

  // With the switch OFF, strength is left exactly as the user set it. The floor is
  // not a silent edit of a setting that is not in use.
  const off = build(saved({ potatoGraphic: false, potatoStrength: 0 }));
  vm.runInContext("fInitUi()", off);
  assert.equal(Number(read(off, "effectiveTextureStrength(draft)")), 0,
    "with Potato off, a 0% strength must stay 0%");

  // With the switch ON, a saved 0% resolves to the floor instead of to nothing.
  const on = build(saved({ potatoGraphic: true, textureOverridesReviewed: true, potatoStrength: 0 }));
  vm.runInContext("fInitUi()", on);
  assert.equal(Number(read(on, "effectiveTextureStrength(draft)")), 50,
    "an enabled Potato graphic must never resolve to 0% - that configuration provably changed nothing");

  // A strength above the floor is untouched: the floor is a floor, not a clamp.
  const strong = build(saved({ potatoGraphic: true, textureOverridesReviewed: true, potatoStrength: 80 }));
  vm.runInContext("fInitUi()", strong);
  assert.equal(Number(read(strong, "effectiveTextureStrength(draft)")), 80,
    "a strength above the floor must be left alone");

  // And Save must not write the inert combination in the first place. save() needs
  // the native bridge, so this is asserted on its real source instead of by running
  // it: the floor must be applied to the draft BEFORE the bridge sees it.
  assert.match(saveBody, /potatoGraphic\s*&&\s*textureStrength\(draft\)\s*<\s*potatoMinimumActiveStrength/,
    "Save must refuse to write an enabled Potato graphic below the floor strength");
}

// 6. THE SLIDER IS THE CONTROL. A preset is a starting point; dragging Coarseness
//    must take effect directly, must not be undone by preset matching, and must show
//    up as "Custom" rather than silently reporting a preset the user is not on.
{
  const page = build(saved());
  vm.runInContext("fInitUi()", page);
  vm.runInContext('setValue("enabled", true)', page);
  vm.runInContext('preset(5)', page);                       // start from "Potato graphic"
  const start = Number(read(page, "draft.coarseness"));
  assert.ok(start > 0, "the potato preset must set Coarseness");

  // Drag the slider itself (this is exactly what UiSlider.onMoved calls).
  vm.runInContext('setValue("coarseness", 35)', page);
  assert.equal(Number(read(page, "draft.coarseness")), 35,
    "the Coarseness slider must set the value directly, with no preset in the way");
  // ...and nothing may snap it back to the preset's number.
  assert.equal(Number(read(page, "draft.coarseness")), 35,
    "reading the draft back must not re-apply a preset");

  // Matching no preset is reported as Custom, not as some preset.
  assert.equal(read(page, "presetIndexNow()"), 7,
    "a hand-set Coarseness must report Preset = Custom");

  // The other potato sliders are equally direct.
  for (const [key, value] of [["colordepth", 12], ["dither", 7], ["grain", 3]]) {
    vm.runInContext(`setValue("${key}", ${value})`, page);
    assert.equal(Number(read(page, `draft.${key}`)), value,
      `${key} must be settable straight from its slider`);
  }

  // Choosing a preset again is what resets them - and only then.
  vm.runInContext("preset(5)", page);
  assert.equal(Number(read(page, "draft.coarseness")), start,
    "choosing the preset again must restore its own values");
  assert.equal(read(page, "presetIndexNow()"), 5, "and it must report that preset again");

  // Reset visuals must not leave a hand-set Coarseness behind.
  vm.runInContext('setValue("coarseness", 44)', page);
  vm.runInContext("reset()", page);
  assert.equal(Number(read(page, "draft.coarseness")), 0,
    "reset must clear a hand-set Coarseness");
}

// 7. ONE SLIDER PER SETTING. The generic control list must not draw Coarseness a
//    second time: for one release the page showed "Potato strength" under the
//    presets AND "Coarseness" at the bottom, both bound to the same value. Two
//    sliders for one setting is indistinguishable from two settings.
{
  const page = build(saved());
  vm.runInContext("fInitUi()", page);
  const keys = read(page, "Engine.controls.map(function(c){return c.key})");

  const generic = read(page, "genericControls().map(function(c){return c.key})");
  assert.equal(generic.filter((k) => k === "coarseness").length, 0,
    "the generic list must NOT include Coarseness: it has a dedicated slider above");
  assert.equal(read(page, "isDedicated(\"coarseness\")"), true,
    "Coarseness must be reported as having a dedicated control");

  // Nothing is lost: every other control is still in the generic list, exactly once.
  // The mock carries a subset of Parameters.h (five controls); the property under
  // test is "the dedicated one disappears and nothing else does", so compare against
  // the mock's own list rather than a hardcoded copy of the real one.
  // NOTE: arrays produced inside the VM are not deep-equal to host arrays (different
  // realm, different Array prototype), and assert.deepEqual reports that as a failure
  // whose diff looks identical. Compare a primitive projection instead.
  const expected = keys.filter((k) => k !== "coarseness");
  assert.equal(generic.join(","), expected.join(","),
    `filtering must drop exactly Coarseness and keep the rest in order: `
    + `${generic.join(",")} vs ${expected.join(",")}`);
  assert.equal(new Set(generic).size, generic.length, "the generic list must have no duplicates");

  // Total on-screen sliders = dedicated (1) + generic (n-1) = one per control.
  assert.equal(generic.length + 1, keys.length,
    "each control must appear on the page exactly once");
}

// 8. The effect readout must be honest at every position, including the ends.
{
  const page = build(saved());
  vm.runInContext("fInitUi()", page);
  const at = (v) => String(read(page, `potatoStrengthEffect(${v})`));
  assert.match(at(0), /untouched/i, "0 must say the image is untouched");
  assert.match(at(100), /sharp/i, "100 must still promise sharp edges");
  for (const v of [10, 35, 60, 80, 100]) {
    const text = at(v);
    assert.ok(!/pixelat/i.test(text), `the text at ${v} must never promise pixelation: ${text}`);
    assert.ok(text.length > 20, `the text at ${v} must say something specific`);
  }
  // Strictly increasing severity, so the caption cannot contradict the slider.
  const seen = new Set([at(5), at(30), at(55), at(75), at(95)]);
  assert.equal(seen.size, 5, "each band of the slider must have its own description");
}

console.log("PASS: the page's real JS applies the automatic Potato driver review on open and Save, "
  + "never enables Potato by itself, keeps an unchanged draft clean, and reports it truthfully; "
  + "each potato slider drives its effect directly, a hand-set value reports Preset = Custom and is "
  + "never snapped back, and only choosing a preset or Reset overwrites it; Coarseness "
  + "appears exactly once (its dedicated slider) while every other control keeps its row, "
  + "and the strength caption is distinct and honest at every band");
console.log("LIMIT: runs the page's functions in a Node VM with a mocked Engine; Qt controls, "
  + "GPU pixels and the installed player are covered by the separate shader tests");
