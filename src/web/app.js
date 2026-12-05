/* BSI Customizer — FORGE Workbench preview logic (v2) */
"use strict";

/* ---------------- data ---------------- */
const PAGES = [
  { id: 0,  label: "Overview",           section: "home",       icon: "home",      desc: "Control center, targets and system state" },
  { id: 1,  label: "Color studio",       section: "patcher",    icon: "palette",   desc: "Edit the embedded player palette" },
  { id: 2,  label: "Resources",          section: "patcher",    icon: "images",    desc: "Browse and edit every embedded file" },
  { id: 3,  label: "Performance",        section: "patcher",    icon: "gauge",     desc: "Unlock the Qt slider DLL frame cap" },
  { id: 4,  label: "Integrity & safety", section: "patcher",    icon: "shield",    desc: "Disk-integrity check bypass" },
  { id: 5,  label: "Boot experience",    section: "patcher",    icon: "boot",      desc: "Animated boot screen and hold timing" },
  { id: 6,  label: "Player interface",   section: "patcher",    icon: "layout",    desc: "Layout, About, removals, tokens, panel, shaders" },
  { id: 7,  label: "Discord presence",   section: "presence",   icon: "discord",   desc: "Rich Presence application ID and names" },
  { id: 8,  label: "Animated presence",  section: "presence",   icon: "gif",       desc: "GIF RPC version.dll installer" },
  { id: 9,  label: "Patch workspace",    section: "tools",      icon: "workspace", desc: "Verified batch pipeline and profiles" },
  { id: 10, label: "Debloat & disk",     section: "tools",      icon: "debloat",   desc: "ADB apps, settings switches, root.vhd" },
  { id: 11, label: "Backups",            section: "recovery",   icon: "archive",   desc: "Snapshots, recovery and session journal" },
  { id: 12, label: "Add-ons",            section: "collection", icon: "puzzle",    desc: "Skin packs and the native skin studio" },
  { id: 13, label: "DLL patcher",        section: "patcher",    icon: "chip",      desc: "Add a real PE startup import" },
];
const SECTIONS = [
  { id: "home",       label: "HOME",       icon: "home",      pages: [0] },
  { id: "patcher",    label: "PATCHER",    icon: "palette",   pages: [1, 2, 3, 4, 5, 6, 13] },
  { id: "presence",   label: "PRESENCE",   icon: "discord",   pages: [7, 8] },
  { id: "tools",      label: "TOOLS",      icon: "workspace", pages: [9, 10] },
  { id: "recovery",   label: "RECOVERY",   icon: "archive",   pages: [11] },
  { id: "collection", label: "COLLECTION", icon: "puzzle",    pages: [12] },
];
const THEMES = [
  { id: "void",    name: "Void",    colors: ["#060807", "#101512", "#d8faec", "#8fa098"] },
  { id: "carbon",  name: "Carbon",  colors: ["#08070d", "#13101c", "#a78bfa", "#9a92ad"] },
  { id: "ember",   name: "Ember",   colors: ["#0a0705", "#17110a", "#ffb86b", "#ab9c88"] },
  { id: "glacier", name: "Glacier", colors: ["#05080c", "#0e151e", "#7dd3fc", "#8b9dab"] },
  { id: "rose",    name: "Rose",    colors: ["#0b0609", "#180f15", "#ff9ecb", "#ab8f9d"] },
];
const INSTALLS = [
  { name: "BlueStacks 5",  root: "C:\\Program Files\\BlueStacks_nxt", ver: "v5.22.51 · Nougat 64-bit" },
  { name: "MSI App Player", root: "C:\\Program Files\\MSI\\App Player", ver: "v5.20.10 · Nougat 32-bit" },
];
const PRESETS = [
  { name: "Void mint",   c: "#d8faec" }, { name: "Carbon",   c: "#a78bfa" },
  { name: "Ember",       c: "#ffb86b" }, { name: "Glacier",  c: "#7dd3fc" },
  { name: "Rose",        c: "#ff9ecb" }, { name: "Stock blue", c: "#23e3ff" },
];
const RESOURCES = [
  { name: "Main.qml",            kind: "Text-code", folder: "qml",        size: "41.2 KB", bytes: 42188,  slot: 68000,  budget: 62 },
  { name: "Theme.qml",           kind: "Text-code", folder: "qml",        size: "3.1 KB",  bytes: 3174,   slot: 8400,   budget: 38 },
  { name: "sidebar-home.svg",    kind: "SVG",       folder: "img/icons",  size: "1.8 KB",  bytes: 1843,   slot: 8800,   budget: 21 },
  { name: "sidebar-play.svg",    kind: "SVG",       folder: "img/icons",  size: "1.6 KB",  bytes: 1638,   slot: 8600,   budget: 19 },
  { name: "boot-logo.png",       kind: "Images",    folder: "img",        size: "184 KB",  bytes: 188416, slot: 265000, budget: 71 },
  { name: "Inter.ttf",           kind: "Fonts",     folder: "fonts",      size: "302 KB",  bytes: 309248, slot: 368000, budget: 84 },
  { name: "SettingsPanel.qml",   kind: "Text-code", folder: "qml",        size: "22.7 KB", bytes: 23245,  slot: 42000,  budget: 55 },
  { name: "promo.bin",           kind: "Binary",    folder: "assets",     size: "1.2 MB",  bytes: 1258291,slot: 1380000,budget: 91 },
];
const REMOVALS = ["Sidebar ads banner", "Promo carousel", "Game recommendations strip", "Cloud upsell tile", "News feed panel", "Reward pop-ups", "Telemetry consent nag", "Store badge"];
const PACKS = [
  { name: "VOID / Carbon",  desc: "Near-black surfaces, mint accent", accent: "#d8faec", surface: "#0c100e", icon: "sparkle" },
  { name: "Night drive",    desc: "Graphite + violet glow",           accent: "#a78bfa", surface: "#13101c", icon: "zap" },
  { name: "Sunset arcade",  desc: "Warm ember on charcoal",           accent: "#ffb86b", surface: "#17110a", icon: "play" },
  { name: "Deep freeze",    desc: "Glacier blue, crisp edges",        accent: "#7dd3fc", surface: "#0e151e", icon: "drop" },
  { name: "Sakura deck",    desc: "Soft rose, rounded geometry",      accent: "#ff9ecb", surface: "#180f15", icon: "layers" },
  { name: "Terminal green", desc: "Phosphor mono, sharp corners",     accent: "#9fd8b4", surface: "#0a1410", icon: "terminal" },
];
const STOCK = { accent: "#23e3ff", surface: "#1B1E2B" };

/* ---------------- state ---------------- */
const state = {
  page: 0, install: 0, busy: false, logs: [], patches: 0, events: 0,
  scanned: false, scanning: false, resSel: 0, resKind: "All kinds", resMods: {},
  method: "auto", fps: 240, fpsPatched: false, bootStyle: "aurora", bootHold: 2500,
  bootMsg: "Your player, thoughtfully customized", bootLogo: null, bootVideo: null,
  uiTab: 0, debloatTab: 0, settingsTab: "appearance",
  theme: localStorage.getItem("bsi-theme") || "void",
  mode: localStorage.getItem("bsi-mode") || "dark",
  customAccent: localStorage.getItem("bsi-accent") || null,
  reduceMotion: localStorage.getItem("bsi-rm") === "1",
  bgMotion: localStorage.getItem("bsi-bg") !== "0",
  inspector: true, logOpen: false, compare: "staged",
  removals: new Set([0, 1, 2]),
  order: ["Home", "Play", "Settings", "Volume", "Capture"],
  orderHidden: new Set(),
  aboutText: "BlueStacks is the fastest Android player for PC.\nVersion 5.22 · Engine Nougat 64-bit",
  aboutLinks: true,
  gradDir: "90deg",
  skin: {
    pack: 0, name: "VOID / Carbon", accent: "#d8faec", surface: "#0c100e",
    family: "line", corners: 8, height: 36, padding: 10,
    motion: "fade", duration: 600, strict: true,
    staged: false, verified: false, deployed: false, coverage: 8,
  },
  cmdkSel: 0, cmdkItems: [],
};

/* ---------------- helpers ---------------- */
const $ = (s) => document.querySelector(s);
const $$ = (s) => [...document.querySelectorAll(s)];
const ico = (n, cls = "") => `<svg class="ic ${cls}"><use href="#ico-${n}"/></svg>`;
const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" }[c]));
const rgba = (hex, a) => {
  const h = hex.replace("#", "");
  const n = parseInt(h.length === 3 ? h.split("").map((c) => c + c).join("") : h, 16);
  return `rgba(${(n >> 16) & 255}, ${(n >> 8) & 255}, ${n & 255}, ${a})`;
};
const lum = (hex) => {
  const h = hex.replace("#", "");
  const n = parseInt(h, 16);
  return (((n >> 16) & 255) * 0.299 + ((n >> 8) & 255) * 0.587 + (n & 255) * 0.114) / 255;
};
const fmtBytes = (b) => b > 1048576 ? (b / 1048576).toFixed(1) + " MB" : b > 1024 ? (b / 1024).toFixed(1) + " KB" : b + " B";

function download(name, content, type = "application/json") {
  const blob = content instanceof Blob ? content : new Blob([content], { type });
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = name;
  a.click();
  setTimeout(() => URL.revokeObjectURL(a.href), 4000);
}
function toast(msg, icon = "check") {
  const el = document.createElement("div");
  el.className = "toast";
  el.innerHTML = ico(icon) + `<span>${esc(msg)}</span>`;
  $("#toastWrap").appendChild(el);
  setTimeout(() => { el.classList.add("out"); setTimeout(() => el.remove(), 260); }, 2600);
}
function log(msg, kind = "dim") {
  const t = new Date().toTimeString().slice(0, 8);
  state.logs.push({ t, msg, kind });
  state.events++;
  const line = document.createElement("div");
  line.className = `log-line ${kind}`;
  line.innerHTML = `<span class="log-time">${t}</span><span class="log-msg">${esc(msg)}</span>`;
  const box = $("#logLines");
  box.appendChild(line);
  box.scrollTop = box.scrollHeight;
  $("#logCount").textContent = state.logs.length;
  $("#logBadge").textContent = state.logs.length;
  $("#inspEvents").textContent = state.events;
}
function setBusy(on, op = "Idle") {
  state.busy = on;
  $("#statusChip").classList.toggle("busy", on);
  $("#statusText").textContent = on ? "BUSY" : "READY";
  $("#busyStrip").classList.toggle("on", on);
  const sb = $("#sbOp");
  sb.textContent = op;
  sb.classList.toggle("busy", on);
}
function simulateWork(label, ms, doneMsg, kind = "ok", after) {
  if (state.busy) return;
  setBusy(true, label);
  log(`${label}…`, "info");
  setTimeout(() => {
    setBusy(false);
    state.patches++;
    $("#inspPatches").textContent = state.patches;
    log(doneMsg, kind);
    toast(doneMsg, kind === "danger" ? "alert" : "check");
    if (after) after();
  }, ms);
}
function sectionOf(page) { return SECTIONS.find((s) => s.pages.includes(page)); }
function pathRow(label, value) {
  return `<div class="row"><div class="row-label"><strong>${label}</strong><span class="mono" style="font-size:10.5px">${esc(value)}</span></div>
    <div class="row-ctl"><button class="btn ghost sm" data-action="toast" data-msg="Native file picker opens here in the real app">${ico("folder")}Browse</button></div></div>`;
}
function pageHead(title, sub, actions = "") {
  return `<div class="page-head reveal"><div><h1 class="page-title">${title}</h1><p class="page-sub">${sub}</p></div><div class="page-actions">${actions}</div></div>`;
}
function card(title, icon, body, sub = "", headExtra = "") {
  return `<section class="card reveal"><div class="card-head"><div><div class="card-title">${ico(icon)}${title}</div>${sub ? `<div class="card-sub">${sub}</div>` : ""}</div>${headExtra}</div>${body}</section>`;
}
function switchHtml(on, key) { return `<button class="switch" role="switch" aria-checked="${on}" data-switch="${key}"></button>`; }
function stepper(key, val, unit = "") {
  return `<div class="stepper" data-stepper="${key}"><button data-step="-1" aria-label="decrease">${ico("minus", "ic-sm")}</button><b>${val}${unit}</b><button data-step="1" aria-label="increase">${ico("plus", "ic-sm")}</button></div>`;
}
function colorField(key, val) {
  return `<div class="color-field"><span class="color-swatch" style="background:${val}"><input type="color" value="${val}" data-color="${key}" aria-label="${key} color"></span>
  <input class="field mono color-hex" value="${val.toUpperCase()}" data-hex="${key}" maxlength="7" spellcheck="false" title="Double-click to copy"></div>`;
}
function resView(i) {
  const r = RESOURCES[i];
  const mod = state.resMods[i];
  return mod ? { ...r, size: fmtBytes(mod.bytes), budget: Math.min(99, Math.round(mod.bytes / r.slot * 100)), modified: true } : r;
}

