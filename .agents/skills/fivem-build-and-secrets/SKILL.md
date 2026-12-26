---
name: fivem-build-and-secrets
description: >-
  Manages Debug/Release builds (dev/ vs build/), _dev_reloader hot-reloads,
  DPAPI-encrypted CFX license keys, and server log diagnostics. Use when
  building, running, watching, or debugging the FiveM Enhanced server or
  configuring the local CFX license key.
---

# FiveM Build, Hot-Reload, and Secrets

All editable source lives in `src/`. Both `dev/` (Debug) and `build/` (Release) are generated output directories excluded from Git.

## Critical Guardrails

- **Never edit generated directories:** Do not manually modify `dev/`, `build/`, or `src/.obj/` — [build.bat](../../../src/build.bat), [dev.bat](../../../src/dev.bat), and [sync-server.ps1](../../../src/scripts/sync-server.ps1) overwrite them.
- **Never expose secrets:** Do **not** read, print, or commit `.secrets/cfx_license.enc`, `.secrets/cfx_license.txt`, `dev/server.cfg`, or `build/server.cfg`. Target `server.cfg` files contain the decrypted `sv_licenseKey`.
- **NuGet config:** [src/nuget.config](../../../src/nuget.config) clears machine package sources and pins `nuget.org`. When invoking `dotnet` directly instead of the `.bat` scripts, pass `--configfile src\nuget.config` (or `--no-restore` when `src/.obj/` is already restored).

## Standard Commands

| Goal | Command | Behavior |
| :--- | :--- | :--- |
| Debug build only | `src\build.bat dev` | Calls `src\dev.bat --no-run`; builds Debug to `dev/`, builds NUI, syncs `server.cfg`, updates `_dev_reloader` stamp |
| Debug build + run / reload | `src\dev.bat` | Builds Debug to `dev/`; starts `Artifact\cfx-server.exe` if stopped, or triggers `_dev_reloader` hot-reload if already running |
| Auto-rebuild watcher | `src\watch.bat` | Polls `src/resources`, `src/libs`, `src/server`, `src/nui` via [watch-dev.ps1](../../../src/scripts/watch-dev.ps1) and runs `src\build.bat dev` on edits |
| Clean Release build | `src\build.bat` | Cleans `build/resources`, builds Release into `build/` (silences JIT `"not optimized"` warning), builds NUI, syncs `build\server.cfg` + `build\start.bat` |
| Configure CFX license key | `src\set-cfx-key.bat` | Prompts securely and stores DPAPI (`CurrentUser`-scoped) `.secrets\cfx_license.enc` via [set-cfx-key.ps1](../../../src/scripts/set-cfx-key.ps1) |

## How `_dev_reloader` Works

When [sync-server.ps1](../../../src/scripts/sync-server.ps1) runs with `-DevMode`:
1. Injects `sv_devMode true` into `dev/server.cfg`.
2. Grants ACE permissions (`command.refresh`, `command.restart`, `command.ensure`) to `resource._dev_reloader` and ensures `_dev_reloader`.
3. Copies [sv_reloader.lua](../../../src/scripts/dev-reloader/sv_reloader.lua) into `dev/resources/_dev_reloader/` and writes `<unixMs>|<comma-separated-resources>` to `reload.stamp` for every resource with an `fxmanifest.lua` under `src/resources/`.
4. The running Lua resource polls `reload.stamp` every 500 ms and runs `refresh` + `restart <res>` / `ensure <res>`.

## Validation & Troubleshooting

Run the read-only status script (never reads `.secrets/` or `server.cfg` contents):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\.agents\skills\fivem-build-and-secrets\scripts\check-dev-status.ps1
```

### Log Interpretation (`dev\logs\cfx-server-*.log`)
- **Expected in Debug mode:** `Core.Server is not optimized...` and `sv_maxClients was adjusted to 8, because you are using sv_devMode true.` are normal in `dev/`; run `src\build.bat` (Release) to silence the JIT warning.
- **Expected on unforwarded local dev PCs:** `Server list query returned an error: Cfx failed to reach the server at ...:30120` only affects public server-list listing; local connections to `127.0.0.1:30120` still work.
- **Actionable errors to fix:**
  - `Resource _dev_reloader tries to execute command ... but has no permissions` -> re-run `src\build.bat dev` so `sync-server.ps1` regenerates ACE rules in `dev/server.cfg`.
  - `Error invoking command <cmd>: Command not found` in server console -> verify whether the command is registered client-side (`Core.Client`) vs server-side (`Core.Server`).
