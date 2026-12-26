---
name: fivem-nui-react
description: >-
  Builds, styles, debugs, and integrates React 19 + TypeScript + Tailwind v4
  FiveM NUI overlays in src/nui/ with C# client scripts. Use when modifying NUI
  components, adding client-to-UI events or NUI callbacks, previewing UI in the
  browser, or troubleshooting Vite NUI builds.
---

# FiveM NUI React Bridge (`src/nui/`)

The NUI frontend lives in [src/nui/](../../../src/nui/package.json) (`React 19`, `TypeScript 5.7` strict, `Vite 6`, `Tailwind CSS v4`) and compiles into `src/nui/dist/`, which [build.bat](../../../src/build.bat) and [dev.bat](../../../src/dev.bat) mirror into `dev/resources/core/nui/` or `build/resources/core/nui/`.

## Key Files & Build Wiring

- **Vite config ([vite.config.ts](../../../src/nui/vite.config.ts)):** Uses `base: './'` so FiveM's `nui://core/nui/index.html` resolves `./assets/*` reliably. Do **not** change `base` to `/`.
- **Resource manifest ([fxmanifest.lua](../../../src/resources/core/fxmanifest.lua)):** Loads `ui_page 'nui/index.html'` and includes `'nui/**/*'` in `files { ... }`.
- **Build sync scope:** `src/build.bat` and `src/dev.bat` specifically copy `src/nui/dist` into `resources/core/nui`. If you add NUI to a *different* resource, update `build.bat` and `dev.bat` to mirror its `dist` folder too.

## C# <-> React Messaging Contract

### 1. C# Client -> React (`SendNuiMessage` -> `useNuiEvent`)
- In [ClientMain.cs](../../../src/resources/core/Core.Client/ClientMain.cs), send `{ type, payload }` JSON serialized with `JsonNamingPolicy.CamelCase` via `Native.SendNuiMessage(json)`.
- In React ([src/nui/src/lib/nui.ts](../../../src/nui/src/lib/nui.ts)), subscribe with `useNuiEvent<TPayload>('domain:action', handler)`.
- Keep shared payload types in [src/nui/src/types.ts](../../../src/nui/src/types.ts).

### 2. React -> C# Client (`fetchNui` -> `[OnNuiCallback]`)
- Call `fetchNui<TResponse>('eventName', data)` from [nui.ts](../../../src/nui/src/lib/nui.ts).
  - Inside FiveM CEF (`window.GetParentResourceName` defined), it POSTs JSON to `https://${getResourceName()}/${eventName}`.
  - In a normal browser (`isEnvBrowser()`), it logs to the debugger and returns `mockData ?? { ok: true }`.
- Handle the callback in C# with `[OnNuiCallback("eventName")]` and **always** invoke `cb(...)` (e.g. `cb(new { ok = true })`), even on close/noop handlers, so the browser `fetch` resolves cleanly.

### 3. Focus, Esc Handling, and CEF Transparency
- Toggle focus from C# with `Native.SetNuiFocus(open, open)` alongside sending `panel:setOpen`.
- Modal panels should use a native `<dialog>` with `dialog.showModal()` and handle `onCancel` by calling `onClose()` (which invokes `fetchNui('ui:close')`) so pressing `Esc` returns control to GTA V.
- Preserve CEF transparency in [index.css](../../../src/nui/src/index.css):
  - `html, body, #root` stay `background: transparent` and `overflow: hidden`.
  - Root `<main>` stays `pointer-events-none`; only interactive cards/toasts/dialogs opt into `pointer-events-auto`.
  - Browser preview backdrop activates only via `body[data-env="browser"]`.

## Browser Preview Workflow (Without GTA V)

1. Run Vite dev server from `src/nui/`:
   ```bat
   cd src\nui
   npm run dev
   ```
2. Open the local URL in a browser. [DebugToolbar.tsx](../../../src/nui/src/components/DebugToolbar.tsx) renders automatically when `isEnvBrowser()` is true (hidden inside FiveM) and lets you toggle HUD/panel visibility, test toasts, dispatch custom NUI events via `dispatchNuiEvent`, and inspect `IN`/`OUT` logs.

## Validation

1. Typecheck and bundle in `src/nui/`:
   ```bat
   cd src\nui
   npm run build
   ```
   Confirm `tsc --noEmit` and `vite build` exit `0` (`tsconfig.json` enforces `strict`, `noUnusedLocals`, and `noUnusedParameters`).
2. Run a full dev sync from repo root:
   ```bat
   src\build.bat dev
   ```
   Verify `dev\resources\core\nui\index.html` and `dev\resources\core\nui\assets\` match `src\nui\dist\`.