/* ---------------- mode / accent / preview ---------------- */
const mqLight = window.matchMedia("(prefers-color-scheme: light)");
function resolvedMode() { return state.mode === "system" ? (mqLight.matches ? "light" : "dark") : state.mode; }
function applyMode() {
  document.documentElement.dataset.mode = resolvedMode();
  $("#modeBtn").innerHTML = ico(resolvedMode() === "light" ? "sun" : "moon");
  $("#modeBtn").title = `Mode: ${state.mode} (click to cycle)`;
}
function applyAccent() {
  const root = document.documentElement;
  if (state.customAccent) {
    root.style.setProperty("--accent", state.customAccent);
    root.style.setProperty("--accent-ink", lum(state.customAccent) > 0.58 ? "#0b2924" : "#ffffff");
    root.style.setProperty("--accent-glow", rgba(state.customAccent, 0.14));
  } else {
    ["--accent", "--accent-ink", "--accent-glow"].forEach((p) => root.style.removeProperty(p));
  }
  updatePreview();
}
function themeAccent() {
  return getComputedStyle(document.documentElement).getPropertyValue("--accent").trim() || "#d8faec";
}
function updatePreview() {
  const pp = $("#playerPreview");
  if (!pp) return;
  const sk = state.skin;
  const staged = state.compare === "staged";
  const accent = staged ? (sk.deployed || sk.staged ? sk.accent : (state.customAccent || themeAccent())) : STOCK.accent;
  const surface = staged ? (sk.deployed ? sk.surface : "") : STOCK.surface;
  pp.style.setProperty("--accent", accent);
  pp.style.setProperty("--accent-glow", rgba(accent, 0.16));
  if (surface) pp.style.setProperty("--bg-deep", surface);
  else pp.style.removeProperty("--bg-deep");
  pp.style.setProperty("--pp-radius", (staged && sk.deployed ? sk.corners : 5) + "px");
}
mqLight.addEventListener("change", () => { if (state.mode === "system") applyMode(); });

