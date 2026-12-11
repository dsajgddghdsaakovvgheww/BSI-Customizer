# FORGE X — migration & rollback notes

## What changed

- New frontend: `frontend/ForgeX` (WPF/.NET 10) + `frontend/ForgeX.Tests`.
- Nothing in `forge-shell/` (C++ engine), `src/`, `plugins/`, `cmake/` or
  the packaging pipeline was modified or removed for this frontend.
- The engine protocol (`--engine-file/--out`, command payloads) is
  unchanged, so old and new frontends can coexist during migration.

## What stayed

- `redesign-v2/`, `redesign-v3/`, `prototype/`, `build-gui-export/` and
  other historical frontends remain untouched for rollback.
- Auth session file (`%LOCALAPPDATA%\BSI\Customizer\forge-session.bin`),
  backups (`%LOCALAPPDATA%\BSI\Customizer\backups`) and the Discord PKCE
  loopback redirect are shared with previous builds.
- `auth.example.json` is still the template only; no filled secrets are
  committed and the WPF app does not read a client secret at all.

## Rollout

1. Build the new app: `frontend\ForgeX\build.ps1 -Test` (or `-Publish`).
2. Run `ForgeX.exe` next to the repo (engine auto-located) or set
   `FORGEX_ENGINE` to `forge-shell.exe`.
3. Sign in with Discord (real PKCE). Use `--preview` only for UI work —
   it is visibly marked "Preview".
4. Keep the previous frontend available until the new one is accepted.

## Rollback

- Delete/ignore `frontend/ForgeX` and `frontend/ForgeX.Tests`; nothing
  else references them.
- Relaunch the previous frontend binary from its existing folder. The
  engine, session file, backups and player files are unaffected because
  the new app only ever talks to the engine through the unchanged
  protocol.

## Data safety

- All writes go through the engine: per-operation UAC, timestamped
  backup, then verification by re-reading the resource. No write path in
  the WPF layer touches player files directly.
- Restores are available from the Recovery page; backups are never
  deleted by the frontend.
- Generated test artifacts (`artifacts/req-*.json`, `res-*.json`) are
  throwaway and should not be committed.
