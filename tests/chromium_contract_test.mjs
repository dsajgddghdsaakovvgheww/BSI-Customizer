// Contract for the custom GUI (src/web) and its native bridge.
// The previous web-UI checks are kept in tests/legacy/ for reference.
import assert from 'node:assert/strict';
import fs from 'node:fs';

const read = p => fs.readFileSync(new URL('../' + p, import.meta.url), 'utf8');
const html = read('src/web/index.html');
const cmake = read('CMakeLists.txt');
const bridge = read('src/web/bridge.js');
const cpp = read('src/chromium/WebBridge.cpp');
const doc = read('docs/WPF-BRIDGE.md');

for (const file of ['styles.css', 'transport.js', 'bridge.js', 'app.js']) {
  assert.ok(html.includes(file), 'index.html must load ' + file);
  assert.ok(cmake.includes('src/web/' + file), 'CMake must embed src/web/' + file);
}
assert.ok(bridge.includes('BsiTransport.connect') && bridge.includes('snapshot'), 'bridge.js must read native state');
assert.ok(cpp.includes('QVariantMap WebBridge::invoke'), 'WebBridge dispatcher must exist');

const methods = [...doc.matchAll(/^- `([a-zA-Z]+)`$/gm)].map(m => m[1]);
assert.equal(methods.length, 63, 'Bridge contract must list 63 methods');
for (const method of methods)
  assert.ok(cpp.includes('"' + method + '"'), 'Bridge method not dispatched by WebBridge: ' + method);

console.log('PASS: custom GUI is embedded and every bridge method is dispatched by the native host.');
