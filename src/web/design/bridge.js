/* Connects the VOID design shell to the native backend (transport contract v1).
   The design's own app.js still drives layout and motion; this file only
   replaces the static target and status text with real native state. */
(() => {
  'use strict';
  const set = (id, text) => { const el = document.getElementById(id); if (el) el.textContent = text; };
  const render = state => {
    const install = (state.installs || []).find(i => i.exe === state.exePath || i.exePath === state.exePath);
    const name = install?.profile || (state.exeFound ? 'BlueStacks Player' : 'No target selected');
    set('targetName', name);
    set('inspTargetName', name);
    set('inspTargetPath', state.exePath || 'No executable selected');
    set('statusText', state.busy ? 'BUSY' : 'READY');
  };
  const start = async () => {
    if (!window.BsiTransport) return;
    try {
      const transport = await BsiTransport.connect();
      render(await transport.snapshot());
      transport.onWindowMode?.(() => {});
      setInterval(async () => { try { render(await transport.snapshot()); } catch (_) {} }, 2000);
    } catch (error) {
      set('statusText', 'OFFLINE');
    }
  };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
  else start();
})();