/* ---------------- page renderers ---------------- */
const renderers = {
  /* 0 — Overview */
  0() {
    const inst = INSTALLS[state.install];
    const tiles = [
      { n: "01", t: "Color studio", d: "Palette, gradients, presets", i: "palette", nav: 1 },
      { n: "02", t: "Resource explorer", d: "Every embedded file", i: "images", nav: 2 },
      { n: "03", t: "Player interface", d: "Layout, About, removals", i: "layout", nav: 6 },
      { n: "04", t: "Debloat & Android", d: "Apps, switches, root disk", i: "debloat", nav: 10 },
    ];
    return `<div class="stage-inner page-in">
      <div class="hero reveal">
        <span class="micro">CONTROL CENTER</span>
        <h2 style="margin-top:6px">Customize your emulator.</h2>
        <p>Every patch is inspected, staged, dry-run and hash-verified before it touches the player. Scans are always manual.</p>
        <div class="page-actions">
          <button class="btn primary" data-action="detect">${ico("scan")}Detect installations</button>
          <button class="btn" data-nav="9">${ico("workspace")}Patch workspace</button>
        </div>
      </div>
      <div class="grid reveal" style="grid-template-columns:repeat(4,1fr);margin-top:14px">
        <div class="card stat"><span class="micro">INSTALLATIONS</span><b data-count="2">0</b><span>players found</span></div>
        <div class="card stat"><span class="micro">RESOURCES</span><b><em>${state.scanned ? 148 : 0}</em></b><span>${state.scanned ? "scanned" : "not scanned yet"}</span></div>
        <div class="card stat"><span class="micro">QUEUED OPS</span><b data-count="0">0</b><span>batch plan empty</span></div>
        <div class="card stat"><span class="micro">FEATURE PAGES</span><b data-count="14">0</b><span>all reachable</span></div>
      </div>
      <div class="grid grid-2" style="margin-top:14px">
        ${card("Toolkit", "grid", `<div class="grid grid-2" style="gap:9px">${tiles.map((t) => `
          <button class="list-row" data-nav="${t.nav}" style="text-align:left">
            <span class="list-ico">${ico(t.i)}</span>
            <span class="list-body"><strong>${t.n} · ${t.t}</strong><span>${t.d}</span></span>
            ${ico("chev-r", "ic-sm")}
          </button>`).join("")}</div>`)}
        ${card("Installations", "monitor", INSTALLS.map((it, i) => `
          <div class="list-row">
            <span class="list-ico">${ico("monitor")}</span>
            <span class="list-body"><strong>${it.name}</strong><span class="mono" style="font-size:10px">${esc(it.root)}</span></span>
            ${i === state.install ? `<span class="badge ok">ACTIVE</span>` : `<button class="btn sm" data-install="${i}">Use player</button>`}
          </div>`).join(""), "Detected players on this PC")}
      </div>
      <div style="margin-top:14px">
        ${card("Target paths & instances", "target",
          pathRow("HD-Player.exe", inst.root + "\\HD-Player.exe") +
          pathRow("Qt slider DLL (FPS)", inst.root + "\\Qt6QuickControls2.dll") +
          `<div class="row"><div class="row-label"><strong>Running instances</strong><span>Explicit detection, never a startup scan</span></div>
          <div class="row-ctl"><button class="btn ghost sm" data-action="work" data-label="Detect instances" data-msg="2 instances detected (BSI_1, BSI_2)">${ico("phone")}Detect instances</button></div></div>`)}
      </div>
    </div>`;
  },

  /* 1 — Color studio */
  1() {
    const m = state.method;
    const pane = m === "hex" ? `
      ${card("Player palette targets", "target", [
        ["Sidebar surface", "#1B1E2B", true], ["Settings window", "#232736", true],
        ["Toggle accents", "#23E3FF", true], ["Button highlights", "#3A4157", false],
      ].map(([n, c, on], i) => `
        <div class="row"><div class="row-label"><strong>${n}</strong><span>Fixed binary slot ${i + 1}</span></div>
        <div class="row-ctl">${colorField("tgt" + i, c)}${switchHtml(on, "tgt" + i)}</div></div>`).join(""),
        "Fixed hex slots in the old player binary — edits update the live preview")}
      <div class="grid grid-2" style="margin-top:14px">
        ${card("Gradient theme", "drop", `
          <div class="gradient-bar" id="gradBar" style="background:linear-gradient(${state.gradDir},#d8faec,#23e3ff)"></div>
          <div class="gradient-stops">${colorField("g0", "#d8faec")}${colorField("g1", "#23e3ff")}
          <select class="field" style="width:130px" id="gradDir"><option value="90deg" ${state.gradDir === "90deg" ? "selected" : ""}>Left → right</option><option value="180deg" ${state.gradDir === "180deg" ? "selected" : ""}>Top → bottom</option></select></div>`,
          "", `<button class="btn sm" data-action="work" data-label="Apply gradient" data-msg="Gradient applied to 3 targets">Apply gradient</button>`)}
        ${card("Batch actions", "zap", `
          <div class="chip-row" style="margin-bottom:12px">
            <button class="btn ghost sm" data-action="reset-colors">${ico("undo")}Reset all</button>
            <button class="btn ghost sm" data-action="work" data-label="Preview hex" data-msg="Hex preview rendered">${ico("eye")}Preview</button>
            <button class="btn primary sm" data-action="work" data-label="Apply theme" data-msg="Theme applied — 4 slots patched">${ico("check")}Apply theme</button>
          </div>
          <div class="notice info">${ico("info")}<span>Hex mode writes fixed binary slots. QML mode edits the embedded palette with full gradient support.</span></div>`)}
      </div>` : `
      ${card("Embedded palette", "palette", `
        <table class="table"><thead><tr><th>Token</th><th>In EXE</th><th>New value</th></tr></thead><tbody>
        ${[["primary80", "#1B1E2B"], ["primary70", "#232736"], ["accentnormal", "#23E3FF"], ["primary60", "#2E3345"], ["primary10", "#12141D"]].map(([n, c], i) => `
          <tr><td class="mono">${n}</td><td class="mono">${c}</td><td>${colorField("qml" + i, c)}</td></tr>`).join("")}
        </tbody></table>`,
        m === "auto" ? "Auto picks QML for new players, Hex for legacy binaries" : "QML palette tokens — verified mapping",
        `<div class="chip-row"><button class="btn ghost sm" data-action="work" data-label="Load gradients" data-msg="6 gradient targets loaded">${ico("drop")}Gradients</button>
         <button class="btn ghost sm" data-action="toast" data-msg="Theme edits cleared">Clear edits</button>
         <button class="btn primary sm" data-action="work" data-label="Patch theme QML" data-msg="Theme QML patched — 5 tokens">${ico("check")}Patch theme</button></div>`)}
      <div style="margin-top:14px">${card("Recolor & presets", "sparkle", `
        <div class="chip-row">${PRESETS.map((p) => `<button class="chip" data-preset="${p.c}"><i style="display:inline-block;width:9px;height:9px;border-radius:3px;background:${p.c};margin-right:6px"></i>${p.name}</button>`).join("")}</div>
        <div class="row" style="margin-top:8px"><div class="row-label"><strong>Recolor switches from preset</strong><span>Derive toggle / accent colors from the chosen preset</span></div>
        <div class="row-ctl">${switchHtml(true, "recolor")}</div></div>`)}</div>`;
    return `<div class="stage-inner page-in">
      ${pageHead("Color studio", "Edit the embedded palette. Stage edits, dry-run, then patch — nothing writes until you apply.",
        `<button class="btn ghost" data-action="work" data-label="Dry run" data-msg="Dry run passed — 5 edits verified">${ico("eye")}Dry run</button>
         <button class="btn ghost" data-action="export-diag">${ico("download")}Diagnostics</button>`)}
      <div class="chip-row reveal" style="margin-bottom:14px" data-chipgroup="method">
        ${["auto", "qml", "hex"].map((x) => `<button class="chip ${m === x ? "active" : ""}" data-method="${x}">${x === "auto" ? "Auto" : x === "qml" ? "QML · new" : "Hex · legacy"}</button>`).join("")}
        <span class="badge ok" style="align-self:center;margin-left:8px">THEME LOADED</span>
      </div>
      ${pane}
    </div>`;
  },

  /* 2 — Resources */
  2() {
    const kinds = ["All kinds", "Images", "SVG", "Text-code", "Binary", "Fonts", "Modified vs backup"];
    const rows = RESOURCES.map((r, i) => ({ r: resView(i), i }))
      .filter(({ r }) => state.resKind === "All kinds" ? true : state.resKind === "Modified vs backup" ? r.modified : r.kind === state.resKind);
    const body = !state.scanned ? `
      <div class="empty">${ico("scan")}<strong>No scan yet</strong>
      <p>Resource scans are explicit. Opening this page never reads the EXE — press Scan resources when you are ready.</p>
      <button class="btn primary" data-action="scan">${ico("scan")}Scan resources</button></div>` :
      state.scanning ? `<div style="display:flex;flex-direction:column;gap:10px">${Array(6).fill('<div class="skeleton"></div>').join("")}</div>` : `
      <div style="display:flex;gap:8px;margin-bottom:12px">
        <input class="field" id="resSearch" placeholder='Search…  try "min:10kb max:2mb"' style="flex:1">
        <select class="field" style="width:160px" id="resKind">${kinds.map((k) => `<option ${k === state.resKind ? "selected" : ""}>${k}</option>`).join("")}</select>
      </div>
      <table class="table" id="resTable"><thead><tr><th>Name</th><th>Kind</th><th>Folder</th><th>Size</th><th>Budget</th><th></th></tr></thead><tbody>
      ${rows.map(({ r, i }) => `<tr data-res="${i}" style="cursor:pointer;${i === state.resSel ? "background:var(--accent-glow)" : ""}">
        <td><strong>${r.name}</strong>${r.modified ? ' <span class="badge warn">MOD</span>' : ""}</td><td><span class="badge ${r.kind === "Binary" ? "warn" : "info"}">${r.kind}</span></td>
        <td class="mono">${r.folder}</td><td class="mono">${r.size}</td>
        <td style="min-width:90px"><div class="progress"><i style="width:${r.budget}%"></i></div></td>
        <td>${ico("chev-r", "ic-sm")}</td></tr>`).join("") || `<tr><td colspan="6"><div class="empty" style="padding:18px"><strong>No matches</strong></div></td></tr>`}
      </tbody></table>`;
    const sel = resView(state.resSel);
    return `<div class="stage-inner page-in">
      ${pageHead("Embedded resources", "Browse, extract, replace and re-save every file inside the player's Qt resource pools.",
        `<button class="btn ghost" data-action="work" data-label="Extract all" data-msg="148 resources extracted to workspace">${ico("download")}Extract all</button>
         <button class="btn primary" data-action="scan" ${state.scanned ? "disabled" : ""}>${ico("scan")}Scan resources</button>`)}
      <div class="grid grid-2-1">
        ${card("Resource pool", "images", body, state.scanned && !state.scanning ? `148 entries · ${rows.length} shown · search supports min:/max: size filters` : "")}
        ${state.scanned && !state.scanning ? card("Selected resource", "file", `
          <div class="insp-target" style="margin-bottom:12px"><strong>${sel.name}</strong><code>:/ ${sel.folder}/${sel.name}</code><span class="insp-ver">${sel.kind} · ${sel.size}${sel.modified ? " · modified vs backup" : ""}</span></div>
          <span class="micro">SIZE BUDGET</span>
          <div class="progress" style="margin:6px 0 4px"><i style="width:${sel.budget}%"></i></div>
          <p style="font-size:11px;color:var(--text-dim);margin-bottom:12px">${sel.budget}% of slot capacity. Larger payloads need relocation and are flagged before writing.</p>
          <div class="chip-row">
            <button class="btn ghost sm" data-action="extract-res">${ico("download")}Extract</button>
            <button class="btn ghost sm" data-action="replace-res">${ico("upload")}Replace</button>
            <button class="btn primary sm" data-action="work" data-label="Save resource" data-msg="${sel.name} saved within budget">${ico("save")}Save code</button>
          </div>`) : ""}
      </div>
    </div>`;
  },

  /* 3 — Performance */
  3() {
    const inst = INSTALLS[state.install];
    return `<div class="stage-inner page-in">
      ${pageHead("FPS unlocker", "Patch the Qt slider DLL so the frame-cap slider reaches beyond the stock maximum.",
        `<button class="btn ghost" data-action="work" data-label="Analyze DLL" data-msg="Slider DLL analyzed — patchable">${ico("scan")}Analyze</button>
         <button class="btn ghost" data-action="work" data-label="Restore FPS" data-msg="Original DLL restored" data-after="fps-unpatch">Restore</button>
         <button class="btn primary" data-action="work" data-label="Patch FPS" data-msg="FPS cap patched to ${state.fps}" data-after="fps-patch">${ico("zap")}Patch FPS</button>`)}
      <div class="grid grid-2-1">
        ${card("Frame cap", "gauge", `
          <div class="slider-row" style="margin:6px 0 14px">
            <input type="range" id="fpsRange" min="60" max="1440" step="30" value="${state.fps}">
            <span class="slider-val"><span id="fpsVal">${state.fps}</span> <small>FPS</small></span>
          </div>
          <div class="chip-row" data-chipgroup="fps">
            ${[60, 120, 240, 360, 720, 1440].map((v) => `<button class="chip ${state.fps === v ? "active" : ""}" data-fps="${v}">${v}</button>`).join("")}
          </div>
          <div class="row" style="margin-top:10px"><div class="row-label"><strong>Automatically select the Qt slider DLL</strong><span>Recommended — resolves the right DLL per install</span></div>
          <div class="row-ctl">${switchHtml(true, "fpsauto")}</div></div>
          ${state.fpsPatched ? `<div class="notice ok" style="margin-top:12px">${ico("check")}<span>Patched: slider now reaches ${state.fps} FPS. Restore returns the stock DLL.</span></div>` : ""}`,
          "Stepper range 60–1440 · step 30")}
        ${card("How it works", "info", `
          <div class="notice info" style="margin-bottom:10px">${ico("info")}<span>The stock slider stops at the player's built-in cap. This patch raises the DLL's maximum so higher refresh rates become selectable.</span></div>
          <div class="notice warn">${ico("alert")}<span>Very high caps depend on your GPU and the game itself. Restore is always one click.</span></div>`)}
      </div>
      <div style="margin-top:14px">${card("Target", "target", pathRow("Qt slider DLL", inst.root + "\\Qt6QuickControls2.dll"))}</div>
    </div>`;
  },

  /* 4 — Integrity */
  4() {
    const inst = INSTALLS[state.install];
    return `<div class="stage-inner page-in">
      ${pageHead("Integrity & safety", "Bypass the player's disk-integrity check so modified resources keep loading.",
        `<button class="btn ghost" data-action="work" data-label="Integrity check" data-msg="Integrity check located — stock">${ico("scan")}Check</button>
         <button class="btn ghost" data-action="work" data-label="Restore integrity" data-msg="Integrity check restored">Restore</button>
         <button class="btn primary" data-action="work" data-label="Bypass integrity" data-msg="Integrity bypass applied">${ico("shield")}Bypass</button>`)}
      <div class="grid grid-2">
        ${card("Guard state", "shield", `
          <div class="list-row"><span class="list-ico">${ico("shield")}</span><span class="list-body"><strong>Disk integrity check</strong><span>HD-Player.exe · verification routine</span></span><span class="badge warn">STOCK</span></div>
          <div class="list-row"><span class="list-ico">${ico("hdd")}</span><span class="list-body"><strong>Resource hash gate</strong><span>Refuses modified QML / images when active</span></span><span class="badge warn">ACTIVE</span></div>
          <div class="list-row"><span class="list-ico">${ico("archive")}</span><span class="list-body"><strong>Backup coverage</strong><span>Original bytes saved before every bypass</span></span><span class="badge ok">3 SNAPSHOTS</span></div>`)}
        ${card("Target & notes", "target", pathRow("HD-Player.exe", inst.root + "\\HD-Player.exe") + `
          <div class="notice warn" style="margin-top:12px">${ico("alert")}<span>Bypassing integrity is reversible, but keep backups current. Restore returns the exact original bytes.</span></div>`)}
      </div>
    </div>`;
  },

  /* 5 — Boot experience */
  5() {
    const styles = [["aurora", "Aurora glow"], ["orbit", "Orbit rings"], ["pulse", "Pulse wave"], ["solar", "Solar flare"], ["mp4", "Custom MP4"]];
    const inst = INSTALLS[state.install];
    const stage = state.bootVideo && state.bootStyle === "mp4"
      ? `<div class="boot-stage boot-mp4"><video src="${state.bootVideo}" autoplay muted loop playsinline></video><div class="boot-msg">${esc(state.bootMsg)}</div></div>`
      : `<div class="boot-stage boot-${state.bootStyle}">
          <div class="boot-aura"></div><div class="boot-ring"></div><div class="boot-dot"></div>
          <div class="boot-logo ${state.bootLogo ? "has-img" : ""}" ${state.bootLogo ? `style="background-image:url(${state.bootLogo})"` : ""}>BS</div>
          <div class="boot-msg" id="bootMsgView">${esc(state.bootMsg)}</div>
        </div>`;
    return `<div class="stage-inner page-in">
      ${pageHead("Boot experience", "Replace the boot screen with an animated style or your own MP4, and tune the hold time.",
        `<button class="btn ghost" data-action="choose-logo">${ico("images")}Load logo</button>
         <button class="btn ghost" data-action="toast" data-msg="Saved to workspace profile">Save to profile</button>
         <button class="btn primary" data-action="work" data-label="Install boot" data-msg="Boot screen installed (${styles.find(s => s[0] === state.bootStyle)[1]})">${ico("boot")}Install boot</button>`)}
      <div class="grid grid-2">
        ${card("Boot style", "sparkle", `
          <div class="chip-row" data-chipgroup="boot" style="margin-bottom:14px">
            ${styles.map(([id, n]) => `<button class="chip ${state.bootStyle === id ? "active" : ""}" data-boot="${id}">${n}</button>`).join("")}
          </div>
          <div class="row"><div class="row-label"><strong>Startup message</strong><span>Shown under the logo · 120 characters max</span></div></div>
          <input class="field" id="bootMsgInput" maxlength="120" value="${esc(state.bootMsg)}" style="margin:6px 0 12px">
          <div class="row"><div class="row-label"><strong>Boot hold</strong><span>0–15000 ms before the player UI appears</span></div>
          <div class="row-ctl">${stepper("hold", state.bootHold, " ms")}</div></div>
          ${state.bootStyle === "mp4" ? `<div class="chip-row" style="margin-top:12px"><button class="btn ghost sm" data-action="choose-mp4">${ico("play")}Choose MP4</button>
            <span class="badge ${state.bootVideo ? "ok" : "dim"}" style="align-self:center">${state.bootVideo ? "VIDEO LOADED" : "NO VIDEO"}</span></div>
            <div class="notice info" style="margin-top:10px">${ico("info")}<span>Writes Assets/BootScreen.html + Promo.mp4. Inspect the MP4 in the workspace before installing.</span></div>` : ""}
          ${state.bootLogo ? `<div class="chip-row" style="margin-top:10px"><button class="btn ghost sm" data-action="clear-logo">${ico("trash")}Remove logo</button></div>` : ""}`)}
        ${card("Live preview", "eye", stage + `
          <div class="chip-row" style="margin-top:12px"><button class="btn ghost sm" data-action="replay-boot">${ico("refresh")}Replay</button>
          <span class="badge dim" style="align-self:center">Honors reduce-motion</span></div>`)}
      </div>
      <div style="margin-top:14px">${card("Target", "target", pathRow("HD-Player.exe", inst.root + "\\HD-Player.exe"))}</div>
    </div>`;
  },

  /* 6 — Player interface */
  6() {
    const tabs = ["Layout & clean-up", "About editor", "Remove items", "Appearance studio", "Settings panel", "Shaders"];
    const t = state.uiTab;
    let body = "";
    if (t === 0) body = `
      ${card("Clean player UI", "sparkle", `<div class="chip-row">
        <button class="btn primary sm" data-action="work" data-label="Clean player UI" data-msg="One-click clean applied">Clean</button>
        <button class="btn ghost sm" data-action="work" data-label="Update clean" data-msg="Clean layout updated">Update</button>
        <button class="btn ghost sm" data-action="work" data-label="Restore stock" data-msg="Stock layout restored">Restore stock</button></div>`, "One reversible tweak that tidies the whole player")}
      <div class="grid grid-2" style="margin-top:14px">
        ${card("Layout tweaks (QML)", "layout", [
          ["Compact top bar", "Reduce chrome height", true],
          ["Rounded window corners", "12 px radius on the player frame", true],
          ["Hide side rail labels", "Icons only below 900 px", false],
        ].map(([n, d, on], i) => `<div class="row"><div class="row-label"><strong>${n}</strong><span>${d}</span></div>
          <div class="row-ctl">${switchHtml(on, "lt" + i)}<button class="btn ghost sm" data-action="work" data-label="Apply tweak" data-msg="${n} applied">Apply</button></div></div>`).join(""))}
        ${card("Top-bar button order", "grid", state.order.map((n, i) => `
          <div class="row" style="${state.orderHidden.has(i) ? "opacity:0.45" : ""}"><div class="row-label"><strong class="mono">${i + 1} · ${n}</strong>${state.orderHidden.has(i) ? "<span>hidden</span>" : ""}</div>
          <div class="row-ctl"><button class="icon-btn sm" data-move="up" data-idx="${i}" title="Move up" ${i === 0 ? "disabled" : ""}>${ico("chev-d", "ic-sm")}</button>
          <button class="icon-btn sm" data-move="down" data-idx="${i}" title="Move down" ${i === state.order.length - 1 ? "disabled" : ""}>${ico("chev-d", "ic-sm")}</button>
          ${switchHtml(!state.orderHidden.has(i), "ord" + i)}</div></div>`).join("") + `
          <div class="chip-row" style="margin-top:10px"><button class="btn primary sm" data-action="apply-order">Apply order</button>
          <button class="btn ghost sm" data-action="reset-order">Reset</button></div>`, "↑ ↓ reorder · switch hides (fixed rows stay)")}
      </div>`;
    else if (t === 1) body = `
      <div class="grid grid-2">
        ${card("Settings → About page", "info", `
          <textarea class="field" id="aboutText" rows="5">${esc(state.aboutText)}</textarea>
          <div class="chip-row" style="margin-top:10px">
            <button class="btn ghost sm" data-action="work" data-label="Diagnose About" data-msg="About page diagnosed — 2 sections, 3 links">${ico("scan")}Diagnose</button>
            <button class="btn ghost sm" data-action="restore-about">Restore stock</button>
            <button class="btn primary sm" data-action="work" data-label="Apply About" data-msg="About page applied">${ico("check")}Apply</button>
          </div>`, "Exactly what the page prints now — edits preview live")}
        ${card("Live preview", "eye", `
          <div class="about-mock">
            <div class="am-logo">BS</div><strong>BlueStacks</strong>
            <p id="aboutMockText">${esc(state.aboutText).replace(/\n/g, "<br>")}</p>
            <div class="am-links" id="aboutMockLinks" ${state.aboutLinks ? "" : "hidden"}><span>Website</span><span>Discord</span><span>Support</span></div>
          </div>
          <div class="row" style="margin-top:10px"><div class="row-label"><strong>Show links section</strong></div>${switchHtml(state.aboutLinks, "aboutlinks")}</div>`)}
      </div>`;
    else if (t === 2) body = `
      ${card("Ads / UI removal", "trash", `
        <div class="chip-row" style="margin-bottom:12px">
          <button class="btn ghost sm" data-action="removal-all">Select all</button>
          <button class="btn ghost sm" data-action="removal-none">Clear</button>
          <button class="btn primary sm" data-action="work" data-label="Apply removals" data-msg="${state.removals.size} items removed">Apply removals (${state.removals.size})</button>
          <button class="btn ghost sm" data-action="work" data-label="Restore backup" data-msg="Removals restored from backup">Restore backup</button>
        </div>
        <div class="grid grid-2" style="gap:7px">
        ${REMOVALS.map((n, i) => `<div class="row" style="border:1px solid var(--border);border-radius:8px;padding:8px 11px">
          <div class="row-label"><strong>${n}</strong></div>${switchHtml(state.removals.has(i), "rmv" + i)}</div>`).join("")}
        </div>`, "Read from the engine — never invented")}
      </div>`;
    else if (t === 3) body = `
      ${card("Player Appearance Studio", "sparkle", `
        <table class="table"><thead><tr><th>Token</th><th>Current</th><th>Range</th><th>New</th></tr></thead><tbody>
        ${[["fontSize.body", 13, "10–18"], ["radius.card", 14, "0–24"], ["spacing.row", 8, "4–16"], ["indicator.size", 6, "4–10"], ["chrome.height", 42, "32–56"]].map(([n, v, r], i) => `
          <tr><td class="mono">${n}</td><td class="mono">${v}</td><td class="mono">${r}</td><td>${stepper("tok" + i, v)}</td></tr>`).join("")}
        </tbody></table>
        <div class="chip-row" style="margin-top:12px">
          <button class="btn ghost sm" data-action="work" data-label="Inspect tokens" data-msg="5 safe numeric tokens inspected">${ico("scan")}Inspect tokens</button>
          <button class="btn ghost sm" data-action="toast" data-msg="Edits staged to workspace">Stage edits</button>
          <button class="btn ghost sm" data-action="work" data-label="Dry run" data-msg="Dry run passed">Dry run</button>
          <button class="btn primary sm" data-action="work" data-label="Apply verified batch" data-msg="Appearance batch applied">${ico("check")}Apply verified batch</button>
        </div>`, "Safe numeric QML tokens only — applied through the verified workspace batch")}
      </div>`;
    else if (t === 4) body = `
      <div class="grid grid-2">
        ${card("Rebuild the Settings panel", "settings", `
          <div class="insp-stats" style="margin-bottom:12px">
            <div><b>6</b><span>native tabs</span></div><div><b>4</b><span>visible</span></div><div><b>OK</b><span>QML deps</span></div>
          </div>
          ${["Preferences", "Display", "Engine", "About", "Shaders", "Advanced"].map((n, i) => `
            <div class="row"><div class="row-label"><strong>${n}</strong></div>${switchHtml(i !== 5, "sp" + i)}</div>`).join("")}
          <div class="chip-row" style="margin-top:12px">
            <button class="btn ghost sm" data-action="work" data-label="Re-inspect panel" data-msg="Panel re-inspected">Re-inspect</button>
            <button class="btn primary sm" data-action="work" data-label="Rebuild panel" data-msg="Settings panel rebuilt">Rebuild</button>
            <button class="btn ghost sm" data-action="work" data-label="Restore panel" data-msg="Original panel restored">Restore original</button>
          </div>`, "Native tab visibility + verified rebuild")}
        ${card("About page identity", "info", `
          <div class="row"><div class="row-label"><strong>Name under logo</strong></div><input class="field" style="width:170px" value="BlueStacks"></div>
          <div class="row"><div class="row-label"><strong>Subtitle</strong></div><input class="field" style="width:170px" value="App Player"></div>
          <div class="row"><div class="row-label"><strong>Logo asset</strong></div><button class="btn ghost sm" data-action="choose-logo">${ico("images")}Choose</button></div>
          <div class="notice info" style="margin-top:10px">${ico("info")}<span>The rebuilt panel is written into a fixed EXE resource slot — the template stays lean and follows the player's own palette.</span></div>`)}
      </div>`;
    else body = `
      ${card("Native shaders (experimental)", "zap", `
        <div class="notice warn" style="margin-bottom:12px">${ico("alert")}<span>Installs BSIShaders.dll and a real Settings → Shaders tab. Transactional: every step can be recovered.</span></div>
        <div class="list-row"><span class="list-ico">${ico("chip")}</span><span class="list-body"><strong>BSIShaders.dll</strong><span class="mono" style="font-size:10px">SHA-256 verified · not installed</span></span><span class="badge dim">ABSENT</span></div>
        <div class="chip-row" style="margin-top:12px">
          <button class="btn ghost sm" data-action="work" data-label="Inspect compatibility" data-msg="Compatibility OK — Qt 6.8.3">${ico("scan")}Inspect compatibility</button>
          <button class="btn primary sm" data-action="work" data-label="Install shaders" data-msg="Shaders installed + Settings tab added">${ico("download")}Review & install</button>
          <button class="btn ghost sm" data-action="work" data-label="Remove shaders" data-msg="Shaders removed">Remove</button>
          <button class="btn ghost sm" data-action="work" data-label="Recover transaction" data-msg="Transaction recovered">Recover</button>
        </div>`)}
      </div>`;
    return `<div class="stage-inner page-in">
      ${pageHead("Player interface", "Six editors for the player's own UI — layout, About, removals, tokens, Settings panel and shaders.",
        `<button class="btn ghost" data-action="toast" data-msg="Explorer opens at the install folder in the real app">${ico("folder")}Open folder</button>
         <button class="btn ghost" data-action="work" data-label="Restore backup" data-msg="Backup restored">Restore backup</button>`)}
      <div class="chip-row reveal" style="margin-bottom:14px" data-chipgroup="uitab">
        ${tabs.map((n, i) => `<button class="chip ${t === i ? "active" : ""}" data-uitab="${i}">${n}</button>`).join("")}
      </div>
      ${body}
    </div>`;
  },

  /* 7 — Discord presence */
  7() {
    const inst = INSTALLS[state.install];
    return `<div class="stage-inner page-in">
      ${pageHead("Discord Rich Presence", "Swap the application ID so Discord shows your own app while the player runs.")}
      <div class="grid grid-2">
        ${card("1 · Executable", "file", pathRow("HD-Player.exe", inst.root + "\\HD-Player.exe") + `
          <div class="row"><div class="row-label"><strong>Offline scan</strong><span>Read the binary without launching the player</span></div>${switchHtml(true, "offline")}</div>
          <div class="chip-row" style="margin-top:10px"><button class="btn ghost sm" data-action="toast" data-msg="Rescanned">${ico("refresh")}Rescan</button>
          <button class="btn primary sm" data-action="work" data-label="Find application ID" data-msg="Application ID found: 1093847562019384756">${ico("search")}Find application ID</button></div>`)}
        ${card("2 · Current application ID", "discord", `
          <div style="display:flex;align-items:center;gap:10px;margin-bottom:10px"><span class="badge ok">PATCHED</span><span style="font-size:11px;color:var(--text-dim)">backup kept · 0 leftover copies</span></div>
          <div class="field mono" style="font-size:16px;padding:12px;text-align:center;letter-spacing:0.06em">1093847562019384756</div>
          <p style="font-size:11px;color:var(--text-dim);margin-top:8px">App: <strong>My Custom Player</strong> · original ID 483920175620193847</p>`)}
        ${card("3 · New application ID", "link", `
          <input class="field mono" id="rpcNewId" placeholder="17–20 digit Discord application ID" value="1093847562019384756">
          <div class="chip-row" style="margin-top:10px">
            <button class="btn primary sm" data-action="rpc-replace">Replace ID</button>
            <button class="btn ghost sm" data-action="work" data-label="Undo" data-msg="Last change undone">${ico("undo")}Undo last change</button>
          </div>
          <p style="font-size:11px;color:var(--text-faint);margin-top:8px">Advanced: override the old ID manually if auto-detection misses a copy.</p>`)}
        ${card("4 · Windows name", "monitor", `
          <div class="row"><div class="row-label"><strong>FileDescription</strong><span>max 64 chars</span></div><input class="field" style="width:180px" value="BSI Custom Player"></div>
          <div class="row"><div class="row-label"><strong>ProductName</strong><span>max 64 chars</span></div><input class="field" style="width:180px" value="BSI Player"></div>
          <div class="chip-row" style="margin-top:10px"><button class="btn primary sm" data-action="work" data-label="Apply name" data-msg="Windows names applied">Apply name</button></div>`)}
      </div>
    </div>`;
  },

  /* 8 — Animated presence */
  8() {
    const inst = INSTALLS[state.install];
    return `<div class="stage-inner page-in">
      ${pageHead("GIF RPC · animated presence", "Install an RPC-only version.dll that rotates your details lines and shows a custom image.",
        `<button class="btn ghost" data-action="work" data-label="Check DLL" data-msg="version.dll inspected — RPC-only build present">${ico("scan")}Check DLL</button>
         <button class="btn ghost" data-action="toast" data-msg="Settings saved to profile">Save to profile</button>
         <button class="btn primary" data-action="work" data-label="Install GIF RPC" data-msg="GIF RPC installed">${ico("download")}Install / apply</button>`)}
      <div class="grid grid-2-1">
        ${card("Presence configuration", "gif", `
          <div class="row"><div class="row-label"><strong>Application ID</strong></div><input class="field mono" style="width:220px" value="1093847562019384756"></div>
          <div class="row"><div class="row-label"><strong>State</strong></div><input class="field" style="width:220px" value="Playing on my custom player"></div>
          <div class="row" style="align-items:flex-start"><div class="row-label"><strong>Rotating details</strong><span>one line per entry · up to 10</span></div>
          <textarea class="field" id="gifLines" style="width:220px" rows="3">BlueStacks 5 · customized
VOID theme active
144 FPS unlocked</textarea></div>
          <div class="row"><div class="row-label"><strong>Large image key / URL</strong></div><input class="field" style="width:220px" value="bsi_logo"></div>
          <div class="row"><div class="row-label"><strong>Rotate interval</strong><span>5–60 s</span></div>${stepper("rot", 8, " s")}</div>
          <div class="row"><div class="row-label"><strong>Enable RPC</strong></div>${switchHtml(true, "rpc")}</div>
          <div class="row"><div class="row-label"><strong>Show elapsed time</strong></div>${switchHtml(true, "elapsed")}</div>`)}
        <div style="display:flex;flex-direction:column;gap:14px">
          ${card("Live card", "eye", `<div class="gif-card"><div class="gif-avatar">${ico("discord")}</div>
            <div><strong style="font-size:13px">My Custom Player</strong>
            <p style="font-size:11.5px;color:var(--text-dim)">Playing on my custom player</p>
            <p style="font-size:11px;color:var(--accent)" id="gifLine">VOID theme active</p>
            <p style="font-size:10px;color:var(--text-faint)">02:14 elapsed</p></div></div>`)}
          ${card("Danger zone", "alert", `
            <div class="row"><div class="row-label"><strong>Replace third-party version.dll</strong><span>Overwrites an existing proxy</span></div>${switchHtml(false, "replace3rd")}</div>
            <button class="btn danger sm" style="margin-top:10px" data-action="work" data-label="Remove GIF RPC" data-msg="GIF RPC removed, original restored">${ico("trash")}Remove / restore</button>`)}
        </div>
      </div>
      <div style="margin-top:14px">${card("Target", "target", pathRow("version.dll", inst.root + "\\version.dll"))}</div>
    </div>`;
  },

  /* 9 — Patch workspace */
  9() {
    return `<div class="stage-inner page-in">
      ${pageHead("Customization workspace", "The verified batch pipeline: inspect → stage → dry-run → acknowledge → apply.",
        `<button class="btn ghost" data-action="export-diag">${ico("download")}Export diagnostics</button>`)}
      <div class="grid grid-2">
        ${card("Compatibility & capacity", "scan", `
          <div class="insp-target" style="margin-bottom:10px"><strong>HD-Player.exe</strong><code class="mono" style="font-size:9.5px">SHA-256 9f2c…a41e · Qt 6.8.3 · capacity OK · no relocation needed</code></div>
          <button class="btn ghost sm" data-action="work" data-label="Inspect EXE" data-msg="EXE inspected — capacity OK">${ico("scan")}Inspect EXE</button>`)}
        ${card("Profiles", "save", `
          <div class="row"><div class="row-label"><strong>Profile name</strong></div><input class="field" id="profileName" style="width:180px" value="my-void-setup"></div>
          <div class="chip-row" style="margin-top:10px">
            <button class="btn ghost sm" data-action="import-profile">${ico("upload")}Import JSON</button>
            <button class="btn ghost sm" data-action="export-profile">${ico("download")}Export JSON</button>
          </div>`)}
        ${card("Batch plan", "layers", `
          <div class="list-row"><span class="list-ico">${ico("palette")}</span><span class="list-body"><strong>Theme · 5 token edits</strong><span>staged from Color studio</span></span><span class="badge info">QUEUED</span></div>
          <div class="list-row"><span class="list-ico">${ico("boot")}</span><span class="list-body"><strong>Boot · ${state.bootStyle}</strong><span>hold ${state.bootHold} ms</span></span><span class="badge info">QUEUED</span></div>
          <div class="chip-row" style="margin-top:12px">
            <button class="btn ghost sm" data-action="toast" data-msg="Batch cleared">Clear batch</button>
            <button class="btn ghost sm" data-action="work" data-label="Dry run" data-msg="Dry run passed — hash-bound plan verified">${ico("eye")}Dry run</button>
            <button class="btn primary sm" data-action="work" data-label="Review & apply" data-msg="Batch applied — 2 operations, SHA-256 confirmed">${ico("check")}Review & apply</button>
          </div>`, "Hash-bound: the plan refuses to apply if the EXE changed")}
        ${card("Recovery center", "archive", `
          <select class="field" style="margin-bottom:10px"><option>snapshot-2026-12-04-0912.json</option><option>snapshot-2026-12-03-1840.json</option></select>
          <div class="chip-row"><button class="btn ghost sm" data-action="toast" data-msg="History refreshed">${ico("refresh")}Refresh</button>
          <button class="btn ghost sm" data-nav="11">${ico("archive")}Open backups</button></div>`)}
        ${card("Image preparation", "images", `
          <div class="row"><div class="row-label"><strong>Output size</strong><span>center-crop to target</span></div>
          <div class="row-ctl">${stepper("imgw", 512)}<span style="color:var(--text-faint)">×</span>${stepper("imgh", 512)}</div></div>
          <div class="chip-row" style="margin-top:10px" data-chipgroup="imgfmt">
            <button class="chip active">PNG</button><button class="chip">JPEG</button><button class="chip">WebP</button>
            <button class="btn ghost sm" data-action="export-image">${ico("download")}Export</button>
          </div>`)}
        ${card("Boot video assistant", "play", `
          <div class="notice info" style="margin-bottom:10px">${ico("info")}<span>Inspect an MP4 with the same Qt decoder the player uses. Preview pauses on navigation and busy states.</span></div>
          <div class="chip-row"><button class="btn ghost sm" data-action="choose-mp4">${ico("folder")}Choose MP4</button>
          <button class="btn ghost sm" data-action="work" data-label="Inspect MP4" data-msg="MP4 inspected — 1280×720 · 6 s · H.264">${ico("scan")}Inspect</button></div>`)}
      </div>
    </div>`;
  },

  /* 10 — Debloat & disk */
  10() {
    const t = state.debloatTab;
    const adb = `
      <div class="grid grid-2-1">
        ${card("Live ADB apps", "phone", `
          <div style="display:flex;gap:8px;margin-bottom:12px">
            <select class="field" style="width:150px"><option>BSI_1</option><option>BSI_2</option></select>
            <input class="field" id="adbSearch" placeholder="Search packages…" style="flex:1">
            <button class="btn primary sm" data-action="work" data-label="Scan apps" data-msg="42 packages listed">${ico("scan")}Scan apps</button>
          </div>
          <div class="grid grid-2" style="gap:6px" id="adbGrid">
          ${["com.bluestacks.appfinder", "com.bluestacks.games", "com.android.calendar", "com.android.email", "com.bluestacks.cloud", "com.android.music", "com.bluestacks.promo", "com.android.wallpaper"].map((p, i) => `
            <div class="row adb-row" data-pkg="${p}" style="border:1px solid var(--border);border-radius:8px;padding:7px 10px">
              <div class="row-label"><strong class="mono" style="font-size:10.5px">${p}</strong><span>${i < 3 ? "suggested" : "installed"}</span></div>
              ${switchHtml(i < 3, "adb" + i)}</div>`).join("")}
          </div>
          <div class="chip-row" style="margin-top:12px">
            <button class="btn primary sm" data-action="work" data-label="Remove ticked apps" data-msg="3 packages removed (undo kept)">${ico("trash")}Remove ticked</button>
            <button class="btn ghost sm" data-action="work" data-label="Undo apps" data-msg="Apps restored">${ico("undo")}Undo</button>
          </div>`, "Suggestions pre-checked · removal is undoable")}
        ${card("Guest storage", "hdd", `
          <div class="row"><div class="row-label"><strong>Empty /sdcard/Download</strong></div>${switchHtml(false, "dl")}</div>
          <div class="row"><div class="row-label"><strong>Keep a PC copy first</strong></div>${switchHtml(true, "keep")}</div>
          <div class="row"><div class="row-label"><strong>Also Android/data + obb</strong></div>${switchHtml(false, "obb")}</div>
          <button class="btn ghost sm" style="margin-top:10px" data-action="work" data-label="Clean storage" data-msg="Guest storage cleaned">Clean storage</button>`)}
      </div>`;
    const disk = `
      <div class="grid grid-2-1">
        ${card("Root disk file manager", "hdd", `
          <div class="notice warn" style="margin-bottom:12px">${ico("alert")}<span>Read-only until you enable write. A dirty ext4 journal is refused — repair it in the player first.</span></div>
          <div class="tree">
            <div class="tree-row sel">${ico("folder")}Root.vhd</div>
            <div class="tree-row tree-indent">${ico("folder")}system</div>
            <div class="tree-row tree-indent">${ico("folder")}data</div>
            <div class="tree-row tree-indent" style="padding-left:44px">${ico("folder")}app</div>
            <div class="tree-row tree-indent" style="padding-left:44px">${ico("file")}build.prop</div>
            <div class="tree-row tree-indent">${ico("file")}default.prop</div>
          </div>
          <div class="chip-row" style="margin-top:12px">
            <button class="btn ghost sm" data-action="toast" data-msg="Add-file picker opens natively">${ico("plus")}Add file</button>
            <button class="btn ghost sm" data-action="toast" data-msg="New folder created">${ico("folder")}New folder</button>
            <button class="btn ghost sm" data-action="toast" data-msg="Extract dialog opens natively">${ico("download")}Extract</button>
            <button class="btn ghost sm" data-action="toast" data-msg="Rename dialog opens natively">Rename</button>
            <button class="btn ghost sm" data-action="work" data-label="Undo disk op" data-msg="Last disk operation undone">${ico("undo")}Undo</button>
            <button class="btn primary sm" data-action="work" data-label="Enable write" data-msg="Write enabled — journal clean">${ico("check")}Enable write</button>
          </div>`, "Full ext4 manager: copy / move / replace / delete with undo")}
        ${card("Engine image", "archive", `
          <div class="row"><div class="row-label"><strong>Engine package</strong><span class="mono" style="font-size:10px">BlueStacks_nxt\\Engine.7z</span></div>
          <button class="btn ghost sm" data-action="toast" data-msg="Picker opens natively">${ico("folder")}Find</button></div>
          <div class="chip-row" style="margin-top:10px">
            <button class="btn ghost sm" data-action="work" data-label="Open engine archive" data-msg="Engine archive opened (built-in 7-Zip)">${ico("archive")}Open archive</button>
          </div>
          <div class="notice info" style="margin-top:12px">${ico("info")}<span>Data.vhdx is a different image — the tools here target Root.vhd / VHDX only.</span></div>`)}
      </div>`;
    return `<div class="stage-inner page-in">
      ${pageHead("Debloat & disk manager", "Remove bundled apps, flip engine settings switches, and manage the root filesystem.",
        `<button class="btn ghost" data-action="work" data-label="Load status" data-msg="Installation status loaded">${ico("refresh")}Load status</button>`)}
      <div class="chip-row reveal" style="margin-bottom:14px" data-chipgroup="debloattab">
        <button class="chip ${t === 0 ? "active" : ""}" data-dtab="0">Live ADB apps</button>
        <button class="chip ${t === 1 ? "active" : ""}" data-dtab="1">Root disk manager</button>
      </div>
      ${t === 0 ? adb : disk}
      <div style="margin-top:14px">
        ${card("Settings switches", "settings", `
          <div class="chip-row" style="margin-bottom:10px"><button class="btn ghost sm" data-action="toast" data-msg="All selected">Select all</button>
          <button class="btn primary sm" data-action="work" data-label="Apply switches" data-msg="4 switches applied">Apply</button>
          <button class="btn ghost sm" data-action="work" data-label="Restore switches" data-msg="Switches restored">Undo</button></div>
          ${[["Disable ads services", true, false], ["Disable telemetry", true, false], ["Block cloud sync", false, true], ["Hosts-file ad block", true, false], ["Performance tuning flags", false, false], ["Disable crash reporter", false, true]].map(([n, on, placed], i) => `
            <div class="row"><div class="row-label"><strong>${n}</strong>${placed ? '<span>Already in place</span>' : ""}</div>
            <div class="row-ctl">${placed ? '<span class="badge ok">IN PLACE</span>' : switchHtml(on, "sw" + i)}</div></div>`).join("")}`,
          "Ads, telemetry, cloud, hosts, tuning — read from the engine")}
      </div>
    </div>`;
  },

  /* 11 — Backups */
  11() {
    const journal = state.logs.filter((l) => l.kind !== "dim").slice(-12).reverse();
    return `<div class="stage-inner page-in">
      ${pageHead("Backups & recovery", "Every patch keeps the original bytes. Restore requires the exact post-patch hash.",
        `<button class="btn ghost" data-action="toast" data-msg="Snapshots refreshed">${ico("refresh")}Refresh snapshots</button>`)}
      ${card("Snapshots", "archive", `
        <table class="table"><thead><tr><th>Snapshot</th><th>Created</th><th>Operations</th><th>Hash</th><th></th></tr></thead><tbody>
        ${[["snapshot-2026-12-04-0912", "Today · 09:12", "theme + boot", "9f2c…a41e"], ["snapshot-2026-12-03-1840", "Yesterday · 18:40", "removals ×6", "77b0…c2d9"], ["snapshot-2026-12-01-1204", "Dec 1 · 12:04", "fps patch", "e19a…08f3"]].map(([n, d, o, h], i) => `
          <tr><td><strong class="mono" style="font-size:11px">${n}</strong></td><td>${d}</td><td><span class="badge info">${o}</span></td><td class="mono">${h}</td>
          <td><button class="btn ${i === 0 ? "primary" : "ghost"} sm" data-action="work" data-label="Restore snapshot" data-msg="${n} restored — hash verified">${ico("undo")}Restore</button></td></tr>`).join("")}
        </tbody></table>`, "Restore is refused if the EXE no longer matches the recorded hash")}
      <div class="grid grid-2" style="margin-top:14px">
        ${card("Snapshot detail", "file", `
          <pre class="field mono" style="font-size:10.5px;white-space:pre-wrap">{ "exe": "HD-Player.exe", "sha256": "9f2c…a41e",
  "ops": ["theme-qml:5-tokens", "boot:aurora:2500ms"],
  "backup": "workspace/backups/2026-12-04-0912.bin" }</pre>`)}
        ${card("Session journal", "clock", journal.length ? journal.map((l) => `
          <div class="journal-row"><time>${l.t}</time><span style="color:var(--${l.kind === "ok" ? "ok" : l.kind === "warn" ? "warn" : l.kind === "danger" ? "danger" : "info"})">${esc(l.msg)}</span></div>`).join("")
          : `<div class="empty" style="padding:16px"><strong>No operations yet</strong><p>Actions you run appear here.</p></div>`,
          "New: every verified operation this session")}
      </div>
    </div>`;
  },

  /* 12 — Add-ons / Collection (fully working) */
  12() {
    const sk = state.skin;
    const stepBadge = (done, active) => done ? '<span class="badge ok">DONE</span>' : active ? '<span class="badge info">READY</span>' : '<span class="badge dim">LOCKED</span>';
    return `<div class="stage-inner page-in">
      ${pageHead("Make it yours.", "Six editable skin bases. Stage a pack, dry-run it, then deploy verified GUI components.",
        `<button class="btn ghost" data-action="import-skin">${ico("upload")}Import JSON</button>
         <button class="btn ghost" data-action="save-skin">${ico("save")}Save as JSON</button>`)}
      <div class="pack-grid reveal">
        ${PACKS.map((p, i) => `<div class="pack-card ${sk.pack === i ? "sel" : ""}" data-pack="${i}" role="button" tabindex="0">
          <div class="pack-cover" style="background:linear-gradient(135deg,${p.surface},${p.accent})">${ico(p.icon)}</div>
          <div class="pack-body"><strong>${p.name}</strong><p>${p.desc}</p>
          <div class="chip-row"><button class="btn primary sm" data-action="stage-pack" data-pack="${i}">Stage</button>
          <button class="btn ghost sm" data-action="preview-pack" data-pack="${i}" title="Preview">${ico("play")}</button></div></div></div>`).join("")}
      </div>
      <div class="grid grid-2" style="margin-top:14px">
        ${card("Live skin preview", "eye", `
          <div class="skin-mock motion-${sk.motion} fam-${sk.family}" id="skinMock" style="--sm-accent:${sk.accent};--sm-surface:${sk.surface};--sm-radius:${sk.corners}px">
            <div class="sm-title"><i></i><i></i><i></i><span id="smName">${esc(sk.name)}</span></div>
            <div class="sm-body">
              <div class="sm-side"><b></b><b></b><b></b><b></b></div>
              <div class="sm-main"><div class="sm-cards"><i></i><i></i><i></i><i></i></div>
              <span class="sm-btn" style="padding:${Math.round(sk.padding * 0.6)}px ${sk.padding + 6}px;height:${sk.height}px;display:inline-flex;align-items:center">Play now</span></div>
            </div>
          </div>
          <div class="chip-row" style="margin-top:12px">
            <button class="btn ghost sm" data-action="replay-skin">${ico("refresh")}Replay</button>
            <span class="badge ${sk.deployed ? "ok" : sk.verified ? "info" : sk.staged ? "warn" : "dim"}">${sk.deployed ? "DEPLOYED" : sk.verified ? "VERIFIED" : sk.staged ? "STAGED" : "NOT STAGED"}</span>
          </div>`)}
        ${card("Deploy pipeline", "layers", `
          <div class="list-row"><span class="list-ico">${ico("check")}</span><span class="list-body"><strong>1 · Stage pack</strong><span>${esc(sk.name)}</span></span>${stepBadge(sk.staged, true)}</div>
          <div class="list-row"><span class="list-ico">${ico("eye")}</span><span class="list-body"><strong>2 · Verify dry run</strong><span>coverage ${sk.coverage}/8 SVG mappings</span></span>
            <button class="btn ghost sm" data-action="skin-dryrun" ${sk.staged ? "" : "disabled"}>Run</button></div>
          <div class="list-row"><span class="list-ico">${ico("zap")}</span><span class="list-body"><strong>3 · Review & apply</strong><span>strict coverage ${sk.strict ? "on" : "off"}</span></span>
            <button class="btn primary sm" data-action="skin-deploy" ${sk.verified ? "" : "disabled"}>Deploy</button></div>
          <div class="row" style="margin-top:8px"><div class="row-label"><strong>Strict coverage</strong><span>Refuse partial GUI deployment</span></div>${switchHtml(sk.strict, "strict")}</div>
          <div class="notice info" id="skinInfo" style="margin-top:10px" ${sk.staged ? "hidden" : ""}>${ico("info")}<span>Pick a pack above (or edit the drawer) and press Stage to begin.</span></div>
          <div class="notice warn" id="skinWarn" style="margin-top:10px" ${sk.staged && !sk.verified ? "" : "hidden"}>${ico("alert")}<span>Edits invalidate verification — run the dry run again before deploying.</span></div>`)}
      </div>
      <div style="margin-top:14px">
        ${card("Design drawer", "settings", `
          <div class="grid grid-2">
            <div>
              <div class="row"><div class="row-label"><strong>Pack name</strong></div><input class="field" id="skinName" style="width:170px" value="${esc(sk.name)}"></div>
              <div class="row"><div class="row-label"><strong>Accent</strong></div>${colorField("skinaccent", sk.accent)}</div>
              <div class="row"><div class="row-label"><strong>Surface</strong></div>${colorField("skinsurface", sk.surface)}</div>
              <div class="row"><div class="row-label"><strong>Icon family</strong></div>
                <div class="chip-row" data-chipgroup="iconfam">${["line", "rounded", "bold"].map((f) => `<button class="chip ${sk.family === f ? "active" : ""}" data-family="${f}">${f[0].toUpperCase() + f.slice(1)}</button>`).join("")}</div></div>
            </div>
            <div>
              <div class="row"><div class="row-label"><strong>Button corners</strong><span>0–24 px</span></div>${stepper("corners", sk.corners, " px")}</div>
              <div class="row"><div class="row-label"><strong>Button height</strong><span>28–48 px</span></div>${stepper("skinh", sk.height, " px")}</div>
              <div class="row"><div class="row-label"><strong>Padding</strong><span>4–20 px</span></div>${stepper("skinp", sk.padding, " px")}</div>
              <div class="row"><div class="row-label"><strong>Preview motion</strong></div>
                <select class="field" id="skinMotion" style="width:130px">${["fade", "rise", "slide", "scale", "none"].map((m) => `<option ${sk.motion === m ? "selected" : ""}>${m}</option>`).join("")}</select></div>
            </div>
          </div>
          <div class="notice info" style="margin-top:10px">${ico("info")}<span>Every drawer edit updates the live preview instantly and re-locks verification until the next dry run. Advanced palette overrides, numeric tokens and per-resource SVG mappings live in the full studio.</span></div>`)}
      </div>
    </div>`;
  },

  /* 13 — DLL patcher */
  13() {
    const inst = INSTALLS[state.install];
    return `<div class="stage-inner page-in">
      ${pageHead("DLL patcher", "Add a real PE startup import — the player loads your DLL on boot. No proxy tricks.",
        `<button class="btn ghost" data-action="work" data-label="Restore EXE" data-msg="Original EXE restored">${ico("undo")}Restore original EXE</button>`)}
      <div class="grid grid-2">
        ${card("Import definition", "chip", `
          <div class="row"><div class="row-label"><strong>DLL filename</strong><span>placed next to HD-Player.exe</span></div><input class="field mono" id="dllName" style="width:170px" value="zlag.dll"></div>
          <div class="row"><div class="row-label"><strong>Exact export</strong><span>resolved, never called by the patcher</span></div><input class="field mono" style="width:170px" value="zlag_init"></div>
          <div class="chip-row" style="margin:10px 0"><button class="btn ghost sm" data-action="choose-dll">${ico("folder")}Choose DLL file</button></div>
          ${pathRow("Target EXE", inst.root + "\\HD-Player.exe")}`)}
        ${card("Pipeline", "layers", `
          <div class="list-row"><span class="list-ico">${ico("scan")}</span><span class="list-body"><strong>1 · Inspect EXE + DLL</strong><span>SHA-256 + direct-imports report</span></span>
          <button class="btn ghost sm" data-action="work" data-label="Inspect" data-msg="Inspection OK — import slot available">Inspect</button></div>
          <div class="list-row"><span class="list-ico">${ico("alert")}</span><span class="list-body"><strong>2 · Review & add import</strong><span>risk acknowledgement required</span></span>
          <button class="btn primary sm" data-action="work" data-label="Add import" data-msg="Startup import added — zlag.dll!zlag_init">Add import</button></div>
          <div class="notice warn" style="margin-top:12px">${ico("alert")}<span>A bad DLL can stop the player from starting. Keep the restore button handy and test with a known-good DLL first.</span></div>`)}
      </div>
    </div>`;
  },
};

/* ---------------- shell rendering ---------------- */
function renderSections() {
  const cur = sectionOf(state.page).id;
  $("#sections").innerHTML = SECTIONS.map((s) => `
    <button class="section-tab ${s.id === cur ? "active" : ""}" data-section="${s.id}" title="Ctrl+${SECTIONS.indexOf(s) + 1}">
      ${ico(s.icon)}${s.label}</button>`).join("");
}
function renderTabs() {
  const sec = sectionOf(state.page);
  $("#pageTabs").innerHTML = sec.pages.map((p) => {
    const pg = PAGES[p];
    return `<button class="page-tab ${p === state.page ? "active" : ""}" role="tab" data-nav="${p}">${ico(pg.icon)}${pg.label}</button>`;
  }).join("");
}
function renderPage() {
  $("#main").innerHTML = renderers[state.page]();
  $("#main").scrollTop = 0;
  renderSections();
  renderTabs();
  countUp();
  syncFpsSlider();
  updatePreview();
}
function navigate(p) {
  if (state.busy) { toast("Engine busy — wait for the current operation", "alert"); return; }
  state.page = p;
  renderPage();
}
function countUp() {
  $$("[data-count]").forEach((el) => {
    const target = +el.dataset.count;
    if (state.reduceMotion || target === 0) { el.textContent = target; return; }
    const t0 = performance.now();
    const tick = (t) => {
      const k = Math.min(1, (t - t0) / 700);
      el.textContent = Math.round(target * (1 - Math.pow(1 - k, 3)));
      if (k < 1) requestAnimationFrame(tick);
    };
    requestAnimationFrame(tick);
  });
}
function syncFpsSlider() {
  const r = $("#fpsRange");
  if (r) r.style.setProperty("--fill", ((state.fps - 60) / (1440 - 60) * 100) + "%");
}
function syncTarget() {
  const inst = INSTALLS[state.install];
  $("#targetName").textContent = inst.name;
  $("#inspTargetName").textContent = inst.name;
  $("#inspTargetPath").textContent = inst.root;
  $("#inspTargetVer").textContent = inst.ver;
  $("#sbPath").textContent = inst.root + "\\HD-Player.exe";
}

/* ---------------- skin pipeline ---------------- */
function skinEdited() {
  const sk = state.skin;
  const invalidated = sk.verified || sk.deployed;
  if (invalidated) { sk.verified = false; sk.deployed = false; }
  updatePreview();
  if (invalidated) syncSkinPipeline();
}
function syncSkinPipeline() {
  const sk = state.skin;
  const dep = document.querySelector('[data-action="skin-deploy"]');
  if (dep) dep.disabled = !sk.verified;
  const dry = document.querySelector('[data-action="skin-dryrun"]');
  if (dry) dry.disabled = !sk.staged;
  const badge = document.querySelector('[data-action="replay-skin"]')?.parentElement.querySelector(".badge");
  if (badge) {
    badge.className = `badge ${sk.deployed ? "ok" : sk.verified ? "info" : sk.staged ? "warn" : "dim"}`;
    badge.textContent = sk.deployed ? "DEPLOYED" : sk.verified ? "VERIFIED" : sk.staged ? "STAGED" : "NOT STAGED";
  }
  const warn = $("#skinWarn");
  if (warn) warn.hidden = !(sk.staged && !sk.verified);
  const info = $("#skinInfo");
  if (info) info.hidden = sk.staged;
}
function refreshSkinMock() {
  const sk = state.skin;
  const mock = $("#skinMock");
  if (!mock) return;
  mock.style.setProperty("--sm-accent", sk.accent);
  mock.style.setProperty("--sm-surface", sk.surface);
  mock.style.setProperty("--sm-radius", sk.corners + "px");
  mock.className = `skin-mock motion-${sk.motion} fam-${sk.family}`;
  const name = $("#smName");
  if (name) name.textContent = sk.name;
  const btn = mock.querySelector(".sm-btn");
  if (btn) { btn.style.height = sk.height + "px"; btn.style.padding = `${Math.round(sk.padding * 0.6)}px ${sk.padding + 6}px`; }
}
function replaySkin() {
  const mock = $("#skinMock");
  if (!mock) return;
  const cls = mock.className;
  mock.className = "skin-mock";
  void mock.offsetWidth;
  mock.className = cls;
}
function stagePack(i) {
  const p = PACKS[i];
  Object.assign(state.skin, { pack: i, name: p.name, accent: p.accent, surface: p.surface, staged: true, verified: false, deployed: false });
  log(`Skin staged: ${p.name}`, "info");
  toast(`${p.name} staged — run the dry run`, "layers");
  renderPage();
}
function skinDryRun() {
  const sk = state.skin;
  if (!sk.staged) return;
  simulateWork("Skin dry run", 900, `Dry run passed — coverage ${sk.coverage}/8 mappings`, "ok", () => {
    sk.verified = true;
    renderPage();
  });
}
function skinDeploy() {
  const sk = state.skin;
  if (!sk.verified) { toast("Run the dry run first", "alert"); return; }
  if (sk.strict && sk.coverage < 8) { toast("Strict coverage refused: partial mapping", "alert"); log("Deploy refused — strict coverage", "danger"); return; }
  simulateWork("Deploy skin", 1200, `${sk.name} deployed — GUI components verified`, "ok", () => {
    sk.deployed = true;
    updatePreview();
    renderPage();
  });
}

/* ---------------- settings modal ---------------- */
function openSettings(tab) {
  state.settingsTab = tab || state.settingsTab;
  $("#settingsVeil").hidden = false;
  $$("#settingsTabs .mtab").forEach((b) => b.classList.toggle("active", b.dataset.stab === state.settingsTab));
  renderSettingsBody();
}
function renderSettingsBody() {
  const b = $("#settingsBody");
  if (state.settingsTab === "appearance") {
    b.innerHTML = `
      <span class="micro">COLOR MODE</span>
      <div class="seg" style="margin-top:8px" id="modeSeg">
        ${["dark", "light", "system"].map((m) => `<button data-mode-set="${m}" class="${state.mode === m ? "active" : ""}">${ico(m === "dark" ? "moon" : m === "light" ? "sun" : "monitor")}${m[0].toUpperCase() + m.slice(1)}</button>`).join("")}
      </div>
      <span class="micro" style="display:block;margin-top:16px">THEME</span>
      <div class="theme-grid">${THEMES.map((t) => `
        <button class="theme-swatch ${state.theme === t.id ? "active" : ""}" data-theme-pick="${t.id}">
        <span class="ts-colors">${t.colors.map((c) => `<i style="background:${c}"></i>`).join("")}</span>
        <span class="ts-name">${t.name}</span></button>`).join("")}</div>
      <div class="row" style="margin-top:16px"><div class="row-label"><strong>Custom accent</strong><span>Overrides the theme accent everywhere</span></div>
        <div class="row-ctl">${colorField("customaccent", state.customAccent || themeAccent())}
        ${state.customAccent ? `<button class="btn ghost sm" data-action="reset-accent">Reset</button>` : ""}</div></div>
      <div class="row"><div class="row-label"><strong>Reduce motion</strong><span>Disable all animations</span></div>${switchHtml(state.reduceMotion, "rm")}</div>
      <div class="row"><div class="row-label"><strong>Animated background</strong><span>Drifting ambient orbs</span></div>${switchHtml(state.bgMotion, "bg")}</div>
      <p style="font-size:11px;color:var(--text-faint);margin-top:12px">Appearance saves instantly. In the real app these bind to the themes manager (theme, accentColor, reduceMotion, backgroundMotion).</p>`;
  } else if (state.settingsTab === "updates") {
    b.innerHTML = `
      <div class="list-row"><span class="list-ico">${ico("download")}</span>
      <span class="list-body"><strong>BSI Customizer 4.0.1</strong><span>Installed · latest 4.0.2 available</span></span>
      <span class="badge warn">UPDATE</span></div>
      <div class="chip-row" style="margin-top:12px">
        <button class="btn ghost sm" data-action="work" data-label="Check updates" data-msg="4.0.2 available — signed release">${ico("refresh")}Check now</button>
        <button class="btn primary sm" data-action="work" data-label="Download update" data-msg="Update downloaded — verified signature">${ico("download")}Download</button>
        <button class="btn ghost sm" data-action="toast" data-msg="Install & restart (native helper)">Install & restart</button>
      </div>
      <div class="row" style="margin-top:12px"><div class="row-label"><strong>Automatic checks</strong></div>${switchHtml(true, "autocheck")}</div>
      <div class="notice ok" style="margin-top:12px">${ico("shield")}<span>Releases are signature-verified. Trust: pinned publisher key.</span></div>`;
  } else {
    b.innerHTML = `
      <div style="text-align:center;padding:10px 0 16px">
        <span class="brand-mark" style="width:46px;height:46px;margin:0 auto 10px;display:grid">${ico("logo", "ic-lg")}</span>
        <h3 style="font-family:var(--font-head);font-size:18px;font-weight:800">BSI Customizer</h3>
        <p style="color:var(--text-dim);font-size:12px;margin-top:4px">Your player, thoughtfully customized.</p>
        <p class="mono" style="font-size:10px;color:var(--text-faint);margin-top:6px">4.0.1 · FORGE workbench preview</p>
      </div>
      <div class="chip-row" style="justify-content:center">
        <button class="btn ghost sm" data-action="toast" data-msg="GitHub opens in browser">${ico("link")}GitHub</button>
        <button class="btn ghost sm" data-action="toast" data-msg="Discord invite opens in browser">${ico("discord")}Discord</button>
        <button class="btn ghost sm" data-action="toast" data-msg="YouTube opens in browser">${ico("play")}YouTube</button>
      </div>
      <div class="notice info" style="margin-top:14px">${ico("info")}<span>Shortcuts: Ctrl+K palette · Ctrl+1…6 sections · Esc close · double-click a hex field to copy.</span></div>`;
  }
}
function setTheme(id) {
  state.theme = id;
  document.documentElement.dataset.theme = id;
  localStorage.setItem("bsi-theme", id);
  applyAccent();
  log(`Theme switched to ${id}`, "info");
}
function setMode(m) {
  state.mode = m;
  localStorage.setItem("bsi-mode", m);
  applyMode();
  log(`Color mode: ${m}`, "info");
}

/* ---------------- command palette ---------------- */
function cmdkSource() {
  const items = PAGES.map((p) => ({ label: p.label, hint: sectionOf(p.id).label, icon: p.icon, run: () => navigate(p.id) }));
  items.push(
    { label: "Detect installations", hint: "ACTION", icon: "scan", run: () => simulateWork("Detect installations", 900, "2 installations detected") },
    { label: "Scan resources", hint: "ACTION", icon: "images", run: () => { navigate(2); doScan(); } },
    { label: "Dry run batch", hint: "ACTION", icon: "eye", run: () => simulateWork("Dry run", 900, "Dry run passed") },
    { label: "Export diagnostics", hint: "ACTION", icon: "download", run: exportDiag },
    { label: "Save skin profile", hint: "ACTION", icon: "save", run: saveSkin },
    { label: "Toggle light / dark", hint: "VIEW", icon: "moon", run: () => setMode(resolvedMode() === "light" ? "dark" : "light") },
    { label: "Toggle inspector", hint: "VIEW", icon: "panel", run: toggleInspector },
    { label: "Toggle activity log", hint: "VIEW", icon: "terminal", run: toggleLog },
    { label: "Compare original / staged", hint: "VIEW", icon: "eye", run: () => setCompare(state.compare === "staged" ? "original" : "staged") },
    ...THEMES.map((t) => ({ label: `Theme: ${t.name}`, hint: "THEME", icon: "drop", run: () => setTheme(t.id) })),
  );
  return items;
}
function openCmdk() {
  $("#cmdkVeil").hidden = false;
  $("#cmdkInput").value = "";
  state.cmdkSel = 0;
  renderCmdk("");
  setTimeout(() => $("#cmdkInput").focus(), 30);
}
function closeCmdk() { $("#cmdkVeil").hidden = true; }
function renderCmdk(q) {
  const all = cmdkSource();
  state.cmdkItems = all.filter((i) => i.label.toLowerCase().includes(q.toLowerCase()));
  state.cmdkSel = Math.min(state.cmdkSel, Math.max(0, state.cmdkItems.length - 1));
  $("#cmdkList").innerHTML = state.cmdkItems.length ? state.cmdkItems.map((i, k) => `
    <button class="cmdk-item ${k === state.cmdkSel ? "sel" : ""}" data-cmdk="${k}">${ico(i.icon)}<span>${esc(i.label)}</span><small>${i.hint}</small></button>`).join("")
    : `<div class="empty" style="padding:20px"><strong>No matches</strong></div>`;
}

/* ---------------- actions ---------------- */
function doScan() {
  if (state.scanned || state.scanning || state.busy) return;
  state.scanning = true;
  setBusy(true, "Scan resources");
  log("Scanning embedded resource pools…", "info");
  renderPage();
  setTimeout(() => {
    state.scanning = false; state.scanned = true;
    setBusy(false);
    log("Scan complete — 148 resources indexed", "ok");
    toast("148 resources indexed", "check");
    renderPage();
  }, 1400);
}
function toggleInspector() {
  state.inspector = !state.inspector;
  $("#bench").classList.toggle("no-inspector", !state.inspector);
  document.body.classList.toggle("no-inspector", !state.inspector);
  $("#inspectorToggle").classList.toggle("on", state.inspector);
}
function toggleLog() {
  state.logOpen = !state.logOpen;
  $("#logDrawer").classList.toggle("open", state.logOpen);
  $("#logToggle").classList.toggle("open", state.logOpen);
}
function setCompare(c) {
  state.compare = c;
  $$("#compareSeg button").forEach((b) => b.classList.toggle("active", b.dataset.compare === c));
  updatePreview();
  toast(c === "original" ? "Preview: stock player palette" : "Preview: your staged palette", "eye");
}
function exportDiag() {
  download("bsi-diagnostics.json", JSON.stringify({
    app: "BSI Customizer 4.0.1", generated: new Date().toISOString(),
    target: INSTALLS[state.install], theme: state.theme, mode: state.mode,
    scanned: state.scanned, resources: state.scanned ? 148 : 0,
    fps: state.fps, boot: { style: state.bootStyle, hold: state.bootHold },
    skin: state.skin, operations: state.patches,
  }, null, 2));
  log("Diagnostics exported", "info");
  toast("Diagnostics downloaded", "download");
}
function saveSkin() {
  download(`${state.skin.name.replace(/[^\w-]+/g, "-").toLowerCase()}.bsi.skin.json`, JSON.stringify({ format: "bsi.skin", version: 1, ...state.skin }, null, 2));
  log("Skin profile saved", "info");
  toast("Skin JSON downloaded", "save");
}
function exportProfile() {
  const name = ($("#profileName") && $("#profileName").value) || "bsi-profile";
  download(`${name}.json`, JSON.stringify({
    format: "bsi.profile", version: 1, theme: state.theme, mode: state.mode,
    accent: state.customAccent, fps: state.fps, boot: { style: state.bootStyle, hold: state.bootHold, message: state.bootMsg },
    skin: state.skin, removals: [...state.removals], order: state.order,
  }, null, 2));
  toast("Profile exported", "download");
}
function exportImage() {
  const w = 512, h = 512;
  const c = document.createElement("canvas");
  c.width = w; c.height = h;
  const g = c.getContext("2d");
  const grad = g.createLinearGradient(0, 0, w, h);
  grad.addColorStop(0, state.skin.surface); grad.addColorStop(1, state.skin.accent);
  g.fillStyle = grad; g.fillRect(0, 0, w, h);
  g.fillStyle = "rgba(255,255,255,0.85)"; g.font = "bold 42px sans-serif"; g.textAlign = "center";
  g.fillText("BSI", w / 2, h / 2);
  c.toBlob((b) => { download("bsi-prepared.png", b, "image/png"); toast("Prepared image exported (512×512)", "images"); });
}

/* ---------------- global events ---------------- */
document.addEventListener("click", (e) => {
  const t = e.target.closest("[data-nav],[data-section],[data-install],[data-action],[data-switch],[data-method],[data-fps],[data-boot],[data-uitab],[data-dtab],[data-preset],[data-theme-pick],[data-stab],[data-cmdk],[data-step],[data-res],[data-pack],[data-family],[data-move],[data-compare],[data-mode-set],.chip,#logToggle,#cmdkOpen,#settingsBtn,#themeBtn,#modeBtn,#inspectorToggle,#targetPill,#settingsClose,#logClear");
  if (!t) {
    if (e.target.id === "settingsVeil") $("#settingsVeil").hidden = true;
    if (e.target.id === "cmdkVeil") closeCmdk();
    return;
  }
  if (t.dataset.nav !== undefined) { navigate(+t.dataset.nav); return; }
  if (t.dataset.section) { navigate(SECTIONS.find((s) => s.id === t.dataset.section).pages[0]); return; }
  if (t.dataset.install !== undefined) {
    state.install = +t.dataset.install; syncTarget(); renderPage();
    toast(`Active target: ${INSTALLS[state.install].name}`, "target");
    log(`Target switched to ${INSTALLS[state.install].name}`, "info");
    return;
  }
  if (t.dataset.compare) { setCompare(t.dataset.compare); return; }
  if (t.dataset.modeSet) { setMode(t.dataset.modeSet); renderSettingsBody(); return; }
  if (t.dataset.switch) {
    const on = t.getAttribute("aria-checked") !== "true";
    t.setAttribute("aria-checked", on);
    const k = t.dataset.switch;
    if (k === "rm") { state.reduceMotion = on; document.body.classList.toggle("reduce-motion", on); localStorage.setItem("bsi-rm", on ? "1" : "0"); }
    else if (k === "bg") { state.bgMotion = on; document.body.classList.toggle("no-bg-motion", !on); localStorage.setItem("bsi-bg", on ? "1" : "0"); }
    else if (k === "aboutlinks") { state.aboutLinks = on; const el = $("#aboutMockLinks"); if (el) el.hidden = !on; }
    else if (k === "strict") { state.skin.strict = on; }
    else if (k.startsWith("rmv")) { const i = +k.slice(3); on ? state.removals.add(i) : state.removals.delete(i); }
    else if (k.startsWith("ord")) { const i = +k.slice(3); on ? state.orderHidden.delete(i) : state.orderHidden.add(i); renderPage(); }
    return;
  }
  if (t.dataset.method) { state.method = t.dataset.method; renderPage(); return; }
  if (t.dataset.fps) { state.fps = +t.dataset.fps; renderPage(); return; }
  if (t.dataset.boot) { state.bootStyle = t.dataset.boot; renderPage(); return; }
  if (t.dataset.uitab !== undefined) { state.uiTab = +t.dataset.uitab; renderPage(); return; }
  if (t.dataset.dtab !== undefined) { state.debloatTab = +t.dataset.dtab; renderPage(); return; }
  if (t.dataset.family) { state.skin.family = t.dataset.family; skinEdited(); refreshSkinMock(); renderPage(); return; }
  if (t.dataset.move) {
    const i = +t.dataset.idx;
    const j = t.dataset.move === "up" ? i - 1 : i + 1;
    if (j < 0 || j >= state.order.length) return;
    [state.order[i], state.order[j]] = [state.order[j], state.order[i]];
    log(`Top-bar order: ${state.order.join(" → ")}`, "info");
    renderPage();
    return;
  }
  if (t.dataset.pack !== undefined && t.dataset.action === undefined) { stagePack(+t.dataset.pack); return; }
  if (t.dataset.preset) {
    state.customAccent = t.dataset.preset;
    localStorage.setItem("bsi-accent", state.customAccent);
    applyAccent();
    toast(`Preset applied — ${PRESETS.find(p => p.c === t.dataset.preset).name}`, "palette");
    log(`Preset staged: ${t.dataset.preset}`, "info");
    renderPage();
    return;
  }
  if (t.dataset.themePick) { setTheme(t.dataset.themePick); renderSettingsBody(); return; }
  if (t.dataset.stab) { state.settingsTab = t.dataset.stab; openSettings(); return; }
  if (t.dataset.cmdk !== undefined) { const i = state.cmdkItems[+t.dataset.cmdk]; closeCmdk(); if (i) i.run(); return; }
  if (t.dataset.step) {
    const wrap = t.closest("[data-stepper]");
    const key = wrap.dataset.stepper;
    const b = wrap.querySelector("b");
    const unit = b.textContent.replace(/[\d.-]/g, "");
    let v = parseFloat(b.textContent);
    const steps = { hold: 250, rot: 1, tok0: 1, tok1: 1, tok2: 1, tok3: 1, tok4: 2, imgw: 32, imgh: 32, corners: 1, skinh: 2, skinp: 1 };
    v += (+t.dataset.step) * (steps[key] || 1);
    if (key === "hold") { v = Math.max(0, Math.min(15000, v)); state.bootHold = v; }
    if (key === "rot") v = Math.max(5, Math.min(60, v));
    if (key === "corners") { v = Math.max(0, Math.min(24, v)); state.skin.corners = v; skinEdited(); refreshSkinMock(); }
    if (key === "skinh") { v = Math.max(28, Math.min(48, v)); state.skin.height = v; skinEdited(); refreshSkinMock(); }
    if (key === "skinp") { v = Math.max(4, Math.min(20, v)); state.skin.padding = v; skinEdited(); refreshSkinMock(); }
    b.textContent = v + unit;
    return;
  }
  if (t.dataset.res !== undefined) { state.resSel = +t.dataset.res; renderPage(); return; }
  if (t.classList.contains("chip") && t.parentElement.dataset.chipgroup) {
    [...t.parentElement.children].forEach((c) => c.classList && c.classList.contains("chip") && c.classList.remove("active"));
    t.classList.add("active");
    return;
  }
  if (t.id === "logToggle") { toggleLog(); return; }
  if (t.id === "logClear") { state.logs = []; $("#logLines").innerHTML = ""; $("#logCount").textContent = 0; $("#logBadge").textContent = 0; return; }
  if (t.id === "cmdkOpen") { openCmdk(); return; }
  if (t.id === "settingsBtn" || t.id === "themeBtn") { openSettings("appearance"); return; }
  if (t.id === "modeBtn") { setMode(resolvedMode() === "light" ? "dark" : "light"); return; }
  if (t.id === "settingsClose") { $("#settingsVeil").hidden = true; return; }
  if (t.id === "inspectorToggle") { toggleInspector(); return; }
  if (t.id === "targetPill") {
    state.install = (state.install + 1) % INSTALLS.length;
    syncTarget(); renderPage();
    toast(`Active target: ${INSTALLS[state.install].name}`, "target");
    return;
  }
  if (t.dataset.action) {
    const a = t.dataset.action;
    if (a === "toast") toast(t.dataset.msg || "Done");
    else if (a === "work") simulateWork(t.dataset.label || "Working", 1000, t.dataset.msg || "Operation complete", "ok", () => {
      if (t.dataset.after === "fps-patch") { state.fpsPatched = true; renderPage(); }
      if (t.dataset.after === "fps-unpatch") { state.fpsPatched = false; renderPage(); }
    });
    else if (a === "detect") simulateWork("Detect installations", 1100, "2 installations detected");
    else if (a === "backup") simulateWork("Quick backup", 1200, "Snapshot created — hash recorded");
    else if (a === "scan") doScan();
    else if (a === "reset-colors") { state.customAccent = null; localStorage.removeItem("bsi-accent"); applyAccent(); toast("All hex edits reset", "undo"); log("Hex colors reset to stock", "warn"); renderPage(); }
    else if (a === "reset-accent") { state.customAccent = null; localStorage.removeItem("bsi-accent"); applyAccent(); renderSettingsBody(); toast("Accent reset to theme", "undo"); }
    else if (a === "removal-all") { REMOVALS.forEach((_, i) => state.removals.add(i)); renderPage(); }
    else if (a === "removal-none") { state.removals.clear(); renderPage(); }
    else if (a === "apply-order") { log(`Top-bar order applied: ${state.order.filter((_, i) => !state.orderHidden.has(i)).join(" → ")}`, "ok"); toast("Button order applied", "check"); }
    else if (a === "reset-order") { state.order = ["Home", "Play", "Settings", "Volume", "Capture"]; state.orderHidden.clear(); renderPage(); toast("Order reset to default", "undo"); }
    else if (a === "restore-about") { state.aboutText = "BlueStacks is the fastest Android player for PC.\nVersion 5.22 · Engine Nougat 64-bit"; renderPage(); toast("Stock About restored", "undo"); }
    else if (a === "rpc-replace") {
      const v = ($("#rpcNewId") || {}).value || "";
      if (!/^\d{17,20}$/.test(v)) { toast("ID must be 17–20 digits", "alert"); return; }
      simulateWork("Replace ID", 900, `Application ID replaced with ${v}`);
    }
    else if (a === "export-diag") exportDiag();
    else if (a === "export-profile") exportProfile();
    else if (a === "import-profile") $("#fileProfile").click();
    else if (a === "export-image") exportImage();
    else if (a === "save-skin") saveSkin();
    else if (a === "import-skin") $("#fileSkin").click();
    else if (a === "stage-pack") stagePack(+t.dataset.pack);
    else if (a === "preview-pack") { stagePack(+t.dataset.pack); replaySkin(); }
    else if (a === "skin-dryrun") skinDryRun();
    else if (a === "skin-deploy") skinDeploy();
    else if (a === "replay-skin") replaySkin();
    else if (a === "replay-boot") { renderPage(); toast("Boot preview replayed", "refresh"); }
    else if (a === "choose-logo") $("#fileLogo").click();
    else if (a === "clear-logo") { state.bootLogo = null; renderPage(); toast("Logo removed", "trash"); }
    else if (a === "choose-mp4") $("#fileMp4").click();
    else if (a === "choose-dll") $("#fileDll").click();
    else if (a === "extract-res") {
      const r = resView(state.resSel);
      const content = r.kind === "Text-code" ? `// ${r.name} — extracted preview copy\n// ${r.size} · slot budget ${r.budget}%\nimport QtQuick\nItem { }\n` : `BSI preview extract placeholder for ${r.name} (${r.size}). The real engine writes the exact resource bytes.`;
      download(r.name, content, "text/plain");
      log(`Extracted ${r.name}`, "info");
      toast(`${r.name} extracted`, "download");
    }
    else if (a === "replace-res") $("#fileReplace").click();
    return;
  }
});

