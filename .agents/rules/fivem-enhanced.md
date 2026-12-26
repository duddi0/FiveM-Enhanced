---
trigger: always_on
---

# FiveM Enhanced Project Rules

## Scope and validation
- Start with the request and affected files. Follow dependencies as needed. Skip unrelated scans, environment checks, and log reviews.
- Apply only relevant sections. Load a skill under `.agents/skills/` when its procedure is needed. Use `fivem-csharp-v2-scripting` for C# APIs, `fivem-nui-react` for UI, `fivem-resource-scaffold` for new resources, and `fivem-build-and-secrets` for build or deployment issues.
- Finish all coding, cleanup, review, and other necessary checks for the entire task before building. Never build between files, features, or iterations. Do not start a build watcher.
- Make one build the final step, even if a skill lists multiple builds.
  - Skip builds for questions, reviews, and changes limited to docs, rules, or comments.
  - For UI-only changes, run `npm run build` in `src/nui/`.
  - For C#, resources, server config, mixed UI and C# changes, or requested dev sync, run only `src\build.bat dev` from the repo root. It includes the UI build.
- If the final build fails, fix the cause and finalize the changes before retrying. If blocked, report the failure.
- A successful build covering all final edits completes the task, including when an existing watcher ran it. Report the result and stop. No further edits, checks, server starts, or builds unless explicitly requested.

## Source-Only Structure & Secrets
- Keep game and server source edits under `src/`. Never manually modify generated outputs (`dev/`, `build/`, `src/.obj/`, `src/nui/dist/`) or binaries in `Artifact/`.
- Treat `src/server/server.cfg` as the single server config source of truth; never edit `dev/server.cfg` or `build/server.cfg`.
- **Never read, print, log, or commit secrets:** `.secrets/cfx_license.enc`, `.secrets/cfx_license.txt`, `dev/server.cfg`, and `build/server.cfg` (target `server.cfg` files contain the decrypted `sv_licenseKey`).
- Keep `# ensure chat` disabled in `src/server/server.cfg` while `core` provides custom chat (`Core.Server.Chat`, `Core.Client.Chat`, `src/nui/src/chat/`) to avoid duplicate command collisions (such as `Command say is already registered`).

## FiveM `.NET 10` C# v2 (`CitizenFX.FiveM.*` `0.0.5-alpha`)
- Use C# v2 (`IScript` + `Initialize()`, `[OnEvent]`, `[OnNetEvent]`, `[OnCommand]`, `[OnNuiCallback]`, `API.*`, `CitizenFX.FiveM.Client.Native` / `Server.Native`). Never use legacy v1 `CitizenFX.Core.BaseScript` patterns.
- Always type `[FromSource] Player?` as nullable on server `[OnCommand]` and `[OnNetEvent]` handlers, and guard `if (player is null) return;` on player-only net events (server console commands pass `null`).
- Always invoke `cb(...)` on every `[OnNuiCallback]` code path so CEF `fetch` calls resolve cleanly.
- Keep shared event/channel names in `*.Shared` (e.g., `CoreEvents.cs`, `ChatEvents.cs`) and serialize NUI messages with `JsonNamingPolicy.CamelCase`.
- Guard client initial spawn behind local state bag `core:spawned` for `_dev_reloader` hot-reloads, wait for `Native.NetworkIsSessionStarted()`, validate ped/vehicle models (`IsModelInCdimage && IsModelValid && HasModelLoaded`), and call `ShutdownLoadingScreen()` / `ShutdownLoadingScreenNui()` in a `finally` block.

## MSBuild & Package Conventions
- Project names determine output side (`*.Server.csproj`, `*.Client.csproj`, `*.Shared.csproj` / `src/libs/*`). Do not duplicate `TargetFramework`, `ImplicitUsings`, `Nullable`, `PublishReadyToRun`, or `CopyLocalLockFileAssemblies` in `.csproj` files — `src/Directory.Build.props` sets them globally.
- If invoking `dotnet` directly instead of `src\build.bat` or `src\dev.bat`, pass `--configfile src\nuget.config` (or `--no-restore` when `src/.obj/` is already restored).

## React + Tailwind v4 NUI (`src/nui/`) & CEF Guardrails
- Keep `base: './'` in `src/nui/vite.config.ts` so `nui://core/nui/index.html` resolves assets.
- Preserve CEF transparency and pointer pass-through: keep `html, body, #root` at `background: transparent` and `overflow: hidden` with scrollbars hidden; keep root `<main>` as `pointer-events-none` and apply `pointer-events-auto` only to interactive surfaces.
- Keep hex color tokens in `@theme` inside `src/nui/src/index.css` (avoid `oklch()`) and avoid `backdrop-blur-*` / heavy `shadow-*` utilities for FiveM CEF compatibility.
- Gate browser-only preview UI (`DebugToolbar`, `body[data-env="browser"]`) behind `isEnvBrowser()`.
- Guard NUI focus activation against `!Native.IsNuiFocused()`, `!Native.IsScreenFadedOut()`, and `!Native.IsPauseMenuActive()`. Use `Native.SetNuiFocus(true, false)` for keyboard-only overlays (chat) and `Native.SetNuiFocus(open, open)` for cursor modals, restoring `Native.SetNuiFocus(false, false)` on submit and `Escape`.
