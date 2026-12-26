---
name: fivem-csharp-v2-scripting
description: >-
  Guides writing server, client, and shared C# v2 scripts for FiveM Enhanced
  using CitizenFX.FiveM.* (0.0.5-alpha) on .NET 10. Use when implementing or
  modifying IScript classes, events, commands, exports, state bags, NUI
  callbacks, natives, or player spawn/hot-reload logic.
---

# FiveM Enhanced C# v2 Scripting (`.NET 10`)

This codebase uses FiveM's `.NET 10` C# v2 packages (`CitizenFX.FiveM.Shared`, `CitizenFX.FiveM.Server`, `CitizenFX.FiveM.Client` `0.0.5-alpha`), **not** legacy `CitizenFX.Core` (`BaseScript`).

> See [references/citizenfx-fivem-api.md](./references/citizenfx-fivem-api.md) for verified signatures of `API`, script attributes, `StateBag`, `Player`, `Exports`, and HTTP handlers.

## Legacy v1 -> C# v2 Quick Translation

| Legacy v1 (`CitizenFX.Core`) | C# v2 (`CitizenFX.FiveM.*` `0.0.5-alpha`) |
| :--- | :--- |
| `class Foo : BaseScript` | `public sealed class Foo : IScript` + `public void Initialize()` |
| `EventHandlers["ev"] += ...` | `[OnEvent("ev")]` / `[OnNetEvent("ev")]` or `API.OnEvent` / `API.OnNetEvent` |
| `Tick += OnTick;` | `[OnTick]` or `API.EveryTick(...)` / `API.SetInterval(...)` |
| `BaseScript.Delay(ms)` | `await API.Delay(ms)` |
| `TriggerClientEvent(player, ...)` | `API.EmitClient(player.Handle, ...)` |
| `TriggerServerEvent(...)` | `API.EmitServer(...)` |
| `TriggerEvent(...)` | `API.EmitLocal(...)` |
| `RegisterCommand("cmd", ...)` | `[OnCommand("cmd")]` or `API.Commands.RegisterCommand(...)` |
| `RegisterNUICallback("cb", ...)` | `[OnNuiCallback("cb")]` (`CitizenFX.FiveM.Client.Script`) |
| `Debug.WriteLine(...)` | `API.Log.Info(...)` / `Warn(...)` / `Error(...)` |

## Core Patterns in This Repo

### 1. Script Entrypoint & Namespaces
- **Server:** `using CitizenFX.FiveM.Server;`, `using CitizenFX.FiveM.Server.Entities;`, `using CitizenFX.FiveM.Shared.Script;`, `using CitizenFX.FiveM.Shared.Serialization;`
- **Client:** `using CitizenFX.FiveM.Client;`, `using CitizenFX.FiveM.Client.Script;`, `using CitizenFX.FiveM.Shared.Script;`
- Implement `IScript` (`Initialize()`). Reference [ServerMain.cs](../../../src/resources/core/Core.Server/ServerMain.cs) and [ClientMain.cs](../../../src/resources/core/Core.Client/ClientMain.cs).
- Keep shared event-name constants in `<Resource>.Shared` (e.g., [CoreEvents.cs](../../../src/resources/core/Core.Shared/CoreEvents.cs)).

### 2. Server Commands & `[FromSource]` Nullability
- Always type `[FromSource] Player?` as nullable on server commands (`[OnCommand("...")]`) and server net events (`[OnNetEvent("...")]`):
  - When a command is run from the `cfx-server.exe` console, `source` is `null`.
  - On net events, guard `if (player is null) return;` before accessing `player.Handle` or calling `API.EmitClient(player.Handle, ...)`.
- Client-registered `[OnCommand("...")]` commands exist only in the client console (`F8`) / chat client-side, not the server console.

### 3. Client Async Loops, Spawning, and Hot-Reload Safety
Because `_dev_reloader` restarts resources while players are already spawned in-game:
- Guard initial spawn behind a local state-bag flag (e.g. `API.Players.Local.State.TryGet<bool>("core:spawned", out var alreadySpawned)` and `API.Players.Local.State.Set("core:spawned", true, false)`).
- Always wait for `Native.NetworkIsSessionStarted()` before calling world/ped/HUD natives.
- Before requesting a ped/vehicle model, check `Native.IsModelInCdimage(hash) && Native.IsModelValid(hash)` (retry briefly right after session start) and verify `Native.HasModelLoaded(hash)` — or use `await Utils.RequestModel(hash)`.
- Convert model names to `uint` hashes with `API.Hash("model")` or `unchecked((uint)Native.GetHashKey("model"))`.
- Call `Native.ShutdownLoadingScreen()` and `Native.ShutdownLoadingScreenNui()` in a `finally` block during initial spawn so the client never gets stuck on the loading screen on failure.

### 4. Serialization & Native Calls
- Use `CitizenFX.FiveM.Client.Native` / `CitizenFX.FiveM.Server.Native` for GTA/Cfx natives (do not invent legacy `API.GetHashKey`-style static native methods; `API` only exposes the runtime helpers listed in the reference).
- For NUI JSON payloads via `Native.SendNuiMessage(json)`, serialize with `JsonNamingPolicy.CamelCase` so React hooks receive consistent camelCase keys.

## Validation

1. Compile the solution:
   ```bat
   src\build.bat dev
   ```
   Confirm `0 Error(s)` from `dotnet build`.
2. When testing with `src\dev.bat`, inspect the latest `dev\logs\cfx-server-*.log` and verify:
   - `[core] Server initialized on .NET 10.` (or your resource's startup log) appears.
   - No `TypeLoadException`, `MissingMethodException`, or `JitIlVerification` / `CasCore` errors appear.