document.addEventListener("input", (e) => {
  const t = e.target;
  if (t.id === "fpsRange") {
    state.fps = +t.value;
    $("#fpsVal").textContent = state.fps;
    syncFpsSlider();
  } else if (t.id === "cmdkInput") {
    state.cmdkSel = 0; renderCmdk(t.value);
  } else if (t.id === "resSearch") {
    const q = t.value.toLowerCase();
    $$("#resTable tbody tr[data-res]").forEach((tr) => {
      const r = resView(+tr.dataset.res);
      tr.style.display = (r.name + r.kind + r.folder).toLowerCase().includes(q) ? "" : "none";
    });
  } else if (t.id === "adbSearch") {
    const q = t.value.toLowerCase();
    $$(".adb-row").forEach((row) => { row.style.display = row.dataset.pkg.includes(q) ? "" : "none"; });
  } else if (t.id === "aboutText") {
    state.aboutText = t.value;
    const el = $("#aboutMockText");
    if (el) el.innerHTML = esc(t.value).replace(/\n/g, "<br>");
  } else if (t.id === "bootMsgInput") {
    state.bootMsg = t.value;
    const el = $("#bootMsgView");
    if (el) el.textContent = t.value;
  } else if (t.id === "skinName") {
    state.skin.name = t.value;
    skinEdited(); refreshSkinMock();
  } else if (t.dataset.color) {
    const hex = t.closest(".color-field").querySelector("[data-hex]");
    hex.value = t.value.toUpperCase();
    t.parentElement.style.background = t.value;
    const k = t.dataset.color;
    if (k === "g0" || k === "g1") {
      const g0 = document.querySelector('[data-color="g0"]').value;
      const g1 = document.querySelector('[data-color="g1"]').value;
      const bar = $("#gradBar");
      if (bar) bar.style.background = `linear-gradient(${state.gradDir}, ${g0}, ${g1})`;
    } else if (k === "skinaccent") { state.skin.accent = t.value; skinEdited(); refreshSkinMock(); }
    else if (k === "skinsurface") { state.skin.surface = t.value; skinEdited(); refreshSkinMock(); }
    else if (k === "customaccent") { state.customAccent = t.value; localStorage.setItem("bsi-accent", t.value); applyAccent(); }
    else if (k === "qml2" || k === "tgt2") { state.customAccent = t.value; localStorage.setItem("bsi-accent", t.value); applyAccent(); }
  } else if (t.dataset.hex && /^#[0-9a-fA-F]{6}$/.test(t.value)) {
    const sw = t.closest(".color-field").querySelector("[data-color]");
    sw.value = t.value;
    sw.parentElement.style.background = t.value;
    sw.dispatchEvent(new Event("input", { bubbles: true }));
  }
});

