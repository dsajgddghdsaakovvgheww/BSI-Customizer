# WPF bridge contract (draft v1)

The WPF GUI talks to the C++ backend through a local named pipe. The backend
side reuses the existing dispatcher in `src/chromium/WebBridge.cpp`
(`WebBridge::invoke(method, args)`), so every command keeps the same behaviour,
guards, and sign-in gate as the current web UI.

## Transport

- Pipe name: `\\.\pipe\bsi-customizer-<USERNAME>` (per-user, local only). The server starts only with `--bridge-pipe`; it is off by default.
- Framing: one UTF-8 JSON object per line.
- Request: `{"id": <int>, "method": "<name>", "args": {...}}`
- Reply:   `{"id": <int>, "ok": true|false, "value": {...}, "error": "..."}`
- Push:    `{"event": "stateChanged", "state": {...}}` (from `snapshot()`)

The server runs only while the GUI is open, accepts one client, and rejects
requests whose `method` is not in the list below.

## Methods (63, taken from WebBridge.cpp)

- `aboutPageReport`
- `applyAboutPage`
- `applyGradient`
- `applyLayoutTweak`
- `applyPreset`
- `applyRemovals`
- `applySettingsPanelRebuild`
- `applyTheme`
- `bootLogoPreview`
- `bootPatch`
- `checkUpdates`
- `clearSettingsPanelAsset`
- `detectInstalls`
- `detectInstances`
- `extractAllResources`
- `extractResource`
- `fpsAnalyze`
- `fpsDetect`
- `fpsPatch`
- `fpsRestore`
- `gifRpcApply`
- `gifRpcInspect`
- `gifRpcRestore`
- `integrityCheck`
- `integrityPatch`
- `integrityRestore`
- `listResources`
- `loadGradients`
- `loadTheme`
- `maintenance`
- `measureResource`
- `openExeFolder`
- `openNativeTool`
- `previewHex`
- `purgePlayerCache`
- `readInterface`
- `readResource`
- `readTheme`
- `readWorkspace`
- `recolorTogglesFromPreset`
- `replaceResource`
- `resetThemeEdits`
- `restoreBackup`
- `rpcidFind`
- `rpcidNames`
- `rpcidReplace`
- `rpcidSetName`
- `rpcidStatus`
- `rpcidUndo`
- `saveResource`
- `saveSettingsPanelProfile`
- `scanResources`
- `setAboutProfile`
- `setAppearance`
- `setFpsAutoDetect`
- `setPaths`
- `setSettingsPanelAsset`
- `setThemeEdit`
- `signOut`
- `updates`
- `useInstall`
- `videoControl`
- `workspace`

## Notes

- Every method is subject to the existing gates (`isAuthorized`, manual test
  mode, and "an operation is already running").
- Sign-in is still enforced here. The standalone no-sign-in build is a separate
  compile flag and does not change this contract.
- Page-to-method mapping will be written per page as each section is fixed.
