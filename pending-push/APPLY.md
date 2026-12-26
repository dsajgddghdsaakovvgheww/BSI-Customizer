# Two commits waiting to reach GitHub

The sandbox cannot reach GitHub right now (`github.com`, `api.github.com`,
`codeload.github.com` all fail the TLS handshake; npm/PyPI are fine), so nothing
could be pushed and the branch build could not be started from here.

The two commits exist locally on `arena/19d193c2-bsi-customizer`:

```
c513369  Build the portable EXE and run CI on arena/19d193c2-bsi-customizer
5eaf0a6  Remove rename helper script from texture-potato-fix
```

They are also exported here as `0001-*.patch` / `0002-*.patch`.

## Option A — apply the patches and push (then Actions builds it)

```bash
cd /path/to/BSI-Customizer
git checkout arena/19d193c2-bsi-customizer
git am /path/to/pending-push/0001-*.patch /path/to/pending-push/0002-*.patch
git push origin arena/19d193c2-bsi-customizer
```

The push itself starts **Single EXE Release** on that branch (it is now in the
`release.yml` push list). Artifacts appear under the run:

- `BSI-Customizer-<version>-win64-<run>-r<n>.zip` — the portable EXE
- `BSI-Customizer-<version>-setup-<run>-r<n>.zip` — the installer

## Option B — start it from the Actions tab, no local git

1. GitHub → **Actions** → **Single EXE Release** → **Run workflow**
2. Branch: `arena/19d193c2-bsi-customizer`
3. `runner`: `windows-2022`, leave `publish_release` unchecked (builds artifacts
   only, never a release)

Note: this needs commit `c513369` on the branch to accept the branch in the push
list — for a manual dispatch the branch just has to exist, so you can also run it
before applying anything if you only want the current branch state built.

## What the build does

`release.yml` on `windows-2022`: installs Qt 6.8.3 + the Qt 5 shader SDK, builds
the public-API shader payload baselines, configures and builds the one-file
portable EXE, runs the full engine self-test, builds the installer, installs /
upgrades / uninstalls it, then uploads both ZIPs as artifacts (~20–40 min).

Publishing is gated to `v*` tags or an explicit `publish_release` dispatch, so a
branch build can never create a release.