document.addEventListener("change", (e) => {
  const t = e.target;
  if (t.id === "resKind") { state.resKind = t.value; renderPage(); }
  else if (t.id === "gradDir") {
    state.gradDir = t.value;
    const bar = $("#gradBar");
    const g0 = document.querySelector('[data-color="g0"]');
    const g1 = document.querySelector('[data-color="g1"]');
    if (bar && g0 && g1) bar.style.background = `linear-gradient(${t.value}, ${g0.value}, ${g1.value})`;
  }
  else if (t.id === "skinMotion") { state.skin.motion = t.value; skinEdited(); refreshSkinMock(); replaySkin(); }
});

document.addEventListener("dblclick", (e) => {
  const t = e.target.closest("[data-hex]");
  if (t && navigator.clipboard) {
    navigator.clipboard.writeText(t.value).then(() => toast(`${t.value} copied`, "copy"));
  }
});

document.addEventListener("keydown", (e) => {
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") { e.preventDefault(); $("#cmdkVeil").hidden ? openCmdk() : closeCmdk(); return; }
  if ((e.ctrlKey || e.metaKey) && /^[1-6]$/.test(e.key)) { e.preventDefault(); navigate(SECTIONS[+e.key - 1].pages[0]); return; }
  if (e.key === "Escape") { closeCmdk(); $("#settingsVeil").hidden = true; return; }
  if (!$("#cmdkVeil").hidden) {
    if (e.key === "ArrowDown") { e.preventDefault(); state.cmdkSel = Math.min(state.cmdkSel + 1, state.cmdkItems.length - 1); renderCmdk($("#cmdkInput").value); }
    else if (e.key === "ArrowUp") { e.preventDefault(); state.cmdkSel = Math.max(state.cmdkSel - 1, 0); renderCmdk($("#cmdkInput").value); }
    else if (e.key === "Enter") { const i = state.cmdkItems[state.cmdkSel]; closeCmdk(); if (i) i.run(); }
  }
});

