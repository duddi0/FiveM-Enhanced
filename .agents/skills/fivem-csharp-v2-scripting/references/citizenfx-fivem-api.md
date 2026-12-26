# CitizenFX.FiveM.* (`0.0.5-alpha`) API Reference

Verified against the compiled `CitizenFX.FiveM.Shared.dll`, `CitizenFX.FiveM.Server.dll`, and `CitizenFX.FiveM.Client.dll` (`0.0.5-alpha`, `net10.0`) assemblies in this workspace.

## Script Lifecycle & Attributes

- **Interface (`CitizenFX.FiveM.Shared.Script.IScript`):**
  - `void Initialize()` — invoked when the resource assembly loads.
- **Attributes (`CitizenFX.FiveM.Shared.Script`):**
  - `[OnEvent(string name)]` (has `bool AllowNetwork` field) — local event handler (or network if `AllowNetwork = true`).
  - `[OnNetEvent(string name)]` — network event handler.
  - `[OnCommand(string command)]` (has `bool Restricted` field) — registers a console/chat command.
  - `[OnTick]` — method invoked on every script tick.
  - `[ExportMethod(string name)]` — exposes method as a resource export.
- **Client NUI Attribute (`CitizenFX.FiveM.Client.Script`):**
  - `[OnNuiCallback(string name)]` — handles `fetch("https://<resource>/<name>", ...)`.
  - Parameter forms: `(NuiCallback cb)` or `(IDictionary<string, object>? data, NuiCallback cb)` (where `delegate void NuiCallback(object obj)`).
- **Parameter Attributes (`CitizenFX.FiveM.Shared.Serialization` & `CitizenFX.FiveM.Shared`):**
  - `[FromSource]` — injects calling `Player?` on server net events / commands (`null` if called from server console).
  - `[FromRawCommand]` — injects raw command string in `[OnCommand]` handlers.
  - `[AllowNullArguments]` — permits `null` arguments passed across event/export boundaries.

## `API` Class

### Shared on Both `CitizenFX.FiveM.Server.API` and `CitizenFX.FiveM.Client.API`
- **Logging:** `API.Log.Info / Warn / Error / Debug / Trace / Critical(string, params object[])`
- **Timing & Threading:**
  - `Task Delay(long ms)`
  - `Task Yield()`
  - `SwitchToMain JumpToMainThread()`
  - `void NextTick(Action)` / `void RunOnMainThread(Action)`
  - `EveryTick EveryTick(Action)` / `EveryTick EveryTick(Func<Task>)`
  - `Interval SetInterval(Action, long ms)` / `SetInterval(Action, long intervalMs, long delayMs)`
  - `void SetTimeout(Action, long ms)`
- **Hashing:** `uint Hash(string)` / `int HashSigned(string)`
- **Local Events:**
  - `void EmitLocal(string eventName, params object[] args)`
  - `int OnEvent(string eventName, Delegate handler, bool allowNetwork = false)`
  - `int OnNetEvent(string eventName, Delegate handler, bool ...)`
  - `void OffEvent(string eventName)` / `void OffEvent(string eventName, int token)`
- **Commands, Exports, State:**
  - `API.Commands` (`CommandManager.RegisterCommand(string, bool restricted, Delegate)`)
  - `API.Exports` (`API.Exports.Local.Set(...)`, `API.Exports["otherResource"].Call<T>("fn", args...)` / `CallVoid(...)`)
  - `API.GlobalState` (`Get<T>`, `TryGet<T>`, `Set<T>(key, value, replicated)`, `HasKey`, `GetKeys`, `AddChangeHandler`)
  - `int AddStateBagChangeHandler(string keyFilter, string bagFilter, StateBagChangeHandler handler)` / `RemoveStateBagChangeHandler(int)`

### Server-Only (`CitizenFX.FiveM.Server.API`)
- `void EmitClient(int targetHandle, string eventName, params object[] args)` (pass `-1` to broadcast to all clients)
- `void EmitClientLatent(int targetHandle, int bps, string eventName, params object[] args)`
- `void SetHttpHandler(HttpHandler handler)` / `SetHttpHandler(AsyncHttpHandler handler)` (`HttpRequest` + `HttpResponse`)
- `API.Players` (`PlayerPool`: `.All`, `.Count`, `.GetOrCreate(int)`), plus `.Vehicles`, `.Peds`, `.Props`, `.Blips`, `.ColShapes`

### Client-Only (`CitizenFX.FiveM.Client.API`)
- `void EmitServer(string eventName, params object[] args)`
- `void EmitServerLatent(int bps, string eventName, params object[] args)`
- `int OnNuiEvent(string name, Delegate handler, bool ...)` / `OffNuiEvent(...)`
- `API.Players` (`PlayerPool`: `.Local`, `.All`, `.GetOrCreate(int)`), plus `.Vehicles`, `.Peds`, `.Props`, `.Blips`, `.Checkpoints`, `.Markers`, `.ColShapes`
- `CitizenFX.FiveM.Client.Utils.RequestModel(uint hash)` / `RequestModel(uint hash, TimeSpan timeout)` -> `Task<bool>`

## Entity `Player` & `StateBag`

- **Server `Player` (`CitizenFX.FiveM.Server.Entities.Player`):**
  - `int Handle`, `string StrHandle`, `int NetworkHandle`, `string Name`, `bool Exists`, `Ped Ped`, `int PedIndex`, `StateBag State`
- **Client `Player` (`CitizenFX.FiveM.Client.Entities.Player`):**
  - `int Handle`, `int NetworkHandle`, `bool IsLocal`, `string Name`, `bool Exists`, `Ped Ped`, `int PedIndex`, `Vector3 Position`, `StateBag State`
- **`StateBag` (`TryGet<T>` / `Set<T>`):**
  - `player.State.TryGet<T>(key, out T value)`
  - `player.State.Set(key, value, bool replicated)`
  - `StateBag.GetForEntity(INetworkedEntity entity)`

## `Native` Class

- Located at `CitizenFX.FiveM.Client.Native` (client) and `CitizenFX.FiveM.Server.Native` (server).
- Exposes static PascalCase native wrappers (e.g., `Native.GetCurrentResourceName()`, `Native.NetworkIsSessionStarted()`, `Native.SendNuiMessage(json)`, `Native.SetNuiFocus(hasFocus, hasCursor)`).