/* ---------------- file inputs ---------------- */
function wireFiles() {
  $("#fileSkin").addEventListener("change", (e) => {
    const f = e.target.files[0];
    if (!f) return;
    const rd = new FileReader();
    rd.onload = () => {
      try {
        const j = JSON.parse(rd.result);
        if (!j.name || !/^#[0-9a-fA-F]{6}$/.test(j.accent || "")) throw new Error("bad skin");
        Object.assign(state.skin, {
          name: j.name, accent: j.accent, surface: j.surface || state.skin.surface,
          family: j.family || "line", corners: j.corners ?? 8, height: j.height ?? 36,
          padding: j.padding ?? 10, motion: j.motion || "fade",
          staged: true, verified: false, deployed: false,
        });
        log(`Skin imported: ${j.name}`, "info");
        toast(`${j.name} imported and staged`, "upload");
        renderPage();
      } catch { toast("Not a valid bsi.skin JSON", "alert"); }
    };
    rd.readAsText(f);
    e.target.value = "";
  });
  $("#fileProfile").addEventListener("change", (e) => {
    const f = e.target.files[0];
    if (!f) return;
    const rd = new FileReader();
    rd.onload = () => {
      try {
        const j = JSON.parse(rd.result);
        if (j.theme && THEMES.some((t) => t.id === j.theme)) setTheme(j.theme);
        if (j.mode) setMode(j.mode);
        if (j.fps) state.fps = Math.max(60, Math.min(1440, j.fps));
        if (j.boot) { state.bootStyle = j.boot.style || state.bootStyle; state.bootHold = j.boot.hold ?? state.bootHold; state.bootMsg = j.boot.message || state.bootMsg; }
        if (j.skin) Object.assign(state.skin, j.skin, { staged: true, verified: false, deployed: false });
        log("Profile imported (nothing applied to the player)", "info");
        toast("Profile imported — review before applying", "upload");
        renderPage();
      } catch { toast("Not a valid profile JSON", "alert"); }
    };
    rd.readAsText(f);
    e.target.value = "";
  });
  $("#fileLogo").addEventListener("change", (e) => {
    const f = e.target.files[0];
    if (!f) return;
    const rd = new FileReader();
    rd.onload = () => { state.bootLogo = rd.result; log(`Boot logo loaded: ${f.name}`, "info"); toast("Logo loaded into preview", "images"); renderPage(); };
    rd.readAsDataURL(f);
    e.target.value = "";
  });
  $("#fileMp4").addEventListener("change", (e) => {
    const f = e.target.files[0];
    if (!f) return;
    if (state.bootVideo) URL.revokeObjectURL(state.bootVideo);
    state.bootVideo = URL.createObjectURL(f);
    state.bootStyle = "mp4";
    log(`Boot video loaded: ${f.name} (${fmtBytes(f.size)})`, "info");
    toast("MP4 loaded — preview playing", "play");
    renderPage();
    e.target.value = "";
  });
  $("#fileReplace").addEventListener("change", (e) => {
    const f = e.target.files[0];
    if (!f) return;
    const i = state.resSel;
    state.resMods[i] = { bytes: f.size };
    const r = resView(i);
    log(`Replacement staged for ${r.name}: ${fmtBytes(f.size)} (${r.budget}% of slot)`, r.budget > 95 ? "warn" : "info");
    toast(r.budget > 95 ? `${r.name}: payload near slot limit — relocation required` : `${r.name} replacement staged (${r.budget}% of slot)`, r.budget > 95 ? "alert" : "upload");
    renderPage();
    e.target.value = "";
  });
  $("#fileDll").addEventListener("change", (e) => {
    const f = e.target.files[0];
    if (!f) return;
    const el = $("#dllName");
    if (el) el.value = f.name;
    log(`DLL selected: ${f.name} (${fmtBytes(f.size)})`, "info");
    toast(`${f.name} selected — inspect before adding the import`, "chip");
    e.target.value = "";
  });
}

/* ---------------- boot ---------------- */
function init() {
  document.documentElement.dataset.theme = state.theme;
  applyMode();
  applyAccent();
  document.body.classList.toggle("reduce-motion", state.reduceMotion);
  document.body.classList.toggle("no-bg-motion", !state.bgMotion);
  $("#inspectorToggle").classList.add("on");
  syncTarget();
  wireFiles();
  renderPage();
  log("BSI Customizer 4.0.1 — FORGE workbench preview", "info");
  log("Authorization gate skipped in preview (Discord sign-in lives in the real app)", "dim");
  log("Ready. Scans are manual; every write is hash-verified.", "ok");
  const lines = () => (($("#gifLines") || {}).value || "BlueStacks 5 · customized\nVOID theme active\n144 FPS unlocked").split("\n").filter(Boolean);
  let li = 0;
  setInterval(() => {
    const el = $("#gifLine");
    const ls = lines();
    if (el && ls.length) { li = (li + 1) % ls.length; el.textContent = ls[li]; }
  }, 4000);
}
init();